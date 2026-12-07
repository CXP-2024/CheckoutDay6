using UnityEngine;
using UnityEngine.Rendering;

namespace CheckoutDay6
{
    /// <summary>
    /// Applies the scene's flat ambient light explicitly. Without baked lighting the ambient
    /// probe is not guaranteed to follow RenderSettings in a built player, which would leave
    /// unlit surfaces either pitch black or lit by the default sky.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-900)]
    public class SceneAtmosphere : MonoBehaviour
    {
        public Color Ambient = new Color(0.05f, 0.058f, 0.085f);

        private void OnEnable() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(Ambient);
            RenderSettings.ambientProbe = probe;
        }
    }
}
