#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/BattleBond.cs')
$clock = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot().DescendantNodes() |
    Where-Object { $_.GetType().Name -eq 'ClassDeclarationSyntax' -and $_.Identifier.ValueText -ceq 'BondClock' }
$harness = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'BondHarness.cs')
Add-Type -TypeDefinition ($clock.ToString()+[Environment]::NewLine+$harness)
[BondTests]::Run()
