# Optional check in a fresh PowerShell 7 process. Resolves metadata only, outside Unity.
param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2',
    [string]$OutDir = (Join-Path $PSScriptRoot '..\dist'),
    [string]$BepInEx = ''
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$managed = Join-Path $GameDir 'Risk of Rain 2_Data\Managed'
if (!$BepInEx) {
    $BepInEx = @((Join-Path $OutDir 'intermediate\BepInEx.dll'),
                 (Join-Path $GameDir 'BepInEx\core\BepInEx.dll'),
                 (Join-Path $env:USERPROFILE '.nuget\packages\bepinex.baselib\5.4.21\lib\netstandard2.0\BepInEx.dll')) |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!$BepInEx) { throw 'Supply -BepInEx with the path to the loader DLL used to build BoycesMod.' }
$asms = @{}
foreach ($key in 'UnityEngine.CoreModule','UnityEngine','Unity.ResourceManager','Unity.Addressables',
         'UnityEngine.PhysicsModule','UnityEngine.AnimationModule','UnityEngine.AudioModule',
         'com.unity.multiplayer-hlapi.Runtime','KinematicCharacterController',
         'UnityEngine.ImageConversionModule','UnityEngine.UI','Unity.TextMeshPro','RoR2') {
    $asms[$key] = [Reflection.Assembly]::LoadFrom((Join-Path $managed "$key.dll"))
}
$loader = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $BepInEx).Path)
$plugin = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath (Join-Path $OutDir 'BoycesMod.dll')).Path)
$type = $plugin.GetType('SkyTrio.Plugin',$true)
if ($type.BaseType -ne $loader.GetType('BepInEx.BaseUnityPlugin',$true)) { throw 'Wrong plugin base' }
$metadata = $type.GetCustomAttributesData() | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' }
if ($metadata.ConstructorArguments[0].Value -cne 'uk.boyce.ror2.skytrio') { throw 'Wrong plugin ID' }
if ($metadata.ConstructorArguments[1].Value -cne "Boyce's Mod") { throw 'Wrong plugin name' }
$version = (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '..\manifest.json') | ConvertFrom-Json).version_number
if ($metadata.ConstructorArguments[2].Value -ne $version -or $plugin.GetName().Version.ToString(3) -ne $version) {
    throw 'Plugin, assembly and manifest versions must match.'
}
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance,DeclaredOnly'
foreach ($item in $plugin.GetTypes()) {
    foreach ($method in $item.GetMethods($flags)) { $null = $method.ToString() }
}
$bindings = @(
    @('com.unity.multiplayer-hlapi.Runtime','UnityEngine.Networking.NetworkIdentity','m_AssetId','UnityEngine.Networking.NetworkHash128'),
    @('RoR2','RoR2.GenericSkill','_skillFamily','RoR2.Skills.SkillFamily'),
    @('RoR2','RoR2.Run','ambientLevelCap','System.Int32'),
    @('RoR2','RoR2.ContentManagement.ContentPack','_identifier','System.String'),
    @('RoR2','RoR2.CharacterModel','mainSkinnedMeshRenderer','UnityEngine.SkinnedMeshRenderer')
)
foreach ($b in $bindings) {
    $t = $asms[$b[0]].GetType($b[1],$true)
    $field = $t.GetField($b[2],$flags)
    if (!$field -or $field.FieldType.FullName -ne $b[3]) { throw "Incompatible field $($b[1]).$($b[2])" }
}
$damage = $asms['RoR2'].GetType('RoR2.CharacterBody',$true).GetProperty('damage',$flags)
if (!$damage -or $damage.PropertyType -ne [single]) { throw 'Expected CharacterBody.damage to be a float.' }
$setter = $damage.GetSetMethod($true)
if (!$setter -or !$setter.IsPrivate -or $setter.IsStatic -or $setter.GetParameters().Length -ne 1 -or
    $setter.GetParameters()[0].ParameterType -ne [single]) {
    throw 'Expected a private instance setter for CharacterBody.damage.'
}
$run = $asms['RoR2'].GetType('RoR2.Run',$true)
$cap = $run.GetField('ambientLevelCap',$flags)
if (!$cap.IsStatic -or $cap.IsInitOnly -or $cap.IsLiteral) { throw 'Run.ambientLevelCap must be mutable and static.' }
foreach ($name in 'ambientLevel','ambientLevelFloor') {
    $expected = if ($name -eq 'ambientLevel') { [single] } else { [int] }
    $set = $run.GetProperty($name,$flags).GetSetMethod($true)
    if (!$set -or $set.IsStatic -or $set.GetParameters()[0].ParameterType -ne $expected) {
        throw "Unexpected Run.$name setter."
    }
}
$notify = $run.GetMethod('OnAmbientLevelUp',$flags)
if (!$notify -or $notify.IsStatic -or $notify.GetParameters().Length -or $notify.ReturnType -ne [void]) {
    throw 'Expected Run.OnAmbientLevelUp() to be a parameterless instance method.'
}
Write-Output 'Verified loader metadata, signatures, five fields, damage and ambient level setters, and level-up method.'
