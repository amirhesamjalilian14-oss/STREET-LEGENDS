using UnityEngine;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Procedural engine sound: two detuned saw oscillators (idle + load) through a
    /// low pass filter, pitched by RPM. Uses an AudioClip generated once at startup so
    /// the project ships without audio files.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class EngineAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const int ClipSamples = SampleRate * 2; // 2 seconds, looped

        private AudioSource _source;
        private VehicleController _vehicle;
        private AudioClip _clip;
        private float _phase;

        public static EngineAudio Attach(GameObject car, VehicleData data)
        {
            var go = new GameObject("EngineAudio");
            go.transform.SetParent(car.transform, false);
            var audio = go.AddComponent<EngineAudio>();
            audio._vehicle = car.GetComponent<VehicleController>();
            audio._source = go.AddComponent<AudioSource>();
            audio._source.clip = audio.BuildLoopClip();
            audio._source.loop = true;
            audio._source.volume = 0.28f;
            audio._source.playOnAwake = true;
            audio._source.spatialBlend = 0.65f;
            audio._source.minDistance = 4f;
            audio._source.maxDistance = 45f;
            audio._source.dopplerLevel = 0.4f;
            audio._source.Play();
            return audio;
        }

        private AudioClip BuildLoopClip()
        {
            var samples = new float[ClipSamples];
            // A single cycle of a saw wave, cross faded at the seam to avoid a click.
            float frequency = 90f;
            for (int i = 0; i < ClipSamples; i++)
            {
                float t = i / (float)SampleRate;
                float phase = (t * frequency) % 1f;
                float saw = 2f * phase - 1f;
                float fade = Mathf.Clamp01(Mathf.Min(i, ClipSamples - i) / 512f);
                samples[i] = Mathf.Tanh(saw * 1.4f) * fade * 0.6f;
            }

            _clip = AudioClip.Create("SL_EngineLoop", ClipSamples, 1, SampleRate, false);
            _clip.SetData(samples, 0);
            return _clip;
        }

        private void Update()
        {
            if (_source == null || _vehicle == null || _vehicle.Data == null) return;

            float rpm01 = Mathf.InverseLerp(_vehicle.Data.idleRpm, _vehicle.Data.redlineRpm, _vehicle.Rpm);
            float target = Mathf.Lerp(55f, 210f, rpm01) + _vehicle.ThrottleInput * 18f;

            _source.pitch = Mathf.Lerp(_source.pitch, target / 90f, Time.deltaTime * 8f);
            _source.volume = Mathf.Lerp(_source.volume, 0.16f + _vehicle.ThrottleInput * 0.24f, Time.deltaTime * 6f);
        }

        private void OnDestroy()
        {
            if (_clip != null) Destroy(_clip);
        }
    }
}
