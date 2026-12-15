#Requires -Version 7.0
# Test the actual state using Unity's vector maths and a simulated physics world.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '../Source'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
function Read-AscentType([string]$file, [string]$name) {
    $source = Get-Content -LiteralPath (Join-Path $src $file) -Raw
    $root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot()
    $nodes = @($root.DescendantNodes() | Where-Object { $_.GetType().Name -eq 'ClassDeclarationSyntax' -and $_.Identifier.ValueText -ceq $name })
    if ($nodes.Count -ne 1) { throw "Expected one $name in $file." }
    $nodes[0].ToString()
}
$landing = Read-AscentType 'Rayquaza.cs' 'AscentLanding'
$skill = Read-AscentType 'Rayquaza.cs' 'AscentSkillDef'
$state = Read-AscentType 'Rayquaza.cs' 'DragonAscent'
$balance = Read-AscentType 'Balance.cs' 'Balance'
$harness = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'AscentHarness.cs') -Raw
Add-Type -TypeDefinition ($harness.Replace('/* skill */',$skill).Replace('/* state */',$state).Replace('/* landing */',$landing).Replace('/* balance */',$balance)) -ReferencedAssemblies $refs
[AscentTests]::Verify()
