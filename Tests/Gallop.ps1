#Requires -Version 7.0
# Run the production gait with managed transforms and the baked Arceus skeleton.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2',
      [string]$Samples = '')
$ErrorActionPreference = 'Stop'
if ($Samples) { $Samples = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Samples) }
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Gallop.cs')
$test = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'GallopHarness.cs')
Add-Type -TypeDefinition ($source.Replace('Quaternion.Euler(', 'Euler(') + $test) -ReferencedAssemblies $refs
[SkyTrio.DrakeRig]::Verify((Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../Models/Arceus.bin')).Path, $Samples)
