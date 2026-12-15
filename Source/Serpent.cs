using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkyTrio
{
    public sealed partial class DrakeRig
    {
        private SerpentSpine spine;
        private static readonly Vector3 SerpentPivot = Vector3.up*1.2f;
        private float glide, sprint, wavePhase, rush, climb, glideRate;
        private Vector3 ascentDirection;
        private Quaternion launchFrame, diveFrame;
        private Quaternion evolutionFrame = Quaternion.identity;
        private bool inShot, haveDiveFrame;
        private float ascentStart, ascentRoar;
        internal Vector3 AscentForward { get; private set; }
        internal Vector3 AscentUp { get; private set; }
        private FlightCurve flightCurve;

        // Only the visual root recedes to a pinpoint in the sky. The motor,
        // targeting, hurtboxes and the rest of the body prefab keep their size.
        internal static float SkyScale(float time)
        {
            float vanish = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.60f,Balance.AscentApex,time));
            return time < Balance.AscentReveal ? 1-.999f*vanish : 1;
        }

        internal void SyncEvolution(float elapsed)
        {
            if (move != "Mega") return;
            castAge = elapsed;
            // The camera and the actor share the same front at the cut,
            // even if the movement motor keeps turning under the model.
            evolutionFrame = Bearing(transform.rotation * Vector3.forward);
        }

        internal void PrimeAscent(Vector3 direction) => ascentDirection = direction;

        internal void LockAscent(Vector3 direction)
        {
            move = "Ascent";
            ascentDirection = direction;
            glide = rush = 1;
            glideRate = 0;
        }

        internal void AscentPose(Vector3 direction, float elapsed)
        {
            if (!inShot)
            {
                inShot = true;
                ascentStart = Time.time - elapsed;
                haveDiveFrame = false;
                launchFrame = Bearing(transform.rotation * Vector3.forward);
                if (spine != null && spine.skin == data)
                    spine.Gather(bones,evolved ? mega : normal);
            }
            castAge = elapsed;
            if (elapsed < Balance.AscentCharge)
            {
                move = "AscentCharge";
                PrimeAscent(Vector3.up);
                return;
            }
            if (elapsed >= Balance.AscentCoast)
            {
                move = "AscentRecover";
                return;
            }
            // The motor can be nudged by a wall or another combatant. Never
            // turn a tiny lateral correction into a roll on the vertical climb.
            if (elapsed < Balance.AscentApex) direction = Vector3.up;
            else if (direction.sqrMagnitude < .001f) direction = ascentDirection;
            else if (!haveDiveFrame && direction.y < .999f)
            {
                diveFrame = direction.x*direction.x + direction.z*direction.z < .0025f
                    ? launchFrame : Bearing(direction);
                haveDiveFrame = true;
            }
            LockAscent(direction);
        }

        private static Quaternion Bearing(Vector3 d) =>
            Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);

        private Quaternion AscentRotation(float pullout)
        {
            // At either pole, azimuth is undefined. Fix the vertical plane
            // once in world space and steer across it with a local correction.
            // This remains continuous when an enemy crosses directly below.
            var frame = !inShot ? Bearing(ascentDirection) : haveDiveFrame ? diveFrame : launchFrame;
            var local = Quaternion.Inverse(frame) * ascentDirection.normalized;
            float elevation = Mathf.Atan2(-local.y,local.z) * Mathf.Rad2Deg;
            float across = Mathf.Asin(Mathf.Clamp(local.x,-1,1)) * Mathf.Rad2Deg;
            return Quaternion.Inverse(transform.rotation) * frame *
                Quaternion.Euler(Mathf.Lerp(elevation,-6,pullout),0,0) * Quaternion.Euler(0,across,0);
        }

        internal void EndAscent()
        {
            inShot = false;
            ascentRoar = 0;
            var form = evolved ? mega : normal;
            form.localScale = Vector3.one;
            if (move == "Ascent" || move == "AscentCharge" || move == "AscentRecover") move = null;
        }

        // Transport the direction of flight down the spine. A bend travels a
        // body length at roughly the speed of the motor. The extra samples
        // beyond the tail are for Mega's trailing streamers.
        private sealed class FlightCurve
        {
            private const int BodySteps = 16;
            private readonly Vector3[] angles = new Vector3[BodySteps+9];
            private float lastHeading;
            private bool started;

            public void Advance(float dt, float heading, float incline, float lateral, float speed, float bank)
            {
                float delta = started ? Mathf.DeltaAngle(lastHeading,heading) : 0;
                lastHeading = heading;
                started = true;
                if (dt <= 0) return;
                float roll = Mathf.Clamp(bank-.16f*delta/dt,-38,38);
                var lead = new Vector3(incline,lateral,roll);
                // Subdivide long frames so each step advances at most one
                // sample. Store yaw relative to the current model heading.
                float distance = Mathf.Min(dt,.15f)*Mathf.Clamp(speed*1.2f,10,26);
                float cells = distance*BodySteps/(5.3f*Balance.SerpentScale);
                int n = Mathf.Max(1,Mathf.CeilToInt(cells));
                float mix = 1-Mathf.Exp(-10*dt/n);
                for (int step=0;step<n;step++)
                {
                    for (int i=angles.Length-1;i>0;i--)
                    {
                        var a = Vector3.Lerp(angles[i],angles[i-1],cells/n);
                        a.y = Mathf.Clamp(a.y-delta/n,-83,83);
                        angles[i] = a;
                    }
                    angles[0] = Vector3.Lerp(angles[0],lead,mix);
                    angles[0].x = incline;
                }
            }

            public Vector3 At(float t)
            {
                float sample = Mathf.Clamp(t*BodySteps,0,angles.Length-1);
                int i = Mathf.Min((int)sample,angles.Length-2);
                return Vector3.Lerp(angles[i],angles[i+1],sample-i);
            }
        }

        // The head and tail are on separate branches of the waist. Recover the
        // bends from the actual segments so either rig can extend at full length
        // while retaining the original skin and all parent-child distances.
        private sealed class SerpentSpine
        {
            public readonly SkinData skin;
            private readonly int waist;
            private readonly int[] chain;
            private readonly float[] along, bend, twist;
            private readonly Quaternion[] rotations;
            private readonly Quaternion[] entry;
            private Vector3 startHead;
            public bool gathered;
            private readonly Vector3 head, origin;
            private readonly float muzzlePitch;
            private struct Ribbon
            {
                public int joint, index, root;
                public float turn, sign;
                public char group;
                public Quaternion straighten, socket;
            }
            private readonly Ribbon[] ribbons;

            public SerpentSpine(SkinData skin, bool mega)
            {
                this.skin = skin;
                muzzlePitch = mega ? -5 : 10;
                int count = skin.names.Length;
                waist = Array.IndexOf(skin.names, "Waist");
                var positions = new Vector3[count];
                var path = new List<int>();
                for (int i = skin.head; i != waist; i = skin.parent[i]) path.Add(i);
                path.Add(waist);
                for (int i = 0; i < count; i++)
                {
                    var name = skin.names[i];
                    int parent = skin.parent[i];
                    positions[i] = skin.rest[i].position + (parent < 0 ? Vector3.zero : positions[parent]);
                    if (name == "Hips" || name.StartsWith("Tail", StringComparison.Ordinal) ||
                        name.StartsWith("EndTail", StringComparison.Ordinal)) path.Add(i);
                }
                chain = path.ToArray();
                head = positions[skin.head];
                origin = positions[skin.parent[waist]];
                along = new float[count];
                bend = new float[count];
                twist = new float[count];
                rotations = new Quaternion[count];
                entry = new Quaternion[count];
                float length = 0, previous = 0;
                for (int j = 1; j < chain.Length; ++j)
                {
                    int a = chain[j-1], b = chain[j];
                    Vector3 tangent = positions[a] - positions[b];
                    int pivot = skin.parent[a] == b ? b : a;
                    float distance = tangent.magnitude;
                    along[pivot] = length + .5f * distance;
                    length += distance;
                    if (distance < .0001f) continue;
                    float roll = Mathf.Atan2(tangent.x, tangent.y) * Mathf.Rad2Deg;
                    float tilt = Mathf.Atan2(Mathf.Sqrt(tangent.x*tangent.x + tangent.y*tangent.y),
                        tangent.z) * Mathf.Rad2Deg;
                    // At the return of the coil, keep the dorsal fins upright
                    // by changing the sign of the bend instead of rolling 180°.
                    while (Mathf.Abs(roll - previous) > 90)
                    {
                        roll += roll < previous ? 180 : -180;
                        tilt = -tilt;
                    }
                    bend[pivot] = tilt;
                    previous = twist[pivot] = roll;
                }
                int w = Array.IndexOf(chain, waist);
                int chest = chain[w-1], hips = chain[w+1];
                bend[waist] = .5f * (bend[chest] + bend[hips]);
                twist[waist] = .5f * (twist[chest] + twist[hips]);
                along[waist] = .5f * (along[chest] + along[hips]);
                foreach (int i in chain) along[i] /= length;
                ribbons = mega ? ReadRibbons() : Array.Empty<Ribbon>();
            }

            // Undo the bind-pose loops once. Each new angle describes the
            // tangent of one link, independent of the preceding link's bend.
            private Ribbon[] ReadRibbons()
            {
                var result = new List<Ribbon>();
                int index = 0, root = 0;
                for (int i = 0; i < skin.names.Length-1; ++i)
                {
                    string name = skin.names[i];
                    if (name.Length < 10 || name.IndexOf("Feeler",StringComparison.Ordinal)!=1 ||
                        skin.parent[i+1] != i) continue;
                    if (name.EndsWith("01",StringComparison.Ordinal))
                    {
                        root = skin.parent[i];
                        index = 0;
                    }
                    char group = name[7];
                    var basis = root == skin.head ? Quaternion.Euler(muzzlePitch,0,0)
                        : Quaternion.Euler(bend[root],0,twist[root]);
                    Vector3 v = basis * -skin.rest[i+1].position;
                    float turn = Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
                    float pitch = Mathf.Atan2(v.y,Mathf.Sqrt(v.x*v.x+v.z*v.z))*Mathf.Rad2Deg;
                    result.Add(new Ribbon {
                        joint = i, index = index++, root = root, group = group, turn = turn,
                        straighten = Quaternion.Euler(pitch,0,0)*Quaternion.Euler(0,-turn,0)*basis,
                        socket = Quaternion.Inverse(basis),
                        sign = name[0]=='L' ? 1 : -1
                    });
                }
                return result.ToArray();
            }

            // Convert a recorded world pitch back into the pitched form's
            // frame. Banking then rotates the fins around the local tangent.
            private static Quaternion Steering(FlightCurve curve, float t, float tilt, float strength)
            {
                Vector3 a = curve.At(t);
                return Quaternion.Euler(-tilt,0,0)*Quaternion.Euler(
                    Mathf.Lerp(tilt,a.x,strength),a.y*strength,a.z*strength);
            }

            private void Stream(Transform[] bones, float open, float fast, float dash, float cycle,
                FlightCurve curve, float tilt, float call)
            {
                var last = Quaternion.identity;
                var frame = Quaternion.identity;
                foreach (var r in ribbons)
                {
                    if (r.index == 0)
                    {
                        last = Quaternion.identity;
                        frame = Quaternion.Inverse(rotations[r.root]);
                    }
                    bool rear = r.group == 'C', lower = r.group == 'A';
                    float u = r.index/(rear ? 9f : lower ? 27f : 13f);
                    float t = (rear ? .94f : 0)+u*(rear ? .43f : lower ? .98f : .61f);
                    // Separate the six paths at the root and let their ends
                    // catch up last. The two sides share the same gust, with
                    // staggered eddies along their different lengths.
                    float wind = Mathf.SmoothStep(0,1,(open-.20f*u)/.80f);
                    float tension = fast*(1-.18f*u*(1-fast));
                    float slack = (1-.74f*tension)*(1-dash);
                    float phase = cycle-6.9f*t+(rear ? .5f : lower ? 0 : 1.7f);
                    float flutter = phase+.64f*r.sign-1.9f*u;
                    float lift = rear ? 15+11*u : lower ? -15-7*Mathf.Sin(u*Mathf.PI)+23*u*u : 12-41*u;
                    float fan = rear ? 24-10*u : lower ? 34-29*u : 17+12*u;
                    float run = rear ? 6f : lower ? 12 : 19;
                    float span = Mathf.Lerp(fan,run,wind);
                    float angle = r.sign*Mathf.Lerp(span,run*.36f,tension)
                        + slack*((7+12*u)*Mathf.Cos(phase)+6*u*Mathf.Sin(flutter));
                    // Keep the short whisker clear of the cheek.
                    if (lower && r.index==0) angle = r.turn;
                    float rise = Mathf.Lerp(lift,rear ? 3 : lower ? 2 : -6,wind)*(1-tension)
                        + slack*((8+14*u)*Mathf.Sin(flutter)+5*u*Mathf.Sin(phase-.6f))
                        + call*(1-u)*11;
                    float twist = slack*(8+21*u)*Mathf.Sin(flutter+.6f);
                    var steer = Steering(curve,t,tilt,(.28f+.72f*wind)*(1-dash));
                    // Carry the bend of the supporting tail into the first
                    // links, then release it into the travelling wake.
                    var socket = rear ? Quaternion.Slerp(r.socket,frame,
                        Mathf.SmoothStep(0,1,(u+.08f)*2.25f)) : frame;
                    var pose = socket*steer*Quaternion.Euler(rise,angle,twist)*r.straighten;
                    bones[r.joint].localRotation = Quaternion.Inverse(last)*pose;
                    last = pose;
                }
            }

            // Sample the displayed pose once, including the six independently
            // articulated streamers. All samples are in the launch bearing's
            // space, so the live movement controller can turn underneath us.
            public void Gather(Transform[] bones, Transform form)
            {
                Vector3 p=Vector3.zero;
                for (int i=skin.head;i>=0;i=skin.parent[i])
                    p=bones[i].localPosition+bones[i].localRotation*p;
                startHead=form.localPosition+form.localRotation*p;
                foreach (int i in chain) entry[i]=form.localRotation*rotations[i];
                foreach (var r in ribbons)
                    entry[r.joint]=entry[skin.parent[r.joint]]*bones[r.joint].localRotation;
                gathered=true;
            }

            private static float Uncurl(float age,float distance)
            {
                // The muzzle is vertical at release. The tail begins its turn
                // once the motor has made room below the hips for the fins.
                float a=.075f+.66f*distance;
                float b=Balance.AscentCharge+.61f*distance;
                return Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
            }

            public void Lift(Transform[] bones,float age)
            {
                var sky=Quaternion.Euler(-90,0,0);
                float nose=Uncurl(age,0);
                rotations[skin.head]=Quaternion.Slerp(entry[skin.head],
                    sky*Quaternion.Euler(muzzlePitch,0,0),nose);
                // A receding wave passes down the body. Interpolate the
                // absolute tangent of each link, never its length or scale.
                for(int j=1;j<chain.Length-1;j++)
                {
                    int i=chain[j];
                    float t=along[i], follow=Uncurl(age,t);
                    float amplitude=t*(1-.65f*Mathf.SmoothStep(0,1,(age-1.08f)/.64f));
                    float phase=8.6f*age-8.7f*t;
                    var ripple=Quaternion.Euler(11*amplitude*Mathf.Sin(phase),
                        6*amplitude*Mathf.Cos(phase),0);
                    rotations[i]=Quaternion.Slerp(entry[i],
                        sky*ripple*Quaternion.Euler(bend[i],0,twist[i]),follow);
                }
                int end=chain[chain.Length-1];
                rotations[end]=rotations[skin.parent[end]];
                float push=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f,Balance.AscentCharge,age));
                Vector3 pivot=Vector3.Lerp(startHead,Vector3.up*3.55f,push);
                pivot.y-=.18f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(age/.32f));
                Place(bones,pivot);

                foreach (var r in ribbons)
                {
                    bool rear=r.group=='C', low=r.group=='A';
                    float u=r.index/(rear ? 9f : low ? 27f : 13f);
                    float lag=(rear ? .96f : 0)+u*(rear ? .40f : low ? 1 : .64f);
                    float phase=9*age-7*lag+r.sign*.57f;
                    // The first whisker is attached to the cheek. Fan the
                    // remaining links out and let the tips catch the wake.
                    float span=low && r.index==0 ? r.turn :
                        (rear?8:low?12:17)*(1-.56f*u)+3*u*Mathf.Sin(phase);
                    float flare=(rear ? 3 : low ? 5 : -8)+7*u*Mathf.Cos(phase);
                    var target=sky*Quaternion.Euler(flare,r.sign*span,0)*r.straighten;
                    rotations[r.joint]=Quaternion.Slerp(entry[r.joint],target,Uncurl(age,lag));
                    bones[r.joint].localRotation=Quaternion.Inverse(rotations[skin.parent[r.joint]])*rotations[r.joint];
                }
            }

            public void Pose(Transform[] bones, float open, float fast, float dash, float cycle,
                float idle, float aimPitch, float aimYaw, float beam, FlightCurve curve, float tilt,
                float call, float coil, float wake, float tuck)
            {
                float amplitude = (1-.77f*fast)*(1-dash);
                float flow = amplitude*open;
                float bob = Mathf.Sin(cycle);
                float breathe = 1-open;
                for (int j=1;j<chain.Length-1;j++)
                {
                    int i = chain[j];
                    float t = along[i];
                    // The chest uncoils first. Keep a long, rising and falling
                    // arc, with most of the lateral sweep in the rear half.
                    float extend = Mathf.SmoothStep(0,1,(open-.28f*t)/.72f);
                    float wave = cycle-8.18f*t;
                    float swell = Mathf.Sin(wave+.7f);
                    float sway = Mathf.Cos(wave-.35f);
                    float swivel = (7+43*Mathf.Sqrt(t))*sway*flow;
                    float ripple = ((12+21*t)*swell-13*(1-t)*(1-t))*flow;
                    float roll = -11*Mathf.Sin(wave)*flow;
                    // A suspended S flows from the neck into a raised tail.
                    // Use the same tangent frame in hover and travel, so the
                    // tail opens progressively without rolling out of a knot.
                    float rest = 1-extend;
                    float drift = cycle-5.8f*t;
                    float arch = Mathf.Sin(2*Mathf.PI*t);
                    ripple += rest*(-8-37*Mathf.Sin(3.21f*Mathf.PI*t)+(6+10*t)*Mathf.Sin(drift+.34f));
                    swivel += rest*((42*arch+9*Mathf.Sin(3*Mathf.PI*t))*Mathf.Sin(Mathf.PI*t)
                        +(9+17*t)*Mathf.Sin(drift-1.13f));
                    roll += rest*(11*arch+8*Mathf.Sin(drift));
                    // The jaw leads the launch. Only the front of the neck
                    // arches back, keeping the tail's counterweight intact.
                    float neck = Mathf.Clamp01(1-3.4f*t);
                    ripple += -24*neck*call + coil*9*neck + wake*t*5*swell;
                    swivel += coil*14*(1-2*t) + wake*t*3*sway;
                    var steer = Steering(curve,t,tilt,extend*(1-dash));
                    rotations[i] = steer*Quaternion.Euler(ripple,swivel,roll)
                        * Quaternion.Euler(bend[i],0,twist[i]);
                    // The loose hover spans more than the evolution sphere.
                    // Gather the spine into the model's compact authored coil
                    // as the shell closes, then unfurl during the breakout.
                    if (tuck>0) rotations[i]=Quaternion.Slerp(rotations[i],Quaternion.identity,tuck);
                }
                float hold = 1-Mathf.Max(beam,call);
                Vector3 lead = curve.At(0);
                rotations[skin.head] = Quaternion.Euler(
                    muzzlePitch*open+aimPitch-4*bob*flow*hold,
                    aimYaw+4*Mathf.Cos(cycle)*flow*hold,
                    (.72f*lead.z*open-4*bob*flow)*hold*(1-dash));

                int end = chain[chain.Length-1];
                rotations[end] = rotations[skin.parent[end]];

                // Anchor the nose ahead of the motor. Work back down the neck
                // to the waist, the sole translated joint. The tail follows by FK.
                var target = new Vector3(.078f*bob*amplitude*hold+lead.y*.008f*(1-dash),
                    1.73f-.29f*fast-.24f*dash+.14f*amplitude*Mathf.Cos(cycle),
                    1.57f+.51f*fast+.27f*dash);
                var hover = head + new Vector3(.20f*Mathf.Sin(idle*.62f),.04f+.14f*Mathf.Cos(idle*.8f),
                    .76f+.14f*Mathf.Sin(idle*.8f));
                Vector3 pivot = Vector3.Lerp(hover,target,open)
                    + Vector3.up*(.36f*breathe*Mathf.Sin(open*Mathf.PI)+.23f*call)
                    - Vector3.forward*(.23f*call);
                if (tuck>0) pivot = Vector3.Lerp(pivot,head,tuck);
                Place(bones,pivot);
                Stream(bones,open,fast,dash,cycle,curve,tilt,call);
            }

            private void Place(Transform[] bones,Vector3 pivot)
            {
                for (int i=skin.head;i!=waist;i=skin.parent[i])
                    pivot -= rotations[skin.parent[i]]*skin.rest[i].position;
                bones[waist].localPosition = pivot-origin;
                foreach (int i in chain)
                    bones[i].localRotation = i==waist ? rotations[i]
                        : Quaternion.Inverse(rotations[skin.parent[i]])*rotations[i];
            }
        }

        private void Serpent(float u, float dt)
        {
            if (spine == null || spine.skin != data) spine = new SerpentSpine(data, evolved);
            var form = evolved ? mega : normal;
            bool lifting=inShot && castAge<Balance.AscentApex;
            bool attacking = move == "Ascent";
            float shout = castAge - Balance.AscentReveal;
            ascentRoar = inShot ? Mathf.SmoothStep(0,1,shout/.225f)
                * (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(Balance.AscentDive-.45f,Balance.AscentDive-.06f,castAge))) : 0;
            // The motor now steers the exit, including the arc under an
            // airborne enemy. Level out only as the coast comes to a stop.
            float pullout = inShot ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(Balance.AscentCoast-.12f,Balance.AscentCoast+.055f,castAge)) : 0;
            float travel = flying ? travelSpeed : speed;
            // Draw back, then extend down the locked aim line over the last
            // 150 ms. This is pose motion only. The motor waits for release.
            float charge = move == "AscentCharge" ? Mathf.Clamp01(castAge/Balance.AscentCharge) : 0;
            float ready = lifting ? Mathf.SmoothStep(0,1,charge) : Mathf.SmoothStep(0, 1, charge*3 - 2);
            float coil = Mathf.SmoothStep(0, 1, charge*1.5f) * (1-ready);
            float target = move == "Mega" || move == "AscentCharge" || move == "AscentRecover" ? 0 : Mathf.InverseLerp(.1f, 3f, travel);
            // Critically damped opening. Preserve momentum on a quick tap or
            // reversal instead of restarting a crossfade from a fixed pose.
            float rate = target > glide ? 9.6f : 8.4f;
            float error = glide-target, step = (glideRate+rate*error)*dt;
            float decay = Mathf.Exp(-rate*dt);
            glideRate = (glideRate-rate*step)*decay;
            glide = Mathf.Clamp01(target+(error+step)*decay);
            if (Mathf.Abs(target-glide)<.0025f && Mathf.Abs(glideRate)<.02f)
            { glide=target; glideRate=0; }
            if (attacking || ready > glide)
            { glide=attacking ? 1 : ready; glideRate=0; }
            sprint = Mathf.MoveTowards(sprint, body && body.isSprinting && target > 0 ? 1 : 0, dt*5f);
            rush = attacking ? 1 : Mathf.Max(ready, Mathf.MoveTowards(rush, 0, dt*5f));
            float open = glide, dash = Mathf.SmoothStep(0,1,rush);
            float fast = Mathf.Lerp(Mathf.SmoothStep(0,1,sprint)*open,1,dash);
            float frequency = .31f + .057f*Mathf.Min(15,travel) + .17f*sprint;
            wavePhase = Mathf.Repeat(wavePhase + dt * frequency * 2*Mathf.PI, 2*Mathf.PI);
            float wave = Mathf.Sin(phase), idle = 1-open;
            float beam = move == "Beam" ? Mathf.SmoothStep(0,1,castAge/(duration-Balance.BeamSustain)) : 0;
            float call = move == "Meteor" ? Mathf.SmoothStep(0,1,castAge/.165f)
                * (1-Mathf.SmoothStep(0,1,(castAge-.22f)/.38f)) : 0;
            // Draw the chin in for the close-up. Tuck into the shell,
            // then unfurl the claws and throw the head back through the break.
            float time = move == "Mega" ? castAge : 0;
            float rise = move == "Mega" ? Mathf.Sin(u*Mathf.PI) : 0;
            float portrait = move == "Mega" ? 1-Mathf.SmoothStep(0,1,(time-(duration-.22f))/.22f) : 0;
            float pose = Mathf.SmoothStep(0,1,time/.62f)*(1-Mathf.SmoothStep(0,1,(time-3.94f)/.56f));
            float tuck = Mathf.SmoothStep(0,1,(time-1.13f)/1.29f)
                *(1-Mathf.SmoothStep(0,1,(time-2.55f)/.24f));
            float reveal = Mathf.SmoothStep(0,1,(time-2.56f)/.35f)
                *(1-Mathf.SmoothStep(0,1,(time-3.16f)/.86f));
            float crown = Mathf.SmoothStep(0,1,(time-3.13f)/.8f)*pose;

            Vector3 velocity = body && body.characterMotor
                ? transform.InverseTransformDirection(body.characterMotor.velocity) : Vector3.zero;
            float incline = flying ? -Mathf.Asin(Mathf.Clamp(velocity.y/Mathf.Max(velocity.magnitude,1),-1,1))*Mathf.Rad2Deg : 0;
            climb = Mathf.Lerp(climb,incline,1-Mathf.Exp(-12*dt));
            float tilt = climb*open*.90f*(1-portrait);
            var north = transform.InverseTransformDirection(Vector3.forward);
            float heading = -Mathf.Atan2(north.x,north.z)*Mathf.Rad2Deg;
            float lateral = .56f*Mathf.Atan2(velocity.x,Mathf.Max(1,Mathf.Abs(velocity.z)))*Mathf.Rad2Deg;
            if (flightCurve == null) flightCurve = new FlightCurve();
            flightCurve.Advance(dt,heading,tilt,lateral,travel,bank);
            var rotation = Quaternion.Euler(tilt - rise*5+12*tuck-6*reveal,
                idle*(4-3*portrait)*Mathf.Sin(.8f*phase)+12*tuck-2*reveal+crown,
                idle*(3-1.5f*portrait)*wave-4*tuck+3*reveal);
            if (portrait > 0)
                rotation = Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(transform.rotation)*evolutionFrame,portrait) * rotation;
            if (dash > 0) rotation = Quaternion.Slerp(rotation, AscentRotation(pullout), dash);
            if (inShot)
            {
                var world = transform.rotation * rotation;
                AscentForward = world * Vector3.forward;
                AscentUp = world * Vector3.up;
            }
            Vector3 centre = SerpentPivot;
            form.localRotation = rotation;
            float scale = inShot ? SkyScale(castAge) : 1;
            form.localScale = Vector3.one*scale;
            form.localPosition = centre - rotation*(centre*scale) + new Vector3(.048f*Mathf.Sin(phase*.51f)*idle,
                (.21f + .09f*wave)*idle + .33f*rise - .10f*coil-.24f*tuck+.21f*reveal,
                -.52f*coil-.24f*tuck+.22f*crown);
            if (!lifting || !spine.gathered)
                spine.Pose(bones, open, fast, dash, wavePhase, phase,
                (Mathf.Lerp((pitch-tilt)*(.68f+.32f*beam)*(1-portrait),-69-tilt,call)
                  + 10*pose + 16*tuck - 21*reveal - 7*rise - 10*coil)*(1-dash) - 14*ascentRoar,
                (yaw*(.75f+.25f*beam)*(1-portrait)-pose-9*tuck+2*reveal)*(1-dash)*(1-call),
                Mathf.Max(beam,portrait),flightCurve,tilt,call+.64f*ascentRoar,coil,inShot ? dash : 0,tuck);
            if (lifting)
            {
                if (!spine.gathered) spine.Gather(bones,form);
                form.localRotation=Quaternion.Inverse(transform.rotation)*launchFrame;
                form.localPosition=centre*(1-scale);
                spine.Lift(bones,castAge);
                AscentForward=Vector3.up;
                AscentUp=launchFrame*Vector3.back;
            }

            for (int i=0; i<bones.Length; i++)
            {
                string key = data.names[i];
                switch (key)
                {
                    case "Jaw":
                        bones[i].localRotation = Quaternion.Euler(3 + 28*beam + 32*call + 34*reveal + 22*coil
                            + (39+2.5f*Mathf.Sin(24*shout))*ascentRoar,0,0);
                        break;
                    case "LArm": case "RArm":
                        float wing = (key[0]=='L' ? -1 : 1)*((6*wave + 6*Mathf.Sin(wavePhase)*open)*(1-fast) + 13*rise - 29*tuck + 30*reveal + 22*call + 9*coil + 27*ascentRoar);
                        bones[i].localRotation = Quaternion.Euler(19*open + 47*fast + 6*dash - 12*call - 28*ascentRoar,0,wing);
                        break;
                    case "LForeArm": case "RForeArm":
                        bones[i].localRotation = Quaternion.Euler(12*fast + 6*wave*(1-fast) - 18*call + 24*tuck - 17*reveal,0,0);
                        break;
                }
            }
        }
    }
}
