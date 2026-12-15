#Requires -Version 7.0
# Run in a fresh PowerShell 7 process. No game files or external test packages needed.
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '../Source'
$harness = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'ArceusHarness.cs') -Raw

# Use PowerShell's Roslyn parser to compile the production states and enemy filter
# verbatim. This excludes only their Unity renderer and unrelated state dependencies.
function Read-Declaration([string]$file, [string]$kind, [string]$name) {
    $source = Get-Content -LiteralPath (Join-Path $src $file) -Raw
    $root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot()
    $nodes = @($root.DescendantNodes() | Where-Object { $_.GetType().Name -eq $kind -and $_.Identifier.ValueText -ceq $name })
    if ($nodes.Count -ne 1) { throw "Expected one $name in $file." }
    $nodes[0].ToString()
}
$states = foreach ($name in 'JudgementDay','ArceusDash') {
    Read-Declaration 'Arceus.cs' 'ClassDeclarationSyntax' $name
}
$spirit = Read-Declaration 'ArceusSpirit.cs' 'ClassDeclarationSyntax' 'ArceusSpirit'
$states += $spirit.Substring(0,$spirit.IndexOf('private void OnGUI')).Replace('private void FixedUpdate','public void FixedUpdate').Replace('private void Awake','public void Awake') + '}'
$enemy = Read-Declaration 'Skills.cs' 'MethodDeclarationSyntax' 'IsEnemy'
$code = $harness.Replace('/* enemy filter */',$enemy).Replace('/* states */',($states -join [Environment]::NewLine))
Add-Type -TypeDefinition $code
[ArceusTests]::Verify()
