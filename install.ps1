param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Stremio-RIFE'),
    [string]$StremioPath = (Join-Path $env:LOCALAPPDATA 'Programs\Stremio\stremio-shell-ng.exe'),
    [string]$ArchiveCache = '',
    [string]$ProjectSource = '',
    [switch]$StageOnly
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$version = '3.12.5'
$repo = 'https://raw.githubusercontent.com/eronGreco/stremio-animejanai-rife/v1.0.1'
$upstream = "https://github.com/the-database/mpv-AnimeJaNai/releases/download/$version"
$root = [IO.Path]::GetFullPath($InstallDir).TrimEnd('\')
$player = Join-Path $root "AnimeJaNai\mpv-upscale-2x_animejanai-v$version"
$downloads = Join-Path $root 'downloads'
$stremio = [IO.Path]::GetFullPath($StremioPath)
$stremioDir = Split-Path $stremio
$stremioDll = Join-Path $stremioDir 'libmpv-2.dll'
$configDir = Join-Path $env:APPDATA 'stremio'
$config = Join-Path $configDir 'mpv-config.txt'
$backupDir = Join-Path $root 'backup'

function Assert-Hash([string]$Path, [string]$Expected) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Arquivo ausente: $Path" }
    $actual = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
    if ($actual -ne $Expected) { throw "SHA-256 incorreto: $Path" }
}
function Get-Verified([string]$Name, [string]$Url, [string]$Hash) {
    if ($ArchiveCache) {
        $cached = Join-Path $ArchiveCache $Name
        if (Test-Path -LiteralPath $cached) {
            Assert-Hash $cached $Hash
            Write-Host "Usando arquivo verificado: $Name"
            return $cached
        }
    }
    $dest = Join-Path $downloads $Name
    if (Test-Path -LiteralPath $dest) {
        try { Assert-Hash $dest $Hash; return $dest }
        catch { Remove-Item -LiteralPath $dest -Force }
    }
    Write-Host "Baixando $Name..."
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        try {
            Invoke-WebRequest -Uri $Url -OutFile $dest -UseBasicParsing
            Assert-Hash $dest $Hash
            return $dest
        } catch {
            Remove-Item -LiteralPath $dest -Force -ErrorAction SilentlyContinue
            if ($attempt -eq 3) { throw }
            Start-Sleep -Seconds (2 * $attempt)
        }
    }
}
function Get-ProjectFile([string]$Relative) {
    $target = Join-Path $root $Relative
    $folder = Split-Path $target
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    if ($ProjectSource) { Copy-Item (Join-Path $ProjectSource $Relative) $target -Force }
    else { Invoke-WebRequest -Uri "$repo/$($Relative.Replace('\','/'))" -OutFile $target -UseBasicParsing }
    if (!(Test-Path $target) -or (Get-Item $target).Length -eq 0) { throw "Download vazio: $Relative" }
}
function Expand-SevenZip([string]$Tool, [string]$Archive, [string]$Target) {
    New-Item -ItemType Directory -Path $Target -Force | Out-Null
    & $Tool x $Archive "-o$Target" -y | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Falha ao extrair $Archive (código $LASTEXITCODE)" }
}

if (![Environment]::Is64BitOperatingSystem) { throw 'É necessário Windows x64.' }
if (!(Test-Path -LiteralPath $stremio)) { throw "Instale o Stremio Desktop 6 primeiro; não encontrei $stremio" }
if (!(Test-Path -LiteralPath $stremioDll)) { throw "O Stremio não tem libmpv-2.dll em $stremioDir" }
if (!(Get-CimInstance Win32_VideoController | Where-Object { $_.Name -match 'NVIDIA' })) {
    throw 'Esta versão foi preparada para placas NVIDIA no Windows.'
}
New-Item -ItemType Directory -Path $root,$downloads,$backupDir,(Join-Path $root 'test') -Force | Out-Null

$seven = Get-Verified '7zr.exe' 'https://www.7-zip.org/a/7zr.exe' '256FECA8E274E5DA655E2A284FABAFD9F554365EB164862089DACD4E8276D282'
$fullName = "mpv-upscale-2x_animejanai-full-package-$version.7z.001"
$full = Get-Verified $fullName "$upstream/$fullName" '67982B51821AABDC0CD50FFCE37F0B4A4B66F629459C49807B4A414E1D63BD98'
$rife = Get-Verified 'component-rife.7z' "$upstream/component-rife.7z" '6605C66E25286528854DBAA71B28B60FF67607D717EC10D4F253C90868E16D72'

Write-Host 'Extraindo AnimeJaNai e RIFE...'
Expand-SevenZip $seven $full (Join-Path $root 'AnimeJaNai')
Expand-SevenZip $seven $rife $player
foreach ($relative in @('libmpv-2.dll','aji-runtime.exe','animejanai\inference\aji.dll','animejanai\rife\rife_v4.14_lite.onnx','animejanai\onnx')) {
    if (!(Test-Path -LiteralPath (Join-Path $player $relative))) { throw "Componente ausente: $relative" }
}

foreach ($file in @('src/StremioRifeHotkeys.cs','src/StremioRifeAutoRepair.cs','templates/stremio-rife-on-load.lua','templates/animejanai.conf','uninstall.ps1')) {
    Get-ProjectFile $file
}
Copy-Item (Join-Path $root 'templates\animejanai.conf') (Join-Path $player 'animejanai\animejanai.conf') -Force

$rootForward = $root.Replace('\','/')
$luaRoot = ConvertTo-Json -InputObject $rootForward -Compress
$lua = [IO.File]::ReadAllText((Join-Path $root 'templates\stremio-rife-on-load.lua')).Replace('__ROOT_JSON__', $luaRoot)
[IO.File]::WriteAllText((Join-Path $root 'stremio-rife-on-load.lua'), $lua, (New-Object System.Text.UTF8Encoding($false)))
$mpvConfig = "log-file=`"$rootForward/test/stremio-internal.log`"" + [Environment]::NewLine +
    "hwdec=nvdec" + [Environment]::NewLine + "vo=gpu" + [Environment]::NewLine +
    "gpu-api=d3d11" + [Environment]::NewLine +
    "script=`"$rootForward/stremio-rife-on-load.lua`"" + [Environment]::NewLine
[IO.File]::WriteAllText((Join-Path $root 'stremio-rife-internal.conf'), $mpvConfig)
[IO.File]::WriteAllText((Join-Path $root 'stremio-path.txt'), $stremio)
if (!(Test-Path (Join-Path $root 'player-mode.txt'))) { [IO.File]::WriteAllText((Join-Path $root 'player-mode.txt'), '1,3') }
if (!(Test-Path (Join-Path $root 'overlay-enabled.txt'))) { [IO.File]::WriteAllText((Join-Path $root 'overlay-enabled.txt'), '1') }

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { throw 'Compilador .NET Framework 4 não encontrado no Windows.' }
$nextExe = Join-Path $root 'StremioRifeHotkeys.next.exe'
& $compiler /nologo /target:winexe "/out:$nextExe" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll (Join-Path $root 'src\StremioRifeHotkeys.cs') (Join-Path $root 'src\StremioRifeAutoRepair.cs')
if ($LASTEXITCODE -ne 0) { throw "Falha ao compilar o controlador ($LASTEXITCODE)" }
if ($StageOnly) {
    Write-Host "Preparação validada em $root; nenhuma instalação do Stremio foi alterada."
    return
}

# Instala o runtime TensorRT exigido pelas GPUs e perfis que não usam kernels nativos.
$manifest = Get-Content (Join-Path $player 'manifest.json') -Raw | ConvertFrom-Json
[IO.File]::WriteAllText((Join-Path $player 'aji-runtime.conf'), 'store = runtime')
Write-Host 'Preparando o runtime NVIDIA (pode levar alguns minutos)...'
& (Join-Path $player 'aji-runtime.exe') ensure --app-id stremio-rife --per-copy --app-path (Join-Path $player 'mpv.exe') --index $manifest.runtime.index_url --index-sha256 $manifest.runtime.index_sha256 --want trt --gpus auto --aji-dir (Join-Path $player 'animejanai\inference') --progress lines
if ($LASTEXITCODE -ne 0) { throw "Falha ao instalar o runtime NVIDIA ($LASTEXITCODE)" }

$originalDll = Join-Path $backupDir 'stremio-libmpv-original.dll'
$originalConfig = Join-Path $backupDir 'mpv-config-original.txt'
$noConfig = Join-Path $backupDir 'mpv-config-original-missing'
$wasRunning = [bool](Get-Process stremio-shell-ng -ErrorAction SilentlyContinue)
Get-Process StremioRifeHotkeys -ErrorAction SilentlyContinue | Stop-Process -Force
Get-Process stremio-shell-ng -ErrorAction SilentlyContinue | ForEach-Object { $_.CloseMainWindow() | Out-Null }
Start-Sleep -Seconds 2
Get-Process stremio-shell-ng -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400
Copy-Item $nextExe (Join-Path $root 'StremioRifeHotkeys.exe') -Force

if (!(Test-Path $originalDll)) { Copy-Item $stremioDll $originalDll }
if (!(Test-Path $originalConfig) -and !(Test-Path $noConfig)) {
    if (Test-Path $config) { Copy-Item $config $originalConfig }
    else { [IO.File]::WriteAllText($noConfig,'') }
}
try {
    Copy-Item (Join-Path $player 'libmpv-2.dll') $stremioDll -Force
    Assert-Hash $stremioDll (Get-FileHash (Join-Path $player 'libmpv-2.dll') -Algorithm SHA256).Hash
    New-Item -ItemType Directory -Path $configDir -Force | Out-Null
    [IO.File]::WriteAllText($config, (Join-Path $root 'stremio-rife-internal.conf'))
    $startup = [Environment]::GetFolderPath('Startup')
    $shortcutPath = Join-Path $startup 'Stremio RIFE.lnk'
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = Join-Path $root 'StremioRifeHotkeys.exe'
    $shortcut.WorkingDirectory = $root
    $shortcut.Save()
    [IO.File]::WriteAllText((Join-Path $root '.stremio-rife-install'), $stremio)
    Start-Process (Join-Path $root 'StremioRifeHotkeys.exe')
    if ($wasRunning) { Start-Process $stremio }
} catch {
    Copy-Item $originalDll $stremioDll -Force
    if (Test-Path $originalConfig) { Copy-Item $originalConfig $config -Force }
    elseif (Test-Path $noConfig) { Remove-Item $config -Force -ErrorAction SilentlyContinue }
    throw
}
Write-Host "Instalado. Abra o Stremio e clique no ícone Stremio RIFE perto do relógio."
