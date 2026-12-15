#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$ProfileZip = '',
    [string]$OutDir = '',
    [string]$Compiler = '',
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$work = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../work'))
$version = (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../manifest.json') | ConvertFrom-Json).version_number
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid manifest version.' }
$tag = $version.Replace('.', '')
if (!$ProfileZip) { $ProfileZip = Join-Path $work "share$tag/BoycesMod-$version-FullProfile.zip" }
$ProfileZip = (Resolve-Path -LiteralPath $ProfileZip).Path
if (!$OutDir) { $OutDir = Join-Path $work "release$tag" }
if ($Test) { $OutDir = Join-Path $work "test-installer$tag/$([IO.Path]::GetRandomFileName())" }
if (!$Compiler) {
    $search = @([Environment]::GetFolderPath('ProgramFilesX86'), $env:ProgramFiles) |
        ForEach-Object { Join-Path $_ 'Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe' }
    $Compiler = Get-ChildItem -Path $search -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (!$Compiler) { throw 'Pass -Compiler with the path to the Roslyn csc.exe in Visual Studio Build Tools.' }

$archive = [IO.Compression.ZipFile]::OpenRead($ProfileZip)
try {
    $root = "Boyces Coop $tag"
    foreach ($file in "$root/mods.yml", "$root/BepInEx/core/BepInEx.dll", "$root/winhttp.dll",
            "$root/BepInEx/plugins/Unknown-BoycesMod/BoycesMod/BoycesMod.dll", 'Third-party notices/Sources.txt') {
        if (!$archive.GetEntry($file)) { throw "Missing package file $file" }
    }
    $reader = [IO.StreamReader]::new($archive.GetEntry("$root/mods.yml").Open())
    try { $mods = $reader.ReadToEnd() } finally { $reader.Dispose() }
    if ([regex]::Matches($mods, '(?m)^  enabled: true\r?$').Count -ne 7) { throw 'Expected seven enabled mods.' }
    $reader = [IO.StreamReader]::new($archive.GetEntry("$root/BepInEx/plugins/Unknown-BoycesMod/manifest.json").Open())
    try { $local = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    if ($local.name -ne 'BoycesMod' -or $local.version_number -ne $version) { throw 'Incorrect mod version.' }
} finally { $archive.Dispose() }

$sha = (Get-FileHash -LiteralPath $ProfileZip -Algorithm SHA256).Hash
$build = [IO.Directory]::CreateDirectory((Join-Path $OutDir 'intermediate/setup')).FullName
$info = Join-Path $build 'Build.cs'
@"
using System.Reflection;
[assembly: AssemblyTitle("Boyce's Mod - co-op profile")]
[assembly: AssemblyProduct("Boyce's Mod")]
[assembly: AssemblyVersion("$version.0")]
internal static class Build {
    internal const string Version = "$version";
    internal const string Profile = "$root";
    internal const string Sha256 = "$sha";
}
"@ | Set-Content -Encoding utf8NoBOM -LiteralPath $info

# Store the existing 256px PNG as a single PNG-compressed Windows icon.
$png = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot '../Art/icon.png'))
$icon = Join-Path $build 'Setup.ico'
$writer = [IO.BinaryWriter]::new([IO.File]::Create($icon))
try {
    $writer.Write([byte[]](0,0,1,0,1,0,0,0,0,0,1,0,32,0))
    $writer.Write([int]$png.Length)
    $writer.Write([int]22)
    $writer.Write($png)
} finally { $writer.Dispose() }
$runtime = Join-Path $env:windir 'Microsoft.NET/Framework/v4.0.30319'
$refs = 'mscorlib','System','System.Core','System.IO.Compression','System.Drawing','System.Windows.Forms' |
    ForEach-Object { '/r:' + (Join-Path $runtime "$_.dll") }
$flags = '/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+','/warnaserror+','/codepage:65001'
$exe = Join-Path $build "BoycesMod-$version-Setup.exe"
& $Compiler @flags @refs /target:winexe "/out:$exe" "/win32icon:$icon" "/resource:$ProfileZip,profile.zip" $info `
    (Join-Path $PSScriptRoot 'ProfileInstaller.cs') (Join-Path $PSScriptRoot 'Setup.cs')
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe))
$stream = $assembly.GetManifestResourceStream('profile.zip')
try {
    if ((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $sha) { throw 'Embedded profile mismatch.' }
} finally { $stream.Dispose() }
if ($Test) {
    $runner = Join-Path $build 'Test.exe'
    & $Compiler @flags @refs /target:exe "/r:$exe" "/out:$runner" (Join-Path $PSScriptRoot 'Tests.cs')
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    & $runner $OutDir $root
    if ($LASTEXITCODE) { throw 'Installer tests failed.' }
} else {
    Copy-Item -LiteralPath $exe -Destination $OutDir -Force
    Get-FileHash -LiteralPath (Join-Path $OutDir (Split-Path $exe -Leaf)) -Algorithm SHA256 | Format-List Path,Hash
}
