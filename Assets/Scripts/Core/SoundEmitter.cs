using System;
using UnityEngine;

namespace CheckoutDay6
{
    public enum SoundCategory
    {
        PlayerFootstep,
        PlayerDoorOrProp,
        PlayerHiding,
        ElectricalSabotage,
        InspectorGunshot,
        InfectedNoise
    }

    public struct SoundEvent
    {
        public Vector3 Position;
        public float Radius;
        public SoundCategory Category;
        public GameObject Source;
        public float Timestamp;
    }

    /// <summary>
    /// Global acoustic propagation bus used by stealth mechanics and enemy hearing.
    /// </summary>
    public static class SoundEmitter
    {
        public static event Action<SoundEvent> OnSoundEmitted;
        public static float LastPlayerNoiseLevel { get; private set; }
        public static float LastPlayerNoiseTime { get; private set; }

        public static void Emit(Vector3 position, float radius, SoundCategory category, GameObject source = null)
        {
            if (radius <= 0.05f) return;

            if (category == SoundCategory.PlayerFootstep ||
                category == SoundCategory.PlayerDoorOrProp ||
                category == SoundCategory.PlayerHiding)
            {
                LastPlayerNoiseLevel = Mathf.Clamp01(radius / 16f);
                LastPlayerNoiseTime = Time.time;
            }

            var evt = new SoundEvent
            {
                Position = position,
                Radius = radius,
                Category = category,
                Source = source,
                Timestamp = Time.time
            };

            OnSoundEmitted?.Invoke(evt);
        }

        public static float GetCurrentNoiseGauge()
        {
            float dt = Time.time - LastPlayerNoiseTime;
            return Mathf.Clamp01(LastPlayerNoiseLevel * Mathf.Exp(-dt * 2.5f));
        }
    }
}
