    // Included inside the production AscentShot by Camera.ps1.
    // Distance from the centre in half-screen units. A point at an edge
    // returns one. Account for camera bank, vertical FOV and aspect ratio.
    private static float ScreenOffset(CameraState view,Vector3 position,float aspect)
    {
        Vector3 v=position-view.position;
        float depth=Vector3.Dot(v,view.rotation*Vector3.forward);
        if(depth<=0)return float.PositiveInfinity;
        float x=Mathf.Abs(Vector3.Dot(v,view.rotation*Vector3.right))/aspect;
        float y=Mathf.Abs(Vector3.Dot(v,view.rotation*Vector3.up));
        return Mathf.Max(x,y)/(depth*Mathf.Tan(view.fov*.5f*Mathf.Deg2Rad));
    }

    private static int Sample(int hz,bool lowCeiling,bool airborne=false,bool below=false)
    {
        CameraRigController.readOnlyInstancesList.Clear();
        Time.time=0;
        Time.deltaTime=1f/hz;
        var start=new Vector3(43,17,-3);
        var axis=lowCeiling?Vector3.right:new Vector3(.6f,0,.8f);
        var side=Vector3.Cross(Vector3.up,axis);
        var caster=new CharacterBody{corePosition=start};
        caster.transform.forward=axis;
        // An overhead target has no horizontal direction. Use this case to
        // check the fallback to the caster's facing as well as a short rise.
        var aim=start+(lowCeiling?Vector3.up*2:below?axis*40-Vector3.up*80:airborne?axis*80+Vector3.up*18:axis*32);
        var enemy=new CharacterBody{corePosition=aim};
        var a=Add(10); var b=Add(20); var other=Add(30); var busy=Add(40);
        a.targetBody=b.targetBody=busy.targetBody=caster;
        a.localUserViewer.cachedBodyObject=b.localUserViewer.cachedBodyObject=busy.localUserViewer.cachedBodyObject=caster.gameObject;
        var spectator=Add(50);
        spectator.targetBody=caster;
        spectator.localUserViewer.cachedBodyObject=other.targetBody.gameObject;
        b.sceneCam.aspect=.5f;
        var external=new object();
        busy.owner=external;
        var shot=Begin(caster,enemy,0);
        Check(shot!=null && a.owner==shot && b.owner==shot && other.owner==null && busy.owner==external,"Ascent audience");
        Check(spectator.owner==null && shot.IsHudAllowed(spectator) && shot.IsUserControlAllowed(spectator) &&
            shot.IsUserLookAllowed(spectator),"A spectator following the caster saw the private shot");
        Check(!shot.IsUserControlAllowed(a) && !shot.IsUserLookAllowed(a) && !shot.IsHudAllowed(a)
            && shot.IsUserControlAllowed(other) && shot.IsHudAllowed(other),"Ascent controls");
        var gameplay=new CameraState{position=Vector3.back*7,rotation=Euler(13,-19,0),fov=73};
        var last=gameplay;
        int cuts=0,i=0;
        Vector3 point=aim,passEnd=aim;
        var rig=new DrakeRig();
        shot.SetRig(rig);
        bool crossed=false,detonated=false;
        float setupFov=0,blastFov=0;
        for(;(float)i/hz<Balance.AscentLength;i++)
        {
            float t=Time.time=(float)i/hz;
            string context=(lowCeiling?"overhead":below?"low target":airborne?"airborne":"ground")+" "+hz+" Hz, t="+t;
            if(!detonated)
            {
                // A lost target must not pull the camera across the map.
                if(lowCeiling && t>Balance.AscentDive)enemy.corePosition=Vector3.one*500;
                else point=enemy.corePosition=aim+side*t;
                shot.Track(point);
            }
            float lift=Mathf.InverseLerp(Balance.AscentCharge,Balance.AscentApex,t);
            float dive=Mathf.InverseLerp(Balance.AscentDive,Balance.AscentImpact,t);
            float pass=Balance.AscentTravel(t);
            // Feed a deterministic motor path including a constrained climb,
            // a ground skim and an aerial continuation past a flying enemy.
            float height=(Balance.AscentHeight+Mathf.Max(0,point.y-start.y))*lift*(.35f+.65f*lift);
            var crest=start+Vector3.up*(lowCeiling?Mathf.Min(2.5f,height):height);
            if(!crossed && t>=Balance.AscentImpact)
            {
                crossed=true;
                var exit=airborne?(point-crest).normalized:(axis+Vector3.up*.22f).normalized;
                passEnd=point+exit*Balance.AscentRunout;
            }
            caster.corePosition=Vector3.Lerp(Vector3.Lerp(crest,point,dive*dive),passEnd,pass);
            var nose=(point-crest).normalized;
            var right=Vector3.Cross(Vector3.up,nose);
            if (right.sqrMagnitude<.001f) right=side;
            rig.AscentForward=nose;
            rig.AscentUp=Vector3.Cross(nose,right).normalized;
            rig.AscentFace=caster.corePosition+nose*3.4f;
            if(!detonated && t>=Balance.AscentBlast)
            {
                detonated=true;
                shot.Impact(point);
                enemy.corePosition=Vector3.one*500;
                enemy.alive=false;
                shot.Track(enemy.corePosition);
            }
            shot.Update();
            var view=gameplay;
            shot.GetCameraState(a,ref view);
            a.currentCameraState=view;
            Check(!shot.closed && shot.point==point,"Ascent lost its moving target or impact point");
            Check(shot.struck==detonated && !shot.IsUserLookAllowed(a) && !shot.IsUserControlAllowed(a) &&
                !shot.IsHudAllowed(a) && a.owner==shot,"Ascent released or detonated early "+context);
            float dragon=ScreenOffset(view,caster.corePosition,a.sceneCam.aspect);
            float locked=ScreenOffset(view,point,a.sceneCam.aspect);
            Check(view.fov>=30 && view.fov<=90 && Mathf.Abs(Quaternion.Dot(view.rotation,view.rotation)-1)<.001f,
                "Ascent camera state "+context);
            if (t<Balance.AscentReveal)
            {
                Check(dragon<.85f,"lost vertical climb "+context);
                var lens=view.position-caster.corePosition;
                lens.y=0;
                Check(Vector3.Dot(lens.normalized,(side*.84f+axis*.543f).normalized)>.999f,"orbited launch "+context);
            }
            else if (t<Balance.AscentRoar+.39f)
            {
                Check(ScreenOffset(view,rig.AscentFace,a.sceneCam.aspect)<.01f,"face not centred "+context);
                var fromHead=view.position-rig.AscentFace;
                Check(fromHead.magnitude<4.8f && Vector3.Dot(fromHead.normalized,nose)>.96f,
                    "not a frontal close-up "+context);
            }
            else if (t<LockTime)
                Check(ScreenOffset(view,rig.AscentFace,a.sceneCam.aspect)<.90f,"lost diving face "+context);
            else if (!detonated)
            {
                Check(locked<.10f,"lost target during fly-by "+context);
                if(t>=Balance.AscentPass) Check(dragon>locked,"camera chased dragon after crossing "+context);
                setupFov=view.fov;
            }
            if(detonated)
            {
                Check(locked<(t<4.97f?.32f:.90f),"lost blast after target destruction "+context);
                if(t>5.57f && !lowCeiling) Check(dragon<.9f,"lost dragon in wide shot "+context);
                blastFov=Mathf.Max(blastFov,view.fov);
            }
            if(i>0)
            {
                float prev=(float)(i-1)/hz;
                if((prev<Balance.AscentReveal && t>=Balance.AscentReveal) || (prev<LockTime && t>=LockTime))
                {
                    Check((last.position-view.position).magnitude>3,"missing planned cut "+context);
                    cuts++;
                }
                else
                {
                    float motionLimit = t>=Balance.AscentDive && t<LockTime ? 470 : 220;
                    Check((view.position-last.position).magnitude*hz<motionLimit && Mathf.Abs(view.fov-last.fov)*hz<420,
                        "Ascent motion discontinuity "+context);
                    Check(Mathf.Abs(Quaternion.Dot(view.rotation,last.rotation))>.985f,"Ascent orientation jump "+context);
                }
            }
            if(i==hz)
            {
                var narrow=gameplay;
                shot.GetCameraState(b,ref narrow);
                Check((narrow.position-caster.corePosition).magnitude>1.7f*(view.position-caster.corePosition).magnitude &&
                    narrow.fov==view.fov && ScreenOffset(narrow,caster.corePosition,b.sceneCam.aspect)<.9f,"Ascent narrow viewport");
                Physics.wall=2;
                var blocked=gameplay;
                shot.GetCameraState(b,ref blocked);
                Physics.wall=float.PositiveInfinity;
                Check((blocked.position-caster.corePosition).magnitude<6 && blocked.fov>view.fov && blocked.fov<=90,"Ascent obstruction");
                var clearing=gameplay;
                shot.GetCameraState(b,ref clearing);
                Check((clearing.position-blocked.position).magnitude<3 &&
                    clearing.fov<blocked.fov && clearing.fov>view.fov,"Camera popped out of cover");
                b.owner=external;
            }
            last=view;
        }
        Check(cuts==2 && crossed && detonated && blastFov>setupFov+5,"Ascent cut and blast reveal");
        Time.time=Balance.AscentLength;
        shot.Update();
        Check(shot.closed && a.owner==null && b.owner==external && busy.owner==external,"Ascent release ownership");
        Check(a.currentCameraState.position==gameplay.position && a.currentCameraState.fov==gameplay.fov &&
            Quaternion.Dot(a.currentCameraState.rotation,gameplay.rotation)>.9999f,"Ascent pose restoration");
        Check(shot.IsHudAllowed(a) && shot.IsUserControlAllowed(a) && shot.IsUserLookAllowed(a),"Ascent input restoration");
        shot.OnDisable(); shot.OnDestroy();
        return i;
    }
    // A 50 Hz physics pose repeats between renders. ShakeEmitter adds
    // displacement after GetCameraState, so test that stage separately.
    private static void SteadyLaunch(float altitude)
    {
        Time.time=0;
        Time.deltaTime=1f/144;
        CameraRigController.readOnlyInstancesList.Clear();
        var caster=new CharacterBody();
        var target=new CharacterBody{corePosition=new Vector3(0,altitude,24)};
        var local=Add(23); local.targetBody=caster;
        local.localUserViewer.cachedBodyObject=caster.gameObject;
        var other=Add(35);
        var shot=Begin(caster,target,0);
        var bump=new Vector3(.3f,.23f,.14f);
        var expectedTarget=target.corePosition;
        for (int i=0; i<350; i++)
        {
            float t=Time.time=i/144f;
            float u=Mathf.InverseLerp(Balance.AscentCharge,Balance.AscentApex,t);
            float v=Mathf.InverseLerp(Balance.AscentCharge,Balance.AscentApex,Mathf.Floor(t*50)/50);
            float h=Balance.AscentHeight+altitude;
            Vector3 ideal=Vector3.up*h*u*(.35f+.65f*u);
            caster.corePosition=Vector3.up*h*v*(.35f+.65f*v)+bump*(i%2==0?1:-1);
            shot.Track(expectedTarget+bump*Mathf.Sin(25*t));
            CameraState view=default;
            shot.GetCameraState(local,ref view);
            Frame(t,Vector3.zero,ideal,expectedTarget,Vector3.forward,out var focus,out var offset,out _,out _);
            Check((focus+offset-view.position).magnitude<.001f &&
                (view.rotation*Vector3.forward+offset.normalized).magnitude<.0001f,
                "Fixed-step position jitter reached the climb camera at "+t);
            local.currentCameraState=view;
            local.transform.position=view.position+bump;
            other.transform.position=bump;
            shot.LateUpdate();
            Check(local.transform.position==view.position && other.transform.position==bump,
                "Shake leaked into launch or changed another viewer");
        }
        Time.time=Balance.AscentReveal;
        local.transform.position=bump;
        shot.LateUpdate();
        Check(local.transform.position==bump,"Launch stabiliser survived the cut");
        shot.Close();
    }

    public static void Verify()
    {
        SteadyLaunch(0);
        SteadyLaunch(90);
        Time.time=0;
        int count=0;
        foreach(int rate in new[]{30,60,120})count+=Sample(rate,false)+Sample(rate,true)+Sample(rate,false,true)+Sample(rate,false,false,true);
        CameraRigController.readOnlyInstancesList.Clear();
        var subject=new CharacterBody();
        var victim=new CharacterBody{corePosition=Vector3.forward};
        var a=Add(10);
        Check(!Begin(subject,victim,0),"spectator camera should stay free");
        a.targetBody=subject;
        Check(!Begin(subject,victim,0),"spectating caster without a body");
        a.localUserViewer=null;
        Check(!Begin(subject,victim,0),"missing viewer");
        a.localUserViewer=new LocalView{cachedBodyObject=subject.gameObject};
        Application.isBatchMode=true;
        Check(!Begin(subject,victim,0),"headless camera");
        Application.isBatchMode=false;
        Check(!Begin(subject,victim,Balance.AscentLength),"expired cast");
        var shot=Begin(subject,victim,Balance.AscentLength-.1f);
        Check(shot!=null && a.owner==shot,"late Ascent join");
        Time.time+=.12f;
        shot.Update();
        Check(shot.closed && a.owner==null,"late Ascent expiry");
        shot=Begin(subject,victim,0);
        subject.alive=false;
        shot.Update();
        Check(shot.closed && a.owner==null,"Ascent death release");
        subject.alive=true;
        shot=Begin(subject,victim,0);
        a.targetBody=victim;
        var view=a.currentCameraState;
        shot.GetCameraState(a,ref view);
        Check(view.position==a.currentCameraState.position && shot.IsUserControlAllowed(a),"spectator switch");
        shot.OnDisable();
        Check(a.owner==null,"Ascent disable release");
        a.targetBody=subject;
        shot=Begin(subject,victim,0);
        a.localUserViewer.cachedBodyObject=null;
        shot.Update();
        Check(shot.closed && a.owner==null,"lost ownership during Ascent");
        a.localUserViewer.cachedBodyObject=subject.gameObject;
        var peer=Add(28);
        peer.localUserViewer.cachedBodyObject=peer.targetBody.gameObject;
        var spectator=Add(60);
        spectator.targetBody=subject;
        shot=Begin(subject,victim,0);
        Check(a.owner==shot && peer.owner==null && spectator.owner==null,"personal shot");
        var shared=new MegaShot();
        shared.Begin(peer.targetBody,new DrakeRig(),Time.time,0);
        shot.Update();
        shared.StepForTest();
        Check(shot.closed && a.owner==shared && peer.owner==shared && spectator.owner==shared,
            "Mega Evolution takes all player views, including an active Ascent");
        Check(!Begin(subject,victim,0),"Ascent stole team transformation");
        shared.Close();
        Check(a.owner==null && peer.owner==null && spectator.owner==null,"restore all viewers");
        Console.WriteLine("PASS "+count+" Dragon Ascent camera samples and 700 stabilised launch frames at 144 Hz with 50 Hz motor jitter");
    }
}
