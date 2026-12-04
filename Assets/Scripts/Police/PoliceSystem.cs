using System;
using System.Collections.Generic;
using UnityEngine;
using StreetLegends.AI;
using StreetLegends.Core;
using StreetLegends.World;

namespace StreetLegends.Police
{
    /// <summary>
    /// Pursuit system: heat rises while the player drives recklessly (speeding near police,
    /// ramming, drifting through the city) and decays when they break line of sight.
    ///
    /// Implemented for real:
    ///  - heat model with thresholds
    ///  - police units spawned from the pool, chasing the player with steering + ramming
    ///  - "busted" state when a unit stays within arrest range
    ///
    /// Not implemented (documented in DEVELOPMENT_STATUS.md):
    ///  - road blocks, spike strips, helicopter search light
    ///  - per-district wanted levels
    /// </summary>
    public sealed class PoliceSystem : MonoBehaviour
    {
        public static PoliceSystem Instance { get; private set; }

        [Header("Heat")]
        [Range(0f, 100f)] public float Heat;
        [SerializeField] private float heatDecayPerSecond = 4.5f;
        [SerializeField] private float heatFromSpeedPerSecond = 1.6f;
        [SerializeField] private float speedThresholdKmh = 140f;

        [Header("Units")]
        [SerializeField] private int maxUnits = 3;
        [SerializeField] private float spawnDistance = 60f;
        [SerializeField] private float arrestDistance = 6.5f;
        [SerializeField] private float arrestSeconds = 3.5f;

        public bool IsActive => Heat > 5f;
        public bool Busted { get; private set; }
        public float BustedProgress => _arrestTimer / arrestSeconds;
        public int UnitsInPursuit => _units.Count;

        public event Action<float> HeatChanged;
        public event Action BustedEvent;
        public event Action Escaped;

        private readonly List<PoliceUnit> _units = new List<PoliceUnit>(4);
        private Transform _player;
        private WorldBuilder _world;
        private float _arrestTimer;
        private float _spawnCooldown;
        private bool _wasActive;

        public static void Initialize(Transform root, Transform player)
        {
            if (Instance != null) return;
            var go = new GameObject("PoliceSystemRuntime");
            go.transform.SetParent(root, false);
            var system = go.AddComponent<PoliceSystem>();
            system._player = player;
            system._world = FindObjectOfType<WorldBuilder>();
        }

        private void Awake() => Instance = this;

        private void Update()
        {
            if (_player == null || GameBootstrap.Instance == null) return;
            var game = GameBootstrap.Instance.Game;
            if (game == null || !game.IsDriving) return;

            if (Busted)
            {
                // Busted overlay is shown by the UI (BustedEvent); time runs at 0.25 so the
                // world keeps moving slowly behind the panel. The UI calls ClearBusted()
                // when the player continues.
                return;
            }

            UpdateHeat(Time.deltaTime);
            UpdateUnits();

            HeatChanged?.Invoke(Heat);
        }

        private void UpdateHeat(float dt)
        {
            var player = _player.GetComponent<Vehicle.VehicleController>();
            bool speeding = player != null && player.SpeedKmh > speedThresholdKmh;

            float gain = 0f;
            if (speeding) gain += heatFromSpeedPerSecond * Mathf.Clamp01((player.SpeedKmh - speedThresholdKmh) / 80f);
            if (_units.Count > 0) gain += 2.5f;

            if (gain > 0f) Heat = Mathf.Min(100f, Heat + gain * dt);
            else Heat = Mathf.Max(0f, Heat - heatDecayPerSecond * dt);

            bool activeNow = IsActive;
            if (_wasActive && !activeNow) Escaped?.Invoke();
            _wasActive = activeNow;
        }

        private void UpdateUnits()
        {
            float dt = Time.deltaTime;
            _spawnCooldown -= dt;

            if (IsActive && _units.Count < maxUnits && _spawnCooldown <= 0f)
            {
                SpawnUnit();
                _spawnCooldown = 4f;
            }

            if (!IsActive && _units.Count > 0)
            {
                // Despawn distant, disengaged units.
                for (int i = _units.Count - 1; i >= 0; i--)
                {
                    if (Vector3.Distance(_units[i].transform.position, _player.position) > 140f)
                    {
                        Destroy(_units[i].gameObject);
                        _units.RemoveAt(i);
                    }
                }
            }

            // Arrest check
            bool inRange = false;
            foreach (var unit in _units)
            {
                if (Vector3.Distance(unit.transform.position, _player.position) < arrestDistance)
                {
                    inRange = true;
                    break;
                }
            }

            _arrestTimer = inRange ? _arrestTimer + dt : Mathf.Max(0f, _arrestTimer - dt * 2f);
            if (_arrestTimer >= arrestSeconds) TriggerBusted();
        }

        private void SpawnUnit()
        {
            if (_world == null || _player == null) return;

            // Spawn behind the player on the road so the chase reads naturally.
            Vector3 tangent;
            Vector3 roadPoint = _world.ClosestRoadPoint(_player.position - _player.forward * spawnDistance, out tangent);
            Vector3 side = Vector3.Cross(Vector3.up, tangent).normalized;
            Vector3 spawnPos = roadPoint + side * (UnityEngine.Random.value > 0.5f ? 3.6f : -3.6f);

            var unitObject = AICarBuilder.Build($"PoliceUnit_{_units.Count:D2}", AICarBuilder.Police(), transform);
            unitObject.transform.SetPositionAndRotation(spawnPos + Vector3.up * 0.55f,
                Quaternion.LookRotation(_player.position - spawnPos));

            var unit = unitObject.AddComponent<PoliceUnit>();
            unit.Configure(_player, this, _world);
            _units.Add(unit);
        }

        /// <summary>Called by a police unit when it rams the player.</summary>
        public void ReportCollision(float force)
        {
            Heat = Mathf.Min(100f, Heat + Mathf.Clamp(force, 0f, 12f) * 0.9f);
        }

        public void ReportRecklessness(float amount) =>
            Heat = Mathf.Min(100f, Heat + amount);

        private void TriggerBusted()
        {
            if (Busted) return;
            Busted = true;
            Time.timeScale = 0.25f;
            BustedEvent?.Invoke();
        }

        private void UpdateBusted()
        {
            // Wait for the UI to handle the state, then resume normal time.
            if (BustedProgress < 1f) return;
        }

        public void ClearBusted()
        {
            Busted = false;
            _arrestTimer = 0f;
            Time.timeScale = 1f;
        }

        /// <summary>Called from the results screen / debug menu.</summary>
        public void ClearAll()
        {
            ClearBusted();
            Heat = 0f;
            foreach (var unit in _units) if (unit != null) Destroy(unit.gameObject);
            _units.Clear();
            HeatChanged?.Invoke(0f);
        }

        public void ReduceHeat(float amount)
        {
            Heat = Mathf.Max(0f, Heat - amount);
            HeatChanged?.Invoke(Heat);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }

    /// <summary>
    /// One pursuing unit. Steering is a proportional chase controller with a simple
    /// "cut the corner" target, speed is limited by distance so it does not orbit forever.
    /// The road graph is injected once via <see cref="Configure"/> - never scene-scanned
    /// per frame.
    /// </summary>
    public sealed class PoliceUnit : MonoBehaviour
    {
        [SerializeField] private float maxSpeed = 34f;
        [SerializeField] private float ramSpeed = 16f;

        private Transform _player;
        private PoliceSystem _system;
        private WorldBuilder _world;
        private Vector3 _velocity;

        public void Configure(Transform player, PoliceSystem system, WorldBuilder world)
        {
            _player = player;
            _system = system;
            _world = world;
        }

        private void Update()
        {
            if (_player == null) return;

            float dt = Time.deltaTime;
            Vector3 toPlayer = _player.position - transform.position;
            float distance = toPlayer.magnitude;

            // Aim slightly ahead of the player so the unit intercepts instead of tailing.
            var playerBody = _player.GetComponent<Rigidbody>();
            Vector3 lead = playerBody != null ? playerBody.velocity * Mathf.Clamp01(distance / 25f) * 0.8f : Vector3.zero;
            Vector3 target = _player.position + lead;

            Vector3 desiredDir = (target - transform.position).normalized;
            desiredDir.y = 0f;
            if (desiredDir.sqrMagnitude < 0.001f) desiredDir = transform.forward;

            // Blend the chase direction with the road tangent so units stay on the tarmac.
            if (_world != null)
            {
                Vector3 tangent;
                _world.ClosestRoadPoint(transform.position, out tangent);
                desiredDir = Vector3.Slerp(desiredDir, tangent, 0.35f).normalized;
            }

            float targetSpeed = distance > 18f ? maxSpeed : Mathf.Lerp(ramSpeed, maxSpeed, Mathf.Clamp01((distance - 8f) / 20f));
            _velocity = Vector3.MoveTowards(_velocity, desiredDir * targetSpeed, 9f * dt);

            transform.position += _velocity * dt;
            if (_velocity.sqrMagnitude > 0.4f)
            {
                Quaternion look = Quaternion.LookRotation(_velocity.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, dt * 4.5f);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (_system == null) return;
            if (collision.rigidbody == null || collision.rigidbody.isKinematic) return;

            _system.ReportCollision(collision.relativeVelocity.magnitude);
        }
    }
}
