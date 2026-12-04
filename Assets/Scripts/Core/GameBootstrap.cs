using UnityEngine;

namespace StreetLegends.Core
{
    /// <summary>
    /// Single entry point of the game. Everything that is not authored directly in the
    /// scene is built here, in a deterministic order, so the project has exactly one
    /// start scene and no hidden dependencies between objects.
    ///
    /// Execution order:
    ///   1. SaveSystem      - load persistent profile
    ///   2. Localization    - select FA / EN
    ///   3. WorldBuilder    - road, ground, props, checkpoints
    ///   4. VehicleFactory  - player car from the selected VehicleData
    ///   5. Systems         - traffic, weather, police, missions, garage
    ///   6. UI              - menu, HUD, pause, garage screens
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        [Header("Wiring (assigned at runtime if left empty)")]
        public Vehicle.VehicleData startingVehicle;
        public bool buildWorldOnStart = true;
        public bool showMainMenuOnStart = true;

        public World.WorldBuilder World { get; private set; }
        public Vehicle.VehicleController Player { get; private set; }
        public UI.UIManager UI { get; private set; }
        public Core.GameManager Game { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            Game = new GameManager();
            SaveSystem.Load();
            Localization.Initialize(SaveSystem.Data.language);

            if (buildWorldOnStart)
            {
                World = World.WorldBuilder.Build(gameObject.transform);
            }

            if (startingVehicle == null)
            {
                startingVehicle = Garage.GarageManager.GetDefaultVehicle();
            }

            Player = Vehicle.VehicleFactory.CreatePlayer(startingVehicle, Game, transform);

            SystemsInitialize();
            UI = UI.UIManager.Create(transform, Game, Player);

            Game.StateChanged += UI.OnGameStateChanged;
            Game.SetState(showMainMenuOnStart ? GameState.MainMenu : GameState.Driving);
        }

        private void SystemsInitialize()
        {
            var trafficRoot = new GameObject("TrafficSystem").transform;
            trafficRoot.SetParent(transform, false);
            Traffic.TrafficManager.Initialize(trafficRoot, Player.transform);

            var weatherRoot = new GameObject("WeatherSystem").transform;
            weatherRoot.SetParent(transform, false);
            Weather.WeatherSystem.Initialize(weatherRoot);

            var policeRoot = new GameObject("PoliceSystem").transform;
            policeRoot.SetParent(transform, false);
            Police.PoliceSystem.Initialize(policeRoot, Player.transform);

            var missionRoot = new GameObject("MissionSystem").transform;
            missionRoot.SetParent(transform, false);
            Missions.MissionManager.Initialize(missionRoot, Player);

            var garageRoot = new GameObject("GarageSystem").transform;
            garageRoot.SetParent(transform, false);
            Garage.GarageManager.Initialize(garageRoot, Player);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SaveSystem.Save();
                Instance = null;
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveSystem.Save();
        }
    }
}
