# Assina artefatos Authenticode (Desktop/CLI) com certificado de code signing.
# Modos:
#   -CertificateThumbprint <sha1>  usa certificado ja instalado em Cert:\CurrentUser\My
#   -PfxPath <arquivo.pfx>         importa PFX (senha em -PfxPassword ou env DRIVER_MANAGER_SIGN_PFX_PASSWORD)
#   (padrao)                       usa/cria certificado autoassinado de desenvolvimento
#                                  "CN=Driver Manager Self-Signed" em CurrentUser\My
#   -TrustSelfSigned               confia no certificado autoassinado em CurrentUser\Root
#                                  (uma vez, com confirmacao interativa do Windows)
param(
    [string[]]$Path = @(),
    [string]$CertificateThumbprint,
    [string]$PfxPath,
    [string]$PfxPassword,
    [string]$TimestampServer,
    [switch]$TrustSelfSigned
)

$ErrorActionPreference = 'Stop'

function Get-SelfSignedCertificate {
    $subject = 'CN=Driver Manager Self-Signed'
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -eq $cert) {
        Write-Host "Criando certificado autoassinado de desenvolvimento ($subject)..."
        $cert = New-SelfSignedCertificate `
            -Type CodeSigningCert `
            -Subject $subject `
            -KeyUsage DigitalSignature `
            -KeyUsageProperty Sign `
            -KeyExportPolicy Exportable `
            -CertStoreLocation Cert:\CurrentUser\My `
            -NotAfter (Get-Date).AddYears(3)
    }

    if ($TrustSelfSigned) {
        $trusted = Get-ChildItem Cert:\CurrentUser\Root |
            Where-Object { $_.Thumbprint -eq $cert.Thumbprint }
        if ($null -eq $trusted) {
            Write-Host 'Confirmando o certificado autoassinado em Cert:\CurrentUser\Root...'
            $store = New-Object System.Security.Cryptography.X509Certificates.X509Store('Root', 'CurrentUser')
            $store.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
            try {
                $store.Add($cert)
            } finally {
                $store.Close()
            }
            Write-Host 'Certificado autoassinado confiado em Cert:\CurrentUser\Root.'
        }
    }

    return $cert
}

if ($CertificateThumbprint) {
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.Thumbprint -eq $CertificateThumbprint } |
        Select-Object -First 1
    if ($null -eq $cert) {
        Write-Error "Certificado $CertificateThumbprint nao encontrado em Cert:\CurrentUser\My."
        exit 1
    }
} elseif ($PfxPath) {
    if (-not (Test-Path $PfxPath)) {
        Write-Error "PFX nao encontrado: $PfxPath"
        exit 1
    }
    if (-not $PfxPassword) {
        $PfxPassword = $env:DRIVER_MANAGER_SIGN_PFX_PASSWORD
    }
    $secure = ConvertTo-SecureString -String $PfxPassword -AsPlainText -Force
    $cert = Import-PfxCertificate -FilePath $PfxPath -CertStoreLocation Cert:\CurrentUser\My -Password $secure
} else {
    $cert = Get-SelfSignedCertificate
}

if (@($Path).Count -eq 0) {
    Write-Host "Certificado pronto: $($cert.Subject) ($($cert.Thumbprint))"
    exit 0
}

$files = @()
foreach ($item in $Path) {
    $resolved = Resolve-Path -Path $item -ErrorAction SilentlyContinue
    if ($null -eq $resolved) {
        Write-Error "Artefato nao encontrado: $item"
        exit 1
    }
    $files += $resolved.Path
}

foreach ($file in $files) {
    Write-Host "Assinando $file..."
    $signParams = @{
        FilePath      = $file
        Certificate   = $cert
        HashAlgorithm = 'SHA256'
    }
    if ($TimestampServer) {
        $signParams.TimestampServer = $TimestampServer
    }
    $result = Set-AuthenticodeSignature @signParams
    if ($result.Status -ne 'Valid') {
        Write-Error "Falha ao assinar $file : $($result.Status) $($result.StatusMessage)"
        exit 1
    }
}

foreach ($file in $files) {
    $sig = Get-AuthenticodeSignature -FilePath $file
    if ($sig.Status -ne 'Valid') {
        Write-Error "Assinatura invalida em $file : $($sig.Status) $($sig.StatusMessage). Para certificado autoassinado, rode uma vez scripts/sign-artifacts.ps1 -TrustSelfSigned e confirme o aviso do Windows."
        exit 1
    }
    Write-Host "Authenticode OK: $file ($($sig.SignerCertificate.Subject), $($sig.SignerCertificate.Thumbprint))"
}

exit 0
