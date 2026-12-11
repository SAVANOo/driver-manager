$ErrorActionPreference = 'Stop'

$exePath = Join-Path $PSScriptRoot '..\src\DriverManager.Desktop\bin\Release\net9.0-windows\DriverManager.exe'
if (-not (Test-Path $exePath)) {
    & (Join-Path $PSScriptRoot 'build.ps1')
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

& $exePath @args
exit $LASTEXITCODE
