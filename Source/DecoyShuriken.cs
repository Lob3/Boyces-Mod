using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    // The same body prefab arrives on every peer. Only the server binds a
    // caster and chooses targets. The networked Weapon machine sends the cast.
    public sealed class DecoyCombat : MonoBehaviour
    {
        internal CharacterBody Caster;
        private const float Range = 65f;
        private float next = .24f;
        private EntityStateMachine weapon;
        private CharacterBody echo;

        private void Start()
        {
            echo = GetComponent<CharacterBody>();
            weapon = EntityStateMachine.FindByCustomName(gameObject, "Weapon");
            StormFX.Impact(echo.footPosition, 1.15f);
        }

        private void FixedUpdate()
        {
            if (!NetworkServer.active || !Caster || !Caster.healthComponent.alive ||
                !echo || !echo.healthComponent.alive || !weapon) return;
            next -= Time.fixedDeltaTime;
            if (next > 0 || !weapon.IsInMainState() || weapon.HasPendingState()) return;
            var victim = FindTarget();
            next = victim ? 1f : .2f;
            if (victim) weapon.SetNextState(new DecoyShuriken {
                Caster = Caster, Victim = victim, Focus = victim.corePosition
            });
        }

        private CharacterBody FindTarget()
        {
            var from = echo.aimOrigin;
            var teams = TeamMask.GetEnemyTeams(echo.teamComponent.teamIndex);
            float best = Range * Range;
            CharacterBody result = null;
            var bodies = CharacterBody.readOnlyInstancesList;
            for (int i = 0; i < bodies.Count; ++i)
            {
                var target = bodies[i];
                if (!target || !target.teamComponent || target.teamComponent.teamIndex <= TeamIndex.Neutral ||
                    target.teamComponent.teamIndex == echo.teamComponent.teamIndex ||
                    !teams.HasTeam(target.teamComponent.teamIndex) || target.isPlayerControlled ||
                    !target.healthComponent || !target.healthComponent.alive) continue;
                float distance = (target.corePosition - from).sqrMagnitude;
                if (distance >= best || target.GetVisibilityLevel(echo) < VisibilityLevel.Revealed ||
                    Physics.Linecast(from, target.corePosition, LayerIndex.world.mask, QueryTriggerInteraction.Ignore)) continue;
                best = distance;
                result = target;
            }
            return result;
        }
    }

    public sealed class DecoyShuriken : StormSkill
    {
        protected override string Move => "WaterShuriken";
        protected override float Seconds => .30f;
        private const float Release = .12f;
        internal CharacterBody Caster, Victim;
        internal Vector3 Focus;
        private TorrentVolley volley;
        private TorrentVolley.Star held;

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(Victim ? Victim.gameObject : null);
            writer.Write(Focus);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            var obj = reader.ReadGameObject();
            Victim = obj ? obj.GetComponent<CharacterBody>() : null;
            Focus = reader.ReadVector3();
        }

        private Ray Aim()
        {
            if (Victim && Victim.healthComponent && Victim.healthComponent.alive) Focus = Victim.corePosition;
            var from = characterBody.aimOrigin;
            var direction = Focus - from;
            if (direction.sqrMagnitude < .0001f) direction = characterBody.transform.forward;
            if (isAuthority) inputBank.aimDirection = direction.normalized;
            return new Ray(from, direction);
        }

        public override void OnEnter()
        {
            base.OnEnter();
            volley = characterBody.GetComponent<TorrentVolley>();
            if (volley) held = volley.Gather(rig, Aim(), false, Release, Caster, .1f);
        }

        protected override void Tick()
        {
            if (!volley || held == null) return;
            var aim = Aim();
            held.direction = aim.direction;
            if (fixedAge < Release) return;

            // The server retains the caster reference. Replicas draw the
            // actual projectile but never roll crit or apply damage.
            if (!healthComponent.alive || (NetworkServer.active && (!Caster || !Caster.healthComponent.alive)))
                volley.Cancel(held);
            else
            {
                float damage = NetworkServer.active ? Caster.damage * WaterShuriken.PrimaryDamage * .1f : 0;
                volley.Throw(held, aim, damage, NetworkServer.active && Caster.RollCrit(), HitType(DamageSource.Primary));
            }
            held = null;
        }

        public override void OnExit()
        {
            if (volley && held != null) volley.Cancel(held);
            held = null;
            base.OnExit();
        }
    }
}
