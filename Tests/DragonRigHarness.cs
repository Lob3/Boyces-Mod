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
        public string[] names;
        public Pose[] rest;
        public SkinData(string path)
        {
            using var r = new BinaryReader(File.OpenRead(path));
            string Key() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
            if (r.ReadInt32()!=0x31594B53) throw new Exception("Invalid skin");
            parent = new int[r.ReadInt32()];
            names=new string[parent.Length];
            rest=new Pose[parent.Length];
            for(int i=0;i<parent.Length;i++)
            {
                var key=Key();
                if(key=="head_17") head=i;
                names[i]=key.Substring(0,key.LastIndexOf('_'));
                if(key=="right_hand_29") wrist=i;
                parent[i]=r.ReadInt32();
                rest[i]=new Pose(r);
            }
            if(head!=7 || wrist!=35 || parent.Length!=80) throw new Exception("Unexpected Dragonite rig");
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
            public Vector3 localPosition, position = Vector3.zero;
            public Quaternion localRotation=Quaternion.identity;
            public static implicit operator bool(Joint j) => j!=null;
        }
        Joint normal = new Joint();
        Joint[] bones;
        SkinData data;
        float pitch=0,yaw=0,bank=0,speed=0,lift=0;
        string move;
        float phase=0,castAge=0,duration=0,ClawSide=-1;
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
            return normal.localPosition+normal.localRotation*p;
        }
        private DrakeRig(SkinData skin)
        {
            data=skin;
            bones=new Joint[data.parent.Length];
            for(int i=0;i<bones.Length;i++)bones[i]=new Joint{localPosition=data.rest[i].position,localRotation=data.rest[i].rotation};
        }
        public static void Verify(string model,string samples)
        {
            var skin=new SkinData(model);
            foreach(var key in new[]{"Idle","Run","Walk","Air","Claw","Punch","Beam"})
                if(!skin.clips.ContainsKey(key))throw new Exception("Missing "+key);
            new DrakeRig(skin).Timeline(samples);
        }
        private static void CheckPose(Joint bone,BinaryWriter writer,int i)
        {
            var p=bone.localPosition;
            var q=bone.localRotation;
            if(!(p.sqrMagnitude<25) || !(Mathf.Abs(Quaternion.Dot(q,q)-1)<.002f))
                throw new Exception("Invalid pose "+i);
            if(writer==null)return;
            writer.Write(p.x);writer.Write(p.y);writer.Write(p.z);
            writer.Write(q.x);writer.Write(q.y);writer.Write(q.z);writer.Write(q.w);
        }
        private void Timeline(string file)
        {
            using var writer=string.IsNullOrEmpty(file)?null:new BinaryWriter(File.Create(file));
            const int fps=72;
            const float dt=1f/fps;
            float high=-10,low=10,runHigh=-10,runLow=10,tail=0;
            Vector3 lastTail=Vector3.zero;
            float left=0,right=0,punch=0,feet=0;
            for(int i=0;i<10.25f*fps;i++)
            {
                float t=i*dt;
                bool flying=t>=3.36f && t<7.4f;
                float z=t<.9f ? 0 : t<2f ? 7.5f : t<3.36f ? 12.75f : t<4.04f ? 5 :
                    t<5 ? 0 : t<6.25f ? 14 : t<7.12f ? 22 : 0;
                float y=t>=3.36f && t<4.04f ? 9 : t>=7.12f && t<7.4f ? -7 : 0;
                float x=t>=5 && t<7.12f ? 7*Mathf.Sin((t-5)*3.9f) : 0;
                move=null;
                void Skill(string key,float start,float seconds)
                {
                    if(t<start || t>=start+seconds)return;
                    move=key;
                    castAge=t-start;
                    duration=seconds;
                }
                Skill("Agility",2f,.34f);
                Skill("Agility",6.25f,.34f);
                Skill("Claw",7.8f,Balance.ClawTime);
                Skill("Claw",7.8f+Balance.ClawTime,Balance.ClawTime);
                Skill("Punch",8.95f,Balance.PunchTime);
                ClawSide=t<7.8f+Balance.ClawTime?1:-1;
                if(move=="Agility" && castAge<Balance.AgilityBurst)
                    z+=Balance.AgilityDistance(7.5f)*(Balance.AgilityProgress(castAge+dt)-Balance.AgilityProgress(castAge))/dt;
                float blend=1-Mathf.Exp(-14*dt);
                speed=Mathf.Lerp(speed,Mathf.Sqrt(z*z+x*x),blend);
                bank=Mathf.Lerp(bank,-x,blend);
                pitch=Mathf.Lerp(pitch,-y*1.7f,blend);
                yaw=Mathf.Lerp(yaw,x*.7f,blend);
                lift=Mathf.MoveTowards(lift,flying?1:0,dt*6);
                phase+=dt*(2.65f+Mathf.Min(speed*.16f,2.5f));
                Dragon(move!=null?castAge/duration:0,dt,new Vector3(x,y,z));
                var w=i%2==0?writer:null;
                CheckPose(normal,w,i);
                foreach(var bone in bones)CheckPose(bone,w,i);
                if(t>=1.16f && t<2)
                {
                    float foot=World(58).z-World(65).z;
                    runHigh=Mathf.Max(runHigh,foot);runLow=Mathf.Min(runLow,foot);
                }
                if(t>4.15f && t<5)
                {
                    float wing=World(42).y-World(39).y;
                    high=Mathf.Max(high,wing);low=Mathf.Min(low,wing);
                }
                if(move=="Claw" || move=="Punch")
                {
                    feet=Mathf.Max(feet,Mathf.Max(World(58).y,World(65).y));
                    if(move=="Punch")punch=Mathf.Max(punch,World(35).z);
                    else if(ClawSide>0)right=Mathf.Max(right,World(35).z);
                    else left=Mathf.Max(left,World(28).z);
                }
                Vector3 tip=World(55);
                if(i>0)tail=Mathf.Max(tail,(tip-lastTail).magnitude);
                lastTail=tip;
            }
            Console.WriteLine($"Stride {runHigh-runLow:F2} m, hovering wing travel {high-low:F2} m, maximum tail step {tail:F2} m at {fps} Hz.");
            Console.WriteLine($"Wrist reach left/right/punch {left:F2}/{right:F2}/{punch:F2} m, highest grounded attack foot joint {feet:F2} m.");
            if(left<.54f || right<.54f || punch<.5f)throw new Exception("Expected alternating swipes and an extended punch.");
            if(feet>.21f || tail>.55f)throw new Exception("An airborne hip displaced the grounded stance or tail.");
            if(runHigh-runLow<.20f || high-low<.08f)throw new Exception("Expected active stride and wingbeats.");
        }
    }
}
