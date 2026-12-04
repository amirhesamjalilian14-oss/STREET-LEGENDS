using System;
using UnityEngine;

namespace StreetLegends.Vehicle
{
    /// <summary>
    /// Nitrous oxide overlay: consumes a tank, multiplies engine force and raises the
    /// redline for the duration of the boost. Refills by driving clean (no collisions).
    /// </summary>
    public sealed class NitroSystem : MonoBehaviour
    {
        public float Capacity { get; private set; } = 100f;
        public float Amount { get; private set; }
        public float Normalized => Capacity <= 0f ? 0f : Mathf.Clamp01(Amount / Capacity);
        public bool IsActive { get; private set; }

        public event Action<float> AmountChanged;   // 0..1
        public event Action Activated;
        public event Action Deactivated;

        private VehicleData _data;
        private bool _locked;

        public void Configure(VehicleData data)
        {
            _data = data;
            Capacity = data.EffectiveNitroCapacity;
            Amount = Capacity;
            AmountChanged?.Invoke(Normalized);
        }

        private void Update()
        {
            if (_data == null || _locked) return;

            bool wantBoost = VehicleInputState.Nitro && Amount > 1f;
            if (wantBoost != IsActive)
            {
                IsActive = wantBoost;
                if (wantBoost) Activated?.Invoke();
                else Deactivated?.Invoke();
            }

            if (IsActive)
            {
                Amount = Mathf.Max(0f, Amount - _data.nitroBurnPerSecond * Time.deltaTime);
            }
            else
            {
                Amount = Mathf.Min(Capacity, Amount + _data.nitroRegenPerSecond * Time.deltaTime);
            }

            AmountChanged?.Invoke(Normalized);
        }

        /// <summary>Collision damage vents nitro instead of damaging the car body (arcade rule).</summary>
        public void Vent(float fraction)
        {
            Amount = Mathf.Max(0f, Amount - Capacity * Mathf.Clamp01(fraction));
            AmountChanged?.Invoke(Normalized);
        }

        public void Refill(float fraction = 1f)
        {
            Amount = Mathf.Min(Capacity, Amount + Capacity * Mathf.Clamp01(fraction));
            AmountChanged?.Invoke(Normalized);
        }

        /// <summary>Temporary lock used by the garage preview.</summary>
        public void SetLocked(bool locked) => _locked = locked;

        /// <summary>Force multiplier applied by the controller while boosting.</summary>
        public float BoostMultiplier => IsActive && _data != null ? _data.nitroBoostMultiplier : 1f;
    }
}
