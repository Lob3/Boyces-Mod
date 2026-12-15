using System.Reflection;
using UnityEngine;
using SkyTrio;
/* rules */

public static class AgilityTests
{
    static int checks;
    static readonly Vector3 forward = Vector3.forward, right = Vector3.right,
        up = Vector3.up, pitched = new Vector3(0, .8f, .6f);

    static void Check(bool ok, string why)
    {
        ++checks;
        if (!ok) throw new Exception(why);
    }

    static bool Near(float a, float b) => Math.Abs(a-b) < .001f;
    static bool Near(Vector3 a, Vector3 b) => (a-b).magnitude < .001f;

    static void Listener(AgilityPower power, string method)
    {
        typeof(AgilityPower).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(power, null);
    }

    static Agility Cast(Vector3 move = default, Vector3? aim = null, bool ground = true,
        float speed = 7.5f, float wall = 100, bool server = true, bool authority = true,
        CharacterBody reuse = null)
    {
        NetworkServer.active = server;
        Physics.wall = wall;
        Physics.casts = 0;
        var state = new Agility { isAuthority = authority, aim = aim ?? pitched };
        state.inputBank.moveVector = move;
        state.characterMotor.isGrounded = ground;
        if (reuse == null)
        {
            var body = state.characterBody;
            body.power = new AgilityPower { body = body };
            Listener(body.power, "OnEnable");
            body.baseSpeed = speed;
            body.Refresh();
        }
        else state.characterBody = reuse;
        state.OnEnter();
        return state;
    }

    static Vector3 End(Agility state, float hz = 50)
    {
        int step = 0;
        do { state.Step(++step / hz); } while (state.fixedAge < state.length);
        return state.characterBody.corePosition;
    }

    static void Direction()
    {
        Check(Near(End(Cast()), 14*forward), "ground tap uses horizontal aim");
        Check(Near(End(Cast(right)), 14*right), "ground strafe overrides aim");
        Check(Near(End(Cast(-forward+up)), -14*forward), "ground backpedal discards pitch");
        Check(Near(Agility.Heading(default, up, true, right), right), "vertical camera uses facing");
        Check(Near(Agility.Heading(default, default, true, default), forward), "degenerate aim and facing");
        Check(Near(End(Cast(ground:false)), 14*pitched), "flight tap follows pitch");
        Check(Near(End(Cast(forward, up, false)), 14*up), "vertical flight");
        Check(Near(End(Cast(-forward, ground:false)), -14*pitched), "backward flight");
        Check(Near(End(Cast(right, ground:false)), 14*right), "flight strafe");
        Check(Near(End(Cast(forward+right, ground:false)), 14*(right+pitched).normalized), "diagonal flight");
        Check(Near(End(Cast(right-up, ground:false)), 14*(right-up).normalized), "manual descent input");
    }

    static void Travel()
    {
        foreach (float hz in new[] { 20f, 30f, 50f, 60f, 144f })
        {
            var state = Cast();
            Check(Near(End(state, hz), 14*forward), "distance drift at " + hz + "Hz");
            var body = state.characterBody;
            Check(body.grants == 1 && body.grantedAt >= Balance.AgilityBurst &&
                body.grantedAt < Balance.AgilityBurst + 1/hz + .0001f, "boost timing at " + hz + "Hz");
            Check(Near(End(Cast(speed:90), hz), 24*forward), "high speed cap");
            Check(Near(End(Cast(speed:90, wall:6), hz), (6-.465f-.08f)*forward), "capsule clearance");
            Check(Near(End(Cast(wall:.48f), hz), Vector3.zero), "flush wall");
        }
        var hurtling = Cast(wall:1.5f);
        hurtling.Step(.05f);
        var contact = hurtling.characterBody.corePosition;
        Physics.wall = 100;
        hurtling.Step(.25f);
        Check(contact.z > 0 && contact.z < 1 && Near(contact, hurtling.characterBody.corePosition),
            "dash restarted after obstacle moved");
        Check(Near(End(Cast(speed:0)), Vector3.zero), "rooted character moved");
        var mid = Cast();
        mid.Step(.08f);
        var before = mid.characterBody.corePosition;
        mid.characterBody.baseSpeed = 0;
        mid.Step(.2f);
        mid.Step(.3f);
        Check(before.z > 0 && Near(before, mid.characterBody.corePosition) && mid.characterBody.moveSpeed == 0,
            "root applied mid-dash");
    }

    static void Boost()
    {
        var state = Cast();
        var body = state.characterBody;
        state.Step(Balance.AgilityBurst-.001f);
        Check(body.grants == 0 && Near(body.moveSpeed, 7.5f), "speed applied before dash finished");
        state.Step(Balance.AgilityBurst);
        Check(body.grants == 1 && Near(body.corePosition.z, 14) && Near(body.moveSpeed, 12.75f),
            "boost must start at end of dash");
        state.Step(state.length);
        Check(body.grants == 1 && Near(body.expires-body.grantedAt, 6), "exactly one six-second boost");
        body.baseSpeed = 10;
        body.Refresh();
        body.Refresh();
        Check(Near(body.moveSpeed, 17), "recalculation compounded speed or lost item modifiers");
        body.now = body.expires-.01f;
        body.Refresh();
        Check(Near(body.moveSpeed, 17), "early boost expiry");
        body.now = body.expires;
        body.Refresh();
        Check(Near(body.moveSpeed, 10), "boost did not expire");

        state = Cast();
        End(state);
        body = state.characterBody;
        var second = Cast(reuse:body);
        End(second);
        Check(body.grants == 2 && Near(body.moveSpeed, 12.75f), "refresh stacked speed");
        Listener(body.power, "OnDisable");
        body.Refresh();
        Check(Near(body.moveSpeed, 7.5f), "disabled listener still changes speed");
    }

    static void Replication()
    {
        var client = Cast(server:false);
        Check(Near(End(client), 14*forward) && client.characterBody.grants == 0, "client authority movement");
        client.characterBody.expires = 6;
        client.characterBody.Refresh();
        Check(Near(client.characterBody.moveSpeed, 12.75f), "replicated buff not applied by client");
        var observer = Cast(server:false, authority:false);
        Check(Near(End(observer), Vector3.zero) && observer.characterBody.grants == 0 && Physics.casts == 0,
            "remote replica moved or wrote a buff");
        var host = Cast(authority:false);
        Check(Near(End(host), Vector3.zero) && host.characterBody.grants == 1 && Physics.casts == 0,
            "server must grant buff for remote player without driving their motor");
    }

    public static string Run()
    {
        Direction();
        Travel();
        Boost();
        Replication();
        var body = new CharacterBody { baseSpeed=10, isSprinting=true };
        Listener(new AgilityPower { body=body },"OnEnable");
        body.Refresh();
        Check(Near(body.moveSpeed,10f),"Leave grounded sprint alone");
        body.inFlight=true;
        body.Refresh();
        Check(Near(body.moveSpeed,11.2f),"Only increase flight sprint by 12%");
        body.expires=2;
        body.Refresh();
        Check(Near(body.moveSpeed,19.04f),"Agility multiplies flight sprint once");
        body.isSprinting=false;
        body.Refresh();
        Check(Near(body.moveSpeed,17f),"Return to Agility pace when sprint stops");
        return $"{checks} Agility checks passed with simulated collisions, buff timing and network roles.";
    }

    /* Agility */
    /* AgilityPower */

    public class Obj { public static implicit operator bool(Obj o) => o != null; }
    public class MonoBehaviour
    {
        public CharacterBody body;
        public T GetComponent<T>() where T : class => body as T;
    }
    public class CharacterBody : Obj
    {
        public AgilityPower power;
        public Vector3 corePosition, forward = Vector3.forward;
        public CharacterBody transform => this;
        public float radius = .5f, baseSpeed, now, grantedAt, expires;
        public float moveSpeed { get; private set; }
        public bool isSprinting,inFlight;
        public int grants;
        public event Action<CharacterBody> onRecalculateStats;
        public void Refresh() { moveSpeed = baseSpeed; onRecalculateStats?.Invoke(this); }
        public bool HasBuff(int id) => id == SurvivorPack.FlightIcon ? inFlight : id == SurvivorPack.AgilityBuff && now < expires;
        public void AddTimedBuff(int id, float seconds)
        {
            if (!NetworkServer.active || id != SurvivorPack.AgilityBuff) throw new Exception("Invalid buff grant");
            ++grants;
            grantedAt = now;
            // The game's nonstacking buff renews its timer on subsequent uses.
            expires = now + seconds;
            Refresh();
        }
    }
    public class Motor : Obj
    {
        public bool isGrounded;
        public Vector3 pending;
        public void AddDisplacement(Vector3 delta) => pending += delta;
    }
    public class Input : Obj { public Vector3 moveVector; }
    public abstract class StormSkill
    {
        public bool isAuthority;
        public float fixedAge;
        private float started;
        public CharacterBody characterBody = new CharacterBody();
        public readonly Motor characterMotor = new Motor();
        public readonly Input inputBank = new Input();
        public object gameObject = new object();
        public Vector3 aim;
        public float length => Seconds;
        protected abstract string Move { get; }
        protected abstract float Seconds { get; }
        protected Ray GetAimRay() => new Ray(characterBody.corePosition,aim);
        public virtual void OnEnter() { started = characterBody.now; }
        protected virtual void Tick() { }
        public void Step(float age)
        {
            fixedAge = age;
            characterBody.now = started+age;
            characterBody.Refresh();
            Tick();
            characterBody.corePosition += characterMotor.pending;
            characterMotor.pending = Vector3.zero;
        }
    }
    public enum QueryTriggerInteraction { Ignore }
    public class LayerIndex { public static LayerIndex world = new LayerIndex(); public int mask = 1; }
    public static class Physics
    {
        public struct Hit { public float distance; }
        public static int casts;
        public static float wall;
        public static bool SphereCast(Vector3 origin, float radius, Vector3 dir, out Hit hit, float range,
            int mask, QueryTriggerInteraction trigger)
        {
            ++casts;
            // Flat z-plane. Stop when the moving sphere's edge reaches it.
            float gap = dir.z > 0 ? Math.Max(0, (wall-origin.z-radius)/dir.z) : float.PositiveInfinity;
            hit = new Hit { distance = gap };
            return gap <= range;
        }
    }
    public static class SurvivorPack { public const int AgilityBuff = 1, FlightIcon = 2; }
    public static class NetworkServer { public static bool active; }
    public static class Util { public static void PlaySound(string name, object obj) {} }
    public static class StormFX
    {
        public static void Gust(Vector3 pos) {}
        public static void Slipstream(Vector3 from, Vector3 to, bool boosted) {}
    }
}
