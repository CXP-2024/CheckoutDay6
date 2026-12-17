using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>The lamp on the roof of a car nobody sees: round and round, and gone, and round.</summary>
    public class Beacon : MonoBehaviour
    {
        public Light Light;
        public float TurnsPerSecond = 0.55f;
        private float _power = -1f;

        private void Update()
        {
            if (Light == null) return;
            if (_power < 0f) _power = Light.intensity;
            float a = Mathf.Repeat(Time.unscaledTime * TurnsPerSecond, 1f);
            transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-70f, 70f, a * 2f), 0f);
            Light.intensity = a < 0.5f ? _power * Mathf.Sin(a * 2f * Mathf.PI) : 0f;
        }
    }
}
