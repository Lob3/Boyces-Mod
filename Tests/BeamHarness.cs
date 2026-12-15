using System.Collections.Generic;
using UnityEngine;
using SkyTrio;
/* rules */

public static class BeamTests
{
    private static int checks;
    private static void Verify(bool ok, string label)
    {
        if (!ok) throw new System.Exception(label);
        checks++;
    }

    private static void Cast(HyperBeam state, float speed, float step, float stop = 99f,
        bool authority = true, bool blocked = false)
    {
        state.attackSpeedStat = speed;
        state.isAuthority = authority;
        state.OnEnter();
        bool pulse = state is DragonPulse; float sustain = pulse ? 1.2f : 4.5f; int hits = pulse ? 6 : 23;
        float charge = (pulse ? .24f : .65f) / Mathf.Clamp(speed, .6f, 2.5f);
        Verify(Mathf.Abs(state.duration - charge - sustain) < .0001f, "attack speed changes only the charge");
        Verify(state.Charging && state.shots.Count == 0, "charge starts without damage");
        for (int i = 1; ; i++)
        {
            float t = Mathf.Min(i * step, Mathf.Min(stop, state.duration));
            state.aim = t < charge + sustain * .5f ? Vector3.forward : Vector3.up;
            state.rig.mouth.position = Vector3.right * (.3f + .1f * t);
            state.wall = blocked && t < charge + .8f;
            state.Advance(t);
            if (t >= stop || t >= state.duration) break;
        }
        state.OnExit();
        Verify(!state.Charging && !state.active && state.rig.ended, "exit clears charge, laser and pose");
        Verify(state.starts == (stop < charge ? 0 : 1), "one laser per completed charge");
        float interval = sustain / hits;
        int count = authority ? Mathf.Clamp((int)((stop - charge) / interval + .5f), 0, hits) : 0;
        int skipped = blocked ? 4 : 0;
        Verify(state.shots.Count == count - skipped, "correct hit count, no banked damage");
        float proc = 0, damage = 0;
        for (int i = 0; i < state.shots.Count; i++)
        {
            var shot = state.shots[i];
            float due = charge + (i + skipped + .5f) * interval;
            Verify(shot.time >= due - .0001f && shot.time <= due + step + .0001f, "pulse schedule");
            Verify(shot.damageType == (pulse || state is SecondaryBeam ? DamageSource.Secondary : DamageSource.Special), "slot");
            Verify(shot.damage == 2f * state.damageStat, "200% per pulse");
            Verify(Mathf.Abs(shot.origin.x - .3f - .1f * shot.time) < .0001f, "follow moving mouth");
            var aim = shot.time < charge + sustain * .5f ? Vector3.forward : Vector3.up;
            Verify(Vector3.Dot(shot.aimVector, aim) > .99f && shot.aimVector.x < 0f, "re-aim from mouth");
            Verify(shot.maxDistance == 12f, "intervening terrain clips the beam");
            damage += shot.damage;
            proc += shot.procCoefficient;
        }
        if (state.shots.Count == hits)
            Verify(Mathf.Abs(proc - 1f) < .0001f && damage == state.damageStat * (hits*2f), "full cast budget");
    }

    public static string Run()
    {
        Cast(new HyperBeam(), 1f, .02f);
        Cast(new SecondaryBeam(), 3f, .016f);
        Cast(new HyperBeam(), .1f, .31f);
        Cast(new SecondaryBeam(), 1f, .02f, stop: .3f);
        Cast(new HyperBeam(), 1f, .02f, stop: 1.65f);
        Cast(new SecondaryBeam(), 1f, .02f, authority: false);
        Cast(new HyperBeam(), 1f, .02f, blocked: true);
        Cast(new DragonPulse(),1,.02f);
        Cast(new DragonPulse(),2,.016f);
        Cast(new DragonPulse(),1,.02f,blocked:true);
        Cast(new DragonPulse(),1,.02f,authority:false);
        Cast(new DragonPulse(),1,.02f,stop:.15f);
        BuildMesh(false,true).Validate();
        BuildMesh(true,true).Validate();
        BuildMesh(false).Validate();
        BuildMesh(true).Validate();
        return $"{checks} Hyper Beam and Dragon Pulse checks passed with simulated terrain, timing and mesh buffers.";
    }

    public class Obj { public static implicit operator bool(Obj obj) => obj != null; }
    public class Transform : Obj { public Vector3 position; }
    public class Body : Obj
    {
        public Transform mouth = new Transform(), transform = new Transform(), aimOriginTransform = new Transform();
        public bool ended;
        public void EndBeam() => ended = true;
    }
    public enum DamageSource { Secondary, Special }
    public class LayerIndex
    {
        public static LayerIndex entityPrecise = new LayerIndex(), world = new LayerIndex();
        public int mask = 1;
    }
    public class BulletAttack
    {
        public StormSkill owner, weapon;
        public Vector3 origin, aimVector;
        public uint bulletCount;
        public float minSpread, maxSpread, radius, maxDistance, damage, procCoefficient, force, time;
        public int hitMask, stopperMask;
        public bool smartCollision, isCrit;
        public DamageSource damageType;
        public enum FalloffModel { None }
        public FalloffModel falloffModel;
        public void Fire() { time = owner.fixedAge; owner.shots.Add(this); }
    }
    public static class StormFX { public static void Charge(HyperBeam b, float duration) { } }
    public static class Util { public static void PlaySound(string name, object obj) { } }
    public class HyperBeamLaser : Obj
    {
        public HyperBeam owner;
        public static HyperBeamLaser Begin(HyperBeam b)
        {
            b.starts++;
            b.active = true;
            return new HyperBeamLaser { owner = b };
        }
        public void Stop() => owner.active = false;
    }
    public abstract class StormSkill
    {
        public Body characterBody = new Body(), rig = new Body();
        public Vector3 aim;
        public float attackSpeedStat, duration, fixedAge, damageStat = 15;
        public bool isAuthority, active, wall;
        public int starts;
        public List<BulletAttack> shots = new List<BulletAttack>();
        protected StormSkill gameObject => this;
        protected Vector3 Muzzle => rig.mouth.position;
        protected abstract string Move { get; }
        protected abstract float Seconds { get; }
        protected abstract void Tick();
        public virtual void OnEnter() { duration = Seconds; }
        public virtual void OnExit() { }
        public void Advance(float t) { fixedAge = t; Tick(); }
        protected Ray GetAimRay() => new Ray(Vector3.zero, aim);
        protected bool RollCrit() => false;
        protected DamageSource HitType(DamageSource source) => source;
        protected float VisibleDistance(Ray ray, float range) => ray.origin == Vector3.zero
            ? (wall && range < 1f ? 0f : Mathf.Min(range, 40f)) : Mathf.Min(range, 12f);
    }
    /* HyperBeam */
    /* SecondaryBeam */
    /* DragonPulse */

    private class Mesh
    {
        public string name;
        private List<Vector3> points;
        private List<int> triangles;
        public void SetVertices(List<Vector3> v) => points = v;
        public void SetColors(List<Color32> c) => Verify(c.Count == points.Count, "vertex colours");
        public void SetUVs(int channel, List<Vector2> uv) => Verify(uv.Count == points.Count, "UVs");
        public void SetTriangles(List<int> t, int submesh) => triangles = t;
        public void Validate()
        {
            Verify(triangles.Count >= 24 * 3, name + " geometry");
            for (int i = 0; i < triangles.Count; i += 3)
            {
                var a = points[triangles[i]];
                var b = points[triangles[i + 1]];
                var c = points[triangles[i + 2]];
                Verify(Vector3.Cross(b - a, c - a).sqrMagnitude > 1e-9f, name + " non-degenerate face");
            }
            foreach (var v in points) Verify(v.z >= 0 && v.z <= 1f, name + " within beam length");
        }
    }
    /* BuildMesh */
}
