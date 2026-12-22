# Gera o files.json (lista de arquivos + SHA256) a partir da pasta do cliente.
# Uso (na pasta do cliente ja pronta/atualizada):  .\GerarManifesto.ps1 -Version 1.0.1
# Arquivos > 25 MB (nao cabem no upload do navegador) podem ficar numa Release do GitHub:
#   .\GerarManifesto.ps1 -Version 1.0.0 -ReleaseBase https://github.com/celo92/99Zika_Cliente/releases/download/v1/
param([string]$Version = (Get-Date -Format 'yyyy.MM.dd.HHmm'), [string]$ReleaseBase = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$rootFull = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'

# arquivos que NAO fazem parte da atualizacao
$ignore = @('Updater.ps1', 'GerarManifesto.ps1', 'Atualizar.bat', 'config.json', 'files.json',
            'LEIAME.txt', 'README.md', 'desktop.ini', 'Mega Rox.exe.bak',
            'Launcher.cs', 'Compilar.bat', 'icon.ico', 'Mega Rox.exe.old')

$files = Get-ChildItem -Path $root -Recurse -File | Where-Object {
    $rel = $_.FullName.Substring($rootFull.Length)
    ($ignore -notcontains $rel) -and ($rel -notlike '.git\*') -and ($rel -ne '.gitattributes') -and ($rel -ne '.gitignore') -and ($_.Extension -notin '.download', '.tmp')
} | ForEach-Object {
    $rel = $_.FullName.Substring($rootFull.Length) -replace '\\', '/'
    Write-Host "Hash: $rel"
    $entry = [ordered]@{
        path   = $rel
        size   = $_.Length
        sha256 = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower()
    }
    if ($ReleaseBase -and $_.Length -gt 25MB) { $entry.url = $ReleaseBase.TrimEnd('/') + '/' + $_.Name }
    $entry
}

$manifest = [ordered]@{ version = $Version; files = @($files) }
$out = Join-Path $root 'files.json'
[IO.File]::WriteAllText($out, ($manifest | ConvertTo-Json -Depth 4), (New-Object Text.UTF8Encoding($false)))
Write-Host "`nfiles.json gerado (versao $Version, $(@($files).Count) arquivos)." -ForegroundColor Green
Write-Host "Envie o files.json e os arquivos para a pasta de update do servidor."
