using System;
using System.Collections.Generic;
using UnityEngine;
public static class HaxorusTests
{
    static int checks;
    static void Check(bool ok,string label){ ++checks; if(!ok)throw new Exception(label); }
    public class Obj { public static implicit operator bool(Obj o)=>o!=null; }
    public class CharacterBody:Obj
    {
        public static List<CharacterBody> readOnlyInstancesList=new List<CharacterBody>();
        public float damage { get;private set; }=17;
        public float attackSpeed { get;private set; }=1;
        public float moveSpeed { get;private set; }=7.5f;
        public bool alive=true,enemy=true,isPlayerControlled=false,buffed=false;
        public Vector3 corePosition,footPosition;
        public float radius=.5f;
        public Action<CharacterBody> onRecalculateStats;
        public bool HasBuff(object buff)=>buffed;
        public void AddTimedBuff(object buff,float duration){buffed=true; Check(duration==12,"Buff time");}
        public void Recalc(float rate=1){
            attackSpeed=rate; moveSpeed=7.5f; damage=17;
            onRecalculateStats?.Invoke(this);
        }
    }
    public class MonoBehaviour:Obj
    {
        public object host;
        public T GetComponent<T>()=>(T)host;
    }
    public class CharacterMotor:Obj {
        public struct Gravity {public int channeledAntiGravityGranterCount;}
        public Gravity gravityParameters;
        public CharacterMotor Motor=>this;
        public Vector3 velocity,moveDirection;
        public bool jumped;
        public void ForceUnground()=>jumped=true;
    }
    public static class Physics {
        public static bool blocked;
        public static float wall=float.PositiveInfinity;
        public struct Hit{public float distance;}
        public static bool Linecast(Vector3 a,Vector3 b,int mask,QueryTriggerInteraction q)=>blocked;
        public static bool SphereCast(Vector3 p,float r,Vector3 d,out Hit hit,float range,int mask,QueryTriggerInteraction q){
            hit=new Hit{distance=wall};return wall<range;
        }
    }
    public enum InterruptPriority {Any,PrioritySkill,Death}
    public enum QueryTriggerInteraction { Ignore }
    public enum DamageSource {Primary,Special}
    public class LayerIndex{public static LayerIndex world=new LayerIndex(); public int mask=1;}
    public static class Time {public static float fixedDeltaTime;}
    public static class NetworkServer { public static bool active=true; }
    public static class SurvivorPack { public static object DanceBuff=new object(); }
    public static class Util {public static void PlaySound(string n,object o){}}
    public class Rig:Obj{
        public float ClawSide=1;
        public void RageAim(Vector3 v,float r,bool rushing){}
        public void StopRage(){}
    }
    public static class StormFX{
        public static void TailSweep(Vector3 p,float r,float s){}
        public static void Dance(CharacterBody body){}
        public static void Gust(Vector3 p){}
        public static void Rush(Vector3 p,Vector3 t){}
        public static void Rend(Vector3 p,Vector3 t,int h){}
    }
    public abstract class StormSkill {
        public object gameObject=>this;
        public CharacterBody characterBody=new CharacterBody{enemy=false};
        public CharacterMotor characterMotor=new CharacterMotor();
        public bool isAuthority=true;
        public float fixedAge,duration;
        public float attackSpeedStat=>characterBody.attackSpeed;
        public Vector3 aim=Vector3.forward;
        public int hits;
        public Rig rig=new Rig();
        protected abstract float Seconds{get;}
        protected abstract string Move{get;}
        public virtual void OnEnter(){duration=Seconds;}
        public virtual void OnExit(){}
        public abstract InterruptPriority GetMinimumInterruptPriority();
        protected virtual void Tick(){}
        public void Step(){
            fixedAge+=Time.fixedDeltaTime; Tick();
            characterBody.corePosition+=characterMotor.velocity*Time.fixedDeltaTime;
        }
        protected Ray GetAimRay()=>new Ray(characterBody.corePosition,aim);
        protected bool IsEnemy(CharacterBody b)=>b && b.enemy && b.alive;
        protected DamageSource HitType(DamageSource s)=>s;
        protected void Blast(Vector3 p,float r,float m,DamageSource slot,float f){
            if(!isAuthority)return;
            hits++;Check(slot==DamageSource.Special?m==1.65f:m==4.2f,"Damage");
        }
    }
    /* code */
    static CharacterBody Add(Vector3 p) {
        var foe=new CharacterBody{corePosition=p};
        CharacterBody.readOnlyInstancesList.Add(foe);return foe;
    }
    public static string Run(){
        var dance=new DragonDance();
        var b=dance.characterBody;
        var stats=new DancePower{host=b};
        stats.OnEnable();
        NetworkServer.active=false; dance.OnEnter();
        Check(!b.buffed,"Remote cannot grant buff");
        NetworkServer.active=true;dance.OnEnter();b.Recalc(1.25f);b.Recalc(1.25f);
        Check(b.moveSpeed==15 && b.damage==34 && b.attackSpeed==2.5f,"Double current stats, no stacking");
        b.buffed=false;b.Recalc();
        Check(b.moveSpeed==7.5f && b.attackSpeed==1 && b.damage==17,"Clean expiration");
        stats.OnDisable();
        foreach(int hz in new[]{30,50,60,120})
        foreach(int rate in new[]{1,2}){
            Time.fixedDeltaTime=1f/hz;
            var tail=new DragonTail();tail.characterBody.Recalc(rate);tail.OnEnter();
            Check(Math.Abs(tail.duration-.54f/rate)<.001f,"Tail cadence");
            while(tail.fixedAge<tail.duration)tail.Step();
            Check(tail.hits==1,"One tail hit per spin");
            var list=CharacterBody.readOnlyInstancesList;
            list.Clear();
            var rage=new Outrage();var motor=rage.characterMotor;var hero=rage.characterBody;
            hero.Recalc(rate);
            motor.gravityParameters.channeledAntiGravityGranterCount=3;
            rage.OnEnter();
            Add(Vector3.forward*2).enemy=false;
            Add(Vector3.forward*3).isPlayerControlled=true;
            Add(Vector3.forward*4).alive=false;
            Add(Vector3.forward*90);
            rage.Step();
            Check(hero.corePosition==Vector3.zero && rage.hits>0,"No lock on allies, players, dead or distant enemies");
            var first=Add(Vector3.forward*70);
            Physics.blocked=true;
            for(int i=0;i<6;i++)rage.Step();
            Check(hero.corePosition==Vector3.zero,"Ignore obscured targets");
            Physics.blocked=false;
            Physics.wall=.62f;
            for(int i=0;i<10 && hero.corePosition==Vector3.zero;i++)rage.Step();
            Check(Math.Abs(hero.corePosition.z-.5f)<.01f,"Stop before a wall");
            Physics.wall=float.PositiveInfinity;
            for(int i=0;i<hz*.37f;i++)rage.Step();
            Check(Math.Abs(hero.corePosition.z-68.25f)<.01f,"Close 70m in under 0.4 seconds");
            var second=Add(hero.corePosition+Vector3.right*30);
            rage.aim=Vector3.right;
            for(int i=0;i<hz*.25f;i++)rage.Step();
            Check(hero.corePosition.x>28 && first.alive,"Switch on aim while previous enemy lives");
            second.alive=false;first.alive=false;
            var air=Add(hero.corePosition+Vector3.up*21);rage.aim=Vector3.up;
            for(int i=0;i<hz*.22f;i++)rage.Step();
            Check(motor.jumped && hero.corePosition.y>18,"Acquire flying foe");
            air.alive=false;
            list.Clear();
            while(rage.fixedAge<rage.duration)rage.Step();
            rage.OnExit();
            Check(rage.duration==10 && Math.Abs(rage.hits-62.5f*rate)<=1,"Ten seconds of continuous attacks");
            Check(motor.gravityParameters.channeledAntiGravityGranterCount==3 && motor.velocity.magnitude<=hero.moveSpeed+.01f,"Cleanup");
            var replica=new Outrage{isAuthority=false};
            Add(Vector3.forward*42); replica.OnEnter();replica.Step();
            Check(replica.hits==0 && replica.characterMotor.velocity==Vector3.zero,"No duplicate movement or hits");
            var cut=new Outrage();cut.OnEnter();cut.Step();cut.OnExit();cut.OnExit();
            Check(cut.characterMotor.gravityParameters.channeledAntiGravityGranterCount==0 && cut.characterMotor.velocity.magnitude<7.51f,"Interruption");
        }
        return $"{checks} Haxorus checks passed including Dance, repeated slashes, target switches, pursuit and cleanup";
    }
}
