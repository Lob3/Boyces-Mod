using UnityEngine;

namespace SkyTrio
{
    public sealed partial class DrakeRig
    {
        [SerializeField] internal SkinnedMeshRenderer NinjaStarMesh;
        internal static readonly Vector3 StarOffset=new Vector3(0,.036f,-.235f);
        internal Vector3 NinjaStarCenter => bones!=null ? bones[5].TransformPoint(StarOffset) : transform.position+Vector3.up*1.4f;
        internal Quaternion NinjaStarRotation => bones!=null ? bones[5].rotation : Quaternion.identity;
        internal Vector3 NinjaHand => mouth ? mouth.position : transform.position + Vector3.up;

        // Sampling is shared by both skins and their decoys. All timing lives on
        // each instance so running ten clones creates no animators or clip copies.
        private float ninjaStep, ninjaClock, ninjaFall, ninjaRun;
        private SkinData ninjaPoseSkin;
        private static readonly string[] NinjaDirections = {
            "Run","RunFFR","RunFR","RunFRR","StrafeR","RunBRR","RunBR","RunBBR",
            "Back","RunBBL","RunBL","RunBLL","StrafeL","RunFLL","RunFL","RunFFL"
        };
        private float ninjaHeading, ninjaFacing, ninjaLean;
        private bool ninjaStarted;
        private const float FlipSeconds = .46f;
        private float ninjaFlipAge = FlipSeconds;
        private void StartNinjaFlip() => ninjaFlipAge = 0;

        private struct NinjaFrame
        {
            private readonly SkinData.Pose[] samples;
            private readonly int first, next;
            private readonly float amount;

            internal NinjaFrame(SkinData.Motion clip, int count, float frame)
            {
                samples = clip.samples;
                frame = Mathf.Clamp(frame,0,clip.frames-1);
                int i = Mathf.Min(clip.frames-2,(int)frame);
                first = i*count;
                next = first+count;
                amount = frame-i;
            }

            internal SkinData.Pose Joint(int index) =>
                MixNinja(samples[first+index],samples[next+index],amount);
        }

        private static SkinData.Pose MixNinja(SkinData.Pose a, SkinData.Pose b, float t)
        {
            if (t<=0) return a;
            if (t>=1) return b;
            a.position = Vector3.Lerp(a.position,b.position,t);
            a.rotation = Quaternion.Slerp(a.rotation,b.rotation,t);
            return a;
        }

        private NinjaFrame NinjaLoop(string key,float cycles)
        {
            var clip = data.clips[key];
            return new NinjaFrame(clip,bones.Length,Mathf.Repeat(cycles,1f)*(clip.frames-1));
        }

        private static float NinjaActionFrame(string name,float u,int last)
        {
            // Preserve the complete wind-up and follow-through while lining up
            // the wrist, hand seal and skin swap with their gameplay events.
            if (name=="WaterShuriken")
            {
                // Use only the wrist sweep. The original two-handed windup
                // and second flourish fight the run at rapid-fire speeds.
                if (u<.40f) return Mathf.Lerp(12,15.20f,u/.4f);
                return Mathf.Lerp(15.20f,20,(u-.40f)/.6f);
            }
            if (name=="SuperWaterShuriken")
            {
                float s = 1.5f*u;
                if (s<.26f) return 9*s/.26f;
                if (s<.31f) return Mathf.Lerp(9,11,(s-.26f)/.05f);
                if (s<.57f) return Mathf.Lerp(11,20,(s-.31f)/.26f);
                if (s<1.09f) return Mathf.Lerp(20,60,(s-.57f)/.52f);
                if (s<1.21f) return Mathf.Lerp(60,67,(s-1.09f)/.12f);
                return Mathf.Lerp(67,last,(s-1.21f)/.29f);
            }
            if (name=="Cut")
                return u<.42f ? 20*u/.42f : Mathf.Lerp(20,last,(u-.42f)/.58f);
            if (name=="AerialAce")
                return u<.58f ? 21*u/.58f : Mathf.Lerp(21,last,(u-.58f)/.42f);
            if (name=="Bond")
            {
                float s = u*3.6f;
                if (s<.24f) return 0;
                if (s<.92f) return Mathf.Lerp(0,20,(s-.24f)/.68f);
                if (s<2.35f) return Mathf.Lerp(20,79,(s-.92f)/1.43f);
                if (s<2.90f) return Mathf.Lerp(79,84,(s-2.35f)/.55f);
                return Mathf.Lerp(84,last,(s-2.90f)/.70f);
            }
            return u*last;
        }

        // Shorter contact, longer recovery at high sprint speeds. The two
        // stance centers are half a cycle apart, and the foot always travels
        // at motor speed through support. Match the derivative at toe-off.
        private static float NinjaContact(float cycle,float ratio,float offset=0,float period=.5f)
        {
            if (ratio<=1) return cycle;
            float half=period*.5f;
            float delta = Mathf.Repeat(cycle+half-.14f-offset,period)-half;
            float d = Mathf.Abs(delta);
            float edge = .14f/ratio;
            float retimed = d*ratio;
            if (d>edge)
            {
                float u=(d-edge)/(half-edge);
                float span=half-.14f;
                float a=ratio*(half-edge)-span;
                retimed=.14f+span*u+a*u*(1-u)*(1-u)*(1-u);
            }
            return Mathf.Repeat(cycle+Mathf.Sign(delta)*(retimed-d),1);
        }

        // The runtime rig has an identity bind rotation. Measure the webbed
        // toe pads and the last supporting finger in the rig's foot space.
        private float NinjaHeight(int joint, Vector3 point)
        {
            for (int i=joint;i>=3;i=data.parent[i])
                point=bones[i].localPosition+bones[i].localRotation*point;
            return point.y;
        }

        private float ninjaRaise,ninjaSettleTime;
        private void NinjaSupport(float run,float air,float dt)
        {
            if (run>.01f && run<.999f) ninjaSettleTime=.17f;
            else ninjaSettleTime=Mathf.Max(0,ninjaSettleTime-dt);
            float needed=0;
            if (ninjaSettleTime>0 && air<.01f && move==null)
            {
                // Either foot can finish a sprint under the player. Use both
                // toes on each side, including their tips during heel lift.
                float low=Mathf.Min(NinjaHeight(60,Vector3.zero),NinjaHeight(62,Vector3.zero));
                low=Mathf.Min(low,Mathf.Min(NinjaHeight(69,Vector3.zero),NinjaHeight(71,Vector3.zero)));
                float toe=Mathf.Min(NinjaHeight(60,new Vector3(.012f,-.059f,.176f)),
                                    NinjaHeight(69,new Vector3(-.012f,-.059f,.176f)));
                float hand=Mathf.Min(NinjaHeight(51,new Vector3(-.027f,-.006f,.142f)),
                                     NinjaHeight(51,new Vector3(0,-.021f,.071f)));
                needed=Mathf.Clamp(Mathf.Max(.025f-low,.004f-Mathf.Min(toe,hand)),0,.22f);
            }
            // Lift only as far as necessary and bleed the offset off over
            // the final frames. Never feed it back into the next pose.
            ninjaRaise=Mathf.Max(needed,ninjaRaise*Mathf.Exp(-dt*18));
            if(ninjaRaise<.0001f) ninjaRaise=0;
            if(ninjaRaise>0) bones[3].localPosition+=Vector3.up*ninjaRaise;
        }

        private float ninjaContactPhase;
        private void Ninja(float u,float dt,Vector3 v)
        {
            if (!ninjaStarted)
            {
                Vector3 start = transform.position;
                ninjaClock = ninjaStep = Mathf.Repeat(start.x*.27f+start.z*.63f,1);
                ninjaFacing = transform.eulerAngles.y;
                ninjaStarted = true;
            }
            ninjaClock += dt;
            // Local velocity already includes the motor's facing. Follow the
            // shortest turn through the direction ring, including +/- 180.
            // Keep the support foot in phase when strafing or turning in place.
            float facing = transform.eulerAngles.y;
            float turnRate = Mathf.DeltaAngle(ninjaFacing,facing)/Mathf.Max(.001f,dt);
            ninjaFacing = facing;
            float error = 0;
            if (v.x*v.x+v.z*v.z > .04f)
            {
                float desired = Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
                error = Mathf.DeltaAngle(ninjaHeading,desired);
                if (ninjaRun<.08f) ninjaHeading=desired;
                else ninjaHeading += Mathf.Clamp(error*(1-Mathf.Exp(-dt*16)), -dt*740, dt*740);
            }
            ninjaLean = Mathf.Lerp(ninjaLean,Mathf.Clamp(-turnRate*.025f-error*.055f,-10,10),
                1-Mathf.Exp(-dt*10));
            float direction = Mathf.Repeat(ninjaHeading/22.5f,16);
            int first = Mathf.Min(15,(int)direction);
            float across = direction-first;
            float drive = Mathf.Max(0,Mathf.Cos(ninjaHeading*Mathf.Deg2Rad));
            // Match the sole's 28% contact window and displacement in the bake.
            float strideRate = .28f*speed/(.93f+.12f*drive);
            const float maxCadence = 2.82f;
            ninjaStep = Mathf.Repeat(ninjaStep+dt*Mathf.Min(strideRate,maxCadence),1);
            float ratio = Mathf.Clamp(strideRate/maxCadence,1,2.2f);
            ninjaContactPhase = NinjaContact(ninjaStep,ratio);
            ninjaRun = Mathf.MoveTowards(ninjaRun,Mathf.InverseLerp(.2f,4.4f,speed),dt*4.8f);
            ninjaFall = Mathf.MoveTowards(ninjaFall,v.y<=.1f && lift>0 ? 1:0,dt*6.5f);
            float run = Mathf.SmoothStep(0,1,ninjaRun);
            float airWeight = Mathf.SmoothStep(0,1,lift);
            float f = Mathf.Clamp01(ninjaFlipAge/FlipSeconds);
            float tuck = Mathf.SmoothStep(0,1,Mathf.Min(f/.23f,(1-f)/.25f));
            float spin = Mathf.SmoothStep(0,1,f);
            ninjaFlipAge = Mathf.Min(FlipSeconds,ninjaFlipAge+dt*(lift<.45f ? 2.4f:1));
            var idle = NinjaLoop("Idle",ninjaClock/data.clips["Idle"].seconds);
            string keyA=NinjaDirections[first],keyB=NinjaDirections[(first+1)%16];
            var stepA = NinjaLoop(keyA,ninjaContactPhase);
            var stepB = NinjaLoop(keyB,ninjaContactPhase);
            var rising = NinjaLoop("Rise",ninjaClock/data.clips["Rise"].seconds);
            var falling = NinjaLoop("Fall",ninjaClock/data.clips["Fall"].seconds);
            var tucked = NinjaLoop("Tuck",f);
            NinjaFrame action = default;
            float weight = 0;
            if (move!=null && data.clips.TryGetValue(move,out var clip))
            {
                float frame = NinjaActionFrame(move,u,clip.frames-1);
                action = new NinjaFrame(clip,bones.Length,frame);
                weight = Mathf.SmoothStep(0,1,Mathf.Min(u/.15f,(1-u)/.20f));
                if (move=="WaterShuriken") weight = Mathf.SmoothStep(0,1,Mathf.Min(u/.34f,(1-u)/.51f));
                if (move=="Bond") weight = Mathf.SmoothStep(0,1,Mathf.Min(u/.08f,(1-u)/.084f));
                if (move=="SuperWaterShuriken") weight = Mathf.SmoothStep(0,1,Mathf.Min(u/.10f,(1-u)/.12f));
                weight *= 1-tuck;
            }

            // The two source meshes use one hierarchy. Waist 3 parents the
            // upper spine (4) and the hips (54). Carry the wrist action over
            // moving legs while keeping the authored shoulder twist intact.
            bool layered = move=="WaterShuriken" || move=="DoubleTeam";
            float locomotion = layered ? Mathf.Max(run,airWeight) : 0;
            // Small local damping keeps the shoulders and feet from snapping
            // across tracks. Respect attack-speed scaling near a wrist release.
            bool firstPose = ninjaPoseSkin!=data;
            if (firstPose) ninjaRaise=0;
            else if(ninjaRaise>0) bones[3].localPosition-=Vector3.up*ninjaRaise;
            ninjaPoseSkin = data;
            float response = move=="WaterShuriken" ? Mathf.Max(90f,33f/duration)
                : move=="SuperWaterShuriken" ? 80f : move=="AerialAce" ? 60f
                : move!=null ? 43f : Mathf.Lerp(27f,51f,run);
            float mix = firstPose ? 1 : 1-Mathf.Exp(-response*dt);
            Quaternion waistCorrection = Quaternion.identity;
            for (int i=0;i<bones.Length;i++)
            {
                // Only the supporting leg should speed through contact.
                // The other knee completes a relaxed swing under the body.
                if (ratio>1 && (i==4 || i==54 || i==55 || i==64))
                {
                    float at = i==4 ? ninjaStep : i==54 ? ninjaContactPhase
                        : NinjaContact(ninjaStep,ratio,i==55 ? 0 : .5f,1);
                    stepA=NinjaLoop(keyA,at);
                    stepB=NinjaLoop(keyB,at);
                }
                var p = run>=1 ? stepA.Joint(i) : idle.Joint(i);
                if (run>0)
                {
                    var step = run>=1 ? p : stepA.Joint(i);
                    if (across>.001f) step = MixNinja(step,stepB.Joint(i),across);
                    p = MixNinja(p,step,run);
                }
                // Raise the pelvis slightly as weight shifts off the planted
                // hand. Linear hip interpolation cuts through the support leg.
                if (i==3) p.position.y += .067f*Mathf.Sin(Mathf.PI*run);
                if (airWeight>0)
                {
                    var air = MixNinja(rising.Joint(i),falling.Joint(i),ninjaFall);
                    p = MixNinja(p,air,airWeight);
                }
                if (tuck>0) p = MixNinja(p,tucked.Joint(i),tuck);
                if (weight>0)
                {
                    var q = action.Joint(i);
                    if (i==3 && locomotion>0)
                        waistCorrection = Quaternion.Inverse(p.rotation)*q.rotation;
                    if (i==4 && locomotion>0)
                        q.rotation = Quaternion.Slerp(Quaternion.identity,waistCorrection,locomotion)*q.rotation;
                    float layer = (i<=3 || i>=54) ? 1-locomotion : 1;
                    if (move=="WaterShuriken" && i>=16 && i<=41)
                        layer = 1-locomotion*.88f;
                    p = MixNinja(p,q,weight*layer);
                }
                if (move=="SuperWaterShuriken" && weight>0 && (i==4 || i==7 || i==12 || i==13))
                {
                    // Open the lead arm for balance as the other arm whips
                    // over the shoulder. Twist through release, then unwind.
                    float reach = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.76f,u));
                    float snap = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.71f,.84f,u));
                    float follow = reach*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,.98f,u)));
                    if (i==4) p.rotation = Quaternion.Euler(18*snap*follow,(11-41*snap)*follow,0)*p.rotation;
                    if (i==7) p.rotation *= Quaternion.Euler(24*reach*(1-snap),0,0);
                    if (i==12 || i==13) p.rotation=Quaternion.identity;
                }
                if (i==data.head)
                {
                    float track = move=="Bond" ? 1-weight : 1f;
                    p.rotation *= Quaternion.Euler(pitch*.46f*track,yaw*.57f*track,0);
                }
                if (i==4)
                    p.rotation = Quaternion.Euler(0,0,(ninjaLean*run+bank*.19f)*(1-weight))*p.rotation;
                var bone = bones[i];
                // A planted foot must keep up with the motor. Smoothing the
                // sampled leg rotations a second time would drag it along.
                float followPose = i<=3 || i>=54 ? Mathf.Lerp(mix,1,run*(1-airWeight)*(1-weight)) : mix;
                bone.localPosition = Vector3.Lerp(bone.localPosition,p.position,followPose);
                // Spin around the actual waist so the feet do not sweep a
                // giant arc about the world origin. Bypass rotational damping
                // here to avoid interpolation across the 180-degree midpoint.
                if (i==3 && f>0 && f<1)
                    bone.localRotation = Quaternion.Euler(360*spin,0,0)*p.rotation;
                else bone.localRotation = Quaternion.Slerp(bone.localRotation,p.rotation,followPose);
            }
            NinjaSupport(run,airWeight,dt);
        }
    }
}
