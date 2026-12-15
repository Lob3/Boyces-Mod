using System;

namespace SkyTrio
{
    // Damage uses multiples of the survivor's current damage stat. Times are in seconds.
    internal static class Balance
    {
        public const float SerpentScale = 1.65f;
        public const float Ascent = 500f, AscentCharge = .52f;
        public const float AscentApex = 2.02f, AscentReveal = 2.46f, AscentRoar = AscentReveal + .06f;
        public const float AscentDive = 3.48f, AscentImpact = 4.00f;
        public const float AscentPass = 4.14f, AscentBlast = AscentImpact + .25f, AscentLength = 5.65f;
        public const float AscentRange = 97.2f, AscentHeight = 42f, AscentRunout = 48f, AscentCoast = 4.60f;
        public const float AscentRadius = 6f, AscentSplash = 5f;
        public static float AscentTravel(float age, float start = AscentImpact)
        {
            if (age <= start) return 0;
            if (age >= AscentCoast) return 1;
            float u = (age-start)/(AscentCoast-start);
            return u*(2f-u);
        }
        public static float MegaDamage(float normal) => normal * (1f + 10000f / 100f);
        public const float Claw = 3.2f, ClawTime = .46f;
        public const float Punch = 6.5f, PunchCooldown = 5f, PunchTime = .5f;
        public const float AgilityTime = 6f, AgilityCooldown = 10f;
        public const float AgilityBurst = .28f, AgilityMultiplier = 1.7f;
        public static float AgilityDistance(float speed) => Math.Min(24f, Math.Max(0f, 14f+(speed-7.5f)*.68f));
        public static float AgilityProgress(float seconds)
        {
            float u = Math.Max(0f,Math.Min(1f,seconds/AgilityBurst));
            return u * (1.48f - .48f*u);
        }
        public const int BeamPulses = 23;
        public const float Beam = BeamPulses * 2f, BeamCooldown = 12f, BeamCharge = .65f, BeamSustain = 4.5f;
        public const float Meteor = 9f, MeteorCooldown = 30f, MeteorTime = 1.4f;
        public const float MeteorLaunch = .18f, MeteorDescent = .4f, MarkTime = .71f;
        public const float TailTime = .54f, TailDamage = 4.2f, TailRadius = 4f;
        public const float PulseCharge = .24f, PulseTime = 1.2f, PulseCooldown = 4f;
        public const int PulseHits = 6;
        public const float DanceTime = 12f, DanceCooldown = 20f;
        public const float RageTime = 10f, RageCooldown = 15f, RageRange = 85f;
        public const float RageHit = 1.65f, RageInterval = .16f, RageSpeed = 235f;

        public static float DashSpeed(float moveSpeed) => Math.Max(0f, moveSpeed) * 6f;
        public static float SwingTime(float attackSpeed) => Math.Max(.1f, ClawTime / Math.Max(.1f, attackSpeed));
        public static float DisplayScale(string species) => species == "Rayquaza" ? .73f :
            species == "Arceus" ? .88f : species == "Haxorus" ? .91f : 1f;

        // A foe within reach triggers the punch. Scenery only limits the motor step
        // to the space left in front of the collision capsule.
        public const float PunchReach = 1.2f;
        public static float PunchStep(float step, float clearance, float wall, float enemy)
        {
            if (enemy <= PunchReach) return 0f;
            float travel = Math.Min(step, Math.Min(wall - clearance, enemy - .95f));
            return travel > .005f ? travel : 0f;
        }

        // First intersection of a unit ray with a sphere expanded by the punch radius.
        // Work in aim-space so that both upward and horizontal attacks use the same rule.
        public static float ContactDistance(float along, float perpendicularSquared, float radius)
        {
            float chord = radius * radius - Math.Max(0f, perpendicularSquared);
            if (along < -.25f || chord < 0f) return float.PositiveInfinity;
            return Math.Max(0f, along - (float)Math.Sqrt(chord));
        }
    }

    internal enum AirAction { None, Jump, Engage, Disengage }
    internal static class FlightRules
    {
        public static AirAction Resolve(bool grounded, bool flying, bool pressed)
        {
            if (grounded) return pressed ? AirAction.Jump : flying ? AirAction.Disengage : AirAction.None;
            if (!pressed) return AirAction.None;
            return flying ? AirAction.Disengage : AirAction.Engage;
        }
    }
}
