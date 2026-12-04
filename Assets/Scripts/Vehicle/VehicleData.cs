using UnityEngine;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Data driven vehicle definition. Every tunable number lives here so designers can
    /// add cars as assets without touching code. Two sample assets are created at runtime
    /// by <see cref="Garage.GarageManager.GetDefaultVehicle"/> when no asset is authored yet.
    /// </summary>
    [CreateAssetMenu(fileName = "VehicleData", menuName = "Street Legends/Vehicle Data")]
    public sealed class VehicleData : ScriptableObject
    {
        [Header("Identity")]
        public string id = "sl_sprinter";
        public string displayName = "Sprinter GT";
        public string classLabel = "STREET";

        [Header("Mass & Drivetrain (kg, kW)")]
        [Range(700f, 2200f)] public float mass = 1280f;
        [Range(60f, 900f)] public float horsepower = 320f;
        [Range(1f, 8f)] public float dragCoefficient = 0.32f;

        [Header("Speed (m/s derived)")]
        [Range(40f, 220f)] public float topSpeedKmh = 265f;
        [Range(1f, 12f)] public float accelerationRating = 6.5f;

        [Header("Handling")]
        [Range(10f, 45f)] public float maxSteerAngle = 26f;
        [Range(0.1f, 1.5f)] public float steerAtTopSpeed = 0.35f;
        [Range(0f, 1f)] public float gripFront = 1.05f;
        [Range(0f, 1f)] public float gripRear = 1.15f;
        [Range(0f, 1f)] public float driftGripMultiplier = 0.45f;

        [Header("Brakes")]
        [Range(500f, 6000f)] public float brakeTorque = 2600f;
        [Range(0f, 1f)] public float handbrakeStrength = 0.85f;

        [Header("Gears")]
        [Range(3, 8)] public int gearCount = 6;
        public float[] gearRatios = { 3.4f, 2.2f, 1.6f, 1.2f, 1.0f, 0.82f };
        public float finalDrive = 3.6f;
        public float shiftUpRpm = 6400f;
        public float shiftDownRpm = 2600f;
        public float idleRpm = 900f;
        public float redlineRpm = 7200f;

        [Header("Nitro")]
        [Range(0f, 100f)] public float nitroCapacity = 100f;
        [Range(0f, 60f)] public float nitroBurnPerSecond = 22f;
        [Range(0f, 60f)] public float nitroRegenPerSecond = 6f;
        [Range(1f, 2.5f)] public float nitroBoostMultiplier = 1.55f;

        [Header("Drift scoring")]
        [Range(0f, 5f)] public float driftScoreMultiplier = 1.4f;
        [Range(0f, 90f)] public float driftAngleThreshold = 12f;

        [Header("Upgrades (0..5, runtime)")]
        [Range(0, 5)] public int engineLevel = 0;
        [Range(0, 5)] public int gripLevel = 0;
        [Range(0, 5)] public int nitroLevel = 0;

        /// <summary>Top speed converted to m/s for physics use.</summary>
        public float TopSpeedMps => topSpeedKmh / 3.6f;

        /// <summary>Effective horsepower after engine upgrades (+6% per level).</summary>
        public float EffectiveHorsepower => horsepower * (1f + engineLevel * 0.06f);

        /// <summary>Effective nitro capacity after nitro upgrades (+12% per level).</summary>
        public float EffectiveNitroCapacity => nitroCapacity * (1f + nitroLevel * 0.12f);

        public float EffectiveGripRear => gripRear * (1f + gripLevel * 0.05f);

        /// <summary>Creates a runtime instance for code-first setups (no asset required).</summary>
        public static VehicleData CreateRuntime(string id, string displayName, float hp, float topSpeed)
        {
            var data = CreateInstance<VehicleData>();
            data.id = id;
            data.displayName = displayName;
            data.horsepower = hp;
            data.topSpeedKmh = topSpeed;
            data.name = id;
            return data;
        }
    }
}
