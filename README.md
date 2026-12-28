# Stremio AnimeJaNai + RIFE

Este projeto acrescenta **melhoria de imagem e interpolação de quadros ao player interno do Stremio Desktop**. Você continua escolhendo e assistindo pelo Stremio, com seus catálogos e extensões. Um pequeno controlador fica perto do relógio do Windows; clique nele para mudar o modo e os FPS. O controlador reaplica o filtro se uma atualização do Stremio substituir a DLL do player.

| Modo | O que faz |
| --- | --- |
| AnimeJaNai + RIFE | Melhora os traços do anime e, se você escolher 48/72/120 fps, cria quadros intermediários. |
| NVIDIA VSR | Melhora a imagem com o filtro da NVIDIA; mantém os FPS originais. |
| Somente RIFE | Cria quadros intermediários sem o filtro de imagem de anime. |
| Sem efeitos | Remove os filtros e usa os FPS originais do vídeo. |

Você pode ocultar ou mostrar o indicador de modo e FPS na tela. O número exibido é uma **estimativa de quadros apresentados**, que pode oscilar conforme o vídeo e a capacidade da GPU. Selecionar 120 fps não garante que o computador consiga sustentar 120 fps.

## Instalar

Requisitos: Windows x64, Stremio Desktop 6 com player interno `stremio-shell-ng`, placa NVIDIA compatível e espaço para aproximadamente 2 GB de downloads e componentes. Mantenha o driver da NVIDIA atualizado. Não é preciso instalar outro player ou compilar manualmente.

Abra o **PowerShell** normal (sem administrador) e cole:

`irm https://raw.githubusercontent.com/eronGreco/stremio-animejanai-rife/v1.0.1/install.ps1 | iex`

O script baixa os componentes diretamente das versões oficiais, confere SHA-256, configura o player do Stremio, compila o controlador com o .NET do Windows e cria um atalho de inicialização. Ele faz cópia da DLL e da configuração anteriores. O primeiro download é grande e a preparação do runtime NVIDIA pode levar alguns minutos.

Depois, abra o Stremio. Clique no ícone **Stremio RIFE** perto do relógio e escolha o modo. O painel tem botões para FPS original, 48, 72 ou 120 nos modos AnimeJaNai e RIFE. A instalação começa em `%LOCALAPPDATA%\Stremio-RIFE`. Se o Stremio estiver instalado em outro lugar, baixe `install.ps1` e execute com `-StremioPath "C:\caminho\stremio-shell-ng.exe"`.

## Como funciona

O Stremio carrega um script Lua que alterna os filtros do `libmpv` a partir das escolhas no painel. O controlador verifica periodicamente a DLL instalada: se uma atualização do Stremio a substituir, guarda uma cópia da nova DLL, restaura a versão compatível e reabre o Stremio. Se o player não iniciar, o controlador tenta recuperar a DLL anterior. Uma atualização incompatível com o filtro ainda pode exigir uma atualização deste projeto.

**Dependências baixadas pelo instalador:**

- [mpv AnimeJaNai 3.12.5](https://github.com/the-database/mpv-AnimeJaNai/releases/tag/3.12.5), pacote Windows portátil e componente RIFE;
- [runtime do AnimeJaNai](https://github.com/the-database/aji-runtime), instalado pelo utilitário que acompanha o pacote oficial;
- [7-Zip console](https://www.7-zip.org/), usado para extrair os arquivos.

Os arquivos grandes desses projetos não são copiados para este repositório. O instalador usa URLs oficiais e hashes fixados em `install.ps1`. As licenças desses componentes acompanham os respectivos pacotes e repositórios. O código de integração deste repositório está sob a licença MIT. Projeto comunitário sem vínculo com o Stremio, NVIDIA ou AnimeJaNai.

## Remover

Abra o PowerShell e execute:

`irm https://raw.githubusercontent.com/eronGreco/stremio-animejanai-rife/v1.0.1/uninstall.ps1 | iex`

O comando restaura os arquivos anteriores quando ainda são os arquivos alterados pelo instalador, remove o atalho de inicialização e preserva a pasta com os backups. Confira `%LOCALAPPDATA%\Stremio-RIFE\backup` antes de excluir a pasta.

## Arquivos

- `install.ps1` e `uninstall.ps1`: instalação e remoção;
- `src/`: controlador, painel escuro, ícone na bandeja e reparo após atualizações;
- `templates/`: configuração do player, script de alternância e perfis AnimeJaNai ajustados para vídeos em monitor 1080p.
