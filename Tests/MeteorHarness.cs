using System;
using System.Collections.Generic;
using UnityEngine;

namespace SkyTrio
{
    public class Obj { public static implicit operator bool(Obj o)=>o!=null; }
    public class MegaPower : Obj {}
    public class Socket : Obj { public Vector3 position; }
    public class DrakeRig : Obj
    {
        public Socket mouth=new Socket();
        public void Cast(string move,float duration) {
            if(move!="Meteor" || duration!=1.4f) throw new Exception("Unexpected cast");
        }
    }
    public enum InterruptPriority { Pain, PrioritySkill }
    public enum DamageSource { Special, Primary }
    public enum DamageType { Generic }
    public struct DamageTypeCombo
    {
        public DamageSource damageSource;
        public static implicit operator DamageTypeCombo(DamageType t)=>default;
    }
    public enum TeamIndex { Neutral, Player, Monster }
    public class Team : Obj { public TeamIndex teamIndex=TeamIndex.Monster; }
    public class TeamMask
    {
        public static TeamMask GetEnemyTeams(TeamIndex team)=>new TeamMask();
        public bool HasTeam(TeamIndex team)=>team==TeamIndex.Monster;
    }
    public class DamageInfo
    {
        public object attacker,inflictor;
        public float damage,procCoefficient;
        public bool crit,rejected;
        public Vector3 position,force;
        public DamageTypeCombo damageType;
    }
    public class Health : Obj
    {
        public bool alive=true,reject;
        public readonly List<DamageInfo> hits=new List<DamageInfo>();
        public void TakeDamage(DamageInfo hit) { hit.rejected=reject; hits.Add(hit); }
    }
    public class CharacterBody : Obj
    {
        public static readonly List<CharacterBody> readOnlyInstancesList=new List<CharacterBody>();
        public MegaPower power;
        public T GetComponent<T>() where T:class=>power as T;
        public DrakeRig rig=new DrakeRig();
        public Health healthComponent=new Health();
        public Team teamComponent=new Team();
        public Vector3 corePosition,aimOrigin;
        public object gameObject=>this;
    }
    public class BaseState
    {
        public readonly CharacterBody characterBody=new CharacterBody();
        public readonly BaseState outer;
        public float damageStat=13,fixedAge;
        public bool isAuthority,finished;
        public Vector3 aim;
        public BaseState() { outer=this; }
        public object gameObject=>characterBody;
        public TeamIndex GetTeam()=>TeamIndex.Player;
        public Ray GetAimRay()=>new Ray(Vector3.zero,aim);
        public bool RollCrit()=>false;
        public void SetNextStateToMain()=>finished=true;
        public void StartAimMode(float seconds,bool sprint){}
        public virtual void OnEnter(){}
        public virtual void OnExit(){}
        public virtual void FixedUpdate(){}
        public virtual InterruptPriority GetMinimumInterruptPriority()=>InterruptPriority.Pain;
    }
    static class FlightMain { public static DrakeRig RigOf(CharacterBody b)=>b.rig; }
    static class NetworkServer { public static bool active; }
    static class Util
    {
        public static readonly List<string> sounds=new List<string>();
        public static void PlaySound(string sound,object target)=>sounds.Add(sound);
    }
    internal sealed class RayAudio
    {
        internal enum Cue { Ascent, Blast, Evolution, Meteor }
        internal static bool available;
        internal static int attempts;
        internal static RayAudio current;
        internal CharacterBody owner;
        internal int stops;
        internal static void Reset(bool enabled)
        {
            Util.sounds.Clear();
            available=enabled;
            attempts=0;
            current=null;
        }
        internal static RayAudio Play(Cue cue,CharacterBody body,float elapsed=0f)
        {
            if(cue!=Cue.Meteor || elapsed!=0) throw new Exception("Unexpected Meteor cue or offset");
            attempts++;
            return current=available ? new RayAudio{owner=body} : null;
        }
        internal void Stop()=>stops++;
    }
    class GlobalEventManager : Obj
    {
        public static GlobalEventManager instance;
        public int enemies,all;
        public void OnHitEnemy(DamageInfo hit,object target)=>enemies++;
        public void OnHitAll(DamageInfo hit,object target)=>all++;
    }
    static class StormFX
    {
        public static readonly List<Socket> charges=new List<Socket>();
        public static readonly List<(Vector3 from, Vector3? burst)> launches=new List<(Vector3,Vector3?)>();
        public static readonly List<(CharacterBody target,Vector3? burst)> marks=new List<(CharacterBody,Vector3?)>();
        public static void MeteorCharge(Socket mouth)=>charges.Add(mouth);
        public static void MeteorFlare(Vector3 from,Vector3 burst)=>launches.Add((from,burst));
        public static void Launch(Vector3 from)=>launches.Add((from,null));
        public static void Meteor(CharacterBody target,Vector3? burst)=>marks.Add((target,burst));
    }

    /* skills */

    public static class MeteorTests
    {
        static void Check(bool ok,string message) { if(!ok)throw new Exception(message); }
        static void Cast(int hz,bool server,bool primary,bool serpent,bool mega,bool audio)
        {
            NetworkServer.active=server;
            RayAudio.Reset(audio);
            var events=GlobalEventManager.instance=new GlobalEventManager();
            StormFX.charges.Clear(); StormFX.launches.Clear(); StormFX.marks.Clear();
            DracoMeteor state=primary?new PrimaryMeteor():new DracoMeteor();
            // A remote owner has movement authority on the client. Damage
            // must still be dealt once on the server that observes the cast.
            state.isAuthority=hz==50 || hz==120 ? !server : server;
            var caster=state.characterBody;
            caster.teamComponent.teamIndex=TeamIndex.Player;
            if(serpent)caster.power=new MegaPower();
            if(mega)state.damageStat=Balance.MegaDamage(state.damageStat);
            var list=CharacterBody.readOnlyInstancesList;
            list.Clear();
            var near=new CharacterBody{corePosition=Vector3.right};
            var far=new CharacterBody{corePosition=Vector3.forward*5000};
            var dies=new CharacterBody{corePosition=Vector3.left*3};
            var swaps=new CharacterBody{corePosition=Vector3.down*4};
            var late=new CharacterBody();
            far.healthComponent.reject=true;
            list.AddRange(new[]{far,swaps,dies,near,caster,null,new CharacterBody{teamComponent=null},
                new CharacterBody{healthComponent=null},new CharacterBody{teamComponent=new Team{teamIndex=TeamIndex.Player}},
                new CharacterBody{teamComponent=new Team{teamIndex=TeamIndex.Neutral}},new CharacterBody{healthComponent=new Health{alive=false}}});
            state.OnEnter();
            bool custom=audio && serpent;
            Check(RayAudio.attempts==(serpent?1:0) && Util.sounds.Count==0 &&
                (custom ? RayAudio.current?.owner==caster : RayAudio.current==null),"Meteor audio on enter");
            var mouth=caster.rig.mouth;
            Check(StormFX.charges.Count==(serpent?1:0) && StormFX.launches.Count==0,"Charge start");
            mouth.position=new Vector3(6,8,10);
            state.aim=new Vector3(0,.6f,.8f);
            Vector3 from=mouth.position;
            Vector3? burst=serpent?from+new Vector3(0,24,7.2f):(Vector3?)null;
            bool changed=false;
            for(int i=0;i<=2*hz;i++)
            {
                float t=state.fixedAge=(float)i/hz;
                state.FixedUpdate();
                int native=custom || t<.18f ? 0 : t<1.11f ? 1 : 2;
                Check(Util.sounds.Count==native && (native<1 || Util.sounds[0]=="Play_mage_R_start") &&
                    (native<2 || Util.sounds[1]=="Play_golem_laser_fire"),"Native Meteor sound timing or duplicate audio");
                Check(StormFX.charges.Count==(serpent?1:0) && (!serpent || StormFX.charges[0]==mouth),"Charge count or socket");
                Check(StormFX.launches.Count==(t>=.18f?1:0),"Launch count or timing");
                if(t>=.18f)
                {
                    var shot=StormFX.launches[0];
                    Check(shot.from==from && shot.burst==burst,"Wrong launch type, position or aim");
                    state.aim=Vector3.left; mouth.position=Vector3.zero;
                }
                Check(StormFX.marks.Count==(t>=.71f?4:0),"Mark count or timing");
                if(t>=.71f && !changed)
                {
                    changed=true;
                    var expected=new[]{near,dies,swaps,far};
                    for(int j=0;j<expected.Length;j++)
                        Check(StormFX.marks[j].target==expected[j] && StormFX.marks[j].burst==burst,"Target order or launch origin");
                    dies.healthComponent.alive=false;
                    swaps.teamComponent.teamIndex=TeamIndex.Player;
                    near.corePosition=Vector3.back*22;
                    list.Add(late);
                }
                int hits=server && t>=1.11f?1:0;
                Check(near.healthComponent.hits.Count==hits && far.healthComponent.hits.Count==hits,"Impact time, count or authority");
                Check(events.enemies==hits && events.all==hits,"Only accepted hits may trigger events");
                Check(state.finished==(state.isAuthority && t>=1.4f),"State ended at the wrong time");
            }
            foreach(var target in list)
                if(target!=null && target.healthComponent && target!=near && target!=far)
                    Check(target.healthComponent.hits.Count==0,"Invalid or late target damaged");
            Check(RayAudio.attempts==(serpent?1:0) && (!custom || RayAudio.current.stops==0),"Meteor cue restarted or cut off");
            state.OnExit();
            Check(!custom || RayAudio.current.stops==1,"Meteor audio cleanup");
            if(!server)return;
            var hit=near.healthComponent.hits[0];
            Check(hit.damage==9*state.damageStat && hit.position==near.corePosition && hit.procCoefficient==.45f,"Impact details");
            Check(hit.damageType.damageSource==(primary?DamageSource.Primary:DamageSource.Special),"Damage slot");
        }
        public static void Run()
        {
            foreach(int hz in new[]{30,50,60,120})
            foreach(bool server in new[]{false,true})
            foreach(bool audio in new[]{true,false})
            {
                Cast(hz,server,true,true,false,audio);
                Cast(hz,server,true,true,true,audio);
                Cast(hz,server,true,false,false,audio);
                Cast(hz,server,false,false,false,audio);
            }
            RayAudio.Reset(true);
            var interrupted=new PrimaryMeteor();
            interrupted.characterBody.power=new MegaPower();
            interrupted.OnEnter();
            interrupted.OnExit();
            Check(RayAudio.current?.stops==1 && Util.sounds.Count==0,"Interrupted Meteor audio cleanup");
            Console.WriteLine("PASS 64 Draco Meteor casts covering charge, launch, burst position, targeting, server-only impact, audio fallback and cleanup.");
        }
    }
}
