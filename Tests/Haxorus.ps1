#Requires -Version 7.0
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference='Stop'
$core=Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null=[Reflection.Assembly]::LoadFrom($core)
$refs=@($core)+@(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll'|ForEach-Object FullName)
$source=foreach($file in 'Balance.cs','Haxorus.cs'){
    $src=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "../Source/$file")
    $root=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($src).GetRoot()
    foreach($node in $root.Members[0].Members){$node.ToString()}
}
$code=($source -join [Environment]::NewLine).Replace('private void OnEnable','public void OnEnable').Replace('private void OnDisable','public void OnDisable')
$test=Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'HaxorusHarness.cs')
Add-Type -TypeDefinition ($test.Replace('/* code */',$code)) -ReferencedAssemblies $refs
[HaxorusTests]::Run()
