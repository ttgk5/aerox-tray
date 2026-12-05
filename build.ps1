param([string]$OutputPath = 'build\AeroxTray.exe')
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (!(Test-Path $compiler)) { throw '.NET Framework C# compiler not found.' }
$outputDirectory = Split-Path -Parent $OutputPath
if ($outputDirectory) { New-Item -ItemType Directory -Force -Path $outputDirectory | Out-Null }
& $compiler /nologo /target:winexe /optimize+ /platform:anycpu /codepage:65001 "/out:$OutputPath" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll Program.cs MainForm.cs DeviceService.cs HidTransport.cs AeroxProtocol.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host "Built $OutputPath"
