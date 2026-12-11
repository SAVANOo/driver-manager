$ErrorActionPreference = 'Stop'

$exePath = Join-Path $PSScriptRoot '..\src\DriverManager.Web\bin\Release\net9.0-windows\DriverManager.Web.exe'
if (-not (Test-Path $exePath)) {
    & (Join-Path $PSScriptRoot 'build.ps1')
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

$env:ASPNETCORE_URLS = 'http://127.0.0.1:4320'
& $exePath
exit $LASTEXITCODE
