using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>What hangs off one breaker, for <see cref="PowerGrid"/> to be pointed at.</summary>
    public class PowerCircuit : MonoBehaviour
    {
        public Light[] Lights;
        public Renderer[] Glows;
        public GameObject LockLamp;
        public GameObject Emergency;
        public float RepairSeconds = 6f;
    }
}
