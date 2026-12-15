using System.Collections.Generic;
using EntityStates;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    public abstract class StormSkill : BaseState
    {
        protected DrakeRig rig;
        protected float duration;
        protected abstract string Move { get; }
        protected abstract float Seconds { get; }
        protected Vector3 Muzzle => rig && rig.mouth ? rig.mouth.position : characterBody.aimOrigin;

        public override void OnEnter()
        {
            base.OnEnter();
            duration = Seconds;
            rig = FlightMain.RigOf(characterBody);
            if (rig) rig.Cast(Move, duration);
            if (Move != "Agility") StartAimMode(duration + .2f, false);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            Tick();
            if (isAuthority && fixedAge >= duration) outer.SetNextStateToMain();
        }

        protected virtual void Tick() { }
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Pain;

        protected static DamageTypeCombo HitType(DamageSource source, DamageType tag = DamageType.Generic)
        {
            DamageTypeCombo damage = tag;
            damage.damageSource = source;
            return damage;
        }

        protected bool IsEnemy(CharacterBody other)
        {
            if (!other || other == characterBody || !other.teamComponent || !other.healthComponent ||
                !other.healthComponent.alive) return false;
            var team = other.teamComponent.teamIndex;
            return team > TeamIndex.Neutral && team != GetTeam() && TeamMask.GetEnemyTeams(GetTeam()).HasTeam(team);
        }

        protected static float VisibleDistance(Ray ray, float distance)
        {
            return Physics.Raycast(ray, out var hit, distance, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0, hit.distance - .04f) : distance;
        }

        protected void Blast(Vector3 center, float radius, float coefficient, DamageTypeCombo type, float force)
        {
            if (!isAuthority) return;
            new BlastAttack {
                attacker = gameObject, inflictor = gameObject, position = center,
                teamIndex = GetTeam(), radius = radius, baseDamage = coefficient * damageStat,
                baseForce = force, damageType = type, crit = RollCrit(), procCoefficient = 1f,
                falloffModel = BlastAttack.FalloffModel.None, losType = BlastAttack.LoSType.NearestHit,
                attackerFiltering = AttackerFiltering.NeverHitSelf
            }.Fire();
        }
    }

    public sealed class DragonClaw : StormSkill
    {
        protected override string Move => "Claw";
        protected override float Seconds => Balance.SwingTime(attackSpeedStat);
        private bool hit;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
        protected override void Tick()
        {
            if (hit || fixedAge < duration * .33f) return;
            hit = true;
            var aim = GetAimRay();
            var ray = new Ray(characterBody.corePosition, aim.direction);
            var center = ray.GetPoint(VisibleDistance(ray, 2.05f));
            StormFX.Claw(ray.origin, ray.direction, rig ? rig.ClawSide : 1);
            Util.PlaySound("Play_merc_sword_swing", gameObject);
            Blast(center, 2.05f, Balance.Claw, HitType(DamageSource.Primary), 100f);
        }
    }

    public sealed class ThunderPunch : StormSkill
    {
        protected override string Move => "Punch";
        protected override float Seconds => Balance.PunchTime;
        private Vector3 start, direction;
        private bool struck;
        private float speed;

        public override void OnEnter()
        {
            base.OnEnter();
            direction = GetAimRay().direction.normalized;
            start = characterBody.corePosition;
            speed = Balance.DashSpeed(characterBody.moveSpeed);
            if (isAuthority && characterMotor && direction.y > .1f) characterMotor.Motor.ForceUnground();
            Util.PlaySound("Play_loader_m2_launch", gameObject);
        }

        private float EnemyDistance(Vector3 origin, float step)
        {
            // Sweep the next step. For large speed bonuses, shorten that step to approach
            // the nearest point of contact instead of hitting early or skipping the victim.
            float first = Balance.PunchReach + step;
            foreach (var b in CharacterBody.readOnlyInstancesList)
            {
                if (!IsEnemy(b)) continue;
                var v = b.corePosition - origin;
                float r = 1.25f + b.radius;
                float projection = Vector3.Dot(v, direction);
                if (projection > first + r) continue;
                float near = Balance.ContactDistance(projection, v.sqrMagnitude - projection * projection, r);
                if (near >= first) continue;
                if (!Physics.Linecast(origin, b.corePosition, LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                    first = near;
            }
            return first;
        }

        protected override void Tick()
        {
            if (struck) return;
            var here = characterBody.corePosition;
            var ray = new Ray(here, direction);
            if (fixedAge < .31f)
            {
                float step = speed * Time.fixedDeltaTime;
                float clearance = Mathf.Max(.45f, characterBody.radius);
                float wall = VisibleDistance(ray, step + clearance);
                float travel = Balance.PunchStep(step, clearance, wall, EnemyDistance(here, step));
                if (travel > 0f)
                {
                    if (isAuthority && characterMotor) characterMotor.velocity = direction * (travel / Time.fixedDeltaTime);
                    return;
                }
            }
            struck = true;
            Brake();
            var center = ray.GetPoint(VisibleDistance(ray, 1.1f));
            if (rig) rig.PunchContact();
            StormFX.Punch(start, center);
            StormFX.Impact(center, 3.5f);
            Util.PlaySound("Play_loader_m2_impact", gameObject);
            Blast(center, 3.5f, Balance.Punch, HitType(DamageSource.Secondary, DamageType.Stun1s), 500f);
        }

        private void Brake()
        {
            if (isAuthority && characterMotor)
                characterMotor.velocity = Vector3.ClampMagnitude(characterMotor.velocity, characterBody.moveSpeed);
        }

        public override void OnExit()
        {
            if (!struck) Brake();
            base.OnExit();
        }
    }

    public class HyperBeam : StormSkill
    {
        protected virtual DamageSource SlotSource => DamageSource.Special;
        protected override string Move => "Beam";
        internal virtual float Sustain => Balance.BeamSustain;
        internal virtual int Count => Balance.BeamPulses;
        protected virtual float Windup => Balance.BeamCharge;
        protected override float Seconds => Windup / Mathf.Clamp(attackSpeedStat, .6f, 2.5f) + Sustain;
        internal float Interval => Sustain / Count;
        internal bool Charging { get; private set; }
        internal Transform Emitter => rig && rig.mouth ? rig.mouth :
            characterBody ? characterBody.aimOriginTransform ?? characterBody.transform : null;
        private HyperBeamLaser laser;
        private float charge;
        private int pulses;

        public override void OnEnter()
        {
            base.OnEnter();
            charge = duration - Sustain;
            Charging = true;
            StormFX.Charge(this, charge);
            Util.PlaySound("Play_golem_laser_charge", gameObject);
        }

        // Converge on the crosshair from the animated mouth. Check both parts
        // of the path so leaning through cover cannot shoot through that cover.
        internal float Trace(out Ray ray)
        {
            var aim = GetAimRay();
            var mouth = Muzzle;
            var toMouth = mouth - aim.origin;
            var toTarget = aim.GetPoint(VisibleDistance(aim, 300f)) - mouth;
            ray = new Ray(mouth, toTarget);
            if (Vector3.Dot(aim.direction, toTarget) <= 0f) return 0f;
            float offset = toMouth.magnitude;
            if (offset > .01f && VisibleDistance(new Ray(aim.origin, toMouth), offset) < offset) return 0f;
            return VisibleDistance(ray, Mathf.Min(300f, toTarget.magnitude));
        }

        protected override void Tick()
        {
            if (fixedAge < charge) return;
            if (Charging)
            {
                Charging = false;
                laser = HyperBeamLaser.Begin(this);
                Util.PlaySound("Play_golem_laser_fire", gameObject);
            }
            if (!isAuthority) return;
            // Centre hits within their intervals. Consume blocked pulses too,
            // so moving out from behind cover never releases stored damage.
            while (pulses < Count && fixedAge >= charge + (pulses + .5f) * Interval)
            {
                pulses++;
                float range = Trace(out var ray);
                if (range <= .01f) continue;
                new BulletAttack {
                    owner = gameObject, weapon = gameObject, origin = ray.origin, aimVector = ray.direction,
                    bulletCount = 1u, minSpread = 0, maxSpread = 0, radius = 1.15f, maxDistance = range,
                    hitMask = LayerIndex.entityPrecise.mask | LayerIndex.world.mask,
                    stopperMask = LayerIndex.world.mask, smartCollision = true,
                    damage = damageStat * (Balance.Beam / Balance.BeamPulses), damageType = HitType(SlotSource),
                    procCoefficient = 1f / Count, force = 1200f / Count, isCrit = RollCrit(),
                    falloffModel = BulletAttack.FalloffModel.None
                }.Fire();
            }
        }

        public override void OnExit()
        {
            Charging = false;
            if (laser) laser.Stop();
            if (rig) rig.EndBeam();
            base.OnExit();
        }
    }

    public class DracoMeteor : StormSkill
    {
        protected virtual DamageSource SlotSource => DamageSource.Special;
        protected override string Move => "Meteor";
        protected override float Seconds => Balance.MeteorTime;
        private bool launched, marked, impacted;
        private bool serpent;
        private RayAudio sound;
        private Vector3 burst;
        private readonly List<CharacterBody> targets = new List<CharacterBody>();
        public override void OnEnter()
        {
            base.OnEnter();
            serpent = characterBody && characterBody.GetComponent<MegaPower>();
            if (serpent) sound = RayAudio.Play(RayAudio.Cue.Meteor,characterBody);
            if (serpent && rig && rig.mouth) StormFX.MeteorCharge(rig.mouth);
        }

        protected override void Tick()
        {
            if (!launched && fixedAge >= Balance.MeteorLaunch)
            {
                launched = true;
                if (serpent)
                {
                    var from = Muzzle;
                    burst = from + Vector3.up*24 + Vector3.ProjectOnPlane(GetAimRay().direction,Vector3.up)*9;
                    StormFX.MeteorFlare(from,burst);
                }
                else StormFX.Launch(Muzzle);
                if (sound == null) Util.PlaySound("Play_mage_R_start", gameObject);
            }
            if (!marked && fixedAge >= Balance.MarkTime)
            {
                marked = true;
                // Snapshot once, with neither distance nor line-of-sight restrictions.
                // No per-hurtbox duplication and no collateral damage to nearby allies.
                foreach (var enemy in CharacterBody.readOnlyInstancesList)
                {
                    if (!IsEnemy(enemy)) continue;
                    targets.Add(enemy);
                }
                // With large crowds, keep the limited effect budget near the player.
                Vector3 origin = characterBody.corePosition;
                targets.Sort((a,b) => (a.corePosition - origin).sqrMagnitude.CompareTo((b.corePosition - origin).sqrMagnitude));
                foreach (var target in targets) StormFX.Meteor(target,serpent ? burst : (Vector3?)null);
            }
            if (impacted || fixedAge < Balance.MarkTime + Balance.MeteorDescent) return;
            impacted = true;
            if (sound == null) Util.PlaySound("Play_golem_laser_fire", gameObject);
            if (!NetworkServer.active) return;
            foreach (var target in targets)
            {
                if (!IsEnemy(target)) continue;
                var victim = target.gameObject;
                var hit = new DamageInfo {
                    attacker = gameObject, inflictor = gameObject, damage = damageStat * Balance.Meteor,
                    position = target.corePosition, force = Vector3.down * 500f, crit = RollCrit(),
                    procCoefficient = .45f, damageType = HitType(SlotSource)
                };
                target.healthComponent.TakeDamage(hit);
                if (!hit.rejected && GlobalEventManager.instance)
                {
                    GlobalEventManager.instance.OnHitEnemy(hit, victim);
                    GlobalEventManager.instance.OnHitAll(hit, victim);
                }
            }
        }

        public override void OnExit()
        {
            sound?.Stop();
            base.OnExit();
        }
    }

    public sealed class PrimaryMeteor : DracoMeteor
    {
        protected override DamageSource SlotSource => DamageSource.Primary;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
    }

    public sealed class SecondaryBeam : HyperBeam
    {
        protected override DamageSource SlotSource => DamageSource.Secondary;
    }

    public sealed class DragonPulse : HyperBeam
    {
        protected override DamageSource SlotSource => DamageSource.Secondary;
        internal override float Sustain => Balance.PulseTime;
        internal override int Count => Balance.PulseHits;
        protected override float Windup => Balance.PulseCharge;
    }
}
