using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // The caster starts immediately. The server's stage-opening marker expands
    // that same shot to other viewers without restarting the transformation.
    [DefaultExecutionOrder(350)]
    public sealed class BondShot : MonoBehaviour, ICameraStateProvider
    {
        private static BondShot spotlight;
        internal static bool SharedPlaying => spotlight && !spotlight.closed;
        private readonly Dictionary<CameraRigController,CameraState> cameras =
            new Dictionary<CameraRigController,CameraState>();
        private CharacterBody body;
        private DrakeRig rig;
        private BondWater water;
        private float begin;
        private Vector3 forward;
        private bool closed;
        private float Elapsed => Mathf.Max(0,Time.time-begin);

        internal static BondShot Begin(CharacterBody caster,DrakeRig model,float elapsed)
        {
            if (!caster || elapsed>=BondClock.Length || Application.isBatchMode ||
                SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null) return null;
            var go = new GameObject("SkyTrio Battle Bond");
            var shot = go.AddComponent<BondShot>();
            shot.body = caster;
            shot.rig = model;
            shot.begin = Time.time-elapsed;
            var facing = model ? model.transform.forward : caster.transform.forward;
            facing.y=0;
            shot.forward = facing.sqrMagnitude>.001f ? facing.normalized : Vector3.forward;
            go.transform.position = caster.footPosition;
            go.transform.rotation = Quaternion.LookRotation(shot.forward);
            shot.water = new BondWater(go);
            shot.UpdateAudience(true);
            return shot;
        }

        private void UpdateAudience(bool firstFrame)
        {
            // Skill and buff replication can arrive in either order. Latch the
            // marker until this shot ends, even if the buff expires a tick early.
            bool canJoin = Elapsed < BondClock.Length-.25f;
            if (!SharedPlaying && canJoin && body.HasBuff(SurvivorPack.BondSpotlightBuff))
                spotlight = this;
            bool shared = spotlight == this;
            if (MegaShot.EvolutionPlaying || (SharedPlaying && !shared))
            {
                if (cameras.Count != 0) ReleaseCameras();
                return;
            }
            // Pick up late viewers and cameras released by private shots.
            if (!firstFrame && (!shared || !canJoin)) return;
            foreach (var c in CameraRigController.readOnlyInstancesList)
            {
                if (!c || !c.isActiveAndEnabled || !c.sceneCam || c.cameraMode==null || c.hasOverride ||
                    c.isCutscene || c.doNotOverrideCameraState || cameras.ContainsKey(c) ||
                    (!shared && c.targetBody!=body) ||
                    (c.localUserViewer==null && !c.viewer && !c.targetBody)) continue;
                cameras.Add(c,c.currentCameraState);
                c.SetOverrideCam(this,0);
            }
        }

        private void ReleaseCameras()
        {
            foreach (var pair in cameras)
            {
                var c = pair.Key;
                if (!c || !c.IsOverrideCam(this)) continue;
                c.currentCameraState = pair.Value;
                c.SetOverrideCam(null,0);
            }
            cameras.Clear();
        }

        private void Release()
        {
            if (spotlight == this) spotlight = null;
            ReleaseCameras();
        }

        internal void Close()
        {
            if (closed) return;
            closed = true;
            Release();
            Destroy(gameObject);
        }
        private void OnDisable() => Release();
        private void OnDestroy()
        {
            Release();
            water?.Dispose();
        }
        private void LateUpdate()
        {
            if (closed) return;
            if (!body || !body.isActiveAndEnabled || !body.healthComponent || !body.healthComponent.alive ||
                Elapsed>=BondClock.Length) { Close(); return; }
            UpdateAudience(false);
            transform.position = body.footPosition;
            water.Paint(Elapsed,rig);
        }

        private static float Ease(float a,float b,float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        internal static void Frame(float t,Vector3 foot,Vector3 face,Vector3 front,Vector3 hub,
            out Vector3 focus,out Vector3 offset,out float fov)
        {
            float angle, rise, reach;
            if (t<.93f)
            {
                // Dive from a high three-quarter view into the hand seal.
                float u=Ease(0,.98f,t);
                float stand=Ease(.30f,.78f,t);
                focus=foot+Vector3.up*(.78f+.84f*stand)+front*.13f;
                focus=Vector3.Lerp(focus,face+front*.13f+Vector3.up*.02f,.32f*stand);
                angle = 38-31*u;
                rise = .57f-.49f*u;
                reach = 3.4f-1.35f*u;
                fov = 43-3*u;
            }
            else if (t<BondClock.Reveal)
            {
                // Follow the swirl around the shoulder. Settle on the centre
                // of the actual back piece as the four tips spin into place.
                float orbit=Ease(.88f,1.88f,t);
                float close=Ease(1.12f,1.97f,t);
                float burst=Ease(2.17f,BondClock.Reveal,t);
                focus=Vector3.Lerp(foot+Vector3.up*1.14f,hub,orbit);
                angle=-74-118*orbit-5*close;
                rise=1.03f-.60f*orbit;
                reach=4.12f-1.48f*close+.38f*burst;
                fov=44-6*close+4*burst;
            }
            else
            {
                // Burst through the crest into a low hero angle, then make
                // space for the landing and the last outward ripple.
                float u=Ease(BondClock.Reveal,BondClock.Length,t);
                focus=foot+Vector3.up*Mathf.Lerp(1.41f,.76f,Ease(2.78f,3.39f,t));
                angle=-24+40*u;
                rise=-.43f+.82f*u;
                reach=3.59f+1.06f*u;
                fov=39+4*u;
            }
            offset=Quaternion.Euler(0,angle,0)*front*reach+Vector3.up*rise;
        }

        private bool Controls(CameraRigController c) =>
            !closed && c && c.IsOverrideCam(this) && cameras.ContainsKey(c) && (spotlight==this || c.targetBody==body);

        public void GetCameraState(CameraRigController c,ref CameraState state)
        {
            if (!body || !Controls(c)) return;
            if (c.cameraMode!=null && !c.doNotOverrideCameraState) cameras[c]=state;
            var foot=body.footPosition;
            var face=rig ? rig.NinjaFace : foot+Vector3.up;
            var hub=rig ? rig.NinjaStarCenter : foot+Vector3.up*1.4f-forward*.3f;
            Frame(Elapsed,foot,face,forward,hub,out var focus,out var offset,out float fov);
            var dir=offset.normalized;
            float reach=offset.magnitude/(c.sceneCam ? Mathf.Clamp(c.sceneCam.aspect,.5f,1f) : 1f);
            float room=reach;
            if (Physics.SphereCast(focus,.16f,dir,out var hit,reach,LayerIndex.world.mask,QueryTriggerInteraction.Ignore))
                room=Mathf.Max(.18f,hit.distance-.04f);
            state.position=focus+dir*room;
            state.rotation=Quaternion.LookRotation(-dir);
            state.fov=Mathf.Min(90,fov+38*(1-room/reach));
        }

        public bool IsUserLookAllowed(CameraRigController c) => !Controls(c);
        public bool IsUserControlAllowed(CameraRigController c) => !Controls(c);
        public bool IsHudAllowed(CameraRigController c) => !Controls(c);

        private void OnGUI()
        {
            if (closed || Event.current.type!=EventType.Repaint || Time.timeScale<=0) return;
            float t=Elapsed;
            float bars=Ease(0,.15f,t)*(1-Ease(BondClock.Length-.28f,BondClock.Length,t));
            float light=Ease(-.10f,0,t-BondClock.Reveal)*(1-Ease(0,.24f,t-BondClock.Reveal));
            var prior=GUI.color;
            foreach (var pair in cameras)
            {
                var c=pair.Key;
                if (!Controls(c) || !c.sceneCam) continue;
                var rect=c.sceneCam.pixelRect;
                float y=Screen.height-rect.yMax, h=rect.height*.063f*bars;
                GUI.color=new Color(.006f,.014f,.03f,.98f);
                GUI.DrawTexture(new Rect(rect.x,y,rect.width,h),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x,y+rect.height-h,rect.width,h),Texture2D.whiteTexture);
                if (light<=0) continue;
                GUI.color=new Color(.83f,.97f,1,.80f*light);
                GUI.DrawTexture(new Rect(rect.x,y+h,rect.width,rect.height-2*h),Texture2D.whiteTexture);
            }
            GUI.color=prior;
        }
    }
}
