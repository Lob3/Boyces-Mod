#Requires -Version 7.0
# Run both real skill states and build the laser meshes without starting Unity.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '../Source'
$harness = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'BeamHarness.cs')
$harness = $harness.Replace('/* rules */', (Get-Content -Raw -LiteralPath (Join-Path $src 'Balance.cs')))
foreach ($file in 'Skills.cs', 'HyperBeamLaser.cs') {
    $source = Get-Content -Raw -LiteralPath (Join-Path $src $file)
    $nodes = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot().DescendantNodes()
    foreach ($name in $(if ($file -eq 'Skills.cs') { 'HyperBeam', 'SecondaryBeam', 'DragonPulse' } else { 'BuildMesh' })) {
        $member = $nodes | Where-Object { $_.GetType().Name -in 'ClassDeclarationSyntax', 'MethodDeclarationSyntax' -and $_.Identifier.ValueText -eq $name }
        $harness = $harness.Replace("/* $name */", $member.ToString())
    }
}
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
Add-Type -TypeDefinition $harness -ReferencedAssemblies $refs
[BeamTests]::Run()
