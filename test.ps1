$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path $csc)) { throw '.NET Framework C# compiler not found.' }
$out = Join-Path $env:TEMP 'AeroxProtocolTests.exe'
& $csc /nologo /target:exe /codepage:65001 /out:$out /main:ProtocolTests /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll tests\ProtocolTests.cs MainForm.cs AeroxProtocol.cs DeviceService.cs HidTransport.cs
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $out
if ($LASTEXITCODE -ne 0) { throw 'Protocol tests failed.' }
