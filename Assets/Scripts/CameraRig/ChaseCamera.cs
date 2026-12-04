using UnityEngine;
using StreetLegends.Core;

namespace StreetLegends.CameraRig
{
    public enum CameraMode
    {
        Chase,      // third person, spring arm behind the car
        Hood,       // bonnet
        FirstPerson // driver seat
    }

    /// <summary>
    /// Third person spring arm camera with two extra seats (hood / cockpit).
    /// Speed raises the FOV, collisions shake the rig, and the rig follows the car's
    /// velocity direction so the frame leads into the turn instead of trailing it.
    /// </summary>
    public sealed class ChaseCamera : MonoBehaviour
    {
        [Header("Rig")]
        [SerializeField] private float chaseDistance = 7.2f;
        [SerializeField] private float chaseHeight = 2.6f;
        [SerializeField] private float lookHeight = 1.1f;
        [SerializeField] private float positionLag = 7.5f;
        [SerializeField] private float rotationLag = 9f;

        [Header("Feel")]
        [SerializeField] private float baseFov = 68f;
        [SerializeField] private float maxFov = 92f;
        [SerializeField] private float shakeDecay = 3.5f;

        public CameraMode Mode { get; private set; } = CameraMode.Chase;

        private Transform _target;
        private Camera _camera;
        private Vehicle.VehicleController _vehicle;
        private float _shake;
        private Vector3 _velocityDrift;

        public void SetTarget(Transform target)
        {
            if (_vehicle != null) _vehicle.Impact -= OnImpact;

            _target = target;
            _vehicle = target != null ? target.GetComponent<Vehicle.VehicleController>() : null;
            if (_vehicle != null && isActiveAndEnabled) _vehicle.Impact += OnImpact;
            _camera = GetComponentInChildren<Camera>();
            if (_camera == null)
            {
                var go = new GameObject("FollowCamera");
                go.transform.SetParent(transform, false);
                _camera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            // Camera.main is tag-driven; WeatherSystem (rain follow) depends on it.
            _camera.gameObject.tag = "MainCamera";
            _camera.nearClipPlane = 0.12f;
            _camera.farClipPlane = 700f;
            _camera.fieldOfView = baseFov;
            ApplyMode();
        }

        private void Start()
        {
            if (_target == null)
            {
                var player = FindObjectOfType<Vehicle.VehicleController>();
                if (player != null) SetTarget(player.transform);
            }
        }

        private void LateUpdate()
        {
            if (_target == null || _camera == null) return;

            float dt = Time.deltaTime;
            var bootstrap = Core.GameBootstrap.Instance;
            bool driving = bootstrap == null || bootstrap.Game == null || bootstrap.Game.IsDriving;

            Vector3 desiredPos;
            Quaternion desiredRot;

            switch (Mode)
            {
                case CameraMode.Hood:
                    desiredPos = _target.TransformPoint(new Vector3(0f, 1.15f, 0.55f));
                    desiredRot = _target.rotation * Quaternion.Euler(4f, 0f, 0f);
                    break;
                case CameraMode.FirstPerson:
                    desiredPos = _target.TransformPoint(new Vector3(-0.35f, 1.05f, -0.15f));
                    desiredRot = _target.rotation * Quaternion.Euler(2f, -6f, 0f);
                    break;
                default:
                    // Lead the camera slightly with velocity so drifts stay in frame.
                    Vector3 lead = Vector3.ProjectOnPlane(_velocityDrift, Vector3.up) * 0.12f;
                    desiredPos = _target.TransformPoint(new Vector3(0f, chaseHeight, -chaseDistance)) + lead;
                    desiredRot = Quaternion.LookRotation(
                        (_target.TransformPoint(new Vector3(0f, lookHeight, 1.5f)) - desiredPos).normalized,
                        Vector3.up);
                    break;
            }

            if (!driving && Mode == CameraMode.Chase)
            {
                // Orbit slowly while the menu / garage is open.
                float orbit = Time.unscaledTime * 0.18f;
                desiredPos = _target.TransformPoint(new Vector3(Mathf.Sin(orbit) * 6.5f, 2.9f, Mathf.Cos(orbit) * 6.5f));
                desiredRot = Quaternion.LookRotation((_target.position + Vector3.up - desiredPos).normalized, Vector3.up);
            }

            if (Mode == CameraMode.Chase)
            {
                transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _velocityDrift,
                    1f / Mathf.Max(0.1f, positionLag));
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot,
                    1f - Mathf.Exp(-rotationLag * dt));
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-24f * dt));
                transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, 1f - Mathf.Exp(-20f * dt));
            }

            // Speed based FOV + impact shake
            float targetFov = Mathf.Lerp(baseFov, maxFov,
                _vehicle != null && _vehicle.Data != null
                    ? Mathf.Clamp01(_vehicle.SpeedKmh / _vehicle.Data.topSpeedKmh)
                    : 0f);

            if (_shake > 0.001f)
            {
                transform.position += (Vector3)Random.insideUnitCircle * _shake * 0.35f;
                targetFov += _shake * 2.5f;
                _shake = Mathf.Lerp(_shake, 0f, dt * shakeDecay);
            }

            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, dt * 4f);
        }

        private void OnEnable()
        {
            // React to impacts raised by the car without a hard reference to the factory.
            if (_vehicle != null && _target != null) _vehicle.Impact += OnImpact;
        }

        private void OnDisable()
        {
            if (_vehicle != null) _vehicle.Impact -= OnImpact;
        }

        private void OnImpact(float force)
        {
            if (SaveSystem.Data.cameraShake)
                _shake = Mathf.Clamp(force * 0.08f, 0.15f, 1.2f);
        }

        public void CycleMode()
        {
            Mode = (CameraMode)(((int)Mode + 1) % 3);
            ApplyMode();
        }

        public void SetMode(CameraMode mode)
        {
            Mode = mode;
            ApplyMode();
        }

        private void ApplyMode()
        {
            // First person hides the car body so the player does not see their own seat.
            if (_target == null) return;
            bool hideBody = Mode == CameraMode.FirstPerson;
            foreach (var renderer in _target.GetComponentsInChildren<MeshRenderer>())
            {
                bool isWheel = renderer.transform.parent != null &&
                               renderer.transform.parent.GetComponent<Vehicle.WheelVisual>() != null;
                renderer.enabled = !(hideBody && !isWheel);
            }
        }
    }
}
