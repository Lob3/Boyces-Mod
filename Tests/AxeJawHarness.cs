namespace SkyTrio
{
    using System;
    using System.IO;
    using System.Text;
    public sealed partial class DrakeRig
    {
        class Joint {
            public Vector3 position,localPosition;
            public Quaternion localRotation;
            public int parent;
            public void Write(BinaryWriter w){
                var p=localPosition;var q=localRotation;
                w.Write(p.x);w.Write(p.y);w.Write(p.z);w.Write(q.x);w.Write(q.y);w.Write(q.z);w.Write(q.w);
            }
        }
        class Skin { public Joint[] rest; public string[] names; }
        class Basis { public Vector3 InverseTransformDirection(Vector3 p)=>p; }
        Basis transform=new Basis();
        Joint[] bones;
        Joint normal=new Joint();
        Skin data=new Skin();
        string move;
        float ClawSide=1, speed, duration, castAge, lift=0, phase, bank=0, yaw=0, pitch=0;
        static Quaternion Axis(float deg,Vector3 v) {
            float t=deg*.5f*Mathf.Deg2Rad;
            v*=Mathf.Sin(t);
            return new Quaternion(v.x,v.y,v.z,Mathf.Cos(t));
        }
        static Quaternion Euler(float x,float y,float z) =>
            Axis(y,Vector3.up)*Axis(x,Vector3.right)*Axis(z,Vector3.forward);
        Vector3 World(string key,Vector3 p){
            for(int i=Array.IndexOf(data.names,key);i>=0;i=bones[i].parent)
                p=bones[i].localPosition+bones[i].localRotation*p;
            return normal.localRotation*p;
        }
        DrakeRig(string model){
            using var r=new BinaryReader(File.OpenRead(model));
            if(r.ReadInt32()!=0x31594B53)throw new Exception("Invalid model");
            int count=r.ReadInt32();
            bones=data.rest=new Joint[count];
            data.names=new string[count];
            for(int i=0;i<count;i++){
                data.names[i]=Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
                int parent=r.ReadInt32();
                var pos=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                bones[i]=new Joint{position=pos,localPosition=pos,parent=parent};
                r.ReadBytes(16);
            }
        }
        // Foremost claw and lowest heel on the supplied, fully weighted feet.
        Vector3 Toe(int side) => World(side==0?"LFoot":"RFoot",new Vector3(0,-.1014f,.5095f));
        Vector3 Sole(int side) => World(side==0?"LFoot":"RFoot",new Vector3(0,-.11f,.042f));
        void Run(string samples){
            using var w=string.IsNullOrEmpty(samples)?null:new BinaryWriter(File.Create(samples));
            float min=10f,max=-10f, arm=0, floor=10, dx=0;
            for(int frame=0;frame<1200;frame++){
                float dt=1f/120, t=frame*dt;
                speed=t>=1 && t<2.5f?7.5f:t>=6 && t<6.5f?35:0;
                phase+=dt*(2.65f+Mathf.Min(speed*.16f,2.5f));
                move=t<2.5f?null:t<3.58f?"Tail":t<5.02f?"Beam":t<5.54f?"Dance":t<9.6f?"Outrage":null;
                float u=move=="Tail"?Mathf.Repeat((t-2.5f)/.54f,1):move=="Beam"?(t-3.58f)/1.44f:
                        move=="Dance"?(t-5.02f)/.52f:0;
                if(move=="Outrage")RageAim(Vector3.forward,t<8?6.25f:12.5f,speed>1);
                else StopRage();
                duration=move=="Beam"?1.44f:.54f;
                castAge=u*duration;
                AxeJaw(u,dt,new Vector3(0,0,speed),0);
                var tip=World("Tail4",new Vector3(0,-.04f,-.474f));
                var hand=World("RHand",new Vector3(.2f,0,0));
                var foot=World("RFoot",new Vector3(0,-.11f,.11f));
                var jaw=World("Head",new Vector3(0,.01f,.402f));
                if(!(tip.magnitude<4 && hand.magnitude<3 && foot.magnitude<2 && jaw.magnitude<4))throw new Exception("Invalid pose");
                for(int s=0;s<2;s++)floor=Mathf.Min(floor,Mathf.Min(Sole(s).y,Toe(s).y));
                if(t<1) arm=Mathf.Max(arm,hand.y);
                if(move=="Tail"){
                    min=Mathf.Min(min,tip.z);max=Mathf.Max(max,tip.z);
                    if(Mathf.Abs(u-.44f)<.01f && tip.z<1.8f)throw new Exception("Tail missed strike frame");
                }
                if(move=="Outrage")dx=Mathf.Max(dx,Mathf.Abs(hand.z));
                if(w!=null && frame%4==0){
                    normal.Write(w);foreach(var j in bones)j.Write(w);
                }
            }
            Console.WriteLine($"1200 Haxorus poses, tail {min:F2} to {max:F2} m, lowest foot {floor:F3}, idle hand {arm:F2}, claw reach {dx:F2}");
            if(min> -1.65 || max<1.72 || floor<-.003 || arm>1.32 || dx<.65) throw new Exception("Pose envelope");
        }
        float CheckStride(Vector3 velocity,int fps){
            var last=new Vector3[2];
            int[] contacts={0,0},swings={0,0};
            float drift=0, forward=0, dt=1f/fps;
            for(int i=0;i<3*fps;i++){
                bank=-velocity.x;
                phase+=dt*4;
                AxeJaw(0,dt,velocity,0);
                if(i>=fps)forward+=World("Head",new Vector3(0,.01f,.402f)).z/(2*fps);
                for(int s=0;s<2;s++){
                    var foot=Sole(s);
                    if(!(foot.y>=-.002f && Toe(s).y>=-.002f && foot.y<.7f))throw new Exception("Foot clearance");
                    if(i>=fps){
                        if(foot.y<.0005f && last[s].y<.0005f){
                            contacts[s]++;
                            drift=Mathf.Max(drift,(foot-last[s]+velocity*dt).magnitude);
                        }
                        if(foot.y>.12f)swings[s]++;
                    }
                    last[s]=foot;
                }
            }
            for(int s=0;s<2;s++){
                if(contacts[s]<2 || swings[s]<fps/6)throw new Exception($"Missing stride {s} at {velocity.magnitude} m/s, {fps} fps");
            }
            if(drift>.005f)throw new Exception($"Foot drift {drift:F5} m at {velocity.magnitude} m/s, {fps} fps");
            return forward;
        }
        void CheckTransitions(){
            float minY=1,peak=0;
            var previous=Vector3.zero;
            for(int i=0;i<360;i++){
                const float dt=1f/120;
                float t=i*dt;
                lift=Mathf.MoveTowards(lift,t>=1 && t<1.8f?1:0,dt*6);
                var v=new Vector3(0,lift*(16-40*(t-1)),t<2.25f?9:0);
                float facing=Mathf.Repeat(330+Mathf.Clamp01((t-.3f)*2)*110,360);
                phase+=dt*4;
                AxeJaw(0,dt,v,facing);
                var tip=World("Tail4",new Vector3(0,-.04f,-.474f));
                if(i>0 && (tip-previous).magnitude>.25f)throw new Exception("Tail snapped on turn or landing");
                previous=tip;
                minY=Mathf.Min(minY,Mathf.Min(Toe(0).y,Toe(1).y));
                if(lift==1)peak=Mathf.Max(peak,Mathf.Min(Sole(0).y,Sole(1).y));
            }
            if(peak<.15f || minY<-.002f || Sole(0).y>.002f || Sole(1).y>.002f)throw new Exception("Jump/landing");
        }
        public static void Verify(string path,string samples){
            new DrakeRig(path).Run(samples);
            foreach(int fps in new[]{60,120,240}){
                float walk=new DrakeRig(path).CheckStride(Vector3.forward*2,fps);
                float run=new DrakeRig(path).CheckStride(Vector3.forward*7.5f,fps);
                float sprint=new DrakeRig(path).CheckStride(Vector3.forward*10.875f,fps);
                if(run<walk+.1f || sprint<run+.025f)throw new Exception($"Forward lean {walk}, {run}, {sprint}");
                foreach(var v in new[]{Vector3.forward*15,Vector3.forward*21.75f,Vector3.back*7.5f,
                        Vector3.right*7.5f,Vector3.left*7.5f,new Vector3(-4,0,6)})
                    new DrakeRig(path).CheckStride(v,fps);
            }
            new DrakeRig(path).CheckTransitions();
            Console.WriteLine("27 gait checks passed at 60, 120 and 240 fps. Verified turning, jumping, landing and stopping.");
        }
    }
}
