using UnityEngine;
using MelonLoader;

namespace T72B1985Mod
{
    // The supplied file has rigid bone parents, but no animation clips or constraints.
    internal sealed class UpperMotion
    {
        readonly ExteriorRig.Node yawJoint, pitchJoint, light, link, whip, tip;
        readonly Vector3 attach = new Vector3(.222f, 1.5258f, 1.4396f);
        readonly Vector3 pivotToTip;
        Vector3 previous, previousVelocity, angle, angularRate;
        bool lastValid, velocityValid, reported;
        public float RingDrift { get; private set; }
        public float LightError { get; private set; }
        public float Swing => angle.magnitude;

        public UpperMotion(ExteriorRig rig)
        {
            yawJoint = rig["bone_turret"];
            pitchJoint = rig["bone_gun"];
            light = rig["bone_gun_roller_02"];
            link = rig["bone_gun_roller_01"];
            whip = rig["antenna_01"];
            tip = rig["bone_phx_antenna_01"];
            pivotToTip = tip.pivot - whip.pivot;
        }

        public void Step(float yaw, Vector3 forward, float dt)
        {
            PoseWeapon(yaw, forward);
            UpdateWhip(dt);
        }

        public void PoseWeapon(float yaw, Vector3 forward)
        {
            // Y of this rest frame is the normal of the inclined circular seam.
            yawJoint.Pose(Quaternion.AngleAxis(yaw, Vector3.up));
            // The imported roof ring is inclined. Read the direction in the
            // traversed frame, otherwise we add that inclination to every shot.
            Vector3 ray = yawJoint.joint.InverseTransformDirection(forward);
            float pitch = Mathf.Atan2(-ray.y, ray.z) * Mathf.Rad2Deg;
            pitchJoint.Pitch(pitch);
            light.Pitch(pitch);
            // roll_01 bridges the moving end of roll_02 to a second moving anchor.
            Quaternion rotation = Quaternion.AngleAxis(pitch, Vector3.right);
            Vector3 near = light.pivot + rotation * (link.pivot - light.pivot);
            Vector3 far = pitchJoint.pivot + rotation * (attach - pitchJoint.pivot);
            Vector3 old = attach - link.pivot;
            Vector3 current = far - near;
            float relative = Mathf.Atan2(current.z, current.y) - Mathf.Atan2(old.z, old.y);
            link.Pitch(relative * Mathf.Rad2Deg - pitch);
            RingDrift = Vector3.Distance(yawJoint.joint.localRotation * Vector3.up, yawJoint.rest * Vector3.up);
            LightError = Vector3.Angle(light.joint.forward, pitchJoint.joint.forward);
        }

        void UpdateWhip(float dt)
        {
            // Measure the unbent tip carried by the parent. Its acceleration includes
            // body pitch, turning and traversing. A damped response drives the mast.
            var p = tip.joint.position;
            if (dt <= 0f || dt > .16f || !lastValid || (p - previous).sqrMagnitude > 9f)
            {
                previous = p;
                lastValid = true;
                velocityValid = false;
                return;
            }

            Vector3 v = (p - previous) / dt;
            previous = p;
            if (!velocityValid)
            {
                previousVelocity = v;
                velocityValid = true;
                return;
            }

            float blend = 1f - Mathf.Exp(-12f * dt);
            Vector3 smooth = Vector3.Lerp(previousVelocity, v, blend);
            Vector3 a = (smooth - previousVelocity) / dt;
            previousVelocity = smooth;
            Quaternion frame = whip.joint.parent.rotation * whip.rest;
            Vector3 local = Quaternion.Inverse(frame) * a;
            Vector3 target = Vector3.ClampMagnitude(new Vector3(-local.z, 0, local.x) * (.21f * pivotToTip.magnitude), 10f);
            int ticks = Mathf.CeilToInt(100f * dt);
            float h = dt / ticks;
            for (int i = 0; i < ticks; ++i)
            {
                angularRate += ((target - angle) * 76f - 6.5f * angularRate) * h;
                angle = Vector3.ClampMagnitude(angle + angularRate * h, 13f);
            }

            whip.Pose(Quaternion.Euler(angle));
            if (!reported && Swing > .65f)
            {
                reported = true;
                MelonLogger.Msg("[T72B1985] antenna swing confirmed deg=" + Swing.ToString("F2"));
            }
        }
    }
}
