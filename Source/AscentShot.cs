using System.Collections.Generic;
using RoR2;
using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // CameraRigController adds shake after asking its override for a pose.
    // Run after it so only this shot's launch uses the undisturbed lens.
    [DefaultExecutionOrder(10000)]
    public sealed class AscentShot : MonoBehaviour, ICameraStateProvider
    {
        private readonly Dictionary<CameraRigController,CameraState> cameras =
            new Dictionary<CameraRigController,CameraState>();
        private CharacterBody body;
        private Vector3 origin, forward, point;
        private DrakeRig rig;
        private float subjectSize, launchHeight;
        private readonly Dictionary<CameraRigController,float> clearance =
            new Dictionary<CameraRigController,float>();
        internal const float LockTime = Balance.AscentImpact - .11f;
        private bool closed, struck;
        private float begin;
        private float Elapsed => Mathf.Max(0,Time.time-begin);

        // A spectator's target can be the caster too. Ownership follows the
        // local user's actual body, independently for each split-screen view.
        private static bool IsCasterView(CameraRigController c,CharacterBody caster)
            => c && caster && c.targetBody==caster && c.localUserViewer!=null &&
                c.localUserViewer.cachedBodyObject==caster.gameObject;

        internal static AscentShot Begin(CharacterBody caster, CharacterBody target, float elapsed)
        {
            if (!caster || !target || Application.isBatchMode || MegaShot.EvolutionPlaying || BondShot.SharedPlaying ||
                SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || elapsed >= Balance.AscentLength) return null;
            AscentShot shot = null;
            foreach (var c in CameraRigController.readOnlyInstancesList)
            {
                if (!IsCasterView(c,caster) || !c.isActiveAndEnabled || !c.sceneCam ||
                    c.cameraMode == null || c.hasOverride || c.isCutscene || c.doNotOverrideCameraState) continue;
                if (!shot)
                {
                    shot = new GameObject("SkyTrio Dragon Ascent").AddComponent<AscentShot>();
                    shot.body = caster;
                    shot.origin = caster.corePosition;
                    shot.point = AscentSkillDef.Focus(target);
                    shot.launchHeight = shot.point.y;
                    shot.subjectSize = Mathf.Clamp(Mathf.Max(target.height,2*target.radius),1,16);
                    var dir = shot.point-shot.origin;
                    if (dir.x*dir.x+dir.z*dir.z < .01f) dir = caster.transform.forward;
                    dir.y = 0;
                    shot.forward = dir.sqrMagnitude > .0001f ? dir.normalized : Vector3.forward;
                    shot.begin = Time.time-elapsed;
                }
                shot.cameras.Add(c,c.currentCameraState);
                c.SetOverrideCam(shot,0);
            }
            return shot;
        }

        internal void Track(Vector3 position)
        {
            if (!struck) point = position;
        }

        internal void SetRig(DrakeRig model) => rig = model;

        internal void Impact(Vector3 position)
        {
            point = position;
            struck = true;
        }

        private void Release()
        {
            foreach (var pair in cameras)
            {
                var c = pair.Key;
                if (!c || !c.IsOverrideCam(this)) continue;
                c.currentCameraState = pair.Value;
                c.SetOverrideCam(null,0f);
            }
            cameras.Clear();
            clearance.Clear();
        }

        internal void Close()
        {
            if (closed) return;
            closed = true;
            Release();
            Destroy(gameObject);
        }

        private void OnDisable() { Release(); }
        private void OnDestroy() { Release(); }
        private void Update()
        {
            if (!body || !body.isActiveAndEnabled || !body.healthComponent ||
                !body.healthComponent.alive || Elapsed >= Balance.AscentLength || MegaShot.EvolutionPlaying || BondShot.SharedPlaying)
            {
                Close();
                return;
            }
            foreach (var c in cameras.Keys)
                if (IsCasterView(c,body) && c.IsOverrideCam(this)) return;
            Close();
        }

        private void LateUpdate()
        {
            if (closed || !body || Elapsed >= Balance.AscentReveal) return;
            foreach (var c in cameras.Keys)
                if (IsCasterView(c,body) && c.IsOverrideCam(this))
                    c.transform.position = c.currentCameraState.position;
        }

        private static float S(float a, float b, float t) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        // Three camera positions. Keep the horizon and launch azimuth fixed,
        // ride the descent, then let the dragon fly out of the target shot.
        internal static void Frame(float t, Vector3 origin, Vector3 subject, Vector3 target,
            Vector3 forward, out Vector3 focus, out Vector3 offset, out float bank, out float fov)
        {
            Vector3 side = Vector3.Cross(Vector3.up,forward);
            bank = 0;
            if (t < Balance.AscentReveal)
            {
                // One low dolly and a continuous tilt. A fixed-update motor
                // can report the same pose for several rendered frames, then
                // jump a metre. Never ride those steps on the way to the star.
                float u = Mathf.InverseLerp(Balance.AscentCharge,Balance.AscentApex,t);
                float h = Balance.AscentHeight + Mathf.Max(0,target.y-origin.y);
                float nominal = h*u*(.35f+.65f*u);
                float lift = nominal * S(0,.21f,u);
                lift += (h-nominal)*S(.77f,1,u);
                // A soft limit for a low ceiling. Within the normal motor
                // tolerance neither actor nor target jitter moves the lens.
                float actual = Mathf.Max(0,subject.y-origin.y);
                float delta = actual-nominal;
                float excess = Mathf.Abs(delta) - (2.5f+.022f*nominal);
                if (excess > 0)
                {
                    float limit = nominal+Mathf.Sign(delta)*excess*excess/(1f+excess);
                    lift = Mathf.Lerp(lift,limit,S(0,4,excess));
                }
                float pull = S(.10f,2.09f,t);
                float sky = S(.87f,2.19f,t);
                float launch = S(.20f,.87f,t);
                float aim = lift+1.28f-.64f*launch-.64f*sky;
                focus = origin + Vector3.up*aim;
                offset = (side*.84f+forward*.543f)*(11.1f+3.4f*S(.10f,.61f,t)+7.5f*pull)
                    + Vector3.up*(.68f+.40f*pull-aim);
                fov = 49+7*launch-11*sky;
                return;
            }
            if (t < LockTime)
            {
                float dive = S(Balance.AscentDive,LockTime,t);
                // Move with the actual body. A low ceiling or a blocked dive
                // must not send the camera along the predicted trajectory.
                focus = subject+Vector3.ClampMagnitude(target-subject,3.5f)*(.32f+.30f*dive);
                offset = side*(12.5f+4.5f*dive)+forward*(6.45f-11.45f*dive)+Vector3.up*(1.5f+2*dive);
                bank = -5*dive;
                fov = 49+14*dive;
                return;
            }

            // Hold the victim through the pass. Pull back ahead of the
            // expanding 12 m shell, then reveal the dragon far beyond it.
            float hit = S(Balance.AscentBlast-.018f,Balance.AscentBlast+.32f,t);
            float pullback = S(Balance.AscentBlast+.20f,Balance.AscentLength,t);
            float exit = S(Balance.AscentBlast+.63f,Balance.AscentLength,t);
            focus = target + Vector3.up*(.33f+1.49f*hit+1.24f*pullback)
                + Vector3.ClampMagnitude(subject-target,Balance.AscentRunout)*(.44f*exit);
            offset = side*(9.4f+20.6f*hit+10.5f*pullback)
                + forward*(3.4f-15.8f*pullback)
                + Vector3.up*(.51f+4.65f*hit+10.5f*pullback);
            fov = 45+17*hit-5*pullback;
        }

        // Frame the actual jaw on both skeletons, even if the dive is vertical.
        // Leave the face gradually to reveal the whole body inside the aura.
        internal static void Closeup(float t, Vector3 face, Vector3 nose, Vector3 up,
            ref Vector3 focus, ref Vector3 offset, ref float bank, ref float fov)
        {
            if (t < Balance.AscentReveal || t >= Balance.AscentDive) return;
            float push = S(Balance.AscentReveal,Balance.AscentRoar+.31f,t);
            float wide = S(Balance.AscentRoar+.39f,Balance.AscentDive,t);
            Vector3 right = Vector3.Cross(up,nose);
            var view = (nose+up*.20f+right*(.14f-.09f*push)).normalized;
            focus = Vector3.Lerp(face,focus,wide);
            float distance = Mathf.Lerp(4.75f-.89f*push,offset.magnitude,wide);
            offset = Vector3.Lerp(view,offset.normalized,wide).normalized*distance;
            fov = Mathf.Lerp(39-3*push,fov,wide);
            bank *= wide;
        }

        public void GetCameraState(CameraRigController c, ref CameraState cameraState)
        {
            if (closed || !body || !cameras.ContainsKey(c)) return;
            if (c.cameraMode != null && !c.doNotOverrideCameraState) cameras[c] = cameraState;
            if (!IsCasterView(c,body)) return;
            float t = Elapsed;
            var target = point;
            if (t < Balance.AscentReveal) target.y = launchHeight;
            Frame(t,origin,body.corePosition,target,forward,out var focus,out var offset,
                out float bank,out float fov);
            if (rig && t >= Balance.AscentReveal && t < Balance.AscentDive)
                Closeup(t,rig.AscentFace,rig.AscentForward,rig.AscentUp,ref focus,ref offset,ref bank,ref fov);
            if (t >= LockTime)
                offset += offset.normalized*(Mathf.Max(0,subjectSize-3)*1.4f);
            float reach = offset.magnitude / (c.sceneCam ? Mathf.Clamp(c.sceneCam.aspect,.5f,1) : 1);
            Vector3 dir = offset.normalized;
            float room = reach;
            if (Physics.SphereCast(focus,.22f,dir,out var hit,reach,LayerIndex.world.mask,
                QueryTriggerInteraction.Ignore)) room = Mathf.Max(.15f,hit.distance-.06f);
            if (t < Balance.AscentReveal)
            {
                // Retract immediately on cover, ease out when the obstruction
                // clears. Each split-screen view has independent clearance.
                float fraction = room/reach;
                if (clearance.TryGetValue(c,out var last))
                    fraction = Mathf.Min(fraction,last+Time.deltaTime*1.85f);
                clearance[c] = fraction;
                room = reach*fraction;
            }
            cameraState.position = focus+dir*room;
            cameraState.rotation = Quaternion.LookRotation(-dir)*Quaternion.Euler(0,0,bank);
            cameraState.fov = Mathf.Min(90,fov+34*(1-room/reach));
        }

        public bool IsUserLookAllowed(CameraRigController c) => closed || !IsCasterView(c,body);
        public bool IsUserControlAllowed(CameraRigController c) => closed || !IsCasterView(c,body);
        public bool IsHudAllowed(CameraRigController c) => closed || !IsCasterView(c,body);

        private void OnGUI()
        {
            if (closed || Event.current.type != EventType.Repaint || Time.timeScale <= 0) return;
            float t = Elapsed;
            float bars = S(0,.15f,t)*(1-S(Balance.AscentLength-.27f,Balance.AscentLength,t));
            float glow = S(Balance.AscentBlast-.02f,Balance.AscentBlast+.04f,t)
                *(1-S(Balance.AscentBlast+.04f,Balance.AscentBlast+.24f,t));
            var prior = GUI.color;
            foreach (var pair in cameras)
            {
                var c = pair.Key;
                if (!IsCasterView(c,body) || !c.IsOverrideCam(this) || !c.sceneCam) continue;
                var rect = c.sceneCam.pixelRect;
                float y = Screen.height-rect.yMax, h = rect.height*.071f*bars;
                GUI.color = new Color(.01f,.02f,.025f,.96f);
                GUI.DrawTexture(new Rect(rect.x,y,rect.width,h),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(rect.x,y+rect.height-h,rect.width,h),Texture2D.whiteTexture);
                if (!struck || glow <= 0) continue;
                GUI.color = new Color(1,.91f,.57f,.26f*glow);
                GUI.DrawTexture(new Rect(rect.x,y+h,rect.width,rect.height-2*h),Texture2D.whiteTexture);
            }
            GUI.color = prior;
        }
    }
}
