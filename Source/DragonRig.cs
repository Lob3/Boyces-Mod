using UnityEngine;

namespace SkyTrio
{
    public sealed partial class DrakeRig
    {
        private float dragonGait, wingBeat, airLean, dragonRoll, wasAir, settle;
        private float impactAge = -1;
        internal void PunchContact() => impactAge = castAge;

        private struct DragonFrame
        {
            private readonly SkinData.Pose[] samples;
            private readonly int start, next;
            private readonly float weight;
            internal DragonFrame(SkinData.Motion clip, int count, float frame)
            {
                samples = clip.samples;
                frame = Mathf.Clamp(frame,0,clip.frames-1);
                int index = Mathf.Min((int)frame,clip.frames-2);
                start = index * count;
                next = start + count;
                weight = frame-index;
            }
            internal SkinData.Pose Joint(int i) => DragonMix(samples[start+i],samples[next+i],weight);
        }

        private static SkinData.Pose DragonMix(SkinData.Pose a,SkinData.Pose b,float t)
        {
            if (t <= 0) return a;
            if (t >= 1) return b;
            a.position = Vector3.Lerp(a.position,b.position,t);
            a.rotation = Quaternion.Slerp(a.rotation,b.rotation,t);
            return a;
        }

        private DragonFrame DragonLoop(string name,float cycles)
        {
            var clip = data.clips[name];
            return new DragonFrame(clip,bones.Length,Mathf.Repeat(cycles,1)*(clip.frames-1));
        }

        // Reflect the authored right-hand swipe about the sagittal plane.
        // Swap limb chains as well so the arms never cross through the chest.
        private static int OtherSide(int i)
        {
            if (i>=8 && i<16) return i<12 ? i+4 : i-4;
            if (i>=17 && i<23) return i<20 ? i+3 : i-3;
            if (i>=25 && i<39) return i<32 ? i+7 : i-7;
            if (i>=39 && i<49) return i<44 ? i+5 : i-5;
            if (i>=56 && i<70) return i<63 ? i+7 : i-7;
            return i;
        }

        private static float EaseDragon(float u) => Mathf.SmoothStep(0f,1f,Mathf.Clamp01(u));

        private void Dragon(float u, float dt, Vector3 v)
        {
            // Walk and run reach forward with opposite feet at frame zero.
            // Drive them with a common stride and keep the wing clock running
            // through takeoff, attacks and landing.
            float walk = EaseDragon(speed/2.5f);
            float run = EaseDragon((speed-2.65f)/4.2f);
            dragonGait = Mathf.Repeat(dragonGait+dt*Mathf.Clamp(speed/4.28f,0,3.1f),1);
            float fly = EaseDragon(lift);
            float moving = EaseDragon(speed/11f);
            float thrust = move=="Agility" ? EaseDragon(u/.19f)*EaseDragon((1-u)/.32f) : 0;
            float hover = fly*(1-EaseDragon((speed-.2f)/5f))*(1-EaseDragon(Mathf.Abs(v.y)/4))*(1-thrust);
            float forward = Mathf.Clamp(v.z/11f,-.45f,1f);
            float damping = 1-Mathf.Exp(-dt*9);
            airLean = Mathf.Lerp(airLean,forward*fly,damping);
            dragonRoll = Mathf.Lerp(dragonRoll,Mathf.Clamp(bank*1.85f,-24,24),damping);
            float climb = Mathf.Clamp(v.y/12f,-1,1);
            wingBeat = Mathf.Repeat(wingBeat+dt*(1.14f-.37f*hover+.49f*moving+.44f*Mathf.Max(0,climb)),1);
            if (wasAir > .1f && fly <= .1f) settle = 1;
            wasAir = fly;
            settle = Mathf.MoveTowards(settle,0,dt*3.3f);

            var idle = DragonLoop("Idle",phase/(2.65f*data.clips["Idle"].seconds));
            var step = DragonLoop("Walk",dragonGait);
            var sprint = DragonLoop("Run",dragonGait+.435f);
            var air = DragonLoop("Air",wingBeat);
            var sweep = DragonLoop("Air",.095f+.4f*EaseDragon((u-.05f)/.48f));
            float attack = 0;
            DragonFrame shot = default;
            if (move!="Punch") impactAge = -1;
            if (move!=null && move!="Agility" && data.clips.TryGetValue(move,out var action))
            {
                float frame = u*(action.frames-1);
                attack = EaseDragon(u/.14f)*EaseDragon((1-u)/.18f);
                // Contact frames were measured from maximum hand extension.
                if (move=="Claw")
                    frame = u<.33f ? Mathf.Lerp(8,30,EaseDragon(u/.33f)) : Mathf.Lerp(30,54,(u-.33f)/.67f);
                if (move=="Punch")
                {
                    // Omit the airborne spin and extend as the motor makes contact.
                    float strike = impactAge>=0 && impactAge<=castAge ? impactAge : .31f;
                    frame = castAge < strike ? Mathf.Lerp(29,34,EaseDragon(castAge/.30f))
                        : Mathf.Lerp(34,53,EaseDragon((castAge-strike)/.21f));
                    attack = Mathf.Max(attack,castAge>=strike ? 1-EaseDragon((castAge-strike)/.24f) : 0);
                }
                if (move=="Beam")
                {
                    float charge = Mathf.Max(.01f,duration-Balance.BeamSustain);
                    frame = castAge<charge ? 20*castAge/charge : 20+Mathf.Repeat(30*(castAge-charge),19);
                    attack = EaseDragon(castAge/.115f);
                }
                shot = new DragonFrame(action,bones.Length,frame);
            }

            float free = 1-attack;
            float airAmount = Mathf.Max(fly,thrust);
            float lean = (airLean*17+thrust*29-hover*16)*free;
            float recover = Mathf.Sin(settle*Mathf.PI)*.073f*(1-airAmount);
            float roll = dragonRoll*(.17f+.67f*airAmount)*free;
            float tilt = lean + fly*pitch*.19f - climb*fly*7;
            float blend = 1-Mathf.Exp(-dt*(move=="Claw" ? Mathf.Max(50,16/duration) : 42));
            Quaternion spineShift = Quaternion.identity;
            for (int i=0;i<bones.Length;i++)
            {
                var p = DragonMix(idle.Joint(i),step.Joint(i),walk);
                if (run>0) p = DragonMix(p,sprint.Joint(i),run);
                if (airAmount>0)
                {
                    var flight = air.Joint(i);
                    if (thrust>0) flight = DragonMix(flight,sweep.Joint(i),thrust);
                    p = DragonMix(p,flight,airAmount);
                }
                if (attack>0)
                {
                    bool mirror = move=="Claw" && ClawSide<0;
                    var q = shot.Joint(mirror ? OtherSide(i) : i);
                    if (mirror)
                    {
                        q.position.x *= -1;
                        q.rotation.y *= -1;
                        q.rotation.z *= -1;
                    }
                    // Keep feet planted during a grounded strike, and flap
                    // continuously when channeling a beam in the air.
                    float layer = attack;
                    // The original attacks rotate the entire airborne hip.
                    // Transfer the twist to the rib cage and preserve the gait.
                    if (i==3)
                    {
                        spineShift = Quaternion.Inverse(p.rotation)*q.rotation;
                        layer = 0;
                    }
                    if (i==4) q.rotation = spineShift*q.rotation;
                    if (i>=49 && i<70) layer = 0;
                    if (i>=39 && i<=48 && move=="Beam") layer *= 1-.85f*fly;
                    p = DragonMix(p,q,layer);
                }
                if (i==3)
                {
                    p.position.y -= recover;
                    p.rotation = Quaternion.Euler(tilt,0,roll)*p.rotation;
                }
                if (i==6) p.rotation *= Quaternion.Euler(-lean*.37f,0,-roll*.34f);
                if (i==data.head && move!="Meteor")
                    p.rotation *= Quaternion.Euler(pitch*(move=="Beam"?.85f:.47f)-lean*.36f,yaw*.58f,-roll*.26f);
                if (i>=17 && i<=22)
                {
                    int joint = (i-17)%3;
                    float ripple = Mathf.Sin(phase*2.35f-.6f*joint);
                    p.rotation *= Quaternion.Euler(free*(ripple*(2+moving*4)-thrust*9),0,roll*.10f);
                }
                if (i==39 || i==44)
                    p.rotation *= Quaternion.Euler(0,(i==39?-1:1)*thrust*32,roll*.42f);
                if (i>=50 && i<=55)
                {
                    float segment = i-50;
                    float wave = Mathf.Sin(phase*1.32f-segment*.58f);
                    p.rotation *= Quaternion.Euler(free*(wave*1.35f-lean*.093f),
                        free*(wave*(2.2f+moving*1.6f)+roll*.16f),0);
                }
                bones[i].localPosition = Vector3.Lerp(bones[i].localPosition,p.position,blend);
                bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation,p.rotation,blend);
            }
        }
    }
}
