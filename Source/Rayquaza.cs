using System;
using System.Collections.Generic;
using EntityStates;
using RoR2;
using RoR2.Skills;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    public sealed class EvolveSkillDef : SkillDef
    {
        private static bool CanEvolve(GenericSkill skill) =>
            skill && skill.characterBody && !skill.characterBody.HasBuff(SurvivorPack.MegaBuff);
        public override bool IsReady(GenericSkill skill) => CanEvolve(skill) && base.IsReady(skill);
        public override bool CanExecute(GenericSkill skill) => CanEvolve(skill) && base.CanExecute(skill);
    }

    // The replicated buff is the source of truth, including for clients joining mid-stage.
    public sealed class MegaPower : MonoBehaviour
    {
        private static readonly Action<CharacterBody, float> SetDamage =
            (Action<CharacterBody, float>)Delegate.CreateDelegate(typeof(Action<CharacterBody, float>),
                typeof(CharacterBody).GetProperty("damage").GetSetMethod(true));
        private CharacterBody body;
        private void OnEnable()
        {
            body = GetComponent<CharacterBody>();
            body.onRecalculateStats += Apply;
            if (RayMixer.Instance) RayMixer.Instance.Register(body);
        }
        private void OnDisable()
        {
            if (RayMixer.Instance) RayMixer.Instance.Unregister(body);
            if (body) body.onRecalculateStats -= Apply;
        }
        private static void Apply(CharacterBody owner)
        {
            // Each callback starts from freshly computed level, item and buff stats.
            if (owner.HasBuff(SurvivorPack.MegaBuff))
                SetDamage(owner, Balance.MegaDamage(owner.damage));
        }
    }

    // OnLanded dispatches this event on the movement owner before passing
    // the same impact to the local server or CmdReportHitGround. Subscribe
    // at launch so equipped landing effects see the original impact first.
    public sealed class AscentLanding : MonoBehaviour
    {
        internal bool InSequence { get; set; }
        private CharacterMotor motor;
        private CharacterBody owner;
        private int jumps;
        private bool released;
        private float hovering;

        internal void Begin(CharacterBody body, CharacterMotor source)
        {
            Cancel();
            owner = body;
            motor = source;
            jumps = motor.jumpCount;
            released = false;
            hovering = 0;
            motor.onHitGroundAuthority += Land;
        }

        internal void Cancel()
        {
            if (motor) motor.onHitGroundAuthority -= Land;
            motor = null;
            owner = null;
        }

        private void OnDisable()
        {
            InSequence = false;
            Cancel();
        }

        internal void Finish(bool completed)
        {
            if (!completed) Cancel();
            else released = true;
        }

        private void FixedUpdate()
        {
            if (!motor) return;
            // The skill zeros velocity on exit. Allow gravity to resume, but
            // never carry protection into a new jump or a later flight.
            hovering = released && motor.velocity.y >= -.05f ? hovering + Time.fixedDeltaTime : 0;
            if (!owner || !owner.healthComponent || !owner.healthComponent.alive ||
                !motor.hasEffectiveAuthority || motor.isGrounded || motor.jumpCount > jumps ||
                (released && motor.velocity.y > .05f) || hovering >= .12f)
                Cancel();
        }

        private void Land(ref CharacterMotor.HitGroundInfo impact)
        {
            var body = owner;
            Cancel();
            var events = GlobalEventManager.instance;
            if (!body || !events || impact.velocity.y >= 0 ||
                events.CalculateImpactOverspeed(-impact.velocity.y, body) <= 0 ||
                events.IsImmuneToFallDamage(body) ||
                (body.inventory && body.inventory.GetItemCountEffective(RoR2Content.Items.FallBoots) > 0))
                return;
            // Only the vertical component of this landing report drives fall
            // damage. Leave the actual motor, body flags and buffs untouched.
            impact.velocity.y = 0;
        }
    }

    public sealed class AscentSkillDef : SkillDef
    {
        internal static bool Enemy(CharacterBody owner, CharacterBody other)
        {
            if (!owner || !owner.teamComponent || !other || other == owner || other.isPlayerControlled ||
                !other.healthComponent || !other.healthComponent.alive || !other.teamComponent) return false;
            var from = owner.teamComponent.teamIndex;
            var to = other.teamComponent.teamIndex;
            return to > TeamIndex.Neutral && to != from && TeamMask.GetUnprotectedTeams(from).HasTeam(to);
        }

        internal static bool Clear(Vector3 a, Vector3 b) =>
            !Physics.Linecast(a,b,LayerIndex.world.mask,QueryTriggerInteraction.Ignore);

        internal static Vector3 Focus(CharacterBody target) =>
            target.mainHurtBox ? target.mainHurtBox.transform.position : target.corePosition;

        internal static bool InRange(CharacterBody owner, CharacterBody target) =>
            (Focus(target)-owner.corePosition).sqrMagnitude <= Balance.AscentRange*Balance.AscentRange;

        internal static CharacterBody Select(CharacterBody owner)
        {
            if (!owner || !owner.inputBank || owner.moveSpeed <= 0) return null;
            // A close flyer can sit on the reticle while the ray from
            // Rayquaza's body passes below it. Use the local camera ray
            // when available and keep range and cover in world space.
            var aim = CameraRigController.ModifyAimRayIfApplicable(
                owner.inputBank.GetAimRay(),owner.gameObject,out _);
            var here = owner.corePosition;
            CharacterBody best = null;
            float bestMiss = float.PositiveInfinity, bestDistance = float.PositiveInfinity;
            foreach (var other in CharacterBody.readOnlyInstancesList)
            {
                if (!Enemy(owner,other) || !InRange(owner,other)) continue;
                var point = Focus(other);
                float distance = (point-here).sqrMagnitude;
                if (Vector3.Dot(point-here,aim.direction) < -Mathf.Min(3f,other.radius)) continue;
                var offset = point-aim.origin;
                float ahead = Vector3.Dot(aim.direction,offset);
                if (ahead <= 0) continue;
                float margin = (offset-aim.direction*ahead).magnitude-Mathf.Min(3,other.radius);
                float miss = Mathf.Max(0,margin)/Mathf.Max(1,ahead);
                if (miss > (other.isFlying ? .18f : .12f) || miss > bestMiss ||
                    (miss == bestMiss && distance >= bestDistance) || !Clear(here,point)) continue;
                bestMiss = miss;
                bestDistance = distance;
                best = other;
            }
            return best;
        }

        // CanExecute runs before stock is consumed. Capture the selection on
        // the individual state, never on the shared skill definition.
        public override bool CanExecute(GenericSkill slot) =>
            base.CanExecute(slot) && Select(slot.characterBody);

        protected override EntityState InstantiateNextState(GenericSkill slot)
        {
            var next = (DragonAscent)base.InstantiateNextState(slot);
            next.target = Select(slot.characterBody);
            return next;
        }
    }

    public sealed class DragonAscent : StormSkill
    {
        protected override string Move => "AscentCharge";
        protected override float Seconds => Balance.AscentLength;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
        internal bool Charging { get; private set; }
        internal CharacterBody target;
        private float start = -1;
        private Vector3 origin, focus, last, direction, incoming, passVector, pulloutArc;
        private static readonly Collider[] contacts = new Collider[64];
        private float crossedAt, launchHeight;
        private bool active, sparked, diving, crossed, detonated, lost, protectedDive, shield;
        private bool roaring;
        private AscentLanding landing;
        private AscentShot shot;
        private RayAudio sound, blastSound;
        private CharacterMotor driving;

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(target ? target.gameObject : null);
            writer.Write(start);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            var obj = reader.ReadGameObject();
            target = obj ? obj.GetComponent<CharacterBody>() : null;
            start = reader.ReadSingle();
        }

        public override void OnEnter()
        {
            base.OnEnter();
            origin = last = characterBody.corePosition;
            float now = Run.FixedTimeStamp.now.t;
            if (!(start >= 0 && start <= now)) start = now;
            age = fixedAge = Mathf.Clamp(now-start,0,duration);

            // Validate the transmitted selection against the server's world.
            // A late visual observer may already be over the battlefield.
            if (!AscentSkillDef.Enemy(characterBody,target) || fixedAge >= duration ||
                ((NetworkServer.active || isAuthority) && (characterBody.moveSpeed <= 0 ||
                 !AscentSkillDef.InRange(characterBody,target) ||
                 !AscentSkillDef.Clear(origin,AscentSkillDef.Focus(target)))))
            {
                duration = 0;
                return;
            }

            active = true;
            focus = AscentSkillDef.Focus(target);
            // Keep the crest on the same vertical rail as the camera. A flyer
            // descending during the charge must not drag us back down with it.
            launchHeight = Balance.AscentHeight + Mathf.Max(0,focus.y-origin.y);
            direction = Vector3.up;
            Charging = fixedAge < Balance.AscentCharge;
            if (NetworkServer.active)
            {
                characterBody.AddBuff(RoR2Content.Buffs.HiddenInvincibility);
                shield = true;
            }
            if (isAuthority && characterMotor)
            {
                driving = characterMotor;
                landing = characterBody.GetComponent<AscentLanding>();
                if (landing)
                {
                    landing.Cancel();
                    landing.InSequence = true;
                }
                var gravity = driving.gravityParameters;
                ++gravity.channeledAntiGravityGranterCount;
                driving.gravityParameters = gravity;
                driving.velocity = driving.moveDirection = Vector3.zero;
            }
            shot = AscentShot.Begin(characterBody,target,fixedAge);
            sound = RayAudio.Play(RayAudio.Cue.Ascent,characterBody,fixedAge);
            if (shot) shot.SetRig(rig);
            if (Charging)
            {
                StormFX.AscentCharge(this, origin, Vector3.up);
                if (sound == null) Util.PlaySound("Play_golem_laser_charge", gameObject);
            }
            if (rig) rig.AscentPose(direction,fixedAge);
        }

        // All horizontal travel belongs to the dive, even for distant locks.
        private Vector3 Crest(float t)
        {
            return origin + Vector3.up*(launchHeight*t*(.35f+.65f*t));
        }

        private float Clearance(Vector3 here, Vector3 axis, float distance)
        {
            float radius = Mathf.Max(.1f,characterBody.radius);
            var half = Vector3.up*Mathf.Max(0,characterBody.height*.5f-radius);
            // The motor still resolves the final movement. Sweep ahead as
            // well, because a single plunge tick can span several metres.
            if (Physics.CapsuleCast(here-half,here+half,radius,axis,out var hit,distance+.035f,
                LayerIndex.world.mask,QueryTriggerInteraction.Ignore))
                return Mathf.Clamp(hit.distance-.035f,0,distance);
            return distance;
        }

        private void MoveBy(Vector3 here, Vector3 step)
        {
            float distance = step.magnitude;
            if (distance <= .0001f) return;
            var axis = step/distance;
            distance = Clearance(here,axis,distance);
            if (distance <= .0001f) return;
            driving.velocity = axis*(distance/Time.fixedDeltaTime);
            if (diving && !protectedDive && landing && driving.velocity.y < 0 && !driving.isGrounded)
            {
                protectedDive = true;
                landing.Begin(characterBody, driving);
            }
        }

        // Keep diving through an airborne target. If a floor lies within
        // the runout, arc out above it using the space below the enemy.
        private Vector3 PassDirection(Vector3 point)
        {
            if (!Physics.Raycast(point,direction,out var ground,Balance.AscentRunout+1,LayerIndex.world.mask,
                QueryTriggerInteraction.Ignore) || ground.normal.y < .45f) return direction;
            var along = Vector3.ProjectOnPlane(direction,ground.normal);
            if (along.sqrMagnitude < .001f) along = Vector3.ProjectOnPlane(Vector3.forward,ground.normal);
            float room = Mathf.Max(0,-ground.distance*Vector3.Dot(direction,ground.normal)-characterBody.height*.5f);
            pulloutArc = -ground.normal*Mathf.Min(10,room*.65f);
            float lift = Mathf.Lerp(.22f,.06f,room*.2f);
            return (along.normalized + ground.normal*lift).normalized;
        }

        // Prefer the incoming line. If that would carry us into a wall or
        // another pack, bank once at contact instead of chasing a moving gap.
        private float OpenLane(Vector3 here, Vector3 axis)
        {
            float clear = Clearance(here,axis,Balance.AscentRunout);
            foreach (var other in CharacterBody.readOnlyInstancesList)
            {
                if (other == target || !AscentSkillDef.Enemy(characterBody,other)) continue;
                var delta = AscentSkillDef.Focus(other)-here;
                float along = Vector3.Dot(delta,axis);
                float margin = 4f + Mathf.Min(6,other.radius);
                if (along <= Balance.AscentRadius || along >= clear+margin) continue;
                if ((delta-axis*along).sqrMagnitude < margin*margin)
                    clear = Mathf.Min(clear,along-margin);
            }
            return clear;
        }

        private Vector3 ExitHeading(Vector3 here)
        {
            var best = direction;
            float room = OpenLane(here,best);
            if (room >= Balance.AscentRunout) return best;
            var side = Vector3.Cross(Vector3.up,direction);
            side = side.sqrMagnitude < .001f ? Vector3.right : side.normalized;
            var up = Vector3.Cross(direction,side);
            foreach (var bend in new[]{side*.8f,-side*.8f,up*.8f,side*2.4f,-side*2.4f})
            {
                var axis = (direction+bend).normalized;
                float space = OpenLane(here,axis);
                if (space >= Balance.AscentRunout) return axis;
                if (space > room+.5f) { best=axis; room=space; }
            }
            return best;
        }

        // A flyer's shell or wing can stop the motor outside its nominal
        // body radius. Sweep actual travel for the locked body's solid
        // collider and any hurtboxes belonging to the same health pool.
        private bool TouchedTarget(Vector3 here)
        {
            if (lost || fixedAge < Balance.AscentImpact-.08f) return false;
            float reach = Mathf.Clamp(Mathf.Max(characterBody.radius,characterBody.height*.5f)+.2f,.5f,3f);
            var body = target.gameObject;
            int count = Physics.OverlapCapsuleNonAlloc(last,here,reach,contacts,
                LayerIndex.entityPrecise.mask | (1 << body.layer),QueryTriggerInteraction.Collide);
            bool touched = false;
            for (int i=0;i<count;i++)
            {
                var collider = contacts[i];
                contacts[i] = null;
                if (touched || !collider) continue;
                if (collider.gameObject == body && !collider.isTrigger) { touched = true; continue; }
                var hurt = collider.GetComponent<HurtBox>();
                if (hurt && hurt.healthComponent == target.healthComponent &&
                    AscentSkillDef.Clear(here,hurt.transform.position)) touched = true;
            }
            return touched;
        }

        private void CheckCrossing(Vector3 here, Vector3 prior)
        {
            // Only allow for a small delay in remote motor snapshots. A
            // blocked dive must never hit someone walking past in recovery.
            if (fixedAge > Balance.AscentPass+(isAuthority ? 0 : .2f)) return;
            var delta = here-last;
            // Sweep both participants over the same tick. A strafe can
            // otherwise move the hurtbox clear just as the motor reaches it.
            if ((focus-prior).sqrMagnitude > 64f) prior = focus; // discontinuous snapshot
            var relative = delta-(focus-prior);
            float t = Mathf.Clamp01(Vector3.Dot(prior-last,relative)/Mathf.Max(.0001f,relative.sqrMagnitude));
            var closest = last+delta*t;
            var gap = Vector3.Lerp(prior,focus,t)-closest;
            float radius = target ? Mathf.Min(6,target.radius) : .5f;
            float contact = Mathf.Max(1.1f,characterBody.radius+.15f)+radius;
            if (gap.sqrMagnitude > contact*contact)
            {
                // Upright body capsules can touch from above, below or at
                // an angle while their centre points are still separated.
                float half = Mathf.Max(0,characterBody.height*.5f-characterBody.radius);
                if (target) half += Mathf.Max(0,target.height*.5f-radius);
                gap.y = Mathf.Max(0,Mathf.Abs(gap.y)-Mathf.Min(6,half));
                float skin = characterBody.radius+radius+.15f;
                if (gap.sqrMagnitude > skin*skin && !TouchedTarget(here)) return;
            }
            if (!AscentSkillDef.Clear(last,closest) || !AscentSkillDef.Clear(closest,focus) ||
                !AscentSkillDef.Clear(here,focus)) return;
            crossed = true;
            // Near zero separation the last centimetres of enemy movement
            // can point sideways or back. Follow the actual incoming vector.
            if (delta.sqrMagnitude > .001f) direction = delta.normalized;
            incoming = direction;
            crossedAt = fixedAge;
            direction = PassDirection(focus);
            // Freeze the departure independently of the moving blast centre.
            // Only the motor owner chooses a route. Peers see its snapshots.
            var exit = isAuthority && driving ? ExitHeading(here) : direction;
            passVector = focus+exit*Balance.AscentRunout-here;
            if (!lost && fixedAge < Balance.AscentBlast)
                StormFX.AscentMark(target,focus,Balance.AscentBlast-fixedAge);
        }

        private void Detonate()
        {
            detonated = true;
            Vector3 point = focus;
            blastSound = RayAudio.Play(RayAudio.Cue.Blast,characterBody,Mathf.Max(0f,fixedAge-Balance.AscentBlast));
            StormFX.AscentBurst(point);
            if (shot) shot.Impact(point);
            if (!NetworkServer.active || lost || !AscentSkillDef.Enemy(characterBody,target)) return;
            var victim = target.healthComponent;
            if (!Hit(victim,point,direction*1200f,Balance.Ascent,1f)) return;
            StormFX.AscentExplosion(point);
            var splashed = new HashSet<HealthComponent>();
            foreach (var collider in Physics.OverlapSphere(point,Balance.AscentRadius,
                LayerIndex.entityPrecise.mask,QueryTriggerInteraction.Collide))
            {
                var hurt = collider.GetComponent<HurtBox>();
                var other = hurt ? hurt.healthComponent : null;
                if (!other || other == victim || !AscentSkillDef.Enemy(characterBody,other.body) ||
                    splashed.Contains(other)) continue;
                var at = hurt.transform.position;
                if (!AscentSkillDef.Clear(point,at)) continue;
                splashed.Add(other);
                // Limit simultaneous particles in crowds, never the damage.
                if (Hit(other,at,(at-point).normalized*850f,Balance.AscentSplash,0f) && splashed.Count<=12)
                    StormFX.AscentExplosion(at,1.65f);
            }
        }

        private bool Hit(HealthComponent health, Vector3 point, Vector3 force, float coefficient, float proc)
        {
            var target = health.gameObject;
            var hit = new DamageInfo {
                attacker = gameObject, inflictor = gameObject, position = point,
                damage = damageStat * coefficient, crit = RollCrit(), force = force,
                procCoefficient = proc, damageType = HitType(DamageSource.Utility)
            };
            health.TakeDamage(hit);
            if (hit.rejected) return false;
            if (GlobalEventManager.instance)
            {
                GlobalEventManager.instance.OnHitEnemy(hit, target);
                GlobalEventManager.instance.OnHitAll(hit, target);
            }
            return true;
        }

        protected override void Tick()
        {
            if (!active || !characterBody || !healthComponent || !healthComponent.alive) return;
            Vector3 here = characterBody.corePosition;
            var prior = focus;
            bool steer = driving && isAuthority;
            if (steer) driving.velocity = driving.moveDirection = Vector3.zero;
            if (!detonated && !lost)
            {
                // Never retarget on a camera cut, death or teleport. Complete
                // the motion through the last known point without damaging it.
                lost = !AscentSkillDef.Enemy(characterBody,target);
                if (!lost)
                {
                    var next = AscentSkillDef.Focus(target);
                    lost = (next-origin).magnitude > Balance.AscentRange+45f;
                    if (!lost) focus = next;
                }
                if (shot) shot.Track(focus);
            }
            if (Charging && fixedAge >= Balance.AscentCharge)
            {
                Charging = false;
                if (steer) driving.Motor.ForceUnground();
                StormFX.Gust(here);
            }
            if (fixedAge < Balance.AscentApex) direction = Vector3.up;
            if (!sparked && fixedAge >= Balance.AscentApex-.16f && fixedAge < Balance.AscentReveal)
            {
                sparked = true;
                StormFX.SkySpark(characterBody,fixedAge);
            }
            if (fixedAge >= Balance.AscentApex && !crossed)
            {
                var to = focus-here;
                if (to.sqrMagnitude > .001f) direction = to.normalized;
            }
            if (!roaring && fixedAge >= Balance.AscentRoar && fixedAge < Balance.AscentPass)
            {
                roaring = true;
                StormFX.AscentSurge(characterBody,direction,fixedAge);
                if (sound == null && fixedAge < Balance.AscentDive) Util.PlaySound("Play_wWormRoar", gameObject);
            }
            if (!diving && fixedAge >= Balance.AscentDive)
            {
                diving = true;
                last = here;
                prior = focus;
                if (sound == null) Util.PlaySound("Play_loader_shift_release", gameObject);
            }

            if (diving && !crossed) CheckCrossing(here,prior);
            if (crossed && !detonated && fixedAge >= Balance.AscentBlast) Detonate();
            var heading = direction;
            if (crossed)
            {
                if (!steer && fixedAge>crossedAt && (here-last).sqrMagnitude>.08f) passVector = here-last;
                float turn = Mathf.SmoothStep(0,1,(fixedAge-crossedAt)/.10f);
                var tangent = steer ? passVector+pulloutArc*(4-8*Balance.AscentTravel(fixedAge,crossedAt)) : passVector;
                heading = Vector3.Lerp(incoming,tangent.normalized,turn).normalized;
            }
            if (rig) rig.AscentPose(heading,fixedAge);
            if (!Charging && (fixedAge < Balance.AscentApex-.04f || diving) &&
                (last-here).sqrMagnitude > .08f) StormFX.AscentTrail(last,here);
            last = here;
            if (!steer || Charging || fixedAge >= (crossed ? Balance.AscentCoast : Balance.AscentPass)) return;

            float dt = Time.fixedDeltaTime;
            if (!diving)
            {
                float t = Mathf.InverseLerp(Balance.AscentCharge,Balance.AscentApex,fixedAge+dt);
                MoveBy(here,Vector3.ClampMagnitude(Crest(t)-here,215f*dt));
            }
            else if (!crossed)
            {
                // Quadratic acceleration, re-evaluated against the live target
                // each step. Never overshoot the intended contact in one tick.
                float a = Mathf.InverseLerp(Balance.AscentDive,Balance.AscentImpact,fixedAge);
                float b = Mathf.InverseLerp(Balance.AscentDive,Balance.AscentImpact,fixedAge+dt);
                float portion = a >= 1 ? 1 : (b*b-a*a)/(1-a*a);
                MoveBy(here,Vector3.ClampMagnitude((focus-here)*portion,820f*dt));
            }
            else
            {
                // Ease out past the blast. Discard blocked travel each tick
                // so a gap opening later cannot cause a sudden jump.
                float a = Balance.AscentTravel(fixedAge,crossedAt);
                float b = Balance.AscentTravel(fixedAge+dt,crossedAt);
                var step = passVector*(b-a)+pulloutArc*(4*b*(1-b)-4*a*(1-a));
                MoveBy(here,Vector3.ClampMagnitude(step,220f*dt));
            }
        }

        public override void OnExit()
        {
            sound?.Stop();
            blastSound?.Stop();
            Charging = false;
            if (shot) shot.Close();
            if (rig) rig.EndAscent();
            if (shield && NetworkServer.active && characterBody)
                characterBody.RemoveBuff(RoR2Content.Buffs.HiddenInvincibility);
            if (landing)
            {
                landing.InSequence = false;
                landing.Finish(fixedAge >= duration);
            }
            if (driving)
            {
                var gravity = driving.gravityParameters;
                gravity.channeledAntiGravityGranterCount = Mathf.Max(0, gravity.channeledAntiGravityGranterCount-1);
                driving.gravityParameters = gravity;
                if (isAuthority) driving.velocity = Vector3.zero;
                driving = null;
            }
            active = shield = false;
            base.OnExit();
        }
    }
}
