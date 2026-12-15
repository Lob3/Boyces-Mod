using UnityEngine;

namespace SkyTrio
{
    public sealed partial class DrakeRig
    {
        // RoR2's CharacterNetworkTransform moves a remote body on physics
        // ticks without simulating its motor. Sample the body, never a bone
        // or the animated model root. A camera cut cannot change this speed.
        private Vector3 lastRoot, previousStep, olderStep, remoteVelocity;
        private double lastSample;
        private bool sampled;

        private void OnDisable() => sampled = false;

        private void FixedUpdate()
        {
            if (!body || body.hasEffectiveAuthority)
            {
                sampled = false;
                return;
            }

            var position = body.transform.position;
            double now = Time.fixedTimeAsDouble;
            float dt = (float)(now-lastSample);
            var delta = position-lastRoot;
            lastRoot = position;
            lastSample = now;
            // Discard spawn, warps and gaps in simulation. Normal dashes
            // still have their dedicated cast poses during large corrections.
            float limit = Mathf.Max(4f, 110f*dt);
            if (!sampled || dt<=0 || dt>.2f || !(delta.sqrMagnitude <= limit*limit))
            {
                sampled = true;
                remoteVelocity = previousStep = olderStep = Vector3.zero;
                return;
            }

            // Average three simulated steps, then hold that result across
            // render frames. Preserve signed world motion through aim turns.
            Vector3 step = delta/dt;
            remoteVelocity = (step+previousStep+olderStep)/3f;
            olderStep = previousStep;
            previousStep = step;
        }

        private Vector3 PoseVelocity()
        {
            if (!body) return Vector3.zero;
            if (!body.hasEffectiveAuthority) return sampled ? remoteVelocity : Vector3.zero;
            return body.characterMotor ? body.characterMotor.velocity : Vector3.zero;
        }
    }
}
