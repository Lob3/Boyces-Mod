using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = SimWorld;

// The real controller runs against a mock network, health, motor input and AI.
// Deliberately leave destroyed bodies alive until the next frame like Unity.
public static class DoubleTeamTests
{
    static int checks;
    static void Check(bool ok, string why) { ++checks; if (!ok) throw new Exception(why); }
    static bool Near(float x, float y) => Math.Abs(x-y)<.0001f;

    internal static void Run(object c, string method = "FixedUpdate", int count = 1)
    {
        var action = c.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
        while (count-- > 0) action.Invoke(c, null);
    }

    static DoubleTeamPower Controller(CharacterBody owner)
    {
        var c = new DoubleTeamPower { body = owner };
        Run(c, "OnEnable");
        return c;
    }

    static BaseAI Monster(float distance, CharacterBody target, TeamIndex team = TeamIndex.Monster)
    {
        var ai = new BaseAI();
        ai.body.transform.position = Vector3.forward * distance;
        ai.currentEnemy.gameObject = target;
        CharacterMaster.readOnlyInstancesList.Add(new CharacterMaster { teamIndex = team, AiComponents = new[] { ai } });
        return ai;
    }

    static void Combat(CharacterBody owner, CharacterBody echo)
    {
        var bodies = CharacterBody.readOnlyInstancesList;
        CharacterBody Enemy(float distance)
        {
            var victim = new CharacterBody();
            victim.teamComponent.teamIndex = TeamIndex.Monster;
            victim.transform.position = echo.aimOrigin + Vector3.forward * distance;
            bodies.Add(victim);
            return victim;
        }
        bodies.Add(owner);
        bodies.Add(echo);
        Enemy(3).teamComponent.teamIndex = TeamIndex.Neutral;
        Enemy(4).isPlayerControlled = true;
        Enemy(5).healthComponent.alive = false;
        Enemy(6).AddBuff(DLC3Content.Buffs.Untargetable);
        Physics.blocked = Enemy(7).corePosition;
        Enemy(100);
        Run(echo.combat, count:15);
        Check(echo.weapon.pending == null, "Fired at invalid or obstructed target");
        Enemy(26);
        var victim = Enemy(21);
        Run(echo.combat, count:15);
        var state = echo.weapon.pending;
        Check(state != null && state.Caster == owner && state.Victim == victim, "Wrong throw target or credit");
        echo.weapon.pending = null;
        state.characterBody = echo;
        state.isAuthority = true;
        state.OnEnter();
        var volley = echo.volley;
        Check(state.cast == "WaterShuriken" && volley.held && !volley.super && volley.credit == owner &&
            Near(volley.proc, .1f), "Wrong animation, credit, variant or proc");
        var packet = new NetworkWriter();
        state.OnSerialize(packet);
        state.Step(.11f);
        Check(volley.thrown == 0, "Early release");
        owner.damage = 50;
        victim.transform.position += Vector3.up * 7;
        state.Step(.12f);
        state.Step(.3f);
        state.OnExit();
        Check(volley.thrown == 1 && volley.crit && owner.crits == 1 && echo.crits == 0 &&
            Near(volley.damage, 50*WaterShuriken.PrimaryDamage*.1f) &&
            Vector3.Dot(volley.direction, (victim.corePosition-echo.aimOrigin).normalized) > .999f,
            "Normal primary scaling, aim or crit owner");
        Run(echo.combat, count:15);
        Check(echo.weapon.pending == null, "Repeated throw without delay");
        Run(echo.combat, count:42);
        var interrupted = echo.weapon.pending;
        Check(interrupted != null, "Decoy did not repeat throws");
        interrupted.characterBody = echo;
        interrupted.OnEnter();
        interrupted.OnExit();
        Check(!volley.held && volley.thrown == 1, "Interrupted charge leaked");

        NetworkServer.active = false;
        echo.weapon.pending = null;
        Run(echo.combat, count:90);
        Check(echo.weapon.pending == null, "Replica chose its own attack");
        var remote = new DecoyShuriken { characterBody = new CharacterBody() };
        remote.OnDeserialize(new NetworkReader(packet));
        remote.OnEnter();
        remote.Step(.13f);
        remote.OnExit();
        var cosmetic = remote.characterBody.volley;
        Check(remote.Victim == victim && cosmetic.thrown == 1 && cosmetic.damage == 0 && !cosmetic.crit,
            "Missing replica projectile or client applied damage");
        NetworkServer.active = true;
        bodies.Clear();
    }

    public static string Verify()
    {
        var owner = new CharacterBody();
        var friend = new CharacterBody();
        var controller = Controller(owner);
        var enemy = Monster(15, owner);
        var far = Monster(180, owner);
        var bystander = Monster(180, friend);
        var ally = Monster(4, friend, TeamIndex.Player);
        var neutral = Monster(4, friend, TeamIndex.Neutral);
        var close = Monster(8, friend);
        var clones = NetworkServer.spawned;

        controller.Begin();
        Check(clones.Count == 0 && owner.moveSpeed == 8 && enemy.target == owner, "Client created game state");
        NetworkServer.active = true;
        controller.Begin();
        Check(clones.Count == 1 && owner.moveSpeed == 12 && owner.hidden, "Activation");
        Check(clones.Contains(enemy.target) && clones.Contains(far.target) && clones.Contains(close.target), "Initial aggro");
        Check(bystander.target == friend && ally.target == friend && neutral.target == friend, "Team/range filters");
        var original = clones[0].inputBank.moveVector;
        var directions = new HashSet<Vector3> { original };
        for (int tick = 1; tick <= 34; ++tick)
        {
            int before = clones.Count;
            Run(controller);
            Check(clones.Count == 1 + (int)((tick*.02f+.0001f)/.075f), "Wrong stagger at tick " + tick);
            if (clones.Count > before) directions.Add(clones[before].inputBank.moveVector);
        }
        Check(StormFX.pops == 10, "Missing arrival effects");
        foreach (var echo in clones)
        {
            Check(echo.teamComponent.teamIndex == TeamIndex.Player && !echo.ash, "Clone form/team");
            Check(echo.combat.Caster == owner && Near(echo.moveSpeed, 12), "Initial speed or ownership");
        }
        Check(directions.Count == 10, "Copies failed to fan out");
        Check((original - clones[0].inputBank.moveVector).magnitude > .15f, "No course change");
        owner.baseSpeed = 11*1.45f;
        owner.characterMotor.penalty = .9f;
        owner.Refresh();
        Run(controller);
        foreach (var echo in clones) echo.Refresh();
        Check(clones.TrueForAll(c => Near(c.moveSpeed, 11*1.45f*1.5f*.9f) &&
            c.acceleration == owner.acceleration), "Sprint, item and motor modifiers lost");
        owner.baseSpeed = 8;
        owner.characterMotor.penalty = 1;
        owner.Refresh();
        Run(controller);
        Check(clones.TrueForAll(c => Near(c.moveSpeed, 12)), "Stale sprint or repeated multiplication");
        Combat(owner, clones[0]);
        var late = Monster(18, null);
        var natural = Monster(18, clones[2]);
        owner.AddBuff(SurvivorPack.BondBuff);
        enemy.target.healthComponent.alive = false;
        far.currentEnemy.gameObject = owner;
        Run(controller);
        Check(clones.Count == 9 && clones.Contains(enemy.target) && clones.Contains(far.target) &&
            clones.Contains(late.target), "Dead, retargeting or arriving enemy");
        Check(clones.TrueForAll(c => c.ash), "No Ash transition");
        owner.RemoveBuff(SurvivorPack.BondBuff);
        Run(controller, count: 349-34-2-1);
        Check(clones.Count == 9 && clones.TrueForAll(c => !c.ash) && owner.hidden, "Early expiry or stale Ash skin");
        Run(controller);
        Check(clones.Count == 0 && !owner.hidden && owner.moveSpeed == 8 &&
            enemy.target == owner && far.target == owner && close.target == friend && natural.target == null,
            "Seven-second cleanup");

        owner.AddBuff(SurvivorPack.BondBuff);
        controller.Begin();
        Run(controller, count:34);
        Check(clones.Count == 10 && clones.TrueForAll(c => c.ash), "Cast while transformed");
        foreach (var echo in clones) echo.healthComponent.alive = false;
        Run(controller);
        Check(clones.Count == 0 && owner.moveSpeed == 8 && !owner.hidden && enemy.target == owner, "Last clone death");

        controller.Begin();
        var early = clones[0];
        early.healthComponent.alive = false;
        Run(controller, count:3);
        early.Refresh();
        Check(owner.hidden && owner.moveSpeed == 12 && clones.Count == 0 && enemy.target == null &&
            early.moveSpeed == 8, "First casualty cancelled remaining arrivals, retained speed or aggro");
        Run(controller);
        Check(clones.Count == 1 && clones.Contains(enemy.target), "Second arrival lost after early death");
        clones[0].healthComponent.alive = false;
        Run(controller, count:30);
        Check(clones.Count == 8 && clones.Contains(enemy.target), "Early casualties changed wave size");
        Run(controller, count:316);
        Check(clones.Count == 0 && !owner.hidden, "Late arrival extended lifetime");

        owner.AddBuff(DLC3Content.Buffs.Untargetable);
        controller.Begin();
        Run(controller, count:10);
        controller.Begin();
        Check(clones.Count == 1 && owner.moveSpeed == 12, "Recast stacked copies or speed");
        Run(controller, "OnDisable");
        Check(clones.Count == 0 && owner.hidden && owner.moveSpeed == 8, "Disabled owner or external untargetability");
        owner.RemoveBuff(DLC3Content.Buffs.Untargetable);

        controller = Controller(owner);
        enemy.currentEnemy.gameObject = owner;
        controller.Begin();
        var first = enemy.target;
        var second = Controller(friend);
        second.Begin();
        Run(controller, count:34);
        Run(second, count:34);
        Check(clones.Count == 20 && enemy.target == first, "Co-op groups stole each other's living clones");
        owner.healthComponent.alive = false;
        Run(controller);
        Run(second);
        Check(clones.Count == 10 && clones.Contains(enemy.target) && !owner.hidden, "Dead caster cleanup");
        Run(second, "OnDisable");
        Check(clones.Count == 0 && !friend.hidden, "Second controller cleanup");
        return $"{checks} Double Team checks passed for stagger, speed, retargeting, throws, expiry and co-op simulation.";
    }
}

/* DoubleTeamPower */
/* DecoyCombat */
/* DecoyShuriken */

public class LiveObject
{
    public static implicit operator bool(LiveObject item) => item != null;
}
public class MonoBehaviour
{
    public CharacterBody body;
    public CharacterBody gameObject => body;
    public T GetComponent<T>() where T : class => body as T;
}
public static class Time { public const float fixedDeltaTime = .02f; }
public static class DoubleTeam { public static readonly CharacterBody Prefab = new CharacterBody { bodyIndex = 42 }; }
public static class SurvivorPack { public const int DoubleBuff = 1, BondBuff = 2; }
public static class DLC3Content { public static class Buffs { public const int Untargetable = 3; } }
public enum VisibilityLevel { Untargetable, Revealed, Visible }
public enum TeamIndex { Neutral, Player, Monster }
public struct TeamMask
{
    public static TeamMask GetEnemyTeams(TeamIndex _) => new TeamMask();
    public bool HasTeam(TeamIndex team) => team == TeamIndex.Monster;
}
public class CharacterBody : LiveObject
{
    public static readonly List<CharacterBody> readOnlyInstancesList = new List<CharacterBody>();
    public class Health : LiveObject { public bool alive = true; }
    public class Bank { public Vector3 moveVector, aimDirection; }
    public class Motor : LiveObject
    {
        public CharacterBody body;
        public bool isGrounded = true;
        public float penalty = 1;
        public float walkSpeed => body.moveSpeed * penalty;
    }
    public class Position { public Vector3 position = Vector3.up, forward = Vector3.forward; }
    public class Team : LiveObject { public TeamIndex teamIndex = TeamIndex.Player; }
    public CharacterBody()
    {
        characterMotor.body = this;
        combat.body = this;
    }
    public readonly DecoyCombat combat = new DecoyCombat();
    public readonly TorrentVolley volley = new TorrentVolley();
    public readonly EntityStateMachine weapon = new EntityStateMachine();
    public bool shouldAim, isPlayerControlled;
    public int crits;
    public bool RollCrit() { ++crits; return true; }
    public T GetComponent<T>() where T : class => (this as T) ?? (combat as T) ?? (volley as T);
    public Vector3 aimOrigin => transform.position;
    public Vector3 corePosition => transform.position;
    public float damage = 10, baseSpeed = 8;
    public float acceleration { get; private set; } = 95;
    public readonly Health healthComponent = new Health();
    public readonly Bank inputBank = new Bank();
    public readonly Motor characterMotor = new Motor();
    public readonly Position transform = new Position();
    public readonly Team teamComponent = new Team();
    public CharacterBody gameObject => this;
    public int bodyIndex = 1;
    public float height = 2, radius = .5f;
    public Vector3 footPosition => transform.position - Vector3.up;
    public event Action<CharacterBody> onRecalculateStats;
    public float moveSpeed { get; private set; } = 8;
    private readonly int[] buffs = new int[4];
    public void AddBuff(int key) { ++buffs[key]; Refresh(); }
    public void RemoveBuff(int key) { if (--buffs[key] < 0) throw new Exception("Unbalanced buff"); Refresh(); }
    public void Refresh() { moveSpeed = baseSpeed; acceleration = baseSpeed*12f; onRecalculateStats?.Invoke(this); }
    public bool HasBuff(int key) => buffs[key] > 0;
    public bool hidden => HasBuff(DLC3Content.Buffs.Untargetable);
    public bool ash => HasBuff(SurvivorPack.BondBuff);
    public VisibilityLevel GetVisibilityLevel(CharacterBody _) => hidden ? VisibilityLevel.Untargetable : VisibilityLevel.Visible;
}
public class CharacterMaster : LiveObject
{
    public static readonly List<CharacterMaster> readOnlyInstancesList = new List<CharacterMaster>();
    public TeamIndex teamIndex;
    public BaseAI[] AiComponents;
}
public class BaseAI : LiveObject
{
    public class Target
    {
        public CharacterBody gameObject;
        public CharacterBody characterBody => gameObject;
        public void Reset() { gameObject = null; }
        public void Update() { }
    }
    public readonly Target currentEnemy = new Target();
    public CharacterBody target => currentEnemy.characterBody;
    public readonly CharacterBody body = new CharacterBody();
    public float enemyAttention, enemyAttentionDuration = 5;
}
public static class NetworkServer
{
    public static bool active;
    public static readonly List<CharacterBody> spawned = new List<CharacterBody>();
    public static void Spawn(CharacterBody echo) { spawned.Add(echo); DoubleTeamTests.Run(echo.combat, "Start"); }
    public static void Destroy(CharacterBody echo) { if (!spawned.Remove(echo)) throw new Exception("Double destroy"); }
}
public class LayerIndex { public static readonly LayerIndex world = new LayerIndex(); public int mask = 1; }
public enum QueryTriggerInteraction { Ignore }
public struct Quaternion { public static Quaternion LookRotation(Vector3 _) => default; }
public static class SimWorld
{
    public static CharacterBody Instantiate(CharacterBody source, Vector3 position, Quaternion rotation)
    {
        var echo = new CharacterBody { bodyIndex = source.bodyIndex };
        echo.transform.position = position;
        echo.teamComponent.teamIndex = TeamIndex.Neutral;
        return echo;
    }
}
public static class Physics
{
    public static Vector3 blocked;
    public static bool Linecast(Vector3 a, Vector3 b, int mask, QueryTriggerInteraction ignore) => b == blocked;
    public struct Hit { public float distance; public Vector3 point, normal; }
    public static bool SphereCast(Vector3 p, float r, Vector3 d, out Hit hit, float l, int mask, QueryTriggerInteraction ignore)
    {
        hit = default;
        return false;
    }
    public static bool Raycast(Vector3 p, Vector3 d, float l, int mask, QueryTriggerInteraction ignore) => d.y < 0;
    public static bool Raycast(Vector3 p, Vector3 d, out Hit hit, float l, int mask, QueryTriggerInteraction ignore)
    {
        hit = new Hit { point = p - Vector3.up * p.y, normal = Vector3.up };
        return d.y < 0;
    }
}

public static class WaterShuriken { /* PrimaryDamage */ }
public enum DamageSource { Primary }
public static class StormFX
{
    public static int pops;
    public static void Impact(Vector3 point, float radius) => ++pops;
}
public class EntityStateMachine : LiveObject
{
    public DecoyShuriken pending;
    public static EntityStateMachine FindByCustomName(CharacterBody obj, string name) =>
        name == "Weapon" ? obj.weapon : null;
    public bool IsInMainState() => true;
    public bool HasPendingState() => pending != null;
    public void SetNextState(DecoyShuriken skill) { pending = skill; }
}
public class NetworkWriter
{
    public CharacterBody target;
    public Vector3 focus;
    public void Write(CharacterBody obj) { target = obj; }
    public void Write(Vector3 value) { focus = value; }
}
public class NetworkReader
{
    private readonly NetworkWriter data;
    public NetworkReader(NetworkWriter packet) { data = packet; }
    public CharacterBody ReadGameObject() => data.target;
    public Vector3 ReadVector3() => data.focus;
}
public abstract class StormSkill
{
    public CharacterBody characterBody;
    protected CharacterBody.Health healthComponent => characterBody.healthComponent;
    protected CharacterBody.Bank inputBank => characterBody.inputBank;
    protected object rig;
    public bool isAuthority;
    public string cast;
    protected float fixedAge;
    protected abstract string Move { get; }
    protected abstract float Seconds { get; }
    public virtual void OnEnter() { cast = Move; }
    public virtual void OnExit() {}
    public virtual void OnSerialize(NetworkWriter writer) {}
    public virtual void OnDeserialize(NetworkReader reader) {}
    protected abstract void Tick();
    public void Step(float age) { fixedAge = age; Tick(); }
    protected static DamageSource HitType(DamageSource source) => source;
}
public class TorrentVolley : LiveObject
{
    public class Star { public Vector3 direction; }
    public bool held, super, crit;
    public int thrown;
    public float damage, proc;
    public Vector3 direction;
    public CharacterBody credit;
    public Star Gather(object rig, Ray aim, bool special, float windup, CharacterBody caster, float coefficient)
    {
        credit = caster;
        held = true;
        super = special;
        proc = coefficient;
        return new Star();
    }
    public void Throw(Star star, Ray aim, float amount, bool critical, DamageSource source)
    {
        ++thrown;
        held = false;
        damage = amount;
        crit = critical;
        direction = aim.direction;
    }
    public void Cancel(Star star) { held = false; }
}
