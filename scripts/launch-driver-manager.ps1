# Launcher padronizado (Rule 5.7): garante build Release e abre o app desktop.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$exePath = Join-Path $root 'src\DriverManager.Desktop\bin\Release\net9.0-windows\DriverManager.exe'

if (-not (Test-Path $exePath)) {
    & (Join-Path $PSScriptRoot 'build.ps1')
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

Start-Process -FilePath $exePath -ArgumentList $args
exit 0
