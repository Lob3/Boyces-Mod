using System;
using System.Collections.Generic;
using EntityStates;
using RoR2;
using RoR2.CharacterAI;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace SkyTrio
{
    public sealed class DoubleTeam : StormSkill
    {
        protected override string Move => "DoubleTeam";
        protected override float Seconds => .34f;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Any;

        public override void OnEnter()
        {
            base.OnEnter();
            if (NetworkServer.active) characterBody.GetComponent<DoubleTeamPower>().Begin();
            StormFX.Gust(characterBody.corePosition);
            Util.PlaySound("Play_huntress_shift_start", gameObject);
        }

        // A separate networked body keeps the skin, motor, hurt boxes and network
        // transform. It has no master, inventory, skill inputs or extra player slot.
        internal static CharacterBody Prefab { get; private set; }

        internal static GameObject MakeClone(GameObject source, Transform vault)
        {
            var copy = Object.Instantiate(source, vault, false);
            copy.name = "SkyTrioGreninjaDecoyBody";
            SurvivorPack.Serialized(copy.GetComponent<NetworkIdentity>(), "m_AssetId",
                NetworkHash128.Parse("c2d803b5741943959ff9090e33ff6c1d"));
            // The server drives the decoy's Weapon state directly. Keep the
            // regular projectile simulator, but no player-controlled skills.
            copy.AddComponent<DecoyCombat>();
            Object.DestroyImmediate(copy.GetComponent<BondPower>());
            Object.DestroyImmediate(copy.GetComponent<DoubleTeamPower>());
            var slots = copy.GetComponent<SkillLocator>();
            slots.primary = slots.secondary = slots.utility = slots.special = null;
            foreach (var skill in copy.GetComponents<GenericSkill>()) Object.DestroyImmediate(skill);

            var main = EntityStateMachine.FindByCustomName(copy, "Body");
            var body = copy.GetComponent<CharacterBody>();
            main.initialStateType = main.mainStateType = body.preferredInitialStateType =
                new SerializableEntityStateType(typeof(GenericCharacterMain));
            body.bodyFlags |= CharacterBody.BodyFlags.Masterless | CharacterBody.BodyFlags.IgnoreItemUpdates |
                CharacterBody.BodyFlags.IgnoreFallDamage | CharacterBody.BodyFlags.IgnoresRecordDeathEvent |
                CharacterBody.BodyFlags.DontLeaveGhostly | CharacterBody.BodyFlags.IgnoreSoulExtraction;
            body.baseMaxHealth = 30f;
            body.levelMaxHealth = 9f;
            body.baseRegen = body.levelRegen = body.baseArmor = 0f;
            body.alwaysAim = false;
            var team = copy.GetComponent<TeamComponent>();
            team.hideAllyCardDisplay = team.hideIndicator = true;
            // ModelLocator normally detaches its model on death. Keep the
            // decoy's model owned by the body so destruction removes both.
            var locator = copy.GetComponent<ModelLocator>();
            locator.dontReleaseModelOnDeath = locator.noCorpse = true;
            locator.preserveModel = false;
            Prefab = body;
            return copy;
        }
    }

    [DefaultExecutionOrder(-100)]
    public sealed class DoubleTeamPower : MonoBehaviour
    {
        private const int Count = 10;
        private const float Duration = 7f, Interval = .075f, TauntRadius = 65f;
        private readonly CharacterBody[] copies = new CharacterBody[Count];
        private readonly Dictionary<BaseAI, CharacterBody> prior = new Dictionary<BaseAI, CharacterBody>();
        private static Action<CharacterBody,float> Setter(string name) => (Action<CharacterBody,float>)
            Delegate.CreateDelegate(typeof(Action<CharacterBody,float>),
                typeof(CharacterBody).GetProperty(name).GetSetMethod(true));
        private static readonly Action<CharacterBody,float> Speed = Setter("moveSpeed"),
            Acceleration = Setter("acceleration");
        private CharacterBody owner;
        private float remaining, nextTurn;
        private int spawned;

        private void OnEnable()
        {
            owner = GetComponent<CharacterBody>();
            owner.onRecalculateStats += Apply;
        }

        private void OnDisable()
        {
            if (owner) owner.onRecalculateStats -= Apply;
            Finish();
        }

        private static void Apply(CharacterBody body)
        {
            if (body.HasBuff(SurvivorPack.DoubleBuff)) Speed(body, body.moveSpeed * 1.5f);
        }

        private static bool Alive(CharacterBody body) =>
            body && body.healthComponent && body.healthComponent.alive;

        private void MatchCaster(CharacterBody echo)
        {
            if (!owner || !owner.characterMotor) return;
            // The motor's final walking speed includes sprint, items, slows
            // and the owner's Double Team multiplier. Never multiply it twice.
            Speed(echo, owner.characterMotor.walkSpeed);
            Acceleration(echo, owner.acceleration);
        }

        internal void Begin()
        {
            if (!NetworkServer.active || !Alive(owner) || !DoubleTeam.Prefab) return;
            Finish();
            remaining = Duration;
            owner.AddBuff(SurvivorPack.DoubleBuff);
            owner.AddBuff(DLC3Content.Buffs.Untargetable);
            spawned = 0;
            Spawn();
            nextTurn = .15f;
            Redirect();
        }

        private void Spawn()
        {
            // Jump across the circle between arrivals instead of lining the
            // first few up on one side of a moving player.
            int lane = spawned++ * 3 % Count;
            var outward = Direction(lane);
            var echo = Object.Instantiate(DoubleTeam.Prefab, SpawnPoint(outward), Quaternion.LookRotation(outward));
            copies[lane] = echo;
            echo.teamComponent.teamIndex = owner.teamComponent.teamIndex;
            echo.GetComponent<DecoyCombat>().Caster = owner;
            if (owner.HasBuff(SurvivorPack.BondBuff)) echo.AddBuff(SurvivorPack.BondBuff);
            echo.inputBank.aimDirection = echo.inputBank.moveVector = outward;
            echo.onRecalculateStats += MatchCaster;
            MatchCaster(echo);
            NetworkServer.Spawn(echo.gameObject);
        }

        private void Despawn(CharacterBody echo)
        {
            if (!echo) return;
            echo.onRecalculateStats -= MatchCaster;
            NetworkServer.Destroy(echo.gameObject);
        }

        private static Vector3 Direction(int lane)
        {
            float angle = lane * (2f * Mathf.PI / Count);
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        private Vector3 SpawnPoint(Vector3 outward)
        {
            // Leave room for the capsule, then let the stock motor handle slopes
            // and gravity. A blocked lane starts beside the caster and runs out.
            var center = owner.transform.position;
            const float spread = 2.5f;
            if (Physics.SphereCast(center, owner.radius, outward, out var hit, spread,
                LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                return center + outward * Mathf.Max(0, hit.distance - .1f);
            var point = center + outward * spread;
            if (!owner.characterMotor.isGrounded) return point;
            return Physics.Raycast(point, Vector3.down, out var floor, owner.height + 1f,
                LayerIndex.world.mask, QueryTriggerInteraction.Ignore) && floor.normal.y > .55f
                ? floor.point + (center - owner.footPosition) : center;
        }

        private void Steer(CharacterBody echo, int lane)
        {
            // Alternate clockwise and counterclockwise arcs, widening on the
            // first stride and curving back toward a moving caster.
            var offset = echo.transform.position - owner.transform.position;
            offset.y = 0;
            float distance = offset.magnitude;
            var radial = distance > .05f ? offset / distance : Direction(lane);
            float radius = 5.5f + lane % 4 + 1.4f * Mathf.Sin(remaining * 3f + lane);
            var tangent = Vector3.Cross(Vector3.up, radial) * (lane % 2 == 0 ? 1f : -1f);
            var heading = (tangent + radial * ((radius - distance) * .6f)).normalized;
            if (echo.characterMotor.isGrounded)
            {
                var origin = echo.transform.position;
                float ahead = Mathf.Clamp(echo.characterMotor.walkSpeed * .15f, 1.8f, 6f);
                if (Physics.Raycast(origin, heading, ahead, LayerIndex.world.mask, QueryTriggerInteraction.Ignore) ||
                    !Physics.Raycast(origin + heading * ahead, Vector3.down, 3f,
                        LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                    heading = (-radial - tangent).normalized;
            }
            echo.inputBank.moveVector = heading;
            if (!echo.shouldAim) echo.inputBank.aimDirection = heading;
        }

        private void FixedUpdate()
        {
            if (remaining <= 0f || !NetworkServer.active) return;
            if (!Alive(owner) || remaining <= Time.fixedDeltaTime + .0001f)
            {
                Finish();
                return;
            }

            remaining -= Time.fixedDeltaTime;
            nextTurn -= Time.fixedDeltaTime;
            while (spawned < Count && Duration - remaining + .0001f >= spawned * Interval) Spawn();
            bool ash = owner.HasBuff(SurvivorPack.BondBuff);
            int living = 0;
            for (int i = 0; i < Count; ++i)
            {
                var echo = copies[i];
                if (!Alive(echo))
                {
                    Despawn(echo);
                    copies[i] = null;
                    continue;
                }
                ++living;
                MatchCaster(echo);
                if (ash != echo.HasBuff(SurvivorPack.BondBuff))
                {
                    if (ash) echo.AddBuff(SurvivorPack.BondBuff);
                    else echo.RemoveBuff(SurvivorPack.BondBuff);
                }
                if (nextTurn <= 0) Steer(echo, i);
            }
            if (nextTurn <= 0) nextTurn = .1f;
            // A first decoy can die before the second arrives. Leave the
            // scheduled wave running and clear any stale AI locks in the gap.
            if (living == 0 && spawned == Count) Finish();
            else Redirect();
        }

        private CharacterBody Closest(Vector3 origin)
        {
            CharacterBody result = null;
            float best = float.PositiveInfinity;
            foreach (var echo in copies)
            {
                if (!Alive(echo)) continue;
                float distance = (echo.transform.position - origin).sqrMagnitude;
                if (distance >= best) continue;
                result = echo;
                best = distance;
            }
            return result;
        }

        private static void Target(BaseAI ai, CharacterBody target)
        {
            ai.currentEnemy.Reset();
            ai.enemyAttention = 0;
            if (!Alive(target)) return;
            ai.currentEnemy.gameObject = target.gameObject;
            ai.currentEnemy.Update();
            ai.enemyAttention = ai.enemyAttentionDuration;
        }

        private void Redirect()
        {
            var enemies = TeamMask.GetEnemyTeams(owner.teamComponent.teamIndex);
            var all = CharacterMaster.readOnlyInstancesList;
            for (int i = 0; i < all.Count; ++i)
            {
                var master = all[i];
                if (!master || master.teamIndex <= TeamIndex.Neutral || master.teamIndex == owner.teamComponent.teamIndex ||
                    !enemies.HasTeam(master.teamIndex) ||
                    master.AiComponents == null) continue;
                foreach (var ai in master.AiComponents)
                {
                    if (!ai || !Alive(ai.body) || ai.currentEnemy == null) continue;
                    var current = ai.currentEnemy.characterBody;
                    // A monster already on a living decoy stays there. This also
                    // prevents two simultaneous casts stealing each other's AI.
                    if (Alive(current) && current.bodyIndex == DoubleTeam.Prefab.bodyIndex)
                    {
                        // Native target acquisition can also find a decoy before
                        // our first scan. Release that target when it expires.
                        if (!prior.ContainsKey(ai) && Array.IndexOf(copies, current) >= 0) prior.Add(ai, null);
                        continue;
                    }
                    var position = ai.body.transform.position;
                    if (!prior.ContainsKey(ai))
                    {
                        if (current != owner && (position - owner.transform.position).sqrMagnitude >
                            TauntRadius * TauntRadius) continue;
                        prior.Add(ai, current);
                    }
                    Target(ai, Closest(position));
                }
            }
        }

        private void Finish()
        {
            if (remaining <= 0f) return;
            remaining = 0;
            if (NetworkServer.active)
            {
                if (owner)
                {
                    owner.RemoveBuff(SurvivorPack.DoubleBuff);
                    owner.RemoveBuff(DLC3Content.Buffs.Untargetable);
                }
                foreach (var pair in prior)
                {
                    var ai = pair.Key;
                    if (!ai || !Alive(ai.body) || ai.currentEnemy == null) continue;
                    var current = ai.currentEnemy.characterBody;
                    if (Alive(current) && Array.IndexOf(copies, current) < 0) continue;
                    var original = pair.Value;
                    Target(ai, Alive(original) && original.GetVisibilityLevel(ai.body) == VisibilityLevel.Visible
                        ? original : null);
                }
                foreach (var echo in copies) Despawn(echo);
            }
            prior.Clear();
            Array.Clear(copies, 0, copies.Length);
        }
    }
}
