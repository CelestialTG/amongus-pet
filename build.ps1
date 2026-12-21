param(
    [string]$CertificateThumbprint = '',
    [string]$SignToolPath = ''
)

$ErrorActionPreference = 'Stop'

$sourceFiles = @(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Sort-Object Name)
$ico = Join-Path $PSScriptRoot 'amongus.ico'
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$bin = Join-Path $PSScriptRoot 'bin'
$out = Join-Path $bin 'AmongUsPet.exe'

if ($sourceFiles.Count -eq 0) { throw 'C# source files not found.' }
foreach ($file in @($ico, $manifest)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Required file not found: $file"
    }
}

$windir = $env:windir
if ([string]::IsNullOrWhiteSpace($windir)) { $windir = 'C:\Windows' }
$candidates = @(
    (Join-Path $windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $windir 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $null
foreach ($candidate in $candidates) {
    if (Test-Path -LiteralPath $candidate -PathType Leaf) {
        $csc = $candidate
        break
    }
}
if ($null -eq $csc) {
    throw 'csc.exe not found. Install .NET Framework 4.x Developer Pack (64-bit or 32-bit).'
}

$fw = Split-Path -Parent $csc
$refs = @(
    (Join-Path $fw 'WPF\PresentationCore.dll'),
    (Join-Path $fw 'WPF\PresentationFramework.dll'),
    (Join-Path $fw 'WPF\WindowsBase.dll'),
    (Join-Path $fw 'System.Xaml.dll'),
    (Join-Path $fw 'System.dll'),
    (Join-Path $fw 'System.Core.dll'),
    (Join-Path $fw 'System.Drawing.dll'),
    (Join-Path $fw 'System.Windows.Forms.dll')
)
foreach ($reference in $refs) {
    if (-not (Test-Path -LiteralPath $reference -PathType Leaf)) {
        throw "Reference assembly not found: $reference"
    }
}

New-Item -ItemType Directory -Force -Path $bin | Out-Null

# Каждый аргумент передаётся отдельно; кавычки нужны только для путей с пробелами.
$compilerArgs = @(
    '/nologo',
    '/optimize+',
    '/target:winexe',
    '/codepage:65001',
    '/platform:anycpu',
    "/win32icon:`"$ico`"",
    "/win32manifest:`"$manifest`"",
    "/out:`"$out`""
)
foreach ($reference in $refs) {
    $compilerArgs += "/r:`"$reference`""
}
foreach ($sourceFile in $sourceFiles) {
    $compilerArgs += "`"$($sourceFile.FullName)`""
}

& $csc @compilerArgs
if ($LASTEXITCODE -ne 0) { throw "compile failed: $LASTEXITCODE" }

if (-not [string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
    if ([string]::IsNullOrWhiteSpace($SignToolPath)) {
        throw 'Pass -SignToolPath with the full path to signtool.exe when signing.'
    }
    if (-not (Test-Path -LiteralPath $SignToolPath -PathType Leaf)) {
        throw "signtool.exe not found: $SignToolPath"
    }
    & $SignToolPath sign /sha1 $CertificateThumbprint /fd sha256 "`"$out`""
    if ($LASTEXITCODE -ne 0) { throw "signing failed: $LASTEXITCODE" }
    Write-Output 'Authenticode signature applied.'
}
else {
    Write-Output 'warning: Authenticode signing was not requested; verify the SHA-256 before distribution.'
}

$hash = Get-FileHash -LiteralPath $out -Algorithm SHA256
Write-Output ("built: " + $out + " " + (Get-Item -LiteralPath $out).Length + " bytes")
Write-Output ("sha256: " + $hash.Hash)
