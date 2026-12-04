using System;
using UnityEngine;
using StreetLegends.Core;

namespace StreetLegends.Weather
{
    public enum WeatherPreset
    {
        Sunny,
        Overcast,
        Rain,
        Fog,
        Night
    }

    /// <summary>
    /// Environment controller: time of day, sky/ambient grading, fog and rain.
    ///
    /// Mobile rules:
    ///  - no real-time shadows after dusk except one directional key light
    ///  - rain is a single looped ParticleSystem following the camera
    ///  - fog does double duty as the draw distance limiter
    ///  - headlights are enabled only at night / in rain
    /// </summary>
    public sealed class WeatherSystem : MonoBehaviour
    {
        public static WeatherSystem Instance { get; private set; }

        [Header("References (assigned on build)")]
        public Light KeyLight;

        [Header("Time of day")]
        [Range(0f, 24f)] public float TimeOfDay = 14f;
        public float DayLengthMinutes = 12f;
        public bool CycleEnabled = true;

        [Header("Current preset")]
        public WeatherPreset Preset = WeatherPreset.Sunny;

        public event Action<WeatherPreset> PresetChanged;

        private ParticleSystem _rain;
        private Material _skybox;
        private float _fogTarget = 0.0035f;
        private float _targetIntensity = 1.15f;
        private Color _targetAmbient = new Color(0.212f, 0.227f, 0.259f);
        private Light _headlights;

        public static void Initialize(Transform root)
        {
            if (Instance != null) return;
            var go = new GameObject("WeatherSystemRuntime");
            go.transform.SetParent(root, false);
            var system = go.AddComponent<WeatherSystem>();
            system.Build();
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Build()
        {
            // Key light comes from the scene (or is created when the scene has none).
            var sceneLight = FindObjectOfType<Light>();
            KeyLight = sceneLight != null && sceneLight.type == LightType.Directional
                ? sceneLight
                : CreateKeyLight();

            _skybox = RenderSettings.skybox;
            CreateRain();
            ApplyPreset(Preset);
        }

        private static Light CreateKeyLight()
        {
            var go = new GameObject("KeyLight");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.949f, 0.863f);
            light.shadows = LightShadows.Soft;
            return light;
        }

        private void CreateRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            _rain = go.AddComponent<ParticleSystem>();

            var main = _rain.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.startLifetime = 1.6f;
            main.startSpeed = 22f;
            main.startSize = 0.045f;
            main.gravityModifier = 1.6f;
            main.startColor = new Color(0.72f, 0.8f, 0.92f, 0.75f);

            var emission = _rain.emission;
            emission.rateOverTime = 340f;

            var shape = _rain.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(46f, 1f, 46f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                var mat = new Material(shader) { name = "SL_RainDrop" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.75f, 0.83f, 0.95f, 0.7f));
                renderer.sharedMaterial = mat;
            }
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            _rain.Stop();
        }

        private void Update()
        {
            var bootstrap = GameBootstrap.Instance;
            bool paused = bootstrap != null && bootstrap.Game != null && bootstrap.Game.IsPaused;

            if (CycleEnabled && !paused)
            {
                TimeOfDay = Mathf.Repeat(TimeOfDay + Time.deltaTime * (24f / (60f * DayLengthMinutes)), 24f);
            }

            UpdateLighting();

            if (_rain != null && _rain.transform != null)
            {
                var cam = Camera.main;
                if (cam != null) _rain.transform.position = cam.transform.position + Vector3.up * 18f;
            }
        }

        private void UpdateLighting()
        {
            if (KeyLight == null) return;

            // Sun angle: 6:00 sunrise, 18:00 sunset.
            float sunT = Mathf.InverseLerp(5f, 19f, TimeOfDay);
            float elevation = Mathf.Sin(sunT * Mathf.PI);
            float azimuth = Mathf.Lerp(-120f, 120f, sunT);

            KeyLight.transform.rotation = Quaternion.Euler(elevation * 70f - 4f, azimuth, 0f);

            bool night = TimeOfDay < 6f || TimeOfDay > 19.2f;
            float daylight = Mathf.Clamp01(elevation * 1.6f);

            float targetIntensity = night ? 0.12f : Mathf.Lerp(0.25f, 1.2f, daylight);
            if (Preset == WeatherPreset.Overcast || Preset == WeatherPreset.Rain) targetIntensity *= 0.55f;

            KeyLight.intensity = Mathf.Lerp(KeyLight.intensity, targetIntensity, Time.deltaTime * 1.5f);

            Color warm = new Color(1f, 0.62f, 0.34f);
            Color noon = new Color(1f, 0.96f, 0.9f);
            Color moon = new Color(0.45f, 0.55f, 0.8f);
            KeyLight.color = night
                ? Color.Lerp(KeyLight.color, moon, Time.deltaTime)
                : Color.Lerp(KeyLight.color, Color.Lerp(warm, noon, daylight), Time.deltaTime * 2f);

            // Ambient + fog grading
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, _fogTarget, Time.deltaTime * 0.8f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fog = true;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor,
                night ? new Color(0.03f, 0.035f, 0.05f)
                      : (Preset == WeatherPreset.Rain ? new Color(0.35f, 0.37f, 0.4f) : new Color(0.62f, 0.68f, 0.75f)),
                Time.deltaTime * 0.8f);

            RenderSettings.ambientIntensity = Mathf.Lerp(RenderSettings.ambientIntensity,
                night ? 0.25f : 1f, Time.deltaTime);

            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight,
                night ? new Color(0.08f, 0.1f, 0.16f) : new Color(0.42f, 0.45f, 0.5f),
                Time.deltaTime * 0.8f);

            SetHeadlights(night || Preset == WeatherPreset.Rain || Preset == WeatherPreset.Fog);
        }

        private void SetHeadlights(bool on)
        {
            var bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || bootstrap.Player == null) return;

            if (_headlights == null)
            {
                var found = bootstrap.Player.transform.Find("Headlights");
                if (found != null) _headlights = found.GetComponent<Light>();
            }

            if (_headlights != null)
                _headlights.intensity = Mathf.Lerp(_headlights.intensity, on ? 3.4f : 0f, Time.deltaTime * 3f);
        }

        public void ApplyPreset(WeatherPreset preset)
        {
            Preset = preset;

            switch (preset)
            {
                case WeatherPreset.Sunny:
                    _fogTarget = 0.0028f;
                    if (_rain != null) _rain.Stop();
                    TimeOfDay = 14f;
                    break;

                case WeatherPreset.Overcast:
                    _fogTarget = 0.005f;
                    if (_rain != null) _rain.Stop();
                    break;

                case WeatherPreset.Rain:
                    _fogTarget = 0.009f;
                    if (_rain != null) _rain.Play();
                    break;

                case WeatherPreset.Fog:
                    _fogTarget = 0.022f;
                    if (_rain != null) _rain.Stop();
                    break;

                case WeatherPreset.Night:
                    _fogTarget = 0.006f;
                    if (_rain != null) _rain.Stop();
                    TimeOfDay = 21.5f;
                    break;
            }

            PresetChanged?.Invoke(preset);
        }

        public void CyclePreset()
        {
            ApplyPreset((WeatherPreset)(((int)Preset + 1) % Enum.GetValues(typeof(WeatherPreset)).Length));
        }

        /// <summary>Used by the settings screen (0..24).</summary>
        public void SetTimeOfDay(float hour)
        {
            TimeOfDay = Mathf.Clamp(hour, 0f, 24f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
