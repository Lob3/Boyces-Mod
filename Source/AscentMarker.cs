using RoR2;
using UnityEngine;

namespace SkyTrio
{
    // Preview the same crosshair choice that the utility checks on press.
    // This is viewer-local and doesn't replicate or reserve a target.
    public sealed class AscentMarker : MonoBehaviour
    {
        private CharacterBody owner, target;
        private float next;

        private void OnEnable()
        {
            owner = GetComponent<CharacterBody>();
            target = null;
            next = 0;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Time.timeScale <= 0 ||
                !owner || !owner.healthComponent || !owner.healthComponent.alive || !owner.skillLocator) return;
            var slot = owner.skillLocator.utility;
            if (!slot || !(slot.skillDef is AscentSkillDef) || slot.stock <= 0) return;
            foreach (var c in CameraRigController.readOnlyInstancesList)
            {
                if (!c || c.targetBody != owner || !c.sceneCam || !c.isActiveAndEnabled || c.hasOverride ||
                    c.isCutscene || c.doNotOverrideCameraState) continue;
                if (Time.time >= next)
                {
                    next = Time.time+.04f;
                    target = AscentSkillDef.Select(owner);
                }
                if (!target || !target.healthComponent || !target.healthComponent.alive) continue;
                var cam = c.sceneCam;
                var p = cam.WorldToScreenPoint(AscentSkillDef.Focus(target));
                if (p.z <= cam.nearClipPlane) continue;
                var rect = cam.pixelRect;
                float size = Mathf.Clamp(rect.height*.018f,10,40);
                if (p.x < rect.x+size || p.x > rect.xMax-size || p.y < rect.y+size || p.y > rect.yMax-size) continue;
                float cx = Mathf.Round(p.x), cy = Screen.height-Mathf.Round(p.y);
                var old = GUI.color;
                float stroke = Mathf.Max(2,Mathf.Round(size*.12f));
                for (int layer=0;layer<2;layer++)
                {
                    GUI.color = layer == 0 ? new Color(.02f,.08f,.06f,.84f) : new Color(1,.84f,.27f,.96f);
                    float pad = 1-layer;
                    for (int i=0;i<4;i++)
                    {
                        float x = cx+(i%2==0 ? -size : size);
                        float y = cy+(i<2 ? -size : size);
                        float len = size*.49f;
                        GUI.DrawTexture(new Rect(x-(i%2==0 ? 0 : len)-pad,y-stroke*.5f-pad,len+2*pad,stroke+2*pad),Texture2D.whiteTexture);
                        GUI.DrawTexture(new Rect(x-stroke*.5f-pad,y-(i<2 ? 0 : len)-pad,stroke+2*pad,len+2*pad),Texture2D.whiteTexture);
                    }
                }
                GUI.color = old;
            }
        }
    }
}
