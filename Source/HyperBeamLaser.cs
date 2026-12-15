using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // Draw after DrakeRig has posed the jaw, even on frames between damage ticks.
    [DefaultExecutionOrder(350)]
    public sealed class HyperBeamLaser : MonoBehaviour
    {
        private static Mesh shaft, wave, pulseShaft, pulseWave;
        private static Material ink;
        private HyperBeam source;
        private float start;
        private Transform core;
        private readonly Transform[] rings = new Transform[3];

        internal static HyperBeamLaser Begin(HyperBeam source)
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            if (!ink)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (!shader) shader = Shader.Find("Legacy Shaders/Particles/Additive");
                ink = shader ? new Material(shader) { mainTexture = Texture2D.whiteTexture } : StormFX.Tracer;
                if (!ink) return null;
            }
            bool dragon = source is DragonPulse;
            if (dragon)
            {
                if (!pulseShaft) pulseShaft = BuildMesh(false,true);
                if (!pulseWave) pulseWave = BuildMesh(true,true);
            }
            else
            {
                if (!shaft) shaft = BuildMesh(false);
                if (!wave) wave = BuildMesh(true);
            }
            var beam = new GameObject(dragon ? "Dragon Pulse" : "Hyper Beam").AddComponent<HyperBeamLaser>();
            beam.source = source;
            beam.start = Time.time;
            beam.core = beam.Part(dragon ? pulseShaft : shaft);
            for (int i = 0; i < beam.rings.Length; i++) beam.rings[i] = beam.Part(dragon ? pulseWave : wave);
            beam.transform.localScale = Vector3.zero;
            return beam;
        }

        private Transform Part(Mesh mesh)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        internal void Stop()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void LateUpdate()
        {
            float age = Time.time - start;
            if (!source.Emitter || age >= source.Sustain) { Stop(); return; }
            float length = source.Trace(out var ray);
            if (length <= .01f) { transform.localScale = Vector3.zero; return; }
            transform.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction));
            float phase = age / source.Interval;
            float edge = Mathf.Min(age, source.Sustain - age);
            float radius = Mathf.SmoothStep(.15f, 1f, edge / .08f) * (1f - .055f * Mathf.Cos(2f * Mathf.PI * phase));
            transform.localScale = new Vector3(radius, radius, 1f);
            core.localScale = new Vector3(1f, 1f, length);

            // Compress the waves for nearby cover so even their leading edge
            // stays on the visible part of the laser.
            float run = Mathf.Min(42f, length);
            float depth = Mathf.Min(1.6f, run * .13f);
            for (int i = 0; i < rings.Length; i++)
            {
                float u = Mathf.Repeat(phase - i, rings.Length) / rings.Length;
                float size = phase < i ? 0f : Mathf.Clamp01(Mathf.Min(u, 1f - u) * 8f);
                rings[i].localPosition = Vector3.forward * (u * (run - depth));
                rings[i].localScale = new Vector3(size, size, depth);
            }
        }

        // Reuse the two meshes across casts. The closed core and translucent
        // shells use bounded vertex colours instead of adding lights to the scene.
        private static Mesh BuildMesh(bool pulse, bool dragon = false)
        {
            const int sides = 24;
            var points = new List<Vector3>();
            var colors = new List<Color32>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            void Band(float r0, float z0, Color c0, float r1, float z1, Color c1)
            {
                int first = points.Count;
                for (int i = 0; i < sides; i++)
                {
                    float theta = i * (2f * Mathf.PI / sides);
                    float x = Mathf.Cos(theta), y = Mathf.Sin(theta);
                    points.Add(new Vector3(x * r0, y * r0, z0));
                    points.Add(new Vector3(x * r1, y * r1, z1));
                    colors.Add(c0); colors.Add(c1);
                    uv.Add(new Vector2(.5f, .5f)); uv.Add(new Vector2(.5f, .5f));
                    int a = first + 2 * i, b = first + 2 * ((i + 1) % sides);
                    if (r0 > 0) { indices.Add(a); indices.Add(b); indices.Add(a + 1); }
                    if (r1 > 0) { indices.Add(a + 1); indices.Add(b); indices.Add(b + 1); }
                }
            }
            var ice = new Color(.78f, .99f, 1f);
            var aura = new Color(.08f, .82f, 1f, .21f);
            var blue = new Color(.06f, .42f, 1f, .08f);
            if (dragon)
            {
                ice = new Color(.93f,.83f,1f);
                aura = new Color(.62f,.17f,1f,.42f);
                blue = new Color(.34f,.08f,1f,.17f);
            }
            if (pulse)
            {
                var rim = dragon ? new Color(.24f,1f,.96f,.93f) : new Color(1f, .79f, .29f, .84f);
                Band(.56f, 0f, blue, 1.1f, .69f, aura);
                Band(1.1f, .69f, aura, 1.18f, .78f, rim);
                Band(1.18f, .78f, rim, 1.12f, .84f, ice);
                Band(1.12f, .84f, ice, .86f, 1f, aura);
            }
            else
            {
                Band(0, 0, ice, .34f, 0, ice);
                Band(.34f, 0, ice, .34f, 1, ice);
                Band(.34f, 1, ice, 0, 1, ice);
                Band(.34f, 0, ice, .84f, 0, blue);
                Band(.84f, 1, blue, .34f, 1, ice);
                Band(.51f, 0, aura, .51f, 1, aura);
                Band(.72f, 0, blue, .72f, 1, blue);
                Band(.97f, 0, blue, .97f, 1, blue);
            }
            var mesh = new Mesh { name = pulse ? "Beam wave" : "Beam core" };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }
    }
}
