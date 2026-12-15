using System;
using EntityStates;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    public sealed class Agility : StormSkill
    {
        protected override string Move => "Agility";
        protected override float Seconds => Balance.AgilityBurst + .06f;
        private Vector3 direction, previous;
        private float distance, progress, wake;
        private bool stopped, boosted;

        internal static Vector3 Heading(Vector3 move, Vector3 aim, bool ground, Vector3 facing)
        {
            // A tapped Shift follows the camera. A held strafe or backpedal
            // takes priority. In flight, project forward input onto the aim.
            var flat = Vector3.ProjectOnPlane(aim,Vector3.up).normalized;
            if (flat.sqrMagnitude < .01f) flat = Vector3.ProjectOnPlane(facing,Vector3.up).normalized;
            if (flat.sqrMagnitude < .01f) flat = Vector3.forward;
            if (move.sqrMagnitude < .01f) return ground || aim.sqrMagnitude < .01f ? flat : aim.normalized;
            if (ground)
            {
                var horizontal = Vector3.ProjectOnPlane(move,Vector3.up);
                return horizontal.sqrMagnitude < .01f ? flat : horizontal.normalized;
            }
            if (Mathf.Abs(move.y) > .01f) return move.normalized;
            return (move + (aim-flat)*Vector3.Dot(move,flat)).normalized;
        }

        public override void OnEnter()
        {
            base.OnEnter();
            direction = Heading(inputBank ? inputBank.moveVector : Vector3.zero, GetAimRay().direction,
                characterMotor && characterMotor.isGrounded, characterBody.transform.forward);
            distance = characterBody.moveSpeed > 0 ? Balance.AgilityDistance(characterBody.moveSpeed) : 0;
            previous = characterBody.corePosition;
            StormFX.Gust(previous);
            Util.PlaySound("Play_huntress_shift_start", gameObject);
        }

        protected override void Tick()
        {
            var here = characterBody.corePosition;
            if (isAuthority && characterMotor && !stopped && progress < 1f)
            {
                // Add a bounded displacement on top of normal locomotion. The
                // motor still handles slopes, gravity, sliding and collisions.
                float next = Balance.AgilityProgress(fixedAge);
                float step = distance * (next-progress);
                progress = next;
                if (step > 0 && Physics.SphereCast(here, Mathf.Max(.35f,characterBody.radius*.93f),
                    direction, out var wall, step+.08f, LayerIndex.world.mask, QueryTriggerInteraction.Ignore))
                {
                    step = Mathf.Clamp(wall.distance-.08f,0,step);
                    stopped = true;
                }
                if (step > 0 && characterBody.moveSpeed > 0) characterMotor.AddDisplacement(direction*step);
            }

            if (fixedAge >= wake && (here-previous).sqrMagnitude > .45f)
            {
                StormFX.Slipstream(previous,here,true);
                previous = here;
                wake = fixedAge+.055f;
            }
            if (!boosted && fixedAge >= Balance.AgilityBurst)
            {
                boosted = true;
                if (NetworkServer.active) characterBody.AddTimedBuff(SurvivorPack.AgilityBuff, Balance.AgilityTime);
                StormFX.Gust(here);
            }
        }
    }

    // The motor looks up moveSpeed each tick on the ground and in flight.
    // Scale the final value so sprinting and items keep their effects.
    public sealed class AgilityPower : MonoBehaviour
    {
        private static readonly Action<CharacterBody,float> Speed = (Action<CharacterBody,float>)
            Delegate.CreateDelegate(typeof(Action<CharacterBody,float>),
                typeof(CharacterBody).GetProperty("moveSpeed").GetSetMethod(true));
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
            float factor = body.HasBuff(SurvivorPack.AgilityBuff) ? Balance.AgilityMultiplier : 1f;
            if (body.isSprinting && body.HasBuff(SurvivorPack.FlightIcon)) factor *= 1.12f;
            if (factor != 1f) Speed(body,body.moveSpeed*factor);
        }
    }
}
