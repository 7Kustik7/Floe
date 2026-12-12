# Подпись программ издателем tomscorp.
# Создаётся собственный сертификат tomscorp (один раз) и добавляется в доверенные только на этом компьютере.
# Windows при первом добавлении спросит подтверждение — нажмите «Да».
param([string[]]$Files)
$ErrorActionPreference = 'Continue'
try {
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -eq 'CN=tomscorp' -and $_.NotAfter -gt (Get-Date).AddDays(30) } | Select-Object -First 1
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=tomscorp' -FriendlyName 'tomscorp' `
            -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10) -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256
    }
    $tmp = Join-Path $env:TEMP 'tomscorp.cer'
    Export-Certificate -Cert $cert -FilePath $tmp | Out-Null
    foreach ($store in 'Root', 'TrustedPublisher') {
        $have = Get-ChildItem "Cert:\CurrentUser\$store" -ErrorAction SilentlyContinue | Where-Object Thumbprint -eq $cert.Thumbprint
        if (-not $have) { Import-Certificate -FilePath $tmp -CertStoreLocation "Cert:\CurrentUser\$store" | Out-Null }
    }
    Remove-Item $tmp -ErrorAction SilentlyContinue
    foreach ($f in $Files) {
        if (Test-Path $f) {
            $r = Set-AuthenticodeSignature -FilePath $f -Certificate $cert -HashAlgorithm SHA256 -ErrorAction SilentlyContinue
            "подпись $([IO.Path]::GetFileName($f)): $($r.Status)"
        }
    }
} catch { "подпись не удалась: $_" }
