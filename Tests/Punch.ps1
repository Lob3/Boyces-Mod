#Requires -Version 7.0
# Exercise the production ThunderPunch state against simple stationary colliders.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '../Source'
$source = Get-Content -Raw -LiteralPath (Join-Path $src 'Skills.cs')
$nodes = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot().DescendantNodes()
$punch = ($nodes | Where-Object { $_.GetType().Name -eq 'ClassDeclarationSyntax' -and $_.Identifier.ValueText -eq 'ThunderPunch' }).ToString()
$filter = ($nodes | Where-Object { $_.GetType().Name -eq 'MethodDeclarationSyntax' -and $_.Identifier.ValueText -eq 'IsEnemy' }).ToString()
$balance = Get-Content -Raw -LiteralPath (Join-Path $src 'Balance.cs')
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$mock = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'PunchHarness.cs')
Add-Type -TypeDefinition ($mock.Replace('/* punch */',$punch).Replace('/* filter */',$filter).Replace('/* rules */',$balance)) -ReferencedAssemblies $refs
[PunchTests]::Run()
