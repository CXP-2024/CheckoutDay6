using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>Unsteady lamp: flickers the light and the emissive shade together.</summary>
    public class FlickerLight : MonoBehaviour
    {
        public Light Target;
        public Renderer Shade;
        public Color EmissionColor = Color.white;
        public float BaseIntensity = 1f;
        [Range(0f, 1f)] public float Instability = 0.5f;

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock _block;
        private float _seed;
        private float _dropUntil;

        private void Awake()
        {
            _seed = Random.value * 100f;
            _block = new MaterialPropertyBlock();
        }

        private void Update()
        {
            float t = Time.time;
            float n = Mathf.PerlinNoise(_seed, t * 9f);
            float level = 1f - Instability * 0.35f * n;
            if (t > _dropUntil && Random.value < Instability * Time.deltaTime * 0.9f)
                _dropUntil = t + Random.Range(0.05f, 0.32f);
            if (t < _dropUntil) level *= 0.08f;

            if (Target != null) Target.intensity = BaseIntensity * level;
            if (Shade != null)
            {
                _block.SetColor(EmissionId, EmissionColor * level);
                Shade.SetPropertyBlock(_block);
            }
        }
    }
}
