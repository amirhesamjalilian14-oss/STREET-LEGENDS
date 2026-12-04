using UnityEngine;
using UnityEngine.UI;
using StreetLegends.Vehicle;

namespace StreetLegends.UI
{
    /// <summary>
    /// In-drive HUD: radial speedometer with RPM sweep, gear, nitro / heat bars,
    /// drift readout, and the full touch control set.
    ///
    /// Layout is authored in code with anchors, so it adapts to phone aspect ratios and
    /// notches. All values come from <see cref="VehicleController"/> telemetry - the HUD
    /// never guesses.
    /// </summary>
    public sealed class HUDView : MonoBehaviour
    {
        public TouchControls Controls { get; private set; }

        private Canvas _canvas;
        private RectTransform _root;

        private Image _speedRing;
        private Image _rpmRing;
        private Image _nitroFill;
        private Image _heatFill;
        private Text _speedText;
        private Text _gearText;
        private Text _rpmText;
        private Text _driftText;
        private Text _heatText;
        private Text _statusText;
        private Text _unitLabel;
        private Text _nitroLabel;
        private Text _heatLabel;

        private Vehicle.VehicleController _vehicle;
        private CameraRig.ChaseCamera _camera;
        private float _shownSpeed;

        public static HUDView Create(Transform parent, Vehicle.VehicleController vehicle)
        {
            var go = new GameObject("HUD");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<HUDView>();
            view._vehicle = vehicle;
            view.Build();
            return view;
        }

        private void Build()
        {
            _canvas = UIFactory.CreateCanvas("HUD_Canvas", transform);
            _root = UIFactory.SafeArea(_canvas.transform, "SafeArea");

            BuildSpeedometer();
            BuildBars();
            BuildTouchControls();
            BuildTopBar();

            if (_vehicle != null)
            {
                _camera = FindObjectOfType<CameraRig.ChaseCamera>();
                _vehicle.DriftEnded += score => ShowStatus($"DRIFT +{Mathf.FloorToInt(score)}", 2f);
                _vehicle.Impact += force => ShowStatus($"IMPACT {force:0} KM/H", 1.2f);
            }
        }

        // ------------------------------------------------------------ speedo

        private void BuildSpeedometer()
        {
            const float diameter = 330f;
            Vector2 pos = new Vector2(-40f, 40f); // bottom-right (mirror handled by anchors)

            var group = UIFactory.Rect(_root, "Speedometer",
                new Vector2(1f, 0f), new Vector2(1f, 0f), pos, new Vector2(diameter, diameter));

            // Outer ring: 270 degree gauge track
            var track = UIFactory.Rect(group, "Track", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = UIFactory.Panel;
            trackImage.type = Image.Type.Filled;
            trackImage.fillMethod = Image.FillMethod.Radial360;
            trackImage.fillOrigin = 2;           // start at the bottom
            trackImage.fillClockwise = true;
            trackImage.fillAmount = 0.75f;
            trackImage.raycastTarget = false;

            // RPM sweep (inner, red-orange) - redrawn every frame
            var rpmRect = UIFactory.Rect(group, "RpmSweep",
                new Vector2(0.14f, 0.14f), new Vector2(0.86f, 0.86f), Vector2.zero, Vector2.zero);
            _rpmRing = rpmRect.gameObject.AddComponent<Image>();
            _rpmRing.color = new Color(1f, 0.24f, 0.16f, 0.9f);
            _rpmRing.type = Image.Type.Filled;
            _rpmRing.fillMethod = Image.FillMethod.Radial360;
            _rpmRing.fillOrigin = 2;
            _rpmRing.fillClockwise = true;
            _rpmRing.fillAmount = 0f;
            _rpmRing.raycastTarget = false;

            // Speed sweep (main, amber)
            var speedRect = UIFactory.Rect(group, "SpeedSweep",
                new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);
            _speedRing = speedRect.gameObject.AddComponent<Image>();
            _speedRing.color = UIFactory.Amber;
            _speedRing.type = Image.Type.Filled;
            _speedRing.fillMethod = Image.FillMethod.Radial360;
            _speedRing.fillOrigin = 2;
            _speedRing.fillClockwise = true;
            _speedRing.fillAmount = 0f;
            _speedRing.raycastTarget = false;

            _speedText = UIFactory.AnchoredLabel(group, "Speed", "0", 96, TextAnchor.MiddleCenter,
                UIFactory.Signal, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f),
                Vector2.zero, new Vector2(260f, 110f), FontStyle.Bold);

            _unitLabel = UIFactory.AnchoredLabel(group, "Unit", Core.Localization.Get("hud.speed"), 24,
                TextAnchor.UpperCenter, UIFactory.Dim,
                new Vector2(0.5f, 0.34f), new Vector2(0.5f, 0.34f),
                Vector2.zero, new Vector2(240f, 34f));

            _gearText = UIFactory.AnchoredLabel(group, "Gear", "N", 40, TextAnchor.LowerCenter,
                UIFactory.AmberSoft, new Vector2(0.5f, 0.2f), new Vector2(0.5f, 0.2f),
                Vector2.zero, new Vector2(200f, 56f), FontStyle.Bold);

            _rpmText = UIFactory.AnchoredLabel(group, "Rpm", "0 RPM", 22, TextAnchor.LowerCenter,
                UIFactory.Dim, new Vector2(0.5f, 0.08f), new Vector2(0.5f, 0.08f),
                Vector2.zero, new Vector2(240f, 34f));
        }

        // ------------------------------------------------------------ bars

        private void BuildBars()
        {
            // Nitro + heat stack on the left edge
            var stack = UIFactory.Rect(_root, "Bars",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(430f, 140f));

            _nitroLabel = UIFactory.AnchoredLabel(stack, "NitroLabel", Core.Localization.Get("hud.nitro"), 22,
                TextAnchor.UpperLeft, UIFactory.AmberSoft,
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -4f), new Vector2(200f, 30f), FontStyle.Bold);

            _nitroFill = UIFactory.Bar(stack, "Nitro", UIFactory.Amber, UIFactory.Panel, 22f);
            var nitroBack = _nitroFill.transform.parent.GetComponent<RectTransform>();
            nitroBack.anchorMin = new Vector2(0f, 1f);
            nitroBack.anchorMax = new Vector2(0f, 1f);
            nitroBack.anchoredPosition = new Vector2(180f, -40f);
            nitroBack.sizeDelta = new Vector2(360f, 22f);

            _heatLabel = UIFactory.AnchoredLabel(stack, "HeatLabel", Core.Localization.Get("hud.heat"), 22,
                TextAnchor.UpperLeft, UIFactory.Brake,
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -74f), new Vector2(200f, 30f), FontStyle.Bold);

            _heatFill = UIFactory.Bar(stack, "Heat", UIFactory.Brake, UIFactory.Panel, 14f);
            var heatBack = _heatFill.transform.parent.GetComponent<RectTransform>();
            heatBack.anchorMin = new Vector2(0f, 1f);
            heatBack.anchorMax = new Vector2(0f, 1f);
            heatBack.anchoredPosition = new Vector2(180f, -110f);
            heatBack.sizeDelta = new Vector2(360f, 14f);

            // Drift score under the speedo
            _driftText = UIFactory.AnchoredLabel(_root, "Drift", "", 34, TextAnchor.MiddleCenter,
                UIFactory.AmberSoft, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-40f, 400f), new Vector2(520f, 60f), FontStyle.Bold);

            // Transient status line (impacts, drift banks, checkpoints)
            _statusText = UIFactory.AnchoredLabel(_root, "Status", "", 30, TextAnchor.MiddleCenter,
                UIFactory.Signal, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -150f), new Vector2(900f, 60f), FontStyle.Bold);
            _statusText.gameObject.SetActive(false);
        }

        private void BuildTopBar()
        {
            var bar = UIFactory.Rect(_root, "TopBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(900f, 96f));

            _statusText = _statusText; // keep reference

            var missionLabel = UIFactory.AnchoredLabel(bar, "Mission", "FREE DRIVE", 26, TextAnchor.MiddleCenter,
                UIFactory.Dim, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(900f, 40f), FontStyle.Bold);

            _heatText = missionLabel;

            // Right cluster: camera + pause
            var cameraButton = UIFactory.RoundButton(_root, "CameraBtn", "CAM", 96f,
                new Color(0.11f, 0.12f, 0.14f, 0.85f), UIFactory.Signal, 24f);
            Place(cameraButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-140f, -70f));
            cameraButton.StateChanged += pressed =>
            {
                if (!pressed) return;
                if (_camera == null) _camera = FindObjectOfType<CameraRig.ChaseCamera>();
                if (_camera != null) _camera.CycleMode();
            };

            var pauseButton = UIFactory.RoundButton(_root, "PauseBtn", "II", 96f,
                new Color(0.11f, 0.12f, 0.14f, 0.85f), UIFactory.Signal, 30f);
            Place(pauseButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -70f));
            pauseButton.StateChanged += pressed =>
            {
                if (!pressed) return;
                var bootstrap = Core.GameBootstrap.Instance;
                if (bootstrap != null && bootstrap.Game != null) bootstrap.Game.TogglePause();
            };
        }

        private void BuildTouchControls()
        {
            Controls = _root.gameObject.AddComponent<TouchControls>();

            // Left: steering pads
            Controls.SteerLeft = UIFactory.RoundButton(_root, "SteerLeft", "<", 168f,
                new Color(0.1f, 0.11f, 0.13f, 0.72f), UIFactory.Signal, 54f);
            Place(Controls.SteerLeft.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(150f, 120f));

            Controls.SteerRight = UIFactory.RoundButton(_root, "SteerRight", ">", 168f,
                new Color(0.1f, 0.11f, 0.13f, 0.72f), UIFactory.Signal, 54f);
            Place(Controls.SteerRight.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(350f, 120f));

            // Handbrake / drift between the pads
            Controls.Handbrake = UIFactory.RoundButton(_root, "Handbrake", "DRIFT", 112f,
                new Color(0.89f, 0.23f, 0.18f, 0.75f), UIFactory.Signal, 24f);
            Place(Controls.Handbrake.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(250f, 300f));

            // Right: brake + throttle pedals
            Controls.Brake = UIFactory.RoundButton(_root, "Brake", "BRAKE", 168f,
                new Color(0.89f, 0.23f, 0.18f, 0.8f), UIFactory.Signal, 26f);
            Place(Controls.Brake.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-350f, 120f));

            Controls.Throttle = UIFactory.RoundButton(_root, "Throttle", "GAS", 196f,
                new Color(1f, 0.48f, 0.09f, 0.85f), UIFactory.AspaltColor, 30f);
            Place(Controls.Throttle.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-140f, 130f));

            // Nitro above the throttle
            Controls.Nitro = UIFactory.RoundButton(_root, "NitroBtn", "N2O", 132f,
                new Color(0.2f, 0.62f, 0.95f, 0.85f), UIFactory.Signal, 28f);
            Place(Controls.Nitro.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-150f, 330f));
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 offset)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.anchoredPosition = offset;
        }

        // ------------------------------------------------------------ runtime

        private void Update()
        {
            var bootstrap = Core.GameBootstrap.Instance;
            bool driving = bootstrap == null || bootstrap.Game == null || bootstrap.Game.IsDriving;

            UIFactory.Show(_root.gameObject, driving);
            if (!driving || _vehicle == null) return;

            // Speed + rpm rings
            float speed01 = Mathf.Clamp01(_vehicle.SpeedKmh / Mathf.Max(40f, _vehicle.Data.topSpeedKmh));
            float rpm01 = Mathf.InverseLerp(_vehicle.Data.idleRpm, _vehicle.Data.redlineRpm, _vehicle.Rpm);

            _shownSpeed = Mathf.Lerp(_shownSpeed, _vehicle.SpeedKmh, Time.deltaTime * 8f);
            UIFactory.SetFill(_speedRing, speed01 * 0.75f);
            UIFactory.SetFill(_rpmRing, rpm01 * 0.75f);

            UIFactory.SetText(_speedText, Mathf.RoundToInt(_shownSpeed).ToString());
            UIFactory.SetText(_gearText, _vehicle.Gear.ToString());
            UIFactory.SetText(_rpmText, $"{Mathf.RoundToInt(_vehicle.Rpm):0} RPM");

            // Redline warning
            _speedRing.color = rpm01 > 0.92f
                ? Color.Lerp(UIFactory.Amber, UIFactory.Brake, (rpm01 - 0.92f) / 0.08f)
                : UIFactory.Amber;

            UIFactory.SetFill(_nitroFill, _vehicle.Nitro != null ? _vehicle.Nitro.Normalized : 0f);

            var police = Police.PoliceSystem.Instance;
            UIFactory.SetFill(_heatFill, police != null ? police.Heat / 100f : 0f);

            UIFactory.SetText(_driftText, _vehicle.CurrentDriftScore > 1f
                ? $"{Core.Localization.Get("hud.drift")}  {Mathf.FloorToInt(_vehicle.CurrentDriftScore)}"
                : string.Empty);

            string mode = _camera != null ? _camera.Mode.ToString().ToUpperInvariant() : "CHASE";
            UIFactory.SetText(_heatText, $"{mode}  |  {_vehicle.SpeedKmh:0} KM/H");
        }

        private float _statusTimer;

        private void ShowStatus(string message, float seconds)
        {
            if (_statusText == null) return;
            _statusText.text = message;
            _statusText.gameObject.SetActive(true);
            _statusTimer = seconds;
        }

        private void LateUpdate()
        {
            if (_statusTimer <= 0f) return;
            _statusTimer -= Time.deltaTime;
            if (_statusTimer <= 0f && _statusText != null) _statusText.gameObject.SetActive(false);
        }

        public void SetMissionLabel(string text)
        {
            if (_heatText != null) _heatText.text = text;
        }

        /// <summary>Re-applies localized captions after a language switch.</summary>
        public void RefreshLanguage()
        {
            if (_unitLabel != null) UIFactory.SetText(_unitLabel, Core.Localization.Get("hud.speed"));
            if (_nitroLabel != null) UIFactory.SetText(_nitroLabel, Core.Localization.Get("hud.nitro"));
            if (_heatLabel != null) UIFactory.SetText(_heatLabel, Core.Localization.Get("hud.heat"));
        }

        /// <summary>Transient centre-screen message (upgrades, rewards, warnings).</summary>
        public void ShowToast(string message, Color color)
        {
            if (_statusText == null) return;
            _statusText.text = message;
            _statusText.color = color;
            _statusText.gameObject.SetActive(true);
            _statusTimer = 1.8f;
        }
    }
}
