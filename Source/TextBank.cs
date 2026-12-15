using RoR2;
using System.Collections.Generic;

namespace SkyTrio
{
    internal static class TextBank
    {
        private static readonly Dictionary<string, string> Strings = new Dictionary<string, string>
        {
            ["SKY_SKIN"] = "Original",
            ["SKY_SHINY"] = "Shiny",
            ["SKY_GRENINJA_NAME"] = "Greninja",
            ["SKY_TRIPLEJUMP"] = "Triple Jump",
            ["SKY_TRIPLEJUMP_DESC"] = "Jump <style=cIsUtility>three times</style> before landing. Do a forward flip on the second jump.",
            ["SKY_GRENINJA_SUBTITLE"] = "The Ninja",
            ["SKY_GRENINJA_END"] = "..and so it left, leaving only ripples behind.",
            ["SKY_GRENINJA_FAIL"] = "..and so it vanished, its shadows scattered.",
            ["SKY_GRENINJA_DESCRIPTION"] = "Jump three times to line up your throws. Flip forward on your second jump. Use <style=cIsUtility>Double Team</style> to draw enemy fire while you move in.\n\nChoose <style=cIsDamage>Cut</style> or <style=cIsDamage>Aerial Ace</style> in Loadout.\n\nTransform into <style=cIsUtility>Ash-Greninja</style> and press Special again to throw a giant shuriken. You get two per transformation.",
            ["SKY_WATERSHURIKEN"] = "Water Shuriken",
            ["SKY_WATERSHURIKEN_DESC"] = "Throw a spinning shuriken for <style=cIsDamage>180% damage</style>. Hold to keep throwing.",
            ["SKY_CUT"] = "Cut",
            ["SKY_CUT_DESC"] = "Slash enemies in front of you for <style=cIsDamage>380% damage</style>. Hold to chain slashes.",
            ["SKY_AERIALACE"] = "Aerial Ace",
            ["SKY_AERIALACE_DESC"] = "Lunge up to <style=cIsUtility>20 m</style> towards your aim and strike for <style=cIsDamage>600% damage</style>. Locks onto ground and airborne enemies.",
            ["SKY_DOUBLETEAM"] = "Double Team",
            ["SKY_DOUBLETEAM_DESC"] = "Gain <style=cIsUtility>50% movement speed</style> for up to <style=cIsUtility>7s</style> while your 10 clones draw enemy fire. They match your speed and throw Water Shurikens for <style=cIsDamage>10% of your normal throw</style>.",
            ["SKY_BOND"] = "Battle Bond",
            ["SKY_BOND_DESC"] = "The first transformation each stage plays for the whole team and protects everyone during the cutscene. Become <style=cIsUtility>Ash-Greninja</style> for <style=cIsUtility>60s</style> with two Super Water Shuriken throws. The <style=cIsUtility>30s</style> cooldown starts when the form ends.",
            ["SKY_SUPERWATERSHURIKEN"] = "Super Water Shuriken",
            ["SKY_SUPERWATERSHURIKEN_DESC"] = "Pull the shuriken from your back and throw it for <style=cIsDamage>2,400% damage</style> within <style=cIsUtility>12 m</style>. Two throws per transformation.",
            ["SKY_HAXORUS_NAME"] = "Shiny Haxorus",
            ["SKY_HAXORUS_SUBTITLE"] = "The Axe Jaw",
            ["SKY_HAXORUS_END"] = "..and so it left, the last of its fury spent.",
            ["SKY_HAXORUS_FAIL"] = "..and so it vanished, leaving two deep scars in the stone.",
            ["SKY_HAXORUS_DESCRIPTION"] = "Haxorus fights up close. Sweep through a crowd with <style=cIsDamage>Dragon Tail</style> or track distant foes with Dragon Pulse.\n\nUse <style=cIsUtility>Dragon Dance</style> just before <style=cIsDamage>Outrage</style>. Aim at an enemy to rush it, then aim at another to switch targets.",
            ["SKY_TAIL"] = "Dragon Tail",
            ["SKY_TAIL_DESC"] = "Spin and sweep nearby enemies for <style=cIsDamage>420% damage</style>. Hold to repeat.",
            ["SKY_PULSE"] = "Dragon Pulse",
            ["SKY_PULSE_DESC"] = "Fire a steerable, piercing beam for <style=cIsUtility>1.2s</style>. Deal up to <style=cIsDamage>6 × 200% damage</style>.",
            ["SKY_DANCE"] = "Dragon Dance",
            ["SKY_DANCE_DESC"] = "Double your <style=cIsDamage>damage</style>, <style=cIsDamage>attack speed</style> and <style=cIsUtility>movement speed</style> for <style=cIsUtility>12s</style>.",
            ["SKY_OUTRAGE"] = "Outrage",
            ["SKY_OUTRAGE_DESC"] = "Slash continuously for <style=cIsUtility>10s</style>, dealing <style=cIsDamage>165% damage</style> per slash. Aim at enemies within <style=cIsUtility>85 m</style> to rush them. Aim at another to switch. Recharge begins when the frenzy ends.",
            ["SKY_DRAGONITE_NAME"] = "Dragonite",
            ["SKY_DRAGONITE_SUBTITLE"] = "The Gentle Dragon",
            ["SKY_DRAGONITE_END"] = "..and so it left, carrying the last survivor home.",
            ["SKY_DRAGONITE_FAIL"] = "..and so it vanished, its wings finally still.",
            ["SKY_DRAGONITE_DESCRIPTION"] = "Dragonite closes the gap with <style=cIsDamage>Thunder Punch</style> and tears through groups with <style=cIsDamage>Dragon Claw</style>.\n\nUse Agility before taking flight to extend your reach. Look up or down and move forward to climb or dive.\n\nChoose <style=cIsUtility>Hyper Beam</style> or <style=cIsUtility>Draco Meteor</style> in Loadout.",
            ["SKY_RAYQUAZA_NAME"] = "Rayquaza",
            ["SKY_RAYQUAZA_SUBTITLE"] = "Master of the Sky",
            ["SKY_RAYQUAZA_END"] = "..and so it left, tracing a green arc across the atmosphere.",
            ["SKY_RAYQUAZA_FAIL"] = "..and so it vanished, far below the clouds.",
            ["SKY_RAYQUAZA_DESCRIPTION"] = "Rayquaza rains meteors across the stage. Pierce a line of enemies with <style=cIsDamage>Hyper Beam</style> or aim at a foe and use <style=cIsDamage>Dragon Ascent</style> to dive past them and trigger a delayed explosion.\n\n<style=cIsUtility>Mega Evolve</style> draws every available camera to you for 4.5 seconds. All living players are protected during the transformation.",
            ["SKY_ARCEUS_NAME"] = "Arceus",
            ["SKY_ARCEUS_SUBTITLE"] = "The Original One",
            ["SKY_ARCEUS_END"] = "..and so it left, with one more world to remember.",
            ["SKY_ARCEUS_FAIL"] = "..and so it vanished, leaving the heavens in silence.",
            ["SKY_ARCEUS_DESCRIPTION"] = "Float through the sky or sprint to gallop. Hold <style=cIsDamage>Swift</style> to fire homing stars.\n\nFatal damage leaves you downed. Use <style=cIsHealing>Judgement Day</style> to rise with fallen allies and strike every hostile creature.",
            ["SKY_ASCENT"] = "Dragon Ascent",
            ["SKY_ASCENT_DESC"] = "Aim at a ground or airborne enemy within <style=cIsUtility>97 m</style>. Soar up and fly up to 48 m past them. A quarter-second later, detonate the mark for <style=cIsDamage>50,000% damage</style> to your target and <style=cIsDamage>500% damage</style> to other foes within 6 m. Take no fall damage from this dive.",
            ["SKY_MEGA"] = "Mega Evolve",
            ["SKY_MEGA_DESC"] = "Become Mega Rayquaza. Gain <style=cIsDamage>+10,000% damage</style> until death or the next stage. Everyone watches the transformation.",
            ["SKY_JUDGEMENT"] = "Judgement Day",
            ["SKY_JUDGEMENT_DESC"] = "Summon 17 plates and gain <style=cIsUtility>30s of protection</style>. Sky beams <style=cIsDamage>execute all hostile creatures</style> and <style=cIsHealing>revive fallen teammates</style>. When downed, use Special to return at full health.",
            ["SKY_DASH"] = "Dash",
            ["SKY_DASH_DESC"] = "Burst in your aim direction. Movement speed increases the distance covered.",
            ["SKY_SWIFT"] = "Swift",
            ["SKY_SWIFT_DESC"] = "Hold to fire a stream of homing stars for <style=cIsDamage>45% damage</style> each.",
            ["SKY_FLIGHT"] = "Flight",
            ["SKY_FLIGHT_DESC"] = "Jump, then press Jump again to <style=cIsUtility>toggle flight</style>. Steer with your aim and movement keys. Release movement to hover. Flight scales with <style=cIsUtility>movement speed</style>.",
            ["SKY_CLAW"] = "Dragon Claw",
            ["SKY_CLAW_DESC"] = "Slash enemies in front of you for <style=cIsDamage>320% damage</style>. Hold to chain swipes.",
            ["SKY_PUNCH"] = "Thunder Punch",
            ["SKY_PUNCH_DESC"] = "Dash where you aim. On contact or at the end, discharge <style=cIsDamage>650% damage</style> and <style=cIsUtility>stun</style> nearby susceptible enemies for <style=cIsUtility>1 second</style>.",
            ["SKY_AGILITY"] = "Agility",
            ["SKY_AGILITY_DESC"] = "Dash in your movement direction or where you aim. Gain <style=cIsUtility>+70% movement speed</style> for <style=cIsUtility>6 seconds</style>. Also speeds up flight and extends Thunder Punch.",
            ["SKY_BEAM"] = "Hyper Beam",
            ["SKY_BEAM_DESC"] = "Charge, then steer a piercing laser for <style=cIsUtility>4.5 seconds</style>. Deal up to <style=cIsDamage>23 × 200% damage</style>.",
            ["SKY_METEOR"] = "Draco Meteor",
            ["SKY_METEOR_DESC"] = "Launch a flare skyward. Call down a meteor on <style=cIsDamage>every active enemy</style> on the stage for <style=cIsDamage>900% damage</style> each."
        };
        internal static void Install()
        {
            var language = Language.currentLanguage;
            if (language != null) language.SetStringsByTokens(Strings);
        }
    }
}
