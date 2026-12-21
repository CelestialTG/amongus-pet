$src = Join-Path $PSScriptRoot 'AmongUsPet.cs'
$ico = Join-Path $PSScriptRoot 'amongus.ico'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $bin | Out-Null
$out = Join-Path $bin 'AmongUsPet.exe'
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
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
$refArgs = ($refs | ForEach-Object { '/r:"' + $_ + '"' }) -join ' '
$argLine = '/nologo /optimize+ /target:winexe /codepage:65001 /win32icon:"' + $ico + '" /out:"' + $out + '" /platform:anycpu ' + $refArgs + ' "' + $src + '"'
$p = Start-Process -FilePath $csc -ArgumentList $argLine -Wait -NoNewWindow -PassThru
if ($p.ExitCode -ne 0) { throw "compile failed: $($p.ExitCode)" }
Write-Output ("built: " + $out + " " + (Get-Item $out).Length + " bytes")
