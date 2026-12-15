namespace SkyTrio
{
    using System;
    // Exercise the actual physics sampler and render dispatch. Only the final
    // pose functions are probes. Each species has its own skeleton tests.
    public sealed partial class DrakeRig
    {
        private class Node
        {
            public static implicit operator bool(Node n) => n!=null;
            public Vector3 position, eulerAngles=Vector3.zero;
            public bool turned;
            public Vector3 InverseTransformDirection(Vector3 v) =>
                turned ? new Vector3(-v.z,v.y,v.x) : v;
        }
        private class Body : Node
        {
            public bool hasEffectiveAuthority, isGrounded=true, isSprinting=true, flip;
            public Vector3 velocity, aimDirection=Vector3.forward;
            public Vector3 footPosition => position-Vector3.up;
            public Node transform => this;
            public Body characterMotor => this;
            public Body inputBank => this;
            public Body body => this;
            public bool HasBuff(int key) => key==SurvivorPack.FlipBuff && flip;
        }
        private static class SurvivorPack { public const int BondBuff=1,MegaBuff=2,FlipBuff=3; }
        private static class ArceusSpirit { public static bool Down(Body b) => false; }
        private static class Time { public static float time,deltaTime; public static double fixedTimeAsDouble; }
        private Node normal=new Node(), mega=new Node(), transform=new Node();
        private Body body=new Body(),model;
        private object data=new object();
        private bool evolved,receivedFlip,flying,inShot=false;
        private string species,move=null,seen;
        private float speed,travelSpeed,lift,phase,pitch,yaw,bank,castAge,localReveal=0,duration=1,ascentStart=0;
        private Vector3 observed;
        private int flips;
        private void StartNinjaFlip() => flips++;
        private void SetMega(bool on) => evolved=on;
        private void Dragon(float u,float dt,Vector3 v) { seen="Dragonite"; observed=v; }
        private void Ninja(float u,float dt,Vector3 v) { seen="Greninja"; observed=v; }
        private void AxeJaw(float u,float dt,Vector3 v,float facing) { seen="Haxorus"; observed=v; }
        private void Deity(float u,bool sprint,bool down) { seen="Arceus"; }
        private void Serpent(float u,float dt,Vector3 v) { seen="Rayquaza"; observed=v; }
        /* LateUpdate */

        private static void Check(bool pass,string name)
        {
            if (!pass) throw new Exception(name);
        }

        private void Follow(int hz,string name)
        {
            species=name;
            Time.fixedTimeAsDouble=0;
            Time.deltaTime=1f/hz;
            var start=new Vector3(534,30,-215);
            body.position=start;
            FixedUpdate();
            Check(PoseVelocity()==Vector3.zero,"Spawn spike");
            int tick=0;
            for(int frame=1;frame<=hz*2;frame++)
            {
                Time.time=(float)frame/hz;
                while((tick+1)*hz<=frame*50)
                {
                    tick++;
                    Time.fixedTimeAsDouble=tick/50d;
                    // Zero motor velocity on the observer, even as snapshots advance.
                    body.position=start+Vector3.forward*(tick*.18f);
                    FixedUpdate();
                }
                LateUpdate();
                if (frame>hz/2)
                {
                    Check(seen==name && Mathf.Abs(speed-9)<.04f && lift==0,"Frozen remote "+name);
                    Check(name=="Arceus" || (observed-Vector3.forward*9).magnitude<.002f,"Wrong stride");
                }
            }
            Check(body.velocity==Vector3.zero,"Presentation must not drive physics");
            transform.turned=true;
            LateUpdate();
            Check(name=="Arceus" || observed.x < -8.9f,"Aim turn lost strafe");
            body.isGrounded=false;
            body.flip=true;
            for(int i=0;i<26;i++)
            {
                Time.fixedTimeAsDouble+=.02;
                body.position+=Vector3.up*.16f;
                FixedUpdate();
                Time.deltaTime=.02f;
                LateUpdate();
            }
            Check(lift>.99f && travelSpeed>7.95f && speed<.04f,"Vertical motion lost");
            Check(name=="Arceus" || observed.y>7.9f,"Climb lost");
            Check(name!="Greninja" || flips==1,"Repeated second jump");
            body.isGrounded=true;
            for(int i=0;i<26;i++)
            {
                Time.fixedTimeAsDouble+=.02;
                FixedUpdate();
                LateUpdate();
            }
            Check(speed<.01f && travelSpeed<.04f && lift==0,"Remote did not settle");
            body.position+=Vector3.right*150;
            Time.fixedTimeAsDouble+=.02;
            FixedUpdate();
            Check(PoseVelocity()==Vector3.zero,"Warp spike");
            body.hasEffectiveAuthority=true;
            body.velocity=Vector3.back*12;
            FixedUpdate();
            Check(PoseVelocity()==body.velocity,"Owner or server clone lost motor velocity");
            body.hasEffectiveAuthority=false;
            body.position+=Vector3.right;
            FixedUpdate();
            Check(PoseVelocity()==Vector3.zero,"Ownership switch");
            Time.fixedTimeAsDouble+=.02;
            body.position+=Vector3.left*.2f;
            FixedUpdate();
            Check(PoseVelocity().x<0,"Ignored new samples");
            model=new Body();
            LateUpdate();
            Check(PoseVelocity()==Vector3.zero,"Reused a previous body's motion");
            OnDisable();
            flying=true;
            LateUpdate();
            Check(lift>0,"Flight flag lost");
        }
        public static void Verify()
        {
            foreach (int hz in new[]{30,60,144,240})
                foreach (string name in new[]{"Greninja","Dragonite","Haxorus","Arceus","Rayquaza"})
                    new DrakeRig().Follow(hz,name);
            Console.WriteLine("Verified remote pose dispatch for five survivors at 30/60/144/240 Hz, flight, stops, warps and authority changes.");
        }
    }
}
