using System;
using System.Collections.Generic;
using System.Linq;

// Arceus.ps1 supplies the real states. Only the external game APIs are simulated.
public static class ArceusTests
{
    static int checks;
    static void Check(bool ok, string message)
    {
        ++checks;
        if (!ok) throw new Exception(message);
    }

    public static string Verify()
    {
        var judgement = new JudgementDay();
        var special = new JudgementDay();
        var targets = CharacterBody.readOnlyInstancesList;
        targets.Add(judgement.characterBody);
        targets.Add(special.characterBody);
        targets.Add(new CharacterBody { teamComponent = new Team { teamIndex = TeamIndex.Neutral } });
        targets.Add(new CharacterBody { isPlayerControlled = true });
        var protectedBodies = targets.ToArray();
        for (int i = 0; i < 100; ++i) targets.Add(new CharacterBody());

        var players = PlayerCharacterMasterController.instances;
        for (int i = 0; i < 10; ++i) players.Add(new PlayerCharacterMasterController());
        players[0].isConnected = false;
        players[1].networkUser.isParticipating = false;
        players[2].master.teamIndex = TeamIndex.Enemy;
        players[3].master.cannotRevive = true;
        players[4].master.dead = false;
        players[5].master.body = new CharacterBody();
        players[6].master.pending = true;
        players[7].master = special.characterBody.master;
        players[8].master.body = new CharacterBody { healthComponent = new Health { alive = false } };

        judgement.OnEnter();
        judgement.Step(4f);
        var buffs = special.characterBody.buffs;
        Check(targets.Count == 104 && players.All(p => p.master.revives == 0) && buffs.Count == 0,
            "A remote replica must not mutate the game.");
        NetworkServer.active = true;
        var body = special.characterBody;
        body.isPlayerControlled = true;
        var spirit = new ArceusSpirit { owner = body };
        spirit.Awake();
        spirit.OnTakeDamageServer(null);
        Check(!ArceusSpirit.Down(body), "Ordinary hits should leave Arceus active.");
        body.healthComponent.health = -900;
        spirit.OnTakeDamageServer(null);
        spirit.FixedUpdate();
        Check(ArceusSpirit.Down(body) && body.healthComponent.health == 1, "Overkill must enter the downed state.");
        Check(body.skillLocator.special.stock == 1,"Emergency charge not offered");
        body.skillLocator.special.stock = 0;
        spirit.FixedUpdate();
        Check(body.skillLocator.special.stock == 0,"Repeated emergency charge");
        var info = new DamageInfo();
        spirit.OnIncomingDamageServer(info);
        Check(info.rejected,"Downed Arceus still takes damage");
        var other = players[5].master.body;
        other.healthComponent.health=1;
        other.AddBuff(SurvivorPack.SpiritBuff);
        StormFX.beams = 0;
        special.OnEnter();
        special.Step(1.7f);
        Check(StormFX.beams == 0 && targets.Count == 104, "Premature rain");
        special.Step(3.1f);
        Check(StormFX.beams == 100 && targets.Count == 104 && ArceusSpirit.Down(body), "One beam per hostile before impact");
        targets.Add(new CharacterBody());
        special.Step(3.36f);
        special.Step(4.2f);
        Check(!ArceusSpirit.Down(body) && body.healthComponent.health==150 && !ArceusSpirit.Down(other) &&
            other.healthComponent.health==150, "Self and downed ally must return at full HP");
        Check(StormFX.beams==101,"Missing beam for a late arrival or duplicate strike");
        Check(targets.SequenceEqual(protectedBodies), "All enemies must die, including those beyond the VFX cap.");
        Check(players.Take(8).All(p => p.master.revives == 0), "Ineligible player revived.");
        Check(players.Skip(8).All(p => p.master.revives == 1), "Revive each dead teammate once, with or without a corpse.");
        Check(buffs[DLC2Content.Buffs.HiddenRejectAllDamage] == 30 && buffs[SurvivorPack.PlateBuff] == 30,
            "Protection and plate timers must match.");

        var dash = new ArceusDash();
        dash.OnEnter();
        dash.Step(.02f);
        Check(!dash.characterMotor.Motor.ungrounded && dash.Speed == 0, "Replica moved.");
        dash = new ArceusDash { isAuthority = true };
        dash.OnEnter();
        dash.Step(.02f);
        Check(dash.characterMotor.Motor.ungrounded && Math.Abs(dash.Speed - 63) < .001f, "Upward dash at 7x speed.");
        dash.wall = .7f;
        dash.Step(.04f);
        Check(Math.Abs(dash.Speed - 10) < .001f, "Shorten last step at wall.");
        dash.wall = .5f;
        dash.Step(.06f);
        Check(dash.Speed <= 9, "Brake at wall.");
        foreach (bool interrupt in new[] { false, true })
        {
            dash = new ArceusDash { isAuthority = true };
            dash.OnEnter();
            dash.Step(.02f);
            if (interrupt) dash.OnExit(); else dash.Step(.25f);
            Check(dash.Speed <= 9, "Dash speed persisted after interruption or timeout.");
        }
        return $"{checks} Arceus state tests passed using simulated game APIs.";
    }

    public class Obj { public static implicit operator bool(Obj o) => o != null; }
    public enum TeamIndex { Neutral, Player, Enemy }
    public enum DamageSource { Special }
    public enum InterruptPriority { Death }
    public class NetworkWriter { public void Write(float v){} }
    public class NetworkReader { public float ReadSingle()=>0; }
    public class Run { public class FixedTimeStamp { public static FixedTimeStamp now=new FixedTimeStamp(); public float t; } }
    public class Application { public static bool isBatchMode=true; }
    public class SystemInfo { public static GraphicsDeviceType graphicsDeviceType; }
    public enum GraphicsDeviceType { Null }
    public class GameObject { public GameObject(string label){} public T AddComponent<T>() where T:new()=>new T(); }
    public class MegaShot : Obj { public void Close(){} public void Begin(CharacterBody b,object r,float t,float a,bool j){} }
    public class PlateOrbit : Obj { public void Open(float age){} }
    public class MonoBehaviour : Obj { public object owner; public T GetComponent<T>()=>(T)owner; }
    public interface IOnTakeDamageServerReceiver {}
    public interface IOnIncomingDamageServerReceiver {}
    public class DamageReport {}
    public class DamageInfo { public bool rejected; }
    public class Skill : Obj { public Skill special=>this; public int stock; public void AddOneStock()=>stock++; }
    public class Team : Obj { public TeamIndex teamIndex = TeamIndex.Enemy; }
    public class TeamMask
    {
        public static TeamMask GetEnemyTeams(TeamIndex team) => new TeamMask();
        public bool HasTeam(TeamIndex team) => team == TeamIndex.Enemy;
    }
    public class Health : Obj
    {
        public bool alive {get=>health>0;set=>health=value?150:0;}
        public float health=150, fullHealth=150;
        public float Networkhealth {set=>health=value;}
        public void RechargeShieldFull(){}
        public void Suicide(object attacker, object inflictor, DamageSource source)
        {
            alive = false;
            // Deliberately invalidate any active iteration over the live registry.
            CharacterBody.readOnlyInstancesList.RemoveAll(b => b.healthComponent == this);
        }
    }
    public class CharacterBody : Obj
    {
        public static List<CharacterBody> readOnlyInstancesList = new List<CharacterBody>();
        public Team teamComponent = new Team();
        public bool isPlayerControlled,hasEffectiveAuthority;
        public Skill skillLocator=new Skill();
        public T GetComponent<T>() where T:new()=>new T();
        public bool HasBuff(Obj buff)=>buffs.ContainsKey(buff);
        public void AddBuff(Obj buff)=>buffs[buff]=1;
        public void RemoveBuff(Obj buff)=>buffs.Remove(buff);
        public Health healthComponent = new Health();
        public Master master = new Master();
        public Dictionary<Obj,float> buffs = new Dictionary<Obj,float>();
        public void AddTimedBuff(Obj buff, float seconds) => buffs[buff] = seconds;
        public Vector3 corePosition, footPosition;
        public float radius = .5f, moveSpeed = 9;
    }
    public class Master : Obj
    {
        public TeamIndex teamIndex = TeamIndex.Player;
        public bool bodyPrefab = true, cannotRevive, dead = true, pending;
        public CharacterBody body;
        public int revives;
        public bool IsDeadAndOutOfLivesServer() => dead;
        public bool IsExtraLifePendingServer() => pending;
        public CharacterBody GetBody() => body;
        public void RespawnExtraLifeHealAndRevive() { revives++; dead = false; }
    }
    public class User : Obj { public bool isParticipating = true; }
    public class PlayerCharacterMasterController : Obj
    {
        public static List<PlayerCharacterMasterController> instances = new List<PlayerCharacterMasterController>();
        public bool isConnected = true;
        public User networkUser = new User();
        public Master master = new Master();
    }
    public static class NetworkServer { public static bool active; }
    public static class DLC2Content { public static class Buffs { public static Obj HiddenRejectAllDamage = new Obj(); } }
    public static class RoR2Content { public static class Buffs { public static Obj HiddenInvincibility = new Obj(); } }
    public static class SurvivorPack { public static Obj PlateBuff = new Obj(), SpiritBuff=new Obj(); }
    public static class Util { public static void PlaySound(string name, object target) {} }
    public static class StormFX
    {
        public static void Impact(Vector3 point, float radius) {}
        public static int beams;
        public static void Verdict(CharacterBody b,float time) {beams++;}
        public static void Gather(CharacterBody b,float time){}
        public static void AscendStar(Vector3 origin){}
        public static void Gust(Vector3 point) {}
    }
    // One axis is sufficient for the straight upward test ray.
    public struct Vector3
    {
        public float y;
        public static Vector3 up => new Vector3 { y = 1 };
        public Vector3 normalized => new Vector3 { y = Math.Sign(y) };
        public static Vector3 operator *(Vector3 v, float k) => new Vector3 { y = v.y * k };
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3 { y = a.y + b.y };
        public static Vector3 ClampMagnitude(Vector3 v, float limit) => up * Math.Min(v.y, limit);
    }
    public struct Ray
    {
        public Vector3 direction;
        public Ray(Vector3 point, Vector3 aim) { direction = aim; }
    }
    public static class Time { public const float fixedDeltaTime = .02f; }
    public static class Mathf
    {
        public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b); public static float Max(float a,float b) => Math.Max(a,b);
        public static float Min(float a,float b) => Math.Min(a,b);
    }
    public class Movement : Obj
    {
        public Movement Motor => this;
        public Vector3 velocity;
        public bool ungrounded;
        public void ForceUnground() => ungrounded = true;
    }
    public abstract class StormSkill
    {
        public CharacterBody characterBody = new CharacterBody { teamComponent = new Team { teamIndex = TeamIndex.Player } };
        public object gameObject = new object();
        public Movement characterMotor = new Movement();
        public float wall = 55, fixedAge;
        public bool isAuthority;
        protected object rig;
        protected float age;
        public virtual InterruptPriority GetMinimumInterruptPriority()=>InterruptPriority.Death;
        public virtual void OnSerialize(NetworkWriter writer){}
        public virtual void OnDeserialize(NetworkReader reader){}
        public float Speed => characterMotor.velocity.y;
        public void Step(float time) { fixedAge = time; Tick(); }
        protected abstract string Move { get; }
        protected abstract float Seconds { get; }
        public virtual void OnEnter() {}
        public virtual void OnExit() {}
        protected virtual void Tick() {}
        protected Ray GetAimRay() => new Ray(characterBody.corePosition, Vector3.up);
        protected float VisibleDistance(Ray ray, float distance) => Math.Min(wall, distance);
        protected TeamIndex GetTeam() => characterBody.teamComponent.teamIndex;
        protected DamageSource HitType(DamageSource source) => source;
        /* enemy filter */
    }
    /* states */
}
