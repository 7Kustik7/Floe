# Подпись программ издателем tomscorp.
# Создаётся собственный сертификат tomscorp (один раз) и хранится только у текущего пользователя.
# В доверенные корневые он не добавляется — поэтому Windows больше не показывает окно «установить сертификат?».
param([string[]]$Files)
$ErrorActionPreference = 'Continue'
try {
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.Subject -eq 'CN=tomscorp' -and $_.NotAfter -gt (Get-Date).AddDays(30) } | Select-Object -First 1
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject 'CN=tomscorp' -FriendlyName 'tomscorp' `
            -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(10) -KeyAlgorithm RSA -KeyLength 2048 -HashAlgorithm SHA256
    }
    foreach ($f in $Files) {
        if (Test-Path $f) {
            $r = Set-AuthenticodeSignature -FilePath $f -Certificate $cert -HashAlgorithm SHA256 -ErrorAction SilentlyContinue
            "подпись $([IO.Path]::GetFileName($f)): $($r.Status)"
        }
    }
} catch { "подпись не удалась: $_" }
