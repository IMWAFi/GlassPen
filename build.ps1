# Builds GlassPen.exe (WPF, .NET Framework 4.8 which ships with Windows 10/11) without Visual Studio :
# the Roslyn compiler and the .NET 4.8 reference assemblies are downloaded once from nuget.org into .tools\
#
#   powershell -ExecutionPolicy Bypass -File build.ps1
param([switch]$Debug)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$tools = Join-Path $root ".tools"
New-Item -ItemType Directory -Force $tools | Out-Null

function Get-NuGetPackage($id, $version, $dest) {
    if (Test-Path $dest) { return }
    $name = $id.ToLower()
    Write-Host "Downloading $id $version"
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$name/$version/$name.$version.nupkg" -OutFile "$dest.zip"
    Expand-Archive "$dest.zip" $dest
    Remove-Item "$dest.zip"
}
Get-NuGetPackage "Microsoft.Net.Compilers.Toolset" "4.14.0" (Join-Path $tools "roslyn")
Get-NuGetPackage "Microsoft.NETFramework.ReferenceAssemblies.net48" "1.0.3" (Join-Path $tools "refasm48")

$ref = Join-Path $tools "refasm48\build\.NETFramework\v4.8"
$refs = "mscorlib", "System", "System.Core", "System.Xaml", "WindowsBase", "PresentationCore", "PresentationFramework",
        "System.Drawing", "System.Windows.Forms" | ForEach-Object { "/reference:$ref\$_.dll" }
$out = Join-Path $root "bin"
New-Item -ItemType Directory -Force $out | Out-Null

$csc = Join-Path $tools "roslyn\tasks\net472\csc.exe"
$opt = if ($Debug) { "/debug+", "/define:DEBUG" } else { "/optimize+", "/debug:pdbonly" }
& $csc /nologo /noconfig /nostdlib+ /target:winexe /langversion:7.3 /codepage:65001 /utf8output $opt `
    "/out:$out\GlassPen.exe" "/win32icon:$root\assets\app.ico" "/win32manifest:$root\app.manifest" `
    $refs (Get-ChildItem (Join-Path $root "src") -Filter *.cs | ForEach-Object { $_.FullName })
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built $out\GlassPen.exe"
