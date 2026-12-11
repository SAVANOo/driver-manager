$ErrorActionPreference = 'Stop'

$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) {
    $dotnet = 'dotnet'
}

& $dotnet build DriverManager.sln -c Release
exit $LASTEXITCODE
