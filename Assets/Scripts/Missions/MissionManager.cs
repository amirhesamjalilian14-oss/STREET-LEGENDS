using System;
using System.Collections.Generic;
using UnityEngine;
using StreetLegends.Core;

namespace StreetLegends.Missions
{
    public enum MissionType
    {
        CheckpointRace,   // complete N laps / checkpoints
        TimeTrial,        // beat a target time
        DriftAttack       // reach a drift score
    }

    /// <summary>Mission definition asset. Add assets via the Create menu in the editor.</summary>
    [CreateAssetMenu(fileName = "MissionData", menuName = "Street Legends/Mission Data")]
    public sealed class MissionData : ScriptableObject
    {
        public string id = "mission_01";
        public string titleKey = "mission.race";
        public MissionType type = MissionType.CheckpointRace;

        [Header("Targets")]
        public int checkpointsRequired = 8;
        public float targetTimeSeconds = 95f;
        public float targetDriftScore = 1200f;

        [Header("Reward")]
        public int creditsReward = 1500;
        public int difficulty = 1;

        public static MissionData CreateRuntime(string id, MissionType type, int reward, int difficulty)
        {
            var data = CreateInstance<MissionData>();
            data.id = id;
            data.type = type;
            data.titleKey = TitleKeyFor(type);
            data.creditsReward = reward;
            data.difficulty = difficulty;
            data.name = id;
            return data;
        }

        private static string TitleKeyFor(MissionType type)
        {
            switch (type)
            {
                case MissionType.TimeTrial: return "mission.time";
                case MissionType.DriftAttack: return "mission.drift";
                default: return "mission.race";
            }
        }
    }

    public enum MissionState { Idle, Running, Completed, Failed }

    /// <summary>
    /// Runs missions against the world checkpoint ring.
    /// Progress, timer and rewards are real; results are written into the save file.
    ///
    /// Implemented: checkpoint race, time trial, drift attack, rewards, best-time saving.
    /// Not implemented: mission chain / story unlock order, cutscenes (see DEVELOPMENT_STATUS.md).
    /// </summary>
    public sealed class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }

        public MissionState State { get; private set; } = MissionState.Idle;
        public MissionData Active { get; private set; }
        public int CheckpointsPassed { get; private set; }
        public float Timer { get; private set; }
        public float CurrentDrift { get; private set; }
        public float Progress01 { get; private set; }

        public event Action<MissionData> Started;
        public event Action<MissionData> Completed;
        public event Action<MissionData> Failed;
        public event Action<float> TimerChanged;

        private readonly List<MissionData> _available = new List<MissionData>();
        private World.WorldBuilder _world;
        private Vehicle.VehicleController _player;
        private int _nextCheckpoint;
        private float _driftBanked;

        public IReadOnlyList<MissionData> Available => _available;

        public static void Initialize(Transform root, Vehicle.VehicleController player)
        {
            if (Instance != null) return;
            var go = new GameObject("MissionSystemRuntime");
            go.transform.SetParent(root, false);
            var manager = go.AddComponent<MissionManager>();
            manager._player = player;
            manager._world = FindObjectOfType<World.WorldBuilder>();
            manager.BuildMissionList();
        }

        private void Awake() => Instance = this;

        private void BuildMissionList()
        {
            _available.Add(MissionData.CreateRuntime("race_sprint", MissionType.CheckpointRace, 1500, 1));
            _available.Add(MissionData.CreateRuntime("time_circuit", MissionType.TimeTrial, 2200, 2));
            _available.Add(MissionData.CreateRuntime("drift_harbour", MissionType.DriftAttack, 1800, 2));
            _available.Add(MissionData.CreateRuntime("race_pro", MissionType.CheckpointRace, 3500, 3));
        }

        private void OnEnable()
        {
            if (_player != null) _player.DriftEnded += OnDriftEnded;
        }

        private void OnDisable()
        {
            if (_player != null) _player.DriftEnded -= OnDriftEnded;
        }

        private void OnDriftEnded(float score)
        {
            if (State != MissionState.Running || Active == null) return;
            if (Active.type != MissionType.DriftAttack) return;

            _driftBanked += score;
            CurrentDrift = _driftBanked;
        }

        public void StartMission(MissionData mission)
        {
            if (mission == null || State == MissionState.Running) return;

            Active = mission;
            State = MissionState.Running;
            Timer = 0f;
            CheckpointsPassed = 0;
            CurrentDrift = 0f;
            _driftBanked = 0f;
            _nextCheckpoint = 0;
            Progress01 = 0f;

            // Face the first checkpoint so the run always starts fairly.
            if (_world != null && _world.Checkpoints != null && _world.Checkpoints.Length > 0 && _player != null)
            {
                var first = _world.Checkpoints[0];
                Vector3 direction = first.position - _player.transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 1f)
                {
                    _player.PlaceAt(_player.transform.position,
                        Quaternion.LookRotation(direction.normalized, Vector3.up));
                }
            }

            Started?.Invoke(mission);
            TimerChanged?.Invoke(Timer);
        }

        public void Abort()
        {
            if (State != MissionState.Running) return;
            State = MissionState.Idle;
            Active = null;
        }

        private void Update()
        {
            if (State != MissionState.Running || Active == null) return;

            var game = GameBootstrap.Instance != null ? GameBootstrap.Instance.Game : null;
            if (game == null || !game.IsDriving) return;

            Timer += Time.deltaTime;
            TimerChanged?.Invoke(Timer);

            switch (Active.type)
            {
                case MissionType.CheckpointRace:
                case MissionType.TimeTrial:
                    UpdateCheckpointProgress();
                    break;

                case MissionType.DriftAttack:
                    Progress01 = Mathf.Clamp01(CurrentDrift / Mathf.Max(1f, Active.targetDriftScore));
                    if (CurrentDrift >= Active.targetDriftScore) Complete();
                    break;
            }
        }

        private void UpdateCheckpointProgress()
        {
            if (_world == null || _world.Checkpoints == null || _world.Checkpoints.Length == 0) return;
            if (_player == null) return;

            var target = _world.Checkpoints[_nextCheckpoint];
            float distance = Vector3.Distance(target.position, _player.transform.position);

            if (distance < 14f)
            {
                CheckpointsPassed++;
                _nextCheckpoint = (_nextCheckpoint + 1) % _world.Checkpoints.Length;
                Progress01 = CheckpointsPassed / (float)Mathf.Max(1, Active.checkpointsRequired);

                // Both race types finish on the checkpoint ring: a checkpoint race pays by
                // completion, a time trial records the elapsed time as the run's result.
                if (CheckpointsPassed >= Active.checkpointsRequired &&
                    (Active.type == MissionType.CheckpointRace || Active.type == MissionType.TimeTrial))
                {
                    Complete();
                    return;
                }
            }

            if (Active.type == MissionType.TimeTrial && Timer >= Active.targetTimeSeconds)
            {
                Fail();
            }
        }

        private void Complete()
        {
            State = MissionState.Completed;

            SaveSystem.Data.credits += Active.creditsReward;
            SaveSystem.Data.completedMissions++;

            if (Active.type == MissionType.TimeTrial)
            {
                float best = SaveSystem.Data.bestTimeTrialSeconds;
                if (best <= 0f || Timer < best) SaveSystem.Data.bestTimeTrialSeconds = Timer;
            }

            SaveSystem.Save();
            Completed?.Invoke(Active);
        }

        private void Fail()
        {
            State = MissionState.Failed;
            Failed?.Invoke(Active);
        }

        public void CloseResult()
        {
            State = MissionState.Idle;
            Active = null;
            Progress01 = 0f;
        }

        /// <summary>Resolves an id from the menu (used by UI buttons).</summary>
        public MissionData FindById(string id)
        {
            foreach (var mission in _available)
                if (mission.id == id) return mission;
            return _available.Count > 0 ? _available[0] : null;
        }
    }
}
