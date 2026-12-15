# Optional PowerShell 7 check of the compiled visual geometry. Uses only local
# managed assemblies. No Unity player, rendering, model files or network required.
param(
    [Parameter(Mandatory)][string]$GameDir,
    [string]$OutDir = (Join-Path $PSScriptRoot '..\dist')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$plugin = Join-Path $OutDir 'BoycesMod.dll'
$null = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $core).Path)
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $plugin).Path)
$type = $assembly.GetType('SkyTrio.EvolutionGeometry',$true)
$shape = [Activator]::CreateInstance($type,$true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$build = $type.GetMethod('Build',$flags)
$points = $type.GetField('points',$flags).GetValue($shape)
$colors = $type.GetField('colors',$flags).GetValue($shape)
$coords = $type.GetField('uv',$flags).GetValue($shape)
$indices = $type.GetField('indices',$flags).GetValue($shape)
$peak = 0
for ($i=0; $i -le 540; $i++) {
    $t = [float]($i/120)
    $null = $build.Invoke($shape,@($t))
    $n = $points.Count
    if ($n -ne $colors.Count -or $n -ne $coords.Count -or $indices.Count % 3 -ne 0) {
        throw "Inconsistent mesh buffers at $t seconds."
    }
    if (($t -gt .2 -and $t -lt 4.36 -and !$n) -or ($t -ge 4.36 -and $n)) {
        throw "Unexpected effect visibility at $t seconds."
    }
    if ($n -gt 65535) { throw 'Exceeded the 16-bit mesh index limit.' }
    $peak = [Math]::Max($peak,$n)
    foreach ($p in $points) {
        if (!($p.sqrMagnitude -le 36)) { throw "Invalid or out-of-bounds vertex at $t seconds." }
    }
    foreach ($index in $indices) {
        if ($index -lt 0 -or $index -ge $n) { throw "Invalid triangle at $t seconds." }
    }
}
# Sample the shell alone. It should pass through a white flash and a
# dark reflective phase before the facets fly apart on reveal.
$shell = $type.GetMethod('Shell',$flags)
foreach ($time in 1.49,2.02,2.94,3.6) {
    $null = $build.Invoke($shape,@([float]0))
    $null = $shell.Invoke($shape,@([float]$time))
    if ($time -ge 3.6) {
        if ($points.Count) { throw 'Shell fragments survived the reveal' }
        continue
    }
    $white = $dark = $gold = $outer = 0
    for ($j=0; $j -lt $points.Count; $j++) {
        $color = $colors[$j]
        if ($color.a -lt 64) { continue }
        if ($color.r -gt 225 -and $color.g -gt 230 -and $color.b -gt 240) { $white++ }
        if ($color.r -lt 90 -and $color.g -lt 50 -and $color.b -lt 120) { $dark++ }
        if ($color.r -gt 195 -and $color.g -gt 106 -and $color.b -lt 150) { $gold++ }
        if ($points[$j].sqrMagnitude -gt 2.25) { $outer++ }
    }
    if ($time -lt 1.5 -and ($white -lt 1000 -or $outer)) { throw 'Missing white shell' }
    if ($time -eq 2.02 -and ($dark -lt 300 -or $gold -lt 5 -or $outer)) { throw 'Missing dark crystal or gold reflections' }
    if ($time -gt 2.65 -and $outer -lt 300) { throw 'Shell did not break apart' }
}
# Isolate the emblem from the light shell. Measure its rise, its spectral
# colours and the fade before camera release on the actual compiled mesh.
$emblem = $type.GetMethod('Emblem',$flags)
$previousY = 0
foreach ($sample in 2.99,3.15,3.4,3.8,4.34,4.37) {
    $null = $build.Invoke($shape,@([single]0))
    $null = $emblem.Invoke($shape,@([single]$sample))
    if ($sample -le 3 -or $sample -ge 4.36) {
        if ($points.Count) {throw 'Emblem leaked outside the reveal'}
        continue
    }
    $red = $blue = $green = $false
    $lo = [double]::PositiveInfinity
    $hi = [double]::NegativeInfinity
    for ($j=0; $j -lt $points.Count; $j++) {
        $p=$points[$j]
        $lo=[Math]::Min($lo,[double]$p.y)
        $hi=[Math]::Max($hi,[double]$p.y)
        $c=$colors[$j]
        if ($c.r -gt 220 -and $c.g -lt 100) { $red=$true }
        if ($c.b -gt 220 -and $c.r -lt 120) { $blue=$true }
        if ($c.g -gt 220 -and $c.r -lt 120) { $green=$true }
    }
    $middle=($lo+$hi)*.5
    if (!$red -or !$green -or !$blue -or $middle -le $previousY -or $hi -gt .84) {
        throw "Invalid floating emblem at $sample seconds"
    }
    $previousY=$middle
}
Write-Output "Verified floating emblem timing, colours and rise, plus 541 Mega Evolution mesh samples at 120 Hz. Peak vertex count $peak."
