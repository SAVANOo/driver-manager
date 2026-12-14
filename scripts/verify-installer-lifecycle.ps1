# Testa o ciclo instalar -> atualizar -> desinstalar com os instaladores Inno
# Setup reais gerados por scripts/build-installer.ps1 (DIST-05).
#
# - Instala a versao antiga em um diretorio temporario (nao toca em
#   {localappdata}\Programs\DriverManager).
# - Atualiza para a versao nova no mesmo diretorio e confere a entrada unica de
#   desinstalacao com a versao atualizada.
# - Desinstala silenciosamente e confere que o diretorio do app some e que o
#   snapshot de {localappdata}\DriverManager (dados do usuario) permanece
#   identico byte a byte.
param(
    [string]$VersionOld = '0.4.9',
    [string]$VersionNew = '0.5.1',
    [string]$IsccPath,
    [string]$DistRoot = (Join-Path $PSScriptRoot '..\dist\win-x64')
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$buildScript = Join-Path $PSScriptRoot 'build-installer.ps1'
$workRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("dm-installer-test-" + [Guid]::NewGuid().ToString('N'))
$outputDir = Join-Path $workRoot 'output'
$installDir = Join-Path $workRoot 'installed'
$dataDir = Join-Path $env:LOCALAPPDATA 'DriverManager'
$sentinelPath = Join-Path $dataDir ("installer-lifecycle-sentinel-" + [Guid]::NewGuid().ToString('N') + ".txt")

function Get-DirectorySnapshot {
    param([string]$Path)
    if (-not (Test-Path $Path)) { return @() }
    return Get-ChildItem -Path $Path -Recurse -File -Force |
        Sort-Object FullName |
        ForEach-Object {
            $relative = $_.FullName.Substring($Path.Length).TrimStart('\', '/')
            $hash = (Get-FileHash -Algorithm SHA256 -Path $_.FullName).Hash.ToLowerInvariant()
            "$relative|$($_.Length)|$hash"
        }
}

function Get-UninstallEntry {
    param([string]$AppKey)
    $key = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\$AppKey"
    if (-not (Test-Path $key)) { return $null }
    return Get-ItemProperty -Path $key
}

function Invoke-Installer {
    param([string]$Installer, [string]$TargetDir)
    $args = @(
        '/CURRENTUSER', '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART',
        '/NOICONS', "/DIR=$TargetDir"
    )
    $process = Start-Process -FilePath $Installer -ArgumentList $args -Wait -PassThru
    if ($process.ExitCode -ne 0) {
        throw "Instalador $Installer falhou com exit code $($process.ExitCode)"
    }
}

$appKey = '{6A9B0E1C-4C7E-4D20-A3B5-2F8A1C9D4E77}_is1'
$dataCreatedByTest = $false
$beforeSnapshot = $null

try {
    if (-not (Test-Path $dataDir)) {
        New-Item -ItemType Directory -Path $dataDir -Force | Out-Null
        $dataCreatedByTest = $true
    }
    $beforeSnapshot = @(Get-DirectorySnapshot -Path $dataDir)
    Set-Content -Path $sentinelPath -Value "preserve-me-$VersionOld->$VersionNew" -Encoding utf8

    New-Item -ItemType Directory -Path $workRoot -Force | Out-Null

    & $buildScript -Version $VersionOld -DistRoot $DistRoot -OutputDir $outputDir -IsccPath $IsccPath
    if ($LASTEXITCODE -ne 0) { throw "Falha ao gerar instalador $VersionOld" }
    & $buildScript -Version $VersionNew -DistRoot $DistRoot -OutputDir $outputDir -IsccPath $IsccPath
    if ($LASTEXITCODE -ne 0) { throw "Falha ao gerar instalador $VersionNew" }

    $oldInstaller = Join-Path $outputDir "DriverManager-Setup-$VersionOld.exe"
    $newInstaller = Join-Path $outputDir "DriverManager-Setup-$VersionNew.exe"

    Write-Host "[1/4] Instalando $VersionOld em $installDir..."
    Invoke-Installer -Installer $oldInstaller -TargetDir $installDir
    $appExe = Join-Path $installDir 'DriverManager.exe'
    $cliExe = Join-Path $installDir 'DriverManager.Cli.exe'
    $uninstaller = Join-Path $installDir 'unins000.exe'
    foreach ($required in @($appExe, $cliExe, $uninstaller)) {
        if (-not (Test-Path $required)) { throw "Arquivo ausente apos instalar: $required" }
    }
    $entryOld = Get-UninstallEntry -AppKey $appKey
    if ($null -eq $entryOld) { throw 'Entrada de desinstalacao ausente apos instalar.' }
    if ($entryOld.DisplayVersion -ne $VersionOld) {
        throw "DisplayVersion apos instalar: esperado $VersionOld, obtido $($entryOld.DisplayVersion)"
    }
    Write-Host "  OK: instalado, DisplayVersion=$($entryOld.DisplayVersion)"

    Write-Host "[2/4] Atualizando para $VersionNew no mesmo diretorio..."
    Invoke-Installer -Installer $newInstaller -TargetDir $installDir
    $entryNew = Get-UninstallEntry -AppKey $appKey
    if ($null -eq $entryNew) { throw 'Entrada de desinstalacao ausente apos atualizar.' }
    if ($entryNew.DisplayVersion -ne $VersionNew) {
        throw "DisplayVersion apos atualizar: esperado $VersionNew, obtido $($entryNew.DisplayVersion)"
    }
    $desktopHash = (Get-FileHash -Algorithm SHA256 -Path (Join-Path $DistRoot 'Desktop\DriverManager.exe')).Hash
    $installedHash = (Get-FileHash -Algorithm SHA256 -Path $appExe).Hash
    if ($desktopHash -ne $installedHash) { throw 'Executavel instalado difere do artefato publicado.' }
    Write-Host "  OK: upgrade limpo, DisplayVersion=$($entryNew.DisplayVersion), binario substituido"

    Write-Host '[3/4] Desinstalando silenciosamente...'
    $uninstallProcess = Start-Process -FilePath $uninstaller -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') -Wait -PassThru
    if ($uninstallProcess.ExitCode -ne 0) {
        throw "Desinstalador falhou com exit code $($uninstallProcess.ExitCode)"
    }
    if (Test-Path $appExe) { throw 'Executavel permaneceu apos desinstalar.' }
    if ($null -ne (Get-UninstallEntry -AppKey $appKey)) {
        throw 'Entrada de desinstalacao permaneceu no registro.'
    }
    Write-Host '  OK: arquivos do app e entrada de desinstalacao removidos'

    Write-Host '[4/4] Conferindo dados do usuario em %LOCALAPPDATA%\DriverManager...'
    if (-not (Test-Path $sentinelPath)) {
        throw "Arquivo sentinela removido pela desinstalacao: $sentinelPath"
    }
    $afterSnapshot = @(Get-DirectorySnapshot -Path $dataDir | Where-Object { $_ -notlike "installer-lifecycle-sentinel-*" })
    $beforeWithoutSentinel = @($beforeSnapshot | Where-Object { $_ -notlike "installer-lifecycle-sentinel-*" })
    $diff = Compare-Object -ReferenceObject $beforeWithoutSentinel -DifferenceObject $afterSnapshot
    if ($null -ne $diff) {
        $details = ($diff | ForEach-Object { "$($_.SideIndicator) $($_.InputObject)" }) -join '; '
        throw "Dados do usuario alterados pela desinstalacao: $details"
    }
    Write-Host "  OK: $($afterSnapshot.Count) arquivo(s) pre-existentes preservados + sentinela mantida"

    Write-Host 'CICLO INSTALAR -> ATUALIZAR -> DESINSTALAR: OK (dados preservados)'
    exit 0
} finally {
    if (Test-Path $sentinelPath) { Remove-Item -Force $sentinelPath -ErrorAction SilentlyContinue }
    if ($dataCreatedByTest -and (Test-Path $dataDir)) {
        if (@(Get-ChildItem -Path $dataDir -Force -Recurse).Count -eq 0) {
            Remove-Item -Path $dataDir -Recurse -Force -ErrorAction SilentlyContinue
        }
    }
    if (Test-Path $workRoot) { Remove-Item -Path $workRoot -Recurse -Force -ErrorAction SilentlyContinue }
}
