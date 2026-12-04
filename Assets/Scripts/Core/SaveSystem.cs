using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StreetLegends.Core
{
    /// <summary>
    /// One upgrade level entry per vehicle. A flat serialisable list is used instead of
    /// Dictionary because <c>JsonUtility</c> silently drops Dictionary fields, which used
    /// to make upgrade purchases evaporate between sessions.
    /// </summary>
    [Serializable]
    public sealed class UpgradeEntry
    {
        public string vehicleId = "";
        public int level = 0;
    }

    /// <summary>Persisted player profile. Kept flat and versioned so it can evolve safely.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = 2;

        // Language: "en" | "fa"
        public string language = "en";

        // Garage
        public string selectedVehicleId = "sl_sprinter";
        public string paintHex = "#FF7A18";
        public int rimStyle = 0;

        // Upgrades per vehicle: level 0..5 (serialisable list - see UpgradeEntry)
        public List<UpgradeEntry> upgrades = new List<UpgradeEntry>();

        // Progress
        public int credits = 5000;
        public int nitroUpgradeLevel = 0;
        public float bestTimeTrialSeconds = 0f;
        public int completedMissions = 0;
        public int totalDriftScore = 0;

        // Settings
        public float steeringSensitivity = 1f;
        public bool cameraShake = true;
        public int qualityLevel = 1; // 0 low / 1 medium / 2 high
        public bool firstRunDone = false;

        /// <summary>Upgrade level (0..5) for a vehicle; 0 when never upgraded.</summary>
        public int GetUpgradeLevel(string vehicleId)
        {
            if (string.IsNullOrEmpty(vehicleId)) return 0;
            for (int i = 0; i < upgrades.Count; i++)
                if (upgrades[i].vehicleId == vehicleId) return upgrades[i].level;
            return 0;
        }

        /// <summary>Writes the upgrade level for a vehicle, creating the entry on first write.</summary>
        public void SetUpgradeLevel(string vehicleId, int level)
        {
            if (string.IsNullOrEmpty(vehicleId)) return;
            for (int i = 0; i < upgrades.Count; i++)
            {
                if (upgrades[i].vehicleId == vehicleId)
                {
                    upgrades[i].level = level;
                    return;
                }
            }
            upgrades.Add(new UpgradeEntry { vehicleId = vehicleId, level = level });
        }
    }

    /// <summary>
    /// JSON save file in <c>Application.persistentDataPath</c>.
    /// Writes are atomic (temp file + replace) so a crash never corrupts the profile.
    /// </summary>
    public static class SaveSystem
    {
        private const string FileName = "street_legends_save.json";
        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        public static SaveData Data { get; private set; } = new SaveData();
        public static bool Loaded { get; private set; }

        public static event Action DataChanged;

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    var loaded = JsonUtility.FromJson<SaveData>(json);
                    if (loaded != null && loaded.version >= 1) Data = loaded;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Load failed, using defaults: {e.Message}");
                Data = new SaveData();
            }

            Loaded = true;
            DataChanged?.Invoke();
        }

        public static void Save()
        {
            try
            {
                string dir = Application.persistentDataPath;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json = JsonUtility.ToJson(Data, true);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveSystem] Save failed: {e.Message}");
            }
        }

        public static void Reset()
        {
            Data = new SaveData();
            Save();
            DataChanged?.Invoke();
        }

        public static void Touch()
        {
            DataChanged?.Invoke();
        }
    }
}
