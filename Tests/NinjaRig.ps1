#Requires -Version 7.0
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2',[string]$Samples='',[string]$DirectionalSamples='')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core)+@(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll'|ForEach-Object FullName)
$rig = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/NinjaRig.cs')
# Standalone substitutes for Unity's native quaternion functions.
$rig = $rig.Replace('Quaternion.Euler(','Euler(').Replace('Quaternion.Inverse(','Inverse(').Replace('Quaternion.Slerp(','Slerp(')
$test = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'NinjaRigHarness.cs')
Add-Type -TypeDefinition ($rig+$test) -ReferencedAssemblies $refs
if($Samples){$Samples=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Samples)}
if($DirectionalSamples){$DirectionalSamples=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($DirectionalSamples)}
[SkyTrio.DrakeRig]::Verify((Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../Models')).Path,$Samples,$DirectionalSamples)
