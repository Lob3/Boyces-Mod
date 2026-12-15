using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
#if !SKYTRIO_LOCAL
using BepInEx;
#endif
using EntityStates;
using RoR2;
using RoR2.ContentManagement;
using RoR2.Skills;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

[assembly: AssemblyVersion("0.7.1.0")]
namespace SkyTrio
{
#if SKYTRIO_LOCAL
    public sealed class Plugin : MonoBehaviour
#else
    [BepInPlugin(Id, DisplayName, Version)]
    public sealed class Plugin : BaseUnityPlugin
#endif
    {
        // Keep the existing network and content identifiers across the rename.
        public const string DisplayName = "Boyce's Mod";
        public const string Id = "uk.boyce.ror2.skytrio";
        public const string Version = "0.7.1";

        private void Awake()
        {
            RoR2Application.isModded = true;
            gameObject.AddComponent<EndlessDifficulty>();
            gameObject.AddComponent<RayMixer>();
            ContentManager.collectContentPackProviders += Collect;
            Language.onCurrentLanguageChanged += TextBank.Install;
            RoR2Application.onLoad += TextBank.Install;
            RoR2Application.onLoad += CheckRegistration;
            TextBank.Install();
            NetworkModCompatibilityHelper.networkModList =
                (NetworkModCompatibilityHelper.networkModList ?? Array.Empty<string>())
                .Concat(new[] { Id + ";" + Version }).Distinct().ToArray();
            Debug.Log("[Boyce's Mod] " + Version + " registered");
        }

        private static void Collect(ContentManager.AddContentPackProviderDelegate add)
        {
            add(new SurvivorPack());
        }

        private static void CheckRegistration()
        {
            foreach (string species in new[] { "Dragonite", "Rayquaza", "Arceus", "Haxorus", "Greninja" })
            {
                var body = BodyCatalog.FindBodyPrefab("SkyTrio" + species + "Body");
                var slots = body ? body.GetComponent<SkillLocator>() : null;
                if (!body || !SurvivorCatalog.FindSurvivorDefFromBody(body) || !slots ||
                    !slots.primary || !slots.secondary || !slots.utility || !slots.special ||
                    !slots.secondary.skillFamily || slots.secondary.skillFamily.variants.Length != (species == "Greninja" ? 2 : 1) ||
                    !slots.special.skillFamily || slots.special.skillFamily.variants.Length != (species == "Dragonite" ? 2 : 1))
                    Debug.LogError("[Boyce's Mod] Missing survivor or skills for " + species);
                else Debug.Log("[Boyce's Mod] Ready in survivor select: " + species);
            }
        }
    }

    internal sealed class SurvivorPack : IContentPackProvider
    {
        public string identifier => Plugin.Id;
        private readonly ContentPack content = new ContentPack();
        private string current;
        internal static BuffDef FlightIcon, MegaBuff, PlateBuff, SpiritBuff, DanceBuff, BondBuff, DoubleBuff, AgilityBuff, FlipBuff, BondSpotlightBuff;
        internal static SkillDef Super;
        private static GameObject vault;
        private readonly List<SkillDef> definitions = new List<SkillDef>();
        private readonly List<SkillFamily> families = new List<SkillFamily>();

        public IEnumerator LoadStaticContentAsync(LoadStaticContentAsyncArgs args)
        {
            // Load by address rather than reading the body catalog before it is built.
            var source = Addressables.LoadAssetAsync<GameObject>("RoR2/Base/Commando/CommandoBody.prefab");
            var mat = Addressables.LoadAssetAsync<Material>("RoR2/Base/Commando/matCommandoDualies.mat");
            var line = Addressables.LoadAssetAsync<Material>("RoR2/Base/Common/VFX/matTracerBright.mat");
            while (!source.IsDone || !mat.IsDone || !line.IsDone)
            {
                args.ReportProgress(.8f * (source.PercentComplete + mat.PercentComplete + line.PercentComplete) / 3f);
                yield return null;
            }
            // Retain these handles for the lifetime of the prototypes and all their clones.
            try
            {
                if (!source.Result) throw new InvalidOperationException("Missing CommandoBody address");
                StormFX.Tracer = line.Result;
                Populate(source.Result, mat.Result);
                Debug.Log("[Boyce's Mod] Five survivors and seven models loaded.");
            }
            catch (Exception error)
            {
                // Keep the normal game available if a future patch changes the donor hierarchy.
                Debug.LogError("[Boyce's Mod] Survivor registration failed. " + error);
            }
            args.ReportProgress(1f);
        }

        public IEnumerator GenerateContentPackAsync(GetContentPackAsyncArgs args)
        {
            ContentPack.Copy(content, args.output);
            args.ReportProgress(1f);
            yield break;
        }

        public IEnumerator FinalizeAsync(FinalizeAsyncArgs args)
        {
            args.ReportProgress(1f);
            yield break;
        }

        private static Texture2D Texture(string key)
        {
            using (var file = typeof(Plugin).Assembly.GetManifestResourceStream(key + ".png"))
            using (var data = new MemoryStream())
            {
                if (file == null) throw new InvalidDataException("No icon for " + key);
                file.CopyTo(data);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    { name = "SkyTrio" + key, wrapMode = TextureWrapMode.Clamp };
                if (!tex.LoadImage(data.ToArray(), false)) throw new InvalidDataException(key);
                return tex;
            }
        }

        private static Sprite Icon(string key)
        {
            var tex = Texture(key);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // These serialized fields have no public setter on the stock game assemblies.
        internal static void Serialized<T>(T target, string name, object value)
        {
            var field = typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field == null) throw new MissingFieldException(typeof(T).FullName, name);
            field.SetValue(target, value);
        }

        private static BuffDef Buff(string key)
        {
            var buff = ScriptableObject.CreateInstance<BuffDef>();
            buff.name = "SkyTrio" + key + "Buff";
            buff.iconSprite = Icon(key);
            buff.buffColor = Color.white;
            buff.canStack = false;
            return buff;
        }

        private void Populate(GameObject donor, Material template)
        {
            Serialized(content, "_identifier", Plugin.Id);
            vault = new GameObject("SkyTrioPrefabs");
            vault.SetActive(false);
            Object.DontDestroyOnLoad(vault);
            FlightIcon = Buff("Flight");
            MegaBuff = Buff("Mega");
            PlateBuff = Buff("Multitype");
            SpiritBuff = Buff("Judgement");
            SpiritBuff.name = "SkyTrioSpiritBuff";
            DanceBuff = Buff("Dance");
            BondBuff = Buff("Bond");
            DoubleBuff = Buff("DoubleTeam");
            AgilityBuff = Buff("Agility");
            FlipBuff = Buff("AerialAce");
            FlipBuff.name = "SkyTrioSecondJump";
            FlipBuff.isHidden = true;
            BondSpotlightBuff = Buff("Bond");
            BondSpotlightBuff.name = "SkyTrioBondSpotlight";
            BondSpotlightBuff.isHidden = true;
            var list = new[] {
                Create(donor, template, "Dragonite", "b620e465fd064dd39244d12ace476d14", new Color32(255,175,74,255), 31f),
                Create(donor, template, "Rayquaza", "8cf959e9d60f483f9dca87cc5d4c38de", new Color32(69,236,168,255), 32f),
                Create(donor, template, "Arceus", "182e7ec72aa144d2845ece671fd0da77", new Color32(255,229,147,255), 33f),
                Create(donor, template, "Haxorus", "9407c90359924a29b8292f716c680b4c", new Color32(246,52,75,255), 34f),
                Create(donor, template, "Greninja", "01a27aed2fef7ebaa7de905374db1da2", new Color32(54,202,255,255), 35f)
            };
            content.entityStateTypes.Add(new[] { typeof(FlightMain), typeof(DragonClaw), typeof(ThunderPunch),
                typeof(Agility), typeof(HyperBeam), typeof(DracoMeteor), typeof(PrimaryMeteor), typeof(SecondaryBeam),
                typeof(DragonAscent), typeof(MegaEvolution), typeof(JudgementDay), typeof(Swift), typeof(ArceusDash),
                typeof(DragonTail), typeof(DragonPulse), typeof(DragonDance), typeof(Outrage),
                typeof(WaterShuriken), typeof(Cut), typeof(AerialAce), typeof(DoubleTeam),
                typeof(BattleBond), typeof(SuperWaterShuriken), typeof(DecoyShuriken), typeof(NinjaMain) });
            content.skillDefs.Add(definitions.ToArray());
            content.skillFamilies.Add(families.ToArray());
            content.buffDefs.Add(new[] { FlightIcon, MegaBuff, PlateBuff, SpiritBuff, DanceBuff, BondBuff, DoubleBuff, AgilityBuff, FlipBuff, BondSpotlightBuff });
            content.bodyPrefabs.Add(list.Select(x => x.bodyPrefab).ToArray());
            var ninja = list.Single(x => x.cachedName == "SkyTrioGreninja");
            content.bodyPrefabs.Add(new[] { DoubleTeam.MakeClone(ninja.bodyPrefab, vault.transform) });
            content.survivorDefs.Add(list);
        }

        private SurvivorDef Create(GameObject donor, Material template, string species, string assetId, Color accent, float order)
        {
            current = "SkyTrio" + species;
            string token = "SKY_" + species.ToUpperInvariant();
            // Keep the stock networking, hurt boxes, camera, interaction, spawn pod and death logic.
            // The source object and its shared skills and skins are never modified.
            var prefab = Object.Instantiate(donor, vault.transform, false);
            prefab.name = current + "Body";
            prefab.SetActive(true);
            var net = prefab.GetComponent<NetworkIdentity>();
            Serialized(net, "m_AssetId", NetworkHash128.Parse(assetId));
            var body = prefab.GetComponent<CharacterBody>();
            body.baseNameToken = token + "_NAME";
            body.subtitleNameToken = token + "_SUBTITLE";
            body.bodyColor = accent;
            body.portraitIcon = Texture(species + "Portrait");
            body.autoCalculateLevelStats = false;
            body.baseMaxHealth = 150f;
            body.levelMaxHealth = 45f;
            body.baseRegen = 1.5f;
            body.levelRegen = .3f;
            body.baseMoveSpeed = 7.5f;
            body.baseAcceleration = 95f;
            body.baseJumpPower = 16f;
            body.baseJumpCount = 1;
            body.baseArmor = 15f;
            body.baseDamage = 13f;
            body.levelDamage = 2.6f;
            body.baseAttackSpeed = 1f;
            bool ninja = species == "Greninja";
            if (ninja)
            {
                body.baseMaxHealth = 120f;
                body.levelMaxHealth = 36f;
                body.baseMoveSpeed = 9f;
                body.baseJumpPower = 18f;
                body.baseJumpCount = 3;
                body.baseArmor = 10f;
            }
            body.bodyFlags |= CharacterBody.BodyFlags.SprintAnyDirection;
            body.canAimWhileRunning = true;
            body.alwaysAim = true;
            body.hideCrosshair = false;
            var camera = prefab.GetComponent<CameraTargetParams>();
            if (camera && camera.cameraParams)
            {
                camera.cameraParams = Object.Instantiate(camera.cameraParams);
                var view = camera.cameraParams.data;
                // Allow space above the serpent's crest and around Arceus's plate orbit.
                view.idealLocalCameraPos = species == "Rayquaza" ? new Vector3(1.15f, 1.65f, -10.65f)
                    : species == "Arceus" ? new Vector3(0f, .65f, -8.5f)
                    : species == "Haxorus" ? new Vector3(.85f, .73f, -7.65f)
                    : ninja ? new Vector3(.8f, .42f, -6.5f) : new Vector3(0f, .4f, -7f);
                view.pivotVerticalOffset = species == "Rayquaza" ? 1.8f : 1.35f;
                camera.cameraParams.data = view;
            }

            var main = EntityStateMachine.FindByCustomName(prefab, "Body");
            var weapon = EntityStateMachine.FindByCustomName(prefab, "Weapon");
            if (!main || !weapon) throw new InvalidOperationException("Missing Body or Weapon state machine.");
            var oldMain = main.mainStateType;
            if (ninja) main.mainStateType = new SerializableEntityStateType(typeof(NinjaMain));
            else if (species != "Haxorus") main.mainStateType = new SerializableEntityStateType(typeof(FlightMain));
            if (main.initialStateType.typeName == oldMain.typeName) main.initialStateType = main.mainStateType;
            if (body.preferredInitialStateType.typeName == oldMain.typeName) body.preferredInitialStateType = main.mainStateType;

            var locator = prefab.GetComponent<ModelLocator>();
            var model = locator.modelTransform.GetComponent<CharacterModel>();
            var skin = InstallModel(model, template, null, species);
            var display = new GameObject(current + "Display");
            display.transform.SetParent(vault.transform, false);
            var mannequin = display.AddComponent<CharacterModel>();
            InstallModel(mannequin, template, skin, species);

            var skills = prefab.GetComponent<SkillLocator>();
            var flight = Icon("Flight");
            skills.passiveSkill = new SkillLocator.PassiveSkill {
                enabled = species != "Haxorus", icon = ninja ? Icon("AerialAce") : flight,
                skillNameToken = ninja ? "SKY_TRIPLEJUMP" : "SKY_FLIGHT",
                skillDescriptionToken = ninja ? "SKY_TRIPLEJUMP_DESC" : "SKY_FLIGHT_DESC",
                keywordToken = string.Empty
            };
            if (species == "Dragonite")
            {
                prefab.AddComponent<AgilityPower>();
                Slot(skills.primary, "Primary", Define<DragonClaw>("Claw", 0));
                Slot(skills.secondary, "Secondary", Define<ThunderPunch>("Punch", Balance.PunchCooldown));
                Slot(skills.utility, "Utility", Define<Agility>("Agility", Balance.AgilityCooldown));
                Slot(skills.special, "Special", Define<HyperBeam>("Beam", Balance.BeamCooldown),
                    Define<DracoMeteor>("Meteor", Balance.MeteorCooldown));
            }
            else if (species == "Rayquaza")
            {
                prefab.AddComponent<MegaPower>();
                prefab.AddComponent<AscentLanding>();
                prefab.AddComponent<AscentMarker>();
                Slot(skills.primary, "Primary", Define<PrimaryMeteor>("Meteor", 0));
                Slot(skills.secondary, "Secondary", Define<SecondaryBeam>("Beam", 6f));
                Slot(skills.utility, "Utility", Define<DragonAscent>("Ascent", 5f));
                Slot(skills.special, "Special", Define<MegaEvolution>("Mega", MegaEvolution.Length));
            }
            else if (ninja)
            {
                prefab.AddComponent<BondPower>();
                prefab.AddComponent<TorrentVolley>();
                prefab.AddComponent<DoubleTeamPower>();
                Slot(skills.primary, "Primary", Define<WaterShuriken>("WaterShuriken", 0));
                Slot(skills.secondary, "Secondary", Define<Cut>("Cut", 0), Define<AerialAce>("AerialAce", 4f));
                Slot(skills.utility, "Utility", Define<DoubleTeam>("DoubleTeam", 12f));
                Slot(skills.special, "Special", Define<BattleBond>("Bond", BondClock.Cooldown));
                Super = Define<SuperWaterShuriken>("SuperWaterShuriken", 0);
            }
            else if (species == "Haxorus")
            {
                prefab.AddComponent<DancePower>();
                Slot(skills.primary, "Primary", Define<DragonTail>("Tail", 0));
                Slot(skills.secondary, "Secondary", Define<DragonPulse>("Pulse", Balance.PulseCooldown));
                Slot(skills.utility, "Utility", Define<DragonDance>("Dance", Balance.DanceCooldown));
                Slot(skills.special, "Special", Define<Outrage>("Outrage", Balance.RageCooldown));
            }
            else
            {
                prefab.AddComponent<PlateOrbit>();
                prefab.AddComponent<ArceusSpirit>();
                prefab.AddComponent<SwiftStars>();
                body.bodyFlags |= CharacterBody.BodyFlags.ImmuneToVoidDeath | CharacterBody.BodyFlags.ImmuneToExecutes;
                Slot(skills.primary, "Primary", Define<PrimaryMeteor>("Meteor", 0));
                Slot(skills.secondary, "Secondary", Define<Swift>("Swift", 0));
                Slot(skills.utility, "Utility", Define<ArceusDash>("Dash", 3f));
                Slot(skills.special, "Special", Define<JudgementDay>("Judgement", 60f));
            }
            // Discard any unrelated alternate slots from newer revisions of the donor.
            foreach (var skill in prefab.GetComponents<GenericSkill>())
                if (skill != skills.primary && skill != skills.secondary && skill != skills.utility && skill != skills.special)
                    Object.DestroyImmediate(skill);

            var def = ScriptableObject.CreateInstance<SurvivorDef>();
            def.cachedName = current;
            def.bodyPrefab = prefab;
            def.displayPrefab = display;
            def.displayNameToken = token + "_NAME";
            def.descriptionToken = token + "_DESCRIPTION";
            def.outroFlavorToken = token + "_END";
            def.mainEndingEscapeFailureFlavorToken = token + "_FAIL";
            def.primaryColor = accent;
            def.desiredSortPosition = order;
            def.hidden = false;
            return def;
        }

        private static SkinDef InstallModel(CharacterModel model, Material template, SkinDef shared, string species)
        {
            foreach (var donor in model.GetComponentsInChildren<Renderer>(true))
            {
                donor.enabled = false;
                donor.forceRenderingOff = true;
            }
            foreach (var light in model.GetComponentsInChildren<Light>(true)) light.enabled = false;
            // The original character's cosmetic sockets do not fit the wings or spine.
            model.itemDisplayRuleSet = null;
            model.baseLightInfos = Array.Empty<CharacterModel.LightInfo>();
            var rig = DrakeRig.Create(model.transform, shared != null, template, species);
            // The hangar's upper light falls off above the normal survivor head height.
            // Both forms, the mouth socket and cinematic bounds inherit the scale.
            // Keep it off the physical capsule, interaction checks and lobby display.
            if (shared) rig.transform.localScale = Vector3.one * Balance.DisplayScale(species);
            else if (species == "Rayquaza") rig.transform.localScale = Vector3.one * Balance.SerpentScale;
            var skinRenderer = (SkinnedMeshRenderer)rig.renderers[0];
            Serialized(model, "mainSkinnedMeshRenderer", skinRenderer);
            model.baseRendererInfos = rig.renderers.Select(r => new CharacterModel.RendererInfo {
                renderer = r, defaultMaterial = r.sharedMaterial,
                defaultShadowCastingMode = ShadowCastingMode.On, ignoreOverlays = false
            }).ToArray();
            // Both roots have an identical SkyTrioRig path, which lets SkinDef apply the
            // same renderer template to the selection screen and to spawned characters.
            var skin = shared;
            if (!skin)
            {
                skin = ScriptableObject.CreateInstance<SkinDef>();
                skin.name = "SkyTrio" + species + "Default";
                skin.nameToken = species == "Haxorus" ? "SKY_SHINY" : "SKY_SKIN";
                skin.icon = Icon(species + "Portrait");
                skin.rootObject = model.gameObject;
                skin.skinDefParams = ScriptableObject.CreateInstance<SkinDefParams>();
                skin.skinDefParams.name = "SkyTrio" + species + "SkinParams";
                skin.skinDefParams.rendererInfos = model.baseRendererInfos;
            }
            var controller = model.GetComponent<ModelSkinController>() ?? model.gameObject.AddComponent<ModelSkinController>();
            controller.skins = new[] { skin };
            return skin;
        }

        private SkillDef Define<T>(string key, float cooldown) where T : EntityState
        {
            SkillDef def = key == "Mega" ? (SkillDef)ScriptableObject.CreateInstance<EvolveSkillDef>()
                : key == "Bond" || key == "SuperWaterShuriken" ? ScriptableObject.CreateInstance<BondSkillDef>()
                : key == "Ascent" ? ScriptableObject.CreateInstance<AscentSkillDef>() : ScriptableObject.CreateInstance<SkillDef>();
            def.skillName = current + key;
            ((ScriptableObject)def).name = def.skillName;
            def.skillNameToken = "SKY_" + key.ToUpperInvariant();
            def.skillDescriptionToken = def.skillNameToken + "_DESC";
            def.keywordTokens = Array.Empty<string>();
            def.icon = Icon(key);
            def.activationState = new SerializableEntityStateType(typeof(T));
            def.activationStateMachineName = "Weapon";
            def.baseRechargeInterval = cooldown;
            def.baseMaxStock = def.rechargeStock = def.requiredStock = 1;
            def.stockToConsume = cooldown == 0 ? 0 : 1;
            def.mustKeyPress = cooldown != 0;
            def.resetCooldownTimerOnUse = false;
            def.beginSkillCooldownOnSkillEnd = key == "Outrage";
            def.cancelSprintingOnActivation = key == "Claw" || key == "Beam" || key == "Meteor";
            def.canceledFromSprinting = false;
            def.isCombatSkill = key != "Agility" && key != "Dance" && key != "DoubleTeam" && key != "Bond";
            def.interruptPriority = cooldown == 0 ? InterruptPriority.Skill : InterruptPriority.PrioritySkill;
            if (def is BondSkillDef)
            {
                def.baseMaxStock = key == "Bond" ? 1 : BondClock.Capacity;
                def.ignoreCooldownScaling = def.dontAllowPastMaxStocks = def.mustKeyPress = true;
                def.bonusStockMultiplier = 0;
                def.stockToConsume = 1;
                def.interruptPriority = InterruptPriority.PrioritySkill;
            }
            definitions.Add(def);
            return def;
        }

        private void Slot(GenericSkill slot, string title, params SkillDef[] variants)
        {
            var family = ScriptableObject.CreateInstance<SkillFamily>();
            ((ScriptableObject)family).name = current + title + "Family";
            family.variants = variants.Select(def => new SkillFamily.Variant {
                skillDef = def, viewableNode = new ViewablesCatalog.Node(def.skillNameToken, false, null)
            }).ToArray();
            slot.skillName = title;
            slot.hideInCharacterSelect = slot.hideInLoadoutSelect = false;
            Serialized(slot, "_skillFamily", family);
            families.Add(family);
        }
    }
}
