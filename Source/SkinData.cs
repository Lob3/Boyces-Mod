using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace SkyTrio
{
    // Read the baked skins once. All lobby and gameplay instances share immutable assets.
    internal sealed class SkinData
    {
        internal struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
            public Pose(BinaryReader input)
            {
                position = Point(input);
                rotation = new Quaternion(input.ReadSingle(), input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            }
        }

        internal sealed class Motion
        {
            public float seconds;
            public int frames;
            public Pose[] samples;
        }

        public readonly Dictionary<string, Motion> clips = new Dictionary<string, Motion>();
        public readonly string[] names;
        public readonly int[] parent;
        public readonly Pose[] rest;
        public readonly Mesh[] meshes;
        public readonly Material[] materials;
        public readonly int head;
        public readonly Bounds bounds;
        private static readonly Dictionary<string,SkinData> cache = new Dictionary<string,SkinData>();

        public static SkinData Get(string key, Material template = null)
        {
            if (cache.TryGetValue(key, out var cached)) return cached;
            using (var stream = typeof(SkinData).Assembly.GetManifestResourceStream(key + ".bin"))
            {
                if (stream == null) throw new InvalidDataException("Missing " + key + ".bin");
                using (var source = new BinaryReader(stream)) return cache[key] = new SkinData(source, key, template);
            }
        }

        private static string Name(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        private static Vector3 Point(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        private static int Count(BinaryReader r, int limit)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > limit) throw new InvalidDataException("Unexpected SKY1 array length " + n);
            return n;
        }

        private SkinData(BinaryReader r, string key, Material template)
        {
            if (r.ReadUInt32() != 0x31594B53) throw new InvalidDataException("Expected a SKY1 skin");
            int count = Count(r, 512);
            names = new string[count];
            parent = new int[count];
            rest = new Pose[count];
            var world = new Matrix4x4[count];
            var bind = new Matrix4x4[count];
            for (int i = 0; i < count; i++)
            {
                var bone = Name(r);
                int last = bone.LastIndexOf('_');
                names[i] = last > 0 && int.TryParse(bone.Substring(last + 1), out _) ? bone.Substring(0, last) : bone;
                if (string.Equals(names[i], "head", StringComparison.OrdinalIgnoreCase)) head = i;
                parent[i] = r.ReadInt32();
                if (parent[i] >= i || parent[i] < -1) throw new InvalidDataException("Bad joint order");
                rest[i] = new Pose(r);
                var local = Matrix4x4.TRS(rest[i].position, rest[i].rotation, Vector3.one);
                world[i] = parent[i] < 0 ? local : world[parent[i]] * local;
                bind[i] = world[i].inverse;
            }

            int parts = Count(r, 64);
            meshes = new Mesh[parts];
            materials = new Material[parts];
            Bounds total = default;
            for (int i = 0; i < parts; i++)
            {
                string name = key + "_" + i;
                materials[i] = Surface(template, name, r.ReadBytes(Count(r, 1 << 24)),
                    key != "Dragonite", key == "Mega" && i == 0, key == "Mega" || key == "Rayquaza" || key=="Haxorus", key=="Greninja" || key=="Ash");
                meshes[i] = Geometry(r, name, bind);
                if (i == 0) total = meshes[i].bounds;
                else total.Encapsulate(meshes[i].bounds);
            }
            bounds = total;
            int motions = Count(r, 128);
            for (int i = 0; i < motions; i++)
            {
                string name = Name(r);
                var clip = new Motion { seconds = r.ReadSingle(), frames = Count(r, 4096) };
                if (clip.frames < 2 || clip.seconds <= 0) throw new InvalidDataException(name);
                clip.samples = new Pose[count * clip.frames];
                for (int j = 0; j < clip.samples.Length; j++) clip.samples[j] = new Pose(r);
                clips.Add(name, clip);
            }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Unexpected bytes in " + key);
        }

        // Small, coloured details share the body atlas. Isolate only those texels
        // for HGStandard so the emerald scales still pick up the stage lighting.
        private static void Markings(Material mat, Texture2D tex)
        {
            if (!mat.HasProperty("_EmTex") || !mat.HasProperty("_EmPower") || !mat.HasProperty("_EmColor")) return;
            var pixels = tex.GetPixels32();
            for (int i = 0; i < pixels.Length; ++i)
            {
                var p = pixels[i];
                bool accent = p.r > 155 && (p.r > p.b + 48 || p.r > p.g + 50);
                pixels[i] = accent ? p : new Color32(0,0,0,255);
            }
            var glow = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, true) {
                name = mat.name + "_Markings", ignoreMipmapLimit = true,
                wrapMode = tex.wrapMode, filterMode = tex.filterMode,
                anisoLevel = tex.anisoLevel, mipMapBias = tex.mipMapBias
            };
            glow.SetPixels32(pixels);
            glow.Apply(true, true);
            mat.SetTexture("_EmTex", glow);
            mat.SetColor("_EmColor", Color.white);
            mat.SetFloat("_EmPower", .65f);
        }

        private static Material Surface(Material template, string name, byte[] png, bool twoSided, bool masked, bool serpent, bool ninja)
        {
            var shader = template ? template.shader : Shader.Find("Hopoo Games/Deferred/Standard");
            if (!shader) shader = Shader.Find("Standard");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) throw new InvalidOperationException("Missing character shader.");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name + "_Albedo" };
            bool detailed = serpent || ninja;
            if (!tex.LoadImage(png, !detailed)) throw new InvalidDataException("Invalid texture " + name);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = detailed ? 16 : 4;
            var mat = new Material(shader) { name = name, mainTexture = tex };
            if (detailed)
            {
                // Runtime skins load during startup, sometimes under a reduced
                // texture budget. Keep their full atlases and retain mip filtering.
                tex.ignoreMipmapLimit = true;
                tex.mipMapBias = ninja ? -1.1f : -.75f;
                if (ninja)
                {
                    // Preserve original painted colour in shadow. The red-only
                    // highlight mask for the dragons clipped the pink scarf.
                    // Ash's back star faces away from the key light in play.
                    if (mat.HasProperty("_EmTex")) mat.SetTexture("_EmTex",tex);
                    if (mat.HasProperty("_EmColor")) mat.SetColor("_EmColor",Color.white);
                    if (mat.HasProperty("_EmPower")) mat.SetFloat("_EmPower",name=="Ash_2" ? .80f : .63f);
                }
                else Markings(mat, tex);
                tex.Apply(true, true);
            }
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", ninja ? new Color(.40f,.40f,.40f,1f) : Color.white);
            if (mat.HasProperty("_SpecularStrength")) mat.SetFloat("_SpecularStrength", ninja ? .025f : .10f);
            if (mat.HasProperty("_SpecularExponent")) mat.SetFloat("_SpecularExponent", 14f);
            if (twoSided)
            {
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                if (mat.HasProperty("_CullMode")) mat.SetFloat("_CullMode", 0f);
            }
            if (masked)
            {
                if (mat.HasProperty("_EnableCutout")) mat.SetFloat("_EnableCutout", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", .38f);
                mat.EnableKeyword("CUTOUT");
                mat.EnableKeyword("_ALPHATEST_ON");
            }
            return mat;
        }

        private static Mesh Geometry(BinaryReader r, string name, Matrix4x4[] bind)
        {
            int n = Count(r, 65534);
            var points = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector2[n];
            var skin = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                points[i] = Point(r);
                normals[i] = Point(r);
                uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                skin[i] = new BoneWeight {
                    boneIndex0 = r.ReadInt32(), boneIndex1 = r.ReadInt32(),
                    boneIndex2 = r.ReadInt32(), boneIndex3 = r.ReadInt32(),
                    weight0 = r.ReadSingle(), weight1 = r.ReadSingle(),
                    weight2 = r.ReadSingle(), weight3 = r.ReadSingle()
                };
            }
            var indices = new int[Count(r, n * 36)];
            for (int j = 0; j < indices.Length; j++) indices[j] = r.ReadInt32();
            var mesh = new Mesh { name = name, vertices = points, normals = normals, uv = uv,
                triangles = indices, bindposes = bind, boneWeights = skin };
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
