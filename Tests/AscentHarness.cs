using System;
using System.Collections.Generic;
using UnityEngine;

// Ascent.ps1 inserts the production skill, state, landing listener and tuning.
// Only the game-facing APIs and small test arena below are simulated.
public static class AscentTests
{
    static int checks;
    static void Check(bool ok, string reason)
    {
        ++checks;
        if (!ok) throw new Exception(reason);
    }
    static bool Near(Vector3 a, Vector3 b) => (a-b).magnitude < .002f;

    static void UpdateLanding(DragonAscent cast, string method="FixedUpdate")
    {
        typeof(AscentLanding).GetMethod(method,System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic).Invoke(cast.characterBody.landing,null);
    }

    static DragonAscent Create(Vector3 point)
    {
        CharacterBody.readOnlyInstancesList.Clear();
        Physics.Reset();
        CameraRigController.aim=null;
        StormFX.Reset();
        RayAudio.calls.Clear();
        RayAudio.available=true;
        Util.sounds.Clear();
        return new DragonAscent { target=new CharacterBody(point) };
    }

    static void Advance(DragonAscent cast,float until)
    {
        while(cast.fixedAge < until) cast.Step();
    }

    static void TargetSelection()
    {
        var dash=Create(new Vector3(0,0,60));
        var skill = new AscentSkillDef();
        var slot=new GenericSkill {characterBody=dash.characterBody};
        var decoy = new CharacterBody(new Vector3(1.4f,0,10));
        var player = new CharacterBody(Vector3.forward*5) { isPlayerControlled=true };
        var neutral = new CharacterBody(Vector3.forward*3);
        neutral.teamComponent.teamIndex=TeamIndex.Neutral;
        var ally = new CharacterBody(Vector3.forward*2);
        ally.teamComponent.teamIndex=TeamIndex.Player;
        var dead = new CharacterBody(Vector3.forward*4);
        dead.healthComponent.alive=false;
        new CharacterBody(Vector3.back);
        new CharacterBody(Vector3.forward*98);
        new CharacterBody(Vector3.forward*20+Vector3.right*8);
        var hidden = new CharacterBody(Vector3.forward*12);
        Physics.hidden=hidden.corePosition;
        Check(skill.CanExecute(slot) && AscentSkillDef.Select(dash.characterBody)==dash.target,
            "Select nearest-to-reticle visible live non-player foe");
        var state=(DragonAscent)skill.Next(slot);
        dash.characterBody.inputBank.aim=Vector3.back;
        Check(state.target==dash.target,"Selection locked when skill consumes stock");
        dash.characterBody.inputBank.aim=Vector3.forward;
        dash.target.healthComponent.alive=false;
        Check(AscentSkillDef.Select(dash.characterBody)==decoy,"Aim assist within cone");
        decoy.healthComponent.alive=false;
        Check(!skill.CanExecute(slot),"No stock spent without an eligible lock");
        dash.target.healthComponent.alive=true;
        slot.ready=false;
        Check(!skill.CanExecute(slot),"Respect stock and cooldown");
        slot.ready=true;
        dash.characterBody.moveSpeed=0;
        Check(!skill.CanExecute(slot),"No movement while rooted");
    }

    static void Airborne()
    {
        var dash=Create(new Vector3(0,2,8));
        var owner=dash.characterBody;
        var flyer=dash.target;
        flyer.isFlying=true;
        flyer.mainHurtBox=new HurtBox{healthComponent=flyer.healthComponent,offset=Vector3.up*3};
        Check(!AscentSkillDef.Select(owner),"Raw body aim misses close hover");
        var eye=new Vector3(0,3,-5);
        var focus=flyer.mainHurtBox.position;
        CameraRigController.aim=new Ray(eye,(focus-eye).normalized);
        new CharacterBody(Vector3.Lerp(eye,focus,.2f)){isFlying=true};
        Check(AscentSkillDef.Select(owner)==flyer,"Camera reticle picks visible hovering hurtbox");
        Physics.hidden=focus;
        Check(!AscentSkillDef.Select(owner),"No blocked lock or selection behind character");
        dash=Create(new Vector3(3.5f,0,20));
        Check(!AscentSkillDef.Select(dash.characterBody),"Normal cone for ground foe");
        dash.target.isFlying=true;
        Check(AscentSkillDef.Select(dash.characterBody)==dash.target,"Additional assist for flyer");

        foreach(int hz in new[]{30,50,120})
        foreach(var point in new[]{new Vector3(0,14,32),new Vector3(0,-14,32),Vector3.up*22,
            Vector3.down*24,new Vector3(0,40,83)})
        {
            Time.fixedDeltaTime=1f/hz;
            // Final case places the body origin out of range but the actual
            // visible main hurtbox inside it, from lock through detonation.
            var offset=point.z>80 ? Vector3.back*12 : Vector3.zero;
            dash=Create(point-offset);
            flyer=dash.target;
            flyer.isFlying=true;
            flyer.mainHurtBox=new HurtBox{healthComponent=flyer.healthComponent,offset=offset};
            dash.characterBody.inputBank.aim=point.normalized;
            Physics.floor=Math.Min(0,point.y)-15;
            Check(AscentSkillDef.Select(dash.characterBody)==flyer,"Acquire above or below");
            dash.OnEnter();
            float bottom=point.y;
            while(dash.fixedAge<dash.duration)
            {
                dash.Step();
                var at=dash.characterBody.corePosition;
                Check(at.y>=Physics.floor+.999f,"Do not punch through floor below flyer");
                if(StormFX.marks>0) bottom=Math.Min(bottom,at.y);
            }
            Check(bottom<point.y-1 && Math.Abs((dash.characterBody.corePosition-point).magnitude-48)<.04f,
                "Carry through the airborne foe before pulling clear");
            Check(flyer.healthComponent.hits==1 && StormFX.bursts==1 && Near(AscentShot.latest.at,point),
                "Blast hits the selected airborne hurtbox once");
            dash.OnExit();
        }

        // A server observing the client's motor samples can see the caster
        // stop at a large wing, or cross a strafing foe between snapshots.
        Time.fixedDeltaTime=.02f;
        foreach(string scene in new[]{"wing","shell","wall","unrelated","underneath","strafe","teleport","blocked sweep"})
        {
            var point=new Vector3(0,12,40);
            bool strafe=scene=="strafe" || scene=="teleport" || scene=="blocked sweep";
            float lateral=scene=="teleport" ? 20 : 3;
            dash=Create(strafe ? point+Vector3.left*lateral : point);
            dash.isAuthority=false;
            flyer=dash.target;
            flyer.isFlying=true;
            dash.OnEnter();
            Advance(dash,3.93f);
            if(strafe)
            {
                dash.characterBody.corePosition=point+new Vector3(0,4,-4);
                dash.Step();
                flyer.corePosition=point+Vector3.right*lateral;
                dash.characterBody.corePosition=point+new Vector3(0,-4,4);
                if(scene=="blocked sweep") Physics.wall=point.z-1;
            }
            else if(scene=="underneath")
            {
                flyer.height=8;
                dash.characterBody.height=4;
                dash.characterBody.corePosition=point-Vector3.up*5;
            }
            else
            {
                dash.characterBody.corePosition=point+Vector3.back*5;
                var touched=scene=="unrelated" ? new CharacterBody(point) : flyer;
                Physics.nearby=new[]{new Collider(touched,Vector3.back*5,scene=="shell")};
                if(scene=="wall") Physics.wall=point.z-2;
            }
            Advance(dash,dash.duration);
            int hits=scene=="wing" || scene=="shell" || scene=="underneath" || scene=="strafe" ? 1 : 0;
            Check(flyer.healthComponent.hits==hits && StormFX.marks==hits && StormFX.bursts==hits,
                "Observed airborne contact: "+scene);
            if(hits==1) Check(Near(AscentShot.latest.at,flyer.corePosition),"Track flyer through delayed blast");
            dash.OnExit();
        }
    }

    static void Timelines()
    {
        // A diving flyer can cross the player's starting altitude during
        // the charge. Its live position guides the dive, never the climb.
        Time.fixedDeltaTime=.02f;
        var rising=Create(new Vector3(0,36,25));
        rising.target.isFlying=true;
        rising.OnEnter();
        while (rising.fixedAge<Balance.AscentDive-.1f)
        {
            float before=rising.characterBody.corePosition.y;
            if (rising.fixedAge>1.25f) rising.target.corePosition=Vector3.forward*25;
            rising.Step();
            Check(rising.characterBody.corePosition.y>=before-.001f,"Falling target pulled launch down");
        }
        Check(Mathf.Abs(rising.characterBody.corePosition.y-(Balance.AscentHeight+36))<.01f,"Fixed launch height");
        rising.OnExit();
        foreach(int hz in new[]{30,50,60,72,120})
        foreach(bool audio in new[]{true,false})
        foreach(Vector3 point in new[]{new Vector3(0,0,5), new Vector3(0,0,97.2f),
            new Vector3(3,30,20),new Vector3(-5,-52,55)})
        {
            Time.fixedDeltaTime=1f/hz;
            var dash=Create(point);
            RayAudio.available=audio;
            var motor=dash.characterMotor;
            motor.isGrounded=true;
            motor.gravityParameters.channeledAntiGravityGranterCount=1;
            motor.velocity=Vector3.left*20;
            dash.characterBody.buffs=1;
            dash.OnEnter();
            var calls=RayAudio.calls;
            Check(calls.Count==1 && calls[0].cue==RayAudio.Cue.Ascent && calls[0].owner==dash.characterBody &&
                calls[0].elapsed==0,"Start Ascent audio once on entry");
            Check(audio ? Util.sounds.Count==0 : Util.sounds.Count==1 && Util.sounds[0]=="Play_golem_laser_charge",
                "Native charge only when custom audio unavailable");
            Check(dash.Charging && motor.velocity==Vector3.zero && dash.characterBody.buffs==2 &&
                dash.characterBody.landing.InSequence,"Charge, own steering and shield");
            Check(motor.gravityParameters.channeledAntiGravityGranterCount==2,"Preserve flight grant");
            dash.characterBody.inputBank.aim=Vector3.back;
            float apex=0, contact=-1, blast=-1, speed=220;
            while (dash.fixedAge<dash.duration)
            {
                motor.moveDirection=Vector3.left;
                int trails=StormFX.trails;
                dash.Step();
                var at=dash.characterBody.corePosition;
                apex=Mathf.Max(apex,at.y);
                int native=audio ? 0 : dash.fixedAge<Balance.AscentRoar ? 1 : dash.fixedAge<Balance.AscentDive ? 2 : 3;
                Check(Util.sounds.Count==native && (native<2 || Util.sounds[1]=="Play_wWormRoar") &&
                    (native<3 || Util.sounds[2]=="Play_loader_shift_release"),"Native roar and release timing or duplicate audio");
                Check(calls.Count==1+StormFX.bursts,"One Blast cue exactly at visual detonation");
                Check(motor.moveDirection==Vector3.zero,"Skill owns steering");
                if(dash.fixedAge<Balance.AscentCharge)
                    Check(dash.Charging && !motor.ungrounded && at==Vector3.zero,"No wind-up travel");
                else
                    Check(!dash.Charging && motor.ungrounded,"Lift after charge");
                if(dash.fixedAge<Balance.AscentDive)
                    Check(at.x==0 && at.z==0,"Entire ascent must stay above launch point");
                if(dash.fixedAge>=Balance.AscentApex-.04f && dash.fixedAge<Balance.AscentDive)
                    Check(StormFX.trails==trails && StormFX.sparks==1,"Trail disappears at crest after sky spark");
                if(dash.fixedAge<Balance.AscentBlast)
                    Check(!dash.target.healthComponent.hit && StormFX.bursts==0 && AscentShot.latest.impacts==0 &&
                        dash.characterBody.buffs==2,"No damage before delayed blast, shield remains active");
                if(StormFX.marks>0 && contact<0) contact=dash.fixedAge;
                if(contact>=0)
                {
                    float current=motor.velocity.magnitude;
                    Check(current<=speed+.03f,"No late acceleration on the runout");
                    speed=current;
                    if(dash.fixedAge>=Balance.AscentCoast) Check(current==0,"No drift on recovery");
                    if(dash.fixedAge>=Balance.AscentPass && dash.fixedAge<=Balance.AscentBlast)
                        Check(trails<StormFX.trails,"Dive trail continues after fly-by");
                }
                if(dash.target.healthComponent.hit && blast<0)
                {
                    blast=dash.fixedAge;
                    float distance=(at-point).magnitude;
                    Check(speed>65 && distance>28 && distance<40,"Clear of the target and still moving at blast");
                }
            }
            Check(Math.Abs(apex-(Balance.AscentHeight+Mathf.Max(point.y,0)))<.01f,"Reach crest");
            Check(Mathf.Abs(contact-Balance.AscentImpact)<.05f,$"Actual contact at {contact} ({hz} Hz)");
            Check(blast>=Balance.AscentBlast && blast-Balance.AscentBlast<=Time.fixedDeltaTime+.001f,
                $"Delayed blast at {blast} ({hz} Hz)");
            Check(Math.Abs(blast-contact-.25f)<.055f,"Quarter second between fly-by and blast");
            Check(calls[1].cue==RayAudio.Cue.Blast && calls[1].owner==dash.characterBody &&
                Math.Abs(calls[1].elapsed-(blast-Balance.AscentBlast))<.00001f,"Blast audio owner and fixed-step offset");
            Check(StormFX.roars==(audio?0:1) && StormFX.bursts==1 && StormFX.surges==1 && StormFX.explosions==1 && StormFX.sparks==1 &&
                StormFX.marks==1,"Single launch, mark and delayed explosion");
            Check(AscentShot.latest.impacts==1 && Near(AscentShot.latest.at,point),"Camera follows detonation");
            Check(Math.Abs((dash.characterBody.corePosition-point).magnitude-Balance.AscentRunout)<.02f,"Full fly-by");
            Check(dash.target.healthComponent.hits==1 && dash.target.healthComponent.damage==6500,"500x direct once");
            Check(calls.TrueForAll(c=>c.stops==0),"No premature stop during Ascent");
            dash.OnExit();
            Check(calls.Count==2 && calls.TrueForAll(c=>c.stops==(audio?1:0)),"Release both audio handles on exit");
            Check(motor.velocity==Vector3.zero && motor.gravityParameters.channeledAntiGravityGranterCount==1 &&
                !dash.rig.active && AscentShot.latest.closed && dash.characterBody.buffs==1 &&
                !dash.characterBody.landing.InSequence,"Cleanup at end of shot");
        }
    }

    static void Runout()
    {
        Check(Balance.AscentRunout==48 && Balance.AscentImpact==4 && Balance.AscentPass==4.14f &&
            Balance.AscentBlast==4.25f && Balance.AscentCoast==4.60f && Balance.AscentLength==5.65f,
            "Keep contact, fly-by, blast and recovery timings");
        Time.fixedDeltaTime=.02f;
        foreach(var scenario in new[]{"clear","wall","pack","closing wall"})
        {
            var point=Vector3.forward*45;
            var dash=Create(point);
            var straight=(Vector3.forward+Vector3.up*.22f).normalized;
            Physics.floor=-1;
            if(scenario=="wall") Physics.wall=70;
            var foe=scenario=="pack" ? new CharacterBody(point+straight*18) : null;
            dash.OnEnter();
            Advance(dash,Balance.AscentImpact-.05f);
            bool stopped=false;
            while(dash.fixedAge<dash.duration)
            {
                if(scenario=="closing wall" && dash.fixedAge>4.04f)
                    Physics.wall=dash.fixedAge<4.3f ? 60 : 500;
                var heading=dash.rig.heading;
                dash.Step();
                var at=dash.characterBody.corePosition;
                Check(at.z<=Physics.wall-.5f && at.y>=-.001f,"Swept capsule clearance: "+scenario);
                Check(Vector3.Dot(heading,dash.rig.heading)>.75f,"Smooth ground pullout: "+scenario);
                if(foe) Check((at-foe.corePosition).magnitude>5,"Avoid flying through the next enemy");
                if(scenario=="closing wall")
                {
                    if(dash.fixedAge>4.15f && dash.fixedAge<4.25f && dash.characterMotor.velocity==Vector3.zero)
                        stopped=true;
                    if(dash.fixedAge>4.31f) Check(dash.characterMotor.velocity.magnitude<83,"No catch-up surge after obstruction");
                }
            }
            var exit=dash.characterBody.corePosition-point;
            if(scenario=="closing wall") Check(stopped && exit.magnitude<34,"New wall stops coast");
            else Check(Math.Abs(exit.magnitude-48)<.02f && exit.z>12,"Find a long forward exit: "+scenario);
            if(scenario=="clear") Check(Near(exit,straight*48),"Straight departure in open ground");
            Check(dash.target.healthComponent.hits==1 && Near(AscentShot.latest.at,point) &&
                (!foe || !foe.healthComponent.hit),"Exit route never retargets the blast");
            dash.OnExit();
        }
    }

    static void Contacts()
    {
        Time.fixedDeltaTime=.02f;
        var dash=Create(Vector3.forward*45);
        var friend = new CharacterBody(Vector3.forward*44) {height=14};
        friend.teamComponent.teamIndex=TeamIndex.Player;
        var near = new CharacterBody(Vector3.forward*46) {height=7};
        var wall = new CharacterBody(Vector3.forward*47) {height=12};
        Physics.hidden=wall.corePosition;
        var player = new CharacterBody(Vector3.forward*43) {isPlayerControlled=true,height=10};
        Physics.nearby=new[]{new Collider(dash.target),new Collider(friend),new Collider(near),new Collider(near),
            new Collider(wall),new Collider(player)};
        Physics.floor=-1;
        dash.OnEnter();
        while (dash.fixedAge < dash.duration)
        {
            if(dash.fixedAge>Balance.AscentDive && dash.fixedAge<Balance.AscentImpact)
                dash.target.corePosition+=Vector3.right*.12f;
            if(dash.fixedAge>Balance.AscentPass && dash.fixedAge<Balance.AscentBlast-Time.fixedDeltaTime)
                dash.target.corePosition+=Vector3.right*.025f;
            dash.Step();
            Check(dash.characterBody.corePosition.y>=-.001f,"Floor clearance");
            if(dash.fixedAge>Balance.AscentPass && dash.fixedAge<Balance.AscentBlast)
                Check(!near.healthComponent.hit && Near(AscentShot.latest.tracked,dash.target.corePosition) &&
                    AscentShot.latest.model==dash.rig,
                    "Camera holds original enemy through fly-by");
        }
        Check(dash.target.healthComponent.hits==1 && Near(AscentShot.latest.at,dash.target.corePosition),
            "Follow moving target through dive and delayed blast");
        Check(dash.characterBody.corePosition.z>dash.target.corePosition.z+3,"Pull out beyond ground target");
        Check(StormFX.explosions==2,"One primary and one visible secondary burst");
        Check(near.healthComponent.hits==1 && near.healthComponent.damage==65 && near.healthComponent.proc==0,
            "Single 500% splash despite duplicate hurtboxes");
        Check(!friend.healthComponent.hit && !wall.healthComponent.hit && !player.healthComponent.hit,
            "Spare allies, players and occluded foes");
        dash.OnExit();

        foreach (var scenario in new[]{"wall","death","teleport","team","immune","interrupt","after pass","cancel hold"})
        {
            var cast=Create(Vector3.forward*50);
            cast.OnEnter();
            Advance(cast,scenario=="after pass" || scenario=="cancel hold"?Balance.AscentPass:1.6f);
            if(scenario=="wall") Physics.wall=44;
            if(scenario=="death" || scenario=="after pass") cast.target.healthComponent.alive=false;
            if(scenario=="teleport") cast.target.corePosition=Vector3.forward*500;
            if(scenario=="team") cast.target.teamComponent.teamIndex=TeamIndex.Player;
            if(scenario=="immune") cast.target.healthComponent.reject=true;
            if(scenario!="interrupt" && scenario!="cancel hold") Advance(cast,cast.duration);
            cast.OnExit();
            Check(RayAudio.calls.Count==1+StormFX.bursts && RayAudio.calls.TrueForAll(c=>c.stops==1),
                "No phantom Blast or leaked audio on "+scenario);
            Check(!cast.target.healthComponent.hit && cast.characterBody.buffs==0 && !cast.characterBody.landing.InSequence &&
                StormFX.explosions==0 && !cast.rig.active && AscentShot.latest.closed,"Cleanup "+scenario);
            if(scenario=="wall") Check(cast.characterBody.corePosition.z<44 && StormFX.bursts==0 && StormFX.marks==0,
                "Wall stops crossing");
            if(scenario=="cancel hold") Check(StormFX.marks==1 && StormFX.bursts==0,"Interruption before blast");
        }
    }

    static void Framing()
    {
        foreach (var scenario in new[]{"tie","death","cover","range","stable"})
        {
            var dash=Create(Vector3.forward*30);
            var point=dash.target.corePosition;
            var giant=new CharacterBody(point+Vector3.left*3){radius=4};
            var tall=new CharacterBody(point+Vector3.right*2){height=6};
            var distant=new CharacterBody(point+Vector3.right*7){height=15};
            if(scenario=="tie") dash.target.height=8;
            Physics.nearby=new[]{new Collider(tall),new Collider(giant),new Collider(distant)};
            dash.OnEnter();
            Advance(dash,Balance.AscentPass);
            var shot=AscentShot.latest;
            Check(Near(shot.tracked,point),"Largest enemy must never steal the camera");
            if(scenario=="death") giant.healthComponent.alive=false;
            if(scenario=="cover") Physics.hidden=giant.corePosition;
            if(scenario=="range") giant.corePosition=point+Vector3.left*10;
            if(scenario=="stable") giant.corePosition+=Vector3.forward;
            tall.height=20;
            dash.target.corePosition+=Vector3.right*.27f;
            Advance(dash,Balance.AscentBlast-.02f);
            Check(Near(shot.tracked,dash.target.corePosition) && shot.impacts==0,
                "Track the selected victim during the hold: "+scenario);
            Advance(dash,Balance.AscentBlast+.03f);
            Check(shot.impacts==1 && Near(shot.at,dash.target.corePosition),"Stay on detonation");
            dash.OnExit();
        }
    }

    static void Replication()
    {
        Time.fixedDeltaTime=.02f;
        var caster=Create(Vector3.forward*45);
        NetworkServer.active=false;
        caster.OnEnter();
        var writer=new NetworkWriter();
        caster.OnSerialize(writer);
        var remote=new DragonAscent { isAuthority=false };
        remote.OnDeserialize(new NetworkReader(writer));
        Run.FixedTimeStamp.now.t+=.16f;
        NetworkServer.active=true;
        remote.OnEnter();
        Check(remote.target==caster.target && Math.Abs(remote.fixedAge-.16f)<.001 && remote.characterBody.buffs==1,
            "Share lock and start time, grant protection on server");
        var calls=RayAudio.calls;
        Check(calls.Count==2 && calls[1].cue==RayAudio.Cue.Ascent && calls[1].owner==remote.characterBody &&
            Math.Abs(calls[1].elapsed-remote.fixedAge)<.00001f,"Late observer seeks into Ascent audio");
        NetworkServer.active=false;
        Advance(caster,.16f);
        while (caster.fixedAge<caster.duration)
        {
            NetworkServer.active=false;
            caster.Step();
            remote.characterBody.corePosition=caster.characterBody.corePosition;
            NetworkServer.active=true;
            remote.Step();
            Check(remote.characterMotor.velocity==Vector3.zero,"Replica never drives client");
        }
        Check(caster.target.healthComponent.hits==1 && StormFX.explosions==1 && StormFX.bursts==2,
            "Only the server damages, both observers see the burst");
        foreach(var body in new[]{caster.characterBody,remote.characterBody})
            Check(calls.FindAll(c=>c.owner==body && c.cue==RayAudio.Cue.Blast).Count==1,"One blast per observer");
        remote.OnExit();
        Check(calls.Count==4 && calls.TrueForAll(c=>c.stops==(c.owner==remote.characterBody?1:0)),
            "Observer cleanup preserves other cast's audio");
        caster.OnExit();
        Check(calls.TrueForAll(c=>c.stops==1),"All observer audio cleaned up");
        foreach(var scenario in new[]{"missing","friendly","player","occluded","range","invalid time"})
        {
            var bad=Create(Vector3.forward*50);
            bad.isAuthority=false;
            if(scenario=="missing") bad.target=null;
            if(scenario=="friendly") bad.target.teamComponent.teamIndex=TeamIndex.Player;
            if(scenario=="player") bad.target.isPlayerControlled=true;
            if(scenario=="occluded") Physics.hidden=bad.target.corePosition;
            if(scenario=="range") bad.target.corePosition=Vector3.forward*99;
            if(scenario=="invalid time") bad.OnDeserialize(new NetworkReader(new NetworkWriter {
                obj=bad.target.gameObject, time=float.NaN }));
            bad.OnEnter();
            if(scenario=="invalid time") Check(bad.fixedAge==0,"Reject nonfinite clock");
            else Check(bad.duration==0 && bad.characterBody.buffs==0 && calls.Count==0 && Util.sounds.Count==0,
                "Reject invalid remote lock without playing audio "+scenario);
            bad.OnExit();
        }
    }

    static void Landings()
    {
        Time.fixedDeltaTime=.02f;
        foreach(bool host in new[]{false,true})
        foreach(bool after in new[]{false,true})
        {
            NetworkServer.active=host;
            var dash=Create(Vector3.forward*50);
            var motor=dash.characterMotor;
            float itemSpeed=0;
            motor.onHitGroundAuthority+=(ref CharacterMotor.HitGroundInfo info)=>itemSpeed=info.velocity.y;
            dash.OnEnter();
            Advance(dash,Balance.AscentDive+.14f);
            if(after)
            {
                Advance(dash,dash.duration);
                dash.OnExit();
                UpdateLanding(dash);
                motor.velocity=Vector3.down*90;
                for(int i=0;i<40;i++) UpdateLanding(dash);
            }
            var actual=motor.velocity;
            var impact=motor.Land(-90);
            Check(impact.velocity==new Vector3(3,0,-4) && itemSpeed==-90 && actual==motor.velocity,
                "Keep motor and equipment events while shielding the landing");
            if(!after) dash.OnExit();
            Check(motor.Listeners==1 && motor.Land(-90).velocity.y==-90,"Later falls are normal");
        }
        NetworkServer.active=true;
        // The upward part of a ground fly-by must not cancel the protected
        // landing if the pass takes the caster over the edge of a platform.
        Time.fixedDeltaTime=1f/30;
        var skim=Create(Vector3.forward*22);
        Physics.floor=-1;
        skim.OnEnter();
        bool lifted=false;
        while(skim.fixedAge<skim.duration)
        {
            skim.Step();
            if(skim.fixedAge>Balance.AscentImpact && skim.characterMotor.velocity.y>.05f) lifted=true;
            UpdateLanding(skim);
        }
        skim.OnExit();
        Check(lifted && skim.characterMotor.Land(-90).velocity.y==0,"Shield through skim over ledge");
        Time.fixedDeltaTime=.02f;
        foreach(var reason in new[]{"jump","rise","hover","authority","disable","dead","interrupt",
            "boots","soft","immune"})
        {
            var dash=Create(Vector3.forward*30);
            var motor=dash.characterMotor;
            dash.OnEnter();
            Advance(dash,reason=="interrupt"?Balance.AscentDive+.14f:dash.duration);
            Check(motor.Listeners==1,"Dive armed "+reason);
            dash.OnExit();
            if(reason=="jump") ++motor.jumpCount;
            if(reason=="rise") motor.velocity=Vector3.up;
            if(reason=="authority") motor.hasEffectiveAuthority=false;
            if(reason=="disable") UpdateLanding(dash,"OnDisable");
            if(reason=="dead") dash.healthComponent.alive=false;
            if(reason=="boots") dash.characterBody.inventory.boots=1;
            if(reason=="immune") dash.characterBody.immune=true;
            for(int i=0;i<(reason=="hover"?8:1);i++) UpdateLanding(dash);
            float y=reason=="soft"?-20:-90;
            Check(motor.Land(y).velocity.y==y && motor.Listeners==0,"Clean landing listener "+reason);
        }
    }

    public static string Verify()
    {
        TargetSelection();
        Airborne();
        Timelines();
        Runout();
        Contacts();
        Framing();
        Replication();
        Landings();
        return $"{checks} Dragon Ascent checks passed with simulated reticle targeting, airborne contacts, 48 m coast, obstacles, delayed blast, audio fallback, replication and landing reports.";
    }

    public class Obj { public static implicit operator bool(Obj o) => o != null; }
    public class MonoBehaviour : Obj {}
    public class GameObject : Obj
    {
        public int layer;
        public CharacterBody body;
        public T GetComponent<T>() where T : class => body as T;
    }
    public class NetworkWriter
    {
        public GameObject obj;
        public float time;
        public void Write(GameObject value) => obj=value;
        public void Write(float value) => time=value;
    }
    public class NetworkReader
    {
        readonly NetworkWriter data;
        public NetworkReader(NetworkWriter source) {data=source;}
        public GameObject ReadGameObject()=>data.obj;
        public float ReadSingle()=>data.time;
    }
    public static class Run { public class FixedTimeStamp { public static FixedTimeStamp now=new FixedTimeStamp { t=30 }; public float t; } }
    public enum InterruptPriority { Death }
    public enum TeamIndex { Neutral, Player, Monster }
    public class TeamComponent : Obj { public TeamIndex teamIndex=TeamIndex.Monster; }
    public struct TeamMask
    {
        public static TeamMask GetUnprotectedTeams(TeamIndex team)=>new TeamMask();
        public bool HasTeam(TeamIndex team)=>team==TeamIndex.Monster;
    }
    public class GenericSkill { public CharacterBody characterBody; public bool ready=true; }
    public class SkillDef
    {
        public virtual bool CanExecute(GenericSkill slot)=>slot.ready;
        protected virtual EntityState InstantiateNextState(GenericSkill slot)=>new DragonAscent();
        public EntityState Next(GenericSkill slot)=>InstantiateNextState(slot);
    }
    public class EntityState
    {
        public virtual InterruptPriority GetMinimumInterruptPriority()=>InterruptPriority.Death;
        public virtual void OnSerialize(NetworkWriter w){}
        public virtual void OnDeserialize(NetworkReader r){}
    }
    public class InputBank : Obj
    {
        public Vector3 aim=Vector3.forward;
        public Ray GetAimRay()=>new Ray(Vector3.zero,aim);
    }
    public static class CameraRigController
    {
        public static Ray? aim;
        public static Ray ModifyAimRayIfApplicable(Ray input,GameObject owner,out float distance)
        { distance=0; return aim ?? input; }
    }
    public static class RoR2Content
    {
        public static class Items { public const int FallBoots=1; }
        public static class Buffs { public const int HiddenInvincibility=1; }
    }
    public class Inventory : Obj
    {
        public int boots;
        public int GetItemCountEffective(int item) => item==RoR2Content.Items.FallBoots ? boots : 0;
    }
    public class CharacterBody : Obj
    {
        public static List<CharacterBody> readOnlyInstancesList=new List<CharacterBody>();
        public bool immune,isPlayerControlled,isFlying;
        public HurtBox mainHurtBox;
        public int buffs;
        public GameObject gameObject;
        public InputBank inputBank=new InputBank();
        public TeamComponent teamComponent=new TeamComponent();
        public Inventory inventory=new Inventory();
        public HealthComponent healthComponent;
        public AscentLanding landing=new AscentLanding();
        public T GetComponent<T>() where T : class => landing as T;
        public Vector3 corePosition;
        public float radius=.5f, moveSpeed=7.5f, jumpPower=16, height=2;
        public CharacterBody(Vector3 p)
        {
            corePosition=p;
            gameObject=new GameObject {body=this};
            healthComponent=new HealthComponent {body=this};
            readOnlyInstancesList.Add(this);
        }
        public void AddBuff(int buff)=>++buffs;
        public void RemoveBuff(int buff)=>--buffs;
    }
    public class CharacterMotor : Obj
    {
        public struct HitGroundInfo { public Vector3 velocity, position; public bool isValidForEffect; }
        public delegate void HitGroundDelegate(ref HitGroundInfo impact);
        public event HitGroundDelegate onHitGroundAuthority;
        public bool isGrounded, hasEffectiveAuthority=true;
        public int jumpCount;
        public int Listeners => onHitGroundAuthority?.GetInvocationList().Length ?? 0;
        public HitGroundInfo Land(float y)
        {
            isGrounded=true;
            var info = new HitGroundInfo { velocity=new Vector3(3,y,-4), position=Vector3.right, isValidForEffect=true };
            onHitGroundAuthority?.Invoke(ref info);
            return info;
        }
        public Vector3 moveDirection, velocity;
        public struct Gravity { public int channeledAntiGravityGranterCount; }
        public Gravity gravityParameters;
        public CharacterMotor Motor => this;
        public bool ungrounded;
        public void ForceUnground() { ungrounded = true; isGrounded=false; }
    }
    public class Rig : Obj
    {
        public Vector3 heading;
        public bool active;
        public void AscentPose(Vector3 d,float elapsed) { active=true; heading=d; }
        public void EndAscent() { active=false; }
    }
    public class HealthComponent : Obj
    {
        public bool alive=true,reject;
        public CharacterBody body;
        public GameObject gameObject=>body.gameObject;
        public int hits;
        public bool hit=>hits>0;
        public float damage, proc;
        public void TakeDamage(DamageInfo info)
        {
            if(reject) { info.rejected=true; return; }
            ++hits; damage+=info.damage; proc=info.procCoefficient;
        }
    }
    public class HurtBox : Obj
    {
        public HealthComponent healthComponent;
        public HurtBox transform=>this;
        public Vector3 offset;
        public Vector3 position=>healthComponent.body.corePosition+offset;
    }
    public class Collider : Obj
    {
        readonly HurtBox hurt;
        public GameObject gameObject;
        public bool isTrigger;
        public Vector3 center;
        public float radius=.5f;
        public Collider(CharacterBody b,Vector3 offset=default,bool solid=false)
        {
            gameObject=solid ? b.gameObject : new GameObject();
            center=b.corePosition+offset;
            isTrigger=!solid;
            if(!solid) hurt=new HurtBox{healthComponent=b.healthComponent,offset=offset};
        }
        public T GetComponent<T>() where T:class=>hurt as T;
    }
    public class LayerIndex { public int mask; public static LayerIndex world=new LayerIndex(),entityPrecise=new LayerIndex(); }
    public enum QueryTriggerInteraction { Collide, Ignore }
    public struct Contact { public float distance; public Vector3 normal; }
    public static class Physics
    {
        public static float floor,wall;
        public static Vector3 hidden;
        public static Collider[] nearby;
        public static void Reset()
        {
            floor=-500; wall=500; hidden=Vector3.one*700; nearby=Array.Empty<Collider>();
        }
        public static Collider[] OverlapSphere(Vector3 point,float radius,int mask,QueryTriggerInteraction trigger)
        { Check(radius==6,"6 m blast"); return nearby; }
        public static int OverlapCapsuleNonAlloc(Vector3 a,Vector3 b,float radius,Collider[] buffer,int mask,
            QueryTriggerInteraction trigger)
        {
            int count=0;
            var path=b-a;
            foreach(var c in nearby)
            {
                float u=Mathf.Clamp01(Vector3.Dot(c.center-a,path)/Mathf.Max(.0001f,path.sqrMagnitude));
                if((a+path*u-c.center).magnitude<=radius+c.radius && count<buffer.Length) buffer[count++]=c;
            }
            return count;
        }
        public static bool Linecast(Vector3 a,Vector3 b,int mask,QueryTriggerInteraction trigger) =>
            b==hidden || a.z<wall && b.z>wall;
        public static bool Raycast(Vector3 p,Vector3 axis,out Contact hit,float distance,int mask,QueryTriggerInteraction trigger)
        {
            hit=new Contact{normal=Vector3.up,distance=axis.y<0?(floor-p.y)/axis.y:0};
            return p.y+distance*axis.y<=floor;
        }
        public static bool CapsuleCast(Vector3 bottom, Vector3 top,float radius,Vector3 axis,out Contact hit,
            float length,int mask,QueryTriggerInteraction trigger)
        {
            float z=axis.z>0?(wall-bottom.z-radius)/axis.z:float.PositiveInfinity;
            float y=axis.y<0?(floor-bottom.y+radius)/axis.y:float.PositiveInfinity;
            hit=new Contact{distance=Math.Min(z,y)};
            return hit.distance<=length;
        }
    }
    public static class NetworkServer { public static bool active=true; }
    public static class Time { public static float fixedDeltaTime; }
    public enum DamageSource { Utility }
    public class DamageInfo
    {
        public object attacker,inflictor;
        public Vector3 position,force;
        public float damage,procCoefficient;
        public bool crit,rejected;
        public DamageSource damageType;
    }
    public class GlobalEventManager : Obj
    {
        public static GlobalEventManager instance=new GlobalEventManager();
        public float CalculateImpactOverspeed(float speed,CharacterBody body)=>Math.Max(0,speed-body.jumpPower-20);
        public bool IsImmuneToFallDamage(CharacterBody body)=>body.immune;
        public void OnHitEnemy(DamageInfo hit,object target){}
        public void OnHitAll(DamageInfo hit,object target){}
    }
    public class AscentShot : Obj
    {
        public static AscentShot latest;
        public int impacts;
        public Vector3 at,tracked;
        public Rig model;
        public bool closed;
        public static AscentShot Begin(CharacterBody caster,CharacterBody target,float t)=>latest=new AscentShot();
        public void Impact(Vector3 p) {++impacts;at=p;}
        public void Track(Vector3 p)=>tracked=p;
        public void SetRig(Rig r)=>model=r;
        public void Close()=>closed=true;
    }
    public static class StormFX
    {
        public static int roars,explosions,bursts,surges,sparks,marks,trails;
        public static void Reset()=>roars=explosions=bursts=surges=sparks=marks=trails=0;
        public static void AscentCharge(DragonAscent cast,Vector3 a,Vector3 d){}
        public static void AscentSurge(CharacterBody caster,Vector3 d,float elapsed)=>++surges;
        public static void AscentTrail(Vector3 from,Vector3 to)=>++trails;
        public static void AscentMark(CharacterBody victim,Vector3 p,float duration)
        {
            Check(duration>0 && duration<Balance.AscentBlast-Balance.AscentDive+.001f,"Mark leads the blast");
            ++marks;
        }
        public static void SkySpark(CharacterBody caster,float elapsed)=>++sparks;
        public static void AscentExplosion(Vector3 p,float size=Balance.AscentRadius)=>++explosions;
        public static void AscentBurst(Vector3 p)=>++bursts;
        public static void Gust(Vector3 start){}
    }
    public static class Util
    {
        public static readonly List<string> sounds=new List<string>();
        public static void PlaySound(string name,object obj)
        {
            sounds.Add(name);
            if(name=="Play_wWormRoar")++StormFX.roars;
        }
    }
    internal sealed class RayAudio
    {
        internal enum Cue { Ascent, Blast, Evolution, Meteor }
        internal static readonly List<RayAudio> calls=new List<RayAudio>();
        internal static bool available;
        internal CharacterBody owner;
        internal Cue cue;
        internal float elapsed;
        internal int stops;
        internal static RayAudio Play(Cue cue,CharacterBody body,float elapsed=0f)
        {
            var request=new RayAudio{cue=cue,owner=body,elapsed=elapsed};
            calls.Add(request);
            return available ? request : null;
        }
        internal void Stop()=>stops++;
    }
    public abstract class StormSkill : EntityState
    {
        public CharacterBody characterBody=new CharacterBody(Vector3.zero);
        public CharacterMotor characterMotor=new CharacterMotor();
        public HealthComponent healthComponent=>characterBody.healthComponent;
        public GameObject gameObject=>characterBody.gameObject;
        public bool isAuthority=true;
        public float duration,damageStat=13,age,fixedAge;
        public Rig rig=new Rig();
        protected StormSkill() { characterBody.teamComponent.teamIndex=TeamIndex.Player; }
        protected abstract string Move {get;}
        protected abstract float Seconds {get;}
        protected abstract void Tick();
        public virtual void OnEnter()=>duration=Seconds;
        public virtual void OnExit(){}
        public void Step()
        {
            fixedAge+=Time.fixedDeltaTime;
            Tick();
            characterBody.corePosition+=characterMotor.velocity*Time.fixedDeltaTime;
            UpdateLanding((DragonAscent)this);
        }
        protected bool RollCrit()=>false;
        protected DamageSource HitType(DamageSource source)=>source;
    }
    /* balance */
    /* skill */
    /* landing */
    /* state */
}
