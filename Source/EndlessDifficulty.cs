using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using RoR2;
using RoR2.UI;
using UnityEngine;

namespace SkyTrio
{
    // Installed on both host and clients. Run already calculates time, difficulty,
    // stages, and player-count scaling on each peer, including late joiners.
    internal sealed class EndlessDifficulty : MonoBehaviour
    {
        private static readonly FieldInfo AmbientCap = typeof(Run).GetField("ambientLevelCap",
            BindingFlags.Static | BindingFlags.NonPublic);
        private readonly List<EndlessMeter> meters = new List<EndlessMeter>();
        private Run activeRun;
        private int? previousCap;
        private Action<float> setLevel;
        private Action<int> setFloor;
        private Action notifyLevelUp;
        private int towerFloor;

        private void OnEnable()
        {
            Run.onRunStartGlobal += Begin;
            Run.onRunDestroyGlobal += End;
            Run.onRunAmbientLevelUp += OnLevelUp;
        }

        private void OnDisable()
        {
            Run.onRunStartGlobal -= Begin;
            Run.onRunDestroyGlobal -= End;
            Run.onRunAmbientLevelUp -= OnLevelUp;
            Clear();
        }

        private void Begin(Run run)
        {
            Clear();
            activeRun = run;
            try
            {
                if (run is InfiniteTowerRun)
                {
                    // Simulacrum uses a literal limit in its own difficulty calculation.
                    var type = typeof(Run);
                    setLevel = (Action<float>)type.GetProperty("ambientLevel").GetSetMethod(true)
                        .CreateDelegate(typeof(Action<float>), run);
                    setFloor = (Action<int>)type.GetProperty("ambientLevelFloor").GetSetMethod(true)
                        .CreateDelegate(typeof(Action<int>), run);
                    notifyLevelUp = (Action)type.GetMethod("OnAmbientLevelUp", BindingFlags.Instance |
                        BindingFlags.NonPublic).CreateDelegate(typeof(Action), run);
                    towerFloor = EndlessProgress.TowerCap;
                    StartCoroutine(FollowTower(run));
                }
                else
                {
                    // Keep the native stat, healing, spawn, and level-up paths. Team XP
                    // has its own finite lookup table and is never modified here.
                    int cap = (int)AmbientCap.GetValue(null);
                    AmbientCap.SetValue(null, EndlessProgress.SafeLevel);
                    previousCap = cap;
                }
            }
            catch (Exception error)
            {
                Clear();
                Debug.LogError("[SkyTrio] Could not enable endless difficulty. " + error);
            }
        }

        private void End(Run run)
        {
            if (run == activeRun) Clear();
        }

        private void Clear()
        {
            StopAllCoroutines();
            if (previousCap.HasValue && (int)AmbientCap.GetValue(null) == EndlessProgress.SafeLevel)
                AmbientCap.SetValue(null, previousCap.Value);
            previousCap = null;
            setLevel = null;
            setFloor = null;
            notifyLevelUp = null;
            activeRun = null;
            foreach (var meter in meters) meter.Remove();
            meters.Clear();
        }

        private IEnumerator FollowTower(Run run)
        {
            // Run writes 9999 every FixedUpdate even between waves. Resume after
            // those writes so stats and the HUD see the extended value each tick.
            var afterPhysics = new WaitForFixedUpdate();
            while (run)
            {
                yield return afterPhysics;
                if (run && run.ambientLevel == EndlessProgress.TowerCap)
                    ExtendTower(run, false);
            }
        }

        private void ExtendTower(Run run, bool nativeNotification)
        {
            float level = EndlessProgress.TowerLevel(run.difficultyCoefficient);
            if (level <= EndlessProgress.TowerCap) return;
            int before = towerFloor;
            towerFloor = Mathf.FloorToInt(level);
            setLevel(level);
            setFloor(towerFloor);
            if (towerFloor > before && !nativeNotification) notifyLevelUp();
        }

        private void OnLevelUp(Run run)
        {
            if (run != activeRun) return;
            // The first crossing already has a native event. Don't proc items twice.
            if (setLevel != null && run.ambientLevel == EndlessProgress.TowerCap)
                ExtendTower(run, true);

            // The native item manager dirties normal spawns. A few bodies opt
            // into ambient stats with a flag instead of carrying the hidden item.
            var bodies = CharacterBody.readOnlyInstancesList;
            for (int i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                if (body && (body.bodyFlags & CharacterBody.BodyFlags.UsesAmbientLevel) != 0)
                    body.MarkAllStatsDirty();
            }
        }

        private void LateUpdate()
        {
            if (!activeRun) return;
            var huds = HUD.readOnlyInstanceList;
            for (int i = meters.Count - 1; i >= 0; --i)
            {
                if (meters[i].Panel) continue;
                meters[i].Remove();
                meters.RemoveAt(i);
            }
            for (int i = 0; i < huds.Count; i++)
            {
                if (!huds[i]) continue;
                var panel = huds[i].gameModeUiInstance;
                if (!panel) continue;
                EndlessMeter meter = null;
                for (int j = 0; j < meters.Count; j++)
                    if (meters[j].Panel == panel) { meter = meters[j]; break; }
                if (meter == null)
                {
                    meter = new EndlessMeter(panel, activeRun is InfiniteTowerRun);
                    meters.Add(meter);
                }
                meter.Refresh(activeRun.ambientLevel);
            }
        }
    }
}
