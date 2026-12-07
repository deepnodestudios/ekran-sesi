param([string]$CertThumbprint = $env:EKRANSESI_CERT_THUMBPRINT)

# EkranSesi.cs dosyasından EkranSesi.exe (arka plan) ve EkranSesi-Test.exe (deneme) üretir.
# Windows ile gelen .NET Framework derleyicisini kullanır, ek bir şey kurmaya gerek yok.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Set-Location $PSScriptRoot
$ref = '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll'
& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:EkranSesi.exe @ref EkranSesi.cs
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız' }
& $csc /nologo /codepage:65001 /target:exe /platform:x64 /out:EkranSesi-Test.exe @ref EkranSesi.cs
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız' }

$sertifika = $null
if (-not [string]::IsNullOrWhiteSpace($CertThumbprint)) {
    $sertifika = Get-Item "Cert:\CurrentUser\My\$CertThumbprint" -ErrorAction SilentlyContinue
} else {
    $sertifika = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue |
        Where-Object { $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date) -and $_.Subject -like '*DeepNode Software*' } |
        Sort-Object NotAfter -Descending | Select-Object -First 1
}

if ($sertifika) {
    foreach ($dosya in 'EkranSesi.exe', 'EkranSesi-Test.exe') {
        $imza = Set-AuthenticodeSignature -FilePath $dosya -Certificate $sertifika -HashAlgorithm SHA256
        if ($imza.Status -ne 'Valid') { throw "İmzalama başarısız ($dosya): $($imza.Status) - $($imza.StatusMessage)" }
    }
    'Derleme ve imzalama tamam.'
} else {
    'Derleme tamam.'
}
