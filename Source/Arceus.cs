using EntityStates;
using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace SkyTrio
{
    public sealed class JudgementDay : StormSkill
    {
        internal const float LaunchAt = 1.65f, RainAt = 2.9f, StrikeAt = 3.35f, Length = 4.5f;
        private const float ProtectionTime = 30f;
        protected override string Move => "Judgement";
        protected override float Seconds => Length;
        private bool launched, raining, struck;
        private float start = -1;
        private MegaShot shot;
        private readonly HashSet<CharacterBody> marked = new HashSet<CharacterBody>();

        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(start >= 0 ? start : Run.FixedTimeStamp.now.t);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            float sent = reader.ReadSingle();
            start = float.IsNaN(sent) || float.IsInfinity(sent) ? -1 : sent;
        }

        public override void OnEnter()
        {
            base.OnEnter();
            float now = Run.FixedTimeStamp.now.t;
            if (start < 0 || start > now + .25f) start = now;
            age = fixedAge = Mathf.Clamp(now - start, 0, Length);
            if (NetworkServer.active)
            {
                var protection = DLC2Content.Buffs.HiddenRejectAllDamage;
                characterBody.AddTimedBuff(protection ? protection : RoR2Content.Buffs.HiddenInvincibility, ProtectionTime);
                characterBody.AddTimedBuff(SurvivorPack.PlateBuff, ProtectionTime);
                foreach (var ally in CharacterBody.readOnlyInstancesList)
                    if (ally && ally != characterBody && ally.isPlayerControlled && ally.healthComponent && ally.healthComponent.alive)
                        ally.AddTimedBuff(RoR2Content.Buffs.HiddenInvincibility, Length - fixedAge + .65f);
            }
            if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && fixedAge < Length)
            {
                shot = new GameObject("SkyTrio Judgement Day").AddComponent<MegaShot>();
                shot.Begin(characterBody, rig, start, fixedAge, true);
                var plates = characterBody.GetComponent<PlateOrbit>();
                if (plates) plates.Open(fixedAge);
                if (fixedAge < LaunchAt)
                {
                    Util.PlaySound("Play_obj_portalShaping_activate", gameObject);
                    StormFX.Gather(characterBody, LaunchAt - fixedAge);
                }
            }
            Tick();
        }

        protected override void Tick()
        {
            if (!launched && fixedAge >= LaunchAt)
            {
                launched = true;
                if (fixedAge < RainAt)
                {
                    Util.PlaySound("Play_golem_laser_fire", gameObject);
                    StormFX.AscendStar(characterBody.footPosition + Vector3.up * 3.2f);
                }
            }
            if (!raining && fixedAge >= RainAt)
            {
                raining = true;
                foreach (var victim in CharacterBody.readOnlyInstancesList)
                    if (IsEnemy(victim) && !victim.isPlayerControlled && marked.Add(victim))
                        StormFX.Verdict(victim, Mathf.Max(.01f, StrikeAt - fixedAge));
            }
            if (struck || fixedAge < StrikeAt) return;
            struck = true;
            Util.PlaySound("Play_mage_R_lightningBlast", gameObject);
            Util.PlaySound("Play_item_use_healAndRevive_activate", gameObject);
            StormFX.Impact(characterBody.corePosition, 6);
            // Snapshot again at impact. Newly spawned enemies also get a beam.
            var targets = new List<CharacterBody>();
            foreach (var victim in CharacterBody.readOnlyInstancesList)
            {
                if (!IsEnemy(victim) || victim.isPlayerControlled) continue;
                targets.Add(victim);
                if (!marked.Contains(victim)) StormFX.Verdict(victim, .01f);
                StormFX.Impact(victim.corePosition, 2.7f);
            }
            if (!NetworkServer.active) return;
            ArceusSpirit.Restore(characterBody);
            foreach (var victim in targets)
                if (IsEnemy(victim) && !victim.isPlayerControlled)
                    victim.healthComponent.Suicide(gameObject, gameObject, HitType(DamageSource.Special));

            foreach (var player in PlayerCharacterMasterController.instances)
            {
                if (!player || !player.isConnected || !player.networkUser || !player.networkUser.isParticipating) continue;
                var master = player.master;
                if (!master || master == characterBody.master || master.teamIndex != GetTeam()) continue;
                var existing = master.GetBody();
                if (existing && existing.healthComponent && existing.healthComponent.alive)
                {
                    ArceusSpirit.Restore(existing);
                    continue;
                }
                if (master.bodyPrefab && !master.cannotRevive && master.IsDeadAndOutOfLivesServer() &&
                    !master.IsExtraLifePendingServer()) master.RespawnExtraLifeHealAndRevive();
            }
        }

        public override void OnExit()
        {
            if (shot) shot.Close();
            base.OnExit();
        }
    }

    public sealed class ArceusDash : StormSkill
    {
        protected override string Move => "Dash";
        protected override float Seconds => .32f;
        private Vector3 direction;
        private float speed;
        private bool stopped;

        public override void OnEnter()
        {
            base.OnEnter();
            direction = GetAimRay().direction.normalized;
            speed = characterBody.moveSpeed * 7f;
            if (isAuthority && characterMotor && direction.y > .1f)
                characterMotor.Motor.ForceUnground();
            Util.PlaySound("Play_huntress_shift_start", gameObject);
            StormFX.Gust(characterBody.footPosition);
        }

        protected override void Tick()
        {
            if (stopped || !isAuthority || !characterMotor) return;
            if (fixedAge >= .24f) { Brake(); return; }

            // Shorten the last step at walls. The motor still performs its capsule
            // sweep, so a diagonal dash cannot teleport through a corner.
            float margin = Mathf.Max(.45f, characterBody.radius);
            float step = speed * Time.fixedDeltaTime;
            var ray = new Ray(characterBody.corePosition, direction);
            float room = VisibleDistance(ray, step + margin) - margin;
            if (room <= .005f) { Brake(); return; }
            characterMotor.velocity = direction * (Mathf.Min(step, room) / Time.fixedDeltaTime);
        }

        private void Brake()
        {
            stopped = true;
            characterMotor.velocity = Vector3.ClampMagnitude(characterMotor.velocity, characterBody.moveSpeed);
        }

        public override void OnExit()
        {
            if (!stopped && isAuthority && characterMotor) Brake();
            base.OnExit();
        }
    }

    // The replicated buff is the sole source of truth. A late joiner can reconstruct
    // the entire orbit locally without allocating network identities for the plates.
    public sealed class PlateOrbit : MonoBehaviour
    {
        private static readonly int[] Hues = {
            0xf54026, 0x168aff, 0xffcb15, 0x57d127, 0x5ff8fa, 0xb64030,
            0xb845f1, 0xda9233, 0x9da5ff, 0xff4186, 0xa1c720, 0xad793b,
            0x8452ad, 0x4748ff, 0x4b3857, 0x8ca8bd, 0xff90c9
        };
        private CharacterBody body;
        private Mesh mesh;
        private Material surface;
        private Texture2D palette;
        private Transform halo;
        private Vector3[] tablet, vertices;
        private Quaternion facing;
        private float start, height, castingUntil;
        internal void Open(float offset)
        {
            start = Time.time - offset;
            castingUntil = start + JudgementDay.Length;
        }
        private bool unavailable, needsLighting;

        private void Awake()
        {
            body = GetComponent<CharacterBody>();
            unavailable = Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
        }

        private void LateUpdate()
        {
            if (unavailable) return;
            bool casting = Time.time < castingUntil;
            if (!body || !SurvivorPack.PlateBuff || (!casting && !body.HasBuff(SurvivorPack.PlateBuff)) ||
                !body.healthComponent || !body.healthComponent.alive)
            {
                Hide();
                return;
            }
            if (!halo && !Build()) { unavailable = true; return; }
            bool opening = !halo.gameObject.activeSelf;
            if (opening)
            {
                if (!casting) start = Time.time;
                facing = Quaternion.identity;
                halo.gameObject.SetActive(true);
            }

            // Keep the wheel vertical even while looking straight up or diving.
            Vector3 aim = body.inputBank ? body.inputBank.aimDirection : transform.forward;
            aim.y = 0;
            if (aim.sqrMagnitude > .001f)
            {
                var target = Quaternion.LookRotation(aim);
                facing = opening ? target : Quaternion.Slerp(facing, target, 1f - Mathf.Exp(-16f * Time.deltaTime));
            }

            Vector3 feet = body.footPosition;
            float gap = body.characterMotor && body.characterMotor.isGrounded ? 0 : 2f;
            float slope = 0;
            if (Physics.Raycast(feet + Vector3.up * .6f, Vector3.down, out var hit, 2f,
                LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
            {
                gap = hit.distance - .6f;
                slope = Vector3.Dot(hit.normal, facing * Vector3.right) / Mathf.Max(.7f, hit.normal.y);
            }
            // Rise immediately on landing. Ease down across ledges and takeoff.
            float clearance = HaloLayout.CenterHeight(gap, slope);
            height = opening ? clearance : Mathf.Max(clearance, height - 3.5f * Time.deltaTime);
            halo.SetPositionAndRotation(feet + Vector3.up * height, facing);
            HaloLayout.Arrange(Time.time - start, tablet, vertices);
            mesh.vertices = vertices;
            if (needsLighting) mesh.RecalculateNormals();
        }

        private static class HaloLayout
        {
            private const float Radius = 1.55f;
            private const float HalfLength = .225f;

            // Project the outer rim onto the ground normal in the wheel's plane.
            public static float CenterHeight(float gap, float slope) =>
                Mathf.Max(1.34f, (Radius + HalfLength + .10f) * Mathf.Sqrt(1 + slope * slope) - gap);

            public static Vector3 Taper(Vector3 point)
            {
                float along = point.y / .33f;
                return new Vector3(point.x * (.45f + .15f * along), along * HalfLength, point.z * .62f);
            }

            public static void Arrange(float t, Vector3[] plaque, Vector3[] output)
            {
                int count = output.Length / plaque.Length;
                float open = Mathf.SmoothStep(0, 1, t / .72f);
                float flare = Mathf.Sin(Mathf.PI * open);
                float radius = Radius - .38f * (1f - open) + .09f * flare;
                float scale = open + .25f * flare;
                float spin = t * .23f - .76f * (1f - open);
                for (int i = 0; i < count; i++)
                {
                    float angle = spin + 2 * Mathf.PI * i / count;
                    float x = Mathf.Sin(angle), y = Mathf.Cos(angle);
                    Vector3 radial = new Vector3(x, y, 0);
                    Vector3 tangent = new Vector3(y, -x, 0);
                    // Open each jewel edge-on, then rock around its long axis.
                    float tilt = (1f - open) * 1.42f + .17f * Mathf.Sin(3 * angle + 1.8f * t);
                    float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
                    Vector3 right = (tangent * c + Vector3.forward * s) * scale;
                    Vector3 normal = (Vector3.forward * c - tangent * s) * scale;
                    Vector3 center = radial * radius;
                    Vector3 up = radial * scale;
                    int offset = i * plaque.Length;
                    for (int p = 0; p < plaque.Length; p++)
                    {
                        Vector3 v = plaque[p];
                        output[offset + p] = center + right * v.x + up * v.y + normal * v.z;
                    }
                }
            }
        }

        // Each plaque is a closed, bevelled octagon with a gold setting, enamel
        // inset, raised diamond and ivory glint. Both faces carry the same inlay.
        // Build once, then move all seventeen in a single dynamic mesh / material.
        private bool Build()
        {
            var shader = Shader.Find("Unlit/Texture");
            if (!shader) shader = Shader.Find("Hopoo Games/Deferred/Standard");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader && body.modelLocator && body.modelLocator.modelTransform)
            {
                var model = body.modelLocator.modelTransform.GetComponentInChildren<SkinnedMeshRenderer>();
                if (model && model.sharedMaterial) shader = model.sharedMaterial.shader;
            }
            if (!shader) return false;
            needsLighting = shader.name != "Unlit/Texture" && shader.name != "Sprites/Default";

            var points = new List<Vector3>();
            var indices = new List<int>();
            var tones = new List<int>();
            void Ring(float x, float y, float z, float corner, int tone, bool gem = false)
            {
                float cut = gem ? y * .94f : corner;
                points.Add(new Vector3(-x + corner, -y, z));
                points.Add(new Vector3( x - corner, -y, z));
                points.Add(new Vector3( x, -y + cut, z));
                points.Add(new Vector3( x,  y - cut, z));
                points.Add(new Vector3( x - corner,  y, z));
                points.Add(new Vector3(-x + corner,  y, z));
                points.Add(new Vector3(-x,  y - cut, z));
                points.Add(new Vector3(-x, -y + cut, z));
                for (int i = 0; i < 8; i++) tones.Add(tone);
            }
            void Join(int a, int b, bool reverse)
            {
                if (reverse) { int tmp = a; a = b; b = tmp; }
                for (int i = 0; i < 8; i++)
                {
                    int j = (i + 1) % 8;
                    indices.Add(a+i); indices.Add(a+j); indices.Add(b+i);
                    indices.Add(a+j); indices.Add(b+j); indices.Add(b+i);
                }
            }
            Ring(.182f, .33f, -.034f, .06f, 0);
            Ring(.182f, .33f,  .034f, .06f, 0);
            Join(0, 8, false);
            foreach (int side in new[] { -1, 1 })
            {
                int first = points.Count;
                Ring(.169f, .316f, side * .048f, .055f, 1);
                Ring(.145f, .293f, side * .048f, .045f, 2);
                Ring(.136f, .284f, side * .04f, .04f, 3);
                Ring(.128f, .276f, side * .04f, .04f, 4);
                Ring(.106f, .252f, side * .044f, .032f, 5);
                Ring(.084f, .156f, side * .046f, .077f, 6, true);
                Ring(.074f, .142f, side * .052f, .068f, 7, true);
                Ring(.049f, .101f, side * .056f, .046f, 8, true);
                Ring(.039f, .086f, side * .056f, .036f, 9, true);
                Join(side > 0 ? 8 : 0, first, side < 0);
                for (int j = first; j < points.Count - 8; j += 8)
                    Join(j, j + 8, side < 0);
                int apex = points.Count;
                points.Add(new Vector3(0, 0, side * .077f));
                tones.Add(10);
                for (int j = 0; j < 8; j++)
                {
                    int a = apex - 8 + j, b = apex - 8 + (j + 1) % 8;
                    indices.Add(side > 0 ? a : b); indices.Add(side > 0 ? b : a); indices.Add(apex);
                }
            }

            tablet = points.ToArray();
            for (int i = 0; i < tablet.Length; i++) tablet[i] = HaloLayout.Taper(tablet[i]);
            vertices = new Vector3[tablet.Length * Hues.Length];
            var triangles = new int[indices.Count * Hues.Length];
            var uv = new Vector2[vertices.Length];
            // Lay out texels in ring order. Bilinear interpolation now shades the
            // facets between adjacent bands without bleeding unrelated colors.
            int[] bands = { 0, 2, 1, 2, 3, 5, 4, 2, 1, 4, 2 };
            palette = new Texture2D(bands.Length, Hues.Length, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < Hues.Length; i++)
            {
                int hue = Hues[i];
                Color enamel = new Color32((byte)(hue >> 16), (byte)(hue >> 8), (byte)hue, 255);
                Color[] shades = { new Color(.91f, .60f, .22f), new Color(1f, .81f, .34f),
                    new Color(1f, 1f, .94f), Color.Lerp(enamel, Color.black, .45f), enamel,
                    Color.Lerp(enamel, Color.white, .58f) };
                for (int band = 0; band < bands.Length; band++)
                    palette.SetPixel(band, i, shades[bands[band]]);
                for (int p = 0; p < tablet.Length; p++)
                    uv[i * tablet.Length + p] = new Vector2((tones[p] + .5f) / bands.Length, (i + .5f) / Hues.Length);
                for (int p = 0; p < indices.Count; p++)
                    triangles[i * indices.Count + p] = i * tablet.Length + indices[p];
            }
            palette.Apply(false, true);
            surface = new Material(shader) { name = "Multitype enamel", mainTexture = palette };
            mesh = new Mesh { name = "Multitype plates" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 7f);
            halo = new GameObject("Multitype").transform;
            halo.gameObject.SetActive(false);
            halo.SetParent(transform, false);
            halo.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = halo.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return true;
        }

        private void OnDisable() => Hide();

        private void Hide()
        {
            if (halo && halo.gameObject.activeSelf) halo.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (halo) Destroy(halo.gameObject);
            if (mesh) Destroy(mesh);
            if (surface) Destroy(surface);
            if (palette) Destroy(palette);
        }
    }
}
