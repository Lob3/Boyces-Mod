#Requires -Version 7.0
# Run in a fresh PowerShell process. No game DLLs or Unity runtime needed.
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/EndlessProgress.cs')
$tests = @'
namespace SkyTrio
{
    public static class EndlessTests
    {
        static int checks;
        static void Require(bool ok, string message)
        {
            if (!ok) throw new System.Exception(message);
            checks++;
        }

        static void Tier(float level, int expected, float fraction, int segments = 9, float width = 3)
        {
            int n = EndlessProgress.Tier(level,segments,width,out float p);
            Require(n==expected && p>=0 && p<1 && System.Math.Abs(p-fraction)<.000001f,
                $"Level {level}, {segments} segments of {width}: got tier {n} + {p}, expected {expected} + {fraction}");
        }

        static void Tower(float coefficient, float expected)
        {
            float level = EndlessProgress.TowerLevel(coefficient);
            Require(level>=1 && level<=EndlessProgress.SafeLevel &&
                System.Math.Abs(level-expected)<=.001f,
                $"Tower coefficient {coefficient}: got level {level}, expected {expected}");
        }

        public static void Run()
        {
            Tier(1,0,0);
            Tier(27.999f,0,0);
            Tier(28,1,0);
            Tier(29.5f,1,.5f);
            Tier(31,2,0);
            Tier(99,24,2f/3);
            Tier(100,25,0);
            Tier(9999,3324,2f/3);
            Tier(10000,3325,0);
            Tier(11,1,0,4,2.5f);
            Tier(14.125f,2,.25f,4,2.5f);
            foreach (float bad in new[]{0f,-1f,float.NaN,float.NegativeInfinity,float.PositiveInfinity})
            {
                Tier(bad,0,0);
                Tier(100,0,0,9,bad);
            }
            Tier(100,0,0,0);
            Tier(100,0,0,-1);

            // Identical snapshots must agree even if one peer joined late
            // or started a fresh run while the other kept updating the HUD.
            for (int tick=0;tick<=40000;tick+=37)
            {
                float level = 28+tick*.25f;
                int host = EndlessProgress.Tier(level,9,3,out float hp);
                Tier(1,0,0);
                int peer = EndlessProgress.Tier(level,9,3,out float pp);
                Require(host==peer && hp==pp && peer==1+tick/12 && pp>=0 && pp<1 &&
                    System.Math.Abs(pp-tick%12/12f)<.000001f,$"Replay diverged at level {level}");
            }

            // Near Int32.MaxValue a float step spans 128 levels. Subtraction
            // and division in single precision would lose the offset or fill.
            int max = EndlessProgress.SafeLevel;
            Require(max==2147483520 && checked((int)(float)max)==max,"Unsafe maximum level");
            Tier(max,715827831,2f/3);
            Tier(max,max-1,0,1,1);
            Tier(max,int.MaxValue,0,1,.25f);
            // A fractional fill a hair below 1 must stay below 1 after rounding.
            Tier(134217728,1,.99999994f,1,67108864);
            Tier(28,1,0);

            Tower(float.NegativeInfinity,1);
            Tower(float.NaN,1);
            Tower(0,1);
            Tower(1,1);
            Tower(1.165f,1.5f);
            Tower(9.91f,28);
            Tower(33.67f,100);
            Tower(3300.67f,10000);
            Tower(float.MaxValue,max);
            Tower(float.PositiveInfinity,max);
            Tower(1,1);
            System.Console.WriteLine($"PASS {checks} endless HUD and tower checks, including resets, replay and integer limits");
        }
    }
}
'@
Add-Type -TypeDefinition ($source + "`n" + $tests)
[SkyTrio.EndlessTests]::Run()
