using EntityStates;
using RoR2;
using UnityEngine;

namespace SkyTrio
{
    // The regular jump code still handles input edges, inventory jumps, gravity
    // and landing. Start the flip only when it actually accepted jump number two.
    public sealed class NinjaMain : GenericCharacterMain
    {
        private BondPower power;

        public override void OnEnter()
        {
            base.OnEnter();
            power = characterBody.GetComponent<BondPower>();
        }

        protected override bool TryPerformJump(float horizontalBonus,float verticalBonus)
        {
            if (!base.TryPerformJump(horizontalBonus,verticalBonus)) return false;
            if (isAuthority && characterMotor.jumpCount==2)
            {
                var view = FlightMain.RigOf(characterBody);
                if (view) view.SecondJump();
                // Motor jumpCount is local. Use a short hidden buff edge for observers.
                characterBody.AddTimedBuffAuthority(SurvivorPack.FlipBuff.buffIndex,.27f);
            }
            return true;
        }

        public override void HandleMovements()
        {
            if (power && power.Channeling)
            {
                if (isAuthority && characterMotor)
                {
                    characterMotor.moveDirection = Vector3.zero;
                    characterMotor.velocity = Vector3.zero;
                }
                return;
            }
            base.HandleMovements();
        }
    }
}
