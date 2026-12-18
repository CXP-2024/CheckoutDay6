using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// The things modelled for this house by Tools/PropArt/make_props.py: one FBX of named meshes to
    /// a set, with one baked atlas. Cloth, glass and whatever glows take materials made here.
    /// </summary>
    public static partial class NightSliceBuilder
    {
        private const string MadeDir = "Assets/Art/Props";

        private static readonly Dictionary<string, GameObject> MadeSets = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Material> MadeAtlases = new Dictionary<string, Material>();
        private static Material _linen, _ticking, _blanket, _clearGlass, _vialGlass, _brownGlass, _tea, _wine, _sauce, _amber, _shadeGuest, _curtainCord;

        /// <summary>Asked for by rooms that are furnished before the new floors have their materials.</summary>
        private static void PropMaterials()
        {
            MadeSets.Clear();
            MadeAtlases.Clear();
            _linen = Cloth("BedLinen", 0.32f, new Color(0.80f, 0.76f, 0.67f), 0.9f);
            _ticking = Cloth("Ticking", 0.28f, new Color(0.60f, 0.55f, 0.44f), 1f);
            _blanket = Cloth("ArmyBlanket", 0.5f, new Color(0.25f, 0.28f, 0.2f), 1.3f);
            _curtainCord = Cloth("CurtainCord", 0.06f, new Color(0.6f, 0.44f, 0.2f), 1.4f);
            _clearGlass = SliceKit.Transparent("ClearGlass", new Color(0.75f, 0.85f, 0.85f, 0.12f), 0.96f);
            _vialGlass = SliceKit.Transparent("VialGlass", new Color(0.62f, 0.74f, 0.74f, 0.34f), 0.96f);
            _brownGlass = SliceKit.Transparent("BrownGlass", new Color(0.2f, 0.075f, 0.015f, 0.82f), 0.94f);
            _tea = SliceKit.Plain("TeaBrown", new Color(0.2f, 0.09f, 0.03f), 0.9f);
            _wine = SliceKit.Transparent("WineRed", new Color(0.16f, 0.004f, 0.012f, 0.94f), 0.92f);
            _sauce = SliceKit.Plain("SauceRed", new Color(0.2f, 0.016f, 0.01f), 0.78f);
            _amber = SliceKit.Transparent("AmpouleAmber", new Color(0.85f, 0.36f, 0.03f, 0.88f), 0.9f);
            _shadeGuest = Lampshade("GuestShade", new Color(1f, 0.72f, 0.45f) * 1.15f);
        }

        /// <summary>The linen weave in a colour of its own.</summary>
        private static Material Cloth(string name, float metres, Color dye, float weave)
        {
            var m = SliceKit.Textured(name, "rough_linen", metres, dye, 0.05f, weave);
            m.SetTexture("_BaseMap", Surface("linen_base.jpg"));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D Surface(string file, bool data = false, bool normal = false)
        {
            string path = file.StartsWith("Assets/") ? file : $"{MadeDir}/surfaces/{file}";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null)
            {
                Debug.LogError("[NightSlice] missing surface " + path);
                return null;
            }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != type || (!normal && imp.sRGBTexture == data) || imp.anisoLevel != 4)
            {
                imp.textureType = type;
                if (!normal) imp.sRGBTexture = !data;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Gives a plain material the marks of use: "worn_metal" or "worn_paint", so many metres to a tile.</summary>
        private static Material Worn(Material m, string kind, float metres, float smoothness)
        {
            m.SetTexture("_BaseMap", Surface(kind + "_base.png"));
            m.SetTexture("_BumpMap", Surface(kind + "_normal.png", true, true));
            m.SetTexture("_MetallicGlossMap", Surface(kind + "_mask.png", true));
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smoothness);
            m.SetTextureScale("_BaseMap", Vector2.one / metres);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Cloth over two wires, seen from both sides, with the light coming through it.</summary>
        private static Material Lampshade(string name, Color glow)
        {
            bool lit = glow.maxColorComponent > 0f;
            var m = lit ? SliceKit.Emissive(name, new Color(0.45f, 0.41f, 0.34f), glow) : SliceKit.Plain(name, new Color(0.72f, 0.68f, 0.6f), 0.1f);
            m.SetTexture("_BaseMap", Surface("shade_base.png"));
            m.SetTexture("_EmissionMap", lit ? Surface("shade_glow.png") : null);
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Baked(string set)
        {
            if (MadeAtlases.TryGetValue(set, out var done)) return done;
            string at = $"{MadeDir}/{set}/{set}_";
            var m = SliceKit.Plain("Made_" + set, Color.white, 1f);
            var mask = Surface(at + "mask.png", true);
            m.SetTexture("_BaseMap", Surface(at + "base.jpg"));
            m.SetTexture("_BumpMap", Surface(at + "normal.png", true, true));
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(m);
            return MadeAtlases[set] = m;
        }

        /// <summary>One mesh of a set, at a place under its parent. Without a material it takes the set's own atlas.</summary>
        private static GameObject Made(string set, string mesh, Transform parent, Vector3 localPos, Quaternion localRot, Material mat = null, string name = null)
        {
            if (!MadeSets.TryGetValue(set, out var fbx))
            {
                string path = $"{MadeDir}/{set}/{set}.fbx";
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp != null && imp.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    imp.importAnimation = imp.importCameras = imp.importLights = imp.isReadable = false;
                    imp.animationType = ModelImporterAnimationType.None;
                    imp.materialImportMode = ModelImporterMaterialImportMode.None;
                    imp.importNormals = ModelImporterNormals.Import;
                    imp.importTangents = ModelImporterTangents.CalculateMikk;
                    imp.SaveAndReimport();
                }
                fbx = MadeSets[set] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            MeshFilter source = null;
            if (fbx != null) foreach (var f in fbx.GetComponentsInChildren<MeshFilter>(true)) if (f.name == mesh) source = f;
            var go = new GameObject(name ?? mesh);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            if (source == null)
            {
                Debug.LogError($"[NightSlice] MISSING mesh {set}/{mesh}");
                return go;
            }
            if ((source.transform.lossyScale - Vector3.one).magnitude > 0.001f || Quaternion.Angle(source.transform.rotation, Quaternion.identity) > 0.1f)
                Report.AppendLine($"MISSING metres: {set}/{mesh} comes in at {source.transform.lossyScale} {source.transform.eulerAngles}");
            go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat != null ? mat : Baked(set);
            return go;
        }

        private static GameObject Made(string set, string mesh, Transform parent, Vector3 localPos, float yaw = 0f, Material mat = null, string name = null)
            => Made(set, mesh, parent, localPos, Quaternion.Euler(0f, yaw, 0f), mat, name);

        /// <summary>Only the shape, for something that changes into it later.</summary>
        private static Mesh MadeMesh(string set, string mesh)
        {
            foreach (var f in MadeSets[set].GetComponentsInChildren<MeshFilter>(true)) if (f.name == mesh) return f.sharedMesh;
            Debug.LogError($"[NightSlice] MISSING mesh {set}/{mesh}");
            return null;
        }

        private static GameObject NoShadow(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------------ small things on tables

        private static void Vial(Transform parent, Vector3 at, Material liquid, float scale = 1f, Quaternion? rot = null)
        {
            var v = new GameObject("Vial").transform;
            v.SetParent(parent, false);
            v.localPosition = at;
            v.localRotation = rot ?? Quaternion.identity;
            v.localScale = Vector3.one * scale;
            if (liquid != null) Made("medicine", "VialLiquid", v, Vector3.zero, 0f, liquid);
            NoShadow(Made("medicine", "VialGlass", v, Vector3.zero, 0f, _vialGlass));
            Made("medicine", "VialCap", v, Vector3.zero);
        }

        private static void Bottle(Transform parent, Vector3 at, float yaw)
        {
            Made("medicine", "BottleGlass", parent, at, yaw, _brownGlass);
            Made("medicine", "BottleTrim", parent, at, yaw);
        }

        /// <summary>The cold cabinet: door left hanging open, shelves picked nearly bare. Returns its root, at floor level.</summary>
        private static Transform ColdCabinet(Transform parent, Vector3 at)
        {
            var c = new GameObject("ColdCabinet").transform;
            c.SetParent(parent, false);
            c.position = at;
            Made("cold_cabinet", "Cabinet", c, Vector3.zero);
            var door = Child(c, "Leaf", new Vector3(0.335f, 0f, 0.255f));
            door.localRotation = Quaternion.Euler(0f, 112f, 0f);
            Made("cold_cabinet", "Door", door, Vector3.zero);
            NoShadow(Made("cold_cabinet", "DoorGlass", door, Vector3.zero, 0f, _clearGlass));
            var leaf = door.gameObject.AddComponent<BoxCollider>();
            leaf.center = new Vector3(-0.341f, 1.02f, 0.024f);
            leaf.size = new Vector3(0.676f, 1.236f, 0.05f);
            Label(c, "药品冷柜", new Vector3(0.06f, 1.735f, 0.2562f), Quaternion.Euler(0f, 180f, 0f), 0.0125f, new Color(0.42f, 0.035f, 0.03f));

            // What nobody thought worth carrying away.
            Made("medicine", "Dish", c, new Vector3(0.04f, 1.0605f, 0.10f), 4f);
            Made("medicine", "CartonBlue", c, new Vector3(-0.19f, 1.0605f, -0.02f), 12f);
            foreach (var (x, z) in new[] { (-0.20f, 0.10f), (-0.165f, 0.12f), (-0.14f, 0.07f), (-0.02f, 0.11f) }) Vial(c, new Vector3(x, 0.7405f, z), null);
            Vial(c, new Vector3(0.05f, 0.7520f, 0.14f), null, 1f, Quaternion.Euler(90f, 62f, 0f));
            Bottle(c, new Vector3(0.20f, 0.7405f, 0.02f), 200f);
            Made("medicine", "CartonRed", c, new Vector3(0.14f, 0.4355f, 0.04f), -16f);
            Made("medicine", "CartonRed", c, new Vector3(-0.12f, 0.4355f, -0.06f), 8f);
            Made("medicine", "CartonBlue", c, new Vector3(-0.02f, 0.4755f, 0.12f), Quaternion.Euler(0f, 35f, 90f));
            return c;
        }

        // ------------------------------------------------------------------ what hangs at a window

        /// <summary>A rod and two curtains. The gap says how far they are drawn: nearly nothing is shut.</summary>
        private static GameObject Curtains(float x, float z, float yaw, float gap)
        {
            var root = new GameObject("Curtains").transform;
            root.SetParent(_props, false);
            root.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
            // Clear of the rail along the top of the panelling.
            const float off = 0.115f;
            Made("curtains", "CurtainRod", root, new Vector3(0f, 0f, off), 0f, _brass);
            var (mesh, width, rings) = gap < 0.2f ? ("CurtainShut", 0.80f, 10) : gap < 0.9f ? ("CurtainHalf", 0.46f, 7) : ("CurtainNarrow", 0.30f, 5);
            foreach (float s in new[] { -1f, 1f })
            {
                // Drawn shut, they overlap by a fold.
                float mid = s * (gap < 0.2f ? width * 0.5f - 0.035f : (gap + width) * 0.5f);
                var side = Child(root, "Curtain", new Vector3(mid, 0f, off + (gap < 0.2f && s > 0f ? 0.03f : 0f)));
                // Both are held back away from the middle of the window.
                side.localScale = new Vector3(s, 1f, 1f);
                Made("curtains", mesh, side, Vector3.zero, 0f, _velvet);
                if (gap >= 0.2f) Made("curtains", mesh + "Tie", side, Vector3.zero, 0f, _curtainCord);
                for (int i = 0; i < rings; i++) Made("curtains", "CurtainRing", side, new Vector3((i + 0.5f) / rings * width - width * 0.5f, 0f, 0f), 12f - i * 5f, _brass);
            }
            return root.gameObject;
        }

        // ------------------------------------------------------------------ switches

        /// <summary>Six knife switches on a board, over the doors of the breaker box. The second is circuit two.</summary>
        private static void SwitchBoard(Transform parent, Vector3 middle)
        {
            var b = new GameObject("SwitchBoard").transform;
            b.SetParent(parent, false);
            b.SetPositionAndRotation(middle, Quaternion.Euler(0f, 180f, 0f));
            Made("fittings", "SwitchBoard", b, Vector3.zero);
            for (int i = 0; i < 6; i++)
            {
                // Seen from the front the first is on the left.
                var at = new Vector3(0.35f - i * 0.14f, 0.022f, 0.022f);
                Made("fittings", "SwitchBase", b, at);
                // The fifth has been thrown: whatever it fed is gone.
                Made("fittings", i == 1 ? "SwitchRed" : "SwitchBlack", b, at + new Vector3(0f, -0.066f, 0.046f), Quaternion.Euler(i == 4 ? 58f : 0f, 0f, 0f));
            }
        }
    }
}
