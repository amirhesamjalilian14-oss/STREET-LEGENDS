using System;
using System.Collections.Generic;
using UnityEngine;
using StreetLegends.Core;
using StreetLegends.Vehicle;

namespace StreetLegends.Garage
{
    /// <summary>
    /// Garage: vehicle selection, paint, rim style and performance upgrades.
    ///
    /// Real behaviour:
    ///  - three vehicles with independent VehicleData (stats differ while driving)
    ///  - paint colour is applied to the live car and persisted
    ///  - upgrades raise the actual physics values used by VehicleController
    ///  - selection is written to the save file and restored on next launch
    ///
    /// Not implemented: authored rim meshes (rim style is a colour/material swap only),
    /// body kits and per-part visual tuning.
    /// </summary>
    public sealed class GarageManager : MonoBehaviour
    {
        public static GarageManager Instance { get; private set; }

        public IReadOnlyList<VehicleData> Vehicles => _vehicles;
        public VehicleData Selected { get; private set; }
        public int RimStyle => SaveSystem.Data.rimStyle;

        public event Action<VehicleData> SelectedChanged;
        public event Action<string> PaintChanged;
        public event Action<int> RimChanged;
        public event Action<string, int> UpgradeApplied; // vehicleId, level

        private readonly List<VehicleData> _vehicles = new List<VehicleData>(4);
        private Vehicle.VehicleController _player;
        private Transform _pivot;

        public static void Initialize(Transform root, Vehicle.VehicleController player)
        {
            if (Instance != null) return;
            var go = new GameObject("GarageSystemRuntime");
            go.transform.SetParent(root, false);
            var garage = go.AddComponent<GarageManager>();
            garage._player = player;
            garage.BuildCatalogue();
        }

        private void Awake() => Instance = this;

        /// <summary>Catalogue is authored as code so the project runs with zero assets.</summary>
        private void BuildCatalogue()
        {
            _vehicles.Add(VehicleData.CreateRuntime("sl_sprinter", "Sprinter GT", 320f, 265f));
            _vehicles.Add(VehicleData.CreateRuntime("sl_ember", "Ember RS", 415f, 298f));
            _vehicles.Add(VehicleData.CreateRuntime("sl_onyx", "Onyx V8", 520f, 322f));

            ApplyStoredUpgrades();

            string savedId = SaveSystem.Data.selectedVehicleId;
            Selected = _vehicles.Find(v => v.id == savedId) ?? _vehicles[0];
        }

        private void ApplyStoredUpgrades()
        {
            foreach (var vehicle in _vehicles)
            {
                if (SaveSystem.Data.upgrades.TryGetValue(vehicle.id, out int level))
                {
                    vehicle.engineLevel = Mathf.Clamp(level, 0, 5);
                    vehicle.gripLevel = Mathf.Clamp(level - 1, 0, 5);
                    vehicle.nitroLevel = Mathf.Clamp(level - 2, 0, 5);
                }
            }
        }

        /// <summary>Fallback catalogue entry used by the bootstrap when nothing is authored.</summary>
        public static VehicleData GetDefaultVehicle()
        {
            return VehicleData.CreateRuntime("sl_sprinter", "Sprinter GT", 320f, 265f);
        }

        public void Select(string vehicleId)
        {
            var vehicle = _vehicles.Find(v => v.id == vehicleId);
            if (vehicle == null) return;

            Selected = vehicle;
            SaveSystem.Data.selectedVehicleId = vehicle.id;
            SaveSystem.Save();

            if (_player != null)
            {
                _player.Data = vehicle;
                _player.Nitro.Configure(vehicle);
                _player.Body.mass = vehicle.mass;
            }

            SelectedChanged?.Invoke(vehicle);
        }

        public void SelectIndex(int index)
        {
            if (index < 0 || index >= _vehicles.Count) return;
            Select(_vehicles[index].id);
        }

        /// <summary>Sets the paint colour (html hex) on the live car and in the save file.</summary>
        public void SetPaint(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return;
            SaveSystem.Data.paintHex = hex;
            SaveSystem.Save();

            if (_player != null) VehicleFactory.ApplyPaint(_player.gameObject, hex);
            PaintChanged?.Invoke(hex);
        }

        public void CyclePaint(int direction)
        {
            string[] palette =
            {
                "#FF7A18", "#E23B2E", "#F5F2EC", "#1B1D21", "#2E6BE6",
                "#12B76A", "#F7C948", "#7C4DFF", "#8B8378", "#00D1D1"
            };

            int current = Array.FindIndex(palette, c => string.Equals(c, SaveSystem.Data.paintHex, StringComparison.OrdinalIgnoreCase));
            int next = ((current < 0 ? 0 : current) + direction + palette.Length) % palette.Length;
            SetPaint(palette[next]);
        }

        public void SetRimStyle(int style)
        {
            SaveSystem.Data.rimStyle = Mathf.Clamp(style, 0, 3);
            SaveSystem.Save();
            RimChanged?.Invoke(SaveSystem.Data.rimStyle);
            ApplyRimMaterial();
        }

        private void ApplyRimMaterial()
        {
            if (_player == null) return;

            Color[] rimColors =
            {
                new Color(0.72f, 0.73f, 0.75f), // silver
                new Color(0.12f, 0.12f, 0.13f), // black
                new Color(0.85f, 0.68f, 0.32f), // gold
                new Color(0.6f, 0.62f, 0.66f)   // gunmetal
            };

            Color color = rimColors[Mathf.Clamp(SaveSystem.Data.rimStyle, 0, rimColors.Length - 1)];
            foreach (var renderer in _player.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.sharedMaterial == null || renderer.sharedMaterial.name != "SL_Rim") continue;
                var mat = renderer.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                mat.color = color;
            }
        }

        /// <summary>Upgrades cost credits and directly modify the driving physics.</summary>
        public bool Upgrade(string vehicleId, string branch)
        {
            var vehicle = _vehicles.Find(v => v.id == vehicleId);
            if (vehicle == null) return false;

            int level = SaveSystem.Data.upgrades.TryGetValue(vehicleId, out int stored) ? stored : 0;
            if (level >= 5) return false;

            int cost = 750 + level * 650;
            if (SaveSystem.Data.credits < cost) return false;

            SaveSystem.Data.credits -= cost;
            SaveSystem.Data.upgrades[vehicleId] = level + 1;

            switch (branch)
            {
                case "engine":
                    vehicle.engineLevel = Mathf.Min(5, vehicle.engineLevel + 1);
                    break;
                case "grip":
                    vehicle.gripLevel = Mathf.Min(5, vehicle.gripLevel + 1);
                    break;
                case "nitro":
                    vehicle.nitroLevel = Mathf.Min(5, vehicle.nitroLevel + 1);
                    if (_player != null && _player.Data == vehicle) _player.Nitro.Configure(vehicle);
                    break;
                default:
                    SaveSystem.Data.credits += cost;
                    SaveSystem.Data.upgrades[vehicleId] = level;
                    return false;
            }

            SaveSystem.Save();
            UpgradeApplied?.Invoke(vehicleId, level + 1);
            return true;
        }

        public int GetUpgradeLevel(string vehicleId)
        {
            return SaveSystem.Data.upgrades.TryGetValue(vehicleId, out int level) ? level : 0;
        }

        public int UpgradeCost(string vehicleId)
        {
            int level = GetUpgradeLevel(vehicleId);
            return 750 + level * 650;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
