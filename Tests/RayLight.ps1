#Requires -Version 7.0
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$balance = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Balance.cs')
$fx = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/RayquazaLight.cs')
$test = @"
namespace SkyTrio
{
    public static class RayLightTests
    {
        static int samples;
        static void Require(bool ok,string message)
        {
            if(!ok) throw new Exception(message);
        }
        static void Check(Vector3[] line, Vector3 origin, Color color, float width, float max)
        {
            Require(width>=0 && width<=6 && color.a>=0 && color.a<=1,"Bad opacity or width");
            foreach(var p in line) Require((p-origin).sqrMagnitude<max*max,"Invalid or unbounded geometry");
            samples++;
        }
        static void CheckBlast(Vector3 point)
        {
            var shell = new RayquazaLight.BlastShell();
            var positions = shell.positions;
            var colors = shell.colors;
            int count = positions.Length/2;
            Require(count>1000 && count<2500 && colors.Length==2*count &&
                shell.triangles.Length==12*(count-2),"Unexpected blast mesh budget");
            float previous = 0;
            for(int i=0;i<=120;i++)
            {
                float t=i/120f;
                var center=RayquazaLight.BlastCenter(point,t);
                float radius=RayquazaLight.BlastRadius(t);
                Require(radius>=previous-.0001f && radius<=12.001f && center.x==point.x &&
                    center.z==point.z && center.y-point.y<2.6f,"Blast shifted or imploded");
                previous=radius;
                if(i==12) Require(radius>5.6f && radius<6.5f,"First expansion");
                if(i==60) Require(radius>11.5f,"Missing large shock front");
                var eye=center+new Vector3(Mathf.Sin(25*t),.2f,Mathf.Cos(25*t))*30;
                shell.Sample(point,eye,t);
                int hot=0,green=0,opaque=0;
                for(int k=0;k<count;k++)
                {
                    float r=(positions[k]-center).magnitude;
                    Require(r>.50f*radius && r<.93f*radius,"Degenerate core");
                    Require(Mathf.Abs((positions[k+count]-center).magnitude-radius)<.001f,
                        "Surface failed to enclose the core");
                    var fire=colors[k]; var plasma=colors[k+count];
                    if (fire.r>235 && fire.g>168 && fire.a>200) hot++;
                    if (plasma.g>230 && plasma.r<130 && plasma.a>120) green++;
                    if (fire.a>20 || plasma.a>20) opaque++;
                }
                if(i==30)
                {
                    Require(hot>100 && green>35,"Missing incandescent core or emerald limb");
                    for(int k=0;k<shell.triangles.Length;k+=3)
                    {
                        var a=positions[shell.triangles[k]];
                        var b=positions[shell.triangles[k+1]];
                        var c=positions[shell.triangles[k+2]];
                        Require(Vector3.Dot(Vector3.Cross(b-a,c-a),a-center)>0,"Inverted or empty triangle");
                    }
                }
                if(i==100)Require(opaque>0 && opaque<count/3,"Shell failed to dissolve");
                if(i==120)Require(opaque==0,"Residual sphere");
            }
            shell.Sample(point,point,.3f);
            foreach(var c in colors)Require(c.a==0,"Obscured camera inside sphere");
            Require(positions==shell.positions && colors==shell.colors,"Reallocated burst buffers");
            Console.WriteLine($"121 expanding sphere samples, {positions.Length} vertices, {shell.triangles.Length/3} triangles per burst");
        }
        public static void Run()
        {
            var p = new Vector3[33];
            var from = new Vector3(-41,6,19);
            var burst = from+24*Vector3.up+9*Vector3.forward;
            CheckBlast(from);
            Require(Balance.AscentRadius==6 && RayquazaLight.BurstCount==41 &&
                RayquazaLight.BurstDuration==.94f,"Explosion timing, damage radius or stroke count");
            Require(RayquazaLight.MarkCount==9 && RayquazaLight.SkySparkCount==5,"Missing ascent strokes");
            Require(Mathf.Abs(RayquazaLight.SkySparkStart+RayquazaLight.SkySparkDuration-Balance.AscentReveal)<.001f &&
                Mathf.Abs(RayquazaLight.SurgeStart+RayquazaLight.SurgeDuration-Balance.AscentPass)<.001f,
                "Star or aura out of sync with the ascent");
            float last = 0, lockRadius = 3;
            int rays = 0;
            for (int i=0; i<=120; ++i)
            {
                float t = i/120f;
                var moving = from+new Vector3(3,1,-8)*t;
                for(int j=0;j<RayquazaLight.SkySparkCount;++j)
                {
                    var c = RayquazaLight.SkySpark(p,moving,t,j,out float w);
                    Check(p,moving,c,w,4);
                    Require((p[16]-moving).magnitude<.001f,"Distant star detached");
                    if(i==0 || i==120) Require(w<.001f && c.a<.001f,"Persistent star");
                    if(i>=32 && i<=106) Require(w>.07f && c.a>.4f,"Star disappeared before return");
                    if(i==32 || i==106)
                        Require(c.a>.75f && w>.14f && (p[0]-p[32]).magnitude>2,"Missing vanish or return flash");
                }
                for(int j=0;j<RayquazaLight.MarkCount;++j)
                {
                    var c = RayquazaLight.Mark(p,moving,t,j,out float w);
                    Check(p,moving,c,w,3);
                    if(j==0)
                    {
                        float radius = (p[0]-moving).magnitude;
                        Require(radius<=lockRadius+.001f && (i!=0 || radius>2) &&
                            (i!=120 || radius<.3f),"Mark failed to contract");
                        lockRadius = radius;
                    }
                    if(j<3) Require(((p[0]+p[16])*.5f-moving).magnitude<.001f &&
                        (p[0]-p[32]).magnitude<.001f,"Orbit moved off target");
                    foreach(var q in p) Require(Mathf.Abs((q-moving).magnitude-lockRadius)<.001f,
                        "Highlights detached from orbit");
                    if(i==60) Require(w>0 && w<.12f && c.a>=.4f && c.a<1,"Mark obscures target or vanished");
                    if(i==120) Require(w>.25f && c.r>.99f && c.g>.99f && c.b>.99f && c.a>.99f,"Mark flare");
                }
                for(int j=0;j<RayquazaLight.BurstCount;++j)
                {
                    var c = RayquazaLight.Burst(p,from,t,j,out float w);
                    Check(p,from,c,w,20);
                    if(i==21 && (p[0]-from).magnitude<.001f && (p[32]-from).magnitude>Balance.AscentRadius &&
                        w>.3f && c.a>.6f) rays++;
                    if(i==120)Require(c.a==0 && w==0,"Lingering explosion");
                    if(i==12 && j==3)Require((p[0]-from).magnitude>4.5f && w>.8f,
                        "Explosion failed to expand on impact");
                    if(i==60 && j==4)Require(p[0].y>from.y+4f && w>.2f,"Missing rising blast front");
                    if(j==3)
                    {
                        float radius = (p[0]-from).magnitude;
                        Require(radius>=last-.001f && (p[0]-p[32]).magnitude<.001f,"Shock ring");
                        Require(((p[0]+p[16])*.5f-from).magnitude<.001f,"Impact shifted off target");
                        last = radius;
                    }
                }
                foreach(var axis in new[]{Vector3.up,Vector3.down,Vector3.right,new Vector3(1,-4,2).normalized})
                for(int j=0;j<RayquazaLight.SurgeCount;++j)
                {
                    var c = RayquazaLight.Surge(p,from,axis,t,j,out float w);
                    Check(p,from,c,w,11);
                    float age = RayquazaLight.SurgeStart+t*RayquazaLight.SurgeDuration;
                    var pivot = RayquazaLight.SurgePivot(from);
                    if (i==0 || i==120) Require(w<.001f && c.a<.001f,"Lingering aura");
                    if (age<=Balance.AscentDive-.28f)
                        foreach(var q in p) Require(Vector3.Dot(q-pivot,axis)+w*.5f<2.2f,
                            "Pressure cone obscures the face during the roar");
                    if (j>=3)
                    {
                        Require(Vector3.Dot(p[0]-p[32],axis)>8.5f,"Dive streak facing");
                        Require(c.g>c.b && c.g>c.r,"Aura lost green tint");
                        if(age>=Balance.AscentDive && age<=Balance.AscentImpact)
                        {
                            Require(Vector3.Dot(p[0]-pivot,axis)>5.1f && Vector3.Dot(p[32]-pivot,axis)<-6.4f,
                                "Aura detached from nose or tail");
                            Require(j<11 ? w>1.20f && w<1.35f && c.a>.23f && c.a<.28f :
                                w>.18f && w<.22f && c.a>.72f,
                                "Aura too faint or opaque on plunge");
                        }
                    }
                }
                for(int j=0;j<RayquazaLight.FlareCount;++j)
                {
                    var c = RayquazaLight.Flare(p,from,burst,t,j,false,out float w);
                    Check(p,from,c,w,60);
                    if(j<RayquazaLight.ChargeCount)
                    {
                        c = RayquazaLight.Flare(p,from,burst,t,j,true,out w);
                        Check(p,from,c,w,4);
                        if(j==0) Require(((p[0]+p[16])*.5f-from).magnitude<.001f,"Charge detached");
                    }
                }
            }
            // Headings immediately on either side of the old basis switch
            // must produce adjacent positions, even for an almost vertical dive.
            var previous = new Vector3[p.Length];
            for(int i=-40;i<=40;i++)
            {
                var axis=new Vector3(0,-1,i*.01f).normalized;
                RayquazaLight.Surge(p,from,axis,.78f,3,out float ignored);
                if(i>-40)for(int j=0;j<p.Length;j++)
                    Require((p[j]-previous[j]).magnitude<.11f,"Aura spun while crossing vertical");
                Array.Copy(p,previous,p.Length);
            }
            Require(rays>=12 && last>=15f && last<16f,"Shock radius or rays");
            float mark = (Balance.MarkTime-Balance.MeteorLaunch)/RayquazaLight.FlareDuration;
            RayquazaLight.Flare(p,from,burst,mark,0,false,out float width);
            Require(((p[0]+p[16])*.5f-burst).magnitude<.001f && width>.5f,"Sky split timing");
            Require((RayquazaLight.MeteorOrigin(burst,from)-burst).magnitude<.001f,"Split origin");
            Console.WriteLine(samples+" effect strokes checked, including sky flashes, moving lock, dive and blast.");
        }
    }
}
"@
Add-Type -TypeDefinition ('using System;' + $fx + $balance.Replace('using System;','') + $test) -ReferencedAssemblies $refs
[SkyTrio.RayLightTests]::Run()
