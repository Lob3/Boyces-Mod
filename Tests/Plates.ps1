#Requires -Version 7.0
# Test the real mesh and pose math without starting Unity or loading a save.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Arceus.cs')
$root = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source).GetRoot()
$layout = ($root.DescendantNodes() | Where-Object {
    $_.GetType().Name -eq 'ClassDeclarationSyntax' -and $_.Identifier.ValueText -eq 'HaloLayout'
}).ToString()
$colors = $source.Substring($source.IndexOf('private static readonly int[] Hues'))
$colors = $colors.Substring(0, $colors.IndexOf(';') + 1)
$shape = $source.Substring($source.IndexOf('var points = new List<Vector3>()'))
$shape = $shape.Substring(0, $shape.IndexOf('var triangles ='))
$tests = @"
using System;
using System.Collections.Generic;
using UnityEngine;
public static class PlateTests
{
    $layout
    $colors
    static void Check(bool ok, string error) { if (!ok) throw new Exception(error); }
    public static void Run()
    {
        Vector3[] tablet, vertices;
        $shape
        Check(Hues.Length == 17 && indices.Count == 320 * 3, "Plate count or topology");
        Check(HaloLayout.CenterHeight(2, 0) == 1.34f, "Airborne centering");
        float spacing = Mathf.Cos(2 * Mathf.PI / Hues.Length);
        for (int frame = 0; frame <= 900; frame++)
        {
            float t = frame / 30f;
            HaloLayout.Arrange(t, tablet, vertices);
            Vector3 last = Vector3.zero;
            for (int i = 0; i < Hues.Length; i++)
            {
                int k = i * tablet.Length;
                Vector3 inner = (vertices[k] + vertices[k+1] + vertices[k+8] + vertices[k+9]) * .25f;
                Vector3 outer = (vertices[k+4] + vertices[k+5] + vertices[k+12] + vertices[k+13]) * .25f;
                Vector3 center = (outer + inner) * .5f;
                Check(Mathf.Abs(center.z) < .0001f, "Not upright");
                if (i > 0) Check(Mathf.Abs(Vector3.Dot(last, center.normalized) - spacing) < .0001f, "Uneven spacing");
                last = center.normalized;
                if (t >= .72f)
                {
                    Check(Mathf.Abs(center.magnitude - 1.55f) < .0001f, "Radius");
                    Check(Vector3.Dot(last, outer - inner) > .449f, "Long axis must point outward");
                    Check((vertices[k+4] - vertices[k+5]).magnitude > (vertices[k] - vertices[k+1]).magnitude, "Taper");
                }
            }
            foreach (float slope in new float[] { -.7f, 0, .7f })
            {
                float h = HaloLayout.CenterHeight(0, slope);
                foreach (Vector3 p in vertices) Check(p.y + h + slope * p.x > .04f, "Rim below terrain");
            }
        }
        Console.WriteLine("PASS 17 Multitype plates, 901 poses over 30s, radial alignment, spacing, taper and ground clearance");
    }
}
"@
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
Add-Type -TypeDefinition $tests -ReferencedAssemblies $refs
[PlateTests]::Run()
