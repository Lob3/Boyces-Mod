#Requires -Version 7.0
# Exercise the production clone controller and Unity vector math in a simulated arena.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$harness = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'DoubleTeamHarness.cs') -Raw
foreach ($file in 'DoubleTeam.cs', 'DecoyShuriken.cs', 'WaterShuriken.cs') {
    $source = Get-Content -LiteralPath (Join-Path $PSScriptRoot "../Source/$file") -Raw
    $root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot()
    foreach ($node in $root.DescendantNodes()) {
        if ($node.GetType().Name -eq 'ClassDeclarationSyntax') {
            $name = $node.Identifier.ValueText
            if ($name -in 'DoubleTeamPower','DecoyCombat','DecoyShuriken') {
                $harness = $harness.Replace("/* $name */", $node.ToString())
            }
        } elseif ($node.GetType().Name -eq 'VariableDeclaratorSyntax' -and $node.Identifier.ValueText -ceq 'PrimaryDamage') {
            $harness = $harness.Replace('/* PrimaryDamage */', $node.Parent.Parent.ToString())
        }
    }
}
Add-Type -TypeDefinition $harness -ReferencedAssemblies $refs
[DoubleTeamTests]::Verify()
