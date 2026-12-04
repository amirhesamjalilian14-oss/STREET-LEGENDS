using UnityEngine;
using UnityEngine.EventSystems;
using StreetLegends.Vehicle;

namespace StreetLegends.UI
{
    /// <summary>
    /// On-screen driving controls: steering pads (left), throttle / brake pedals (right),
    /// nitro, handbrake, camera switch and pause.
    ///
    /// Controls are drawn by <see cref="HUDView"/> and wired here, so the visual layout and
    /// the input mapping stay in separate files. Every press writes
    /// <see cref="VehicleInputState"/>, which the vehicle reads in FixedUpdate.
    /// </summary>
    public sealed class TouchControls : MonoBehaviour
    {
        public TouchButton SteerLeft;
        public TouchButton SteerRight;
        public TouchButton Throttle;
        public TouchButton Brake;
        public TouchButton Nitro;
        public TouchButton Handbrake;
        public TouchButton CameraButton;
        public TouchButton PauseButton;

        /// <summary>0 = fully left, 1 = centred, 2 = fully right (for the HUD slider).</summary>
        public float SteeringVisual { get; private set; } = 1f;

        private float _steerSmoothing = 1f;

        private void Update()
        {
            float target = 0f;
            if (SteerLeft != null && SteerLeft.Held) target -= 1f;
            if (SteerRight != null && SteerRight.Held) target += 1f;

            // Smooth the digital pads so steering is not a binary switch.
            _steerSmoothing = Mathf.MoveTowards(_steerSmoothing, target, Time.deltaTime * 3.2f);
            if (Mathf.Abs(_steerSmoothing) < 0.02f) _steerSmoothing = 0f;

            VehicleInputState.Steering = _steerSmoothing;
            VehicleInputState.Throttle = Throttle != null && Throttle.Held ? 1f : 0f;
            VehicleInputState.Brake = Brake != null && Brake.Held ? 1f : 0f;
            VehicleInputState.Nitro = Nitro != null && Nitro.Held;
            VehicleInputState.Handbrake = Handbrake != null && Handbrake.Held;

            bool anyHeld = (SteerLeft != null && SteerLeft.Held) || (SteerRight != null && SteerRight.Held) ||
                           (Throttle != null && Throttle.Held) || (Brake != null && Brake.Held) ||
                           (Nitro != null && Nitro.Held) || (Handbrake != null && Handbrake.Held);
            VehicleInputState.TouchActive = anyHeld;

            SteeringVisual = 1f + _steerSmoothing; // 0..2
        }

        private void OnDisable()
        {
            VehicleInputState.Reset();
        }
    }

    /// <summary>Screen-space button that triggers an action once (camera, pause, menu).</summary>
    public sealed class ActionButton : MonoBehaviour, IPointerClickHandler
    {
        private System.Action _action;

        public void Bind(System.Action action) => _action = action;

        public void OnPointerClick(PointerEventData eventData) => _action?.Invoke();
    }
}
