using EntityStates;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    internal static class NinjaMelee
    {
        // A single native blast per swing handles multiple hurtboxes on
        // large monsters and provides normal team, item and line-of-sight rules.
        internal static void Contact(CharacterBody owner,Vector3 center,Vector3 direction,
            bool aerial,float damage,DamageTypeCombo type,bool crit)
        {
            StormFX.Slice(center,direction,aerial);
            Util.PlaySound("Play_merc_sword_swing",owner.gameObject);
            if (!NetworkServer.active || !owner.teamComponent) return;
            new BlastAttack {
                attacker=owner.gameObject, inflictor=owner.gameObject, teamIndex=owner.teamComponent.teamIndex,
                position=center, radius=aerial ? 3.25f : 2.5f, baseDamage=damage, crit=crit,
                baseForce=aerial ? 640f : 190f, damageType=type, procCoefficient=1f,
                falloffModel=BlastAttack.FalloffModel.None, losType=BlastAttack.LoSType.NearestHit,
                attackerFiltering=AttackerFiltering.NeverHitSelf
            }.Fire();
        }
    }

    public sealed class Cut : StormSkill
    {
        protected override string Move => "Cut";
        protected override float Seconds => .38f/Mathf.Clamp(attackSpeedStat,.5f,4f);
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.PrioritySkill;
        private bool struck;

        protected override void Tick()
        {
            if (struck || fixedAge < duration*(.16f/.38f)) return;
            struck=true;
            var ray=new Ray(characterBody.corePosition,GetAimRay().direction);
            var center=ray.GetPoint(VisibleDistance(ray,2.15f));
            NinjaMelee.Contact(characterBody,center,ray.direction,false,3.8f*damageStat,
                HitType(DamageSource.Secondary),NetworkServer.active && RollCrit());
        }
    }

    public sealed class AerialAce : StormSkill
    {
        protected override string Move => "AerialAce";
        protected override float Seconds => .50f;
        private const float Range=20f, Start=.10f, End=.35f;
        private Vector3 start, simulated, direction;
        private CharacterBody target;
        private bool launched, struck, received;
        private float remaining;

        public override void OnEnter()
        {
            base.OnEnter();
            if (received) return;
            var aim=GetAimRay();
            direction=aim.direction;
            target=Select(aim);
        }

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(target ? target.gameObject : null);
            writer.Write(direction);
        }
        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            var obj=reader.ReadGameObject();
            target=obj ? obj.GetComponent<CharacterBody>() : null;
            direction=reader.ReadVector3().normalized;
            received=direction.sqrMagnitude>.99f;
        }

        private bool Visible(CharacterBody enemy,Vector3 from) =>
            IsEnemy(enemy) && !enemy.isPlayerControlled &&
            !Physics.Linecast(from,enemy.corePosition,LayerIndex.world.mask,QueryTriggerInteraction.Ignore);

        private CharacterBody Select(Ray aim)
        {
            CharacterBody best=null;
            float score=float.PositiveInfinity;
            var here=characterBody.corePosition;
            foreach (var enemy in CharacterBody.readOnlyInstancesList)
            {
                if (!IsEnemy(enemy)) continue;
                float distance=Vector3.Distance(enemy.corePosition,here);
                float radius=Mathf.Clamp(enemy.radius,.3f,3f);
                if (distance>Range+radius+1f) continue;
                var delta=enemy.corePosition-aim.origin;
                float ahead=Vector3.Dot(delta,aim.direction);
                if (ahead<=0) continue;
                // Prefer an actual intersection with the reticle. Allow a
                // narrow cone just beyond the silhouette for small flyers.
                float side=(delta-aim.direction*ahead).magnitude;
                float miss=Mathf.Max(0,side-radius)/Mathf.Max(1,ahead);
                float rank=miss+.0009f*distance;
                if (miss>.19f || rank>=score || !Visible(enemy,here)) continue;
                best=enemy;
                score=rank;
            }
            return best;
        }

        protected override void Tick()
        {
            if (struck || fixedAge<Start) return;
            if (!launched)
            {
                launched=true;
                start=simulated=characterBody.corePosition;
                remaining=Range;
                Util.PlaySound("Play_huntress_shift_start",gameObject);
            }

            // The owning motor moves. The server and spectators sweep the
            // same path without waiting for remote body snapshots to catch up.
            var here=isAuthority ? characterBody.corePosition : simulated;
            if (target && !Visible(target,here)) target=null;
            float gap=remaining;
            if (target)
            {
                var delta=target.corePosition-here;
                if (delta.sqrMagnitude>.001f) direction=delta.normalized;
                gap=Mathf.Min(gap,delta.magnitude-target.radius-1f);
            }
            float dt=Time.fixedDeltaTime;
            // Use the remaining interval to keep the 20 m reach independent
            // of whether a fixed tick coincided exactly with the launch.
            float step=fixedAge>=End ? 0 : Mathf.Min(gap,remaining*Mathf.Clamp01(dt/(End-fixedAge)));
            float clearance=Mathf.Max(.42f,characterBody.radius);
            if (step>.001f && Physics.SphereCast(here,clearance,direction,out var wall,step+.08f,
                LayerIndex.world.mask,QueryTriggerInteraction.Ignore))
                step=Mathf.Max(0,wall.distance-.08f);
            if (step>.001f)
            {
                remaining-=step;
                simulated=here+direction*step;
                if (isAuthority && characterMotor)
                {
                    if (direction.y>.05f) characterMotor.Motor.ForceUnground();
                    characterMotor.moveDirection=Vector3.zero;
                    characterMotor.velocity=direction*(step/dt);
                }
                return;
            }
            struck=true;
            Brake();
            var ray=new Ray(here,direction);
            float reach=VisibleDistance(ray,1.45f);
            if (isAuthority && characterMotor && reach<1.45f)
                characterMotor.velocity=Vector3.zero;
            var center=ray.GetPoint(reach);
            StormFX.Slipstream(start,center);
            NinjaMelee.Contact(characterBody,center,direction,true,6f*damageStat,
                HitType(DamageSource.Secondary),NetworkServer.active && RollCrit());
        }

        private void Brake()
        {
            if (isAuthority && characterMotor)
                characterMotor.velocity=Vector3.ClampMagnitude(characterMotor.velocity,characterBody.moveSpeed);
        }

        public override void OnExit()
        {
            if (launched && !struck) Brake();
            base.OnExit();
        }
    }
}
