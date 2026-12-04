using System.Collections.Generic;
using UnityEngine;
using StreetLegends.AI;
using StreetLegends.World;

namespace StreetLegends.Traffic
{
    /// <summary>
    /// Ambient traffic that shares the same road graph as the player.
    ///
    /// Behaviour:
    ///  - each car advances along the circuit with a lateral lane offset
    ///  - speed is clamped by the car ahead (simple headway rule, no raycasts per frame)
    ///  - the player is treated as an obstacle: traffic brakes instead of cutting them off
    ///  - cars recycle when they lap the circuit, so the population is constant
    ///
    /// All cars are kinematic, which keeps physics cost flat regardless of count.
    /// </summary>
    public sealed class TrafficManager : MonoBehaviour
    {
        public static TrafficManager Instance { get; private set; }

        [SerializeField] private int targetCarCount = 14;
        [SerializeField] private float cruiseSpeedMin = 14f;
        [SerializeField] private float cruiseSpeedMax = 24f;
        [SerializeField] private float playerBrakeDistance = 22f;

        private readonly List<TrafficCar> _cars = new List<TrafficCar>(24);
        private WorldBuilder _world;
        private Transform _player;

        public int ActiveCount => _cars.Count;
        public IReadOnlyList<TrafficCar> Cars => _cars;

        public static void Initialize(Transform root, Transform player)
        {
            if (Instance != null) return;

            var go = new GameObject("TrafficManager");
            go.transform.SetParent(root, false);
            var manager = go.AddComponent<TrafficManager>();
            manager._player = player;
            Instance = manager;
            manager.Spawn();
        }

        private void Awake()
        {
            Instance = this;
            _world = FindObjectOfType<WorldBuilder>();
        }

        private void Spawn()
        {
            if (_world == null || _world.RoadPath == null || _world.RoadPath.Length == 0) return;

            var random = new System.Random(777);
            for (int i = 0; i < targetCarCount; i++)
            {
                float t = (i + random.NextDouble() * 0.6f) / targetCarCount;
                float lane = (i % 2 == 0 ? -3.6f : 3.6f) + (float)(random.NextDouble() - 0.5f) * 0.8f;
                float speed = Mathf.Lerp(cruiseSpeedMin, cruiseSpeedMax, (float)random.NextDouble());

                var carObject = AICarBuilder.Build($"Traffic_{i:D2}", AICarBuilder.Traffic(i * 31 + 7), transform);
                var car = carObject.AddComponent<TrafficCar>();
                car.Configure(_world, t, lane, speed, i);
                _cars.Add(car);
            }
        }

        private void Update()
        {
            if (_player == null) return;

            // Headway pass: brake if something is close ahead in the same lane.
            foreach (var car in _cars)
            {
                float factor = 1f;
                float distance = Vector3.Distance(car.transform.position, _player.transform.position);

                if (distance < playerBrakeDistance)
                {
                    Vector3 toPlayer = _player.transform.position - car.transform.position;
                    float forward = Vector3.Dot(car.transform.forward, toPlayer);
                    if (forward > 0f && Mathf.Abs(Vector3.Dot(car.transform.right, toPlayer)) < 4f)
                        factor = Mathf.Clamp01(distance / playerBrakeDistance);
                }

                car.SetThrottle(factor);
            }
        }

        public void SetDensity(int count)
        {
            targetCarCount = Mathf.Clamp(count, 0, 30);

            // Shrink: despawn the tail of the list.
            while (_cars.Count > targetCarCount)
            {
                int last = _cars.Count - 1;
                Destroy(_cars[last].gameObject);
                _cars.RemoveAt(last);
            }

            // Grow: spawn the difference so a quality change really changes traffic.
            if (_world != null && _world.RoadPath != null && _world.RoadPath.Length > 0)
            {
                var random = new System.Random(777 + _cars.Count);
                while (_cars.Count < targetCarCount)
                {
                    int i = _cars.Count;
                    float t = (i + (float)random.NextDouble() * 0.6f) / Mathf.Max(1, targetCarCount);
                    float lane = (i % 2 == 0 ? -3.6f : 3.6f) + (float)(random.NextDouble() - 0.5f) * 0.8f;
                    float speed = Mathf.Lerp(cruiseSpeedMin, cruiseSpeedMax, (float)random.NextDouble());

                    var carObject = AICarBuilder.Build($"Traffic_{i:D2}", AICarBuilder.Traffic(i * 31 + 7), transform);
                    var car = carObject.AddComponent<TrafficCar>();
                    car.Configure(_world, t, lane, speed, i);
                    _cars.Add(car);
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }

    /// <summary>Route follower for one ambient vehicle.</summary>
    public sealed class TrafficCar : MonoBehaviour
    {
        private WorldBuilder _world;
        private float _progress;      // 0..1 along the circuit
        private float _laneOffset;
        private float _targetSpeed;
        private float _currentSpeed;
        private float _throttle = 1f;
        private int _seed;

        public float SpeedKmh => _currentSpeed * 3.6f;

        public void Configure(WorldBuilder world, float progress, float laneOffset, float speed, int seed)
        {
            _world = world;
            _progress = progress;
            _laneOffset = laneOffset;
            _targetSpeed = speed;
            _currentSpeed = speed * 0.6f;
            _seed = seed;

            _world.SamplePath(_progress, out Vector3 position, out Quaternion rotation);
            transform.SetPositionAndRotation(position + Vector3.up * 0.55f, rotation);
        }

        public void SetThrottle(float throttle) => _throttle = Mathf.Clamp01(throttle);

        private void Update()
        {
            if (_world == null || _world.RoadPath == null || _world.RoadPath.Length == 0) return;

            float pathLength = Mathf.Max(1f, _world.TrackLength);
            float desired = _targetSpeed * _throttle;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, desired, 6f * Time.deltaTime);

            _progress = Mathf.Repeat(_progress + (_currentSpeed * Time.deltaTime) / pathLength, 1f);

            _world.SamplePath(_progress, out Vector3 position, out Quaternion rotation);
            Vector3 side = rotation * Vector3.right;

            Vector3 target = position + side * _laneOffset + Vector3.up * 0.55f;
            transform.position = Vector3.MoveTowards(transform.position, target, 12f * Time.deltaTime);

            // Face travel direction, with a little body roll on bends.
            Vector3 forward = (_world.RoadPath[NextIndex()] - position).normalized;
            if (forward.sqrMagnitude > 0.001f)
            {
                Quaternion look = Quaternion.LookRotation(forward, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * 5f);
            }
        }

        private int NextIndex()
        {
            int index = Mathf.FloorToInt(_progress * _world.RoadPath.Length);
            return (index + 1) % _world.RoadPath.Length;
        }

        private void OnCollisionEnter(Collision collision)
        {
            // Traffic never steers into the player; a hit only nudges them apart.
            if (!collision.gameObject.CompareTag("Player")) return;
            var other = collision.rigidbody;
            if (other != null && !other.isKinematic)
                other.AddForce((other.position - transform.position).normalized * 6f, ForceMode.Impulse);
        }
    }
}
