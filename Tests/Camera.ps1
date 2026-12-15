#Requires -Version 7.0
# Run in a fresh PowerShell process. Exercise the real camera state provider
# with mock cameras, controlled sightlines and managed quaternion math.
param([string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2')
$ErrorActionPreference = 'Stop'
$core = Join-Path $GameDir 'Risk of Rain 2_Data\Managed\UnityEngine.CoreModule.dll'
$base = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/MegaEvolution.cs')
$ascent = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/AscentShot.cs')
$balance = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/Balance.cs')
$prefix = @"
using System;
using System.Collections.Generic;
using UnityEngine;
using SkyTrio;
using static CameraMath;
public class TestObject {
 public static implicit operator bool(TestObject o) => !ReferenceEquals(o,null);
 public bool isActiveAndEnabled=true;
}
public static class AscentSkillDef { public static Vector3 Focus(CharacterBody target)=>target.corePosition; }
public class CameraStateMock : TestObject { public float aspect=1.8f; }
public struct CameraState {public Vector3 position; public Quaternion rotation; public float fov;}
public enum QueryTriggerInteraction { Ignore }
public static class LayerIndex {public static class world {public const int mask=1;}}
public static class Physics
{
 public struct Hit {public float distance;}
 public static float wall=float.PositiveInfinity;
 public static bool SphereCast(Vector3 p,float width,Vector3 dir,out Hit hit,float distance,int mask,QueryTriggerInteraction query) {
    hit=new Hit {distance=wall};
    return wall<distance;
 }
}
public static class Application { public static bool isBatchMode; }
public enum GraphicsDeviceType { Null, Active }
public static class SystemInfo { public static GraphicsDeviceType graphicsDeviceType=GraphicsDeviceType.Active; }
public class GameObject {
 public GameObject(string name){}
 public TestTransform transform=new TestTransform();
 public T AddComponent<T>() where T:new()=>new T();
}
public interface ICameraStateProvider {}
public class LocalView { public object cachedBodyObject; }
public class CameraRigController:TestObject{
 public static List<CameraRigController> readOnlyInstancesList=new List<CameraRigController>();
 public TestTransform transform = new TestTransform();
 public CameraStateMock sceneCam = new CameraStateMock();
 public bool hasOverride=>owner!=null;
 public bool isCutscene,doNotOverrideCameraState,viewer=true;
 public CharacterBody targetBody=new CharacterBody();
 public LocalView localUserViewer=new LocalView();
 public CameraState currentCameraState;
 public object owner, cameraMode=new object();
 public bool IsOverrideCam(object o)=>o==owner;
 public void SetOverrideCam(object o,float t) { owner=o; }
}
public class CharacterBody:TestObject {
 public static readonly List<CharacterBody> readOnlyInstancesList=new List<CharacterBody>();
 public bool isPlayerControlled=true;
 public BondPower power=new BondPower();
 public T GetComponent<T>() where T:class=>power as T;
 public readonly Dictionary<int,float> expires=new Dictionary<int,float>();
 public void AddTimedBuff(int buff,float duration)=>expires[buff]=Time.time+duration;
 public bool HasBuff(int buff)=>expires.TryGetValue(buff,out float end) && end>Time.time;
 public readonly object gameObject=new object();
 public class Identity:TestObject{ public Identity netId=>this; public uint Value; }
 public Identity networkIdentity = new Identity();
 public TestTransform transform=new TestTransform();
 public Vector3 corePosition=Vector3.zero, footPosition=Vector3.zero;
 public float height=2,radius=.75f;
 public bool alive=true;
 public CharacterBody healthComponent=>this;
}
public class TestTransform:TestObject {public TestTransform parent=>this; public Quaternion rotation=Quaternion.identity; public Vector3 position=Vector3.right*.30f;public Vector3 forward=Vector3.forward,localScale; public void SetPositionAndRotation(Vector3 p,Quaternion q){}}
public class DrakeRig:TestObject { public void AlignBond(float elapsed){} public Vector3 NinjaStarCenter=new Vector3(0,1.36f,-.3f),NinjaFace=Vector3.up*1.5f,AscentFace,AscentForward,AscentUp; public TestTransform mouth=new TestTransform(); public TestTransform transform=new TestTransform(); public Bounds CinematicBounds=new Bounds(Vector3.zero,Vector3.one*3f); }
public class MonoBehaviour:TestObject {
 public TestTransform transform=new TestTransform();
 public MonoBehaviour gameObject=>this;
 public void Destroy(MonoBehaviour o){}
}
public static class Time {public static float time; public static float deltaTime=1f/120;}
public class EvolutionLight { public EvolutionLight(MonoBehaviour go){} public void Paint(float t){} public void Dispose(){}}
public class BondWater { public BondWater(GameObject go){} public void Paint(float t,DrakeRig rig){} public void Dispose(){} }
public class Stage:TestObject {
 public static Stage instance;
 public Stage gameObject=>this;
 private object marker;
 public T GetComponent<T>() where T:class=>marker as T;
 public T AddComponent<T>() where T:new(){var added=new T();marker=added;return added;}
}
public static class SurvivorPack {public const int BondSpotlightBuff=1;}
public static class RoR2Content {public static class Buffs {public const int HiddenInvincibility=2;}}
public static class Run {public struct FixedTimeStamp {public static FixedTimeStamp now=>default;public float t=>Time.time;}}
public static class NetworkServer {public static bool active;}
public class NetworkWriter {public void Write(float value){}}
public class NetworkReader {public float value; public float ReadSingle()=>value;}
public class BondPower:TestObject {public bool Channeling,ready=true;public bool Begin(float offset)=>Channeling=ready;}
public enum InterruptPriority {Death}
public abstract class StormSkill {
 public CharacterBody characterBody;
 protected DrakeRig rig=new DrakeRig();
 protected abstract string Move {get;}
 protected abstract float Seconds {get;}
 protected float duration,age,fixedAge;
 public virtual void OnEnter(){}
 public virtual void OnExit(){}
 public virtual void OnSerialize(NetworkWriter writer){}
 public virtual void OnDeserialize(NetworkReader reader){}
 public abstract InterruptPriority GetMinimumInterruptPriority();
 protected virtual void Tick(){}
 public void TickAt(float age){fixedAge=age;Tick();}
}
public class GUIStyle{}
public static class MegaEvolution { public const float Reveal=2.65f, Length=4.5f; }
public static class CameraMath {
    private static Quaternion AngleAxis(float angle, Vector3 axis)
    {
        float a = angle*Mathf.Deg2Rad*.5f;
        axis = axis.normalized*Mathf.Sin(a);
        return new Quaternion(axis.x,axis.y,axis.z,Mathf.Cos(a));
    }
    public static Quaternion Euler(float x,float y,float z)
        => AngleAxis(y,Vector3.up)*AngleAxis(x,Vector3.right)*AngleAxis(z,Vector3.forward);
    public static Quaternion LookRotation(Vector3 fwd) =>
        Euler(-Mathf.Asin(fwd.normalized.y)*Mathf.Rad2Deg,Mathf.Atan2(fwd.x,fwd.z)*Mathf.Rad2Deg,0);
    public static CameraRigController Add(float x) {
        var c=new CameraRigController{currentCameraState=new CameraState{fov=70f,position=Vector3.one*x}};
        CameraRigController.readOnlyInstancesList.Add(c);
        return c;
    }
    public static void Check(bool ok, string hint) { if(!ok)throw new Exception(hint); }
}
"@
function Get-ShotSource([string]$source,[string]$name) {
    $body = $source.Substring($source.IndexOf("    public sealed class $name"))
    $body = $body.Substring(0,$body.IndexOf("        private void OnGUI"))
    $body -replace 'private GUIStyle title;', '' -replace 'Quaternion.LookRotation\(', 'LookRotation(' -replace 'Quaternion.Euler\(', 'Euler('
}
$middle = Get-ShotSource $base 'MegaShot'
$ascent = Get-ShotSource $ascent 'AscentShot'
$ascent += 'public void StepForTest() => Update();'
$suffix=@"
    public void StepForTest() => Update();
    public static void Verify()
    {
        CameraRigController a=Add(100), b=Add(-100), c=Add(250), d=Add(25), e=Add(77);
        object otherOwner=new object();
        c.owner=otherOwner;
        d.sceneCam=null;
        e.isCutscene=true;
        var subject = new CharacterBody();
        var rig = new DrakeRig();
        var shot = new MegaShot();
        subject.networkIdentity.Value=24;
        shot.Begin(subject,rig,1,0);
        Check(a.owner==shot && b.owner==shot && c.owner==otherOwner && d.owner==null && e.owner==null, "native camera eligibility");
        Check(!shot.IsUserControlAllowed(a) && !shot.IsHudAllowed(b) && !shot.IsUserLookAllowed(a), "input gates");
        var concurrent = new MegaShot();
        concurrent.Begin(subject,rig,2,0);
        Check(a.owner==shot && b.owner==shot && !concurrent.ownsShot, "concurrent cast");
        concurrent.Close();
        CameraState last=default;
        int cuts=0;
        b.sceneCam.aspect=.5f;
        var gameplay = new CameraState{position=Vector3.one*140,rotation=Euler(10,29,0),fov=68};
        for(int i=0; i<540; i++)
        {
            Time.time=i/120f;
            if(i==120) d.sceneCam=new CameraStateMock();
            if(i==200) e.isCutscene=false;
            if(i==240) b.owner=otherOwner;
            shot.Update();
            CameraState pose=gameplay;
            shot.GetCameraState(a,ref pose);
            a.currentCameraState=pose;
            EvolutionFrame(Time.time,out _,out _,out float distance,out _,out _,out float height);
            var target = shot.focus + Vector3.up*(height*shot.radius);
            if(Time.time<1.12f)target.x+=.30f*S(0,.78f,Time.time);
            Check((pose.rotation*Vector3.forward).z<-.985f,"Always face the camera during Mega");
            var ray=target-pose.position;
            Check(pose.fov>=39f && pose.fov<=58f && Mathf.Abs(ray.magnitude-distance*shot.radius)<.001f,"framing");
            Check(Vector3.Dot(pose.rotation*Vector3.forward,ray.normalized)>.9999f,"offset focus");
            if(i>0)
            {
                float step=(last.position-pose.position).magnitude;
                if((i-1)/120f<1.12f && Time.time>=1.12f) {
                    Check(step>2.4f && last.fov<=40 && pose.fov>53,"missing shell cut");
                    cuts++;
                } else {
                    Check(step<.14f && Mathf.Abs(pose.fov-last.fov)<.45f,"camera continuity at sample "+i);
                    Check(Mathf.Abs(Quaternion.Dot(pose.rotation,last.rotation))>.9996f,"orientation continuity at sample "+i);
                }
            }
            if(i==130)Check(ray.magnitude<3.1f && target.y>.95f && Mathf.Abs(pose.position.x-.30f)<.001f,"close push towards the head");
            if(i==260)Check(Mathf.Abs(pose.position.x)<.001f && pose.fov>50,"front of shell");
            if(i==360)Check(pose.fov>=50 && pose.fov<52 && ray.magnitude<3f,"roaring close-up at breakout");
            if(i==539)Check(Mathf.Abs(pose.position.x)<.001f && pose.fov<44,"final portrait");
            if(i==100) {
                CameraState portrait=gameplay;
                shot.GetCameraState(b,ref portrait);
                Check(Mathf.Abs((target-portrait.position).magnitude-2*ray.magnitude)<.001f,"narrow viewport");
                CameraState reserved=gameplay;
                shot.GetCameraState(c,ref reserved);
                Check(reserved.position==gameplay.position && reserved.fov==gameplay.fov,"foreign camera");
            }
            if(i==320) {
                Physics.wall=1.3f;
                CameraState blocked=gameplay;
                shot.GetCameraState(a,ref blocked);
                Physics.wall=float.PositiveInfinity;
                Check(Mathf.Abs((blocked.position-shot.focus).magnitude-1.24f)<.001f && blocked.fov>pose.fov && blocked.fov<=88,"camera obstruction");
            }
            last=pose;
        }
        Check(cuts==1,"exactly one shell cut");
        Check(d.owner==shot && e.owner==shot && b.owner==otherOwner, "late cameras");
        Time.time=4.55f;
        shot.Update();
        Check(a.owner==null && b.owner==otherOwner && d.owner==null && e.owner==null && director==null, "timeout releases only owned cameras");
        Check(a.currentCameraState.fov==gameplay.fov && a.currentCameraState.position==gameplay.position &&
            Quaternion.Dot(a.currentCameraState.rotation,gameplay.rotation)>.9999f, "pose restoration");
        Check(shot.IsUserControlAllowed(a) && shot.IsHudAllowed(a) && shot.IsUserLookAllowed(a), "controls restored");
        shot.OnDisable(); shot.OnDestroy();
        var late = new MegaShot();
        late.Begin(subject,rig,3,3.8f);
        Check(a.owner==late && late.Elapsed>3.79f,"late join");
        Time.time+=.72f;
        late.Update();
        Check(a.owner==null && late.closed,"late join expiry");
        var high = new MegaShot();
        high.Begin(subject,rig,4,0);
        var low = new MegaShot();
        subject.networkIdentity.Value=12;
        low.Begin(subject,rig,4,0);
        Check(a.owner==low && !high.ownsShot, "simultaneous cast tie-break");
        subject.alive=false;
        low.Update();
        Check(a.owner==null && director==null,"death releases");
        subject.alive=true;
        var lastShot = new MegaShot();
        lastShot.Begin(subject,rig,5,0);
        lastShot.OnDisable();
        Check(a.owner==null && director==null,"disable releases");
        Time.time=0;
        var judgement = new MegaShot();
        judgement.Begin(subject,rig,6,0,true);
        Check(a.owner==judgement && judgement.lightShow==null,"Judgement camera or unwanted Mega effects");
        for (int i=0;i<540;i++)
        {
            Time.time=i/120f;
            judgement.Update();
            var pose=new CameraState{position=Vector3.one*17,rotation=Quaternion.identity,fov=74};
            judgement.GetCameraState(a,ref pose);
            var forward=pose.rotation*Vector3.forward;
            Check(pose.fov>=50 && pose.fov<=76 && pose.position.magnitude>4,"Judgement framing");
            if (i==305) Check(forward.y>.8f,"Missed rising star");
            if (i==402) Check(pose.position.y>6 && forward.y<-.25f,"Missing field view on impact");
        }
        judgement.Close();
        Check(a.owner==null && a.currentCameraState.fov==74 && director==null,"Judgement restore");
        Console.WriteLine("PASS 1080 Mega and Judgement samples including frontal close-up, shell cut, breakout, obstruction, late viewers and restoration");
    }
}
"@

$null = [Reflection.Assembly]::LoadFrom($core)
$refs = @($core) + @(Get-ChildItem -LiteralPath (Join-Path $PSHOME 'ref') -Filter '*.dll' | ForEach-Object FullName)
$ascentHarness = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'AscentCameraHarness.cs')
$bond = Get-ShotSource (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/BondShot.cs')) 'BondShot'
$bond += Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'BondCameraHarness.cs')
$water = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/BondWater.cs')
$clock = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Source/BattleBond.cs')
$bond += $water.Substring($water.IndexOf('internal sealed class BondGeometry')).Split('internal sealed class BondWater')[0]
$bond += $clock.Substring($clock.IndexOf('internal sealed class BondClock')).Split('public sealed class BondSkillDef')[0]
Add-Type -TypeDefinition ($prefix+$middle+$suffix+$ascent+$ascentHarness+$bond+$balance.Replace('using System;','')) -ReferencedAssemblies $refs
[MegaShot]::Verify()
[AscentShot]::Verify()
[BondShot]::Verify()
