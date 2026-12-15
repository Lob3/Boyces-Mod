#Requires -Version 7.0
# Run the actual NinjaMain state against a minimal stock jump and movement contract.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../Source/NinjaMain.cs') -Raw
$root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot()
$state = @($root.DescendantNodes() | Where-Object {
    $_.GetType().Name -eq 'ClassDeclarationSyntax' -and $_.Identifier.ValueText -ceq 'NinjaMain'
})
if ($state.Count -ne 1) { throw 'Expected one production NinjaMain state.' }
$mock = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'NinjaMainHarness.cs') -Raw
Add-Type -TypeDefinition ($mock.Replace('/* NinjaMain */', $state[0].ToString())) -ReferencedAssemblies $refs
[NinjaMainTests]::Verify()
