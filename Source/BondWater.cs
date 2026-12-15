using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // A fixed set of streams with a single clock. Breaking the liquid into
    // tapered sheets lets the silhouette show through the gaps as it forms.
    internal sealed class BondGeometry
    {
        internal readonly List<Vector3> points = new List<Vector3>(11000);
        internal readonly List<Color32> colors = new List<Color32>(11000);
        internal readonly List<int> faces = new List<int>(53000);
        private const float Turn = 2*Mathf.PI;
        private static readonly Color32 Deep = new Color32(8,58,168,175);
        private static readonly Color32 Blue = new Color32(5,139,245,210);
        private static readonly Color32 Clear = new Color32(42,224,255,230);
        private static readonly Color32 Foam = new Color32(208,254,255,255);

        private static float S(float a,float b,float t)
        {
            float x=Mathf.Clamp01((t-a)/(b-a));
            return x*x*(3-2*x);
        }
        private static Vector3 Polar(float a,float r,float h)
            => new Vector3(Mathf.Sin(a)*r,h,Mathf.Cos(a)*r);

        private void Point(Vector3 p,Color32 tint,float alpha,int stride)
        {
            int i=points.Count;
            points.Add(p);
            tint.a=(byte)(tint.a*Mathf.Clamp01(alpha));
            colors.Add(tint);
            if (stride==0) return;
            faces.Add(i-stride-1); faces.Add(i-1); faces.Add(i);
            faces.Add(i-stride-1); faces.Add(i); faces.Add(i-stride);
        }

        private void Ripple(float t,float r,float width,float strength,int count)
        {
            if (strength<.01f) return;
            for(int i=0;i<=count;i++)
            {
                float a=Turn*i/count;
                float wave=Mathf.Sin(5*a+5*t)*.03f+Mathf.Cos(9*a-8*t)*.013f;
                float h=.041f+.35f*wave;
                int step=i==0 ? 0 : 4;
                Point(Polar(a,r+wave-width,h),Deep,0,0);
                Point(Polar(a,r+wave-width*.28f,h+.02f),Blue,strength,step);
                Point(Polar(a,r+wave,h+.03f),Foam,strength,step);
                Point(Polar(a,r+wave+width*.15f,h),Clear,0,step);
            }
        }

        // Curl each lip over the preceding sheet. Bright foam and a dark
        // tapered underside keep the water readable over pale and dark stages.
        private void Stream(int j,float t,float rise,float split,float glow)
        {
            float lag=j*.90f, spin=t*5.3f+2.4f*rise+lag;
            float height=.18f+rise*(2.98f+.21f*Mathf.Sin(lag+5*t));
            float span=2.84f+4.88f*rise;
            float arc=spin-span;
            bool narrow=j>=7;
            // Part the near side of the vortex for the over-the-shoulder
            // shot. The far wall stays bright behind the silhouette.
            float part=S(1.02f,1.46f,t)*(1-S(2.24f,2.38f,t));
            const int count=92;
            for(int k=0;k<=count;k++)
            {
                float x=k/(float)count;
                float a=arc+x*span;
                float taper=Mathf.Sin(Mathf.PI*x);
                float foam=Mathf.Sin(x*21-t*8+lag);
                float w=(narrow?.058f:.18f+.30f*rise)*taper*(1+.16f*foam);
                float h=.052f+height*x+.094f*taper*Mathf.Sin(3*a-8*t+lag);
                float radius=1.05f+.16f*Mathf.Cos(6*x+lag)+.085f*foam+.28f*x*x;
                if (narrow) radius+=.21f;
                // The tower breaks outwards, accelerating faster at the top.
                radius+=split*(.93f+1.55f*x);
                h+=split*(x-.46f)*2.9f;
                Vector3 p=Polar(a,radius,h);
                Vector3 edge=Polar(a,.33f*w,w);
                int step=k==0 ? 0 : 6;
                float alpha=glow*S(0,.1f,taper);
                alpha*=1-part*S(-.22f,.36f,-p.z-.15f*p.x);
                Point(p-.92f*edge,Deep,.08f*alpha,0);
                Point(p-.51f*edge,Deep,.84f*alpha,step);
                Point(p+.26f*edge,Blue,alpha,step);
                Point(p+.75f*edge,Clear,alpha,step);
                Point(p+edge,Foam,alpha,step);
                Point(p+edge*(1.11f+.09f*foam),Clear,.12f*alpha,step);
            }
        }

        private void Droplet(Vector3 p,Vector3 v,float w,float strength)
        {
            // Two intersecting fins keep each glint visible around the orbit.
            Vector3 side=Vector3.Cross(v,Vector3.up);
            if (side.sqrMagnitude<.00001f) side=Vector3.right;
            side=side.normalized;
            for(int i=0;i<2;i++)
            {
                Vector3 d=(i==0 ? side : Vector3.Cross(side,v).normalized)*w;
                Point(p-v,Blue,0,0);
                Point(p-v+d*.08f,Clear,0,0);
                Point(p-d,Clear,strength,0);
                Point(p+d,Foam,strength,2);
                Point(p+.28f*v,Foam,.9f*strength,0);
                Point(p+.28f*v+d*.04f,Clear,.8f*strength,2);
            }
        }

        // The blades grow about the same hub and axis as the later throw.
        // Both velocities reach zero before the actual skinned mesh takes over.
        internal static float FormScale(float t) => S(1.26f,2.15f,t);
        internal static float FormSpin(float t)
        {
            float left=1-Mathf.Clamp01((t-1.26f)/.92f);
            return -Turn*.86f*left*left;
        }

        private void Forge(float t,Vector3 hub,Quaternion spine)
        {
            float grow=FormScale(t);
            float flow=S(1.13f,1.42f,t)*(1-S(1.92f,2.26f,t));
            float pulse=S(1.84f,2.1f,t)*(1-S(2.12f,2.32f,t));
            if (flow+pulse<=.001f) return;
            // Four tapered streams coil in from the vortex. Their bright
            // leading edges stay attached to the turning diagonal tips.
            for(int j=0;j<4;j++)
            {
                float tip=FormSpin(t)+Turn*(.125f+.25f*j);
                for(int k=0;k<=48;k++)
                {
                    float s=k/48f;
                    float a=tip-1.85f*s*s-.24f*s;
                    float r=.815f*grow+(.05f+1.22f*s)*s;
                    float w=(.02f+.072f*Mathf.Sin(Mathf.PI*s))*(1-.53f*grow);
                    Vector3 axis=spine*new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    Vector3 p=hub+axis*r+spine*Vector3.back*(.048f+.13f*Mathf.Sin(s*Mathf.PI));
                    int stride=k==0 ? 0 : 4;
                    float alpha=flow*(1-S(.42f,1,s));
                    Point(p-axis*w,Blue,0,0);
                    Point(p-axis*(w*.32f),Clear,alpha,stride);
                    Point(p+axis*(w*.34f),Foam,alpha,stride);
                    Point(p+axis*w,Clear,0,stride);
                }
                if (pulse<=0) continue;
                Vector3 center=hub+spine*new Vector3(.576f*grow*Mathf.Cos(tip)*1.4142f,
                    .576f*grow*Mathf.Sin(tip)*1.4142f,-.045f);
                for (int ray=0;ray<4;ray++)
                {
                    float a=ray*Turn*.25f+.16f;
                    Vector3 v=spine*new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    Vector3 w=spine*new Vector3(-Mathf.Sin(a),Mathf.Cos(a),0)*(.038f*pulse);
                    Point(center-w,Clear,pulse,0);
                    Point(center+w,Foam,pulse,0);
                    Point(center+v*((ray%2==0?.16f:.24f)*pulse),Foam,0,2);
                }
            }
        }

        internal void Build(float t,Vector3 hub,Quaternion spine)
        {
            points.Clear(); colors.Clear(); faces.Clear();
            if (t<=0 || t>=BondClock.Length) return;
            float dt=t-BondClock.Reveal;
            float rise=S(.78f,2.18f,t), split=S(-.04f,.52f,dt);
            float glow=S(.24f,.83f,t)*(1-S(.05f,.43f,dt));
            float fade=S(0,.28f,t)*(1-S(.44f,1.16f,dt));
            for(int i=0;i<3;i++)
            {
                float phase=Mathf.Repeat(t*.88f+i/3f,1f);
                Ripple(t+i,.62f+1.5f*phase,.19f,fade*Mathf.Sin(phase*Mathf.PI),76);
            }
            if (glow>.001f)
                for(int j=0;j<11;j++) Stream(j,t,rise,split,glow);
            if (dt>=0)
            {
                float pulse=1-(1-Mathf.Min(1,dt))*(1-Mathf.Min(1,dt));
                Ripple(t,1.1f+pulse*4.3f,.47f,1-S(.26f,.86f,dt),124);
                Ripple(t,.8f+pulse*3.35f,.21f,1-S(.2f,.73f,dt),100);
            }
            for(int j=0;j<110;j++)
            {
                float seed=Mathf.Repeat(.618034f*j,1);
                float cycle=Mathf.Repeat(Mathf.Min(t,BondClock.Reveal)*(.62f+seed*.6f)+j*.283f,1);
                float a=Mathf.Min(t,BondClock.Reveal)*(4.2f+seed)+j*2.39f;
                float r=.84f+seed*.96f;
                float h=.10f+cycle*(.32f+rise*3.22f);
                float length=.045f+.12f*seed;
                Vector3 v=Polar(a+Mathf.PI/2,length,.04f);
                float opacity=fade*Mathf.Sin(cycle*Mathf.PI);
                if (dt>=0)
                {
                    float horizontal=1.5f+3.2f*seed;
                    float vertical=1.35f+2.7f*cycle-9.8f*dt;
                    r+=dt*horizontal;
                    h+=dt*(vertical+4.9f*dt);
                    a+=1.2f*dt;
                    v=(Polar(a,horizontal,vertical)+Polar(a+Mathf.PI/2,r*1.2f,0))*.044f;
                    opacity*=1-S(.49f,.92f+seed*.22f,dt);
                }
                if (h>.02f && opacity>.005f) Droplet(Polar(a,r,h),v,.012f+.022f*seed,opacity);
            }
            Forge(t,hub,spine);
        }
    }

    internal sealed class BondWater
    {
        private readonly Mesh mesh;
        private readonly Material material;
        private readonly BondGeometry geometry=new BondGeometry();
        private readonly Transform root;
        private Mesh star;
        private Matrix4x4 fromHub;
        internal BondWater(GameObject go)
        {
            root=go.transform;
            var shader=Shader.Find("Sprites/Default");
            if (!shader) shader=Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader) material=new Material(shader) { mainTexture=Texture2D.whiteTexture };
            if (!material && !StormFX.Tracer) return;
            mesh=new Mesh { name="Battle Bond cyclone" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=material ? material : StormFX.Tracer;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
        }
        internal void Paint(float t,DrakeRig rig)
        {
            if (!mesh) return;
            Vector3 center=rig ? rig.NinjaStarCenter : root.position+Vector3.up*1.4f-root.forward*.3f;
            Quaternion axis=rig ? rig.NinjaStarRotation : root.rotation;
            geometry.Build(t,root.InverseTransformPoint(center),Quaternion.Inverse(root.rotation)*axis);
            var part=rig ? rig.NinjaStarMesh : null;
            float scale=BondGeometry.FormScale(t);
            // Before Ash appears, the star renderer belongs to the inactive
            // form. Draw its actual surface bound to the current spine. The
            // active renderer then owns it, with no extra object or copy.
            if (part && !part.gameObject.activeInHierarchy && part.sharedMesh && part.sharedMaterial &&
                scale>.001f && t<BondClock.Reveal+.08f)
            {
                if (star!=part.sharedMesh)
                {
                    star=part.sharedMesh;
                    fromHub=Matrix4x4.Translate(-DrakeRig.StarOffset)*star.bindposes[5];
                }
                var turn=Quaternion.AngleAxis(BondGeometry.FormSpin(t)*Mathf.Rad2Deg,Vector3.forward);
                var world=Matrix4x4.TRS(center,axis*turn,Vector3.one*scale)*fromHub;
                Graphics.DrawMesh(star,world,part.sharedMaterial,part.gameObject.layer,null,0,null,ShadowCastingMode.On,true);
            }
            mesh.Clear();
            if (geometry.points.Count==0) return;
            mesh.SetVertices(geometry.points);
            mesh.SetColors(geometry.colors);
            mesh.SetTriangles(geometry.faces,0,false);
            mesh.bounds=new Bounds(Vector3.up*2,new Vector3(16,10,16));
        }
        internal void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (material) Object.Destroy(material);
        }
    }
}
