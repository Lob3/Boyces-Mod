#Requires -Version 7.0
# Run the two production meteor states against a deterministic set of live bodies.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$skills = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Skills.cs')
$types = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($skills).GetRoot().Members[0].Members
$code = foreach ($type in $types) {
    if ($type.Identifier.ValueText -in 'DracoMeteor','PrimaryMeteor') { $type.ToString() }
    if ($type.Identifier.ValueText -eq 'StormSkill') {
        # Keep the base state, omitting only the unrelated raycast and blast helpers.
        'public abstract class StormSkill : BaseState {'
        foreach ($member in $type.Members) {
            if ($member.Identifier.ValueText -notin 'VisibleDistance','Blast') { $member.ToString() }
        }
        '}'
    }
}
$balance = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Balance.cs')
$mock = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'MeteorHarness.cs')
Add-Type -TypeDefinition ($mock.Replace('/* skills */',($code -join [Environment]::NewLine)) + $balance.Replace('using System;','')) -ReferencedAssemblies $refs
[SkyTrio.MeteorTests]::Run()
