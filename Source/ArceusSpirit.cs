using RoR2;
using UnityEngine;
using UnityEngine.Networking;

namespace SkyTrio
{
    // HealthComponent discovers these two receivers on the body during Awake.
    // Its damage callback runs before the death decision, even for overkill.
    public sealed class ArceusSpirit : MonoBehaviour, IOnTakeDamageServerReceiver, IOnIncomingDamageServerReceiver
    {
        private CharacterBody body;
        private bool offered;
        private void Awake() => body = GetComponent<CharacterBody>();

        internal static bool Down(CharacterBody b) =>
            b && SurvivorPack.SpiritBuff && b.HasBuff(SurvivorPack.SpiritBuff);

        public void OnIncomingDamageServer(DamageInfo info)
        {
            if (Down(body)) info.rejected = true;
        }

        public void OnTakeDamageServer(DamageReport report)
        {
            if (!NetworkServer.active || !body || !body.isPlayerControlled || !body.healthComponent ||
                body.healthComponent.alive || !SurvivorPack.SpiritBuff) return;
            body.healthComponent.Networkhealth = 1f;
            if (!Down(body)) body.AddBuff(SurvivorPack.SpiritBuff);
        }

        private void FixedUpdate()
        {
            if (!Down(body)) { offered = false; return; }
            var health = body.healthComponent;
            if (!health || !health.alive) return;
            if (NetworkServer.active && health.health > 1) health.Networkhealth = 1f;
            // Stock is consumed by the input owner. Offer one emergency cast
            // per knockdown, never a new charge every tick during the cinematic.
            if (!offered && (body.hasEffectiveAuthority || NetworkServer.active) &&
                body.skillLocator && body.skillLocator.special)
            {
                offered = true;
                if (body.skillLocator.special.stock == 0) body.skillLocator.special.AddOneStock();
            }
        }

        internal static void Restore(CharacterBody target)
        {
            if (!NetworkServer.active || !Down(target) || !target.healthComponent ||
                !target.healthComponent.alive) return;
            target.RemoveBuff(SurvivorPack.SpiritBuff);
            target.healthComponent.Networkhealth = target.healthComponent.fullHealth;
            target.healthComponent.RechargeShieldFull();
            target.AddTimedBuff(RoR2Content.Buffs.HiddenInvincibility, 3f);
        }

        private void OnGUI()
        {
            if (!Down(body) || !body.hasEffectiveAuthority || Time.timeScale <= 0) return;
            foreach (var view in CameraRigController.readOnlyInstancesList)
            {
                if (!view || view.targetBody != body || !view.sceneCam || view.hasOverride) continue;
                Rect r = view.sceneCam.pixelRect;
                GUI.Box(new Rect(r.center.x - 165, Screen.height - r.yMax + r.height * .68f, 330, 32),
                    "ARCEUS  /  Press Special to rise again");
            }
        }
    }
}
