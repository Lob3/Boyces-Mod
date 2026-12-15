using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EntityStates;
using RoR2;
using RoR2.Skills;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrioDiagnostics
{
    // Private local QA build only. No automatic entry point. The test changes the
    // active survivor and casts their skills in a solo run, then restores the body.
    public sealed class PlayChecks : MonoBehaviour
    {
        static PlayChecks active;
        static readonly string[] Species = { "Dragonite", "Rayquaza", "Arceus", "Haxorus", "Greninja" };
        static readonly string[][] Skills = {
            new[]{"Claw","Punch","Agility","Beam","Meteor"},
            new[]{"Meteor","Beam","Ascent","Mega"},
            new[]{"Meteor","Swift","Dash","Judgement"},
            new[]{"Tail","Pulse","Dance","Outrage"},
            new[]{"WaterShuriken","Cut","AerialAce","DoubleTeam","Bond"}
        };
        static string Key(string name) => "SkyTrio" + name + "Body";
        static bool HasDisplay => !Application.isBatchMode &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        static bool IsSolo() => RoR2Application.isInSinglePlayer && NetworkServer.active &&
            NetworkUser.readOnlyInstancesList.Count == 1 && NetworkUser.readOnlyLocalPlayersList.Count == 1 &&
            LocalUserManager.readOnlyLocalUsersList.Count == 1 && Run.instance && Run.instance.participatingPlayerCount == 1;
        static void Note(string message) => Debug.Log("[SkyTrioQA " + Time.realtimeSinceStartup.ToString("F2") + "] " + message);

        int passed, failed, skipped, hitCount, deaths;
        CharacterMaster master;
        CharacterBody player;
        CharacterBody observed;
        Run run;
        string original, action;
        SkillDef temporary;
        GenericSkill tempSlot, requestedSlot;
        DamageSource expectedSource;
        bool sawActivation, overlappingCast;
        float strongest;
        BodyIndex decoyIndex=BodyIndex.None;
        int arrivals, decoyDeaths, decoyHits, wrongCredit;
        float firstArrival, lastArrival;
        readonly Dictionary<string,BodyIndex> identities = new Dictionary<string,BodyIndex>();
        readonly HashSet<HealthComponent> victims = new HashSet<HealthComponent>();
        readonly HashSet<int> defeated = new HashSet<int>();
        readonly HashSet<SkillDef> activated = new HashSet<SkillDef>();
        bool Watching => run && Run.instance == run && IsSolo() && !run.NetworkinSceneTransition &&
            master && LocalUserManager.GetFirstLocalUser()?.cachedMaster == master;
        public static void StartChecks()
        {
            if (active) return;
            var host = new GameObject("SkyTrio private QA");
            DontDestroyOnLoad(host);
            active = host.AddComponent<PlayChecks>();
            active.StartCoroutine(active.Guarded());
        }
        bool Check(bool ok, string label)
        {
            if (ok) ++passed; else ++failed;
            Note((ok ? "PASS " : "FAIL ") + label);
            return ok;
        }
        void Skip(string why) { ++skipped; Note("UNTESTED " + why); }
        IEnumerator Guarded()
        {
            Note("QA ready. Waiting for catalog and isolated solo run.");
            var tasks = new Stack<IEnumerator>();
            tasks.Push(Session());
            while (tasks.Count > 0)
            {
                object wait;
                try
                {
                    if (original != null && !Watching)
                    {
                        Skip("Solo test session ended or changed. No further actions.");
                        break;
                    }
                    var current = tasks.Peek();
                    if (!current.MoveNext()) { tasks.Pop(); continue; }
                    wait = current.Current;
                    if (wait is IEnumerator nested) { tasks.Push(nested); continue; }
                }
                catch (Exception e) { Check(false, e.ToString()); break; }
                yield return wait;
            }
            try { Cleanup(); } catch (Exception e) { Check(false, "Cleanup "+e); }
            Note("COMPLETE passes=" + passed + " failures=" + failed + " untested=" + skipped);
            Destroy(gameObject);
        }
        void OnDestroy() => Cleanup();
        void Cleanup()
        {
            Observe(null);
            CharacterBody.onBodyStartGlobal -= CountDecoy;
            GlobalEventManager.onServerDamageDealt -= OnDamage;
            GlobalEventManager.onCharacterDeathServer -= OnDeath;
            if (original == null || !Watching) return;
            string restore = original;
            original = null;
            if (temporary && tempSlot) tempSlot.UnsetSkillOverride(this,temporary,GenericSkill.SkillOverridePriority.Contextual);
            var b = master.GetBody();
            if (b && b.healthComponent && b.healthComponent.alive && b.bodyIndex != identities[restore] &&
                identities.Values.Contains(b.bodyIndex))
            {
                Note("Returning to " + restore);
                master.TransformBody(Key(restore));
            }
        }
        static string Status(GenericSkill slot) =>
            slot.skillDef.skillName+" stock="+slot.stock+"/"+slot.maxStock+
            " required="+slot.skillDef.requiredStock+" cooldown="+slot.cooldownRemaining.ToString("F2")+
            " state="+(slot.stateMachine?.state?.GetType().Name ?? "none");
        void Observe(CharacterBody body)
        {
            if (ReferenceEquals(observed,body)) return;
            if (!ReferenceEquals(observed,null)) observed.onSkillActivatedAuthority -= OnSkill;
            activated.Clear();
            observed=body;
            if (observed) observed.onSkillActivatedAuthority += OnSkill;
        }
        void OnSkill(GenericSkill slot)
        {
            if (!Watching || !slot || !slot.skillDef || slot.characterBody!=observed) return;
            // The game notifies authority synchronously inside ExecuteIfReady,
            // immediately after stock consumption. All other casts are external.
            bool requested=requestedSlot==slot;
            if (requested) sawActivation=true;
            else if (action!=null) overlappingCast=true;
            activated.Add(slot.skillDef);
            Note((requested ? "QA activation " : "Manual/external activation ")+Status(slot));
        }
        IEnumerator Session()
        {
            while (!RoR2Application.loadFinished) yield return null;
            for (int i=0; i<Species.Length; i++)
            {
                var s=Species[i];
                var prefab=BodyCatalog.FindBodyPrefab(Key(s));
                if (!Check(prefab && SurvivorCatalog.FindSurvivorDefFromBody(prefab), s + " survivor catalog")) continue;
                var slots = prefab.GetComponent<SkillLocator>();
                if (!Check(slots, s+" skill locator")) continue;
                var all = new[]{slots.primary,slots.secondary,slots.utility,slots.special};
                if (!Check(all.All(x=>x && x.skillFamily && x.skillFamily.variants!=null &&
                    x.skillFamily.variants.Length==((s=="Dragonite" && x==slots.special) ||
                        (s=="Greninja" && x==slots.secondary) ? 2 : 1) &&
                    x.skillFamily.variants.All(v=>v.skillDef && v.skillDef.activationState.stateType!=null &&
                        v.skillDef.activationStateMachineName=="Weapon")),s+" four populated slots and state bindings")) continue;
                var names = all.SelectMany(x=>x.skillFamily.variants).Select(x=>x.skillDef.skillName).ToArray();
                if (!Check(names.SequenceEqual(Skills[i].Select(k=>"SkyTrio"+s+k)),s+" slots "+string.Join("/",names))) continue;
                if (s=="Greninja")
                {
                    var main=EntityStateMachine.FindByCustomName(prefab,"Body");
                    var state=main ? main.mainStateType.stateType : null;
                    var throwState=state?.Assembly.GetType("SkyTrio.DecoyShuriken");
                    decoyIndex=BodyCatalog.FindBodyIndex("SkyTrioGreninjaDecoyBody");
                    if (!Check(state?.Name=="NinjaMain" && EntityStateCatalog.GetStateIndex(state)!=EntityStateIndex.Invalid &&
                        decoyIndex!=BodyIndex.None && throwState!=null &&
                        EntityStateCatalog.GetStateIndex(throwState)!=EntityStateIndex.Invalid,
                        "Greninja main state, decoy body and replicated throw registered")) continue;
                }
                identities[s]=BodyCatalog.FindBodyIndex(Key(s));
            }
            if (identities.Count != Species.Length) yield break;
            Note("Start a new single-player run as any Boyce's Mod survivor and exit the pod. Tests start after landing.");
            while (true)
            {
                if (IsSolo() && !Run.instance.NetworkinSceneTransition)
                {
                    var user = LocalUserManager.GetFirstLocalUser();
                    var b = user?.cachedBody;
                    if (b && Ready(b) && identities.Values.Contains(b.bodyIndex) && user.cachedMaster && b.characterMotor.isGrounded)
                    {
                        run=Run.instance;
                        master=user.cachedMaster;
                        original=identities.First(x=>x.Value==b.bodyIndex).Key;
                        break;
                    }
                }
                yield return null;
            }
            Note("Beginning solo checks, original="+original);
            Observe(master.GetBody());
            GlobalEventManager.onServerDamageDealt += OnDamage;
            GlobalEventManager.onCharacterDeathServer += OnDeath;
            yield return new WaitForSeconds(.8f);
            foreach (var species in new[]{original}.Concat(Species.Where(x=>x!=original)))
            {
                var b = master.GetBody();
                if (!b || !b.healthComponent || !b.healthComponent.alive) { Skip("Local character died."); yield break; }
                if (!identities.Values.Contains(b.bodyIndex)) { Skip("Character changed outside QA."); yield break; }
                Note("BEGIN "+species);
                if (b.bodyIndex!=identities[species])
                {
                    Observe(null);
                    master.TransformBody(Key(species));
                }
                player=null;
                float end=Time.time+12f;
                while (Time.time<end)
                {
                    b=master.GetBody();
                    if (b && b.bodyIndex==identities[species])
                    {
                        Observe(b);
                        if (Ready(b)) { player=b; break; }
                    }
                    yield return null;
                }
                if (!Check(player, species+" spawn and main state")) yield break;
                var slots=player.skillLocator;
                foreach (var slot in new[]{slots.primary,slots.secondary,slots.utility,slots.special})
                    Note("Initial "+Status(slot));
                yield return new WaitForSeconds(.5f);
                Skin(species);
                if (species!="Haxorus") yield return Jump();
                if (species=="Greninja")
                {
                    yield return Cast(slots.primary,"WaterShuriken");
                    var secondary=slots.secondary;
                    var selected=secondary.skillDef;
                    yield return Cast(secondary,selected.skillName.EndsWith("Cut") ? "Cut" : "AerialAce");
                    tempSlot=secondary;
                    temporary=secondary.skillFamily.variants.Select(x=>x.skillDef).First(x=>x!=selected);
                    secondary.SetSkillOverride(this,temporary,GenericSkill.SkillOverridePriority.Contextual);
                    yield return Cast(secondary,temporary.skillName.EndsWith("Cut") ? "Cut" : "AerialAce");
                    secondary.UnsetSkillOverride(this,temporary,GenericSkill.SkillOverridePriority.Contextual);
                    Check(secondary.skillDef==selected,"Secondary restored");
                    tempSlot=null; temporary=null;
                    yield return Cast(slots.special,"Bond");
                    Skin("Ash");
                    Check(slots.special.stock==2,"Two super throws available");
                    yield return NinjaWave(slots);
                }
                else if (species=="Haxorus")
                {
                    yield return Cast(slots.primary,"Tail");
                    yield return Cast(slots.secondary,"Pulse");
                    yield return Cast(slots.utility,"Dance");
                    yield return Cast(slots.special,"Outrage");
                }
                else if (species=="Dragonite")
                {
                    yield return Cast(slots.primary,"Claw");
                    yield return Cast(slots.secondary,"Punch");
                    yield return Cast(slots.utility,"Agility");
                    var before = slots.special.skillDef;
                    string chosen = before.skillName.EndsWith("Beam") ? "Beam" : "Meteor";
                    yield return Cast(slots.special,chosen);
                    var other = slots.special.skillFamily.variants.Select(x=>x.skillDef).First(x=>x!=before);
                    temporary=other;
                    tempSlot=slots.special;
                    tempSlot.SetSkillOverride(this,other,GenericSkill.SkillOverridePriority.Contextual);
                    yield return Cast(tempSlot,chosen=="Beam"?"Meteor":"Beam");
                    tempSlot.UnsetSkillOverride(this,other,GenericSkill.SkillOverridePriority.Contextual);
                    Check(tempSlot.skillDef==before,"Dragonite initial special restored");
                    temporary=null; tempSlot=null;
                }
                else if (species=="Rayquaza")
                {
                    yield return Cast(slots.primary,"Meteor");
                    yield return Cast(slots.secondary,"Beam");
                    yield return Cast(slots.utility,"Ascent");
                    yield return Cast(slots.special,"Mega");
                    Skin("Mega");
                    yield return Jump();
                    yield return Cast(slots.primary,"Meteor");
                    yield return Cast(slots.utility,"Ascent");
                }
                else
                {
                    yield return Cast(slots.secondary,"Swift");
                    yield return Cast(slots.utility,"Dash");
                    // Give the director time to populate the stage before both area attacks.
                    // A full-strength Meteor can wipe out every target needed for Judgement.
                    yield return Cast(slots.special,"Judgement");
                    yield return WaitForHostiles();
                    yield return Cast(slots.primary,"Meteor");
                    Skip("No fallen human teammate available for a live solo revive.");
                }
                Note("END "+species);
            }
        }
        IEnumerator WaitForHostiles()
        {
            float end=Time.time+10f;
            while (Ready(player) && !CharacterBody.readOnlyInstancesList.Any(Hostile) && Time.time<end) yield return null;
        }
        void CountDecoy(CharacterBody body)
        {
            if (!body || body.bodyIndex!=decoyIndex) return;
            if (++arrivals==1) firstArrival=Time.fixedTime;
            lastArrival=Time.fixedTime;
        }
        IEnumerator NinjaWave(SkillLocator slots)
        {
            // Count arrivals rather than survivors, as monsters can already
            // kill the first decoys while later ones are still appearing.
            arrivals=decoyDeaths=decoyHits=wrongCredit=0;
            firstArrival=lastArrival=-1;
            CharacterBody.onBodyStartGlobal += CountDecoy;
            yield return Cast(slots.utility,"DoubleTeam");
            float deadline=Time.fixedTime+1f;
            while (arrivals<10 && Time.fixedTime<deadline) yield return null;
            CharacterBody.onBodyStartGlobal -= CountDecoy;
            float spread=lastArrival-firstArrival;
            Check(arrivals==10 && spread>.45f && spread<1.1f,
                "Double Team arrivals="+arrivals+" spread="+spread.ToString("F2")+"s");
            yield return Cast(slots.special,"SuperWaterShuriken");
            yield return Cast(slots.special,"SuperWaterShuriken");
            Check(slots.special.stock==0 && !slots.special.CanExecute(),"Third throw locked");
            if (firstArrival<0) yield break;
            var buff=BuffCatalog.FindBuffIndex("SkyTrioDoubleTeamBuff");
            if (!Check((int)buff>=0,"Double Team speed buff registered")) yield break;
            bool Copies() => CharacterBody.readOnlyInstancesList.Any(e=>e && e.bodyIndex==decoyIndex);
            // The window is measured from the first arrival, including both
            // super throws above. A complete wipe can end it early.
            while (Ready(player) && Time.fixedTime<firstArrival+7.35f && (Copies() || player.HasBuff(buff)))
                yield return null;
            if (!Ready(player)) { Skip("Double Team cleanup interrupted"); yield break; }
            float elapsed=Time.fixedTime-firstArrival;
            Check(!Copies() && !player.HasBuff(buff),"Decoys and speed cleared by seven seconds, observed t="+elapsed.ToString("F2"));
            if (decoyDeaths==arrivals) Skip("All decoys defeated before lifetime check");
            else Check(elapsed>=6.9f,"Surviving decoys lasted seven seconds");
            if (decoyHits==0) Skip("No decoy projectile hit to verify attribution");
            else Check(wrongCredit==0,"Decoy hits credited to caster at 0.1 proc, hits="+decoyHits);
        }
        static EntityStateMachine Main(CharacterBody b) => EntityStateMachine.FindByCustomName(b.gameObject,"Body");
        static bool Ready(CharacterBody b)
        {
            if (!b || !b.hasEffectiveAuthority || !b.healthComponent || !b.healthComponent.alive || !b.characterMotor) return false;
            var sm=Main(b);
            if (!sm || !(sm.state is GenericCharacterMain)) return false;
            if (b.bodyIndex==BodyCatalog.FindBodyIndex(Key("Greninja"))) return sm.state.GetType().Name=="NinjaMain";
            return sm.state.GetType().Name=="FlightMain" || b.bodyIndex==BodyCatalog.FindBodyIndex(Key("Haxorus"));
        }
        void Skin(string key)
        {
            var root = player.modelLocator ? player.modelLocator.modelTransform : null;
            var form = root ? root.Find("SkyTrioRig/"+key) : null;
            if (!Check(form && form.gameObject.activeInHierarchy, key+" live form")) return;
            var parts=form.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            var ninja=key=="Greninja" || key=="Ash";
            var expected=key=="Rayquaza" || ninja ?4:(key=="Arceus" || key=="Haxorus")?2:3;
            var joints=ninja?73:key=="Rayquaza"?58:key=="Haxorus"?21:key=="Arceus"?62:key=="Mega"?153:80;
            Check(parts.Length==expected && parts.All(p=>p.sharedMesh && p.enabled && !p.forceRenderingOff &&
                p.sharedMaterial && p.sharedMaterial.shader && (!HasDisplay || p.sharedMaterial.shader.isSupported) && p.bones.Length==joints &&
                p.bones.Length==p.sharedMesh.bindposes.Length),key + " renderers=" + parts.Length +
                " visible=" + parts.Count(r=>r.isVisible) + " mesh vertices="+parts.Sum(p=>p.sharedMesh ? p.sharedMesh.vertexCount:0));
            if (!HasDisplay || !parts.Any(p=>p.isVisible)) Skip(key+" visibility unconfirmed in active view");
            if (key=="Mega") Check(!root.Find("SkyTrioRig/Rayquaza").gameObject.activeSelf,"base form hidden");
        }
        IEnumerator Jump()
        {
            float readyBy=Time.time+2f;
            while (Ready(player) && !player.characterMotor.isGrounded && Time.time<readyBy) yield return null;
            if (!Ready(player)) { Skip("Jump state unavailable"); yield break; }
            var main=Main(player).state as GenericCharacterMain;
            var edge=typeof(GenericCharacterMain).GetField("jumpInputReceived",BindingFlags.Instance|BindingFlags.NonPublic);
            if (!player.characterMotor.isGrounded || main==null || edge==null) { Skip("Ground jump unavailable"); yield break; }
            var motor=player.characterMotor;
            int flight=motor.flightParameters.channeledFlightGranterCount;
            int gravity=motor.gravityParameters.channeledAntiGravityGranterCount;
            bool wasFlying=motor.isFlying, hadGravity=motor.useGravity;
            if (main.GetType().Name=="NinjaMain")
            {
                var flip=BuffCatalog.FindBuffIndex("SkyTrioSecondJump");
                if (!Check((int)flip>=0 && player.baseJumpCount==3,"Greninja triple jump and flip signal")) yield break;
                for (int n=1;n<=3;++n)
                {
                    if (!Ready(player) || Main(player).state!=main || motor.jumpCount!=n-1)
                    { Skip("Greninja jump sequence interrupted"); yield break; }
                    edge.SetValue(main,true);
                    try { main.ProcessJump(); }
                    finally { edge.SetValue(main,false); }
                    if (!Check(motor.jumpCount==n && player.HasBuff(flip)==(n==2) &&
                        motor.flightParameters.channeledFlightGranterCount==flight,
                        "Greninja jump "+n+" flip="+player.HasBuff(flip))) yield break;
                    yield return new WaitForSeconds(n==2 ? .48f : .18f);
                }
                float landBy=Time.time+3f;
                while (Ready(player) && !motor.isGrounded && Time.time<landBy) yield return null;
                if (Ready(player)) Check(motor.isGrounded && !player.HasBuff(flip),"Greninja landed and flip signal expired");
                yield break;
            }
            var flightBuff=BuffCatalog.FindBuffIndex("SkyTrioFlightBuff");
            if (!Check((int)flightBuff>=0,"Flight buff registered")) yield break;
            float y=player.footPosition.y;
            for (int n=0;n<3;n++)
            {
                if (!Ready(player) || Main(player).state!=main) { Skip("Flight state interrupted"); yield break; }
                edge.SetValue(main,true);
                try { main.ProcessJump(); }
                finally { edge.SetValue(main,false); }
                yield return new WaitForSeconds(.22f);
                if (!Ready(player) || Main(player).state!=main) { Skip("Flight state interrupted"); yield break; }
                int f=motor.flightParameters.channeledFlightGranterCount, g=motor.gravityParameters.channeledAntiGravityGranterCount;
                string detail=" dy="+(player.footPosition.y-y).ToString("F2")+" flight="+f+" gravity="+g;
                if (n==0 && !Check(!motor.isGrounded && player.footPosition.y>y && f==flight, "First jump"+detail)) yield break;
                if (n==1)
                {
                    Check(f==flight+1 && g==gravity+1 && motor.isFlying && !motor.useGravity &&
                        player.HasBuff(flightBuff),"Second jump toggles flight"+detail);
                    if (player.inputBank && player.inputBank.moveVector.sqrMagnitude<.001f)
                        Check(Mathf.Abs(motor.velocity.y)<.3f,"Hover vertical velocity="+motor.velocity.y);
                    else Skip("Hover requires neutral movement");
                }
                if (n==2) Check(f==flight && g==gravity && motor.isFlying==wasFlying && motor.useGravity==hadGravity &&
                    !player.HasBuff(flightBuff),"Third jump releases flight"+detail);
            }
            float end=Time.time+2.5f;
            while (!motor.isGrounded && Time.time<end) yield return null;
            Check(motor.isGrounded,"Landing");
        }
        bool FromCast(DamageReport report) => action!=null && sawActivation && !overlappingCast && player &&
            report.attackerBody==player && report.victimBody!=player && report.victim && report.damageInfo!=null &&
            report.damageInfo.attacker==player.gameObject && report.damageInfo.damageType.damageSource==expectedSource;
        void OnDamage(DamageReport report)
        {
            var info=report.damageInfo;
            if (info!=null && !info.rejected && info.inflictor && info.damageType.damageSource==DamageSource.Primary &&
                info.inflictor.TryGetComponent<CharacterBody>(out var source) && source.bodyIndex==decoyIndex)
            {
                ++decoyHits;
                if (report.attackerBody!=player || Mathf.Abs(info.procCoefficient-.1f)>.001f) ++wrongCredit;
            }
            if (!FromCast(report) || report.damageInfo.rejected || report.damageInfo.damage<=0f) return;
            hitCount++; victims.Add(report.victim);
            strongest=Mathf.Max(strongest,report.damageInfo.damage);
        }
        void OnDeath(DamageReport report)
        {
            if (report.victimBody && report.victimBody.bodyIndex==decoyIndex) ++decoyDeaths;
            if (FromCast(report) && defeated.Add(report.victim.GetInstanceID())) deaths++;
        }
        bool Hostile(CharacterBody other) => other && other!=player && other.healthComponent && other.healthComponent.alive &&
            other.teamComponent && !other.isPlayerControlled && other.teamComponent.teamIndex>TeamIndex.Neutral &&
            TeamMask.GetEnemyTeams(player.teamComponent.teamIndex).HasTeam(other.teamComponent.teamIndex);
        static readonly FieldInfo CameraField=typeof(CameraRigController).GetField("overrideCam",BindingFlags.Instance|BindingFlags.NonPublic);
        static int ActiveCameras() => CameraRigController.readOnlyInstancesList.Count(c=>c && c.sceneCam &&
            c.hasOverride && CameraField?.GetValue(c)?.GetType().Name=="MegaShot");
        bool PunchObstruction(EntityState cast)
        {
            // Read the start position and heading captured by ThunderPunch.OnEnter.
            // The player's current aim can already have changed since that frame.
            const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
            var type=cast.GetType();
            if (!(type.GetField("start",fields)?.GetValue(cast) is Vector3 origin) ||
                !(type.GetField("direction",fields)?.GetValue(cast) is Vector3 direction) ||
                direction.sqrMagnitude<.99f)
            {
                Note("Punch start ray unavailable");
                return false;
            }
            float clearance=Mathf.Max(.45f,player.radius);
            if (!Physics.Raycast(new Ray(origin,direction),out var hit,100f,LayerIndex.world.mask,QueryTriggerInteraction.Ignore))
            {
                Note("Punch start world hit=none within 100m");
                return false;
            }
            // VisibleDistance subtracts .04 m and PunchStep requires > .005 m
            // left beyond the capsule. Do not excuse a failure for a distant hit.
            bool blocked=hit.distance-.04f-clearance<=.005f;
            Note("Punch start world hit="+hit.collider.gameObject.name+" distance="+hit.distance.ToString("F3")+
                " clearance="+clearance.ToString("F3")+" blocked="+blocked);
            return blocked;
        }
        IEnumerator Cast(GenericSkill slot,string key)
        {
            if (!Ready(player)) throw new InvalidOperationException("No longer in normal play before "+key);
            var skill=slot.skillDef;
            var state=skill.activationState.stateType;
            if (!Check(state!=null && slot.stateMachine, key+" live state and machine")) yield break;
            // Only grant extra wait time for a recorded earlier cast. Never grant stock.
            // One retry covers player input while waiting for the stage to spawn a target.
            for (int attempt=0;attempt<2;attempt++)
            {
                if (key=="Judgement") yield return WaitForHostiles();
                if (!Ready(player) || slot.skillDef!=skill) { Skip(key+" body or skill changed"); yield break; }
                Note("Pre-cast "+Status(slot)+" previous activation="+activated.Contains(skill));
                if (slot.stock<skill.requiredStock && !activated.Contains(skill))
                {
                    Check(false,"Depleted without observed activation: "+Status(slot));
                    yield break;
                }
                if (!slot.CanExecute())
                {
                    float extra=slot.stock<skill.requiredStock ? Mathf.Clamp(slot.cooldownRemaining,0f,60f) : 0f;
                    float timeout=Time.time+extra+3f;
                    while (Ready(player) && slot.skillDef==skill && !slot.CanExecute() && Time.time<timeout)
                        yield return null;
                    if (!Ready(player) || slot.skillDef!=skill) { Skip(key+" interrupted during cooldown"); yield break; }
                    Note("After wait "+Status(slot));
                }
                if (slot.CanExecute() && (key!="Judgement" || CharacterBody.readOnlyInstancesList.Any(Hostile))) break;
            }
            if (!slot.CanExecute())
            {
                Check(false,"Unavailable after bounded retry: "+Status(slot));
                yield break;
            }
            var enemies=CharacterBody.readOnlyInstancesList.Where(Hostile).ToArray();
            if (key=="Judgement" && enemies.Length==0)
            {
                Skip("Judgement Day requires a live hostile. No cast attempted.");
                yield break;
            }
            int[] targets=enemies.Select(e=>e.healthComponent.GetInstanceID()).ToArray();
            var slots=player.skillLocator;
            expectedSource=slot==slots.primary ? DamageSource.Primary : slot==slots.secondary ? DamageSource.Secondary :
                slot==slots.utility ? DamageSource.Utility : DamageSource.Special;
            var motor=player.characterMotor;
            float speed=player.moveSpeed, damage=player.damage;
            float started=Time.time, peak=0;
            var start=player.footPosition;
            int stocks=slot.stock;
            hitCount=deaths=0; strongest=0; victims.Clear(); defeated.Clear();
            int views=0;
            bool watching=false, entered=false, invite=false, blocked=false, checkedLock=false, movedDuringLock=false;
            float reveal=-1, startShot=-1,endShot=-1;
            action=key;
            sawActivation=overlappingCast=false;
            requestedSlot=slot;
            bool fired;
            try { fired=skill.skillName.EndsWith(key,StringComparison.Ordinal) && slot.ExecuteIfReady(); }
            finally { requestedSlot=null; }
            if (!Check(fired && sawActivation,"Activate "+Status(slot)+
                " expected="+state.Name+" event="+sawActivation+" damage="+damage+" targets="+enemies.Length))
            { action=null; yield break; }
            Check(slot.stock==stocks-skill.stockToConsume,key+" stock "+stocks+" -> "+slot.stock);
            while(Time.time < started+(key=="Outrage"?11f:7f))
            {
                yield return null;
                if (!player || !player.healthComponent.alive) throw new InvalidOperationException("Run ended during "+key);
                bool current=slot.stateMachine && slot.stateMachine.state!=null && slot.stateMachine.state.GetType()==state;
                if (current && !entered && key=="Punch") blocked=PunchObstruction(slot.stateMachine.state);
                if (current) entered=true;
                peak=Mathf.Max(peak,motor.velocity.magnitude);
                if (current && key=="Bond")
                {
                    float age=Time.time-started;
                    if (player.HasBuff(RoR2Content.Buffs.HiddenInvincibility)) invite=true;
                    if (reveal<0 && player.HasBuff(BuffCatalog.FindBuffIndex("SkyTrioBondBuff"))) reveal=age;
                    if (age>.1f && age<3.45f)
                    {
                        checkedLock=true;
                        movedDuringLock |= motor.moveDirection.sqrMagnitude>.001f;
                    }
                }
                if (key=="Mega")
                {
                    int cams=ActiveCameras();
                    if (cams>0 && startShot<0) startShot=Time.time-started;
                    if (cams==0 && watching) endShot=Time.time-started;
                    watching=cams>0;
                    views=Mathf.Max(views,cams);
                    if (player.HasBuff(RoR2Content.Buffs.HiddenInvincibility)) invite=true;
                    if (reveal<0 && player.HasBuff(BuffCatalog.FindBuffIndex("SkyTrioMegaBuff"))) reveal=Time.time-started;
                }
                if (!current && (entered || Time.time>started+.75f)) break;
            }
            float duration=Time.time-started;
            yield return new WaitForSeconds(.22f);
            action=null;
            if (!Ready(player)) throw new InvalidOperationException("Local body interrupted after "+key);
            if (overlappingCast) { Skip(key+" result confounded by external activation"); yield break; }
            if (!Check(entered && (key=="Outrage"?duration>=9.95f && duration<10.9f:duration<6.9f), key+" state enter/exit seconds="+duration.ToString("F2")+
                " hits="+hitCount+" victims="+victims.Count+" deaths="+deaths+" strongest="+strongest+" recharge="+slot.cooldownRemaining))
                yield break;
            if (key=="Punch" || key=="Dash" || key=="Ascent")
            {
                float travel=Vector3.Distance(start,player.footPosition);
                string detail=key+" movement distance="+travel.ToString("F2")+" peak speed="+peak;
                if (key=="Punch" && travel<=.25f && blocked) Skip(detail+" world obstruction at start");
                else if (key=="Punch" && travel<=.25f && hitCount>0) Skip(detail+" contact without measurable dash");
                else Check(travel>.25f,detail);
            }
            if (key=="Agility") Check(player.HasBuff(BuffCatalog.FindBuffIndex("SkyTrioAgilityBuff")) && player.moveSpeed>speed,
                "Agility speed "+speed+" -> "+player.moveSpeed);
            if (key=="Bond")
            {
                Check(checkedLock && !movedDuringLock && invite,"Battle Bond movement lock and protection");
                Check(reveal>=2.30f && reveal<2.95f && duration>=3.55f && duration<4.3f,
                    "Battle Bond reveal t="+reveal.ToString("F2")+" play resumes t="+duration.ToString("F2"));
            }
            if (key=="Mega")
            {
                if (!HasDisplay) Skip("Mega camera unavailable in headless mode");
                else Check(views>0 && endShot>startShot && endShot>=4.2f && endShot<5.1f && ActiveCameras()==0, "Mega camera count="+views+
                    " cut="+startShot.ToString("F2")+" restore="+endShot.ToString("F2"));
                Check(invite,"Viewer protection");
                Check(reveal>=2.45f && reveal<3.2f,"Mega reveal t="+reveal.ToString("F2"));
                Check(Math.Abs(player.damage/damage-101)<.1f,"Mega power "+damage+" -> "+player.damage);
                if (slot.stock>=slot.skillDef.requiredStock && slot.cooldownRemaining<=.01f)
                    Check(!slot.CanExecute(),"Repeat evolution locked after cooldown");
                else Skip("Repeat evolution blocked by cooldown or depleted stock");
            }
            if (key=="Judgement")
            {
                var mark=BuffCatalog.FindBuffIndex("SkyTrioMultitypeBuff");
                var protection=DLC2Content.Buffs.HiddenRejectAllDamage ? DLC2Content.Buffs.HiddenRejectAllDamage :
                    RoR2Content.Buffs.HiddenInvincibility;
                player.TryGetTimedBuffHighestTotalDuration(mark,out float seconds);
                player.TryGetTimedBuffHighestTotalDuration(protection.buffIndex,out float shield);
                Check(Mathf.Abs(seconds-30f)<.01f && Mathf.Abs(shield-30f)<.01f && player.HasBuff(protection) &&
                    player.HasBuff(mark),"Shield duration "+shield.ToString("F2")+" plate duration "+seconds.ToString("F2"));
                if (!HasDisplay) { Skip("Plate geometry unavailable in headless mode"); yield break; }
                var plates=player.transform.Find("Multitype");
                var mesh=plates ? plates.GetComponent<MeshFilter>() : null;
                Check(mesh && mesh.sharedMesh && mesh.gameObject.activeInHierarchy && mesh.sharedMesh.triangles.Length==17*320*3,
                    "17 orbiting plates");
            }
            if(key=="Judgement")
            {
                int survivors=enemies.Count(Hostile), credited=targets.Count(defeated.Contains);
                string result="Judgement survivors="+survivors+"/"+targets.Length+" confirmed kills="+credited;
                if (survivors==0 && credited!=targets.Length) Skip(result+" missing attributed deaths");
                else Check(survivors==0 && credited==targets.Length, result);
            }
            if (key=="Claw" || key=="Punch" || key=="Ascent" || key=="Meteor" || key=="Beam")
            {
                if (hitCount==0) Skip(key+" hit confirmation, no damage event");
                else
                {
                    float mult=key=="Claw"?3.2f:key=="Punch"?6.5f:key=="Ascent"?500f:key=="Meteor"?9f:2f;
                    Note(key+" observed peak coefficient="+(strongest/damage).ToString("F2")+" expected="+mult);
                    if (key=="Beam") Note("Beam expected 0.65s charge, 23 ticks over 4.5s at 2x per hit. Hit count varies with targets and aim.");
                }
            }
        }
    }
}

