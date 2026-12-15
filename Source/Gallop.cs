using UnityEngine;

namespace SkyTrio
{
    public sealed partial class DrakeRig
    {
        private float hoofCycle, gallop;
        private float flightBlend, boundBlend, boundCycle, floatPhase, fallen;

        // Absolute segment angles from vertical in the torso's sagittal plane.
        // Gather, fold, unfold, reach, sweep and recover. Neither pair plants.
        private static readonly Vector3[] ForeStride = {
            new Vector3(48,-28,-42), new Vector3(69,-21,-54), new Vector3(76,32,20),
            new Vector3(67,53,59), new Vector3(30,6,20), new Vector3(7,-21,-6)
        };
        private static readonly Vector3[] HindStride = {
            new Vector3(5,-32,3), new Vector3(33,-16,30), new Vector3(15,-19,16),
            new Vector3(-13,-41,-14), new Vector3(-32,-58,-36), new Vector3(-23,-49,-22)
        };

        private static Vector3 AirLeg(bool front, bool left, float cycle, float bound, float drift)
        {
            var keys = front ? ForeStride : HindStride;
            // Stagger the two sides slightly so the leading hoof stays visible.
            float frame = Mathf.Repeat(cycle + (left == front ? .055f : -.055f), 1) * keys.Length;
            int i = (int)frame % keys.Length;
            float t = frame - (int)frame;
            var a = keys[(i + keys.Length - 1) % keys.Length];
            var b = keys[i];
            var c = keys[(i + 1) % keys.Length];
            var d = keys[(i + 2) % keys.Length];
            // Periodic Catmull-Rom keeps joint velocities continuous at the seam.
            var pose = b + .5f*t*((c-a) + t*((2*a-5*b+4*c-d) + t*(3*(b-c)+d-a)));
            float lag = (left ? 1 : -1) * 4 + 2 * drift;
            var rest = front ? new Vector3(24 + lag,-25 + lag,-14 + lag)
                             : new Vector3(-12 + lag,-43 + lag,-16 + lag);
            var v = Vector3.Lerp(rest, pose, bound);
            // Convert to the local bind axes used by the ground solver.
            return new Vector3((front ? 32.876f : -9.719f) - v.x,
                (front ? -36.746f : -35.825f) + v.x - v.y,
                (front ? 32.033f : 40.261f) + v.y - v.z);
        }

        // Both sides use the same clock. A walk alternates hind/fore on either
        // side. In a gallop the hind pair pushes, the fore pair catches, and
        // all four hooves leave the ground before the next hind strike.
        private struct HoofGait
        {
            public float cycle, run, motion, distance, contact, hover;
            public float height, cosPitch, sinPitch, cosRoll, sinRoll;

            public Vector3 Leg(bool front, bool left)
            {
                float strike = front ? Mathf.Lerp(left ? .25f : .75f, left ? .325f : .455f, run)
                    : left ? 0 : Mathf.Lerp(.5f, .125f, run);
                float t = Mathf.Repeat(cycle - strike, 1);
                float swing = Mathf.Max(0, t - contact) / (1 - contact);
                float arc = Mathf.Sin(Mathf.PI * swing);

                // Move back at ground speed throughout stance. The cubic return
                // matches that velocity at both ends, reaching past touchdown
                // before the leg sweeps back to meet the ground.
                float step = contact * .5f - t + swing * swing * (3 - 2 * swing);
                step += .63f * (1 - contact) * swing * (1 - swing) * (1 - 2 * swing) * arc;
                float reach = Mathf.Lerp(front ? .19f : -.24f, front ? .022f : -.06f, motion)
                    + distance * step - hover * (front ? .12f : .32f);
                float clear = motion * Mathf.Lerp(.145f, front ? .47f : .355f, run) * arc * (.48f + .52f * arc)
                    + hover * (front ? .26f : .15f);

                // Transform the hoof target into the rocking and banking torso's
                // frame. The front legs splay outwards more than the hind pair.
                float anchor = front ? .47518f : -.48566f;
                float side = (left ? -1 : 1) * (front ? .556f : .271f);
                float drop = 1.2f + height - clear;
                float ahead = anchor + reach;
                float down = (drop * cosPitch - ahead * sinPitch + side * sinRoll) / cosRoll
                    + (front ? -.00285f : -.041f);
                float forward = drop * sinPitch + ahead * cosPitch - anchor;

                // Three rigid segments in the sagittal plane. The last weighted
                // joints are Hand and Foot, not the unweighted Finger/Toe ends.
                // Fold the carpus back and the hock forward, then solve the
                // resulting two-link triangle. Lengths and bind angles come
                // from Arceus.bin, measured to the lowest skinned vertices.
                float tuck = arc * motion * (.5f + .5f * run) + .7f * hover;
                float bend = front ? 20 - 76 * tuck : 34 + 26 * tuck;
                float a = front ? .50366f : .46356f;
                float b = front ? .29087f : .35110f;
                float c = front ? .47070f : .45813f;
                float dy = b + c * Mathf.Cos(bend * Mathf.Deg2Rad);
                float dz = c * Mathf.Sin(bend * Mathf.Deg2Rad);
                float lower = Mathf.Sqrt(dy * dy + dz * dz);
                float d = Mathf.Sqrt(down * down + forward * forward);
                // Ease into full extension to avoid a snapping knee at high speed.
                float gap = a + lower - d;
                if (gap < .04f) d = a + lower - .0016f / (.08f - gap);
                float along = (a * a + d * d - lower * lower) / (2 * d);
                float outwards = Mathf.Sqrt(Mathf.Max(0, a * a - along * along));
                float upper = Mathf.Atan2(outwards, along);
                float middle = -Mathf.Atan2(outwards, d - along) - Mathf.Atan2(dz, dy);
                return new Vector3(
                    (front ? 32.876f : -9.719f) - (Mathf.Atan2(forward, down) + upper) * Mathf.Rad2Deg,
                    (front ? -36.746f : -35.825f) - (middle - upper) * Mathf.Rad2Deg,
                    (front ? 32.033f : 40.261f) - bend);
            }
        }

        private void Deity(float u, bool sprinting, bool down = false)
        {
            float dt = Time.deltaTime;
            // Keep ground contact timing independent of the flight animation.
            float travel = speed;
            float motion = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.08f, 1.8f, travel));
            float target = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.4f, 6, travel));
            gallop = Mathf.MoveTowards(gallop, target, 3f * dt);
            float cadence = Mathf.Min(2.65f, Mathf.Lerp(.8f + .2f * travel, 1.32f + .08f * travel, gallop));
            hoofCycle = Mathf.Repeat(hoofCycle + dt * cadence, 1);
            float distance = Mathf.Min(5.7f, travel / cadence) * motion;
            float angle = hoofCycle * (2 * Mathf.PI);
            float suspension = .5f + .5f * Mathf.Cos(angle - 5.34f);
            float height = motion * Mathf.Lerp(-.075f + .023f * Mathf.Cos(2 * angle),
                -.098f + .17f * suspension * suspension, gallop);
            float rock = motion * Mathf.Lerp(Mathf.Sin(2 * angle), 5.6f * Mathf.Sin(angle - 2.14f), gallop);
            float roll = bank * .48f;
            var gait = new HoofGait {
                cycle = hoofCycle, motion = motion, run = gallop, distance = distance,
                contact = Mathf.Min(Mathf.Lerp(.56f, .236f, gallop), .88f / Mathf.Max(.1f, distance)),
                height = height, hover = lift * (1 - motion),
                cosPitch = Mathf.Cos(rock * Mathf.Deg2Rad), sinPitch = Mathf.Sin(rock * Mathf.Deg2Rad),
                cosRoll = Mathf.Cos(roll * Mathf.Deg2Rad), sinRoll = Mathf.Sin(roll * Mathf.Deg2Rad)
            };
            Vector3 lf = gait.Leg(true, true), rf = gait.Leg(true, false);
            Vector3 lh = gait.Leg(false, true), rh = gait.Leg(false, false);

            flightBlend = Mathf.MoveTowards(flightBlend, flying ? 1 : 0, dt * 5);
            bool running = flying && sprinting && travelSpeed > .35f;
            boundBlend = Mathf.MoveTowards(boundBlend, running ? 1 : 0, dt * 4);
            float air = Mathf.SmoothStep(0,1,flightBlend);
            float bound = Mathf.SmoothStep(0,1,boundBlend);
            floatPhase = Mathf.Repeat(floatPhase + dt * 2.35f, 2 * Mathf.PI);
            if (boundBlend == 0) boundCycle = 0;
            else boundCycle = Mathf.Repeat(boundCycle + dt * Mathf.Clamp(.54f + .011f * travelSpeed, .58f, .94f), 1);
            float beat = boundCycle * 2 * Mathf.PI;
            float drift = Mathf.Sin(floatPhase);
            if (air > 0)
            {
                lf = Vector3.Lerp(lf, AirLeg(true, true, boundCycle, bound, drift), air);
                rf = Vector3.Lerp(rf, AirLeg(true, false, boundCycle, bound, drift), air);
                lh = Vector3.Lerp(lh, AirLeg(false, true, boundCycle, bound, drift), air);
                rh = Vector3.Lerp(rh, AirLeg(false, false, boundCycle, bound, drift), air);
                height = Mathf.Lerp(height, .045f + .085f * bound + Mathf.Lerp(.058f * drift, .098f * Mathf.Sin(beat - .45f), bound), air);
                rock = Mathf.Lerp(rock, Mathf.Lerp(-4 + 1.6f * drift, -9 - 5 * Mathf.Cos(beat - .85f), bound), air);
            }

            float pulse = Mathf.Sin(u * Mathf.PI);
            float dash = move == "Dash" ? pulse : 0;
            bool casting = move == "Judgement";
            float rear = casting ? Mathf.SmoothStep(0,1,u*3) * (1-Mathf.SmoothStep(0,1,(u-.42f)*2.2f)) : 0;
            fallen = Mathf.MoveTowards(fallen, down && !casting ? 1 : 0, dt*3.5f);
            if (fallen > 0)
            {
                height = Mathf.Lerp(height,-.44f,fallen);
                var foldedFront = new Vector3(-32,84,14);
                var foldedRear = new Vector3(-68,109,-54);
                lf = Vector3.Lerp(lf,foldedFront,fallen);
                rf = Vector3.Lerp(rf,foldedFront,fallen);
                lh = Vector3.Lerp(lh,foldedRear,fallen);
                rh = Vector3.Lerp(rh,foldedRear,fallen);
            }
            float chant = move == "Meteor" ? Mathf.Sin(Mathf.Min(1, u * 2.4f) * Mathf.PI) : 0;
            float sway = Mathf.Lerp(Mathf.Sin(phase * .73f), Mathf.Sin(floatPhase - .5f) * .32f, air);
            float bounding = motion * gallop * (1 - air);
            float nod = bounding * Mathf.Sin(angle - 2.8f);
            float flow = floatPhase + bound * .5f * Mathf.Sin(beat);
            float wave = bound * Mathf.Sin(beat - .85f);
            var rotation = Quaternion.Euler(rock - rear * 13 + dash * 7, 0, roll);
            normal.localRotation = rotation;
            normal.localPosition = Vector3.up * (1.2f + height + lift * (.16f + .05f * sway * (1-air)) + rear * .25f + dash * .1f)
                - rotation * (Vector3.up * 1.2f);

            for (int i = 0; i < bones.Length; i++)
            {
                string key = data.names[i];
                bool left = key[0] == 'L';
                float x = 0, y = 0, z = 0;
                switch (key)
                {
                    case "LArm": case "RArm": x = (left ? lf.x : rf.x) - 28 * rear; break;
                    case "LForeArm": case "RForeArm": x = (left ? lf.y : rf.y) + 32 * rear; break;
                    case "LHand": case "RHand": x = (left ? lf.z : rf.z) + 24 * rear; break;
                    case "LThigh": case "RThigh": x = left ? lh.x : rh.x; break;
                    case "LLeg": case "RLeg": x = left ? lh.y : rh.y; break;
                    case "LFoot": case "RFoot": x = left ? lh.z : rh.z; break;
                    case "Neck1": x = pitch * .23f - 10 * chant + 8 * bounding - .55f * rock + 38*fallen - 12*rear; y = .24f * yaw; break;
                    case "Neck2": x = 4 * nod - 5 * chant - sway + air * (2 * wave - 3); break;
                    case "Neck3": x = 3 * bounding + 2 * nod; z = -.4f * roll; break;
                    case "Head": x = pitch * .6f - 11 * chant - 8 * bounding - 4 * nod - .45f * rock + sway + 20*fallen - 24*rear; y = .5f * yaw; break;
                    case "Tail1": case "Tail2": case "Tail3":
                        int part = key[4] - '1';
                        float trailing = part * .8f;
                        x = part == 0 ? 5 * Mathf.Sin(phase) + bounding * (9 + 8 * Mathf.Sin(angle))
                            : (7 + part) * bounding * Mathf.Sin(angle - trailing);
                        float stream = (part == 0 ? -28 : part == 1 ? 16 : 7)
                            + 5 * Mathf.Sin(flow - trailing) + 7 * bound * Mathf.Sin(beat - trailing - 1.4f);
                        x = Mathf.Lerp(x, stream, air);
                        y = Mathf.Lerp((part == 0 ? 9 : part == 1 ? 12 : 14) * Mathf.Sin(phase * .73f - .45f * part),
                            5 * Mathf.Sin(flow - trailing), air);
                        break;
                    case "Feeler1": case "Feeler2": case "Feeler3":
                        float delay = (key[6] - '1') * .7f;
                        y = Mathf.Lerp(4 * Mathf.Sin(phase * .73f - delay), 3 * Mathf.Sin(flow - delay), air);
                        x = Mathf.Lerp(3 * Mathf.Sin(phase - delay) + 5 * bounding * Mathf.Sin(angle - delay),
                            4 * Mathf.Sin(flow - delay) + bound * 7 * Mathf.Sin(beat - delay - .9f), air);
                        break;
                    default: continue;
                }
                bones[i].localRotation = Quaternion.Euler(x, y, z);
            }
        }
    }
}
