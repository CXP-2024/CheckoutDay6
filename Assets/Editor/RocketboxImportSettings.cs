using UnityEditor;
using UnityEngine;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Import rules for the Microsoft Rocketbox characters under Assets/ThirdParty/Rocketbox.
    /// Scoped to that folder only, so no other model or texture in the project is affected.
    /// Adapted from the library's own FixRocketboxMaxImport.cs for URP and Humanoid rigs.
    /// </summary>
    public class RocketboxImportSettings : AssetPostprocessor
    {
        public const string Root = "Assets/ThirdParty/Rocketbox/";

        private bool InScope => assetPath.Replace('\\', '/').StartsWith(Root);

        public override uint GetVersion() => 4;

        private void OnPreprocessTexture()
        {
            if (!InScope) return;
            var ti = (TextureImporter)assetImporter;
            // Source textures are 4K TGA; 2K is plenty at gameplay distances and quarters the memory.
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            string lower = assetPath.ToLowerInvariant();
            if (lower.Contains("normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.convertToNormalmap = false;
            }
            else if (lower.Contains("specular"))
            {
                ti.sRGBTexture = false;
            }
            else if (lower.Contains("opacity"))
            {
                ti.alphaIsTransparency = true;
            }
        }

        private void OnPostprocessMeshHierarchy(GameObject go)
        {
            if (!InScope) return;
            // Each character ships four LODs in one file; keep only the highest one visible.
            string n = go.name.ToLowerInvariant();
            if (n.Contains("poly") && !n.Contains("hipoly"))
                go.SetActive(false);
        }

        private void OnPostprocessMaterial(Material material)
        {
            if (!InScope) return;
            // 3ds Max exports a grey diffuse colour that Unity multiplies into the texture.
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.18f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);

            // Hair, lashes and brows sit on an "opacity" sheet; cut them out instead of blending,
            // so they sort correctly and do not shine like glass.
            if (material.name.ToLowerInvariant().Contains("opacity"))
            {
                if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
                if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 1f);
                if (material.HasProperty("_Cutoff")) material.SetFloat("_Cutoff", 0.35f);
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
        }
    }
}
