# Zika 99z Updater - confere os arquivos do cliente com o servidor, baixa o que mudou e abre o jogo.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

function Write-Step($msg, $color = 'White') { Write-Host $msg -ForegroundColor $color }

function Start-Game($exe) {
    $path = Join-Path $root $exe
    if (-not (Test-Path $path)) { Write-Step "Nao encontrei $exe nesta pasta." Red; Read-Host "Enter para sair"; exit 1 }
    Write-Step "Abrindo o jogo..." Green
    Start-Process -FilePath $path -WorkingDirectory $root
    exit 0
}

# ---- configuracao ----
$cfgPath = Join-Path $root 'config.json'
if (-not (Test-Path $cfgPath)) { Write-Step "config.json nao encontrado." Red; Read-Host "Enter para sair"; exit 1 }
$cfg = Get-Content $cfgPath -Raw -Encoding UTF8 | ConvertFrom-Json
$exe = if ($cfg.Executable) { $cfg.Executable } else { 'Zika 99z Game.exe' }
$base = ([string]$cfg.UpdateUrl).TrimEnd('/') + '/'

Write-Step "=== Zika 99z Updater ===" Cyan

if ($base -match 'SEU-SITE' -or [string]::IsNullOrWhiteSpace($cfg.UpdateUrl)) {
    Write-Step "UpdateUrl ainda nao configurada no config.json. Pulando atualizacao." Yellow
    Start-Sleep 2
    Start-Game $exe
}

# ---- baixa o manifesto ----
try {
    Write-Step "Verificando atualizacoes..."
    $wc = New-Object Net.WebClient
    $wc.Headers.Add('Cache-Control', 'no-cache')
    $wc.Encoding = [Text.Encoding]::UTF8
    $json = $wc.DownloadString($base + 'files.json?t=' + [DateTimeOffset]::UtcNow.ToUnixTimeSeconds())
    $manifest = $json | ConvertFrom-Json
} catch {
    Write-Step "Nao foi possivel checar atualizacoes ($($_.Exception.Message)). Abrindo mesmo assim." Yellow
    Start-Sleep 2
    Start-Game $exe
}

# ---- compara arquivos ----
$rootFull = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
$todo = @()
foreach ($f in $manifest.files) {
    $rel = ([string]$f.path) -replace '/', '\'
    $local = [IO.Path]::GetFullPath((Join-Path $root $rel))
    # seguranca: nunca escrever fora da pasta do cliente
    if (-not $local.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) {
        Write-Step "Ignorando caminho invalido no manifesto: $($f.path)" Yellow; continue
    }
    $need = $true
    if (Test-Path $local) {
        $item = Get-Item $local
        if ($item.Length -eq [int64]$f.size) {
            $h = (Get-FileHash $local -Algorithm SHA256).Hash
            if ($h -ieq $f.sha256) { $need = $false }
        }
    }
    if ($need) { $todo += [pscustomobject]@{ Rel = $rel; Url = $f.path; Local = $local; Full = [string]$f.url; Sha = $f.sha256; Size = [int64]$f.size } }
}

if ($todo.Count -eq 0) {
    Write-Step "Cliente atualizado (versao $($manifest.version))." Green
    Start-Sleep 1
    Start-Game $exe
}

# ---- baixa o que mudou ----
$totalMB = [math]::Round((($todo | Measure-Object Size -Sum).Sum) / 1MB, 1)
Write-Step "$($todo.Count) arquivo(s) para atualizar ($totalMB MB). Versao $($manifest.version)." Cyan

$failed = $false
$i = 0
foreach ($t in $todo) {
    $i++
    $tmp = $t.Local + '.download'
    try {
        Write-Step "[$i/$($todo.Count)] $($t.Rel) ($([math]::Round($t.Size/1MB,2)) MB)..."
        $dir = Split-Path -Parent $t.Local
        if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
        $encoded = (($t.Url -split '/') | ForEach-Object { [Uri]::EscapeDataString($_) }) -join '/'
        $wc2 = New-Object Net.WebClient
        $src = if ($t.Full) { $t.Full } else { $base + $encoded }
        $wc2.DownloadFile($src, $tmp)
        $h = (Get-FileHash $tmp -Algorithm SHA256).Hash
        if ($h -ine $t.Sha) { throw "hash nao confere (arquivo corrompido no download)" }
        Move-Item -Path $tmp -Destination $t.Local -Force
    } catch {
        $failed = $true
        Write-Step "   Falhou: $($_.Exception.Message)" Red
        if (Test-Path $tmp) { Remove-Item $tmp -Force -ErrorAction SilentlyContinue }
    }
}

if ($failed) {
    Write-Step "Algumas atualizacoes falharam. O jogo pode nao funcionar direito." Yellow
    Write-Step "Feche o jogo se estiver aberto e tente de novo." Yellow
    $r = Read-Host "Abrir o jogo mesmo assim? (S/N)"
    if ($r -notmatch '^[sSyY]') { exit 1 }
} else {
    Write-Step "Atualizacao concluida (versao $($manifest.version))." Green
}
Start-Game $exe
