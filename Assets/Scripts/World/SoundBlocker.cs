using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Marks a collider that muffles sound passing through it.
    /// <see cref="Transmission"/> is the fraction of a sound's reach that survives.
    /// </summary>
    public class SoundBlocker : MonoBehaviour
    {
        [Range(0f, 1f)] public float Transmission = 0.35f;
    }
}
