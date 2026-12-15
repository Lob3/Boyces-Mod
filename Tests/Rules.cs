using System;
using SkyTrio;

internal static class Rules
{
    static int checks;
    static void Check(bool passed, string message)
    {
        ++checks;
        if (!passed) throw new Exception(message);
    }
    static void Near(float a, float b, string message) => Check(Math.Abs(a-b) < .0001f, message);
    static void Main()
    {
        // grounded, flight granted, new jump press
        Check(FlightRules.Resolve(true,false,true) == AirAction.Jump, "normal jump");
        Check(FlightRules.Resolve(false,false,false) == AirAction.None, "holding jump cannot toggle");
        Check(FlightRules.Resolve(false,false,true) == AirAction.Engage, "second press");
        Check(FlightRules.Resolve(false,true,false) == AirAction.None, "flight stays on");
        Check(FlightRules.Resolve(false,true,true) == AirAction.Disengage, "press again to fall");
        Check(FlightRules.Resolve(true,true,false) == AirAction.Disengage, "landing");
        Check(FlightRules.Resolve(true,true,true) == AirAction.Jump, "land and jump");
        Check(FlightRules.Resolve(true,false,false) == AirAction.None, "ground idle");
        Near(Balance.DashSpeed(7.5f),45,"base dash");
        Near(Balance.DashSpeed(7.5f*1.4f),63,"Agility dash");
        Near(Balance.DashSpeed(0),0,"rooted");
        Near(Balance.PunchStep(.9f,.5f,1.4f,2.1f),.9f,"open ground at 45 m/s");
        Near(Balance.PunchStep(.9f,.5f,1f,2.1f),.5f,"advance to a nearby wall");
        Near(Balance.PunchStep(.9f,.5f,.49f,2.1f),0,"flush against the pod");
        Near(Balance.PunchStep(.9f,.5f,.503f,2.1f),0,"stay still for negligible clearance");
        Near(Balance.PunchStep(.9f,.5f,1.4f,1.2f),0,"enemy already in reach");
        Near(Balance.PunchStep(5f,.5f,5.5f,3f),2.05f,"stop a boosted rush in range");
        Near(Balance.PunchStep(5f,.5f,1.7f,3f),1.2f,"wall before enemy");
        Near(Balance.PunchStep(0f,.5f,1.7f,3f),0,"cannot move while rooted");
        Near(Balance.DisplayScale("Dragonite"),1f,"Dragonite lobby size");
        Near(Balance.DisplayScale("Arceus")*2.5f,2.2f,"Arceus lobby height");
        Check(Balance.DisplayScale("Rayquaza")*(2.8f+.21f+.09f)<2.3f,"Rayquaza hover fits lobby");
        Near(Balance.SwingTime(2),.23f,"attack speed");
        Near(Balance.SwingTime(999),.1f,"fast attack cap");
        Check(float.IsPositiveInfinity(Balance.ContactDistance(-4f,0,2)), "ignore rear targets");
        Check(float.IsPositiveInfinity(Balance.ContactDistance(7f,9f,2)), "ignore lateral miss");
        Near(Balance.ContactDistance(8,0,2),6,"straight collision");
        Near(Balance.ContactDistance(8,9,5),4,"angled collision");
        Near(Balance.ContactDistance(1,0,2),0,"overlap");
        Check(Balance.MarkTime + Balance.MeteorDescent < Balance.MeteorTime,"meteor before state exit");
        Check(Balance.AgilityCooldown > Balance.AgilityTime,"base agility cooldown");
        Check(Balance.Beam > Balance.Meteor && Balance.Meteor > Balance.Punch &&
              Balance.Punch > Balance.Claw && Balance.Claw > 1, "damage tiers");
        Near(Balance.BeamSustain,4.5f,"laser lifetime");
        Near(Balance.Beam / Balance.BeamPulses,2f,"beam damage per hit");
        Near(Balance.Beam,46f,"full uninterrupted beam");
        Near(Balance.SerpentScale,1.65f,"both Rayquaza forms in play");
        Near(Balance.AscentRange,97.2f,"Ascent target range");
        Near(Balance.AscentCharge,.52f,"Ascent delay before movement");
        Check(Balance.AscentApex > Balance.AscentCharge && Balance.AscentReveal > Balance.AscentApex &&
              Balance.AscentRoar >= Balance.AscentReveal && Balance.AscentDive > Balance.AscentRoar &&
              Balance.AscentImpact > Balance.AscentDive && Balance.AscentPass > Balance.AscentImpact &&
              Balance.AscentBlast > Balance.AscentPass && Balance.AscentLength > Balance.AscentBlast,"Ascent timeline");
        Near(Balance.AscentBlast-Balance.AscentImpact,.25f,"Explosion delay");
        Near(Balance.AscentSplash,5f,"Ascent secondary damage");
        Near(Balance.Ascent,500,"Dragon Ascent multiplier");
        Near(Balance.MegaDamage(1),101,"10,000 percent increase");
        Near(Balance.MegaDamage(13),1313,"Mega level one");
        Near(Balance.MegaDamage(13)*Balance.Ascent,656500,"Mega Ascent");
        Near(Balance.MegaDamage(17.25f),1742.25f,"fractional damage scales");
        Console.WriteLine("{0} rules passed.",checks);
    }
}
