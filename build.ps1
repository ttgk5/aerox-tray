$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path $compiler)) { throw '.NET Framework C# compiler not found.' }
New-Item -ItemType Directory -Force -Path 'build' | Out-Null
& $compiler /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 /out:build\AeroxTray.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll Program.cs MainForm.cs DeviceService.cs HidTransport.cs AeroxProtocol.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host 'Built build\AeroxTray.exe'
