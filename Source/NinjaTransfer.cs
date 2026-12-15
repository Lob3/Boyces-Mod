using UnityEngine;
using UnityEngine.Rendering;

namespace SkyTrio
{
    // Timing shared by the physical back piece and the water that envelops it.
    // The four original tips point along the diagonals of the spine plane.
    internal static class StarLift
    {
        internal const float Grip=.28f, Release=1.15f, Radius=.833f;
        internal static float Ease(float age,float a,float b) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
        internal static float Turn(float age) => Ease(age,.31f,.59f);
        internal static float Water(float age) => Ease(age,.52f,.69f);
        internal static float Size(float age) => Mathf.Lerp(Radius,3.3f,Ease(age,.46f,.99f));
        internal static float Solid(float age) => Size(age)/Radius*(1-Ease(age,.61f,.76f));
        internal static float Regrow(float sinceRelease) => Ease(sinceRelease,.045f,.325f);
        internal static float HandWeight(float travel,bool super) =>
            1-Ease(travel,0,super ? 14f : 5f);

        // Integrate a short acceleration into steady spin. A second linear
        // phase prevents an angle jump when a charged star leaves the hand.
        internal static float Spin(float age)
        {
            float t=Mathf.Max(0,age-.54f);
            return t<.26f ? 6f*t*t/.26f : 12f*(t-.13f);
        }

        internal static Vector3 Right(Vector3 aim) =>
            Vector3.Cross(Mathf.Abs(aim.y)>.997f ? Vector3.forward : Vector3.up,aim).normalized;

        internal static Vector3 Center(float age,Vector3 grip,Vector3 raised,Vector3 forward)
        {
            // Clear the head on the way up, then settle onto the raised palm.
            float t=Ease(age,.31f,.65f);
            var center=Vector3.Lerp(grip,raised,t)-forward*(1.42f*t*(1-t));
            // Keep the hub in the fingers until the arm clears the shoulder.
            center.y=Mathf.Lerp(grip.y,raised.y,Ease(age,.39f,.65f));
            return center;
        }
    }

    // Capture the real, posed skinned surface once at contact. The matrix
    // stores that frame in spine-local space so the same mesh and material
    // follow the wrist, then regrow on the moving back after release.
    internal sealed class NinjaTransfer
    {
        private Mesh skin;
        private SkinnedMeshRenderer source;
        private DrakeRig rig;
        private Matrix4x4 local;
        private Vector3 handToCenter;
        private float released=-1;

        private void Grab(DrakeRig actor)
        {
            Restore();
            var part=actor.NinjaStarMesh;
            if (!part || !part.gameObject.activeInHierarchy || part.forceRenderingOff ||
                !part.sharedMaterial || !part.sharedMesh) return;
            if (!skin) skin=new Mesh { name="Ash water star" };
            part.BakeMesh(skin);
            var center=actor.NinjaStarCenter;
            var rot=actor.NinjaStarRotation;
            local=Matrix4x4.TRS(center,rot,Vector3.one).inverse*part.transform.localToWorldMatrix;
            handToCenter=Quaternion.Inverse(rot)*(center-actor.NinjaHand);
            source=part;
            rig=actor;
            source.forceRenderingOff=true;
        }

        private void Render(Vector3 center,Quaternion rotation,float scale)
        {
            if (scale<.001f || !source || !skin || !source.sharedMaterial) return;
            var world=Matrix4x4.TRS(center,rotation,Vector3.one*scale)*local;
            Graphics.DrawMesh(skin,world,source.sharedMaterial,source.gameObject.layer,null,0,null,
                ShadowCastingMode.On,true);
        }

        internal Vector3 Lift(DrakeRig actor,float age,Vector3 aim,Vector3 raised)
        {
            if (!actor || age<StarLift.Grip) return raised;
            if (rig!=actor || released>=0) Grab(actor);
            if (!source || !source.gameObject.activeInHierarchy) return raised;
            float scale=StarLift.Solid(age);
            if (scale<=0) return raised;
            var forward=Vector3.Cross(StarLift.Right(aim),Vector3.up).normalized;
            var flat=Quaternion.LookRotation(-Vector3.up,forward);
            var turn=Quaternion.Slerp(actor.NinjaStarRotation,flat,StarLift.Turn(age));
            var grip=actor.NinjaHand+turn*handToCenter;
            var center=StarLift.Center(age,grip,raised,forward);
            var spin=Quaternion.AngleAxis(StarLift.Spin(age)*Mathf.Rad2Deg,Vector3.forward);
            Render(center,turn*spin,scale);
            return center;
        }

        internal void Release(float time)
        {
            if (source) released=time;
        }

        internal void Recover(float time)
        {
            if (released<0) return;
            float scale=StarLift.Regrow(time-released);
            if (scale>=1 || !rig || !source || !source.gameObject.activeInHierarchy)
            {
                Restore();
                return;
            }
            Render(rig.NinjaStarCenter,rig.NinjaStarRotation,scale);
        }

        internal void Restore()
        {
            if (source) source.forceRenderingOff=false;
            source=null;
            rig=null;
            released=-1;
        }

        internal void Dispose()
        {
            Restore();
            if (skin) Object.Destroy(skin);
        }
    }
}
