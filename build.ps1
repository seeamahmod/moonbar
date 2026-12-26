# Copyright (c) 2026 Seeam Ahmod. Released under the MIT License, see LICENSE.
# Builds dist\Moonbar.exe with the C# compiler that ships inside Windows. Nothing to install.
#   build.ps1                        just build
#   build.ps1 -Install F:\Moonbar    build, then copy it there (quit Moonbar first)
param([string]$Install)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $md = "$env:WINDIR\System32\WinMetadata"
if (-not (Test-Path "$root\assets\moonbar.ico")) { & "$root\tools\make-icon.ps1" }
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
$refs = 'System.dll','System.Core.dll','System.Xml.dll','System.Data.dll','System.Xaml.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll','Microsoft.CSharp.dll','System.Runtime.dll','System.Runtime.InteropServices.WindowsRuntime.dll','System.Runtime.WindowsRuntime.dll','System.Threading.Tasks.dll','System.IO.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','WPF\UIAutomationTypes.dll','WPF\UIAutomationProvider.dll','WPF\UIAutomationClient.dll' | ForEach-Object { "/r:$fw\$_" }
$refs += 'Windows.Foundation.winmd','Windows.Media.winmd','Windows.Storage.winmd' | ForEach-Object { "/r:$md\$_" }
& "$fw\csc.exe" /nologo /noconfig /target:winexe /platform:x64 /optimize+ /warn:3 /nowarn:0649,0169,0414,1702,1701 "/out:$root\dist\Moonbar.exe" "/win32manifest:$root\app.manifest" "/win32icon:$root\assets\moonbar.ico" "/resource:$root\assets\icons.txt,icons.txt" "/resource:$root\assets\moonbar.ico,moonbar.ico" $refs "$root\src\*.cs"
if ($LASTEXITCODE) { throw 'Build failed' }
"Built $root\dist\Moonbar.exe ($([math]::Round((Get-Item "$root\dist\Moonbar.exe").Length/1KB)) KB)"
if ($Install) { New-Item -ItemType Directory -Force $Install | Out-Null; Copy-Item "$root\dist\Moonbar.exe" $Install -Force; "Installed to $Install" }
