# Publica Desktop e CLI como executaveis unicos, self-contained (win-x64),
# ReadyToRun e comprimidos. Nao requer .NET 9 na maquina de destino.
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$OutputRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\dist')),
    [switch]$SkipSmoke,
    [switch]$SkipSign,
    [string]$CertificateThumbprint,
    [string]$PfxPath,
    [string]$TimestampServer
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$outDir = [System.IO.Path]::GetFullPath((Join-Path $OutputRoot $Runtime))
if (Test-Path $outDir) {
    Remove-Item -Recurse -Force $outDir
}
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

$version = '0.0.0'
$propsPath = Join-Path $root 'Directory.Build.props'
if (Test-Path $propsPath) {
    [xml]$props = Get-Content -Raw $propsPath
    $node = $props.SelectSingleNode('//Version')
    if ($null -ne $node) { $version = $node.InnerText.Trim() }
}

$publishCommon = @(
    '-c', $Configuration,
    '-r', $Runtime,
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:PublishReadyToRun=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=none',
    '-p:DebugSymbols=false'
)

$projects = @(
    @{ Name = 'DriverManager.Desktop'; Project = 'src\DriverManager.Desktop\DriverManager.Desktop.csproj'; SubDir = 'Desktop' },
    @{ Name = 'DriverManager.Cli'; Project = 'src\DriverManager.Cli\DriverManager.Cli.csproj'; SubDir = 'Cli' }
)

foreach ($item in $projects) {
    $projectPath = Join-Path $root $item.Project
    $publishDir = Join-Path $outDir $item.SubDir
    Write-Host "Publicando $($item.Name) ($Runtime, self-contained, single-file, ReadyToRun)..."
    & dotnet publish $projectPath @publishCommon -o $publishDir
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

# Remove artefatos de simbolos caso o publicador os gere.
Get-ChildItem -Path $outDir -Recurse -Include '*.pdb' -File | Remove-Item -Force -ErrorAction SilentlyContinue

$desktopExe = Join-Path $outDir 'Desktop\DriverManager.exe'
$cliExe = Join-Path $outDir 'Cli\DriverManager.Cli.exe'
foreach ($exe in @($desktopExe, $cliExe)) {
    if (-not (Test-Path $exe)) {
        Write-Error "Executavel esperado nao encontrado: $exe"
        exit 1
    }
}

$signatureByPath = @{}
if (-not $SkipSign) {
    Write-Host 'Assinando executaveis com Authenticode...'
    $signScript = Join-Path $PSScriptRoot 'sign-artifacts.ps1'
    $signArgs = @{
        Path = @($desktopExe, $cliExe)
        CertificateThumbprint = $CertificateThumbprint
        PfxPath = $PfxPath
        TimestampServer = $TimestampServer
    }
    & $signScript @signArgs
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

foreach ($exe in @($desktopExe, $cliExe)) {
    $signatureByPath[$exe] = Get-AuthenticodeSignature -FilePath $exe
}

$records = foreach ($exe in @($desktopExe, $cliExe)) {
    $hash = (Get-FileHash -Algorithm SHA256 -Path $exe).Hash.ToLowerInvariant()
    $size = (Get-Item $exe).Length
    $sig = $signatureByPath[$exe]
    [pscustomobject]@{
        File = Split-Path -Leaf $exe
        RelativePath = $exe.Substring($outDir.Length + 1).Replace('\', '/')
        Version = $version
        Bytes = $size
        SizeMB = [math]::Round($size / 1MB, 2)
        Sha256 = $hash
        SignatureStatus = $sig.Status.ToString()
        SignerSubject = if ($null -ne $sig.SignerCertificate) { $sig.SignerCertificate.Subject } else { $null }
        SignerThumbprint = if ($null -ne $sig.SignerCertificate) { $sig.SignerCertificate.Thumbprint } else { $null }
    }
}

$records | Format-Table File, Version, SizeMB, Sha256 -AutoSize | Out-String | Write-Host

$hashLines = $records | ForEach-Object { "$($_.Sha256)  $($_.RelativePath)" }
Set-Content -Path (Join-Path $outDir 'SHA256SUMS.txt') -Value $hashLines -Encoding ascii

$notesScript = Join-Path $PSScriptRoot 'release-notes.ps1'
$notesFile = 'release-notes.md'
& $notesScript -Version $version -OutputPath (Join-Path $outDir $notesFile) -RepositoryRoot $root
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$releaseInfo = [ordered]@{
    version = $version
    runtime = $Runtime
    selfContained = $true
    singleFile = $true
    readyToRun = $true
    releaseNotes = $notesFile
    artifacts = $records
}
$releaseInfo | ConvertTo-Json -Depth 5 | Set-Content -Path (Join-Path $outDir 'release-info.json') -Encoding utf8

if (-not $SkipSmoke) {
    Write-Host 'Smoke test do executavel publicado (sem SDK)...'
    & $cliExe --version
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $inventoryJson = & $cliExe inventory --json --limit 5
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $invParsed = $inventoryJson | ConvertFrom-Json
    if ($null -eq $invParsed) {
        Write-Error 'Smoke test inventory nao retornou JSON valido.'
        exit 1
    }
    Write-Host "inventory --json --limit 5: OK ($(@($invParsed).Count) item(ns))"

    $scanJson = & $cliExe scan --json
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    $scanParsed = $scanJson | ConvertFrom-Json
    if ($null -eq $scanParsed) {
        Write-Error 'Smoke test scan nao retornou JSON valido.'
        exit 1
    }
    Write-Host "scan --json: OK ($(@($scanParsed).Count) candidato(s))"
}

Write-Host "Publicacao concluida em: $outDir"
exit 0
