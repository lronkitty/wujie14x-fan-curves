param(
    [Parameter(Mandatory)] [string] $AppDirectory,
    [Parameter(Mandatory)] [string] $InnoCompiler,
    [string] $Zig = 'zig',
    [string] $Version = '1.0.0',
    [string] $CertificateThumbprint
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Provide a version in major.minor.patch format.' }
$app = (Resolve-Path -LiteralPath $AppDirectory).Path
$compiler = (Resolve-Path -LiteralPath $InnoCompiler).Path
$relativeFiles = @('Mechrevo14x.CurveGui.exe', 'backend\Mechrevo14x.CurveControl.exe', 'backend\Mechrevo14x.CurveControl.dll')
foreach ($file in $relativeFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $app $file) -PathType Leaf)) { throw "Missing app file: $file" }
}

$work = (New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot '.research/curve-installer')).FullName
$payload = (New-Item -ItemType Directory -Path (Join-Path $work ([guid]::NewGuid().ToString()))).FullName
$output = (New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'artifacts/Wujie14X-FanCurves-Setup')).FullName
$thumbprintFile = Join-Path $work 'signer-thumbprint.txt'
$subject = 'CN=Mechrevo14x Curve GUI Code Signing'
if (!$CertificateThumbprint -and (Test-Path -LiteralPath $thumbprintFile)) {
    $CertificateThumbprint = (Get-Content -LiteralPath $thumbprintFile -Raw).Trim()
}
if ($CertificateThumbprint) {
    if ($CertificateThumbprint -notmatch '^[a-fA-F0-9]{40}$') { throw 'Invalid signing certificate thumbprint.' }
    $signer = Get-Item -LiteralPath "Cert:\CurrentUser\My\$CertificateThumbprint"
} else {
    $signer = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject `
        -CertStoreLocation Cert:\CurrentUser\My -KeyUsage DigitalSignature -KeyExportPolicy NonExportable `
        -HashAlgorithm SHA256 -KeyAlgorithm RSA -KeyLength 3072 -NotAfter (Get-Date).AddYears(3)
    Set-Content -LiteralPath $thumbprintFile -Value $signer.Thumbprint -Encoding Ascii
}
if ($signer.Subject -ne $subject -or !$signer.HasPrivateKey -or $signer.NotAfter -le (Get-Date)) {
    throw 'The project signing certificate is missing, invalid, or expired.'
}

function Sign-AppFile([string] $Path) {
    $signature = Set-AuthenticodeSignature -LiteralPath $Path -Certificate $signer -HashAlgorithm SHA256
    if ($signature.SignerCertificate.Thumbprint -ne $signer.Thumbprint -or
        $signature.Status -notin @('Valid', 'NotTrusted', 'UnknownError')) {
        throw "Signing verification failed for $Path ($($signature.Status))."
    }
    Write-Host "$([IO.Path]::GetFileName($Path)): $($signature.Status)"
}

Get-ChildItem -LiteralPath $app -Force | Copy-Item -Destination $payload -Recurse
foreach ($document in @('LICENSE', 'THIRD-PARTY-NOTICES.md', 'src/Mechrevo14x.CurveGui/README.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $document) -Destination $payload -Force
}
$launcher = Join-Path $payload 'Mechrevo14x.Login.exe'
& $Zig cc -target x86_64-windows-gnu -O2 -Wall -Wextra -Werror -municode '-Wl,--subsystem,windows' `
    (Join-Path $PSScriptRoot 'installer/login-launcher.c') -lshell32 -o $launcher
if ($LASTEXITCODE -ne 0) { throw 'Native login launcher compilation failed.' }
Sign-AppFile $launcher
foreach ($file in $relativeFiles) { Sign-AppFile (Join-Path $payload $file) }

$publicCert = Join-Path $output 'Mechrevo14x-CodeSigning.cer'
Export-Certificate -Cert $signer -FilePath $publicCert -Force | Out-Null
$certHash = (Get-FileHash -LiteralPath $publicCert).Hash
$script = Join-Path $PSScriptRoot 'installer/CurveGui.iss'
& $compiler /Q $script "/DBuildVersion=$Version" "/DPayload=$payload" "/DOutputFolder=$output" `
    "/DPublicCertificate=$publicCert" "/DCertThumbprint=$($signer.Thumbprint)" "/DCertSHA256=$certHash"
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
$installer = Join-Path $output 'Wujie14X-FanCurves-Setup-x64.exe'
Sign-AppFile $installer

$setupHash = (Get-FileHash -LiteralPath $installer).Hash
$importScripts = foreach ($extension in @('ps1', 'bat')) {
    $name = "Install-SigningCertificate.$extension"
    $template = Get-Content -LiteralPath (Join-Path $PSScriptRoot "installer/$name.in") -Raw
    $path = Join-Path $output $name
    Set-Content -LiteralPath $path -Encoding Ascii -NoNewline -Value (
        $template.Replace('@CERT_SHA256@', $certHash).Replace('@CERT_THUMBPRINT@', $signer.Thumbprint).Replace('@SETUP_SHA256@', $setupHash)
    )
    $path
}

$releaseFiles = @($installer, $publicCert) + $importScripts
$checksums = Join-Path $output 'SHA256SUMS.txt'
$releaseFiles | ForEach-Object {
    "$((Get-FileHash -LiteralPath $_).Hash)  $(Split-Path $_ -Leaf)"
} | Set-Content -LiteralPath $checksums -Encoding Ascii
$zip = Join-Path $output "Wujie14X-FanCurves-$Version-windows-x64.zip"
Compress-Archive -LiteralPath ($releaseFiles + $checksums) -DestinationPath $zip -CompressionLevel Fastest -Force
Get-Item -LiteralPath $zip
