using System.Collections.Generic;
using EntityStates;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    // Both variants run on the replicated Weapon machine. A completed throw
    // lives on its owner, independently of the next skill or a change of form.
    public class WaterShuriken : StormSkill
    {
        internal const float PrimaryDamage = 1.8f;
        protected virtual bool Super => false;
        protected override string Move => Super ? "SuperWaterShuriken" : "WaterShuriken";
        protected override float Seconds => Super ? 1.5f : .30f/Mathf.Clamp(attackSpeedStat,.5f,4f);
        public override InterruptPriority GetMinimumInterruptPriority() =>
            Super ? InterruptPriority.Pain : InterruptPriority.PrioritySkill;

        private TorrentVolley volley;
        private TorrentVolley.Star charge;
        private float release;

        public override void OnEnter()
        {
            base.OnEnter();
            // Consume the throw once on each peer. A cast accepted on the
            // last second of Battle Bond can finish after the form expires.
            if (!characterBody || (Super && !GetComponent<BondPower>().TryThrow()))
            {
                duration = 0;
                return;
            }
            volley = characterBody.GetComponent<TorrentVolley>();
            if (!volley) return;
            release = Super ? StarLift.Release : .4f*duration;
            charge = volley.Gather(rig,GetAimRay(),Super,release);
            if (Super) Util.PlaySound("Play_mage_m2_iceSpear_charge",gameObject);
        }

        protected override void Tick()
        {
            if (!volley || charge == null) return;
            var aim = GetAimRay();
            charge.direction = aim.direction;
            if (fixedAge < release) return;
            if (characterBody && healthComponent && healthComponent.alive)
            {
                volley.Throw(charge,aim,damageStat*(Super ? 24f : PrimaryDamage),
                    NetworkServer.active && RollCrit(),HitType(Super ? DamageSource.Special : DamageSource.Primary));
                if (Super) Util.PlaySound("Play_mage_m2_iceSpear_shoot",gameObject);
                else Util.PlaySound("Play_huntress_m2_throw",gameObject);
            }
            else volley.Cancel(charge);
            charge = null;
        }

        public override void OnExit()
        {
            if (volley && charge != null) volley.Cancel(charge);
            charge = null;
            base.OnExit();
        }
    }

    public sealed class SuperWaterShuriken : WaterShuriken
    {
        protected override bool Super => true;
    }

    // Draw after DrakeRig has posed the hand. Collision still uses fixed
    // physics steps, with the native aim ray replicated from the crosshair.
    [DefaultExecutionOrder(330)]
    public sealed class TorrentVolley : MonoBehaviour
    {
        internal sealed class Star
        {
            internal DrakeRig rig;
            internal CharacterBody credit;
            internal Vector3 position, direction, handOffset;
            internal float created, chargeTime, distance, damage, proc;
            internal bool super, released, crit;
            internal DamageTypeCombo source;
            internal float splash = -1;
            internal float Range => super ? 150f : 110f;
            internal float Speed => super ? 90f : 108f;
            internal float Radius => super ? 1.65f : .44f;
            internal float Lifetime => super ? .78f : .24f;
        }

        private CharacterBody body;
        private readonly List<Star> stars = new List<Star>(8);
        private readonly Collider[] hits = new Collider[32];
        private TorrentFX fx;
        private NinjaTransfer pickup;

        private void Awake() => body = GetComponent<CharacterBody>();

        internal Star Gather(DrakeRig rig,Ray aim,bool super,float windup,
            CharacterBody credit=null,float proc=1f)
        {
            var star = new Star {
                rig=rig, created=Time.time, position=aim.origin, direction=aim.direction,
                chargeTime=windup, super=super, credit=credit, proc=proc
            };
            stars.Add(star);
            return star;
        }

        internal void Cancel(Star star)
        {
            if (star.super && !star.released) pickup?.Restore();
            stars.Remove(star);
        }

        private Vector3 Held(Star s)
        {
            Vector3 hand = s.rig ? s.rig.NinjaHand : body.aimOrigin;
            if (!s.super) return hand + s.direction*.18f;
            // Keep the growing disk up above the hand, clear of the reticle.
            hand.y = Mathf.Max(hand.y,body.corePosition.y+1.3f)+.88f;
            return hand;
        }

        internal void Throw(Star star,Ray aim,float damage,bool crit,DamageTypeCombo source)
        {
            star.position = aim.origin;
            star.direction = aim.direction;
            star.handOffset = Held(star)-aim.origin;
            if (star.super) pickup?.Release(Time.time);
            star.rig = null;
            star.damage = damage;
            star.crit = crit;
            star.source = source;
            star.released = true;
        }

        private bool Enemy(HurtBox box)
        {
            if (!box || !box.healthComponent || !box.healthComponent.alive || !body.teamComponent) return false;
            var other = box.healthComponent.body;
            if (!other || other==body || !other.teamComponent || other.isPlayerControlled) return false;
            TeamIndex team = other.teamComponent.teamIndex;
            return team > TeamIndex.Neutral && team != body.teamComponent.teamIndex &&
                TeamMask.GetEnemyTeams(body.teamComponent.teamIndex).HasTeam(team);
        }

        // Sweep the whole segment, including its starting point. A fast
        // throw can span a small flyer in a single physics tick. Sort by
        // distance along the flight line rather than physics query order.
        private HurtBox Contact(Star s,ref float step)
        {
            Vector3 start = s.position, end = start+s.direction*step;
            int mask = LayerIndex.entityPrecise.mask;
            int count = Physics.OverlapCapsuleNonAlloc(start,end,s.Radius,hits,mask,QueryTriggerInteraction.Collide);
            var candidates = hits;
            if (count == hits.Length)
            {
                candidates = Physics.OverlapCapsule(start,end,s.Radius,mask,QueryTriggerInteraction.Collide);
                count = candidates.Length;
            }
            HurtBox selected = null;
            for (int i=0;i<count;i++)
            {
                var collider = candidates[i];
                if (!collider) continue;
                var box = collider.GetComponent<HurtBox>();
                if (!Enemy(box)) continue;
                var p = collider.ClosestPoint(start);
                float along = Mathf.Max(0,Vector3.Dot(p-start,s.direction));
                if (along > step + s.Radius || (selected && along >= step)) continue;
                var center = start+s.direction*Mathf.Min(along,step);
                if (Physics.Linecast(center,p,LayerIndex.world.mask,QueryTriggerInteraction.Ignore)) continue;
                selected = box;
                step = Mathf.Min(along,step);
            }
            System.Array.Clear(hits,0,Mathf.Min(hits.Length,count));
            return selected;
        }

        private void FixedUpdate()
        {
            if (!body || stars.Count==0) return;
            float dt = Time.fixedDeltaTime;
            for (int i=stars.Count-1;i>=0;i--)
            {
                var s = stars[i];
                if (!s.released) continue;
                if (s.splash>=0)
                {
                    s.splash += dt;
                    if (s.splash>=s.Lifetime) stars.RemoveAt(i);
                    continue;
                }
                float remaining = s.Range-s.distance;
                float step = Mathf.Min(remaining,s.Speed*dt);
                bool wall = Physics.Raycast(s.position,s.direction,out var terrain,step,
                    LayerIndex.world.mask,QueryTriggerInteraction.Ignore);
                if (wall) step = Mathf.Max(0,terrain.distance-.05f);
                var target = Contact(s,ref step);
                s.position += s.direction*step;
                s.distance += step;
                if (!target && !wall && step < remaining) continue;

                // Resolve only once, even if on-hit events trigger a skill
                // reset or a second cast. A missed primary dissipates quietly.
                if (!s.super && !target && !wall) { stars.RemoveAt(i); continue; }
                s.splash = 0;
                if (s.super) Util.PlaySound("Play_mage_m2_iceSpear_impact",
                    target ? target.healthComponent.gameObject : gameObject);
                if (!NetworkServer.active) continue;
                if (s.super) Surge(s);
                else if (target) Strike(s,target);
            }
        }

        private void Strike(Star s,HurtBox target)
        {
            var health = target.healthComponent;
            var victim = health.gameObject;
            var hit = new DamageInfo {
                attacker=s.credit ? s.credit.gameObject : gameObject, inflictor=gameObject,
                damage=s.damage, crit=s.crit, position=s.position, damageType=s.source,
                procCoefficient=s.proc, force=s.direction*(100f*s.proc), inflictedHurtbox=target
            };
            hit.ModifyDamageInfo(target.damageModifier);
            health.TakeDamage(hit);
            if (hit.rejected || !GlobalEventManager.instance) return;
            GlobalEventManager.instance.OnHitEnemy(hit,victim);
            GlobalEventManager.instance.OnHitAll(hit,victim);
        }

        private void Surge(Star s)
        {
            if (!body.teamComponent) return;
            // One native blast handles all hurtboxes and line of sight. The
            // initial contact is part of this blast and has no extra hit.
            new BlastAttack {
                attacker=gameObject, inflictor=gameObject, teamIndex=body.teamComponent.teamIndex,
                position=s.position, radius=12f, baseDamage=s.damage, crit=s.crit, baseForce=1300f,
                damageType=s.source, procCoefficient=1f, falloffModel=BlastAttack.FalloffModel.None,
                losType=BlastAttack.LoSType.NearestHit, attackerFiltering=AttackerFiltering.NeverHitSelf
            }.Fire();
        }

        private void LateUpdate()
        {
            if (!body || Application.isBatchMode ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            pickup?.Recover(Time.time);
            if (stars.Count==0) return;
            if (fx==null) fx = new TorrentFX();
            fx.Clear();
            foreach (var s in stars)
            {
                float age = Mathf.Max(0,Time.time-s.created);
                float charge = s.released ? 1 : Mathf.Clamp01(age/s.chargeTime);
                float travel = s.distance;
                Vector3 center = s.position;
                if (!s.released)
                {
                    center=Held(s);
                    if (s.super)
                    {
                        if (pickup==null) pickup=new NinjaTransfer();
                        center=pickup.Lift(s.rig,age,s.direction,center);
                    }
                }
                else if (s.splash<0)
                {
                    // Interpolate only the visual. Collision and damage stay
                    // at the full authoritative physics position.
                    float back = Mathf.Max(0,Time.fixedDeltaTime-(Time.time-Time.fixedTime));
                    travel = Mathf.Max(0,travel-back*s.Speed);
                    center -= s.direction*(s.distance-travel);
                    center += s.handOffset*StarLift.HandWeight(travel,s.super);
                }
                fx.Draw(center,s.direction,s.super,age,charge,travel,s.splash,s.handOffset);
            }
            fx.Submit();
        }

        private void OnDisable()
        {
            pickup?.Restore();
            stars.Clear();
        }
        private void OnDestroy()
        {
            pickup?.Dispose();
            fx?.Dispose();
        }
    }
}
