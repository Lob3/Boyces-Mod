using System.Collections.Generic;
using UnityEngine;
using SkyTrio;
/* rules */

public static class PunchTests
{
    static int checks;
    static void Verify(bool ok,string name)
    {
        ++checks;
        if (!ok) throw new System.Exception(name);
    }
    static ThunderPunch Fire(float wall, float enemy = 1000, float speed = 7.5f, bool up = false,
        TeamIndex team = TeamIndex.Enemy, bool authority = true)
    {
        var state = new ThunderPunch { isAuthority = authority, aim = up ? Vector3.up : Vector3.forward };
        state.characterBody.moveSpeed = speed;
        Physics.wall = wall;
        CharacterBody.readOnlyInstancesList.Clear();
        CharacterBody.readOnlyInstancesList.Add(new CharacterBody { corePosition = state.aim * enemy,
            teamComponent = new Team {teamIndex=team} });
        state.OnEnter();
        for (int n=1; n<=25; n++) state.Step(n);
        state.OnExit();
        Verify(state.blasts==(authority ? 1 : 0),"one authoritative blast per use");
        if (authority) Verify(state.stunned && state.coefficient==6.5f,"stun and damage");
        return state;
    }
    public static string Run()
    {
        var open=Fire(100);
        Verify(open.travel>13f && open.travel<14f,"open ground");
        Verify(Fire(1f).travel>.4f && Fire(1f).travel<=.5f,"advance to capsule clearance at a close wall");
        Verify(Fire(.49f).travel==0,"flush wall");
        Verify(Fire(6f).travel<=5.5f,"stop before crossing a wall");
        Verify(Fire(100,2).travel==0,"point blank impact");
        var boosted=Fire(100,8f,55f);
        Verify(boosted.travel>4.8f && boosted.travel<6.25f,"boosted punch does not skip the enemy");
        Verify(Fire(100,2,team:TeamIndex.Player).travel==open.travel,"ignore allies");
        Verify(Fire(100,-2).travel==open.travel,"ignore enemies behind");
        Verify(Fire(100,speed:10.5f).travel>18f,"Agility extends travel");
        var upward=Fire(100,up:true);
        Verify(upward.characterMotor.ungrounded && upward.travel==open.travel,"vertical flight");
        Verify(Fire(100,authority:false).travel==0,"remote replica");
        return $"{checks} Thunder Punch checks passed with simulated world collisions.";
    }
    public class Obj { public static implicit operator bool(Obj o) => o!=null; }
    public enum TeamIndex { Neutral, Player, Enemy }
    public class Team : Obj { public TeamIndex teamIndex; }
    public class TeamMask
    {
        public static TeamMask GetEnemyTeams(TeamIndex t)=>new TeamMask();
        public bool HasTeam(TeamIndex t)=>t==TeamIndex.Enemy;
    }
    public class CharacterBody : Obj
    {
        public static List<CharacterBody> readOnlyInstancesList = new List<CharacterBody>();
        public Vector3 corePosition;
        public Team teamComponent;
        public CharacterBody healthComponent=>this;
        public bool alive=true;
        public float radius=.5f, moveSpeed;
    }
    public class MotorProxy : Obj
    {
        public MotorProxy Motor=>this;
        public bool ungrounded;
        public void ForceUnground()=>ungrounded=true;
        public Vector3 velocity;
    }
    public static class Time { public const float fixedDeltaTime=.02f; }
    public static class Physics
    {
        public static float wall;
        public static bool Linecast(Vector3 a,Vector3 b,int mask,QueryTriggerInteraction q)=>b.magnitude>=wall;
    }
    public enum QueryTriggerInteraction { Ignore }
    public class LayerIndex { public static LayerIndex world=new LayerIndex(); public int mask=1; }
    public enum DamageSource { Secondary }
    public enum DamageType { Stun1s }
    public static class Util { public static void PlaySound(string name,object obj){} }
    public static class StormFX
    {
        public static void Impact(Vector3 p,float r){}
        public static void Punch(Vector3 a,Vector3 b){}
    }
    public abstract class StormSkill
    {
        public class Rig { public static implicit operator bool(Rig r)=>r!=null; public void PunchContact() {} }
        public Rig rig = new Rig();
        public bool isAuthority, stunned;
        public float coefficient, fixedAge, travel;
        public int blasts;
        public CharacterBody characterBody=new CharacterBody();
        public MotorProxy characterMotor=new MotorProxy();
        public object gameObject=new object();
        public Vector3 aim;
        protected abstract string Move { get; }
        protected abstract float Seconds { get; }
        public virtual void OnEnter(){}
        public virtual void OnExit(){}
        protected virtual void Tick(){}
        public void Step(int tick)
        {
            fixedAge=tick*Time.fixedDeltaTime;
            Tick();
            if (blasts==0)
            {
                characterBody.corePosition+=characterMotor.velocity*Time.fixedDeltaTime;
                travel=characterBody.corePosition.magnitude;
            }
        }
        protected TeamIndex GetTeam()=>TeamIndex.Player;
        protected Ray GetAimRay()=>new Ray(characterBody.corePosition,aim);
        protected float VisibleDistance(Ray r,float distance)
            =>Mathf.Min(distance,Mathf.Max(0,Physics.wall-r.origin.magnitude-.04f));
        protected DamageType HitType(DamageSource source,DamageType tag)=>tag;
        protected void Blast(Vector3 p,float r,float k,DamageType tag,float f)
        {
            if (!isAuthority) return;
            blasts++; stunned=tag==DamageType.Stun1s; coefficient=k;
        }
        /* filter */
    }
    /* punch */
}
