namespace SkyTrio
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    internal class SkinData
    {
        internal struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
            public Pose(BinaryReader r)
            {
                position = new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                rotation = new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            }
        }
        internal class Motion
        {
            public int frames;
            public float seconds;
            public Pose[] samples;
        }
        public Dictionary<string,Motion> clips = new Dictionary<string, Motion>();
        public int head;
        public int[] parent;
        public int wrist;
        public SkinData(string path)
        {
            using var r = new BinaryReader(File.OpenRead(path));
            string Key() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
            if (r.ReadInt32()!=0x31594B53) throw new Exception("Invalid skin");
            parent = new int[r.ReadInt32()];
            for(int i=0;i<parent.Length;i++)
            {
                var key=Key();
                if(key=="head_8") head=i;
                if(key=="right_hand_36") wrist=i;
                parent[i]=r.ReadInt32();
                r.ReadBytes(28);
            }
            if(head!=7 || wrist!=45 || parent.Length!=73) throw new Exception("Unexpected Greninja rig");
            int parts = r.ReadInt32();
            while(parts-->0)
            {
                r.ReadBytes(r.ReadInt32());
                r.ReadBytes(64*r.ReadInt32());
                r.ReadBytes(4*r.ReadInt32());
            }
            int clipsCount = r.ReadInt32();
            while(clipsCount-->0)
            {
                var key=Key();
                var m=new Motion{seconds=r.ReadSingle(),frames=r.ReadInt32()};
                m.samples=new Pose[m.frames*parent.Length];
                for(int i=0;i<m.samples.Length;i++)m.samples[i]=new Pose(r);
                clips.Add(key,m);
            }
        }
    }
    public sealed partial class DrakeRig
    {
        class Joint
        {
            public Vector3 localPosition, position = Vector3.zero, eulerAngles=Vector3.zero;
            public Quaternion localRotation=Quaternion.identity, rotation=Quaternion.identity;
            public Vector3 TransformPoint(Vector3 v) => position+rotation*v;
            public static implicit operator bool(Joint j) => j!=null;
        }
        Joint mouth = new Joint(),transform = new Joint();
        Joint[] bones;
        SkinData data;
        float pitch=0,yaw=0,bank=0,speed=0,lift=0,duration=1;
        string move;
        private static Quaternion Axis(float a,Vector3 v)
        {
            a*=Mathf.Deg2Rad*.5f;
            v*=Mathf.Sin(a);
            return new Quaternion(v.x,v.y,v.z,Mathf.Cos(a));
        }
        private static Quaternion Euler(float x,float y,float z) =>
            Axis(y,Vector3.up)*Axis(x,Vector3.right)*Axis(z,Vector3.forward);
        private static Quaternion Inverse(Quaternion a) => new Quaternion(-a.x,-a.y,-a.z,a.w);
        private static Quaternion Slerp(Quaternion a,Quaternion b,float t)
        {
            float dot=Quaternion.Dot(a,b);
            float angle=Mathf.Acos(Mathf.Min(1,Mathf.Abs(dot)));
            if(angle<1e-6f)return a;
            float u=Mathf.Sin((1-t)*angle)/Mathf.Sin(angle);
            float v=Mathf.Sin(t*angle)/Mathf.Sin(angle)*(dot<0?-1:1);
            return new Quaternion(a.x*u+b.x*v,a.y*u+b.y*v,a.z*u+b.z*v,a.w*u+b.w*v);
        }
        private Vector3 World(int bone)
        {
            Vector3 p=Vector3.zero;
            for(int i=bone;i>=0;i=data.parent[i])p=bones[i].localPosition+bones[i].localRotation*p;
            return p;
        }
        private DrakeRig(SkinData skin)
        {
            NinjaStarMesh=null;
            data=skin;
            bones=new Joint[data.parent.Length];
            for(int i=0;i<bones.Length;i++)bones[i]=new Joint();
        }
        public static void Verify(string dir,string samples,string directions)
        {
            var normal=new SkinData(Path.Combine(dir,"Greninja.bin"));
            var ash=new SkinData(Path.Combine(dir,"Ash.bin"));
            foreach(var skin in new[]{normal,ash})
            {
                foreach(var key in NinjaDirections)
                    if(!skin.clips.ContainsKey(key))throw new Exception("Missing "+key);
                foreach(float velocity in new[]{8.4f,13.05f,13.5f,19.58f})
                    new DrakeRig(skin).VerifyFootsteps(velocity);
                VerifyStops(skin);
                var rig=new DrakeRig(skin);
                foreach(var key in new[]{"Idle","Run","Rise","Fall","Tuck","WaterShuriken","Cut","AerialAce","SuperWaterShuriken","Bond","DoubleTeam"})
                    if(!skin.clips.ContainsKey(key))throw new Exception("Missing "+key);
                rig.Ninja(0,.01f,Vector3.zero);
                float idle=rig.World(skin.head).y;
                if(idle<.65f || idle>.90f)throw new Exception("Expected low crouch");
                rig.move="WaterShuriken";
                rig.duration=.30f;
                for(int i=0;i<=12;i++)rig.Ninja(i/30f,.01f,Vector3.zero);
                var flick=rig.World(skin.wrist);
                rig.move="SuperWaterShuriken";
                rig.duration=1.5f;
                for(int i=0;i<=28;i++)rig.Ninja(i/150f,.01f,Vector3.zero);
                var q=Quaternion.identity;
                for(int j=5;j>=0;j=skin.parent[j])q=rig.bones[j].localRotation*q;
                rig.bones[5].position=rig.World(5);
                rig.bones[5].rotation=q;
                float reach=(rig.World(skin.wrist)-rig.NinjaStarCenter).magnitude;
                Console.WriteLine($"Back grab wrist offset {reach:F3} m");
                if(reach>.24f)throw new Exception("Missed back shuriken");
                for(int i=29;i<=109;i++)rig.Ninja(i/150f,.01f,Vector3.zero);
                var high=rig.World(skin.wrist);
                for(int i=110;i<=115;i++)rig.Ninja(i/150f,.01f,Vector3.zero);
                var release=rig.World(skin.wrist);
                Console.WriteLine($"Crouch head y {idle:F2}, throw z {flick.z:F2}, high wrist y {high.y:F2}, release z {release.z:F2}");
                if(flick.z<1.1f || high.y<2.15f || release.z<high.z+.24f)throw new Exception("Missed release");
            }
            new DrakeRig(normal).Timeline(ash,samples);
            if(!string.IsNullOrEmpty(directions))new DrakeRig(normal).DirectionalTimeline(directions);
        }
        private void VerifyFootsteps(float velocity)
        {
            const float dt=1f/90;
            float worst=0,low=100,high=0,minBend=100;
            int contacts=0;
            for(int k=0;k<32;k++)
            {
                float deg=11.25f*k;
                var v=Euler(0,deg,0)*Vector3.forward*velocity;
                speed=v.magnitude;
                Vector3 previous=Vector3.zero;
                for(int i=0;i<96;i++)
                {
                    float phase=ninjaContactPhase;
                    Ninja(0,dt,v);
                    Vector3 ankle=World(57),knee=World(56),hip=World(55);
                    if(i>40 && phase>.04f && phase<ninjaContactPhase && ninjaContactPhase<.245f)
                    {
                        float drift=((ankle-previous)/dt+v).magnitude;
                        worst=Mathf.Max(worst,drift);
                        low=Mathf.Min(low,ankle.y);
                        high=Mathf.Max(high,ankle.y);
                        minBend=Mathf.Min(minBend,(knee-(ankle+hip)*.5f).magnitude);
                        ++contacts;
                    }
                    previous=ankle;
                }
                if(Mathf.Abs(Mathf.DeltaAngle(ninjaHeading,deg))>1)throw new Exception("Direction failed to settle at "+deg);
            }
            Console.WriteLine($"{velocity:F2} m/s, {contacts} foot contacts, peak slide {worst:F3} m/s, ankle {low:F3} to {high:F3} m, knee offset {minBend:F2} m.");
            if(contacts<95 || worst>.125f*velocity || low<.10f || high>.17f || minBend<.095f)
                throw new Exception("Unstable direction blend");
        }

        private static void VerifyStops(SkinData skin)
        {
            const float dt=1f/90;
            float low=10,step=0;
            // Test both lead feet, diagonal and lateral approaches, and both
            // natural braking and abrupt release of sprint input.
            for(int direction=0;direction<8;direction++)
            for(int phase=0;phase<6;phase++)
            {
                var rig=new DrakeRig(skin);
                rig.transform.position=Vector3.right*(phase/1.62f);
                var forward=Euler(0,45f*direction,0)*Vector3.forward;
                float previous=0;
                for(int i=0;i<121;i++)
                {
                    float amount=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(42,phase%2==0?73:47,i));
                    var v=forward*(19.58f*amount);
                    rig.speed=Mathf.Lerp(rig.speed,v.magnitude,1-Mathf.Exp(-14*dt));
                    rig.bank=Mathf.Lerp(rig.bank,-v.x,1-Mathf.Exp(-14*dt));
                    rig.Ninja(0,dt,v);
                    float y=rig.World(3).y;
                    if(i>42)
                    {
                        step=Mathf.Max(step,Mathf.Abs(y-previous));
                        // Independent underside samples from each toe pad.
                        float right=rig.NinjaHeight(68,new Vector3(.04f,-.049f,.148f));
                        float left=rig.NinjaHeight(59,new Vector3(-.04f,-.049f,.148f));
                        low=Mathf.Min(low,Mathf.Min(left,right));
                    }
                    previous=y;
                }
                if(rig.ninjaRaise>.004f)throw new Exception("Stance offset survived the stop");
            }
            Console.WriteLine($"48 sprint stops, minimum sole {low:F3} m, peak pelvis step {step:F3} m at 90 Hz.");
            if(low<-.016f || step>.092f)throw new Exception("Unexpected ground penetration or discontinuity during braking");
        }

        // Position and yaw precede each 73-joint pose so the preview can
        // project a ground reference independently of body and camera turns.
        private void DirectionalTimeline(string file)
        {
            const int fps=90;
            const float dt=1f/fps;
            Vector3 pos=Vector3.zero;
            float ease(float t,float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            using var w=new BinaryWriter(File.Create(file));
            for(int i=0;i<14*fps;i++)
            {
                float t=i*dt;
                float direction=45f*(ease(t,1.94f,2.22f)+ease(t,3.07f,3.40f)+ease(t,4.86f,5.19f)
                    +ease(t,5.80f,6.12f)+ease(t,7.15f,7.49f)+ease(t,8.13f,8.48f)
                    +ease(t,9.83f,10.11f)+ease(t,10.73f,11.04f));
                float facing=182*ease(t,11.24f,12.23f)-182*ease(t,12.52f,13.32f);
                float pace=13.05f+(13.5f-13.05f)*ease(t,4.65f,5.15f)+6.08f*ease(t,8.02f,8.53f);
                float magnitude=pace*ease(t,.42f,.71f)*(1-ease(t,13.2f,13.55f));
                var v=Euler(0,direction,0)*Vector3.forward*magnitude;
                transform.eulerAngles=new Vector3(0,facing,0);
                transform.position=pos;
                speed=Mathf.Lerp(speed,magnitude,1-Mathf.Exp(-14*dt));
                bank=Mathf.Lerp(bank,-v.x,1-Mathf.Exp(-14*dt));
                Ninja(0,dt,v);
                if(i%3==0)
                {
                    w.Write(t);w.Write(pos.x);w.Write(pos.z);w.Write(v.x);w.Write(v.z);w.Write(facing);w.Write(ninjaContactPhase);
                    foreach(var bone in bones)
                    {
                        var p=bone.localPosition;
                        var q=bone.localRotation;
                        w.Write(p.x);w.Write(p.y);w.Write(p.z);w.Write(q.x);w.Write(q.y);w.Write(q.z);w.Write(q.w);
                    }
                }
                pos+=Euler(0,facing,0)*v*dt;
            }
        }

        private void Timeline(SkinData ash,string file)
        {
            using var writer=string.IsNullOrEmpty(file)?null:new BinaryWriter(File.Create(file));
            const int fps=108;
            const float dt=1f/fps;
            float trail=10,runMin=10,runMax=0,spin=0,separation=0;
            var last=Vector3.up;
            for(int i=0;i<14*fps;i++)
            {
                float t=i*dt,u=0;
                float y=t>=2.05f && t<2.55f?12-40*(t-2.05f)
                    : t>=2.55f && t<3.15f?12-40*(t-2.55f)
                    : t>=3.15f && t<3.96f?12-40*(t-3.15f):0;
                if(i==(int)(2.55f*fps)+1)StartNinjaFlip();
                lift=Mathf.MoveTowards(lift,t>=2.05f && t<3.96f?1:0,dt*6);
                float target=(t>.65f && t<4.95f) || (t>=12.75f && t<13.65f)?8.4f:0;
                speed=Mathf.Lerp(speed,target,1-Mathf.Exp(-14*dt));
                move=null;
                void Skill(string key,float start,float seconds)
                {
                    if(t>=start && t<start+seconds){move=key;u=(t-start)/seconds;duration=seconds;}
                }
                Skill("WaterShuriken",4.4f,.30f);
                Skill("Cut",5.16f,.38f);
                Skill("AerialAce",5.81f,.5f);
                Skill("DoubleTeam",6.56f,.34f);
                Skill("Bond",7.1f,3.6f);
                if(t>=9.45f)data=ash;
                Skill("SuperWaterShuriken",11f,1.5f);
                Ninja(u,dt,new Vector3(0,y,speed));
                if(t>1.1f && t<2 || t>13.1f && t<13.6f)
                {
                    float z=World(3).z;
                    runMin=Mathf.Min(runMin,z);runMax=Mathf.Max(runMax,z);
                    trail=Mathf.Min(trail,Mathf.Min(World(43).z-World(45).z,World(31).z-World(33).z));
                }
                Vector3 axis=bones[3].localRotation*Vector3.up;
                if(t>=2.55f && t<3.1f)spin+=Mathf.Atan2(Vector3.Cross(last,axis).x,Vector3.Dot(last,axis))*Mathf.Rad2Deg;
                last=axis;
                if(t>9.45f && t<9.93f)separation=Mathf.Max(separation,(World(45)-World(33)).magnitude);
                foreach(var bone in bones)
                {
                    var p=bone.localPosition;
                    var q=bone.localRotation;
                    if(!(p.sqrMagnitude<10) || !(Mathf.Abs(Quaternion.Dot(q,q)-1)<.002f))
                        throw new Exception("Invalid pose "+i);
                    if(writer==null || i%3!=0)continue;
                    writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);
                    writer.Write(q.x);writer.Write(q.y);writer.Write(q.z);writer.Write(q.w);
                }
            }
            Console.WriteLine($"Wrist setback {trail:F2} m, fore-aft root travel {runMax-runMin:F3} m, flip {spin:F0} degrees, reveal span {separation:F2} m");
            if(trail<.58f || runMax-runMin>.08f)throw new Exception("Run must keep both arms back and a stable root");
            if(spin<315 || spin>405)throw new Exception("Expected one forward flip");
            if(separation<1.48f)throw new Exception("Expected open arms on Bond reveal");
            Console.WriteLine("Greninja and Ash motion checks passed.");
        }
    }
}
