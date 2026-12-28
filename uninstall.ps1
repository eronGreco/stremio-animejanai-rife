param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Stremio-RIFE')
)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($InstallDir).TrimEnd('\')
$marker = Join-Path $root '.stremio-rife-install'
if (!(Test-Path $marker)) { throw "Instalação não identificada em $root" }
$stremio = [IO.File]::ReadAllText($marker).Trim()
$stremioDll = Join-Path (Split-Path $stremio) 'libmpv-2.dll'
$custom = Join-Path $root 'AnimeJaNai\mpv-upscale-2x_animejanai-v3.12.5\libmpv-2.dll'
$backup = Join-Path $root 'backup\stremio-libmpv-original.dll'
$config = Join-Path $env:APPDATA 'stremio\mpv-config.txt'
$oldConfig = Join-Path $root 'backup\mpv-config-original.txt'
$noConfig = Join-Path $root 'backup\mpv-config-original-missing'
$wasRunning = [bool](Get-Process stremio-shell-ng -ErrorAction SilentlyContinue)
Get-Process StremioRifeHotkeys -ErrorAction SilentlyContinue | Stop-Process -Force
Get-Process stremio-shell-ng -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
Start-Sleep -Seconds 2
Get-Process stremio-shell-ng -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400
if ((Test-Path $backup) -and (Test-Path $custom) -and (Test-Path $stremioDll)) {
    if ((Get-FileHash $stremioDll).Hash -eq (Get-FileHash $custom).Hash) {
        Copy-Item $backup $stremioDll -Force
    } else { Write-Warning 'A DLL atual foi alterada por outra instalação/atualização; mantida sem mudanças.' }
}
if ((Test-Path $config) -and ((Get-Content $config -Raw).Trim() -eq (Join-Path $root 'stremio-rife-internal.conf'))) {
    if (Test-Path $oldConfig) { Copy-Item $oldConfig $config -Force }
    elseif (Test-Path $noConfig) { Remove-Item $config -Force }
}
$shortcutPath = Join-Path ([Environment]::GetFolderPath('Startup')) 'Stremio RIFE.lnk'
if (Test-Path $shortcutPath) {
    $shell = New-Object -ComObject WScript.Shell
    if ($shell.CreateShortcut($shortcutPath).TargetPath -eq (Join-Path $root 'StremioRifeHotkeys.exe')) {
        Remove-Item $shortcutPath -Force
    }
}
$runtime = Join-Path $root 'AnimeJaNai\mpv-upscale-2x_animejanai-v3.12.5\aji-runtime.exe'
if (Test-Path $runtime) {
    & $runtime unref --app-id stremio-rife --per-copy --app-path (Join-Path (Split-Path $runtime) 'mpv.exe')
}
if ($wasRunning) { Start-Process $stremio }
Write-Host "Integração removida. Arquivos do Stremio restaurados quando ainda eram os instalados por este projeto."
Write-Host "Pasta de instalação preservada para recuperar cópias de segurança: $root"
