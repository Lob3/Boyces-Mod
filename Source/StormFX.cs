using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // These effects are purely cosmetic. Each peer draws its own ribbons.
    internal static class StormFX
    {
        internal static Material Tracer;
        internal static void Slice(Vector3 center, Vector3 direction, bool aerial)
            => StormRibbons.Play(RibbonKind.Slice,center,center+direction,.21f,4,aerial ? -1 : 1);
        internal static void Slipstream(Vector3 from, Vector3 to, bool gold = false)
            => StormRibbons.Play(RibbonKind.Slipstream,from,to,.29f,6,gold ? 1 : -1);
        internal static void TailSweep(Vector3 center, float radius, float side)
            => StormRibbons.Play(RibbonKind.Sweep, center, center+Vector3.up, .26f, 4, side*radius);
        internal static void Dance(RoR2.CharacterBody body)
            => StormRibbons.Play(RibbonKind.Dance, body.corePosition, body.corePosition, .85f, 6, target:body);
        internal static void Rend(Vector3 center, Vector3 dir, float side)
            => StormRibbons.Play(RibbonKind.Rend, center, center+dir, .17f, 4, side);
        internal static void Rush(Vector3 a, Vector3 b)
            => StormRibbons.Play(RibbonKind.Rush, a, b, .16f, 3);
        internal static void Claw(Vector3 origin, Vector3 forward, float side)
            => StormRibbons.Play(RibbonKind.Claw, origin, origin + forward, .24f, 6, side);
        internal static void Punch(Vector3 from, Vector3 to)
            => StormRibbons.Play(RibbonKind.Punch, from, to, .27f, 4);
        internal static void Impact(Vector3 point, float radius)
            => StormRibbons.Play(RibbonKind.Impact, point, point + Vector3.up, .32f, 5, radius);
        internal static void Gust(Vector3 origin)
            => StormRibbons.Play(RibbonKind.Gust, origin, origin + Vector3.up, .52f, 4);
        internal static void AscentCharge(DragonAscent skill, Vector3 origin, Vector3 direction)
            => StormRibbons.Play(RibbonKind.Windup, origin, origin + direction,
                Balance.AscentCharge, 7, ascent: skill);
        internal static void AscentTrail(Vector3 from, Vector3 to)
            => StormRibbons.Play(RibbonKind.Wake, from, to, .23f, 3);
        internal static void SkySpark(RoR2.CharacterBody body, float elapsed = RayquazaLight.SkySparkStart)
            => StormRibbons.Play(RibbonKind.SkySpark, body.corePosition, body.corePosition,
                RayquazaLight.SkySparkDuration, RayquazaLight.SkySparkCount, target:body,
                elapsed:elapsed-RayquazaLight.SkySparkStart);
        internal static void AscentSurge(RoR2.CharacterBody caster, Vector3 direction,
            float elapsed = RayquazaLight.SurgeStart)
        {
            // Follow the animated head rather than the input aim or velocity.
            // During a ground pass the nose lifts before the motor levels out.
            var rig = caster.GetComponentInChildren<DrakeRig>();
            var head = rig && rig.mouth ? rig.mouth.parent : null;
            StormRibbons.Play(RibbonKind.Surge, direction, caster.corePosition,
                RayquazaLight.SurgeDuration, RayquazaLight.SurgeCount, target:caster, emitter:head,
                elapsed:elapsed-RayquazaLight.SurgeStart);
        }
        internal static void AscentMark(RoR2.CharacterBody target, Vector3 focus,
            float duration = Balance.AscentBlast-Balance.AscentImpact)
            => StormRibbons.Play(RibbonKind.AscentMark, focus, focus, duration, RayquazaLight.MarkCount, target:target);
        internal static void AscentBurst(Vector3 point)
            => StormRibbons.Play(RibbonKind.Burst,point,point,RayquazaLight.BurstDuration,RayquazaLight.BurstCount);

        // One large burst at the lock, smaller bursts at exposed enemies.
        // The server sends an existing cosmetic effect, never a second hit.
        internal static void AscentExplosion(Vector3 point, float size = Balance.AscentRadius)
        {
            var fx = RoR2.EffectCatalog.FindEffectIndex("WilloWispExplosion");
            if (fx == RoR2.EffectIndex.Invalid) fx = RoR2.EffectCatalog.FindEffectIndex("OmniExplosionVFX");
            if (fx == RoR2.EffectIndex.Invalid) { Impact(point, size); return; }
            RoR2.EffectManager.SpawnEffect(fx, new RoR2.EffectData {
                origin = point, scale = size, rotation = Quaternion.identity
            }, true);
        }
        internal static void Charge(HyperBeam beam, float seconds)
        {
            var mouth = beam.Emitter;
            if (mouth) StormRibbons.Play(RibbonKind.Charge, mouth.position,
                mouth.position + mouth.forward, Mathf.Max(.02f, seconds), 6, charge: beam);
        }
        internal static void Beam(Vector3 from, Vector3 to)
            => StormRibbons.Play(RibbonKind.Beam, from, to, .32f, 9);
        internal static void Launch(Vector3 from)
            => StormRibbons.Play(RibbonKind.Launch, from, from + Vector3.up * 65, .58f, 5);
        internal static void MeteorCharge(Transform mouth)
            => StormRibbons.Play(RibbonKind.MeteorCharge,mouth.position,mouth.position + Vector3.up,
                Balance.MeteorLaunch,RayquazaLight.ChargeCount,emitter:mouth);
        internal static void MeteorFlare(Vector3 from,Vector3 burst)
            => StormRibbons.Play(RibbonKind.MeteorFlare,from,burst,
                RayquazaLight.FlareDuration,RayquazaLight.FlareCount);
        internal static void Gather(RoR2.CharacterBody caster, float duration)
            => StormRibbons.Play(RibbonKind.Gather, caster.corePosition, caster.corePosition, duration, 12, target:caster);
        internal static void AscendStar(Vector3 from)
            => StormRibbons.Play(RibbonKind.Star, from, from + Vector3.up * 40, 1.25f, 15);
        internal static void Verdict(RoR2.CharacterBody victim, float drop)
            => StormRibbons.Play(RibbonKind.Verdict, victim.corePosition + Vector3.up * 58,
                victim.corePosition, drop + .66f, 3, drop, target:victim);
        internal static void Meteor(RoR2.CharacterBody target, Vector3? burst)
        {
            var point = target.corePosition;
            var start = burst.HasValue ? RayquazaLight.MeteorOrigin(burst.Value,point)
                : point + Vector3.up * 38 + Vector3.right * 10;
            StormRibbons.Play(RibbonKind.Meteor,start,point,Balance.MeteorDescent,4,target:target);
        }
    }

    internal enum RibbonKind { Claw, Punch, Impact, Gust, Charge, Beam, Launch, Meteor, Windup, Wake, Gather, Star, Verdict, Sweep, Dance, Rend, Rush, Surge, MeteorCharge, MeteorFlare, Burst, SkySpark, AscentMark, Slice, Slipstream }

    // One unlit mesh for both the gold interior and the green moving shell.
    // It shares the burst lifetime and returns to the same scene-local pool.
    internal sealed class AscentBurstSurface : MonoBehaviour
    {
        private readonly RayquazaLight.BlastShell shell = new RayquazaLight.BlastShell();
        private static readonly Bounds Footprint = new Bounds(Vector3.up*1.25f,Vector3.one*28f);
        private Mesh mesh;
        private Material ink;
        private float start;

        internal void Show(Vector3 point, float startTime)
        {
            start = startTime;
            transform.position = point;
            gameObject.SetActive(true);
            if (mesh) return;
            var shader = Shader.Find("Sprites/Default");
            if (!shader) shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (!shader) shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (!shader && !StormFX.Tracer) return;
            ink = shader ? new Material(shader) : new Material(StormFX.Tracer);
            ink.mainTexture = Texture2D.whiteTexture;
            ink.renderQueue = (int)RenderQueue.Transparent - 10;
            mesh = new Mesh { name = "Boyce's Mod Ascent blast" };
            mesh.MarkDynamic();
            mesh.vertices = shell.positions;
            mesh.colors32 = shell.colors;
            mesh.triangles = shell.triangles;
            mesh.bounds = Footprint;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // Rim intensity is view dependent. Sample only cameras that can see
        // this object, including separate spectator and split-screen views.
        private void OnWillRenderObject()
        {
            if (!mesh || !Camera.current) return;
            float t = Mathf.Clamp01((Time.time-start)/RayquazaLight.BurstDuration);
            shell.Sample(Vector3.zero,Camera.current.transform.position-transform.position,t);
            mesh.vertices = shell.positions;
            mesh.colors32 = shell.colors;
            mesh.bounds = Footprint;
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (ink) Destroy(ink);
        }
    }

    // A scene-local pool reuses both GameObjects and line buffers. No per-frame mesh allocations.
    [DefaultExecutionOrder(350)]
    public sealed class StormRibbons : MonoBehaviour
    {
        const float Tau = Mathf.PI * 2;
        const int Steps = 32;
        static readonly Color Ice = new Color(.88f, 1, 1);
        static readonly Color Gold = new Color(1, .78f, .2f);
        static readonly Color Aqua = new Color(.08f, .93f, 1);
        static readonly Color Flame = new Color(1, .25f, .07f);
        static readonly Color Emerald = new Color(.05f, 1, .44f);
        static Material ink;
        static StormRibbons pool;
        static readonly AnimationCurve stroke = new AnimationCurve(
            new Keyframe(0, .02f),new Keyframe(.46f, 1),new Keyframe(1, .02f));
        static readonly AnimationCurve even = AnimationCurve.Linear(0,1,1,1);

        sealed class Cast
        {
            public RibbonKind kind;
            public float start, duration, scale;
            public HyperBeam charge;
            public DragonAscent ascent;
            public Transform emitter;
            public RoR2.CharacterBody target;
            public Vector3 a, b;
            public LineRenderer[] lines;
            public AscentBurstSurface blast;
        }
        readonly List<Cast> active = new List<Cast>();
        readonly Stack<LineRenderer> spare = new Stack<LineRenderer>();
        readonly Stack<AscentBurstSurface> spareBlasts = new Stack<AscentBurstSurface>();
        readonly Vector3[] points = new Vector3[Steps + 1];
        int falling, bursts;

        internal static void Play(RibbonKind kind, Vector3 a, Vector3 b, float duration, int count,
            float scale = 1, HyperBeam charge = null, RoR2.CharacterBody target = null, DragonAscent ascent = null,
            Transform emitter = null, float elapsed = 0)
        {
            // Remote observers may receive the cast partway through a shot.
            // Start at its current phase and skip any already-finished effect.
            elapsed = Mathf.Max(0,elapsed);
            if (elapsed >= duration || Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (!ink)
            {
                if (StormFX.Tracer) ink = StormFX.Tracer;
                else
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (!shader) shader = Shader.Find("Legacy Shaders/Particles/Additive");
                    if (!shader) return;
                    ink = new Material(shader) { name = "SkyTrio VFX" };
                }
            }
            if (!pool) pool = new GameObject("SkyTrio effects").AddComponent<StormRibbons>();
            if (kind == RibbonKind.Meteor && pool.falling >= 24) return;
            if (kind == RibbonKind.Impact && pool.bursts >= 18) return;
            if (kind == RibbonKind.Meteor) pool.falling++;
            if (kind == RibbonKind.Impact) pool.bursts++;
            var cast = new Cast { a = a, b = b, kind = kind, scale = scale, duration = duration,
                start = Time.time-elapsed, charge = charge, ascent = ascent, target = target, emitter = emitter, lines = new LineRenderer[count] };
            if (kind == RibbonKind.Burst)
            {
                if (pool.spareBlasts.Count > 0) cast.blast = pool.spareBlasts.Pop();
                else
                {
                    cast.blast = new GameObject("Ascent blast").AddComponent<AscentBurstSurface>();
                    cast.blast.transform.SetParent(pool.transform,false);
                }
                cast.blast.Show(a,cast.start);
            }
            for (int i = 0; i < count; i++)
            {
                if (pool.spare.Count > 0) cast.lines[i] = pool.spare.Pop();
                else
                {
                    var go = new GameObject("Arc");
                    go.transform.SetParent(pool.transform, false);
                    var lr = go.AddComponent<LineRenderer>();
                    lr.useWorldSpace = true;
                    lr.shadowCastingMode = ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    lr.positionCount = Steps + 1;
                    cast.lines[i] = lr;
                }
                var line = cast.lines[i];
                line.sharedMaterial = ink;
                bool flat = kind == RibbonKind.Impact || kind == RibbonKind.Beam || kind == RibbonKind.Charge ||
                    kind == RibbonKind.Wake || kind == RibbonKind.Verdict || (kind == RibbonKind.Burst && i < 5) ||
                    (kind == RibbonKind.MeteorFlare && i < 3) || (kind == RibbonKind.MeteorCharge && i < 3) ||
                    (kind == RibbonKind.AscentMark && i < 3);
                line.widthCurve = flat ? even : stroke;
                line.enabled = true;
            }
            pool.active.Add(cast);
            pool.Paint(cast, elapsed/duration);
        }

        void LateUpdate()
        {
            for (int n = active.Count - 1; n >= 0; n--)
            {
                var c = active[n];
                // If the marked body dies, leave the light at its last position.
                if (c.kind == RibbonKind.AscentMark && c.target &&
                    (!c.target.healthComponent || !c.target.healthComponent.alive)) c.target = null;
                float t = (Time.time - c.start) / c.duration;
                if (c.kind == RibbonKind.Surge && c.target && c.emitter)
                {
                    c.b = c.target.footPosition + Vector3.up;
                    var heading = c.emitter.position - RayquazaLight.SurgePivot(c.b);
                    if (heading.sqrMagnitude > .25f) c.a = heading.normalized;
                }
                else if (c.target && (c.kind != RibbonKind.SkySpark ||
                    Time.time-c.start <= Balance.AscentApex-RayquazaLight.SkySparkStart))
                    c.b = c.kind == RibbonKind.AscentMark ? AscentSkillDef.Focus(c.target) : c.target.corePosition;
                if (t < 1 && (c.charge == null || (c.charge.Charging && c.charge.Emitter)) &&
                    (c.ascent == null || c.ascent.Charging) &&
                    ((c.kind != RibbonKind.Surge && c.kind != RibbonKind.SkySpark) || c.target) &&
                    (c.kind != RibbonKind.MeteorCharge || c.emitter))
                {
                    Paint(c, t);
                    continue;
                }
                foreach (var l in c.lines)
                {
                    l.enabled = false;
                    spare.Push(l);
                }
                if (c.blast)
                {
                    c.blast.gameObject.SetActive(false);
                    spareBlasts.Push(c.blast);
                }
                active.RemoveAt(n);
                if (c.kind == RibbonKind.Impact) bursts--;
                if (c.kind == RibbonKind.Meteor)
                {
                    falling--;
                    StormFX.Impact(c.b, 2.7f);
                }
            }
        }

        static Vector3 Radial(Vector3 u, Vector3 v, float angle)
            => u * Mathf.Cos(angle) + v * Mathf.Sin(angle);

        void Paint(Cast c, float t)
        {
            if (c.kind==RibbonKind.Surge || c.kind==RibbonKind.MeteorCharge || c.kind==RibbonKind.MeteorFlare ||
                c.kind==RibbonKind.Burst || c.kind==RibbonKind.SkySpark || c.kind==RibbonKind.AscentMark)
            {
                Vector3 origin = c.emitter ? c.emitter.position : c.a;
                for (int j=0;j<c.lines.Length;j++)
                {
                    var line = c.lines[j];
                    var color = c.kind==RibbonKind.Surge
                        ? RayquazaLight.Surge(points,c.b,c.a,t,j,out float width)
                        : c.kind==RibbonKind.SkySpark ? RayquazaLight.SkySpark(points,c.b,t,j,out width)
                        : c.kind==RibbonKind.AscentMark ? RayquazaLight.Mark(points,c.b,t,j,out width)
                        : c.kind==RibbonKind.Burst ? RayquazaLight.Burst(points,c.a,t,j,out width)
                        : RayquazaLight.Flare(points,origin,c.b,t,j,c.kind==RibbonKind.MeteorCharge,out width);
                    line.startColor = line.endColor = color;
                    line.widthMultiplier = width;
                    line.SetPositions(points);
                }
                return;
            }
            Vector3 a = c.a, b = c.b;
            if (c.charge != null)
            {
                var mouth = c.charge.Emitter;
                a = mouth.position;
                b = a + mouth.forward;
            }
            var d = b - a;
            var f = d.sqrMagnitude < .0001f ? Vector3.forward : d.normalized;
            var u = Vector3.Cross(Mathf.Abs(f.y) > .99f ? Vector3.forward : Vector3.up, f).normalized;
            var v = Vector3.Cross(f, u);
            float fade = 1 - t * t;
            for (int j = 0; j < c.lines.Length; j++)
            {
                var l = c.lines[j];
                float width = .08f, alpha = 1;
                Color color = Aqua;
                for (int k = 0; k <= Steps; k++)
                {
                    float s = (float)k / Steps;
                    float phase = s * Tau;
                    float zig = Mathf.Sin(49 * s + 4 * j + 15 * t) * Mathf.Sin(7 * s + 14 * t);
                    Vector3 p;
                    switch (c.kind)
                    {
                        case RibbonKind.Slice:
                            float slash = (s-.5f)*2.56f+(t-.5f)*1.2f;
                            float edge = Mathf.Sin(slash)*(2.38f-.074f*j);
                            p = a+f*((2.72f-.075f*j)*Mathf.Cos(slash)+.45f*t)
                                + u*edge + v*(edge*c.scale*(c.scale>0?.42f:1.14f)+.05f*j);
                            width = j==1 ? .34f : .095f;
                            color = j==1 ? Aqua : j==3 ? new Color(.13f,.36f,1f) : Ice;
                            break;
                        case RibbonKind.Slipstream:
                            float jetPhase = j*Tau/6f + s*.42f + t*.35f;
                            p = a + d*(s+(1-s)*t*.65f)
                                + Radial(u,v,jetPhase)*(.62f+.42f*(1-s)+t*.45f);
                            color = j%3 == 0 ? Ice : c.scale>0 ? Gold : Aqua;
                            width = j%3==1 ? .16f : .052f;
                            break;
                        case RibbonKind.Sweep:
                            float sweep = Mathf.Sign(c.scale) * (s*4.8f + t*5.3f) + j*.14f;
                            p = a + Radial(Vector3.right,Vector3.forward,sweep)
                                * (Mathf.Abs(c.scale) * (.51f + .49f*t) - .105f*j)
                                + Vector3.up*(.22f*Mathf.Sin(sweep)-.12f+.07f*j);
                            width=j==0 ? .34f : .075f;
                            color=j==0 ? Flame : j==1 ? Gold : Ice;
                            break;
                        case RibbonKind.Dance:
                            float spin=9*t+3.5f*s+j*Tau/6;
                            p=b+Radial(Vector3.right,Vector3.forward,spin)*(1.4f-.82f*t)
                                +Vector3.up*(-1.65f+2.35f*t+1.48f*s);
                            width=.135f;
                            color=j%2==0 ? Gold : new Color(.88f,.14f,.76f);
                            break;
                        case RibbonKind.Rush:
                            p=a+d*s+u*((j-1)*.58f);
                            width=j==1 ? .87f : .14f;
                            color=j==1 ? Flame : Gold;
                            alpha=j==1 ? .52f : 1;
                            break;
                        case RibbonKind.Rend:
                            float cut=(s-.5f)*2.38f+(t-.5f)*1.16f;
                            float blade=(2.08f+.27f*t)*Mathf.Sin(cut)*c.scale;
                            p=a+f*(2.25f*Mathf.Cos(cut)) + u*blade
                                +v*(blade*.57f+(j/2-.5f)*.41f+.04f*j);
                            width=j%2==0 ? .39f : .115f;
                            color=j%2==0 ? new Color(1,.04f,.08f) : Gold;
                            alpha=j%2==0 ? .71f : 1;
                            break;
                        case RibbonKind.Gather:
                            var crown = c.target ? c.target.footPosition + Vector3.up * 3.2f : b + Vector3.up * 2;
                            float swirl = 6*t + j*Tau/9 + 2.7f*s;
                            var spoke = Radial(Vector3.right,Vector3.forward,swirl);
                            float size = .12f + .41f*t;
                            p = j < 3 ? crown + Radial(j==0 ? Vector3.forward : Vector3.right,
                                j==1 ? Vector3.forward : Vector3.up,phase+5*t)*size
                                : crown + spoke*(1-s)*(2.4f-.85f*t) - Vector3.up*(1-s)*(2.7f-.8f*t);
                            color = j < 3 ? Ice : j%2==0 ? Gold : Aqua;
                            width = j < 3 ? size*.87f : .026f + .079f*t;
                            fade = Mathf.SmoothStep(0,1,t*4);
                            break;
                        case RibbonKind.Star:
                            float climb = Mathf.Clamp01(t*1.32f);
                            var orb = a + d * (climb * climb);
                            float bloom = Mathf.SmoothStep(0,1,(t-.68f)/.32f);
                            if (j < 3)
                            {
                                p = orb + Radial(j==0 ? u : v,j==1 ? u : f,phase)*(.52f+.67f*t);
                                width = .75f + .67f*t;
                            }
                            else
                            {
                                float lane = j*Tau/12;
                                p = orb - f*(s*Mathf.Min(16,40*climb*climb)*(1-bloom)) +
                                    Radial(u,v,lane+4*s*(1-bloom)+6*t)*s*(1.1f + 32*bloom);
                                width = .18f + .5f*bloom;
                            }
                            color = j%3==0 ? Ice : Gold;
                            fade = 1 - bloom*bloom;
                            break;
                        case RibbonKind.Verdict:
                            float seconds = t*c.duration;
                            float fallTime = Mathf.Clamp01(seconds/c.scale);
                            float decay = Mathf.Clamp01((seconds-c.scale)/.66f);
                            float spread = .32f + .68f*Mathf.SmoothStep(0,1,(fallTime-.74f)*4);
                            p = b + Vector3.up * (58 * (1 - s * fallTime * fallTime) - 2*s*fallTime);
                            color = j==2 ? Ice : Gold;
                            alpha = j==0 ? .25f : j==1 ? .72f : 1;
                            width = spread * (j==0 ? 2.4f : j==1 ? 1.13f : .5f);
                            fade = 1 - decay * decay;
                            break;
                        case RibbonKind.Windup:
                            float reach = (1 - t*t) * 2.65f + .34f;
                            var center = a + Vector3.up * 1.12f;
                            if (j < 2)
                                p = center + Radial(u,v,phase)*reach*(1-.15f*j)
                                    + f*((j*2-1)*(1-t));
                            else
                                p = center + Radial(u,v,j*Tau/5 + 9*t + 1.3f*s)*reach*(.28f+s)
                                    + f*((.5f-s)*reach);
                            width = j < 2 ? .055f + .07f*t : .12f;
                            color = j == 0 ? Ice : j%2 == 0 ? Gold : Emerald;
                            fade = 1;
                            break;
                        case RibbonKind.Wake:
                            p = a + d*s + u*((j-1)*(.78f+t*.6f));
                            width = j==1 ? 1.02f : .10f;
                            color = j==1 ? Emerald : Gold;
                            alpha = j==1 ? .48f : .9f;
                            break;
                        case RibbonKind.Claw:
                            // A tilted triple crescent, with a white hot cutting edge.
                            float h = (s - .5f) * 2.15f + (t - .4f) * .96f;
                            float x = c.scale * Mathf.Sin(h);
                            p = a + f * ((2.9f + t * .65f) * Mathf.Cos(h))
                                  + u * (2.35f * x) + v * ((j / 2 - 1) * .4f + .23f - x * .88f);
                            width = j % 2 == 0 ? .38f : .126f;
                            alpha = j % 2 == 0 ? .54f : 1;
                            color = j % 2 == 0 ? Aqua : Ice;
                            break;
                        case RibbonKind.Punch:
                            p = a + d * s + Radial(u,v,phase + j * 2 + 8 * t) *
                                ((j == 0 ? .04f : .47f + zig * .39f) * Mathf.Sin(Mathf.PI * s));
                            width = j == 0 ? .56f : .11f;
                            color = j == 0 ? Aqua : j == 1 ? Gold : Ice;
                            alpha = j == 0 ? .55f : 1;
                            break;
                        case RibbonKind.Impact:
                            float r = c.scale * (.18f + .82f * (1 - (1 - t) * (1 - t)));
                            if (j <= 1)
                                p = a + Radial(u, v, phase) * (r * (1 - j * .13f) + j * zig * .12f)
                                      + f * (.09f + .22f * j);
                            else
                                p = a + Radial(u,v,j * 2.1f) * (r * s + zig * .2f)
                                      + f * (.1f + r * s * (.65f + .18f * zig));
                            width = j == 0 ? .24f : .106f;
                            color = j == 0 ? Aqua : j == 1 ? Gold : Ice;
                            break;
                        case RibbonKind.Gust:
                            p = a + Radial(u, v, phase * .68f + j * 1.57f + t * 8)
                                * (.61f + s * .55f + t * .8f) + f * (-1f + 1.6f * t + s);
                            width = .18f;
                            color = j == 0 ? Gold : j == 1 ? Ice : Aqua;
                            break;
                        case RibbonKind.Charge:
                            color = j % 2 == 0 ? Gold : Aqua;
                            if (j < 2)
                                p = a + Radial(u,v,phase) * (.18f + (1 - t) * (.59f + j * .25f))
                                     + f * (.22f + j * .14f);
                            else
                                p = a + f * .25f + Radial(u,v,phase * .31f + j * 1.57f + t * 7)
                                    * (.03f + s * (.25f + (1 - t) * .92f));
                            width = j < 2 ? .045f : .028f + .095f * t;
                            fade = 1;
                            break;
                        case RibbonKind.Beam:
                            if (j < 3)
                            {
                                p = a + d * s;
                                width = j == 0 ? 1.58f : j == 1 ? .92f : .51f;
                                alpha = j == 0 ? .34f : j == 1 ? .74f : 1;
                                color = j == 0 ? Aqua : j == 1 ? Gold : Ice;
                            }
                            else if (j < 5)
                            {
                                p = a + d * s + Radial(u,v,phase * 3 + j * 3 + 14 * t)
                                    * (.78f + .46f * zig);
                                color = j == 3 ? Ice : Aqua;
                            }
                            else
                            {
                                float distance = Mathf.Min(d.magnitude * .23f, 4.5f);
                                p = a + f * (distance * (j - 4.8f + t * .65f))
                                    + Radial(u,v,phase) * (.69f + (j - 5) * .26f + t * .55f);
                                color = j % 2 == 0 ? Gold : Aqua;
                                width = .13f;
                            }
                            break;
                        default:
                            // Bright leading nucleus, tapered ember wake. The front
                            // crosses the designated target at t = 1, after 0.4 s.
                            bool fall = c.kind == RibbonKind.Meteor;
                            float progress = fall ? t * (.55f + .45f * t) : t;
                            float tail = Mathf.Min(progress * d.magnitude + .6f, fall ? 9 : 14);
                            p = a + d * progress + f * (.45f - s * tail);
                            if (j < 2)
                            {
                                float z = 1 - Mathf.Pow(1 - s, 5);
                                p = a + d * progress + f * (.5f - z * (j == 0 ? tail : 2.2f));
                                width = j == 0 ? 1.58f : 1.04f;
                                color = j == 0 ? Flame : Ice;
                            }
                            else
                            {
                                p += Radial(u,v,phase * 1.3f + j * 3 + t * 10) * (.47f + .56f * s + zig * .19f);
                                width = .23f;
                                color = j == 2 ? Gold : Flame;
                            }
                            fade = 1;
                            break;
                    }
                    points[k] = p;
                }
                color.a = fade * alpha;
                l.startColor = l.endColor = color;
                l.widthMultiplier = width * fade;
                l.SetPositions(points);
            }
        }
    }
}
