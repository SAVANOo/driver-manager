# Gera o instalador Inno Setup do Driver Manager (DIST-05) a partir dos
# artefatos self-contained em dist/win-x64 (DIST-03).
#
# Pre-requisito: Inno Setup 6/7 (ISCC.exe). O caminho pode ser informado em
# -IsccPath, na variavel de ambiente INNO_SETUP_ISCC ou nos locais padrao.
# Sem ISCC o script falha com mensagem objetiva (nao gera pacote parcial).
param(
    [string]$Version,
    [string]$DistRoot = (Join-Path $PSScriptRoot '..\dist\win-x64'),
    [string]$OutputDir = (Join-Path $PSScriptRoot '..\dist\installer'),
    [string]$IsccPath,
    [string]$SourceRoot
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
if (-not $Version) {
    $propsPath = Join-Path $root 'Directory.Build.props'
    if (-not (Test-Path $propsPath)) {
        Write-Error "Directory.Build.props nao encontrado: $propsPath"
        exit 1
    }
    [xml]$props = Get-Content -Raw $propsPath
    $node = $props.SelectSingleNode('//Version')
    if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
        Write-Error 'Versao nao encontrada em Directory.Build.props.'
        exit 1
    }
    $Version = $node.InnerText.Trim()
}

if (-not $SourceRoot) {
    $SourceRoot = $DistRoot
}
$resolvedSource = [System.IO.Path]::GetFullPath($SourceRoot)
$desktopExe = Join-Path $resolvedSource 'Desktop\DriverManager.exe'
$cliExe = Join-Path $resolvedSource 'Cli\DriverManager.Cli.exe'
foreach ($exe in @($desktopExe, $cliExe)) {
    if (-not (Test-Path $exe)) {
        Write-Error "Artefato ausente: $exe. Rode scripts/publish.ps1 antes de empacotar."
        exit 1
    }
}

function Find-Iscc {
    param([string]$ExplicitPath)
    if ($ExplicitPath) {
        if (Test-Path $ExplicitPath) { return [System.IO.Path]::GetFullPath($ExplicitPath) }
        throw "ISCC.exe nao encontrado em -IsccPath: $ExplicitPath"
    }
    if ($env:INNO_SETUP_ISCC -and (Test-Path $env:INNO_SETUP_ISCC)) {
        return [System.IO.Path]::GetFullPath($env:INNO_SETUP_ISCC)
    }
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) { return $command.Source }

    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 7\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }
    return $null
}

try {
    $iscc = Find-Iscc -ExplicitPath $IsccPath
} catch {
    Write-Error $_.Exception.Message
    exit 1
}
if (-not $iscc) {
    Write-Error 'ISCC.exe (Inno Setup 6/7) nao encontrado. Instale o Inno Setup ou informe -IsccPath / INNO_SETUP_ISCC. Download: https://jrsoftware.org/isdl.php'
    exit 2
}

$resolvedOutput = [System.IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Path $resolvedOutput -Force | Out-Null

$issPath = Join-Path $root 'installer\DriverManager.iss'
if (-not (Test-Path $issPath)) {
    Write-Error "Script do instalador nao encontrado: $issPath"
    exit 1
}

Write-Host "Compilando instalador Inno Setup $Version ($resolvedSource)..."
& $iscc "/DMyAppVersion=$Version" "/DSourceRoot=$resolvedSource" "/O$resolvedOutput" $issPath
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$installer = Join-Path $resolvedOutput "DriverManager-Setup-$Version.exe"
if (-not (Test-Path $installer)) {
    Write-Error "Instalador esperado nao foi gerado: $installer"
    exit 1
}

Write-Host "Instalador gerado: $installer"
exit 0
