using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using StreetLegends.Core;
using StreetLegends.Vehicle;

namespace StreetLegends.UI
{
    /// <summary>
    /// Owns every screen: main menu, HUD, pause, garage, upgrades, missions, settings,
    /// multiplayer and the results / busted overlays.
    ///
    /// Screens are built from code on startup and toggled by <see cref="GameManager"/>'s
    /// state machine, so there is exactly one source of truth for "what is on screen".
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        private Canvas _canvas;
        private RectTransform _screenRoot;
        private GameManager _game;
        private Vehicle.VehicleController _player;
        private HUDView _hud;

        private GameObject _menuRoot;      // main menu
        private GameObject _pauseRoot;
        private GameObject _garageRoot;
        private GameObject _settingsRoot;
        private GameObject _missionsRoot;
        private GameObject _multiplayerRoot;
        private GameObject _resultsRoot;
        private GameObject _bustedRoot;

        // Live menu bindings that must survive a language switch
        private Text _creditsText;
        private Text _carNameText;
        private Text _carStatsText;
        private Text _garageNameText;
        private Text _garageStatsText;
        private Text _settingsTitle;
        private Text _mpStatusText;

        private readonly List<Text> _dynamicLabels = new List<Text>(64);

        public static UIManager Create(Transform parent, GameManager game, Vehicle.VehicleController player)
        {
            var go = new GameObject("UIManager");
            go.transform.SetParent(parent, false);
            var ui = go.AddComponent<UIManager>();
            ui._game = game;
            ui._player = player;
            ui.Build();
            return ui;
        }

        private void Awake() => Instance = this;

        private void Build()
        {
            _canvas = UIFactory.CreateCanvas("UI_Canvas", transform);
            _hud = HUDView.Create(_canvas.transform, _player);

            // Menu overlays live under their own safe-area root so headers clear the notch.
            _screenRoot = UIFactory.SafeArea(_canvas.transform, "ScreenSafeArea");

            BuildMainMenu();
            BuildPauseScreen();
            BuildGarageScreen();
            BuildSettingsScreen();
            BuildMissionsScreen();
            BuildMultiplayerScreen();
            BuildResultsScreen();
            BuildBustedOverlay();

            Localization.LanguageChanged += OnLanguageChanged;
            if (Garage.GarageManager.Instance != null)
            {
                Garage.GarageManager.Instance.SelectedChanged += _ => RefreshMenuBindings();
                Garage.GarageManager.Instance.PaintChanged += _ => RefreshMenuBindings();
            }
        }

        private void OnDestroy()
        {
            Localization.LanguageChanged -= OnLanguageChanged;
            if (Instance == this) Instance = null;
        }

        private void OnLanguageChanged()
        {
            // Rebuild the menu screens so every label is in the new language.
            // Drop references to the labels of the screens about to be destroyed
            // so the list cannot grow with stale entries over many language switches.
            _dynamicLabels.Clear();
            DestroyScreen(ref _menuRoot);
            DestroyScreen(ref _pauseRoot);
            DestroyScreen(ref _garageRoot);
            DestroyScreen(ref _settingsRoot);
            DestroyScreen(ref _missionsRoot);
            DestroyScreen(ref _multiplayerRoot);
            DestroyScreen(ref _resultsRoot);

            BuildMainMenu();
            BuildPauseScreen();
            BuildGarageScreen();
            BuildSettingsScreen();
            BuildMissionsScreen();
            BuildMultiplayerScreen();
            BuildResultsScreen();

            _hud?.RefreshLanguage();
            ShowForState(_game.State);
        }

        private void DestroyScreen(ref GameObject screen)
        {
            if (screen != null) Destroy(screen);
            screen = null;
        }

        // ================================================================ state

        public void OnGameStateChanged(GameState state)
        {
            ShowForState(state);
        }

        private void ShowForState(GameState state)
        {
            UIFactory.Show(_menuRoot, state == GameState.MainMenu);
            UIFactory.Show(_pauseRoot, state == GameState.Paused);
            UIFactory.Show(_garageRoot, state == GameState.Garage);
            UIFactory.Show(_settingsRoot, _settingsOpen);
            UIFactory.Show(_missionsRoot, state == GameState.MissionBriefing);
            UIFactory.Show(_multiplayerRoot, state == GameState.MainMenu && _multiplayerOpen);
            UIFactory.Show(_resultsRoot, state == GameState.Results);

            bool hudVisible = state == GameState.Driving || state == GameState.Paused ||
                              state == GameState.MissionBriefing || state == GameState.Results;
            if (_hud != null) UIFactory.Show(_hud.gameObject, hudVisible);

            if (state == GameState.MainMenu)
            {
                _settingsOpen = false;
                _multiplayerOpen = false;
                Time.timeScale = 1f;
            }

            RefreshMenuBindings();
        }

        private bool _settingsOpen;
        private bool _multiplayerOpen;

        // ================================================================ main menu

        private void BuildMainMenu()
        {
            _menuRoot = new GameObject("MainMenu", typeof(RectTransform));
            _menuRoot.transform.SetParent(_screenRoot, false);
            Stretch(_menuRoot.GetComponent<RectTransform>());

            // Asymmetric split: heavy left rail of actions, light right info column.
            var rail = UIFactory.Rect(_menuRoot.transform, "Rail",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(620f, 0f));
            rail.offsetMin = new Vector2(60f, 40f);
            rail.offsetMax = new Vector2(620f, -40f);

            var titleBox = UIFactory.Rect(rail, "TitleBox",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -10f), new Vector2(0f, 210f));
            titleBox.anchorMin = new Vector2(0f, 1f);
            titleBox.anchorMax = new Vector2(1f, 1f);
            titleBox.sizeDelta = new Vector2(0f, 210f);

            var title = UIFactory.AnchoredLabel(titleBox, "Title", "STREET", 108, TextAnchor.UpperLeft,
                UIFactory.Signal, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -6f), new Vector2(0f, 110f), FontStyle.Bold);

            var title2 = UIFactory.AnchoredLabel(titleBox, "Title2", "LEGENDS", 108, TextAnchor.UpperLeft,
                UIFactory.Amber, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -104f), new Vector2(0f, 110f), FontStyle.Bold);

            var tagline = UIFactory.AnchoredLabel(titleBox, "Tagline", "3D STREET RACING  /  ANDROID  /  UNITY URP", 22,
                TextAnchor.LowerLeft, UIFactory.Dim, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 6f), new Vector2(0f, 40f));
            _dynamicLabels.Add(tagline);

            var buttons = UIFactory.Rect(rail, "Buttons",
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 0f));
            buttons.offsetMin = Vector2.zero;
            buttons.offsetMax = new Vector2(0f, -240f);

            var layout = buttons.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            AddMenuButton(buttons, "Play", "menu.play", () => StartDrive(GameState.Driving), primary: true);
            AddMenuButton(buttons, "FreeDrive", "menu.free_drive", () => StartDrive(GameState.Driving));
            AddMenuButton(buttons, "Racing", "menu.racing", () => _game.SetState(GameState.MissionBriefing));
            AddMenuButton(buttons, "Garage", "menu.garage", () => _game.OpenGarage());
            AddMenuButton(buttons, "Upgrades", "menu.upgrades", () => { _game.OpenGarage(); });
            AddMenuButton(buttons, "Missions", "menu.missions", () => _game.SetState(GameState.MissionBriefing));
            AddMenuButton(buttons, "Multiplayer", "menu.multiplayer", () => { _multiplayerOpen = true; ShowForState(_game.State); });
            AddMenuButton(buttons, "Settings", "menu.settings", () => { _settingsOpen = true; ShowForState(_game.State); });

            // Right info column: selected car, credits, language.
            var info = UIFactory.Rect(_menuRoot.transform, "Info",
                new Vector2(1f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(520f, 0f));
            info.offsetMin = new Vector2(-560f, 60f);
            info.offsetMax = new Vector2(-60f, -60f);

            var panel = UIFactory.PanelRect(info, "InfoPanel", new Color(0.08f, 0.09f, 0.1f, 0.92f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _carNameText = UIFactory.AnchoredLabel(panel.transform, "CarName", "-", 44, TextAnchor.UpperLeft,
                UIFactory.Signal, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(30f, -30f), new Vector2(-60f, 60f), FontStyle.Bold);

            _carStatsText = UIFactory.AnchoredLabel(panel.transform, "CarStats", "-", 26, TextAnchor.UpperLeft,
                UIFactory.Dim, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(30f, -100f), new Vector2(-60f, 220f));

            _creditsText = UIFactory.AnchoredLabel(panel.transform, "Credits", "-", 34, TextAnchor.LowerLeft,
                UIFactory.AmberSoft, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(30f, 110f), new Vector2(-60f, 50f), FontStyle.Bold);

            var langButton = UIFactory.MenuButton(panel.transform, "LangBtn", "EN / فارسی",
                () => Localization.ToggleLanguage(), new Vector2(300f, 64f), primary: false, fontSize: 26f);
            var langRect = langButton.GetComponent<RectTransform>();
            langRect.anchorMin = new Vector2(0f, 0f);
            langRect.anchorMax = new Vector2(0f, 0f);
            langRect.anchoredPosition = new Vector2(180f, 46f);

            RefreshMenuBindings();
        }

        private void AddMenuButton(Transform parent, string name, string key, Action action, bool primary = false)
        {
            var button = UIFactory.MenuButton(parent, name, Localization.Get(key), () =>
            {
                action?.Invoke();
            }, new Vector2(0f, 66f), primary, 30f);

            var le = button.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 66f;
            le.preferredHeight = 66f;
            _dynamicLabels.Add(button.GetComponentInChildren<Text>());
        }

        private void RefreshMenuBindings()
        {
            if (_mpStatusText != null)
                UIFactory.SetText(_mpStatusText, "STATUS: " + Multiplayer.NetworkSession.Status);

            if (_creditsText != null)
                UIFactory.SetText(_creditsText, $"{SaveSystem.Data.credits:N0} CR");

            var garage = Garage.GarageManager.Instance;
            var vehicle = garage != null && garage.Selected != null ? garage.Selected : _player?.Data;

            if (vehicle != null)
            {
                if (_carNameText != null) UIFactory.SetText(_carNameText, vehicle.displayName.ToUpperInvariant());
                if (_carStatsText != null)
                    UIFactory.SetText(_carStatsText,
                        $"CLASS      {vehicle.classLabel}\n" +
                        $"POWER      {vehicle.horsepower:0} HP\n" +
                        $"TOP SPEED  {vehicle.topSpeedKmh:0} KM/H\n" +
                        $"UPGRADE    {(garage != null ? garage.GetUpgradeLevel(vehicle.id) : 0)} / 5");

                if (_garageNameText != null) UIFactory.SetText(_garageNameText, vehicle.displayName.ToUpperInvariant());
                if (_garageStatsText != null)
                    UIFactory.SetText(_garageStatsText,
                        $"0-100      {Mathf.Clamp(2800f / Mathf.Max(60f, vehicle.horsepower), 2.2f, 8f):0.0} S\n" +
                        $"TOP SPEED  {vehicle.topSpeedKmh:0} KM/H\n" +
                        $"GRIP       {vehicle.gripRear:0.00}\n" +
                        $"NITRO      {vehicle.nitroCapacity:0}");
            }
        }

        // ================================================================ pause

        private void BuildPauseScreen()
        {
            _pauseRoot = new GameObject("PauseScreen", typeof(RectTransform));
            _pauseRoot.transform.SetParent(_screenRoot, false);
            Stretch(_pauseRoot.GetComponent<RectTransform>());

            var dim = UIFactory.PanelRect(_pauseRoot.transform, "Dim", new Color(0.02f, 0.02f, 0.03f, 0.82f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var box = UIFactory.Rect(dim.transform, "Box",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 620f));

            var header = UIFactory.AnchoredLabel(box, "Header", Localization.Get("hud.pause"), 54, TextAnchor.UpperCenter,
                UIFactory.Signal, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(500f, 80f), FontStyle.Bold);
            _dynamicLabels.Add(header);

            AddStackButton(box, "Resume", "pause.resume", () => _game.Resume(), 120f, primary: true);
            AddStackButton(box, "Restart", "pause.restart", () => RestartRun(), 200f);
            AddStackButton(box, "Settings", "pause.settings", () => { _settingsOpen = true; ShowForState(_game.State); }, 280f);
            AddStackButton(box, "Menu", "pause.main_menu", () => _game.ToMenu(), 360f);
        }

        private void AddStackButton(Transform parent, string name, string key, Action action, float y, bool primary = false)
        {
            var button = UIFactory.MenuButton(parent, name, Localization.Get(key), action,
                new Vector2(460f, 66f), primary, 28f);
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -y);
            _dynamicLabels.Add(button.GetComponentInChildren<Text>());
        }

        // ================================================================ garage

        private void BuildGarageScreen()
        {
            _garageRoot = new GameObject("GarageScreen", typeof(RectTransform));
            _garageRoot.transform.SetParent(_screenRoot, false);
            Stretch(_garageRoot.GetComponent<RectTransform>());

            UIFactory.PanelRect(_garageRoot.transform, "Backdrop", new Color(0.045f, 0.05f, 0.058f, 0.96f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var header = UIFactory.AnchoredLabel(_garageRoot.transform, "Header", Localization.Get("menu.garage"),
                64, TextAnchor.UpperLeft, UIFactory.Signal,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -50f), new Vector2(600f, 90f), FontStyle.Bold);
            _dynamicLabels.Add(header);

            // Right column: car + stats
            var column = UIFactory.Rect(_garageRoot.transform, "Column",
                new Vector2(1f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(560f, 0f));
            column.offsetMin = new Vector2(-620f, 60f);
            column.offsetMax = new Vector2(-60f, -60f);

            var panel = UIFactory.PanelRect(column, "Panel", new Color(0.08f, 0.09f, 0.1f, 0.95f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            _garageNameText = UIFactory.AnchoredLabel(panel.transform, "Name", "-", 46, TextAnchor.UpperLeft,
                UIFactory.Amber, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(30f, -30f), new Vector2(-60f, 70f), FontStyle.Bold);

            _garageStatsText = UIFactory.AnchoredLabel(panel.transform, "Stats", "-", 28, TextAnchor.UpperLeft,
                UIFactory.Signal, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(30f, -120f), new Vector2(-60f, 260f));

            // Bottom action strip
            var strip = UIFactory.Rect(_garageRoot.transform, "Actions",
                new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 150f));
            strip.offsetMin = new Vector2(60f, 40f);
            strip.offsetMax = new Vector2(-60f, 190f);

            var layout = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 14f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            AddStripButton(strip, "PrevCar", "<", () => CycleVehicle(-1));
            AddStripButton(strip, "Paint", Localization.Get("garage.paint"), () => CyclePaint());
            AddStripButton(strip, "Rims", Localization.Get("garage.rims"), () => CycleRims());
            AddStripButton(strip, "Upgrade", Localization.Get("garage.upgrade"), () => ApplyUpgrade());
            AddStripButton(strip, "Back", "BACK", () => _game.ToMenu(), primary: true);
        }

        private void AddStripButton(Transform parent, string name, string label, Action action, bool primary = false)
        {
            var button = UIFactory.MenuButton(parent, name, label, action, new Vector2(0f, 96f), primary, 26f);
            var le = button.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 190f;
            _dynamicLabels.Add(button.GetComponentInChildren<Text>());
        }

        private void CycleVehicle(int direction)
        {
            var garage = Garage.GarageManager.Instance;
            if (garage == null || garage.Vehicles.Count == 0) return;

            int index = garage.Vehicles.FindIndex(v => v.id == garage.Selected.id);
            index = (index + direction + garage.Vehicles.Count) % garage.Vehicles.Count;
            garage.SelectIndex(index);
            RefreshMenuBindings();
        }

        private void CyclePaint()
        {
            var garage = Garage.GarageManager.Instance;
            garage?.CyclePaint(1);
        }

        private void CycleRims()
        {
            var garage = Garage.GarageManager.Instance;
            if (garage == null) return;
            garage.SetRimStyle((garage.RimStyle + 1) % 4);
        }

        private void ApplyUpgrade()
        {
            var garage = Garage.GarageManager.Instance;
            if (garage == null || garage.Selected == null) return;

            if (!garage.Upgrade(garage.Selected.id, "engine"))
            {
                ShowToast("NOT ENOUGH CREDITS", UIFactory.Brake);
                return;
            }
            ShowToast("UPGRADED", UIFactory.Amber);
            RefreshMenuBindings();
        }

        // ================================================================ settings

        private void BuildSettingsScreen()
        {
            _settingsRoot = new GameObject("SettingsScreen", typeof(RectTransform));
            _settingsRoot.transform.SetParent(_screenRoot, false);
            Stretch(_settingsRoot.GetComponent<RectTransform>());

            var dim = UIFactory.PanelRect(_settingsRoot.transform, "Dim", new Color(0.02f, 0.02f, 0.03f, 0.9f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var box = UIFactory.Rect(dim.transform, "Box",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 640f));

            _settingsTitle = UIFactory.AnchoredLabel(box, "Title", Localization.Get("menu.settings"), 52,
                TextAnchor.UpperCenter, UIFactory.Signal, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(700f, 70f), FontStyle.Bold);
            _dynamicLabels.Add(_settingsTitle);

            AddOptionRow(box, "Language", 120f,
                () => Localization.ToggleLanguage(),
                () => Localization.IsPersian ? "فارسی" : "ENGLISH");

            AddOptionRow(box, "Quality", 210f,
                () =>
                {
                    int next = (SaveSystem.Data.qualityLevel + 1) % 3;
                    SaveSystem.Data.qualityLevel = next;
                    QualitySettings.SetQualityLevel(next, true);
                    SaveSystem.Save();
                },
                () => new[] { "LOW", "MEDIUM", "HIGH" }[SaveSystem.Data.qualityLevel]);

            AddOptionRow(box, "Steering", 300f,
                () =>
                {
                    SaveSystem.Data.steeringSensitivity =
                        Mathf.Repeat(SaveSystem.Data.steeringSensitivity + 0.25f, 1.75f);
                    if (SaveSystem.Data.steeringSensitivity < 0.5f) SaveSystem.Data.steeringSensitivity = 0.5f;
                    SaveSystem.Save();
                },
                () => SaveSystem.Data.steeringSensitivity.ToString("0.00"));

            AddOptionRow(box, "Weather", 390f,
                () => Weather.WeatherSystem.Instance?.CyclePreset(),
                () => Weather.WeatherSystem.Instance != null
                    ? Weather.WeatherSystem.Instance.Preset.ToString().ToUpperInvariant()
                    : "N/A");

            AddOptionRow(box, "CameraShake", 480f,
                () =>
                {
                    SaveSystem.Data.cameraShake = !SaveSystem.Data.cameraShake;
                    SaveSystem.Save();
                },
                () => SaveSystem.Data.cameraShake ? "ON" : "OFF");

            var close = UIFactory.MenuButton(box, "Close", "BACK",
                () => { _settingsOpen = false; ShowForState(_game.State); },
                new Vector2(320f, 70f), primary: true, fontSize: 28f);
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0f);
            closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(0f, 60f);
            _dynamicLabels.Add(close.GetComponentInChildren<Text>());
        }

        private void AddOptionRow(Transform parent, string key, float y, Action onClick, Func<string> value)
        {
            var row = UIFactory.Rect(parent, key,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(660f, 76f));

            var label = UIFactory.AnchoredLabel(row, "Label", Localization.Get("settings." + key.ToLowerInvariant()),
                28, TextAnchor.MiddleLeft, UIFactory.Dim,
                new Vector2(0f, 0f), new Vector2(0.55f, 1f), Vector2.zero, new Vector2(0f, 0f));
            _dynamicLabels.Add(label);

            var valueButton = UIFactory.MenuButton(row, "Value", value(), onClick,
                new Vector2(0f, 64f), primary: false, fontSize: 26f);
            var rect = valueButton.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.55f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            valueButton.onClick.AddListener(() =>
            {
                // Refresh the value text after the action runs.
                var text = valueButton.GetComponentInChildren<Text>();
                if (text != null) text.text = value();
            });
        }

        // ================================================================ missions

        private void BuildMissionsScreen()
        {
            _missionsRoot = new GameObject("MissionsScreen", typeof(RectTransform));
            _missionsRoot.transform.SetParent(_screenRoot, false);
            Stretch(_missionsRoot.GetComponent<RectTransform>());

            UIFactory.PanelRect(_missionsRoot.transform, "Backdrop", new Color(0.045f, 0.05f, 0.058f, 0.96f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var header = UIFactory.AnchoredLabel(_missionsRoot.transform, "Header", Localization.Get("menu.missions"),
                64, TextAnchor.UpperLeft, UIFactory.Signal,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -50f), new Vector2(700f, 90f), FontStyle.Bold);
            _dynamicLabels.Add(header);

            var list = UIFactory.Rect(_missionsRoot.transform, "List",
                new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 0f));
            list.offsetMin = new Vector2(70f, 180f);
            list.offsetMax = new Vector2(-70f, -170f);

            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var missions = Missions.MissionManager.Instance;
            if (missions != null)
            {
                foreach (var mission in missions.Available)
                {
                    var captured = mission;
                    string label = $"{Localization.Get(mission.titleKey)}   ·   {mission.creditsReward} CR";
                    var button = UIFactory.MenuButton(list, captured.id, label,
                        () =>
                        {
                            Missions.MissionManager.Instance.StartMission(captured);
                            _game.SetState(GameState.Driving);
                        },
                        new Vector2(0f, 92f), primary: false, fontSize: 30f);

                    var le = button.gameObject.AddComponent<LayoutElement>();
                    le.minHeight = 92f;
                    _dynamicLabels.Add(button.GetComponentInChildren<Text>());
                }
            }

            var back = UIFactory.MenuButton(_missionsRoot.transform, "Back", "BACK",
                () => _game.ToMenu(), new Vector2(320f, 76f), primary: true, fontSize: 30f);
            var backRect = back.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0.5f, 0f);
            backRect.anchorMax = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 60f);
            _dynamicLabels.Add(back.GetComponentInChildren<Text>());
        }

        // ================================================================ multiplayer

        private void BuildMultiplayerScreen()
        {
            _multiplayerRoot = new GameObject("MultiplayerScreen", typeof(RectTransform));
            _multiplayerRoot.transform.SetParent(_screenRoot, false);
            Stretch(_multiplayerRoot.GetComponent<RectTransform>());

            var dim = UIFactory.PanelRect(_multiplayerRoot.transform, "Dim", new Color(0.02f, 0.02f, 0.03f, 0.92f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var box = UIFactory.Rect(dim.transform, "Box",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 560f));

            var title = UIFactory.AnchoredLabel(box, "Title", Localization.Get("menu.multiplayer"), 52,
                TextAnchor.UpperCenter, UIFactory.Signal, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -30f), new Vector2(800f, 70f), FontStyle.Bold);
            _dynamicLabels.Add(title);

            _mpStatusText = UIFactory.AnchoredLabel(box, "Status",
                "STATUS: " + Multiplayer.NetworkSession.Status,
                30, TextAnchor.UpperCenter, UIFactory.Brake, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -120f), new Vector2(800f, 50f), FontStyle.Bold);

            var body = UIFactory.AnchoredLabel(box, "Body",
                "Multiplayer is ARCHITECTURE ONLY in this build.\n\n" +
                "The session interface, lobby state machine and player snapshot types are\n" +
                "implemented (see Assets/Scripts/Multiplayer), but no online transport is wired:\n\n" +
                "  - requires a Unity Multiplayer Services project id, OR\n" +
                "  - a self hosted relay / dedicated server\n\n" +
                "No fake players and no simulated network code are shipped. See AGENT_HANDOFF.md.",
                24, TextAnchor.UpperCenter, UIFactory.Dim, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -190f), new Vector2(780f, 260f));

            var close = UIFactory.MenuButton(box, "Close", "BACK",
                () => { _multiplayerOpen = false; ShowForState(_game.State); },
                new Vector2(320f, 70f), primary: true, fontSize: 28f);
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0f);
            closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(0f, 50f);
            _dynamicLabels.Add(close.GetComponentInChildren<Text>());
        }

        // ================================================================ results

        private void BuildResultsScreen()
        {
            _resultsRoot = new GameObject("ResultsScreen", typeof(RectTransform));
            _resultsRoot.transform.SetParent(_screenRoot, false);
            Stretch(_resultsRoot.GetComponent<RectTransform>());

            var dim = UIFactory.PanelRect(_resultsRoot.transform, "Dim", new Color(0.02f, 0.02f, 0.03f, 0.88f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var box = UIFactory.Rect(dim.transform, "Box",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 460f));

            UIFactory.AnchoredLabel(box, "Title", "MISSION COMPLETE", 56, TextAnchor.UpperCenter,
                UIFactory.Amber, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(680f, 80f), FontStyle.Bold);

            _resultsDetail = UIFactory.AnchoredLabel(box, "Detail", "", 30, TextAnchor.UpperCenter,
                UIFactory.Signal, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -150f), new Vector2(680f, 140f));

            var close = UIFactory.MenuButton(box, "Close", "CONTINUE",
                () =>
                {
                    Missions.MissionManager.Instance?.CloseResult();
                    _game.ToMenu();
                },
                new Vector2(360f, 76f), primary: true, fontSize: 30f);
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(0.5f, 0f);
            closeRect.anchorMax = new Vector2(0.5f, 0f);
            closeRect.anchoredPosition = new Vector2(0f, 60f);
        }

        private Text _resultsDetail;

        // ================================================================ busted

        private void BuildBustedOverlay()
        {
            _bustedRoot = new GameObject("BustedOverlay", typeof(RectTransform));
            _bustedRoot.transform.SetParent(_screenRoot, false);
            Stretch(_bustedRoot.GetComponent<RectTransform>());
            _bustedRoot.SetActive(false);

            UIFactory.PanelRect(_bustedRoot.transform, "Dim", new Color(0.35f, 0.05f, 0.04f, 0.6f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            UIFactory.AnchoredLabel(_bustedRoot.transform, "Title", "BUSTED", 140, TextAnchor.MiddleCenter,
                UIFactory.Signal, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 60f), new Vector2(900f, 180f), FontStyle.Bold);

            var continueButton = UIFactory.MenuButton(_bustedRoot.transform, "Continue", "CONTINUE",
                () =>
                {
                    Police.PoliceSystem.Instance?.ClearAll();
                    RestartRun();
                },
                new Vector2(420f, 84f), primary: true, fontSize: 32f);
            var rect = continueButton.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -120f);
        }

        // ================================================================ helpers

        private void StartDrive(GameState state)
        {
            Time.timeScale = 1f;
            Police.PoliceSystem.Instance?.ClearAll();
            UIFactory.Show(_bustedRoot, false);
            _game.SetState(state);
        }

        private void RestartRun()
        {
            Time.timeScale = 1f;
            Police.PoliceSystem.Instance?.ClearAll();
            UIFactory.Show(_bustedRoot, false);
            Missions.MissionManager.Instance?.Abort();

            var world = FindObjectOfType<World.WorldBuilder>();
            if (world != null && _player != null)
                _player.PlaceAt(world.SpawnPoint, world.SpawnRotation);

            _game.SetState(GameState.Driving);
        }

        private void ShowToast(string message, Color color)
        {
            if (_hud == null) return;
            _hud.ShowToast(message, color);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // Subscribed by GameManager through GameBootstrap.
        public void HandleMissionCompleted(Missions.MissionData mission)
        {
            if (_resultsDetail != null)
                _resultsDetail.text = $"{Localization.Get(mission.titleKey)}\n" +
                                      $"REWARD  {mission.creditsReward} CR\n" +
                                      $"TIME    {(mission.type == Missions.MissionType.TimeTrial ? "T" : "-")}";
            _game.SetState(GameState.Results);
        }

        public void HandleMissionFailed(Missions.MissionData mission)
        {
            if (_resultsDetail != null) _resultsDetail.text = Localization.Get("mission.failed");
            _game.SetState(GameState.Results);
        }

        private void Start()
        {
            var missions = Missions.MissionManager.Instance;
            if (missions != null)
            {
                missions.Completed += HandleMissionCompleted;
                missions.Failed += HandleMissionFailed;
            }

            var police = Police.PoliceSystem.Instance;
            if (police != null)
                police.BustedEvent += () => { if (_bustedRoot != null) _bustedRoot.SetActive(true); };

            QualitySettings.SetQualityLevel(Mathf.Clamp(SaveSystem.Data.qualityLevel, 0, 2), true);
            ShowForState(_game != null ? _game.State : GameState.MainMenu);
        }
    }
}
