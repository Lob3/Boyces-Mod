[CmdletBinding()]
param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2',
    [string]$BepInEx = '',
    [string]$Compiler = '',
    [string]$Python = 'python',
    [string]$OutDir = (Join-Path $PSScriptRoot 'dist')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$managed = Join-Path $GameDir 'Risk of Rain 2_Data\Managed'
if (!(Test-Path -LiteralPath (Join-Path $managed 'RoR2.dll'))) { throw 'Pass -GameDir with your Risk of Rain 2 folder.' }
if (!$Compiler) {
    $vs = @((Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio'),
            (Join-Path $env:ProgramFiles 'Microsoft Visual Studio'))
    $Compiler = Get-ChildItem -Path ($vs | ForEach-Object { Join-Path $_ '*\*\MSBuild\Current\Bin\Roslyn\csc.exe' }) -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (!$Compiler) { throw 'Pass -Compiler with the path to Roslyn csc.exe from Visual Studio 2022 or later.' }
if (!$BepInEx) {
    $BepInEx = @((Join-Path $GameDir 'BepInEx\core\BepInEx.dll'),
       (Join-Path $env:USERPROFILE 'Downloads\bepinex.baselib.5.4.21.nupkg'),
       (Join-Path $env:USERPROFILE '.nuget\packages\bepinex.baselib\5.4.21\lib\netstandard2.0\BepInEx.dll')) |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$BepInEx) { throw 'Supply -BepInEx with a BepInEx 5 DLL or official BepInEx.BaseLib 5.4.21 NuGet package.' }
$BepInEx = (Resolve-Path -LiteralPath $BepInEx).Path
$null = New-Item -ItemType Directory -Force -Path $OutDir
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path
$build = Join-Path $OutDir 'intermediate'
$null = New-Item -ItemType Directory -Force -Path $build
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ($BepInEx.EndsWith('.nupkg')) {
    if ((Get-FileHash -LiteralPath $BepInEx -Algorithm SHA256).Hash -ne '5FC1E42E0273E0A74D3F99B81944B5BF1C887CBBA70893BF8E90D5F1D8CD8DAE') {
        throw 'Expected the official BepInEx.BaseLib 5.4.21 package. Alternatively pass a local BepInEx.dll.'
    }
    $archive = [IO.Compression.ZipFile]::OpenRead($BepInEx)
    try {
        $BepInEx = Join-Path $build 'BepInEx.dll'
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('lib/netstandard2.0/BepInEx.dll'),$BepInEx,$true)
    } finally { $archive.Dispose() }
}
$refName = [Reflection.AssemblyName]::GetAssemblyName($BepInEx)
if ($refName.Name -ne 'BepInEx' -or $refName.Version.Major -ne 5) { throw "Incompatible loader reference $refName" }
Write-Output ("Building against " + $refName.FullName + " and game SHA256 " + (Get-FileHash (Join-Path $managed 'RoR2.dll')).Hash)
$manifest = Join-Path $PSScriptRoot 'manifest.json'
$version = (Get-Content -Raw -LiteralPath $manifest | ConvertFrom-Json).version_number
$art = Join-Path $PSScriptRoot 'Art'
$models = Join-Path $PSScriptRoot 'Models'
$assets = @{}
foreach ($species in 'Dragonite','Rayquaza','Mega','Arceus','Haxorus','Greninja','Ash') {
    $assets["$species.bin"] = Join-Path $models "$species.bin"
    $assets["$($species)Portrait.png"] = Join-Path $art "$species.png"
}
foreach ($icon in Get-ChildItem -LiteralPath (Join-Path $art 'Icons') -File -Filter '*.png') {
    $assets.Add($icon.Name, $icon.FullName)
}
foreach ($cue in 'Ascent','Blast','Evolution','Meteor') {
    $assets["$cue.wav"] = Join-Path $PSScriptRoot "Audio\$cue.wav"
}
$resources = foreach ($name in ($assets.Keys | Sort-Object)) {
    $path = $assets[$name]
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing resource: $path" }
    "/resource:$path,$name"
}
$test = Join-Path $build 'Rules.exe'
& $Compiler /nologo /langversion:latest /t:exe "/out:$test" (Join-Path $PSScriptRoot 'Source\Balance.cs') (Join-Path $PSScriptRoot 'Tests\Rules.cs')
if ($LASTEXITCODE) { throw 'Test compilation failed.' }
& $test
if ($LASTEXITCODE) { throw 'Rule tests failed.' }

$refs = Get-ChildItem -LiteralPath $managed -Filter '*.dll' | Where-Object {
    $_.Name -match '^(Unity|RoR2|System|mscorlib|netstandard|HG|com\.unity|LegacyResources|ModLoader|Kinematic|Zio|AsyncManagement|SimpleJSON)'
} | ForEach-Object { '/r:' + $_.FullName }
$sources = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Source') -Filter '*.cs' -File | Sort-Object Name).FullName
# Stage the release until both the DLL and the archive have passed validation.
$output = Join-Path $build 'BoycesMod.dll'
& $Compiler /nologo /noconfig /nostdlib+ /langversion:latest /t:library /optimize+ /deterministic+ /warnaserror+ /codepage:65001 "/out:$output" "/r:$BepInEx" @refs @resources @sources
if ($LASTEXITCODE) { throw 'Plugin compilation failed.' }
$assembly = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($output))
if ($assembly.GetName().Name -cne 'BoycesMod' -or $assembly.GetName().Version.ToString(3) -ne $version) {
    throw 'Assembly identity does not match the package manifest.'
}
if ($assembly.GetManifestResourceNames().Length -ne $assets.Count) { throw 'Unexpected embedded resource count.' }
foreach ($name in $assets.Keys) {
    $stream = $assembly.GetManifestResourceStream($name)
    if (!$stream) { throw "Missing embedded resource: $name" }
    try {
        $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
        if ($hash -ne (Get-FileHash -LiteralPath $assets[$name] -Algorithm SHA256).Hash) {
            throw "Embedded resource differs from source: $name"
        }
    } finally { $stream.Dispose() }
}
Write-Output "Verified all $($assets.Count) embedded resource names and SHA256 hashes."
$package = Join-Path $build "BoycesMod-$version.zip"
$archive = [IO.Compression.ZipArchive]::new([IO.File]::Create($package), [IO.Compression.ZipArchiveMode]::Create)
try {
    $entries = @{
        'plugins/BoycesMod/BoycesMod.dll' = $output
        'icon.png' = (Join-Path $art 'icon.png')
        'manifest.json' = $manifest
        'README.md' = (Join-Path $PSScriptRoot 'README.md')
        'CREDITS.md' = (Join-Path $PSScriptRoot 'CREDITS.md')
    }
    foreach ($name in ($entries.Keys | Sort-Object)) {
        $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$entries[$name],$name)
    }
} finally { $archive.Dispose() }
& $Python -B (Join-Path $PSScriptRoot 'Tests\package.py') $package $GameDir
if ($LASTEXITCODE) { throw 'Package validation failed.' }
Copy-Item -LiteralPath $output,$package -Destination $OutDir -Force
Write-Output "Built $(Join-Path $OutDir "BoycesMod-$version.zip")"
