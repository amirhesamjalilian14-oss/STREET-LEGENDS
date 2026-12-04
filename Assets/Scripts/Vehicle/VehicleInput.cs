using UnityEngine;
using StreetLegends.Core;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Shared, frame coherent input state.
    /// Touch controls (UI) write to it, the vehicle reads it. This decouples the HUD
    /// from the physics so the same input can later be fed by replay or network data.
    /// </summary>
    public static class VehicleInputState
    {
        /// <summary>-1 .. 1 (left .. right)</summary>
        public static float Steering;

        /// <summary>0 .. 1</summary>
        public static float Throttle;

        /// <summary>0 .. 1</summary>
        public static float Brake;

        public static bool Nitro;
        public static bool Handbrake;

        /// <summary>True while a touch (or key) is driving the car this frame.</summary>
        public static bool TouchActive;

        public static void Reset()
        {
            Steering = 0f;
            Throttle = 0f;
            Brake = 0f;
            Nitro = false;
            Handbrake = false;
            TouchActive = false;
        }
    }

    /// <summary>Read-only view of the driver intent. Implemented by touch, AI and replay drivers.</summary>
    public interface IVehicleInput
    {
        float Steering { get; }
        float Throttle { get; }
        float Brake { get; }
        bool NitroPressed { get; }
        bool HandbrakePressed { get; }
    }

    /// <summary>
    /// Player driver: reads <see cref="VehicleInputState"/> written by the on-screen controls
    /// and adds a desktop keyboard fallback so the project can be tested in the editor.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class TouchVehicleInput : MonoBehaviour, IVehicleInput
    {
        [SerializeField] private bool enableKeyboardFallback = true;

        public float Steering { get; private set; }
        public float Throttle { get; private set; }
        public float Brake { get; private set; }
        public bool NitroPressed { get; private set; }
        public bool HandbrakePressed { get; private set; }

        private VehicleController _controller;

        private void Awake() => _controller = GetComponent<VehicleController>();

        private void Update()
        {
            if (!enableKeyboardFallback || VehicleInputState.TouchActive || !Application.isFocused)
            {
                Apply(VehicleInputState.Steering, VehicleInputState.Throttle, VehicleInputState.Brake,
                      VehicleInputState.Nitro, VehicleInputState.Handbrake);
                return;
            }

            float steer = Input.GetAxisRaw("Horizontal");
            float throttle = Mathf.Clamp01(Input.GetAxisRaw("Vertical"));
            float brake = Mathf.Clamp01(-Input.GetAxisRaw("Vertical"));

            Apply(steer, throttle, brake,
                  Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.Space),
                  Input.GetKey(KeyCode.LeftControl));
        }

        private void Apply(float steer, float throttle, float brake, bool nitro, bool handbrake)
        {
            float sensitivity = SaveSystem.Data.steeringSensitivity;
            Steering = Mathf.Clamp(steer * sensitivity, -1f, 1f);
            Throttle = Mathf.Clamp01(throttle);
            Brake = Mathf.Clamp01(brake);
            NitroPressed = nitro;
            HandbrakePressed = handbrake;
        }

        /// <summary>Used by the garage test-drive to force a scripted input.</summary>
        public void Inject(float steer, float throttle, float brake, bool nitro, bool handbrake)
        {
            Apply(steer, throttle, brake, nitro, handbrake);
        }

        public VehicleController Controller => _controller;
    }
}
