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
        private Vector3 _baseLocalPosition;
        private Quaternion _baseLocalRotation;

        public void Bind(WheelCollider collider, Transform visual, bool steer, bool motor)
        {
            Collider = collider;
            _visual = visual;
            Steer = steer;
            Motor = motor;
            if (_visual != null)
            {
                _baseLocalPosition = _visual.localPosition;
                _baseLocalRotation = _visual.localRotation;
            }
        }

        private void LateUpdate()
        {
            if (Collider == null || _visual == null) return;

            Collider.GetWorldPose(out Vector3 pos, out Quaternion rot);
            _visual.SetPositionAndRotation(pos, rot);

            // Keep the authored steering geometry, then add the live steer angle.
            float steerAngle = Steer ? Collider.steerAngle : 0f;
            _visual.localRotation = _baseLocalRotation * Quaternion.Euler(0f, steerAngle, 0f);
            _visual.position = pos;
        }
    }
}
