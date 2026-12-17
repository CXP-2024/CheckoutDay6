using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Ensures 3D doorway TextMesh signage renders crisp Chinese characters at runtime
    /// with proper depth testing (no bleed-through walls) and backface culling (no mirrored text).
    /// </summary>
    [RequireComponent(typeof(TextMesh))]
    public class WorldSignLabel : MonoBehaviour
    {
        public string ChineseLabel = "";
        public Material SignShaderTemplate;
        /// <summary>The face the building's plates are engraved in. Without it, whatever the machine has.</summary>
        public Font SignFont;

        private static Font _sharedOsFont;
        private static Material _sharedDepthTestedMat;

        private void Start() => Refresh();

        /// <summary>Put up what the label says now.</summary>
        public void Refresh()
        {
            var tm = GetComponent<TextMesh>();
            if (tm == null) return;

            if (_sharedOsFont == null && SignFont != null) _sharedOsFont = SignFont;
            if (_sharedOsFont == null)
            {
                try
                {
                    _sharedOsFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 36);
                }
                catch
                {
                    _sharedOsFont = null;
                }
            }

            if (_sharedOsFont != null)
            {
                tm.font = _sharedOsFont;
                if (!string.IsNullOrEmpty(ChineseLabel))
                    tm.text = ChineseLabel;

                if (_sharedDepthTestedMat == null)
                {
                    if (SignShaderTemplate != null)
                    {
                        _sharedDepthTestedMat = new Material(SignShaderTemplate);
                        _sharedDepthTestedMat.mainTexture = _sharedOsFont.material.mainTexture;
                        _sharedDepthTestedMat.SetColor("_Color", Color.white);
                    }
                    else
                    {
                        Shader depthShader = Shader.Find("CheckoutDay6/WorldSignText");
                        if (depthShader != null)
                        {
                            _sharedDepthTestedMat = new Material(depthShader);
                            _sharedDepthTestedMat.mainTexture = _sharedOsFont.material.mainTexture;
                            _sharedDepthTestedMat.SetColor("_Color", Color.white);
                        }
                        else
                        {
                            _sharedDepthTestedMat = _sharedOsFont.material;
                        }
                    }
                }

                // Keep atlas texture synced if dynamic font grows
                if (_sharedDepthTestedMat != null && _sharedOsFont.material != null)
                    _sharedDepthTestedMat.mainTexture = _sharedOsFont.material.mainTexture;

                var mr = GetComponent<MeshRenderer>();
                if (mr != null && _sharedDepthTestedMat != null)
                    mr.sharedMaterial = _sharedDepthTestedMat;
            }
        }

        private void LateUpdate()
        {
            if (_sharedDepthTestedMat != null && _sharedOsFont != null && _sharedOsFont.material != null)
            {
                if (_sharedDepthTestedMat.mainTexture != _sharedOsFont.material.mainTexture)
                    _sharedDepthTestedMat.mainTexture = _sharedOsFont.material.mainTexture;
            }
        }
    }
}
