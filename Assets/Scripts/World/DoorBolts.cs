using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>The motor bolts of the front door, drawn one after the other.</summary>
    public class DoorBolts : MonoBehaviour
    {
        public Transform[] Rods;
        /// <summary>How far each one goes, in its parent's axes.</summary>
        public Vector3[] Travel;

        private Vector3[] _rest;

        private void Awake()
        {
            _rest = new Vector3[Rods.Length];
            for (int i = 0; i < Rods.Length; i++) _rest[i] = Rods[i].localPosition;
        }

        private void Start()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.Story.BoltsDrawn || gm.Story.DoorForced) Show(1f);
            else if (gm.Story.FrontBolts > 0) Show(Broken(gm.Story.FrontBolts));
        }

        /// <summary>So many of them forced back out of their keeps.</summary>
        public float Broken(int count) => Rods.Length > 0 ? Mathf.Clamp01((float)count / Rods.Length) : 1f;

        /// <param name="drawn">0 = home, 1 = all of them out of the way.</param>
        public void Show(float drawn)
        {
            for (int i = 0; i < Rods.Length; i++)
            {
                float k = Mathf.Clamp01(drawn * Rods.Length - i);
                Rods[i].localPosition = _rest[i] + Travel[i] * Mathf.SmoothStep(0f, 1f, k);
            }
        }
    }
}
