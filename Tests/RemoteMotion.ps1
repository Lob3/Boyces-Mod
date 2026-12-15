#Requires -Version 7.0
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/RemoteMotion.cs')
$rig = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/DrakeRig.cs')
$late = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($rig).GetRoot().DescendantNodes() |
    Where-Object { $_.GetType().Name -eq 'MethodDeclarationSyntax' -and $_.Identifier.ValueText -ceq 'LateUpdate' }
$test = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'RemoteMotionHarness.cs')
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $test.Replace('/* LateUpdate */',$late.ToString())) -ReferencedAssemblies $refs
[SkyTrio.DrakeRig]::Verify()
