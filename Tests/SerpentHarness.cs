
namespace SkyTrio
{
    using System.IO;
    using System.Text;

    public sealed partial class DrakeRig
    {
        private sealed class Transform
        {
            public Vector3 localScale=Vector3.one;
            public Vector3 localPosition;
            public Vector3 position => localPosition;
            public Quaternion localRotation = Quaternion.identity;
            public Quaternion rotation => localRotation;
            public Vector3 InverseTransformDirection(Vector3 d) => Inverse(localRotation) * d;
            public void Write(BinaryWriter w)
            {
                w.Write(localPosition.x); w.Write(localPosition.y); w.Write(localPosition.z);
                w.Write(localRotation.x); w.Write(localRotation.y); w.Write(localRotation.z); w.Write(localRotation.w);
            }
        }
        private sealed class Motor
        {
            public Vector3 velocity;
            public bool isSprinting;
            public static implicit operator bool(Motor m) => m != null;
        }
        private sealed class SkinData
        {
            public string[] names;
            public int[] parent;
            public int head;
            public Transform[] rest;
        }
        private static class MegaEvolution { public const float Reveal = 2.65f; }
        private static class Time { public const float time = 0; }
        private bool flying = true, evolved;
        private float phase, speed, travelSpeed, pitch = 0, yaw = 0, bank = 0, castAge = 0, duration = 5.15f;
        private Motor body = new Motor();
        private void Serpent(float u, float dt) =>
            Serpent(u, dt, transform.InverseTransformDirection(body.velocity));
        private string move;
        private Transform transform = new Transform(), normal = new Transform(), mega = new Transform();
        private Transform[] bones;
        private SkinData data = new SkinData();
        private int end;
        private static Quaternion Turn(float degrees, Vector3 axis)
        {
            float half = degrees * Mathf.Deg2Rad * .5f;
            var p = axis * Mathf.Sin(half);
            return new Quaternion(p.x, p.y, p.z, Mathf.Cos(half));
        }
        private static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x,-q.y,-q.z,q.w);
        private static Quaternion Euler(float x, float y, float z) =>
            Turn(y,Vector3.up)*Turn(x,Vector3.right)*Turn(z,Vector3.forward);
        private static Quaternion LookRotation(Vector3 d,Vector3 up) =>
            Euler(-Mathf.Asin(d.y)*Mathf.Rad2Deg,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
        private static Quaternion Slerp(Quaternion a, Quaternion b, float t)
        {
            if (t >= 1) return b;
            float dot = Mathf.Clamp(Quaternion.Dot(a,b),-1,1);
            float theta = Mathf.Acos(Mathf.Abs(dot));
            if (theta < .0001f) return a;
            float x = Mathf.Sin(theta*(1-t))/Mathf.Sin(theta);
            float y = Mathf.Sign(dot)*Mathf.Sin(theta*t)/Mathf.Sin(theta);
            return new Quaternion(a.x*x+b.x*y, a.y*x+b.y*y, a.z*x+b.z*y, a.w*x+b.w*y);
        }
        private DrakeRig(string file, bool isMega)
        {
            evolved = isMega;
            using (var r = new BinaryReader(File.OpenRead(file)))
            {
                Require(r.ReadInt32()==0x31594b53, "Missing SKY1");
                int count = r.ReadInt32();
                data.names = new string[count];
                data.parent = new int[count];
                data.rest = new Transform[count];
                bones = new Transform[count];
                for (int i = 0; i < count; i++)
                {
                    string name = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
                    int suffix = name.LastIndexOf('_');
                    data.names[i] = suffix > 0 && int.TryParse(name.Substring(suffix+1),out _) ? name.Substring(0,suffix) : name;
                    data.parent[i] = r.ReadInt32();
                    var p = new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    Require(r.ReadSingle()==0 && r.ReadSingle()==0 && r.ReadSingle()==0 && r.ReadSingle()==1, "Nonidentity bind");
                    data.rest[i] = new Transform { localPosition=p };
                    bones[i] = new Transform { localPosition=p };
                    if (data.names[i]=="Head") data.head = i;
                    if (data.names[i]=="EndTail15" || data.names[i]=="Tail11" && evolved) end = i;
                }
            }
        }
        private static void Require(bool passed, string hint) { if (!passed) throw new Exception(hint); }

        private Vector3 Point(int i)
        {
            Vector3 p=Vector3.zero;
            for (; i>=0; i=data.parent[i]) p = bones[i].localPosition + bones[i].localRotation*p;
            var form = evolved ? mega : normal;
            return form.localPosition + form.localRotation*p;
        }

        private Vector3 FaceDirection(Vector3 local)
        {
            for(int i=data.head;i>=0;i=data.parent[i]) local=bones[i].localRotation*local;
            return (evolved?mega:normal).localRotation*local;
        }

        private void CheckStreamers()
        {
            foreach(string side in new[]{"L","R"})
            foreach(string group in new[]{"A","B","C"})
            {
                string id = side+"Feeler"+group;
                int first = Array.IndexOf(data.names,id+(group=="A"?"02":"01"));
                int last = Array.IndexOf(data.names,id+(group=="A"?"29":group=="B"?"15":"11"));
                var line = (Point(last)-Point(first)).normalized;
                Require(Vector3.Dot(line, Vector3.back)>.986f,id+" must trail the flight axis");
                for(int j=first+1; j<last; j++)
                    Require(Vector3.Cross(Point(j)-Point(first),line).magnitude<.16f,id+" whipped out of the sprint wake");
            }
        }

        private void Sample(string name, BinaryWriter w)
        {
            const float dt = 1f/60;
            int waist = Array.IndexOf(data.names,"Waist");
            float wide=0, narrow=0, f1=0, f2=0, minY=10, glideSpan=0, sprintSpan=0;
            Vector3 lastHead=Vector3.zero, lastTail=Vector3.zero;
            for (int frame = 0; frame < 420; frame++)
            {
                body.isSprinting = frame>=240 && frame<336;
                speed = travelSpeed = frame<60 || frame>=360 ? 0 : frame<240 ? 7.5f : frame<336 ? 12.75f : 81;
                body.velocity = Vector3.forward*speed;
                phase += dt*(2.65f+Mathf.Min(speed*.16f,2.5f));
                if (frame==336) { move="Ascent"; LockAscent(Vector3.forward); }
                if (frame==360) EndAscent();
                float prev = wavePhase;
                Serpent(0,dt);
                float hz = Mathf.Repeat(wavePhase-prev,2*Mathf.PI)/(2*Mathf.PI*dt);
                if (w!=null) (evolved?mega:normal).Write(w);
                for (int i=0; i<bones.Length; i++)
                {
                    if (w!=null) bones[i].Write(w);
                    if (i!=waist) Require((bones[i].localPosition-data.rest[i].localPosition).sqrMagnitude<1e-9f,"stretch");
                    var q = bones[i].localRotation;
                    Require(Mathf.Abs(Quaternion.Dot(q,q)-1)<.0001f,"rotation");
                    if (data.names[i].StartsWith("Tail")) minY=Mathf.Min(minY,Point(i).y);
                }
                var tail = Point(end);
                var head = Point(data.head);
                // Include the uncoiling and sprint transitions. The injected
                // Ascent at frame 336 skips its windup, tested separately below.
                if(frame>0 && frame<336)
                {
                    Require((head-lastHead).magnitude<.18f,"Head snapped while changing speed");
                    Require((tail-lastTail).magnitude<.60f,"Tail snapped while changing speed");
                }
                lastHead=head; lastTail=tail;
                float span = head.z - tail.z;
                if (frame>=100 && frame<240) { wide=Mathf.Max(wide,Mathf.Abs(tail.x)); f1=hz; glideSpan+=span/140; }
                if (frame>=260 && frame<336) { narrow=Mathf.Max(narrow,Mathf.Abs(tail.x)); f2=hz; sprintSpan+=span/76; }
                if (frame>=260 && frame<360)
                {
                    if(evolved) CheckStreamers();
                    foreach(string side in new[]{"L","R"})
                    {
                        Vector3 arm=Point(Array.IndexOf(data.names,side+"Hand"))-Point(Array.IndexOf(data.names,side+"Arm"));
                        Require(arm.z < -.25f && arm.y > -.25f,"Tuck claws along the body");
                    }
                }
                if (evolved && frame>=336 && frame<360)
                    foreach (string tip in new[]{ "LFeelerC11", "RFeelerC11" })
                        Require(Point(Array.IndexOf(data.names,tip)).z < tail.z - 1.6f,"streamers trail the dash");
                if (frame>=336 && frame<360)
                    Require(span>5.15f && Mathf.Abs(tail.x)<.002f && Mathf.Abs(tail.y-1.2f)<.002f,"straight attack");
            }
            Console.WriteLine($"{name} lateral reach {wide:F2} -> {narrow:F2} m, rate {f1:F2} -> {f2:F2} Hz, extension {glideSpan:F2} -> {sprintSpan:F2} m, lowest tail joint {minY:F2} m");
            Require(wide>.42f && narrow<wide*.37f && narrow>.06f,"sprint amplitude");
            Require(f2>f1*1.35f && sprintSpan>glideSpan+.27f,"sprint frequency and extension");
            Require(minY>.25f && glide==0 && rush==0,"return to hover and floor clearance");
            if(evolved)
            {
                body.isSprinting=true; speed=travelSpeed=12.75f;
                body.velocity=Vector3.forward*speed;
                for(int step=0;step<90;step++)
                {
                    yaw=40*Mathf.Sin(.21f*step);
                    pitch=50*Mathf.Cos(.21f*step);
                    Serpent(0,dt);
                    if(step>30) CheckStreamers();
                }
                pitch=yaw=speed=travelSpeed=0;
                body.velocity=Vector3.zero;
                body.isSprinting=false;
            }
            foreach (var d in new[]{Vector3.up,Vector3.down,new Vector3(.4f,.7f,-.3f).normalized})
            {
                move="AscentCharge"; PrimeAscent(d);
                for(int tick=0; tick<=32;tick++) { castAge=tick/60f; Serpent(0,dt); }
                var readyHead=Point(data.head);
                move="Ascent"; LockAscent(d);
                Serpent(0,dt);
                Require((readyHead-Point(data.head)).magnitude<.001f,"No launch pose discontinuity");
                Require(Vector3.Dot((Point(data.head)-Point(end)).normalized,d)>.9999f,"pitch lock");
                for(int i=1;i<=36;++i)
                {
                    transform.localRotation=Euler(0,4*i,0);
                    Serpent(0,dt);
                    var axis=transform.localRotation*(Point(data.head)-Point(end)).normalized;
                    Require(Vector3.Dot(axis,d)>.9999f,"A turn pulled Dragon Ascent off its world-space aim");
                }
                transform.localRotation=Quaternion.identity;
                EndAscent();
            }
            // The two models have different pitch offsets at the muzzle.
            // Check where the face actually points while steering a live beam.
            move="Beam"; speed=travelSpeed=7.5f; body.velocity=Vector3.forward*speed;
            int jaw=Array.IndexOf(data.names,"Jaw");
            float beamAlignment=1;
            for(int step=0;step<300;step++)
            {
                castAge=step*dt;
                yaw=38*Mathf.Sin(2*castAge);
                pitch=44*Mathf.Cos(3*castAge);
                Serpent(castAge/duration,dt);
                if(castAge<1)continue;
                Require(bones[jaw].localRotation.x>.21f,"sustained jaw pose");
                var direction=FaceDirection(Euler(evolved?5:-10,0,0)*Vector3.forward);
                var aim=Euler(pitch,yaw,0)*Vector3.forward;
                beamAlignment=Mathf.Min(beamAlignment,Vector3.Dot(direction,aim));
            }
            Require(beamAlignment>.975f,$"Beam aim lost under steering ({beamAlignment:F3})");
        }

        private void CheckHoverAndMeteor()
        {
            const float dt=.01f;
            int jaw=Array.IndexOf(data.names,"Jaw");
            float left=10,right=-10,low=10,high=-10,clearance=10;
            var previous=Vector3.zero;
            // Open into a glide. Stop, then float in a loose S for a full cycle.
            for(int i=0;i<600;i++)
            {
                speed=travelSpeed=i<130?7.5f:0;
                body.velocity=Vector3.forward*speed;
                phase+=dt*(2.65f+speed*.16f);
                Serpent(0,dt);
                var head=Point(data.head);
                var tail=Point(end);
                if(i>0) Require((tail-previous).magnitude<.38f,"Tail jumped during hover transition");
                previous=tail;
                if(i<200)continue;
                Require(head.y-tail.y>.8f && head.z-tail.z>3.1f && head.z-tail.z<4.85f,"Missing long suspended hover");
                left=Mathf.Min(left,head.x);right=Mathf.Max(right,head.x);
                low=Mathf.Min(low,head.y);high=Mathf.Max(high,head.y);
                for(int j=end;j>=0;j=data.parent[j])clearance=Mathf.Min(clearance,Point(j).y);
            }
            Require(right-left>.20f && high-low>.13f,"Missing hover motion");
            Require(clearance>.10f,$"Grounded hover intersects floor at {clearance:F3} m");

            // Launch at the same absolute time as DracoMeteor.Tick. Use the
            // actual mouth offsets in DrakeRig.MakeForm, including Mega's chin.
            var mouth=(evolved?new Vector3(0,-.08f,.45f):new Vector3(0,-.05f,.56f)).normalized;
            move="Meteor";
            duration=Balance.MeteorTime;
            for(int i=0;i<=140;i++)
            {
                castAge=i*dt;
                phase+=dt*2.65f;
                Serpent(castAge/duration,dt);
                var muzzle=FaceDirection(mouth);
                float opening=bones[jaw].localRotation.x;
                if(i==18) Require(muzzle.y>.8f && opening>.25f,"Meteor launched before lifting the jaw");
                if(i>=65) Require(Mathf.Abs(muzzle.y)<.31f && opening<.05f,"Meteor pose did not release");
            }
        }
        // Fly the same inputs in opposite directions with matched wave clocks.
        // Subtracting the poses isolates steering from the normal travelling wave.
        private void Fly(float dt, float heading, float climbAngle)
        {
            transform.localRotation = Euler(0,heading,0);
            body.isSprinting = true;
            pitch = -climbAngle;
            Vector3 local = Euler(pitch,0,0)*Vector3.forward*12.75f;
            body.velocity = transform.localRotation*local;
            speed = local.z;
            travelSpeed = local.magnitude;
            phase += dt*(2.65f+Mathf.Min(speed*.16f,2.5f));
            Serpent(0,dt);
        }

        // A rigid whole-form turn can point the model in the right direction
        // but should not count as a bend propagating from the neck to the tail.
        private Vector3 Bend(int waist,int rear)
        {
            var frontAxis=(Point(data.head)-Point(waist)).normalized;
            var rearAxis=(Point(rear)-Point(end)).normalized;
            return Vector3.Cross(rearAxis,frontAxis);
        }

        private Vector3 CheckFlight(DrakeRig mirror,int fps)
        {
            float dt=1f/fps;
            int waist=Array.IndexOf(data.names,"Waist");
            int rear=Array.IndexOf(data.names,evolved?"Tail08":"Tail12");
            var tips=evolved?new[]{"LFeelerA29","RFeelerA29","LFeelerB15","RFeelerB15","LFeelerC11","RFeelerC11"}:Array.Empty<string>();
            int[] watch=new int[4+tips.Length];
            watch[0]=data.head; watch[1]=waist; watch[2]=rear; watch[3]=end;
            for(int i=0;i<tips.Length;++i)watch[4+i]=Array.IndexOf(data.names,tips[i]);
            var previous=new Vector3[watch.Length];
            var trail=new float[tips.Length];
            float turnBend=0, pitchBend=0, turn=0, vertical=0, maxStep=0, recovery=0;
            for(int i=0;i<=fps*5;++i)
            {
                float t=i*dt;
                // Cross north while banking, recover, then climb and dive.
                float yawChange=130*Mathf.Clamp(t-1,0,.75f);
                float tilt=50*(Mathf.Clamp01((t-2.5f)*4)-Mathf.Clamp01((t-3.5f)*4));
                Fly(dt,332+yawChange,tilt);
                mirror.Fly(dt,332-yawChange,-tilt);
                var bend=.5f*(Bend(waist,rear)-mirror.Bend(waist,rear));
                var axis=(Point(data.head)-Point(end)).normalized;
                var other=(mirror.Point(data.head)-mirror.Point(end)).normalized;
                if(t>=1 && t<2.5f)
                {
                    turnBend=Mathf.Max(turnBend,bend.y);
                    turn=Mathf.Max(turn,.5f*(other.x-axis.x));
                    for(int j=0;j<tips.Length;++j)
                    {
                        int index=watch[j+4];
                        var anchor=j<4?data.head:end;
                        var a=Point(index)-Point(anchor);
                        var b=mirror.Point(index)-mirror.Point(anchor);
                        trail[j]=Mathf.Max(trail[j],.5f*(a.x-b.x));
                    }
                }
                if(t>=2.5f && t<3.5f)
                {
                    pitchBend=Mathf.Max(pitchBend,-bend.x);
                    vertical=Mathf.Max(vertical,.5f*(axis.y-other.y));
                }
                if(t>4.8f) recovery=Mathf.Max(recovery,(axis-other).magnitude);
                for(int j=0;j<watch.Length;++j)
                {
                    var p=Point(watch[j]);
                    Require(p.sqrMagnitude<64,"Invalid position in a turn");
                    if(t>.8f)maxStep=Mathf.Max(maxStep,(p-previous[j]).magnitude/dt);
                    previous[j]=p;
                }
            }
            string label=(evolved?"Mega":"Rayquaza")+" at "+fps+" Hz";
            Require(turnBend>.40f && turn>.25f,$"{label} needs a curved turn, bend {turnBend:F3}, trail {turn:F3}");
            Require(pitchBend>.30f && vertical>.52f,$"{label} climb and dive, bend {pitchBend:F3}, lift {vertical:F3}");
            Require(maxStep<28f && recovery<.03f,$"{label} joint motion {maxStep:F1} m/s, recovery {recovery:F3}");
            for(int i=0;i<tips.Length;++i)
                Require(trail[i]>.025f,$"{label} {tips[i]} failed to trail the turn ({trail[i]:F3} m)");
            return new Vector3(turnBend,pitchBend,turn);
        }
        private void CheckTakeoff(int hz)
        {
            var watch=new List<int>{data.head,end};
            if(evolved) foreach(string side in new[]{"L","R"})
                foreach(string part in new[]{"A29","B15","C11"})
                    watch.Add(Array.IndexOf(data.names,side+"Feeler"+part));
            var previous=new Vector3[watch.Count];
            var first=new Vector3[watch.Count];
            var excursion=new float[watch.Count];
            float dt=1f/hz,fastest=0;
            for(int step=0;step<9*hz;step++)
            {
                float t=step*dt;
                // A full start/stop, then two short taps during recovery.
                bool moving=t>=3.5f && t<5 || t>=5.18f && t<5.33f || t>=5.5f && t<6.6f;
                speed=travelSpeed=moving?7.5f:0;
                body.velocity=Vector3.forward*speed;
                phase+=dt*(2.65f+speed*.16f);
                float prior=glide;
                Serpent(0,dt);
                Require(Mathf.Abs(glide-prior)<4*dt,"Uncoiling discontinuity");
                if(t>=4.6f && t<5) Require(glide>.99f,"Did not enter flight");
                for(int k=0;k<watch.Count;k++)
                {
                    var p=Point(watch[k]);
                    if(step>0) fastest=Mathf.Max(fastest,(p-previous[k]).magnitude/dt);
                    if(k>=2 && t<3.5f)
                    {
                        int root=watch[k]-(k%3==2?28:k%3==0?14:10);
                        var relative=p-Point(root);
                        if(step==0) first[k]=relative;
                        excursion[k]=Mathf.Max(excursion[k],(relative-first[k]).magnitude);
                        Require(p.y>.05f && relative.z<-.6f,"Idle streamer folded through its socket");
                    }
                    previous[k]=p;
                }
            }
            Require(glide==0 && glideRate==0 && fastest<22,$"Tap recovery at {hz} Hz, peak joint speed {fastest:F2}");
            for(int k=2;k<watch.Count;k++)
                Require(excursion[k]>.25f,$"Rigid streamer at rest: {data.names[watch[k]]}");
        }

        private void CheckAscent(int hz, bool vertical)
        {
            duration=Balance.AscentLength;
            int jaw=Array.IndexOf(data.names,"Jaw");
            bool launched=false,roared=false,dove=false;
            var initial=Euler(0,137,0);
            var facing=initial*Vector3.forward;
            var right=initial*Vector3.right;
            for(int j=0;j<=Mathf.CeilToInt(duration*hz);j++)
            {
                float t=(float)j/hz;
                // Turn the motor through several revolutions. A slight
                // sideways shove used to spin the entire vertical pose.
                transform.localRotation=Euler(0,137+355*t,0);
                var push=new Vector3(.035f*Mathf.Sin(t*17),0,.033f*Mathf.Cos(t*17));
                var down=vertical ? (Vector3.down+push*.6f).normalized
                    : new Vector3(42,-Balance.AscentHeight,-17).normalized;
                var d=t<Balance.AscentApex?(Vector3.up+push).normalized:down;
                AscentPose(d,t);
                Serpent(t/duration,1f/hz);
                float size = (evolved?mega:normal).localScale.x;
                if(t>=Balance.AscentApex && t<Balance.AscentReveal)
                    Require(size<.002f && size>0,"Dragon did not vanish at the crest");
                if(t>=Balance.AscentReveal || t<1.6f)
                    Require(Mathf.Abs(size-1)<.0001f,"Unexpected visual scale outside the sky interval");
                var line=transform.rotation*(Point(data.head)-Point(end));
                Require(line.magnitude<6.5f && line.magnitude>.2f,"Ascent skeleton bounds");
                var faceRight=transform.rotation*FaceDirection(Vector3.right);
                if(t>=Balance.AscentCharge && t<Balance.AscentApex)
                {
                    var muzzle=transform.rotation*FaceDirection(Euler(evolved?5:-10,0,0)*Vector3.forward);
                    Require(Vector3.Dot(muzzle,Vector3.up)>.9999f,"Ascent launch pitch");
                    if (t>1.04f) Require(Vector3.Dot(line.normalized,Vector3.up)>.999f,"Tail missed climb");
                    Require(Vector3.Dot(faceRight,right)>.9999f && Vector3.Dot(AscentUp,-facing)>.9999f,
                        "Parent yaw or motor jitter spun the vertical ascent");
                    launched=true;
                }
                if(t>Balance.AscentReveal+.23f && t<Balance.AscentDive-.48f)
                {
                    var muzzle=transform.rotation*FaceDirection(Euler(evolved?5:-10,0,0)*Vector3.forward);
                    Require(Vector3.Dot(muzzle,AscentUp)>.22f && bones[jaw].localRotation.x>.32f,
                        "Chin and jaw did not lift for the close-up");
                    Require(Vector3.Dot(AscentForward,down)>.9999f,"Face camera slipped off attack axis");
                    roared=true;
                }
                if(vertical && t>=Balance.AscentReveal && t<Balance.AscentImpact-.03f)
                    Require(Vector3.Dot(faceRight,right)>.999f,"Near-vertical aim flipped the close-up");
                if(t>=Balance.AscentDive && t<Balance.AscentImpact-.03f)
                {
                    Require(Vector3.Dot(line.normalized,down)>.999f,"Dive lost target");
                    Require(bones[jaw].localRotation.x<.05f,"Jaw remained open during pass");
                    dove=true;
                }
                if(t>=Balance.AscentPass && t<Balance.AscentCoast-.12f)
                    Require(Vector3.Dot(line.normalized,down)>.999f,"Levelled out before clearing the aerial target");
            }
            EndAscent();
            Require(launched && roared && dove && !inShot && move==null && rush==0 && glide==0,"Ascent release");
            AscentPose(Vector3.up,Balance.AscentApex);
            Serpent(Balance.AscentApex/duration,1f/hz);
            EndAscent();
            Require((evolved?mega:normal).localScale==Vector3.one,"Interrupted while hidden");
        }

        // A vertical nose alone can hide a rigid-body snap that buries the tail.
        // Measure actual joint travel and clearance in the stage's reference frame.
        private void CheckLaunch(int hz,bool fromSprint,float offset=0)
        {
            float dt=1f/hz;
            phase=offset;
            wavePhase=offset;
            for(int i=0;i<hz;i++)
            {
                if (fromSprint) Fly(dt,0,0);
                else { phase+=dt*2.65f; Serpent(0,dt); }
            }
            var tip=Point(end);
            var nose=Point(data.head);
            float peak=0, clearance=100;
            for(int j=0;j<=hz*1.25f;j++)
            {
                float t=j*dt;
                float u=Mathf.InverseLerp(Balance.AscentCharge,Balance.AscentApex,t);
                float height=Balance.AscentHeight*u*(.35f+.65f*u);
                transform.localRotation=Euler(0,t*420,0);
                pitch=Mathf.Sin(t*37)*48;
                yaw=Mathf.Cos(t*31)*37;
                AscentPose(Vector3.up,t);
                Serpent(t/Balance.AscentLength,dt);
                var head=transform.rotation*Point(data.head);
                var tail=transform.rotation*Point(end);
                if (j==0) Require((tip-tail).magnitude<.001f && (nose-head).magnitude<.001f,"Skipped entry pose");
                peak=Mathf.Max(peak,(tip-tail).magnitude*Balance.SerpentScale*hz);
                if(!fromSprint)
                    clearance=Mathf.Min(clearance,height+tail.y*Balance.SerpentScale);
                if(t>=Balance.AscentCharge && t<.57f)
                    Require((head-tail).z>2f,"Tail straightened before release");
                if(t>=Balance.AscentCharge)
                    Require(Mathf.Abs(head.x)+Mathf.Abs(head.z)<.001f,"Head drifted off climb axis");
                tip=tail;
                nose=head;
            }
            Require(clearance>.2f,$"Ground launch buried tail, clearance {clearance:F3} at phase {offset:F2}");
            Require(peak<45,$"Launch whipped tail at {peak:F2} m/s");
            EndAscent();
        }

        private void CheckPortrait(int hz)
        {
            duration=4.5f;
            move="Mega";
            var start=Euler(0,42,0);
            transform.localRotation=start;
            SyncEvolution(0);
            pitch=40; yaw=-32; phase=1.7f;
            bool chinRaised=false;
            for(int j=0;j<=duration*hz;j++)
            {
                castAge=(float)j/hz;
                phase+=2.65f/hz;
                transform.localRotation=Euler(0,42+99*castAge,0);
                Serpent(castAge/duration,1f/hz);
                if(castAge>=duration-.22f || evolved!=(castAge>=MegaEvolution.Reveal)) continue;
                var muzzle=Inverse(start)*transform.rotation*FaceDirection(Euler(evolved?5:-10,0,0)*Vector3.forward);
                float angle=Mathf.Abs(Mathf.Atan2(muzzle.x,muzzle.z)*Mathf.Rad2Deg);
                Require(angle<5f,$"Mega portrait turned {angle:F1} degrees at {castAge:F2}s");
                if(castAge>2.85f && castAge<3.25f && muzzle.y>.30f) chinRaised=true;
            }
            Require(!evolved || chinRaised,"Mega reveal lost its head lift");
        }
        public static void Verify(string models, string samples)
        {
            foreach (string name in new[]{"Rayquaza","Mega"})
            {
                string file = Path.Combine(models,name+".bin");
                var rig = new DrakeRig(file,name=="Mega");
                using (var w = string.IsNullOrEmpty(samples) ? null : new BinaryWriter(File.Create(Path.Combine(samples,name+".pose"))))
                    rig.Sample(name,w);
                new DrakeRig(file,name=="Mega").CheckHoverAndMeteor();
                Vector3 reference=Vector3.zero;
                foreach(int rate in new[]{120,60,30})
                {
                    new DrakeRig(file,name=="Mega").CheckTakeoff(rate);
                    for(int j=0;j<10;j++)
                        new DrakeRig(file,name=="Mega").CheckLaunch(rate,false,j*.6283f);
                    new DrakeRig(file,name=="Mega").CheckLaunch(rate,true);
                    new DrakeRig(file,name=="Mega").CheckAscent(rate,false);
                    new DrakeRig(file,name=="Mega").CheckAscent(rate,true);
                    new DrakeRig(file,name=="Mega").CheckPortrait(rate);
                    var test=new DrakeRig(file,name=="Mega");
                    var peaks=test.CheckFlight(new DrakeRig(file,name=="Mega"),rate);
                    if(rate==120)reference=peaks;
                    else Require((peaks-reference).magnitude<.12f,name+" frame-rate dependent turns");
                }
                Console.WriteLine($"  Mirrored turns, spin-free launch, roar, dives and front-on evolution at 30/60/120 Hz. Peak bends {Mathf.Asin(reference.x)*Mathf.Rad2Deg:F1}° yaw, {Mathf.Asin(reference.y)*Mathf.Rad2Deg:F1}° pitch.");
            }
        }
    }
}
