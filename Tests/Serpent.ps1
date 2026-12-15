#Requires -Version 7.0
# Pose the two shipped skeletons without invoking any native Unity transforms.
param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2',
    [string]$Samples = ''
)
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Serpent.cs')
foreach ($method in 'Euler','Inverse','LookRotation','Slerp') {
    $source = $source.Replace("Quaternion.$method(", "$method(")
}
$balance = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Balance.cs')
$test = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'SerpentHarness.cs')
Add-Type -TypeDefinition ($source + $balance.Replace('using System;','') + $test) -ReferencedAssemblies $refs
[SkyTrio.DrakeRig]::Verify((Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../Models')).Path, $Samples)
