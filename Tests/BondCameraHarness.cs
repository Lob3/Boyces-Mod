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
        Console.WriteLine("PASS Battle Bond camera, interruption, viewport isolation and 433 water frames. Peak vertices "+peak);
    }
}
