    private static BattleBond Cast(CharacterBody caster,float age=0)
    {
        var cast=new BattleBond {characterBody=caster};
        cast.OnDeserialize(new NetworkReader {value=Time.time-age});
        cast.OnEnter();
        return cast;
    }

    private static void CheckStage()
    {
        CameraRigController.readOnlyInstancesList.Clear();
        Time.time=20;
        Stage.instance=new Stage();
        NetworkServer.active=true;
        var owner=Add(10);
        var friend=Add(20);
        var caster=owner.targetBody;
        var teammate=friend.targetBody;
        var dead=new CharacterBody {alive=false};
        var enemy=new CharacterBody {isPlayerControlled=false};
        var bodies=CharacterBody.readOnlyInstancesList;
        bodies.AddRange(new[]{caster,teammate,dead,enemy});
        const int marker=SurvivorPack.BondSpotlightBuff, cover=RoR2Content.Buffs.HiddenInvincibility;
        caster.power.ready=false;
        Cast(caster).OnExit();
        caster.power.ready=true;
        Cast(caster,4f).OnExit();
        Check(!Stage.instance.GetComponent<BondShown>() && !SharedPlaying,"rejected or expired activation consumed stage");
        var first=Cast(caster,.45f);
        var shot=owner.owner as BondShot;
        Check(shot && SharedPlaying && friend.owner==shot && caster.HasBuff(marker),"first cast shared");
        Check(caster.HasBuff(cover) && teammate.HasBuff(cover) && !enemy.HasBuff(cover) && !dead.HasBuff(cover),
            "only living players protected");
        float deadline=teammate.expires[cover];
        dead.alive=true;
        Time.time+=.4f;
        first.TickAt(.85f);
        Check(Math.Abs(dead.expires[cover]-deadline)<.001f && deadline==teammate.expires[cover] &&
            Math.Abs(deadline-23.5f)<.001f,"revives share adjusted deadline");
        var second=Cast(teammate);
        Check(!teammate.HasBuff(marker) && friend.owner==shot,"second simultaneous user replaced first");
        second.OnExit();
        first.OnExit();
        Check(!SharedPlaying && !caster.power.Channeling && owner.owner==null && friend.owner==null,"exit release");

        Time.time+=100;
        owner.targetBody=new CharacterBody();
        var again=Cast(owner.targetBody);
        Check(owner.owner!=null && friend.owner==null && !SharedPlaying && !teammate.HasBuff(cover),
            "respawn or second cast reopened team shot");
        again.OnExit();
        Stage.instance=new Stage();
        Application.isBatchMode=true;
        var next=Cast(teammate);
        Check(teammate.HasBuff(marker) && !SharedPlaying && caster.HasBuff(cover),"headless server did not reset per stage");
        next.OnExit();
        Application.isBatchMode=false;
        NetworkServer.active=false;
        bodies.Clear();
    }

    private static void CheckReplication()
    {
        CameraRigController.readOnlyInstancesList.Clear();
        var local=Add(5);
        var remote=Add(20);
        var other=Add(30);
        var busy=Add(50);
        object foreign=busy.owner=new object();
        var subject=local.targetBody;
        other.localUserViewer.cachedBodyObject=other.targetBody.gameObject;
        var ascent=AscentShot.Begin(other.targetBody,subject,0);
        var coCaster=Cast(remote.targetBody);
        var competing=(BondShot)remote.owner;
        var cast=Cast(subject);
        var shot=(BondShot)local.owner;
        Check(shot && !SharedPlaying && remote.owner==competing && other.owner==ascent,"immediate local shot");

        // The stage-winning buff reaches this peer after both skill states.
        Time.time+=.3f;
        subject.AddTimedBuff(SurvivorPack.BondSpotlightBuff,2);
        shot.LateUpdate();
        competing.LateUpdate();
        ascent.StepForTest();
        shot.LateUpdate();
        Check(SharedPlaying && local.owner==shot && remote.owner==shot && other.owner==shot && busy.owner==foreign,
            "late marker must displace private Bond and Ascent only");
        Check(!shot.IsHudAllowed(remote) && !shot.IsUserLookAllowed(remote) && !shot.IsUserControlAllowed(remote)
            && shot.IsUserControlAllowed(busy),"shared input ownership");
        Check(!AscentShot.Begin(other.targetBody,subject,0),"Ascent interrupted the shared shot");
        var before=new CameraState {position=Vector3.one*100,fov=61};
        var pose=before;
        shot.GetCameraState(remote,ref pose);
        Check(pose.position.sqrMagnitude<45 && pose.fov<50,"remote viewport failed to frame caster");
        var joiner=Add(2);
        Time.time+=2.1f;
        shot.LateUpdate();
        Check(joiner.owner==shot && remote.owner==shot && SharedPlaying,"late viewer or early buff expiry");
        coCaster.OnExit();
        Check(remote.owner==shot,"competing cast cleared active shot");
        Time.time+=1.21f;
        shot.LateUpdate();
        Check(!SharedPlaying && remote.owner==null && joiner.owner==null && other.owner==null &&
            remote.currentCameraState.position==before.position && remote.currentCameraState.fov==before.fov &&
            busy.owner==foreign && shot.IsUserControlAllowed(remote),"shared release, camera or duration");
        cast.OnExit();

        // A peer with no local caster view receives the buff first.
        var distant=new CharacterBody();
        distant.AddTimedBuff(SurvivorPack.BondSpotlightBuff,3.6f);
        var peer=Cast(distant,.2f);
        var shared=(BondShot)remote.owner;
        Check(shared && shared.body==distant && SharedPlaying,"buff before state on remote client");
        distant.alive=false;
        shared.LateUpdate();
        Check(remote.owner==null && local.owner==null && !SharedPlaying,"shared death restoration");
        peer.OnExit();
    }

    public static void Verify()
    {
        CameraRigController.readOnlyInstancesList.Clear();
        Physics.wall=float.PositiveInfinity;
        Time.time=0;
        var owner=Add(0);
        var friend=Add(3);
        var viewer=Add(1);
        var taken=Add(8);
        var subject=owner.targetBody;
        viewer.targetBody=taken.targetBody=subject;
        object prior=taken.owner=new object();
        var model=new DrakeRig();
        var shot=Begin(subject,model,0);
        Check(owner.owner==shot && viewer.owner==shot && friend.owner==null && taken.owner==prior,"Battle Bond scope");
        Check(!shot.IsUserControlAllowed(owner) && !shot.IsHudAllowed(owner) && !shot.IsUserLookAllowed(owner),"local controls");
        Check(shot.IsUserControlAllowed(friend) && shot.IsHudAllowed(friend),"other players remain free");
        var geometry=new BondGeometry();
        var last=Vector3.zero;
        int cuts=0, peak=0;
        for(int i=0;i<=432;++i)
        {
            float t=Time.time=i/120f;
            var pose=new CameraState { fov=71,position=Vector3.right*i };
            shot.GetCameraState(owner,ref pose);
            if (i>0 && Vector3.Distance(pose.position,last)>.7f) ++cuts;
            last=pose.position;
            Check(pose.position.sqrMagnitude<45 && pose.fov>=37 && pose.fov<=48,"camera bounds");
            var line=pose.rotation*Vector3.forward;
            if (t<.93f || t>=BondClock.Reveal) Check(line.z<-.45f,"faces the caster");
            if (t>1.83f && t<2.34f)
            {
                var toHub=(model.NinjaStarCenter-pose.position).normalized;
                Check(line.z>.85f && Vector3.Dot(toHub,line)>.999f,"centre on the growing shuriken");
            }
            if (i==49) viewer.owner=prior;
            if (i==100) {
                Physics.wall=.69f;
                var clipped=pose;
                shot.GetCameraState(owner,ref clipped);
                Check(clipped.fov>pose.fov && clipped.position.sqrMagnitude<pose.position.sqrMagnitude,"wall clearance");
                Physics.wall=float.PositiveInfinity;
            }
            geometry.Build(t,model.NinjaStarCenter,Euler(9,-15,0));
            if (t<1.26f) Check(BondGeometry.FormScale(t)==0,"early shuriken");
            if (t>1.27f && t<2.14f)
                Check(BondGeometry.FormScale(t)>BondGeometry.FormScale(t-.01f),"blade growth");
            if (t>=2.19f) Check(BondGeometry.FormScale(t)==1 && BondGeometry.FormSpin(t)==0,"form handoff");
            int count=geometry.points.Count;
            peak=Math.Max(count,peak);
            Check(count<65536 && count==geometry.colors.Count && geometry.faces.Count%3==0,"mesh sizes");
            if (t==0 || t>=BondClock.Length) Check(count==0,"effect cleanup");
            else if (t>.1f && t<3.45f) Check(count>0,"effect alive");
            float height=0;
            foreach(var v in geometry.points)
            {
                Check(Mathf.Abs(v.x)<=8 && Mathf.Abs(v.z)<=8 && v.y>=-3 && v.y<=7,"finite mesh bounds");
                height=Mathf.Max(height,v.y);
            }
            foreach(int index in geometry.faces) Check(index>=0 && index<count,"triangle index");
            if (t<.9f) Check(height<1,"seal visible");
            if (t>2.15f && t<2.35f) Check(height>2.8f,"water covers reveal");
        }
        Check(cuts==2,"unexpected camera jump");
        shot.Close();
        Check(owner.owner==null && owner.currentCameraState.fov==71 && owner.currentCameraState.position.x==432 &&
            taken.owner==prior && viewer.owner==prior,"restore latest gameplay camera only");
        Check(Begin(subject,model,BondClock.Length)==null,"skip expired cast");
        var late=Begin(subject,model,1.2f);
        subject.alive=false;
        late.LateUpdate();
        Check(owner.owner==null,"death restores view");
        subject.alive=true;
        var personal=Begin(subject,model,0);
        var shared=new MegaShot();
        shared.Begin(friend.targetBody,new DrakeRig(),Time.time,0);
        personal.LateUpdate();
        shared.StepForTest();
        Check(!personal.closed && owner.owner==shared && friend.owner==shared,"Bond yields viewport, keeps water");
        personal.Close();
        Check(owner.owner==shared,"Bond release cannot end a shared evolution");
        shared.Close();
        CheckStage();
        CheckReplication();
        Console.WriteLine("PASS Battle Bond stage reset, remote cameras, control, protection, interrupts and 433 water frames. Peak vertices "+peak);
    }
}
