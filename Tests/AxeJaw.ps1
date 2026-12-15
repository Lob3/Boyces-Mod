#Requires -Version 7.0
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2',[string]$Samples='')
$ErrorActionPreference = 'Stop'
if($Samples){$Samples=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Samples)}
$core=Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null=[Reflection.Assembly]::LoadFrom($core)
$refs=@($core)+@(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll'|ForEach-Object FullName)
$source=(Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/AxeJaw.cs')).Replace('Quaternion.Euler(','Euler(')
$balance=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Balance.cs')
$test=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'AxeJawHarness.cs')
Add-Type -TypeDefinition ('using UnityEngine;'+$balance+$source.Replace('using UnityEngine;','')+$test) -ReferencedAssemblies $refs
[SkyTrio.DrakeRig]::Verify((Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../Models/Haxorus.bin')).Path,$Samples)
