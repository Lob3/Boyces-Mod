using UnityEngine;

public static class NinjaMainTests
{
    private static int checks;
    private static void Check(bool ok, string why)
    {
        ++checks;
        if (!ok) throw new System.Exception(why);
    }

    private static NinjaMain Enter(bool authority = true, bool withPower = true)
    {
        var state = new NinjaMain { isAuthority = authority };
        if (!withPower) state.characterBody.power = null;
        state.OnEnter();
        Check(state.baseEntries == 1, "Stock entry must run once");
        return state;
    }

    private static void Jump()
    {
        var state = Enter();
        var body = state.characterBody;
        var motor = state.characterMotor;
        Check(state.Jump(1.75f, 1.25f) && motor.jumpCount == 1, "Initial jump was lost");
        Check(state.horizontal == 1.75f && state.vertical == 1.25f, "Overrode stock jump multipliers");
        Check(body.view.flips == 0 && body.signals == 0, "Initial jump triggered the flip");

        state.acceptJump = false;
        Check(!state.Jump() && motor.jumpCount == 1 && body.view.flips == 0 && body.signals == 0,
            "Rejected second jump started the animation");
        state.acceptJump = true;
        Check(state.Jump() && motor.jumpCount == 2 && body.view.flips == 1, "Second jump did not trigger one local flip");
        Check(body.signals == 1 && body.lastBuff == SurvivorPack.FlipBuff.buffIndex &&
            Mathf.Abs(body.seconds-.27f) < .001f, "Missing or invalid observer signal");
        state.acceptJump = false;
        Check(!state.Jump() && body.signals == 1 && body.view.flips == 1, "Rejected input replayed the flip");
        state.acceptJump = true;
        Check(state.Jump(1.5f, 1.5f) && motor.jumpCount == 3 && state.horizontal == 1.5f &&
            state.vertical == 1.5f && body.view.flips == 1 && body.signals == 1,
            "Extra item jump suppressed, altered or replayed flip");

        motor.jumpCount = 0; // The motor lands.
        Check(state.Jump() && state.Jump() && body.signals == 2 && body.view.flips == 2, "Flip did not reset on landing");
        var observer = Enter(authority:false);
        observer.characterMotor.jumpCount = 1;
        Check(observer.Jump() && observer.characterBody.signals == 0 && observer.characterBody.view.flips == 0,
            "Network observer originated a second flip");
        var headless = Enter();
        headless.characterMotor.jumpCount = 1;
        headless.characterBody.view = null;
        Check(headless.Jump() && headless.characterBody.signals == 1, "Missing local model blocked the replicated flip");
    }

    private static void Movement()
    {
        var state = Enter();
        var body = state.characterBody;
        var motor = state.characterMotor;
        state.HandleMovements();
        Check(state.baseMoves == 1 && motor.moveDirection == Vector3.forward, "Normal movement was intercepted");
        body.power.Channeling = true;
        state.jumpPressed = true;
        for (int i = 0; i < 3; ++i)
        {
            motor.moveDirection = Vector3.right;
            motor.velocity = new Vector3(3, -4, 2);
            state.HandleMovements();
            Check(motor.moveDirection == Vector3.zero && motor.velocity == Vector3.zero,
                "Channel did not clear input and momentum");
        }
        Check(state.baseMoves == 1 && motor.jumpCount == 0 && body.signals == 0, "Jump or base movement leaked into channel");
        body.power.Channeling = false;
        state.HandleMovements();
        Check(state.baseMoves == 2 && motor.moveDirection == Vector3.forward && motor.jumpCount == 1,
            "Movement and jumping did not resume when the cinematic ended");

        var remote = Enter(authority:false);
        remote.characterBody.power.Channeling = true;
        remote.characterMotor.moveDirection = Vector3.left;
        remote.characterMotor.velocity = Vector3.up * 3;
        remote.HandleMovements();
        Check(remote.baseMoves == 0 && remote.characterMotor.moveDirection == Vector3.left &&
            remote.characterMotor.velocity == Vector3.up * 3, "Observer overwrote the authoritative motor");
        var absent = Enter(withPower:false);
        absent.HandleMovements();
        Check(absent.baseMoves == 1, "Missing BondPower blocked normal movement");
        var missingMotor = Enter();
        missingMotor.characterMotor = null;
        missingMotor.characterBody.power.Channeling = true;
        missingMotor.HandleMovements();
        Check(missingMotor.baseMoves == 0, "Missing motor did not preserve the channel lock");
    }

    public static string Verify()
    {
        Jump();
        Movement();
        return $"{checks} NinjaMain checks passed for jump acceptance, flip replication and Battle Bond movement lock.";
    }

    /* NinjaMain */

    public class UnityObject { public static implicit operator bool(UnityObject obj) => obj != null; }
    public class Motor : UnityObject
    {
        public int jumpCount;
        public Vector3 moveDirection, velocity;
    }
    public class BondPower : UnityObject { public bool Channeling; }
    public class Rig : UnityObject
    {
        public int flips;
        public void SecondJump() { ++flips; }
    }
    public static class FlightMain { public static Rig RigOf(Body body) => body.view; }
    public class Buff { public int buffIndex = 37; }
    public static class SurvivorPack { public static readonly Buff FlipBuff = new Buff(); }
    public class Body
    {
        public BondPower power = new BondPower();
        public Rig view = new Rig();
        public int signals, lastBuff;
        public float seconds;
        public T GetComponent<T>() where T : class => power as T;
        public void AddTimedBuffAuthority(int buff, float duration)
        {
            ++signals;
            lastBuff = buff;
            seconds = duration;
        }
    }
    public class GenericCharacterMain
    {
        public readonly Body characterBody = new Body();
        public Motor characterMotor = new Motor();
        public bool isAuthority, jumpPressed, acceptJump = true;
        public int baseEntries, baseMoves;
        public float horizontal, vertical;
        public virtual void OnEnter() { ++baseEntries; }
        public bool Jump(float h = 1, float v = 1) => TryPerformJump(h, v);
        protected virtual bool TryPerformJump(float h, float v)
        {
            if (!acceptJump) return false;
            horizontal = h;
            vertical = v;
            ++characterMotor.jumpCount;
            return true;
        }
        public virtual void HandleMovements()
        {
            ++baseMoves;
            characterMotor.moveDirection = Vector3.forward;
            if (jumpPressed) Jump();
        }
    }
}
