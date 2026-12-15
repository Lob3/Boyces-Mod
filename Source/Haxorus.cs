using System;
using EntityStates;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    public sealed class DragonTail : StormSkill
    {
        protected override string Move => "Tail";
        protected override float Seconds => Balance.TailTime / Mathf.Clamp(attackSpeedStat,.5f,4f);
        private bool struck;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
        protected override void Tick()
        {
            if (struck || fixedAge < duration*.44f) return;
            struck = true;
            var center = characterBody.corePosition;
            StormFX.TailSweep(center, Balance.TailRadius, rig ? rig.ClawSide : 1);
            Util.PlaySound("Play_merc_sword_swing", gameObject);
            Blast(center, Balance.TailRadius, Balance.TailDamage, HitType(DamageSource.Primary), 680);
        }
    }

    public sealed class DragonDance : StormSkill
    {
        protected override string Move => "Dance";
        protected override float Seconds => .52f;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Any;
        public override void OnEnter()
        {
            base.OnEnter();
            if (NetworkServer.active)
                characterBody.AddTimedBuff(SurvivorPack.DanceBuff,Balance.DanceTime);
            Util.PlaySound("Play_huntress_shift_start",gameObject);
            StormFX.Dance(characterBody);
        }
    }

    // The host replicates a single nonstacking buff. Recalculation starts with
    // current equipment, level and sprint stats, so no saved baseline goes stale.
    public sealed class DancePower : MonoBehaviour
    {
        private static Action<CharacterBody,float> Setter(string name) =>
            (Action<CharacterBody,float>)Delegate.CreateDelegate(typeof(Action<CharacterBody,float>),
                typeof(CharacterBody).GetProperty(name).GetSetMethod(true));
        private static readonly Action<CharacterBody,float> Damage = Setter("damage"),
            Attack = Setter("attackSpeed"), Speed = Setter("moveSpeed");
        private CharacterBody owner;

        private void OnEnable()
        {
            owner = GetComponent<CharacterBody>();
            owner.onRecalculateStats += Apply;
        }
        private void OnDisable()
        {
            if (owner) owner.onRecalculateStats -= Apply;
        }
        private static void Apply(CharacterBody body)
        {
            if (!body.HasBuff(SurvivorPack.DanceBuff)) return;
            Damage(body,body.damage*2);
            Attack(body,body.attackSpeed*2);
            Speed(body,body.moveSpeed*2);
        }
    }

    public sealed class Outrage : StormSkill
    {
        protected override string Move => "Outrage";
        protected override float Seconds => Balance.RageTime;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
        private CharacterBody target;
        private CharacterMotor driving;
        private bool controlling;
        private float nextScan, slashClock, nextSound, nextWake;
        private int hand;

        public override void OnEnter()
        {
            base.OnEnter();
            if (isAuthority) driving = characterMotor;
            StormFX.Gust(characterBody.corePosition);
            Util.PlaySound("Play_huntress_shift_start",gameObject);
            slashClock = 1;
        }

        private bool Valid(CharacterBody candidate) =>
            IsEnemy(candidate) && !candidate.isPlayerControlled;

        private static bool Clear(Vector3 from, Vector3 to) =>
            !Physics.Linecast(from,to,LayerIndex.world.mask,QueryTriggerInteraction.Ignore);

        // A deliberate crosshair selection beats the previous lock. Keep it
        // through a pass until the player aims at another foe or loses sight.
        private CharacterBody Select(Vector3 here, Ray aim)
        {
            CharacterBody best = null;
            float top = float.NegativeInfinity;
            foreach (var candidate in CharacterBody.readOnlyInstancesList)
            {
                if (!Valid(candidate)) continue;
                var point = candidate.corePosition;
                var delta = point-here;
                float distance = delta.magnitude;
                if (distance > Balance.RageRange) continue;
                var offset = point - aim.origin;
                float ahead = Vector3.Dot(aim.direction,offset);
                float side = (offset-aim.direction*ahead).magnitude;
                float miss = Mathf.Max(0,side-Mathf.Min(candidate.radius,3f))/Mathf.Max(1,ahead);
                float score;
                if (ahead>0 && miss<=.105f) score = 300-400*miss-distance*.12f;
                else if (candidate==target) score = 200;
                else if (distance<=10) score = 100-distance;
                else if (ahead>0 && miss<=.38f) score = 80-80*miss-distance*.23f;
                else continue;
                if (score <= top || !Clear(here,point)) continue;
                best=candidate;
                top=score;
            }
            return best;
        }

        private void Approach(Vector3 here, Vector3 direction, float gap)
        {
            if (!driving) return;
            if (!controlling)
            {
                var gravity = driving.gravityParameters;
                ++gravity.channeledAntiGravityGranterCount;
                driving.gravityParameters=gravity;
                controlling=true;
            }
            float dt=Time.fixedDeltaTime;
            float step=Mathf.Clamp(gap,0,Balance.RageSpeed*dt);
            if (step>.001f && Physics.SphereCast(here,.4f,direction,out var hit,step+.12f,
                LayerIndex.world.mask,QueryTriggerInteraction.Ignore))
                step=Mathf.Max(0,hit.distance-.12f);
            if (step>.001f && direction.y>.12f) driving.Motor.ForceUnground();
            driving.moveDirection=Vector3.zero;
            driving.velocity=direction*(step/dt);
        }

        private void Release()
        {
            if (!controlling || !driving) return;
            controlling=false;
            var gravity=driving.gravityParameters;
            gravity.channeledAntiGravityGranterCount=Mathf.Max(0,gravity.channeledAntiGravityGranterCount-1);
            driving.gravityParameters=gravity;
            driving.velocity=Vector3.ClampMagnitude(driving.velocity,characterBody.moveSpeed);
        }

        protected override void Tick()
        {
            if (fixedAge>=duration) { Release(); return; }
            var here=characterBody.corePosition;
            var aim=GetAimRay();
            if (fixedAge>=nextScan || (target && !Valid(target)))
            {
                nextScan=fixedAge+.04f;
                target=Select(here,aim);
            }
            if (target && (!Valid(target) || !Clear(here,target.corePosition))) target=null;
            var delta = target ? target.corePosition-here : aim.direction;
            var dir = delta.sqrMagnitude>.0001f ? delta.normalized : aim.direction;
            float gap = target ? delta.magnitude-Mathf.Max(.5f,target.radius)-1.25f : 0;
            if (target)
            {
                Approach(here,dir,gap);
                if (gap>2 && fixedAge>=nextWake)
                {
                    nextWake=fixedAge+.065f;
                    StormFX.Rush(here,here+dir*Mathf.Min(6,gap));
                }
            }
            else Release();
            float rate=Mathf.Clamp(characterBody.attackSpeed,.5f,4f)/Balance.RageInterval;
            if (rig) rig.RageAim(dir,rate,gap>2);
            // The frenzy never banks missed slashes. Keep swinging even if the
            // player looks into empty space, and keep movement free without a lock.
            slashClock+=Time.fixedDeltaTime*rate;
            while (slashClock>=1)
            {
                slashClock-=1;
                hand=1-hand;
                StormFX.Rend(here,dir,hand==0 ? -1 : 1);
                if (fixedAge>=nextSound)
                {
                    nextSound=fixedAge+.13f;
                    Util.PlaySound("Play_merc_sword_swing",gameObject);
                }
                Blast(here+dir*.8f,3.15f,Balance.RageHit,HitType(DamageSource.Special),0);
            }
        }

        public override void OnExit()
        {
            Release();
            if (rig) rig.StopRage();
            base.OnExit();
        }
    }
}

