using EntityStates;
using RoR2;
using UnityEngine;

namespace SkyTrio
{
    public sealed class FlightMain : GenericCharacterMain
    {
        private bool ownFlight;
        private DrakeRig rig;
        private AscentLanding ascent;

        public override void OnEnter()
        {
            base.OnEnter();
            rig = RigOf(characterBody);
            ascent = characterBody ? characterBody.GetComponent<AscentLanding>() : null;
        }

        internal static DrakeRig RigOf(CharacterBody body)
        {
            var root = body && body.modelLocator ? body.modelLocator.modelTransform : null;
            return root ? root.GetComponentInChildren<DrakeRig>(true) : null;
        }

        protected override bool CanExecuteSkill(GenericSkill skill)
        {
            if (ArceusSpirit.Down(characterBody) && skill != characterBody.skillLocator.special) return false;
            return base.CanExecuteSkill(skill);
        }

        // The base state gathers the remappable jump edge and invokes this exactly once
        // per simulation step on the movement authority, before handling skill inputs.
        public override void ProcessJump()
        {
            if (!characterMotor || (ascent && ascent.InSequence) || ArceusSpirit.Down(characterBody)) return;
            var decision = FlightRules.Resolve(characterMotor.isGrounded, ownFlight, jumpInputReceived);
            if (decision == AirAction.Jump)
            {
                SetFlight(false);
                base.ProcessJump();
                return;
            }
            if (decision == AirAction.None) return;
            jumpInputReceived = false;
            if (inputBank) inputBank.jump.hasPressBeenClaimed = true;
            SetFlight(decision == AirAction.Engage);
        }

        private void SetFlight(bool on)
        {
            if (on == ownFlight) return;
            ownFlight = on;
            if (characterMotor)
            {
                // Use the motor's grant counters. Removing our own grant must not clear
                // equipment or zone effects that also enable flight or suppress gravity.
                int delta = on ? 1 : -1;
                var f = characterMotor.flightParameters;
                f.channeledFlightGranterCount = Mathf.Max(0, f.channeledFlightGranterCount + delta);
                characterMotor.flightParameters = f;
                var g = characterMotor.gravityParameters;
                g.channeledAntiGravityGranterCount = Mathf.Max(0, g.channeledAntiGravityGranterCount + delta);
                characterMotor.gravityParameters = g;
                if (on)
                {
                    var speed = characterMotor.velocity;
                    speed.y = 0;
                    characterMotor.velocity = speed;
                }
            }
            if (characterBody && SurvivorPack.FlightIcon && isAuthority)
            {
                var ix = SurvivorPack.FlightIcon.buffIndex;
                if (on) characterBody.AddBuffAuthority(ix);
                else characterBody.RemoveBuffAuthority(ix);
            }
        }

        public override void HandleMovements()
        {
            // Dragon Ascent replaces steering with a swept flight path. Do
            // not overwrite a motor command if Weapon ticked before Body.
            if (ascent && ascent.InSequence)
            {
                if (isAuthority && characterMotor) characterMotor.moveDirection = Vector3.zero;
                return;
            }
            if (ArceusSpirit.Down(characterBody))
            {
                if (isAuthority && characterMotor)
                {
                    characterMotor.moveDirection = Vector3.zero;
                    characterMotor.velocity = Vector3.zero;
                }
                return;
            }
            base.HandleMovements();
            bool show = isAuthority ? ownFlight
                : characterBody && SurvivorPack.FlightIcon && characterBody.HasBuff(SurvivorPack.FlightIcon);
            if (!rig) rig = RigOf(characterBody);
            if (rig && rig.flying != show)
            {
                rig.flying = show;
                if (show) StormFX.Gust(characterBody.corePosition);
            }
            if (isAuthority && ownFlight && characterMotor)
            {
                // The stock flier controller already projects forward onto camera pitch.
                // Its walkSpeed includes movement items, sprint, Agility and slows.
                characterMotor.moveDirection = Vector3.ClampMagnitude(moveVector, 1f);
            }
        }

        public override void OnExit()
        {
            SetFlight(false);
            if (rig) rig.flying = false;
            base.OnExit();
        }
    }
}
