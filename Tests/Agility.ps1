#Requires -Version 7.0
# Run the production Agility state and stat listener against a simulated motor and server clock.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '../Source'
$source = Get-Content -Raw -LiteralPath (Join-Path $src 'Agility.cs')
$nodes = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot().DescendantNodes()
$mock = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'AgilityHarness.cs')
foreach ($name in 'Agility', 'AgilityPower') {
    $type = @($nodes | Where-Object {
        $_.GetType().Name -eq 'ClassDeclarationSyntax' -and $_.Identifier.ValueText -ceq $name
    })
    if ($type.Count -ne 1) { throw "Expected one $name declaration in Agility.cs." }
    $mock = $mock.Replace("/* $name */", $type[0].ToString())
}
$balance = Get-Content -Raw -LiteralPath (Join-Path $src 'Balance.cs')
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
Add-Type -TypeDefinition ($mock.Replace('/* rules */', $balance)) -ReferencedAssemblies $refs
[AgilityTests]::Run()
