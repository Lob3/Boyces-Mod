using UnityEngine;

namespace SkyTrio
{
    public sealed partial class DrakeRig
    {
        private float gaitPhase, ragePhase, rageRate, rageTurn, rageTilt, rushBlend, fury;
        private float groundX, groundZ, lastFacing, turnDrag, lookTurn, lookTilt, lastLift, landing;
        private bool lunging, haveFacing;

        internal void RageAim(Vector3 direction, float frequency, bool rushing)
        {
            Vector3 local = transform.InverseTransformDirection(direction);
            rageTurn = Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            rageTilt = -Mathf.Asin(Mathf.Clamp(local.y,-1,1))*Mathf.Rad2Deg;
            rageRate = frequency;
            lunging = rushing;
        }

        internal void StopRage()
        {
            if (move == "Outrage") move = null;
            rageTurn = rageTilt = rageRate = 0;
            lunging = false;
        }

        private static float Ease(float start, float end, float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        // One cycle covers two footfalls. A leg spends less of its cycle on
        // the ground as speed increases, keeping the plant within its reach.
        private struct JawStride
        {
            public float cycle, contact, motion, run, stepX, stepZ, sway, height, air, fall;

            public void Pose(int side, out Quaternion thigh, out Quaternion knee, out Quaternion foot)
            {
                float t = Mathf.Repeat(cycle + (side > 0 ? .5f : 0),1);
                float swing = Mathf.Clamp01((t-contact)/(1-contact));
                float arc = Mathf.Sin(Mathf.PI*swing);
                float sweep = .5f-t/contact;
                if (t > contact)
                {
                    // The foot trails the pelvis at toe-off, folds under it,
                    // reaches past the plant and sweeps back into contact.
                    sweep = -.5f*Mathf.Cos(Mathf.PI*swing)
                        - Mathf.Min(.42f,(1-contact)/(contact*2*Mathf.PI))*Mathf.Sin(2*Mathf.PI*swing);
                }
                float toe = motion*arc*(9+run*6+22*Mathf.Cos(Mathf.PI*swing));
                float clear = motion*arc*(.155f+.18f*run)*(1+.2f*Mathf.Cos(Mathf.PI*swing));
                float lateral = stepX*sweep-sway;
                float z = .01f+stepZ*sweep;
                float drop = .73f+height-clear;
                // Keep one knee leading through the jump, reaching down before landing.
                float lead = side*Mathf.Cos(2*Mathf.PI*cycle);
                z = Mathf.Lerp(z,-.14f+.26f*lead+.15f*fall,air);
                drop = Mathf.Lerp(drop,.46f+.19f*fall-.055f*lead,air);
                lateral = Mathf.Lerp(lateral,.055f*side,air);
                toe = Mathf.Lerp(toe,24-16*fall-9*lead,air);
                // The longest claw projects 51 cm in front of the ankle.
                // Keep it clear even when a low dash overlaps a landing.
                drop = Mathf.Min(drop,.73f+height-.52f*Mathf.Max(0,Mathf.Sin(toe*Mathf.Deg2Rad)));

                // Rotate the leg plane for strafing, then solve both lengths
                // in that plane. Undo the roll at the ankle to keep flat soles.
                float roll = Mathf.Atan2(lateral,drop)*Mathf.Rad2Deg;
                float down = Mathf.Sqrt(drop*drop+lateral*lateral);
                const float upper = .494999f, lower = .38108f;
                float length = Mathf.Clamp(Mathf.Sqrt(down*down+z*z),.28f,upper+lower-.006f);
                float angle = Mathf.Atan2(z,down)*Mathf.Rad2Deg;
                float a = angle+Mathf.Acos(Mathf.Clamp((upper*upper+length*length-lower*lower)/(2*length*upper),-1,1))*Mathf.Rad2Deg;
                float b = angle-Mathf.Acos(Mathf.Clamp((lower*lower+length*length-upper*upper)/(2*length*lower),-1,1))*Mathf.Rad2Deg;
                thigh = Quaternion.Euler(0,0,roll)*Quaternion.Euler(29.67f-a,0,0);
                knee = Quaternion.Euler(a-b-67.74f,0,0);
                foot = Quaternion.Euler(38.07f+b,0,0)*Quaternion.Euler(0,0,-roll)*Quaternion.Euler(toe,0,0);
            }
        }

        private JawStride TrackFeet(float dt, Vector3 velocity, float facing)
        {
            float delta = haveFacing ? Mathf.DeltaAngle(lastFacing,facing) : 0;
            lastFacing = facing;
            haveFacing = true;
            float follow = 1-Mathf.Exp(-19*dt);
            turnDrag = Mathf.Lerp(turnDrag,Mathf.Clamp(delta/(450*Mathf.Max(dt,.001f)),-1,1),1-Mathf.Exp(-9*dt));
            // Ignore the burst of motor speed during the Outrage rush. The
            // folded, airborne dash has its own takeoff and landing.
            float cap = Mathf.Min(1,26/Mathf.Max(.01f,Mathf.Sqrt(velocity.x*velocity.x+velocity.z*velocity.z)));
            groundX = Mathf.Lerp(groundX,velocity.x*cap,follow);
            groundZ = Mathf.Lerp(groundZ,velocity.z*cap,follow);
            float pace = Mathf.Sqrt(groundX*groundX+groundZ*groundZ);
            float motion = Ease(.055f,1.25f,pace);
            float run = Ease(2,7.5f,pace);
            float hz = Mathf.Min(3.5f,.83f+.145f*pace);
            gaitPhase = Mathf.Repeat(gaitPhase+dt*hz*motion*(1-.87f*lift)*(1-rushBlend),1);
            float distance = Mathf.Lerp(.77f,.43f,Mathf.Abs(groundX)/Mathf.Max(.01f,pace));
            float contact = Mathf.Min(.59f,distance*hz/Mathf.Max(.01f,pace));
            float support = (gaitPhase-contact*.5f)*2*Mathf.PI;
            float air = Mathf.Max(lift,rushBlend);
            landing = Mathf.Clamp01(landing*Mathf.Exp(-dt*11)+Mathf.Max(0,lastLift-lift)*2);
            lastLift = lift;
            return new JawStride {
                cycle = gaitPhase, contact = contact, motion = motion, run = run,
                stepX = groundX*contact/hz, stepZ = groundZ*contact/hz,
                sway = -motion*(.055f-.03f*run)*Mathf.Cos(support)*(1-air),
                height = motion*(-.037f-(.027f+.048f*run)*Mathf.Cos(2*support))*(1-air)-.095f*landing,
                air = air, fall = Ease(0,10,-velocity.y)*(1-rushBlend)
            };
        }

        private void AxeJaw(float u, float dt, Vector3 velocity, float facing)
        {
            bool rage = move == "Outrage";
            rushBlend = Mathf.MoveTowards(rushBlend,lunging && rage ? 1 : 0,dt*15);
            fury = Mathf.MoveTowards(fury,rage ? 1 : 0,dt*(rage ? 14 : 7));
            lookTurn = Mathf.MoveTowardsAngle(lookTurn,rage ? rageTurn : 0,dt*1320);
            lookTilt = Mathf.Lerp(lookTilt,rage ? rageTilt : 0,1-Mathf.Exp(-26*dt));
            if (rage) ragePhase = Mathf.Repeat(ragePhase+dt*rageRate*.5f,1);
            else if (fury == 0) ragePhase = 0;

            JawStride step = TrackFeet(dt,velocity,facing);
            float beat = 2*Mathf.PI*gaitPhase;
            float motion = step.motion*(1-step.air);
            float reach = Ease(0,8,groundZ);
            float sprint = Ease(7.5f,11,groundZ);
            float breath = Mathf.Sin(phase);
            float guard = 1-motion;
            float drive = Mathf.Clamp((velocity.z-groundZ)*.18f,-1,1)*(1-rushBlend);
            float swing = motion*Mathf.Cos(beat-.38f);
            float dip = Mathf.Cos(2*beat-.8f)*motion;
            float bankAngle = Mathf.Clamp(bank*.83f-9*turnDrag,-16,16);

            // Gather against the spin, whip the tail through the front at
            // Dragon Tail's 44% hit frame and let the tip follow the hips.
            float side = move == "Tail" ? ClawSide : 0;
            float coil = side*(Ease(0,.19f,u)-Ease(.19f,.44f,u));
            float follow = side*(Ease(.44f,.67f,u)-Ease(.67f,1,u));
            float sweep = Mathf.Abs(side)*(Ease(.13f,.36f,u)-Ease(.56f,.81f,u));
            float twist = side*360*Ease(.14f,.74f,u)-25*coil+14*follow;
            float dance = move == "Dance" ? 1 : 0;
            float hop = dance*(Ease(.12f,.41f,u)-Ease(.43f,.79f,u));
            float gather = dance*(Ease(0,.12f,u)-Ease(.12f,.29f,u)+Ease(.67f,.81f,u)-Ease(.81f,1,u));

            // Use the actual attack-speed-scaled windup for Dragon Pulse.
            float windup = Mathf.Max(.01f,duration-Balance.PulseTime);
            float wind = move == "Beam" ? castAge/windup : 0;
            float rear = Ease(0,.64f,wind)-Ease(.64f,1.07f,wind);
            float blast = Ease(.68f,1.05f,wind)*(1-Ease(.89f,1,u));
            float kick = blast*(1-Ease(1,1+.16f/windup,wind));
            float cut = 2*Mathf.PI*ragePhase;
            float slash = fury*Mathf.Sin(cut)*(1-.64f*rushBlend);
            float impact = fury*Mathf.Cos(cut)*Mathf.Cos(cut)*(1-rushBlend);

            step.height += .016f*guard*breath-.07f*fury+.14f*sweep-.085f*Mathf.Abs(coil)
                +.23f*hop-.115f*gather+.05f*rear-.083f*blast-.04f*impact;
            step.air = Mathf.Max(step.air,Mathf.Max(hop,sweep*.88f));
            step.Pose(-1,out var lt,out var lk,out var lf);
            step.Pose(1,out var rt,out var rk,out var rf);

            float lean = 14+2*breath*guard+17*reach+7*sprint+3*dip+7*drive+7*landing;
            lean = Mathf.Lerp(lean,25+12*impact+22*rushBlend,fury);
            lean = Mathf.Lerp(lean,22,blast)-26*rear-5*kick-18*hop+13*gather+8*sweep;
            float shoulder = (-9*swing+3*guard*Mathf.Sin(phase*.55f))*(1-blast)
                +20*slash-26*coil+21*follow+21*hop;
            float arch = 7+4*reach+2*breath-16*rear+6*blast-9*hop+6*impact;
            float sight = Mathf.Lerp(pitch*(.56f+.44f*blast),lookTilt,fury);
            float nod = 5+3*reach+2*breath+3*dip-33*rear-19*hop+12*impact;
            float aim = yaw*(.55f+.45f*blast)*(1-fury);
            float armLift = 15*Mathf.Abs(coil)+20*sweep+53*hop+27*rear+7*blast;
            normal.localRotation = Quaternion.Euler(0,twist+lookTurn+hop*43,0);

            for (int i=0;i<bones.Length;i++)
            {
                string key = data.names[i];
                int sign = key[0]=='L' ? -1 : 1;
                float x=0,y=0,z=0;
                switch (key)
                {
                    case "Hip":
                        bones[i].localPosition = data.rest[i].position+new Vector3(step.sway,step.height,0);
                        break;
                    case "Chest":
                        x=lean; y=shoulder; z=bankAngle+slash*10+hop*12; break;
                    case "Neck":
                        x=arch; y=aim*.34f-shoulder*.28f+slash*17; break;
                    case "Head":
                        x=sight+nod-lean-arch; y=aim*.66f-shoulder*.58f+slash*12;
                        z=-.72f*bankAngle-17*slash; break;
                    case "LThigh": bones[i].localRotation=lt; continue;
                    case "RThigh": bones[i].localRotation=rt; continue;
                    case "LKnee": bones[i].localRotation=lk; continue;
                    case "RKnee": bones[i].localRotation=rk; continue;
                    case "LFoot": bones[i].localRotation=lf; continue;
                    case "RFoot": bones[i].localRotation=rf; continue;
                    case "LArm": case "RArm":
                        // Keep short forearms tucked while running. Throw them
                        // wide as the neck cuts across the target in Outrage.
                        x=-lean+6-sign*13*swing+sign*26*slash+17*rushBlend+3*breath;
                        y=-sign*(15+4*guard*breath+6*motion-10*fury);
                        z=sign*(-60-7*motion+armLift+fury*32+impact*13);
                        bones[i].localRotation=Quaternion.Euler(x,0,0)*Quaternion.Euler(0,y,z);
                        continue;
                    case "LElbow": case "RElbow":
                        y=-sign*(61+9*motion+4*breath-31*fury-21*rear+sign*slash*12);
                        z=sign*(25-13*fury-9*hop); break;
                    case "LHand": case "RHand":
                        y=sign*(7+10*fury); z=-sign*(22+breath*4+6*motion); break;
                    default:
                        int k=key[4]-'0';
                        float lag=k*.48f;
                        // Dip the heavy base and curl the last links up. Delay
                        // each link on a turn and let the tip counter the stride.
                        x=(k==0 ? -11 : k==1 ? 4 : k==2 ? 13 : k==3 ? 21 : 16)
                            +guard*1.8f*Mathf.Sin(phase-lag)+motion*2.3f*Mathf.Cos(2*beat-lag)
                            +sweep*(k<2 ? 7 : -12)+hop*3-blast*1.5f+landing*2;
                        y=guard*6*Mathf.Sin(phase*.73f-lag)+motion*5*Mathf.Cos(beat-lag)
                            -turnDrag*(6+k*1.8f)+bank*.25f-4*fury*Mathf.Sin(cut-lag)
                            +coil*9-follow*11+side*sweep*6*Mathf.Sin((u-.44f)*12)-hop*10;
                        break;
                }
                bones[i].localRotation=Quaternion.Euler(x,y,z);
            }
        }
    }
}
