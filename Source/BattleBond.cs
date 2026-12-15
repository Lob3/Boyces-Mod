using System.Collections.Generic;
using EntityStates;
using RoR2;
using RoR2.Skills;
using RoR2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    // The replicated Weapon state starts one local clock on each peer. Stock
    // pickups and changes to attack speed must never extend or refill a form.
    internal sealed class BondClock
    {
        internal const float Reveal = 2.35f, Length = 3.6f, Duration = 60f, Cooldown = 30f;
        internal const int Capacity = 2;
        private double revealAt, playableAt, endAt, readyAt;
        internal int Remaining { get; private set; }
        internal bool Ready(double now) => now >= readyAt;
        internal bool Visible(double now) => now >= revealAt && now < endAt;
        internal bool Active(double now) => now >= playableAt && now < endAt;
        internal float SecondsLeft(double now) => Active(now) ? (float)(endAt-now) : 0;
        internal float Recovery(double now) => now < endAt || Ready(now) ? 0 : (float)(now-endAt);

        internal bool Start(double now, float elapsed=0)
        {
            if (!Ready(now)) return false;
            revealAt = now - elapsed + Reveal;
            playableAt = now - elapsed + Length;
            endAt = playableAt + Duration;
            readyAt = endAt + Cooldown;
            Remaining = Capacity;
            return true;
        }

        internal bool Spend(double now)
        {
            if (!Active(now) || Remaining == 0) return false;
            --Remaining;
            return true;
        }
    }

    // Server-only marker. A new stage starts clean even on a loop. Replacing a
    // player body or disconnecting the first caster must not reopen the shot.
    internal sealed class BondShown : MonoBehaviour { }

    public sealed class BattleBond : StormSkill
    {
        protected override string Move => "Bond";
        protected override float Seconds => BondClock.Length;
        private float stamp = -1;
        private BondPower power;
        private BondShot shot;
        private HashSet<CharacterBody> protectedViewers;
        private float nextCheck;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;

        public override void OnSerialize(NetworkWriter writer)
        {
            base.OnSerialize(writer);
            writer.Write(stamp<0 ? Run.FixedTimeStamp.now.t : stamp);
        }

        public override void OnDeserialize(NetworkReader reader)
        {
            base.OnDeserialize(reader);
            float value = reader.ReadSingle();
            if (!float.IsNaN(value) && !float.IsInfinity(value)) stamp=value;
        }

        public override void OnEnter()
        {
            base.OnEnter();
            float now = Run.FixedTimeStamp.now.t;
            if (stamp < 0 || stamp>now+.25f) stamp=now;
            float offset = Mathf.Clamp(now-stamp,0,Seconds);
            age = fixedAge = offset;
            power = characterBody.GetComponent<BondPower>();
            if (!power || !power.Begin(offset))
            {
                power = null;
                duration = 0;
                return;
            }
            if (rig) rig.AlignBond(offset);
            if (NetworkServer.active && offset < Seconds)
            {
                characterBody.AddTimedBuff(RoR2Content.Buffs.HiddenInvincibility,Seconds-offset+.18f);
                // Only the server chooses the winner if two Greninjas transform
                // together. The replicated marker follows the winning body.
                var stage = Stage.instance;
                if (characterBody.isPlayerControlled && stage && !stage.GetComponent<BondShown>())
                {
                    stage.gameObject.AddComponent<BondShown>();
                    characterBody.AddTimedBuff(SurvivorPack.BondSpotlightBuff,Seconds-offset);
                    protectedViewers = new HashSet<CharacterBody>();
                    ProtectViewers();
                }
            }
            shot = BondShot.Begin(characterBody,rig,offset);
        }

        protected override void Tick()
        {
            if (protectedViewers != null && NetworkServer.active && fixedAge >= nextCheck && fixedAge < Seconds)
                ProtectViewers();
        }

        private void ProtectViewers()
        {
            // The world keeps running while the team cannot steer. Include
            // revives and new arrivals without repeatedly extending protection.
            nextCheck = fixedAge + .15f;
            foreach (var viewer in CharacterBody.readOnlyInstancesList)
            {
                if (!viewer || viewer == characterBody || !viewer.isPlayerControlled ||
                    !viewer.healthComponent || !viewer.healthComponent.alive || !protectedViewers.Add(viewer)) continue;
                viewer.AddTimedBuff(RoR2Content.Buffs.HiddenInvincibility,Seconds-fixedAge+.35f);
            }
        }

        public override void OnExit()
        {
            if (power) power.Channeling = false;
            if (shot) shot.Close();
            base.OnExit();
        }
    }

    public sealed class BondSkillDef : SkillDef
    {
        public override bool IsReady(GenericSkill slot)
        {
            var power = slot.GetComponent<BondPower>();
            return power && power.Ready(this == SurvivorPack.Super) && base.IsReady(slot);
        }

        // BondPower writes both clocks. Skip the game's stock regeneration
        // here, including on ticks when we are switching skill definitions.
        public override void OnFixedUpdate(GenericSkill slot, float deltaTime) { }
    }

    public sealed class BondPower : MonoBehaviour
    {
        private readonly BondClock clock = new BondClock();
        private CharacterBody body;
        private GenericSkill slot;
        private bool started, transformed;
        internal bool Channeling { get; set; }
        private TextMeshProUGUI label;
        private SkillIcon icon;
        private int displayed = -1;
        private static double Now => Time.fixedTimeAsDouble;

        internal bool Ready(bool super) => super ? transformed && clock.Active(Now) && clock.Remaining > 0
                                                : !transformed && clock.Ready(Now);

        internal bool Begin(float elapsed=0)
        {
            if (!clock.Start(Now,elapsed)) return false;
            body = GetComponent<CharacterBody>();
            slot = body.skillLocator.special;
            started = true;
            Channeling = true;
            Util.PlaySound("Play_mage_m2_iceSpear_charge",gameObject);
            Refresh();
            return true;
        }

        internal bool TryThrow()
        {
            if (!clock.Spend(Now)) return false;
            // OnExecute runs on the movement authority, OnEnter runs on
            // everyone. Set the absolute balance to avoid a double debit.
            Refresh();
            return true;
        }

        private void Refresh()
        {
            if (!slot) return;
            if (slot.skillDef == SurvivorPack.Super)
            {
                slot.stock = clock.Remaining;
                slot.rechargeStopwatch = 0;
            }
            else if (slot.skillDef is BondSkillDef)
            {
                slot.stock = clock.Ready(Now) ? 1 : 0;
                slot.rechargeStopwatch = clock.Recovery(Now);
            }
        }

        private void FixedUpdate()
        {
            if (!started || !body || !slot) return;
            bool active = clock.Visible(Now);
            if (active != transformed)
            {
                transformed = active;
                if (active)
                {
                    if (NetworkServer.active) body.AddBuff(SurvivorPack.BondBuff);
                    slot.SetSkillOverride(this,SurvivorPack.Super,GenericSkill.SkillOverridePriority.Contextual);
                    Util.PlaySound("Play_mage_m2_iceSpear_shoot",gameObject);
                }
                else
                {
                    if (NetworkServer.active) body.RemoveBuff(SurvivorPack.BondBuff);
                    slot.UnsetSkillOverride(this,SurvivorPack.Super,GenericSkill.SkillOverridePriority.Contextual);
                    StormFX.Gust(body.corePosition);
                    HideClock();
                }
                var rig = FlightMain.RigOf(body);
                if (rig) rig.SetMega(active);
            }
            Refresh();
            if (clock.Ready(Now)) started = false;
        }

        private void HideClock()
        {
            if (label) Destroy(label.gameObject);
            icon = null;
            label = null;
            displayed = -1;
        }

        private void OnDestroy() => HideClock();

        // The normal HUD already shows the charge count. Place the form
        // lifetime on that player's special icon, including in split screen.
        private void LateUpdate()
        {
            if (!transformed || Channeling) return;
            if (!icon || icon.targetSkill != slot || !label)
            {
                HideClock();
                foreach (var hud in HUD.readOnlyInstanceList)
                {
                    if (!hud || hud.targetBodyObject != gameObject || hud.skillIcons == null) continue;
                    foreach (var candidate in hud.skillIcons)
                    {
                        if (!candidate || candidate.targetSkill != slot || !candidate.cooldownText) continue;
                        icon = candidate;
                        var go = new GameObject("Battle Bond time",typeof(RectTransform));
                        var rect = (RectTransform)go.transform;
                        rect.SetParent(icon.transform,false);
                        rect.anchorMin = rect.anchorMax = new Vector2(.5f,1f);
                        rect.pivot = new Vector2(.5f,0);
                        rect.sizeDelta = new Vector2(66,20);
                        rect.anchoredPosition = new Vector2(0,2);
                        label = go.AddComponent<TextMeshProUGUI>();
                        label.raycastTarget = false;
                        label.font = icon.cooldownText.font;
                        label.alignment = TextAlignmentOptions.Center;
                        label.fontSize = 15f;
                        label.fontStyle = FontStyles.Bold;
                        break;
                    }
                    if (label) break;
                }
            }
            int seconds = Mathf.CeilToInt(clock.SecondsLeft(Now));
            if (!label || seconds == displayed) return;
            displayed = seconds;
            label.color = seconds <= 10 ? new Color32(255,204,88,255) : new Color32(132,246,255,255);
            label.text = seconds + "s";
        }
    }
}
