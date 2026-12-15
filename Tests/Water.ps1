#Requires -Version 7.0
# Run both production skill states, the flight loop and the mesh generator
# against a small deterministic game world and the installed Unity math types.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$code = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'WaterHarness.cs') -Raw
foreach ($file in 'WaterShuriken', 'Skills', 'TorrentFX', 'NinjaMelee', 'NinjaTransfer') {
    $src = Get-Content -LiteralPath (Join-Path $PSScriptRoot "../Source/$file.cs") -Raw
    $root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($src).GetRoot()
    foreach ($node in $root.DescendantNodes()) {
        if ($node.GetType().Name -ne 'ClassDeclarationSyntax') { continue }
        $marker = '/* ' + $node.Identifier.ValueText + ' */'
        if (!$code.Contains($marker)) { continue }
        # Allow direct harness calls to MonoBehaviour lifecycle methods.
        $class = $node.ToString().Replace('private void ', 'internal void ')
        $code = $code.Replace($marker, $class)
    }
}
Add-Type -TypeDefinition $code -ReferencedAssemblies $refs
[WaterTests]::Verify()
