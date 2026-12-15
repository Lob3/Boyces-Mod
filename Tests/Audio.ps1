#Requires -Version 7.0
# Compile the production mixer and its WAV resources against an in-memory sink.
# No game installation, speaker or native audio driver is used.
param([string]$Compiler = '')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$Compiler) {
    $vs = @((Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Microsoft Visual Studio'),
            (Join-Path $env:ProgramFiles 'Microsoft Visual Studio'))
    $Compiler = Get-ChildItem -Path ($vs | ForEach-Object { Join-Path $_ '*\*\MSBuild\Current\Bin\Roslyn\csc.exe' }) -File -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (!$Compiler) { throw 'Pass -Compiler with the path to Roslyn csc.exe from Visual Studio 2022 or later.' }
$player = Join-Path $PSScriptRoot '../Source/RayAudio.cs'
$test = Join-Path $PSScriptRoot 'AudioHarness.cs'
$resources = foreach ($name in 'Ascent','Blast','Evolution','Meteor') {
    $file = Get-Item -LiteralPath (Join-Path $PSScriptRoot "../Audio/$name.wav")
    "/resource:$($file.FullName),$($file.Name)"
}
$exe = Join-Path ([IO.Path]::GetTempPath()) ("SkyTrio-Audio-" + [guid]::NewGuid().ToString('N') + '.exe')
try {
    & $Compiler /nologo /langversion:latest /t:exe /warnaserror+ /optimize+ "/out:$exe" @resources $player $test
    if ($LASTEXITCODE) { throw 'Audio harness compilation failed.' }
    & $exe
    if ($LASTEXITCODE) { throw 'Audio regression tests failed.' }
}
finally {
    if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe -Force }
}
