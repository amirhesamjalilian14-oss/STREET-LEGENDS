using System;
using UnityEngine;
using StreetLegends.Core;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Arcade-simulation hybrid vehicle physics built on WheelColliders.
    ///
    /// Responsibilities:
    ///  - throttle / brake / steering torque mapping
    ///  - automatic gearbox with RPM based shifting
    ///  - drift: handbrake loosens rear grip, lateral force is scored
    ///  - nitro force multiplier
    ///  - collision response (impact events, speed loss, nitro vent)
    ///  - self righting when flipped
    ///
    /// The component never talks to the UI directly: it exposes read only telemetry and
    /// raises events, which <c>UI.HUDView</c> and the police/mission systems subscribe to.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleController : MonoBehaviour
    {
        [Header("Wheels (assigned by VehicleFactory)")]
        public WheelCollider WheelFL;
        public WheelCollider WheelFR;
        public WheelCollider WheelRL;
        public WheelCollider WheelRR;

        [Header("Runtime")]
        public VehicleData Data;
        public IVehicleInput Input;
        public NitroSystem Nitro;

        [Header("Feel")]
        [SerializeField] private float downforce = 55f;
        [SerializeField] private float antiRollFront = 4200f;
        [SerializeField] private float antiRollRear = 3800f;
        [SerializeField] private float maxImpactSpeedLoss = 18f;
        [SerializeField] private float flipRightingForce = 6f;

        // Telemetry (read by HUD, missions, police heat)
        public float SpeedKmh { get; private set; }
        public float NormalizedSpeed { get; private set; }
        public float Rpm { get; private set; }
        public int Gear { get; private set; } = 1;
        public float ThrottleInput { get; private set; }
        public float BrakeInput { get; private set; }
        public float SteerInput { get; private set; }
        public float DriftAngle { get; private set; }
        public bool IsDrifting { get; private set; }
        public float DistanceTravelled { get; private set; }
        public float LastImpactForce { get; private set; }

        /// <summary>accumulated drift score of the current drift streak</summary>
        public float CurrentDriftScore { get; private set; }
        public float TotalDriftScore { get; private set; }

        public event Action<float> Impact;          // impact impulse (0..n)
        public event Action<int> GearChanged;       // new gear
        public event Action<float> DriftEnded;      // score banked
        public event Action<VehicleController> Flipped;

        private Rigidbody _rb;
        private Vector3 _lastPosition;
        private float _shiftLock;
        private bool _wasDrifting;

        public Rigidbody Body => _rb;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useAutoMass = false;
            if (Data != null) _rb.mass = Data.mass;
            _rb.centerOfMass = new Vector3(0f, -0.35f, 0.15f); // lower CG = stable cornering
            _lastPosition = transform.position;
        }

        private void Update()
        {
            SpeedKmh = _rb.velocity.magnitude * 3.6f;
            NormalizedSpeed = Data != null && Data.TopSpeedMps > 0f
                ? Mathf.Clamp01(_rb.velocity.magnitude / Data.TopSpeedMps)
                : 0f;

            if (Data != null) UpdateDriftTelemetry();

            if (Mathf.Abs(SpeedKmh) < 1f && ThrottleInput < 0.01f)
            {
                DistanceTravelled += Vector3.Distance(transform.position, _lastPosition);
            }
            _lastPosition = transform.position;
        }

        private void FixedUpdate()
        {
            if (Data == null || Input == null) return;

            ThrottleInput = Input.Throttle;
            BrakeInput = Input.Brake;
            SteerInput = Input.Steering;

            _shiftLock = Mathf.Max(0f, _shiftLock - Time.fixedDeltaTime);

            ApplySteering();
            ApplyDrive();
            ApplyBrakes();
            ApplyAntiRoll();
            ApplyDownforce();
            UpdateGearbox();
            CheckFlipped();
        }

        private void ApplySteering()
        {
            // Steering authority shrinks with speed so the car stays controllable at 250 km/h.
            float speedFactor = Mathf.Lerp(1f, Data.steerAtTopSpeed, NormalizedSpeed);
            float angle = Data.maxSteerAngle * speedFactor * SteerInput;
            WheelFL.steerAngle = angle;
            WheelFR.steerAngle = angle;
        }

        private void ApplyDrive()
        {
            bool boosting = Nitro != null && Nitro.IsActive;
            float boost = Nitro != null ? Nitro.BoostMultiplier : 1f;

            // Engine torque curve: soft off idle, tapering past the power band.
            float rpmCurve = Mathf.Clamp01(Mathf.InverseLerp(Data.idleRpm, Data.shiftUpRpm, Rpm));
            float torqueCurve = Mathf.Lerp(0.55f, 1f, rpmCurve);

            float topSpeedLimit = Data.TopSpeedMps * (boosting ? Data.nitroBoostMultiplier : 1f);
            float speedGovernor = Mathf.Clamp01(1f - (_rb.velocity.magnitude / Mathf.Max(1f, topSpeedLimit)));

            float baseTorque = Data.EffectiveHorsepower * 0.75f; // hp -> Nm at the wheels (arcade scaling)
            float motorTorque = ThrottleInput * baseTorque * torqueCurve * boost * speedGovernor *
                                (Gear <= 1 ? 1.15f : 1f);

            // Motor torque goes to the rear axle (RWD layout).
            WheelRL.motorTorque = motorTorque;
            WheelRR.motorTorque = motorTorque;

            // Coasting engine braking keeps the car from feeling floaty.
            if (ThrottleInput < 0.01f)
            {
                float engineBrake = Data.EffectiveHorsepower * 0.04f;
                WheelRL.motorTorque = -Mathf.Sign(WheelRL.rpm) * engineBrake;
                WheelRR.motorTorque = -Mathf.Sign(WheelRR.rpm) * engineBrake;
            }
        }

        private void ApplyBrakes()
        {
            float brake = BrakeInput * Data.brakeTorque;
            WheelFL.brakeTorque = brake;
            WheelFR.brakeTorque = brake;

            float rearBrake = brake;
            if (Input.HandbrakePressed && SpeedKmh > 8f)
            {
                rearBrake = Data.brakeTorque * Data.handbrakeStrength;
                // Locking the rear axle is what initiates a drift.
                WheelRL.motorTorque = 0f;
                WheelRR.motorTorque = 0f;
            }

            WheelRL.brakeTorque = rearBrake;
            WheelRR.brakeTorque = rearBrake;
        }

        private void ApplyAntiRoll()
        {
            AntiRoll(WheelFL, WheelFR, antiRollFront);
            AntiRoll(WheelRL, WheelRR, antiRollRear);
        }

        private void AntiRoll(WheelCollider left, WheelCollider right, float stiffness)
        {
            if (left == null || right == null) return;

            left.GetGroundHit(out WheelHit hl);
            right.GetGroundHit(out WheelHit hr);

            float travelL = 1f;
            float travelR = 1f;
            if (hl.collider != null) travelL = (-left.transform.InverseTransformPoint(hl.point).y - left.suspensionDistance) /
                                               (2f * left.suspensionDistance) + 0.5f;
            if (hr.collider != null) travelR = (-right.transform.InverseTransformPoint(hr.point).y - right.suspensionDistance) /
                                               (2f * right.suspensionDistance) + 0.5f;

            float force = (travelL - travelR) * stiffness;
            if (hl.collider != null) left.AddForce(left.transform.up * -force);
            if (hr.collider != null) right.AddForce(right.transform.up * force);
        }

        private void ApplyDownforce()
        {
            _rb.AddForce(-transform.up * downforce * _rb.velocity.magnitude, ForceMode.Force);
        }

        private void UpdateGearbox()
        {
            // Simulated RPM from the driven wheels.
            float wheelRpm = Mathf.Abs(WheelRL.rpm);
            float ratio = Data.gearRatios[Mathf.Clamp(Gear - 1, 0, Data.gearRatios.Length - 1)];
            float simulated = Mathf.Clamp(wheelRpm * ratio * Data.finalDrive * 0.12f,
                                          Data.idleRpm, Data.redlineRpm + 400f);
            Rpm = Mathf.Lerp(Rpm, Mathf.Max(simulated, Data.idleRpm), Time.fixedDeltaTime * 8f);

            if (_shiftLock > 0f) return;

            if (Rpm > Data.shiftUpRpm && Gear < Data.gearCount && ThrottleInput > 0.15f)
            {
                Gear++;
                _shiftLock = 0.25f;
                GearChanged?.Invoke(Gear);
            }
            else if (Rpm < Data.shiftDownRpm && Gear > 1)
            {
                Gear--;
                _shiftLock = 0.2f;
                GearChanged?.Invoke(Gear);
            }
        }

        private void UpdateDriftTelemetry()
        {
            Vector3 velocity = _rb.velocity;
            if (velocity.magnitude < 3f)
            {
                DriftAngle = 0f;
                EndDriftIfNeeded();
                return;
            }

            float angle = Vector3.Angle(transform.forward, velocity);
            DriftAngle = angle;
            bool drifting = angle > Data.driftAngleThreshold &&
                            SpeedKmh > 35f &&
                            (Input == null || Input.HandbrakePressed || Mathf.Abs(SteerInput) > 0.4f);

            IsDrifting = drifting;
            if (drifting)
            {
                CurrentDriftScore += angle * Time.deltaTime * Data.driftScoreMultiplier *
                                     Mathf.Clamp01(SpeedKmh / 120f) * 12f;
                _wasDrifting = true;
            }
            else
            {
                EndDriftIfNeeded();
            }
        }

        private void EndDriftIfNeeded()
        {
            if (!_wasDrifting) return;
            _wasDrifting = false;

            if (CurrentDriftScore >= 1f)
            {
                TotalDriftScore += CurrentDriftScore;
                SaveSystem.Data.totalDriftScore += Mathf.FloorToInt(CurrentDriftScore);
                DriftEnded?.Invoke(CurrentDriftScore);
            }
            CurrentDriftScore = 0f;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!gameObject.activeInHierarchy) return;

            float impact = collision.relativeVelocity.magnitude;
            if (impact < 3f) return;

            LastImpactForce = impact;

            // Bleed speed proportionally to the impact, capped so hits stay arcade-fair.
            Vector3 velocity = _rb.velocity;
            float loss = Mathf.Min(impact * 0.45f, maxImpactSpeedLoss);
            _rb.velocity = velocity * Mathf.Clamp01(1f - loss / Mathf.Max(1f, velocity.magnitude));

            if (Nitro != null) Nitro.Vent(impact * 0.02f);
            EndDriftIfNeeded();

            Impact?.Invoke(impact);
        }

        private void CheckFlipped()
        {
            if (Vector3.Dot(transform.up, Vector3.up) > 0.15f || SpeedKmh > 15f) return;

            // Rolled over while slow: right the car instead of leaving the player stuck.
            _rb.AddTorque(transform.right * flipRightingForce * 60f, ForceMode.Acceleration);
            if (Vector3.Angle(transform.up, Vector3.up) > 120f)
            {
                transform.rotation = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized, Vector3.up);
                _rb.velocity = Vector3.zero;
                Flipped?.Invoke(this);
            }
        }

        /// <summary>Teleports the car (used by checkpoints and restart).</summary>
        public void PlaceAt(Vector3 position, Quaternion rotation)
        {
            _rb.velocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position + Vector3.up * 0.6f, rotation);
            WheelRL.motorTorque = 0f;
            WheelRR.motorTorque = 0f;
            Gear = 1;
            GearChanged?.Invoke(1);
        }

        /// <summary>Applies a scripted boost (mission reward / traffic collision nudge).</summary>
        public void ApplyImpulse(Vector3 impulse) => _rb.AddForce(impulse, ForceMode.Impulse);
    }
}
