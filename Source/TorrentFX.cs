using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // One dynamic mesh per Greninja. Idle owners and dedicated servers
    // build no geometry. A star never allocates its own visual object.
    internal sealed class TorrentFX : TorrentGeometry
    {
        private Mesh mesh;
        private Material material;

        internal void Submit()
        {
            if (points.Count==0) return;
            if (!mesh)
            {
                var shader=Shader.Find("Sprites/Default");
                if (!shader) shader=Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (!shader && !StormFX.Tracer) return;
                material = shader ? new Material(shader) : new Material(StormFX.Tracer);
                material.mainTexture = Texture2D.whiteTexture;
                mesh = new Mesh { name="Boyce's Mod Water Shuriken", indexFormat=IndexFormat.UInt32 };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0,null,0,null,ShadowCastingMode.Off,false);
        }

        internal void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }
    }

    // Shared procedural water mesh. Pure maths so the same geometry can be
    // checked outside the engine at any point in the throw.
    internal class TorrentGeometry
    {
        internal readonly List<Vector3> points = new List<Vector3>(6144);
        internal readonly List<Color32> colors = new List<Color32>(6144);
        internal readonly List<int> indices = new List<int>(12288);
        private const float Tau = 2*Mathf.PI;
        private static readonly Color Ice = new Color(.98f,1f,1f);
        private Color foam, water, deep;
        private float opacity;

        // The overhead vortex concentrates from blue water into an amber
        // disk just before the wrist snaps forward. Keep the white edges.
        private void Palette(float amber)
        {
            foam = Color.Lerp(new Color(.45f,.96f,1f), new Color(1,.90f,.36f), amber);
            water = Color.Lerp(new Color(.02f,.69f,1f), new Color(1,.57f,.025f), amber);
            deep = Color.Lerp(new Color(.025f,.17f,.68f), new Color(.90f,.135f,.025f), amber);
        }

        internal void Clear()
        {
            points.Clear(); colors.Clear(); indices.Clear();
        }

        private static Color Fade(Color c,float a) { c.a=Mathf.Clamp01(a); return c; }
        private static Vector3 Circle(Vector3 x,Vector3 y,float angle)
            => x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
        private void Point(Vector3 p,Color c)
        {
            c.a*=opacity;
            points.Add(p);
            colors.Add(c);
        }

        // Join two successive pairs, using the vertex gradient to soften the edges.
        private void Join(int a,int b)
        {
            indices.Add(a); indices.Add(a+1); indices.Add(b);
            indices.Add(b); indices.Add(a+1); indices.Add(b+1);
        }

        private void Stroke(Vector3 a,Vector3 b,Vector3 wa,Vector3 wb,Color from,Color to)
        {
            int j=points.Count;
            Point(a-wa,from); Point(a+wa,from);
            Point(b-wb,to); Point(b+wb,to);
            Join(j,j+2);
        }

        private void Ring(Vector3 center,Vector3 x,Vector3 y,float r,float width,
            Color color,float opacity,int steps)
        {
            for(int i=0;i<=steps;i++)
            {
                var d=Circle(x,y,Tau*i/steps);
                int j=points.Count;
                Point(center+d*(r-width),Fade(color,opacity*.10f));
                Point(center+d*r,Fade(Ice,opacity));
                Point(center+d*(r+width*.45f),Fade(color,opacity*.30f));
                if (i==0) continue;
                Join(j-3,j); Join(j-2,j+1);
            }
        }

        private void Whirl(Vector3 center,Vector3 x,Vector3 y,Vector3 normal,float r,
            float spin,bool super)
        {
            // Narrow trailing tips, a curved leading edge and several
            // independent folds catch the light as each arm spins.
            int slices=super ? 12 : 6;
            for(int arm=0;arm<4;arm++)
            {
                float angle=spin+arm*Tau*.25f;
                var ray=Circle(x,y,angle);
                var tangent=Circle(x,y,angle+Tau*.25f);
                for(int i=0;i<=slices;i++)
                {
                    float t=(float)i/slices;
                    float length=.12f+.88f*t;
                    float breadth=(.232f+.054f*Mathf.Sin(5*t))*(1-t);
                    float curl=.185f*Mathf.Sin(Mathf.PI*t)-.075f*t*t;
                    var axis=center+(ray*length+tangent*curl)*r;
                    var width=tangent*(breadth*r);
                    var crown=normal*(.13f*r*(1-t));
                    int j=points.Count;
                    Point(axis-width*1.42f,Fade(water,.14f));
                    Point(axis-width*1.27f,Ice);
                    Point(axis-width*.85f+crown*.31f,water);
                    Point(axis-width*.1f+crown,foam);
                    Point(axis+width*.32f+crown*.48f,deep);
                    Point(axis+width*.75f,water);
                    Point(axis+width*.84f,Ice);
                    if (i>0) for (int k=0;k<6;k++) Join(j+k-7,j+k);
                }
                // A spinning fin sweeps out a curved veil of spray.
                int count=super ? 10 : 5;
                for(int i=0;i<=count;i++)
                {
                    float t=(float)i/count;
                    float a=angle-.06f-t*1.16f;
                    Vector3 dir=Circle(x,y,a);
                    float size=1f-t*.32f;
                    int j=points.Count;
                    Point(center+dir*r*(size-.21f),Fade(deep,.07f));
                    Point(center+dir*r*size,Fade(foam,.86f*(1-t)));
                    Point(center+dir*r*(size+.04f),Fade(water,.04f));
                    if (i>0) { Join(j-3,j); Join(j-2,j+1); }
                }
            }

            var hub=center+normal*(.115f*r);
            int steps=super ? 36 : 16;
            for (int i=0;i<=steps;i++)
            {
                float a=Tau*i/steps;
                var d=Circle(x,y,a);
                float swirl=.5f+.5f*Mathf.Sin(4*(a-spin));
                int j=points.Count;
                Point(hub+normal*.06f*r,Ice);
                Point(hub+d*r*.13f,super ? Ice : water);
                Point(hub+d*r*(.21f+.035f*swirl),Color.Lerp(deep,foam,swirl));
                Point(hub+d*r*.29f-normal*.022f*r,Fade(water,.44f));
                if (i==0) continue;
                Join(j-4,j); Join(j-3,j+1); Join(j-2,j+2);
            }
            Ring(hub,x,y,.263f*r,.031f*r,water,.95f,steps);
        }

        private void Wake(Vector3 center,Vector3 aim,Vector3 right,Vector3 up,
            float r,float age,float travel,bool super,Vector3 handOffset)
        {
            float length=Mathf.Min(travel,super ? 14f : 4.5f);
            if (length<=0) return;
            float current=StarLift.HandWeight(travel,super);
            // The stream tapers behind the moving disk. Offset each filament
            // in depth so it stays visible even from the owner's camera.
            int strands=super ? 9 : 4;
            for (int k=0;k<strands;k++)
            {
                float angle=Tau*k/strands+5*age;
                int steps=super ? 14 : 5;
                for (int j=0;j<=steps;j++)
                {
                    float u=(float)j/steps;
                    float a=angle-3.8f*u;
                    Vector3 rad=Circle(right,up,a);
                    float behind=u*length*(1-.1f*(k%3));
                    // Trace the actual wrist-to-crosshair arc. A straight
                    // trail through the actor would slide down after launch.
                    Vector3 path=center-aim*behind
                        +handOffset*(StarLift.HandWeight(travel-behind,super)-current)
                        +rad*(r*(.19f+.18f*(k%3))*(1-u*u));
                    Vector3 w=Circle(right,up,a+1.1f)*(.088f*r*(1-u));
                    int n=points.Count;
                    Point(path-w,Fade(water,.24f*(1-u)));
                    Point(path,Fade(k%2==0 ? foam : Ice,.84f*(1-u)));
                    Point(path+w,Fade(deep,.29f*(1-u)));
                    if (j>0) { Join(n-3,n); Join(n-2,n+1); }
                }
            }
        }

        private void Gather(Vector3 center,Vector3 x,Vector3 y,Vector3 up,
            float r,float charge,float age)
        {
            float power = Mathf.SmoothStep(0,1,charge*4)*(1-Mathf.SmoothStep(0,1,(charge-.88f)/.12f));
            // Wrap a rising funnel around the raised hand. Four spirals
            // flatten and flare out into white ribbons on the top surface.
            for (int k=0;k<4;k++)
            {
                float phase=age*9+k*Tau*.25f;
                for (int i=0;i<=32;i++)
                {
                    float t=i/32f;
                    float a=phase+t*5.1f;
                    var d=Circle(x,y,a);
                    var p=center+d*r*(.20f+.84f*t*t)-up*r*(.94f*(1-t)*(1-t)-.04f);
                    float w=Mathf.Sin(Mathf.PI*t)*power;
                    var width=(up*(1-t)+d*t)*(.108f*r*w);
                    int n=points.Count;
                    Point(p-width,Fade(deep,.20f*w));
                    Point(p-width*.25f,Fade(water,.62f*w));
                    Point(p+width*.24f,Fade(Ice,.94f*w));
                    Point(p+width,Fade(foam,.16f*w));
                    if (i>0) for(int j=0;j<3;j++) Join(n+j-4,n+j);
                }
            }
            for(int k=0;k<28;k++)
            {
                float u=Mathf.Repeat(age*1.6f+k*.618034f,1);
                float a=k*2.399963f+age*6+u*1.32f;
                Vector3 dir=Circle(x,y,a);
                float width=.038f*r*Mathf.Sin(u*Mathf.PI)*power;
                var p=center+dir*r*(1.45f-u*.90f)-up*(1-u)*r*.49f;
                var tip=p+Circle(x,y,a+1.86f)*width*5+up*width*2;
                Stroke(p,tip,dir*width,Vector3.zero,Ice,Fade(foam,.12f));
                Stroke(p,tip,up*width,Vector3.zero,foam,Fade(water,.12f));
            }
        }

        private void Splash(Vector3 center,Vector3 aim,Vector3 right,Vector3 up,bool super,float t)
        {
            float span=super ? 12f : 1.44f;
            float radius=span*(1-(1-t)*(1-t)*(1-t));
            float fade=1-t*t;
            Vector3 ground=Vector3.Cross(Vector3.up,right);
            Ring(center,right,super ? ground : up,radius,.093f*span*fade,water,.9f*fade,super?56:16);
            if (super)
            {
                Ring(center+Vector3.up*(t*3),right,ground,radius*.77f,.037f*span*fade,foam,fade,48);
                Ring(center,right,up,radius*.63f,.05f*span*fade,water,fade*(1-t),36);
            }
            // Parabolic, pointed plumes break into droplets above the wave.
            int count=super ? 44 : 11;
            for(int k=0;k<count;k++)
            {
                float seed=(k*17%47)/47f;
                float angle=k*2.399963f;
                var d=Circle(right,super ? ground : up,angle);
                var w=Circle(right,super ? ground : up,angle+Tau*.25f);
                float u=Mathf.Clamp01(t*(1.01f+.39f*seed));
                var step=d*span*(.44f+.56f*seed);
                var lift=(super ? Vector3.up : -aim)*span*(.24f+.81f*((k*7%31)/31f));
                float width=(super?.033f:.084f)*span*(1-u);
                int segments=super ? 7 : 3;
                for (int i=0;i<=segments;i++)
                {
                    float s=i/(float)segments;
                    float a=u*(.15f+.85f*s);
                    var p=center+step*(a*(2-a))+lift*(a*(3.4f-3.5f*a));
                    var edge=w*(width*(1-s*s));
                    int n=points.Count;
                    Point(p-edge,Fade(deep,.46f*fade));
                    Point(p,Fade(k%3==0 ? Ice : foam,.93f*(1-u)));
                    Point(p+edge,Fade(water,.58f*fade));
                    if (i>0) { Join(n-3,n); Join(n-2,n+1); }
                }
                var drop=center+step*(u*(2-u))+lift*(u*(3.65f-3.5f*u));
                Stroke(drop,drop+d*width*2,w*width,Vector3.zero,Fade(Ice,fade),Fade(foam,0));
            }
        }

        internal void Draw(Vector3 center,Vector3 aim,bool super,float age,float charge,float travel,float splash,
            Vector3 handOffset=default)
        {
            opacity=super && splash<0 ? StarLift.Water(age) : 1f;
            if (opacity<=0) return;
            float amber=super ? Mathf.SmoothStep(0,1,(charge-.80f)/.16f) : 0;
            if (splash>=0) amber*=1-Mathf.SmoothStep(0,1,splash/.36f);
            Palette(amber);
            Vector3 right=StarLift.Right(aim);
            Vector3 up=Vector3.Cross(aim,right);
            if (splash>=0)
            {
                float t=Mathf.Clamp01(splash/(super ? .78f : .24f));
                if (t<1) Splash(center,aim,right,up,super,Mathf.Max(.025f,t));
                return;
            }
            float windup=Mathf.SmoothStep(0,1,charge);
            Vector3 across=(aim+(super ? .46f : .53f)*up).normalized;
            if (super)
            {
                // Keep the disk level overhead even when aiming at flyers,
                // then bank onto the crosshair's plane as the throw departs.
                var level=Vector3.Cross(right,Vector3.up).normalized;
                across=Vector3.Lerp(level,across,Mathf.SmoothStep(0,1,travel/8)).normalized;
            }
            Vector3 normal=Vector3.Cross(across,right);
            float radius=super ? StarLift.Size(age) : .56f*(.12f+.88f*windup);
            // Account for the diagonal tips and their small backsweep.
            // A restrained windup avoids aliasing at high attack speed.
            float spin=super ? StarLift.Spin(age)+Mathf.PI*.25f+.075f : age*11f+.55f*windup;
            Wake(center,aim,right,up,radius,age,travel,super,handOffset);
            Whirl(center,right,across,normal,radius,spin,super);
            if (super && charge<1) Gather(center,right,across,normal,radius,charge,age);
        }
    }
}
