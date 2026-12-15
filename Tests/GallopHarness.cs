namespace SkyTrio
{
    using System;
    using System.IO;
    using System.Text;

    public sealed partial class DrakeRig
    {
        private class Joint
        {
            public Vector3 localPosition, bind;
            public Quaternion localRotation = Quaternion.identity;
            public int parent;
            public Vector3 Apply(Vector3 p) => localPosition + localRotation * p;
        }
        private class Skin { public string[] names; }
        private static class Time { public const float deltaTime = 1f / 240; }
        private Skin data = new Skin();
        private Joint normal = new Joint();
        private Joint[] bones;
        private float speed, travelSpeed, lift, phase, bank = 0, pitch = 0, yaw = 0;
        private bool flying;
        private string move;
        private int[] hooves = new int[4];
        private Vector3[] tips = new Vector3[4];

        private static Quaternion Rotation(float angle, Vector3 axis)
        {
            float half = angle * .5f * Mathf.Deg2Rad;
            axis *= Mathf.Sin(half);
            return new Quaternion(axis.x, axis.y, axis.z, Mathf.Cos(half));
        }
        private static Quaternion Euler(float x, float y, float z) =>
            Rotation(y, Vector3.up) * Rotation(x, Vector3.right) * Rotation(z, Vector3.forward);

        private static Vector3 ReadVector(BinaryReader r) =>
            new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

        private DrakeRig(BinaryReader r)
        {
            if (r.ReadInt32() != 0x31594B53) throw new Exception("Expected SKY1");
            bones = new Joint[r.ReadInt32()];
            data.names = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string key = Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
                int suffix = key.LastIndexOf('_');
                data.names[i] = suffix > 0 && int.TryParse(key.Substring(suffix + 1), out _) ? key.Substring(0, suffix) : key;
                Joint b = bones[i] = new Joint { parent = r.ReadInt32(), localPosition = ReadVector(r) };
                b.bind = b.localPosition + (b.parent < 0 ? Vector3.zero : bones[b.parent].bind);
                if (ReadVector(r).sqrMagnitude > .000001f || r.ReadSingle() != 1) throw new Exception("Bind axes changed");
            }
            string[] names = { "LFoot", "RFoot", "LHand", "RHand" };
            for (int i = 0; i < 4; i++)
            {
                hooves[i] = Array.IndexOf(data.names, names[i]);
                tips[i] = Vector3.up * 10;
            }
            // Locate real fully weighted hoof tips rather than using end joints.
            int groups = r.ReadInt32();
            for (int g = 0; g < groups; g++)
            {
                r.ReadBytes(r.ReadInt32());
                int count = r.ReadInt32();
                for (int v = 0; v < count; v++)
                {
                    Vector3 vertex = ReadVector(r);
                    r.ReadBytes(20);
                    int foot = Array.IndexOf(hooves, r.ReadInt32());
                    r.ReadBytes(12);
                    float weight = r.ReadSingle();
                    r.ReadBytes(12);
                    if (foot >= 0 && weight > .999f && vertex.y < tips[foot].y) tips[foot] = vertex;
                }
                r.ReadBytes(r.ReadInt32() * 4);
            }
            for (int i = 0; i < 4; i++) tips[i] -= bones[hooves[i]].bind;
        }

        private Vector3 Hoof(int i)
        {
            Vector3 p = tips[i];
            for (int b = hooves[i]; b >= 0; b = bones[b].parent) p = bones[b].Apply(p);
            return normal.Apply(p);
        }

        private void Sample(float horizontal, float vertical, bool air = false, bool sprinting = false)
        {
            speed = horizontal;
            travelSpeed = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
            flying = air;
            lift = flying ? 1 : 0;
            var previous = new Vector3[4];
            var min = new float[] { 10, 10, 10, 10 };
            var max = new float[] { -10, -10, -10, -10 };
            bool running = air && sprinting && travelSpeed > .35f;
            int[] planted = new int[4], lifted = new int[4];
            int suspension = 0;
            for (int frame = 0; frame < 720; frame++)
            {
                phase += 3 * Time.deltaTime;
                Deity(0, sprinting);
                int clear = 0;
                for (int i = 0; i < 4; i++)
                {
                    var p = Hoof(i);
                    var delta = p - previous[i];
                    if (!(p.y >= -.012f && p.y < (air ? 1.55f : 1))) throw new Exception($"Height {p.y} foot {i} at {travelSpeed} air {air} sprint {sprinting} frame {frame}");
                    if (frame > 120)
                    {
                        if (delta.magnitude > .095f) throw new Exception($"Hoof discontinuity {i}");
                        min[i] = Mathf.Min(p.z,min[i]);
                        max[i] = Mathf.Max(p.z,max[i]);
                        if (p.y > .085f) clear++;
                        if (p.y > (flying ? (i < 2 ? .30f : .65f) : travelSpeed < 3 ? .11f : .29f)) lifted[i]++;
                        if (p.y < .012f && Mathf.Abs(delta.z + speed * Time.deltaTime) < .0005f) planted[i]++;
                    }
                    previous[i] = p;
                }
                if (clear == 4) suspension++;
            }
            for (int i = 0; i < 4; i++)
            {
                if (!flying && planted[i] < 65) throw new Exception($"Foot {i} sliding, {planted[i]} planted at {speed}");
                if (!air && travelSpeed > 0 && lifted[i] < 30) throw new Exception($"Foot {i} lacks clearance at {travelSpeed}");
                if (air && !running && max[i]-min[i] > .18f) throw new Exception($"Float leg cycling {i}");
                if (running && (max[i]-min[i] < .85f || lifted[i] < 30)) throw new Exception($"Missing sky stride {i} {max[i]-min[i]} {lifted[i]}");
            }
            if (air) return;
            if (speed >= 7 && suspension < 30) throw new Exception("Missing gallop suspension");
            if (speed == 2 && suspension > 0) throw new Exception("Walk should maintain ground contact");
        }

        private void FlightSequence(string samples)
        {
            using var output = string.IsNullOrEmpty(samples) ? null : new BinaryWriter(File.Create(samples));
            speed = travelSpeed = 7.5f;
            var previous = new Vector3[4];
            for (int frame = 0; frame < 240 * 10; frame++)
            {
                float t = frame * Time.deltaTime;
                bool fast = t >= 2 && t < 8;
                flying = t < 9.65f;
                lift = Mathf.MoveTowards(lift, flying ? 1 : 0, 6 * Time.deltaTime);
                speed = travelSpeed = Mathf.MoveTowards(speed, fast ? 12.75f : 7.5f, 25 * Time.deltaTime);
                phase += (2.65f + speed * .16f) * Time.deltaTime;
                Deity(0, fast);
                for (int i = 0; i < 4; i++)
                {
                    var p = Hoof(i);
                    if (frame > 0 && (p - previous[i]).magnitude > .095f) throw new Exception($"Transition snapped at {t}, foot {i}");
                    previous[i] = p;
                }
                if (output == null || frame % 8 != 0) continue;
                void Write(Joint j)
                {
                    var p = j.localPosition;
                    var q = j.localRotation;
                    output.Write(p.x); output.Write(p.y); output.Write(p.z);
                    output.Write(q.x); output.Write(q.y); output.Write(q.z); output.Write(q.w);
                }
                Write(normal);
                foreach (var j in bones) Write(j);
            }
        }

        public static void Verify(string path, string samples)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            var rig = new DrakeRig(reader);
            rig.Sample(0, 0);
            rig.Sample(2, 0);
            rig.Sample(7.5f, 0);
            rig.Sample(12.75f, 0, false, true);
            rig.Sample(0, 0, true, true);
            rig.Sample(0, 7.5f, true);
            rig.Sample(22, 0, true);
            rig.Sample(7.5f, 4, true);
            rig.Sample(12.75f, 0, true, true);
            rig.Sample(0, -7.5f, true, true);
            foreach (var cast in new[] { "Swift", "Judgement", "Dash", "Meteor" })
            {
                rig.move = cast;
                rig.Deity(.5f, true);
                if (!(rig.Hoof(0).y > -.01f && rig.Hoof(2).y > -.01f)) throw new Exception(cast);
            }
            reader.BaseStream.Position = 0;
            new DrakeRig(reader).FlightSequence(samples);
            Console.WriteLine("PASS Arceus weighted hoof contacts, walk, gallop, hover, float at speed, sprint flight, dives, transitions and casts");
        }
    }
}
