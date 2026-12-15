using System;
using System.Collections.Generic;
using UnityEngine;

public static class WaterTests
{
    /* StormSkill */
    /* WaterShuriken */
    /* SuperWaterShuriken */
    /* TorrentVolley */
    /* TorrentGeometry */
    /* StarLift */
    /* NinjaTransfer */
    /* NinjaMelee */
    /* Cut */
    /* AerialAce */

    public class Obj { public static implicit operator bool(Obj o)=>o!=null; }
    public class MonoBehaviour : Obj {
        public Obj gameObject=>this;
        public T GetComponent<T>() where T:class
            => player as T ?? volley as T ?? bond as T;
    }
    public class NetworkWriter {
        public Obj obj; public Vector3 dir;
        public void Write(Obj o)=>obj=o;
        public void Write(Vector3 d)=>dir=d;
    }
    public class NetworkReader {
        public NetworkWriter packet;
        public CharacterBody ReadGameObject()=>packet.obj as CharacterBody;
        public Vector3 ReadVector3()=>packet.dir;
    }
    public class Team : Obj { public TeamIndex teamIndex=TeamIndex.Monster; }
    public class TeamMask {
        public static TeamMask GetEnemyTeams(TeamIndex t)=>new TeamMask();
        public bool HasTeam(TeamIndex t)=>t==TeamIndex.Monster;
    }
    public enum TeamIndex {Neutral,Player,Monster}
    public class CharacterBody : MonoBehaviour {
        public static List<CharacterBody> readOnlyInstancesList=new List<CharacterBody>();
        public Team teamComponent=new Team();
        public Health healthComponent=new Health();
        public bool isPlayerControlled;
        public float radius=.5f, moveSpeed=8f;
        public Vector3 aimOrigin=>corePosition;
        public Vector3 corePosition;
        public CharacterBody() { healthComponent.body=this; readOnlyInstancesList.Add(this); }
        public new T GetComponent<T>() where T:class => this as T ?? base.GetComponent<T>();
    }
    public class Health : MonoBehaviour {
        public bool alive=true, reject;
        public CharacterBody body;
        public readonly List<DamageInfo> hits=new List<DamageInfo>();
        public void TakeDamage(DamageInfo d) { d.rejected=reject; hits.Add(d); }
    }
    public class HurtBox : Obj { public Health healthComponent; public int damageModifier; }
    public class Collider : Obj {
        public HurtBox box; public Vector3 center;
        public T GetComponent<T>() where T:class => box as T;
        public Vector3 ClosestPoint(Vector3 v)=>center;
    }
    public class LayerIndex {
        public int mask;
        public static LayerIndex world=new LayerIndex(), entityPrecise=new LayerIndex();
    }
    public struct Hit { public float distance; }
    public enum QueryTriggerInteraction { Ignore, Collide }
    public static class Physics {
        public static float wall;
        public static List<Collider> targets=new List<Collider>();
        public static bool Linecast(Vector3 a,Vector3 b,int mask,QueryTriggerInteraction q)
            => a.z < wall && b.z >= wall;
        public static bool Raycast(Vector3 p,Vector3 d,out Hit h,float length,int mask,QueryTriggerInteraction q)
            => SphereCast(p,0,d,out h,length,mask,q);
        public static bool Raycast(Ray r,out Hit h,float length,int mask,QueryTriggerInteraction q)
            => SphereCast(r.origin,0,r.direction,out h,length,mask,q);
        public static bool SphereCast(Vector3 p,float radius,Vector3 d,out Hit h,float length,int mask,QueryTriggerInteraction q)
        {
            h=new Hit {distance=d.z>0 ? (wall-p.z-radius)/d.z : float.PositiveInfinity};
            return h.distance>=0 && h.distance<=length;
        }
        public static Collider[] OverlapCapsule(Vector3 a,Vector3 b,float radius,int mask,QueryTriggerInteraction q)
        {
            var d=b-a;
            return targets.FindAll(c=>{
                float u=Mathf.Clamp01(Vector3.Dot(c.center-a,d)/Mathf.Max(.0001f,d.sqrMagnitude));
                return (c.center-a-u*d).magnitude<=radius;
            }).ToArray();
        }
        public static int OverlapCapsuleNonAlloc(Vector3 a,Vector3 b,float radius,Collider[] hits,int mask,QueryTriggerInteraction q)
        {
            var all=OverlapCapsule(a,b,radius,mask,q);
            int n=Math.Min(hits.Length,all.Length);
            Array.Copy(all,hits,n);
            return n;
        }
    }
    public enum DamageSource { Primary, Special, Secondary }
    public enum DamageType { Generic }
    public struct DamageTypeCombo {
        public DamageSource damageSource;
        public static implicit operator DamageTypeCombo(DamageType t)=>new DamageTypeCombo();
    }
    public class DamageInfo {
        public Obj attacker,inflictor;
        public DamageTypeCombo damageType;
        public float damage,procCoefficient;
        public bool crit,rejected;
        public HurtBox inflictedHurtbox;
        public Vector3 position,force;
        public void ModifyDamageInfo(int i){}
    }
    public class GlobalEventManager : Obj {
        public static GlobalEventManager instance;
        public int enemy,all;
        public void OnHitEnemy(DamageInfo d,Obj o)=>enemy++;
        public void OnHitAll(DamageInfo d,Obj o)=>all++;
    }
    public enum AttackerFiltering { Default,NeverHitSelf }
    public class BlastAttack {
        public enum LoSType { Default,NearestHit }
        public enum FalloffModel { Default,None }
        public static readonly List<BlastAttack> fired=new List<BlastAttack>();
        public Obj attacker,inflictor;
        public TeamIndex teamIndex;
        public Vector3 position;
        public float radius,baseDamage,baseForce,procCoefficient;
        public bool crit;
        public DamageTypeCombo damageType;
        public FalloffModel falloffModel;
        public LoSType losType;
        public AttackerFiltering attackerFiltering;
        public void Fire()=>fired.Add(this);
    }
    public class Point : Obj { public Vector3 position; }
    // Renderer stand-ins record the original surface, pickup and regrowth.
    // Unity native matrix/rotation bindings are unavailable out of process.
    public class Mesh : Obj { public string name; }
    public class Object { public static void Destroy(Obj o){} }
    public struct Quaternion {
        public static Quaternion Inverse(Quaternion q)=>q;
        public static Quaternion Slerp(Quaternion from,Quaternion to,float t)=>from;
        public static Quaternion LookRotation(Vector3 f,Vector3 u)=>default;
        public static Quaternion AngleAxis(float a,Vector3 v)=>default;
        public static Quaternion operator *(Quaternion a,Quaternion b)=>a;
        public static Vector3 operator *(Quaternion q,Vector3 v)=>v;
    }
    public struct Matrix4x4 {
        public Vector3 center;
        public float scale;
        public Matrix4x4 inverse=>this;
        public static Matrix4x4 TRS(Vector3 c,Quaternion r,Vector3 s)=>new Matrix4x4 {center=c,scale=s.x};
        public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>a;
    }
    public enum ShadowCastingMode {On}
    public class SkinnedMeshRenderer : Obj {
        public bool activeInHierarchy=true,forceRenderingOff;
        public int count,layer;
        public SkinnedMeshRenderer gameObject=>this;
        public SkinnedMeshRenderer transform=>this;
        public Matrix4x4 localToWorldMatrix=>default;
        public Obj sharedMaterial=new Obj();
        public Mesh sharedMesh=new Mesh();
        public Mesh captured;
        public void BakeMesh(Mesh target){count++; captured=target;}
    }
    public static class Graphics {
        public static Matrix4x4 draw;
        public static Mesh surface;
        public static void DrawMesh(Mesh part,Matrix4x4 world,Obj mat,int layer,Obj camera,int index,
            Obj properties,ShadowCastingMode shadow,bool receive)
        {
            draw=world;
            surface=part;
        }
    }
    public class DrakeRig : Obj {
        public Point mouth;
        public SkinnedMeshRenderer NinjaStarMesh=new SkinnedMeshRenderer();
        public Vector3 NinjaStarCenter=>new Vector3(0,1.3f,-.25f);
        public Quaternion NinjaStarRotation=>default;
        public Vector3 NinjaHand=>new Vector3(.3f,1.3f,.3f);
        public void Cast(string move,float t){}
    }
    public static class FlightMain { public static DrakeRig RigOf(CharacterBody b)=>rig; }
    public static class Application { public static bool isBatchMode=>false; }
    public static class SystemInfo {
        public static UnityEngine.Rendering.GraphicsDeviceType graphicsDeviceType=>UnityEngine.Rendering.GraphicsDeviceType.Direct3D11;
    }
    public static class Time {
        public static float time,fixedDeltaTime;
        public static float fixedTime=>time;
    }
    public static class NetworkServer { public static bool active; }
    public static class Util { public static void PlaySound(string s,Obj o){} }
    public static class StormFX {
        public static int slices,streams;
        public static void Slice(Vector3 p,Vector3 d,bool a)=>slices++;
        public static void Slipstream(Vector3 from,Vector3 to,bool gold=false)=>streams++;
    }
    public class BondPower {
        public bool allowed;
        public int calls;
        public bool TryThrow() { calls++; return allowed; }
    }
    internal class TorrentFX : TorrentGeometry {
        public static int submits;
        public void Submit()=>submits++;
        public void Dispose(){}
    }
    public enum InterruptPriority { Pain,PrioritySkill }
    public class MotorProxy : Obj {
        public Vector3 velocity,moveDirection;
        public MotorProxy Motor=>this;
        public void ForceUnground(){}
    }
    public abstract class BaseState : MonoBehaviour {
        public CharacterBody characterBody=>player;
        public MotorProxy characterMotor=>motor;
        public Health healthComponent=>player.healthComponent;
        public TeamIndex GetTeam()=>TeamIndex.Player;
        public Ray GetAimRay()=>new Ray(player.aimOrigin,aim);
        public bool RollCrit()=>true;
        public float fixedAge,attackSpeedStat=1f,damageStat=10f;
        public bool isAuthority=true, done;
        public BaseState outer=>this;
        public void SetNextStateToMain()=>done=true;
        public void StartAimMode(float d,bool f){}
        public virtual void OnEnter(){}
        public virtual void FixedUpdate()=>fixedAge+=Time.fixedDeltaTime;
        public virtual void OnExit(){}
        public virtual void OnSerialize(NetworkWriter w){}
        public virtual void OnDeserialize(NetworkReader r){}
        public abstract InterruptPriority GetMinimumInterruptPriority();
    }

    static CharacterBody player;
    static DrakeRig rig;
    static MotorProxy motor;
    static TorrentVolley volley;
    static BondPower bond;
    static Vector3 aim;
    static void Reset(float hz=50)
    {
        Physics.wall=1000;
        Physics.targets.Clear();
        CharacterBody.readOnlyInstancesList.Clear();
        BlastAttack.fired.Clear();
        GlobalEventManager.instance=new GlobalEventManager();
        NetworkServer.active=true;
        Time.time=0;
        Time.fixedDeltaTime=1f/hz;
        aim=Vector3.forward;
        player=new CharacterBody();
        rig=new DrakeRig();
        player.teamComponent.teamIndex=TeamIndex.Player;
        motor=new MotorProxy();
        bond=new BondPower {allowed=true};
        volley=new TorrentVolley();
        volley.Awake();
        TorrentFX.submits=StormFX.slices=StormFX.streams=0;
        Graphics.surface=null;
    }
    static CharacterBody Add(float z,float y=0,TeamIndex team=TeamIndex.Monster)
    {
        var body=new CharacterBody {corePosition=new Vector3(0,y,z)};
        body.teamComponent.teamIndex=team;
        var box=new HurtBox {healthComponent=body.healthComponent};
        Physics.targets.Add(new Collider {box=box,center=body.corePosition});
        return body;
    }
    static void Run(BaseState skill,int ticks=150)
    {
        for (int i=0;i<ticks;i++)
        {
            Time.time+=Time.fixedDeltaTime;
            if(skill!=null && !skill.done)
            {
                skill.FixedUpdate();
                if(skill.done) skill.OnExit();
                if(skill.isAuthority) player.corePosition+=motor.velocity*Time.fixedDeltaTime;
            }
            volley.FixedUpdate();
            volley.LateUpdate();
        }
    }
    static void Check(bool ok,string message)
    {
        if(!ok) throw new Exception(message);
    }
    static void Primary()
    {
        foreach(float hz in new[] {30f,50f,120f})
        {
            Reset(hz);
            var ally=Add(1,0,TeamIndex.Player);
            var dead=Add(2);
            dead.healthComponent.alive=false;
            var character=Add(3);
            character.isPlayerControlled=true;
            var far=Add(62.25f);
            var near=Add(62);
            var skill=new WaterShuriken();
            skill.OnEnter();
            Run(skill,(int)(hz*.35f));
            Check(skill.done && near.healthComponent.hits.Count==0,"projectile outlives cast");
            Run(null,(int)(hz*1.5f));
            Check(ally.healthComponent.hits.Count+dead.healthComponent.hits.Count+
                character.healthComponent.hits.Count+far.healthComponent.hits.Count==0,"filters and nearest contact");
            Check(near.healthComponent.hits.Count==1,"one swept primary hit");
            var d=near.healthComponent.hits[0];
            Check(d.damage==18 && d.crit && d.procCoefficient==1 && d.inflictedHurtbox!=null &&
                d.damageType.damageSource==DamageSource.Primary,"primary damage, crit and source");
            Check(GlobalEventManager.instance.all==1 && GlobalEventManager.instance.enemy==1,"one on-hit chain");
            int frames=TorrentFX.submits;
            Run(null,4);
            Check(frames>0 && frames==TorrentFX.submits,"effect expires");
        }
        Reset();
        for (int i=0;i<44;i++) Add(1,0,TeamIndex.Player);
        var target=Add(1.5f);
        var rapid=new WaterShuriken {attackSpeedStat=2};
        rapid.OnEnter();
        Run(rapid,4);
        Check(target.healthComponent.hits.Count==1,"crowded overlaps and attack speed");
        Reset();
        target=Add(2.1f);
        Physics.wall=2;
        var normal=new WaterShuriken();
        normal.OnEnter(); Run(normal);
        Check(target.healthComponent.hits.Count==0,"wall blocks the sweep radius");
        Reset();
        target=Add(3);
        normal=new WaterShuriken();
        normal.OnEnter(); Run(normal,3); normal.OnExit(); Run(null);
        Check(target.healthComponent.hits.Count==0,"cancelled windup");
        Reset();
        target=Add(3);
        NetworkServer.active=false;
        normal=new WaterShuriken();
        normal.OnEnter(); Run(normal);
        Check(target.healthComponent.hits.Count==0 && TorrentFX.submits>0,"predicted M1 has visuals only");
        Reset();
        target=Add(2);
        target.healthComponent.reject=true;
        normal=new WaterShuriken();
        normal.OnEnter(); Run(normal);
        Check(target.healthComponent.hits.Count==1 && GlobalEventManager.instance.all==0,"rejected hit has no proc");
    }
    static BlastAttack Single(float amount,DamageSource source)
    {
        Check(BlastAttack.fired.Count==1,"single blast");
        var blast=BlastAttack.fired[0];
        Check(blast.baseDamage==amount && blast.damageType.damageSource==source && blast.crit &&
              blast.teamIndex==TeamIndex.Player && blast.losType==BlastAttack.LoSType.NearestHit &&
              blast.falloffModel==BlastAttack.FalloffModel.None &&
              blast.attackerFiltering==AttackerFiltering.NeverHitSelf,"blast tags and team");
        return blast;
    }
    static void Super()
    {
        Reset();
        bond.allowed=false;
        var s=new SuperWaterShuriken();
        s.OnEnter(); Run(s);
        Check(bond.calls==1 && s.done && BlastAttack.fired.Count==0 && TorrentFX.submits==0,"invalid transformation");
        Reset();
        var flyer=Add(0,60);
        s=new SuperWaterShuriken();
        s.OnEnter(); Run(s,54);
        Check(BlastAttack.fired.Count==0,"windup");
        aim=Vector3.up;
        bond.allowed=false;
        Run(s);
        var blast=Single(240,DamageSource.Special);
        Check(blast.position.y>58 && blast.radius==12 && flyer.healthComponent.hits.Count==0 && bond.calls==1,
            "camera can change until release, accepted throw survives expiry and never double-hits");
        Reset();
        Physics.wall=8;
        s=new SuperWaterShuriken();
        s.OnEnter(); Run(s);
        blast=Single(240,DamageSource.Special);
        Check(blast.position.z>7.8f && blast.position.z<8,"terrain impact");
        Reset();
        s=new SuperWaterShuriken();
        s.OnEnter(); Run(s,200);
        Check(Mathf.Abs(Single(240,DamageSource.Special).position.z-150)<.001f,"airburst at max range");
        Reset();
        NetworkServer.active=false;
        Physics.wall=8;
        s=new SuperWaterShuriken();
        s.OnEnter(); Run(s);
        Check(bond.calls==1 && BlastAttack.fired.Count==0 && TorrentFX.submits>0,"predicted Super has visuals only");
        Reset();
        s=new SuperWaterShuriken();
        s.OnEnter(); Run(s,40);
        player.healthComponent.alive=false;
        Run(s,180);
        Check(BlastAttack.fired.Count==0,"death interrupts before launch");
    }
    static void Melee()
    {
        Reset();
        Physics.wall=1.8f;
        var cut=new Cut {attackSpeedStat=2};
        cut.OnEnter(); Run(cut,3);
        Check(BlastAttack.fired.Count==0,"Cut windup");
        Run(cut,3);
        Check(Single(38,DamageSource.Secondary).position.z<1.8f && StormFX.slices==1,"Cut contact before wall");
        foreach(float hz in new[] {30f,50f,120f})
        {
            Reset(hz);
            var flyer=Add(14,3);
            Add(6,2.15f);
            aim=new Vector3(0,.2f,1).normalized;
            var ace=new AerialAce();
            ace.OnEnter();
            var packet=new NetworkWriter();
            ace.OnSerialize(packet);
            Check(packet.obj==flyer,"crosshair preference");
            Run(ace,(int)hz);
            var blast=Single(60,DamageSource.Secondary);
            Check(Vector3.Distance(blast.position,flyer.corePosition)<.5f &&
                StormFX.slices==1 && StormFX.streams==1,"one strike near flyer");
            Reset(hz);
            aim=Vector3.back;
            ace=new AerialAce {isAuthority=false};
            ace.OnDeserialize(new NetworkReader {packet=packet});
            ace.OnEnter(); Run(ace,(int)hz);
            blast=Single(60,DamageSource.Secondary);
            Check(Vector3.Distance(blast.position,flyer.corePosition)<.5f && player.corePosition==Vector3.zero,
                "server resolves replicated path without moving client motor");
        }
        Reset();
        Physics.wall=6;
        Add(7);
        var dash=new AerialAce();
        dash.OnEnter(); Run(dash,20);
        Check(Single(60,DamageSource.Secondary).position.z<6 && player.corePosition.z<6,"lunge wall safety");
        Reset();
        NetworkServer.active=false;
        dash=new AerialAce();
        dash.OnEnter(); Run(dash,20);
        Check(player.corePosition.z>=19 && BlastAttack.fired.Count==0,"free aim movement without client damage");
        Reset();
        dash=new AerialAce();
        dash.OnEnter(); Run(dash,8);
        dash.OnExit();
        Check(motor.velocity.magnitude<=player.moveSpeed+.001f && BlastAttack.fired.Count==0,"interrupted motor reset");
    }
    static void Pickup()
    {
        Reset(100);
        var star=rig.NinjaStarMesh;
        var skill=new SuperWaterShuriken();
        skill.OnEnter(); Run(skill,26);
        Check(!star.forceRenderingOff && star.count==0 && Graphics.surface==null,
            "no second copy on approach");
        Run(skill,4);
        Check(star.forceRenderingOff && star.count==1 && star.captured==Graphics.surface &&
            Graphics.draw.scale==1 && Vector3.Distance(Graphics.draw.center,rig.NinjaStarCenter)<.0001f,
            "original back surface moves from its original center exactly once");
        Run(skill,33);
        Check(star.count==1 && Graphics.draw.scale>1 && Graphics.draw.center.y>2.1f,
            "held star moves above the wrist and grows");
        Run(skill,65);
        Check(star.forceRenderingOff && Graphics.draw.scale>0 && Graphics.draw.scale<1 &&
            Graphics.draw.center==rig.NinjaStarCenter,"return to moving back");
        Run(skill,26);
        Check(!star.forceRenderingOff && star.count==1,"back restored");
        skill=new SuperWaterShuriken();
        skill.OnEnter(); Run(skill,41);
        Check(star.forceRenderingOff && star.count==2,"second throw can pick up");
        skill.OnExit();
        Check(!star.forceRenderingOff,"interrupted grip returns star");
        Reset();
        skill=new SuperWaterShuriken();
        skill.OnEnter(); Run(skill,25);
        volley.OnDisable();
        Check(!rig.NinjaStarMesh.forceRenderingOff,"disabled volley restores rig");
        Reset();
        rig.NinjaStarMesh=null;
        Physics.wall=4;
        skill=new SuperWaterShuriken();
        skill.OnEnter(); Run(skill);
        Single(240,DamageSource.Special);
    }
    static void Decoys()
    {
        Reset();
        var owner=new CharacterBody();
        owner.teamComponent.teamIndex=TeamIndex.Player;
        var target=Add(9);
        var ray=new Ray(Vector3.zero,Vector3.forward);
        for (int i=0;i<10;i++)
        {
            var star=volley.Gather(rig,ray,false,.1f,owner,.1f);
            volley.Throw(star,ray,10f*WaterShuriken.PrimaryDamage*.1f,false,
                new DamageTypeCombo {damageSource=DamageSource.Primary});
        }
        Run(null,30);
        float damage=0,procs=0;
        foreach(var hit in target.healthComponent.hits)
        {
            Check(hit.attacker==owner.gameObject && hit.inflictor==volley.gameObject,
                "credit owner, not decoy");
            damage+=hit.damage;
            procs+=hit.procCoefficient;
        }
        Check(target.healthComponent.hits.Count==10 && Mathf.Abs(damage-18)<.001f &&
            Mathf.Abs(procs-1)<.001f,"ten decoy shots carry one primary of damage and proc weight");
    }
    static void Geometry()
    {
        var g=new TorrentGeometry();
        foreach (bool super in new[] {false,true})
        foreach (var dir in new[] {Vector3.forward,Vector3.up,Vector3.down,Vector3.one.normalized})
        for (int i=0;i<45;i++)
        {
            g.Clear();
            float charge=Mathf.Clamp01(i/20f);
            float splash=i<30 ? -1f : (i-30)*(super?.05f:.016f);
            g.Draw(Vector3.zero,dir,super,i*.056f,charge,Mathf.Max(0,i-20)*2f,splash);
            if (super && i*.056f<=.52f)
            {
                Check(g.points.Count==0,"no procedural copy during first reach");
                continue;
            }
            Check(g.points.Count==g.colors.Count && g.points.Count>0 && g.indices.Count%3==0,"mesh counts");
            foreach(var p in g.points) Check(p.sqrMagnitude<400,"finite bounded points");
            foreach(var j in g.indices) Check(j>=0 && j<g.points.Count,"mesh indices");
            if(super && i==15) Check(g.colors.Exists(c=>c.b>230 && c.r<70),"cyan charge");
            if(super && i==20) Check(g.colors.Exists(c=>c.r>230 && c.b<60) &&
                g.colors.Exists(c=>c.r>245 && c.g>245 && c.b>245),"amber throw and white core");
        }
        g.Clear();
        g.Draw(Vector3.zero,Vector3.up,true,2,1,20,.8f);
        Check(g.points.Count==0,"splash ends");
    }
    public static string Verify()
    {
        Primary(); Super(); Melee(); Geometry(); Pickup(); Decoys();
        return "Water Shuriken, Super, Cut and Aerial Ace passed simulation, network-role, timing, collision, mesh pickup, regrowth and decoy credit checks.";
    }
}
