using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Building blocks for the generated night-slice scene: box meshes whose UVs are in
    /// metres (so one material tiles the same on every wall), PBR materials made from the
    /// Poly Haven texture sets, and placement of Poly Haven props by their real bounds.
    /// </summary>
    internal static class SliceKit
    {
        public const string ArtDir = "Assets/Art/NightSlice";
        public const string TexDir = "Assets/ThirdParty/PolyHavenTextures";
        public const string PropDir = "Assets/ThirdParty/PolyHaven";

        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        private static readonly List<Mesh> NewMeshes = new List<Mesh>();
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();

        public static void Begin()
        {
            MeshCache.Clear();
            NewMeshes.Clear();
            MatCache.Clear();
            Directory.CreateDirectory(ArtDir + "/Materials");
            AssetDatabase.Refresh();
        }

        /// <summary>Adds a mesh made elsewhere to the shared mesh asset.</summary>
        public static Mesh Register(Mesh m)
        {
            NewMeshes.Add(m);
            return m;
        }

        /// <summary>Writes every generated mesh into one asset so the scene file stays small.</summary>
        public static void SaveMeshes()
        {
            string path = ArtDir + "/NightSlice_Meshes.asset";
            AssetDatabase.DeleteAsset(path);
            if (NewMeshes.Count == 0) return;
            AssetDatabase.CreateAsset(NewMeshes[0], path);
            for (int i = 1; i < NewMeshes.Count; i++) AssetDatabase.AddObjectToAsset(NewMeshes[i], path);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>
        /// Box centred on its origin with UVs measured in metres. With <paramref name="split"/>
        /// the +Z face, the -Z face and everything else are three sub-meshes, so a wall can
        /// have a different finish on each side.
        /// </summary>
        public static Mesh Box(Vector3 size, bool split = false)
        {
            string key = $"{size.x:F3}_{size.y:F3}_{size.z:F3}_{split}";
            if (MeshCache.TryGetValue(key, out var cached)) return cached;
            var m = BuildBox(size, split, Vector3.zero);
            m.name = "Box_" + key;
            MeshCache[key] = m;
            NewMeshes.Add(m);
            return m;
        }

        /// <summary>Box whose UVs follow world position, so neighbouring slabs tile seamlessly.</summary>
        public static Mesh WorldBox(Vector3 size, Vector3 worldCenter)
        {
            var m = BuildBox(size, false, worldCenter);
            m.name = $"Slab_{worldCenter.x:F2}_{worldCenter.y:F2}_{worldCenter.z:F2}";
            NewMeshes.Add(m);
            return m;
        }

        private static Mesh BuildBox(Vector3 s, bool split, Vector3 uvWorldOffset)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
            Vector3 h = s * 0.5f;

            // For an outward normal n the face axes satisfy V x U = n (Unity winds clockwise).
            void Face(Vector3 n, Vector3 u, Vector3 v, int sub)
            {
                float lu = Mathf.Abs(Vector3.Dot(u, s)), lv = Mathf.Abs(Vector3.Dot(v, s));
                Vector3 c = Vector3.Scale(n, h);
                Vector3 o = c - u * (lu * 0.5f) - v * (lv * 0.5f);
                int i0 = verts.Count;
                Vector3[] p = { o, o + u * lu, o + u * lu + v * lv, o + v * lv };
                foreach (var q in p)
                {
                    verts.Add(q);
                    normals.Add(n);
                    Vector3 w = q + uvWorldOffset;
                    uvs.Add(new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)));
                }
                var t = tris[split ? sub : 0];
                t.Add(i0); t.Add(i0 + 3); t.Add(i0 + 2);
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 1);
            }

            Face(Vector3.forward, Vector3.left, Vector3.up, 0);
            Face(Vector3.back, Vector3.right, Vector3.up, 1);
            Face(Vector3.right, Vector3.forward, Vector3.up, 2);
            Face(Vector3.left, Vector3.back, Vector3.up, 2);
            Face(Vector3.up, Vector3.right, Vector3.forward, 2);
            Face(Vector3.down, Vector3.right, Vector3.back, 2);

            var m = new Mesh();
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            if (split)
            {
                m.subMeshCount = 3;
                for (int i = 0; i < 3; i++) m.SetTriangles(tris[i], i);
            }
            else
            {
                m.SetTriangles(tris[0], 0);
            }
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        public static GameObject Piece(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = Box(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public static GameObject Cylinder(string name, Transform parent, Vector3 localPos, float diameter, float height, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            // Unity's built-in cylinder is 1 wide and 2 tall.
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static void MarkStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
        }

        // ------------------------------------------------------------------ materials

        private static Material GetOrCreate(string name)
        {
            if (MatCache.TryGetValue(name, out var cached)) return cached;
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = shader;
            }
            MatCache[name] = m;
            return m;
        }

        /// <summary>PBR material from a Poly Haven texture set; UVs are metres, so tiling is 1 / size.</summary>
        public static Material Textured(string name, string texId, float metresPerTile, Color tint, float smoothness, float normalStrength = 1f)
        {
            var m = GetOrCreate(name);
            // A few sets come in several colours and name the first one differently.
            var diff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texId}/{texId}_diff_1k.jpg")
                       ?? AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{texId}/{texId}_coll1_1k.jpg");
            string norPath = $"{TexDir}/{texId}/{texId}_nor_gl_1k.jpg";
            var imp = AssetImporter.GetAtPath(norPath) as TextureImporter;
            if (imp != null && imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(norPath);
            if (diff == null) Debug.LogError("[NightSlice] missing texture " + texId);

            m.SetTexture("_BaseMap", diff);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", nor);
            m.SetFloat("_BumpScale", normalStrength);
            if (nor != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            float tile = 1f / Mathf.Max(0.01f, metresPerTile);
            m.SetTextureScale("_BaseMap", new Vector2(tile, tile));
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Plain(string name, Color color, float smoothness, float metallic = 0f)
        {
            var m = GetOrCreate(name);
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Emissive(string name, Color baseColor, Color emission)
        {
            var m = Plain(name, baseColor, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Transparent(string name, Color color, float smoothness, Texture2D map = null)
        {
            var m = Plain(name, color, smoothness);
            m.SetTexture("_BaseMap", map);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Unlit(string name, Color color)
        {
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ props

        /// <summary>
        /// Places a Poly Haven model so the bottom centre of its real bounds sits on
        /// <paramref name="floorPoint"/>, whatever the model's own pivot is. Returns a root
        /// object (optionally with a fitted box collider) whose +Z is the model's +Z.
        /// </summary>
        public static GameObject Prop(string id, Transform parent, Vector3 floorPoint, float yaw, float scale = 1f, bool collider = true, string child = null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/{id}/{id}_1k.fbx");
            if (prefab == null)
            {
                Debug.LogError("[NightSlice] missing prop " + id);
                return new GameObject("Missing_" + id);
            }

            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.transform.position = Vector3.zero;
            // Keep the importer's own root rotation: Blender-authored models carry their axis fix there.
            model.transform.rotation = prefab.transform.rotation;
            model.transform.localScale = prefab.transform.localScale * scale;

            if (!string.IsNullOrEmpty(child))
            {
                // Keep only one named part of a multi-part model.
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                    if (!r.name.EndsWith(child)) r.enabled = false;
            }

            Bounds b = WorldBounds(model);
            var root = new GameObject("Prop_" + id);
            root.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            model.transform.SetParent(root.transform, true);
            if (collider)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, b.size.y * 0.5f, 0f);
                box.size = b.size;
            }
            root.transform.SetParent(parent, false);
            root.transform.position = floorPoint;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return root;
        }

        public static Bounds WorldBounds(GameObject go)
        {
            bool any = false;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
