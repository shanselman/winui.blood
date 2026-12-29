# Builds a sample or app for other people's PCs and puts it in publish\NAME, with the one file that
# Windows doesn't include. WinUI apps also need the Windows App Runtime: see docs/shipping.md.
#
#     .\scripts\publish.ps1 hello-winui
param([Parameter(Mandatory)][string]$Name)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$out = "publish\$Name"
New-Item -ItemType Directory -Force $out | Out-Null
blood build "$($Name.Replace('-', '_')).main" --release -o "$out\$Name.exe"
if ($LASTEXITCODE) { throw 'The build failed.' }

# Blood programs need VCRUNTIME140.dll. Visual Studio includes the copy that Microsoft lets you ship.
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$dll = & $vswhere -latest -products * -find 'VC\Redist\MSVC\*\x64\Microsoft.VC*.CRT\vcruntime140.dll' | Select-Object -Last 1
if (-not $dll) { throw 'vcruntime140.dll was not found. Add the C++ build tools in the Visual Studio Installer.' }
Copy-Item $dll $out
Get-ChildItem $out | Select-Object Name, Length
