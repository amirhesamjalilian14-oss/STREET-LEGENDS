using UnityEngine;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Cosmetic wheel transform driver: steers the front wheels, spins all four from the
    /// wheel collider state and hides the collider when a wheel is fully suspended.
    /// </summary>
    public sealed class WheelVisual : MonoBehaviour
    {
        [System.NonSerialized] public WheelCollider Collider;
        [System.NonSerialized] public bool Steer;
        [System.NonSerialized] public bool Motor;

        private Transform _visual;

        public void Bind(WheelCollider collider, Transform visual, bool steer, bool motor)
        {
            Collider = collider;
            _visual = visual;
            Steer = steer;
            Motor = motor;
        }

        private void LateUpdate()
        {
            if (Collider == null || _visual == null) return;

            // GetWorldPose already includes steering angle, suspension travel and the
            // rolling rotation from physics - applying anything else on top of it would
            // cancel the wheel spin, so the pose is used as-is.
            Collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
            _visual.SetPositionAndRotation(pos, rot);
        }
    }
}
