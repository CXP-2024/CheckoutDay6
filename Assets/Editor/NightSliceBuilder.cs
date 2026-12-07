using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Generates Assets/Scenes/NightSlice.unity from code: one guest floor with a ring
    /// corridor, the staff dormitory, linen room, archive, pantry and a vacant guest room,
    /// lit for night, with the player, the inspector and a NavMesh baked from colliders.
    ///
    /// Menu: CheckoutDay6 > Build Night Slice Scene
    /// Batch: Unity.exe -batchmode -projectPath . -executeMethod CheckoutDay6.Editor.NightSliceBuilder.BuildBatch -ckOut DIR -quit
    ///
    /// Plan (metres, +X east, +Z north):
    ///   north rooms   z  5.2 .. 10.2   002 | 005 | 006 (open) | 008
    ///   ring corridor 2.2 wide around the core
    ///   core          x -5 .. 5, z -3 .. 3   linen room (west) | archive (east)
    ///   south rooms   z -10.2 .. -5.2  staff dorm | stairwell (sealed) | pantry
    /// </summary>
    public static class NightSliceBuilder
    {
        public const string ScenePath = "Assets/Scenes/NightSlice.unity";

        private const float T = 0.2f;        // wall thickness
        private const float H = 2.8f;        // ceiling height
        private const float DoorW = 0.95f;
        private const float DoorH = 2.04f;
        private const float Frame = 0.06f;
        private const float SillH = 0.95f;
        private const float WinH = 1.35f;
        private const float WinW = 1.1f;

        private const string AvatarDir = "Assets/ThirdParty/Rocketbox/Avatars";
        private const string AnimDir = "Assets/ThirdParty/Rocketbox/Animations";

        private class Finish
        {
            public Material Wall;
            public Material Wainscot;
            public float WainscotH = 1.0f;
            public Material Trim;
            public bool Baseboard;
            public bool Crown;
        }

        private struct Opening
        {
            public float S, W;
            public bool Window;
        }

        private static Opening DoorAt(float s, float leafWidth = DoorW) => new Opening { S = s, W = leafWidth + Frame * 2f };
        private static Opening WindowAt(float s) => new Opening { S = s, W = WinW, Window = true };

        private static Transform _geo, _props, _lights, _doors, _marks, _views;
        private static Material _cap, _trimWood, _doorWood, _furnitureWood, _brass, _darkMetal, _paper, _fabricWhite, _fabricDark, _glass, _signMat;
        private static Finish _fNone, _fCorridor, _fDorm, _fGuest, _fService, _fArchive;
        private static readonly StringBuilder Report = new StringBuilder();
        private static readonly List<NavMeshBuildMarkup> NavIgnore = new List<NavMeshBuildMarkup>();

        // ------------------------------------------------------------------ entry points

        [MenuItem("CheckoutDay6/Build Night Slice Scene")]
        public static void Build()
        {
            Report.Clear();
            NavIgnore.Clear();
            SliceKit.Begin();
            ConfigureProject();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _geo = Group("Geometry");
            _props = Group("Props");
            _lights = Group("Lights");
            _doors = Group("Doors");
            _marks = Group("Markers");
            _views = Group("DevViews");

            MakeMaterials();
            BuildShell();
            BuildDoors();
            FurnishDorm();
            FurnishLinen();
            FurnishArchive();
            FurnishPantry();
            FurnishRoom006();
            DressCorridor();
            BuildLighting();
            BuildMarkers();

            SliceKit.MarkStatic(_geo.gameObject);
            SliceKit.MarkStatic(_props.gameObject);
            SliceKit.SaveMeshes();

            var player = BuildPlayer();
            var inspector = BuildInspector();
            BuildSystems(player);
            BakeNavMesh(inspector);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[NightSlice] scene built\n" + Report);
        }

        public static void BuildBatch()
        {
            string outDir = ArgValue("-ckOut");
            try
            {
                Build();
                if (outDir != null)
                {
                    Directory.CreateDirectory(outDir);
                    RenderViews(outDir);
                }
            }
            catch (Exception e)
            {
                Report.AppendLine("EXCEPTION " + e);
                Debug.LogException(e);
            }
            if (outDir != null)
            {
                Directory.CreateDirectory(outDir);
                File.WriteAllText(Path.Combine(outDir, "build_report.txt"), Report.ToString());
            }
        }

        /// <summary>Batch entry: build the Windows player into Builds/NightSlice.</summary>
        public static void BuildPlayerBatch()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/NightSlice/CheckoutDay6.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var result = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[NightSlice] player build: {result.summary.result}, {result.summary.totalErrors} errors, {result.summary.totalSize / 1048576} MB");
            if (result.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(2);
        }

        private static string ArgValue(string flag)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static Transform Group(string name) => new GameObject(name).transform;

        private static void ConfigureProject()
        {
            PlayerSettings.runInBackground = true;
            PlayerSettings.productName = "CheckoutDay6";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

            // Shorter shadow range = sharper moonlight through the windows.
            foreach (string guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null) continue;
                asset.shadowDistance = 30f;
                EditorUtility.SetDirty(asset);
            }
        }

        // ------------------------------------------------------------------ materials

        private static void MakeMaterials()
        {
            _cap = SliceKit.Plain("Cap", new Color(0.05f, 0.05f, 0.055f), 0.05f);
            _trimWood = SliceKit.Textured("TrimWood", "walnut_veneer", 0.9f, new Color(0.42f, 0.33f, 0.27f), 0.32f, 0.6f);
            _doorWood = SliceKit.Textured("DoorWood", "wooden_panels", 1.0f, new Color(0.62f, 0.5f, 0.42f), 0.3f);
            _furnitureWood = SliceKit.Textured("FurnitureWood", "walnut_veneer", 1.2f, new Color(0.55f, 0.45f, 0.38f), 0.28f, 0.6f);
            _brass = SliceKit.Plain("Brass", new Color(0.62f, 0.5f, 0.28f), 0.62f, 0.9f);
            _darkMetal = SliceKit.Plain("DarkMetal", new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.8f);
            _paper = SliceKit.Plain("Paper", new Color(0.82f, 0.78f, 0.66f), 0.1f);
            _fabricWhite = SliceKit.Textured("FabricWhite", "white_plaster_02", 0.8f, new Color(0.8f, 0.78f, 0.74f), 0.08f, 0.5f);
            _fabricDark = SliceKit.Plain("FabricDark", new Color(0.13f, 0.17f, 0.15f), 0.1f);
            _glass = SliceKit.Transparent("WindowGlass", new Color(0.35f, 0.45f, 0.6f, 0.1f), 0.92f);
            _signMat = SignMaterial();

            var wallpaper = SliceKit.Textured("Wall_Corridor", "decrepit_wallpaper", 2.2f, new Color(0.95f, 0.9f, 0.78f), 0.12f);
            var panel = SliceKit.Textured("Wainscot", "wooden_panels", 1.0f, new Color(0.4f, 0.31f, 0.26f), 0.34f);
            var dormWall = SliceKit.Textured("Wall_Dorm", "white_plaster_02", 2.0f, new Color(0.82f, 0.82f, 0.74f), 0.1f);
            var guestWall = SliceKit.Textured("Wall_Guest", "beige_wall_001", 2.0f, new Color(0.92f, 0.84f, 0.7f), 0.12f);
            var serviceWall = SliceKit.Textured("Wall_Service", "plastered_wall_04", 2.4f, new Color(0.95f, 0.95f, 0.9f), 0.08f);
            var archiveWall = SliceKit.Textured("Wall_Archive", "beige_wall_001", 2.0f, new Color(0.66f, 0.72f, 0.66f), 0.12f);
            var archivePanel = SliceKit.Textured("Wainscot_Archive", "dark_paneled_wood", 1.2f, new Color(0.6f, 0.52f, 0.46f), 0.3f);

            _fNone = new Finish { Wall = _cap };
            _fCorridor = new Finish { Wall = wallpaper, Wainscot = panel, WainscotH = 1.0f, Trim = _trimWood, Baseboard = true, Crown = true };
            _fDorm = new Finish { Wall = dormWall, Trim = _trimWood, Baseboard = true };
            _fGuest = new Finish { Wall = guestWall, Trim = _trimWood, Baseboard = true, Crown = true };
            _fService = new Finish { Wall = serviceWall, Trim = _darkMetal, Baseboard = true };
            _fArchive = new Finish { Wall = archiveWall, Wainscot = archivePanel, WainscotH = 1.2f, Trim = _trimWood, Baseboard = true, Crown = true };
        }

        private static Material SignMaterial()
        {
            string path = SliceKit.ArtDir + "/Materials/SignText.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("CheckoutDay6/WorldSignText");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetColor("_Color", new Color(0.92f, 0.86f, 0.7f));
            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin != null && builtin.material != null) m.mainTexture = builtin.material.mainTexture;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ shell

        private static void BuildShell()
        {
            var carpet = SliceKit.Textured("Floor_Carpet", "dirty_carpet", 2.0f, new Color(0.72f, 0.3f, 0.26f), 0.06f);
            var dormFloor = SliceKit.Textured("Floor_Dorm", "wood_floor_worn", 2.0f, new Color(0.7f, 0.64f, 0.58f), 0.3f);
            var guestFloor = SliceKit.Textured("Floor_Guest", "herringbone_parquet", 1.6f, new Color(0.72f, 0.6f, 0.5f), 0.45f);
            var concrete = SliceKit.Textured("Floor_Service", "concrete_floor_worn_001", 2.5f, new Color(0.9f, 0.9f, 0.88f), 0.2f);
            var ceiling = SliceKit.Textured("Ceiling", "ceiling_interior", 2.5f, new Color(0.85f, 0.85f, 0.8f), 0.06f);

            // Floors (top at y = 0).
            Slab("Floor_Corridor_N", -7.2f, 7.2f, 3f, 5.2f, -0.2f, 0f, carpet);
            Slab("Floor_Corridor_S", -7.2f, 7.2f, -5.2f, -3f, -0.2f, 0f, carpet);
            Slab("Floor_Corridor_W", -7.2f, -5f, -3f, 3f, -0.2f, 0f, carpet);
            Slab("Floor_Corridor_E", 5f, 7.2f, -3f, 3f, -0.2f, 0f, carpet);
            Slab("Floor_Dorm", -7.2f, -2.4f, -10.2f, -5.2f, -0.2f, 0f, dormFloor);
            Slab("Floor_Pantry", 2.4f, 7.2f, -10.2f, -5.2f, -0.2f, 0f, concrete);
            Slab("Floor_Linen", -5f, 0f, -3f, 3f, -0.2f, 0f, concrete);
            Slab("Floor_Archive", 0f, 5f, -3f, 3f, -0.2f, 0f, dormFloor);
            Slab("Floor_006", 0f, 3.6f, 5.2f, 10.2f, -0.2f, 0f, guestFloor);
            // One ceiling and a dark ground plate under the sealed parts of the plan.
            Slab("Ceiling", -7.4f, 7.4f, -10.4f, 10.4f, H, H + 0.25f, ceiling, false);
            Slab("Ground", -9f, 9f, -12f, 12f, -0.45f, -0.21f, _cap, false);

            Finish N = _fNone, C = _fCorridor, D = _fDorm, G = _fGuest, S = _fService, A = _fArchive;

            // Exterior. "Left" of a wall is the side to your left walking from the first point to the second.
            Wall(-7.2f, -10.2f, -7.2f, -5.2f, N, D, true, false, WindowAt(2.5f));
            Wall(-7.2f, -5.2f, -7.2f, 5.2f, N, C, false, false, WindowAt(3.2f), WindowAt(7.2f));
            Wall(-7.2f, 5.2f, -7.2f, 10.2f, N, N, false, true);
            Wall(7.2f, -10.2f, 7.2f, -5.2f, S, N, true, false);
            Wall(7.2f, -5.2f, 7.2f, 5.2f, C, N, false, false);
            Wall(7.2f, 5.2f, 7.2f, 10.2f, N, N, false, true);
            Wall(-7.2f, -10.2f, -2.4f, -10.2f, D, N, true, false);
            Wall(-2.4f, -10.2f, 2.4f, -10.2f, N, N, false, false);
            Wall(2.4f, -10.2f, 7.2f, -10.2f, S, N, false, true);
            Wall(-7.2f, 10.2f, 0f, 10.2f, N, N, true, false);
            Wall(0f, 10.2f, 3.6f, 10.2f, N, G, false, false);
            Wall(3.6f, 10.2f, 7.2f, 10.2f, N, N, false, true);

            // Corridor / room walls.
            Wall(-7.2f, 5.2f, 0f, 5.2f, N, C, true, false, DoorAt(1.8f), DoorAt(5.4f));
            Wall(0f, 5.2f, 3.6f, 5.2f, G, C, false, false, DoorAt(1.8f));
            Wall(3.6f, 5.2f, 7.2f, 5.2f, N, C, false, true, DoorAt(1.8f));
            Wall(0f, 5.2f, 0f, 10.2f, N, G, true, true);
            Wall(3.6f, 5.2f, 3.6f, 10.2f, G, N, true, true);

            Wall(-7.2f, -5.2f, -2.4f, -5.2f, C, D, true, false, DoorAt(2.4f));
            Wall(-2.4f, -5.2f, 2.4f, -5.2f, C, N, false, false, DoorAt(2.4f, 1.2f));
            Wall(2.4f, -5.2f, 7.2f, -5.2f, C, S, false, true, DoorAt(2.4f));
            Wall(-2.4f, -10.2f, -2.4f, -5.2f, D, N, true, true);
            Wall(2.4f, -10.2f, 2.4f, -5.2f, N, S, true, true);

            // Core.
            Wall(-5f, 3f, 0f, 3f, C, S, true, false, DoorAt(2.5f));
            Wall(0f, 3f, 5f, 3f, C, A, false, true);
            Wall(-5f, -3f, 0f, -3f, S, C, true, false);
            Wall(0f, -3f, 5f, -3f, A, C, false, true);
            Wall(-5f, -3f, -5f, 3f, C, S, true, true);
            Wall(5f, -3f, 5f, 3f, A, C, true, true, DoorAt(3f));
            Wall(0f, -3f, 0f, 3f, S, A, true, true);
        }

        private static void Slab(string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat, bool collider = true)
        {
            var size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            var center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            var go = new GameObject(name);
            go.transform.SetParent(_geo, false);
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = SliceKit.WorldBox(size, center);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>().size = size;
        }

        private static void Wall(float ax, float az, float bx, float bz, Finish left, Finish right, bool extendA, bool extendB, params Opening[] openings)
        {
            Vector3 a = new Vector3(ax, 0f, az), b = new Vector3(bx, 0f, bz);
            Vector3 dir = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            var go = new GameObject($"Wall_{ax:F1}_{az:F1}__{bx:F1}_{bz:F1}");
            go.transform.SetParent(_geo, false);
            go.transform.position = a;
            // Local +X runs along the wall, local +Z is its left side.
            go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up);

            float cursor = extendA ? -(T * 0.5f - 0.001f) : 0f;
            float end = len + (extendB ? T * 0.5f - 0.001f : 0f);
            foreach (var op in openings.OrderBy(o => o.S))
            {
                float s0 = op.S - op.W * 0.5f, s1 = op.S + op.W * 0.5f;
                if (s0 > cursor) WallPiece(go.transform, cursor, s0, 0f, H, left, right);
                if (op.Window)
                {
                    WallPiece(go.transform, s0, s1, 0f, SillH, left, right);
                    WallPiece(go.transform, s0, s1, SillH + WinH, H, left, right);
                    WindowFrame(go.transform, op.S);
                }
                else
                {
                    WallPiece(go.transform, s0, s1, DoorH + Frame, H, left, right);
                }
                cursor = s1;
            }
            if (cursor < end) WallPiece(go.transform, cursor, end, 0f, H, left, right);
        }

        private static void WallPiece(Transform wall, float x0, float x1, float y0, float y1, Finish left, Finish right)
        {
            float len = x1 - x0, h = y1 - y0;
            if (len < 0.005f || h < 0.005f) return;
            var size = new Vector3(len, h, T);
            var go = new GameObject("Piece");
            go.transform.SetParent(wall, false);
            go.transform.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = SliceKit.Box(size, true);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { left.Wall, right.Wall, _cap };
            go.AddComponent<BoxCollider>().size = size;
            go.AddComponent<SoundBlocker>().Transmission = 0.35f;

            Trim(wall, x0, x1, y0, y1, left, 1f);
            Trim(wall, x0, x1, y0, y1, right, -1f);
        }

        private static void Trim(Transform wall, float x0, float x1, float y0, float y1, Finish f, float side)
        {
            if (f == _fNone) return;
            float len = x1 - x0, mid = (x0 + x1) * 0.5f, face = T * 0.5f;
            bool wainscot = f.Wainscot != null;

            if (wainscot && y0 < f.WainscotH - 0.01f)
            {
                float top = Mathf.Min(y1, f.WainscotH);
                SliceKit.Piece("Wainscot", wall, new Vector3(mid, (y0 + top) * 0.5f, side * (face + 0.011f)), new Vector3(len, top - y0, 0.022f), f.Wainscot);
                if (y1 > f.WainscotH)
                    SliceKit.Piece("Rail", wall, new Vector3(mid, f.WainscotH + 0.025f, side * (face + 0.02f)), new Vector3(len, 0.05f, 0.04f), f.Trim);
            }
            if (f.Baseboard && y0 < 0.01f)
            {
                float depth = wainscot ? 0.036f : 0.02f;
                SliceKit.Piece("Baseboard", wall, new Vector3(mid, 0.055f, side * (face + depth * 0.5f)), new Vector3(len, 0.11f, depth), f.Trim);
            }
            if (f.Crown && y1 > H - 0.01f)
                SliceKit.Piece("Crown", wall, new Vector3(mid, H - 0.04f, side * (face + 0.02f)), new Vector3(len, 0.08f, 0.04f), f.Trim);
        }

        private static void WindowFrame(Transform wall, float s)
        {
            var root = new GameObject("Window").transform;
            root.SetParent(wall, false);
            root.localPosition = new Vector3(s, SillH, 0f);
            float d = T + 0.06f;
            SliceKit.Piece("Sill", root, new Vector3(0f, -0.02f, -0.03f), new Vector3(WinW + 0.12f, 0.04f, d + 0.1f), _trimWood);
            SliceKit.Piece("Head", root, new Vector3(0f, WinH - 0.025f, 0f), new Vector3(WinW, 0.05f, d), _trimWood);
            SliceKit.Piece("JambA", root, new Vector3(-WinW * 0.5f + 0.025f, WinH * 0.5f, 0f), new Vector3(0.05f, WinH, d), _trimWood);
            SliceKit.Piece("JambB", root, new Vector3(WinW * 0.5f - 0.025f, WinH * 0.5f, 0f), new Vector3(0.05f, WinH, d), _trimWood);
            SliceKit.Piece("MullionV", root, new Vector3(0f, WinH * 0.5f, 0.04f), new Vector3(0.04f, WinH, 0.04f), _trimWood);
            SliceKit.Piece("MullionH", root, new Vector3(0f, WinH * 0.62f, 0.04f), new Vector3(WinW, 0.04f, 0.04f), _trimWood);
            var pane = SliceKit.Piece("Glass", root, new Vector3(0f, WinH * 0.5f, 0.06f), new Vector3(WinW, WinH, 0.012f), _glass, true);
            pane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ doors

        private static NoiseReactiveDoor _thumper;

        private static void BuildDoors()
        {
            // Position, the wall's direction, and which side (+1 = left of that direction) the plate faces.
            Door("Door_002", -5.4f, 5.2f, Vector3.right, DoorW, DoorLock.Sealed, "002", -1, "林女士",
                "（门里的人压低了声音）……别敲。晚上听到什么都别开门。天亮再说。", true);
            Door("Door_005", -1.8f, 5.2f, Vector3.right, DoorW, DoorLock.Sealed, "005", -1, "",
                "（没有回应。门缝里一点光都没有，但你确定有人站在门后。）");
            Door("Door_006", 1.8f, 5.2f, Vector3.right, DoorW, DoorLock.None, "006", -1);
            var d008 = Door("Door_008", 5.4f, 5.2f, Vector3.right, DoorW, DoorLock.Sealed, "008", -1, "",
                "（登记表上写着“已退房”。门把手是凉的，门后有什么东西慢慢挪了过来。）");
            _thumper = d008.gameObject.AddComponent<NoiseReactiveDoor>();
            _thumper.Door = d008;
            d008.Thumper = _thumper;

            Door("Door_Dorm", -4.8f, -5.2f, Vector3.right, DoorW, DoorLock.None, "员工宿舍", 1);
            Door("Door_Stairs", 0f, -5.2f, Vector3.right, 1.2f, DoorLock.Sealed, "楼梯间", 1, "",
                "（卷闸从外面锁死了。门上贴着：夜间禁止通行。）");
            Door("Door_Pantry", 4.8f, -5.2f, Vector3.right, DoorW, DoorLock.None, "备餐间", 1);
            Door("Door_Linen", -2.5f, 3f, Vector3.right, DoorW, DoorLock.None, "布草间", 1);
            Door("Door_Archive", 5f, 0f, Vector3.forward, DoorW, DoorLock.NeedsServiceKey, "档案室", -1);
        }

        private static DoorInteractable Door(string name, float x, float z, Vector3 wallDir, float width, DoorLock doorLock,
            string label, int plateSide, string sealedSpeaker = "", string sealedMessage = "", bool lightUnderDoor = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(_doors, false);
            root.position = new Vector3(x, 0f, z);
            root.rotation = Quaternion.LookRotation(Vector3.Cross(wallDir, Vector3.up), Vector3.up);

            float fd = T + 0.05f;
            // The frame must be solid: without colliders it leaves a slit around the door that
            // sight lines, shots and sound pass straight through.
            var frameParts = new[]
            {
                SliceKit.Piece("JambA", root, new Vector3(-(width + Frame) * 0.5f, (DoorH + Frame) * 0.5f, 0f), new Vector3(Frame, DoorH + Frame, fd), _trimWood, true),
                SliceKit.Piece("JambB", root, new Vector3((width + Frame) * 0.5f, (DoorH + Frame) * 0.5f, 0f), new Vector3(Frame, DoorH + Frame, fd), _trimWood, true),
                SliceKit.Piece("Head", root, new Vector3(0f, DoorH + Frame * 0.5f, 0f), new Vector3(width + Frame * 2f, Frame, fd), _trimWood, true)
            };
            foreach (var part in frameParts) part.AddComponent<SoundBlocker>().Transmission = 0.35f;

            var pivot = new GameObject("Hinge").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(-width * 0.5f, 0f, 0f);

            const float leafT = 0.045f;
            var leaf = SliceKit.Piece("Leaf", pivot, new Vector3(width * 0.5f, DoorH * 0.5f + 0.004f, 0f), new Vector3(width - 0.012f, DoorH - 0.012f, leafT), _doorWood, true);
            // Slightly oversized so the closed leaf overlaps the frame and leaves no hairline gap.
            leaf.GetComponent<BoxCollider>().size = new Vector3(width + 0.012f, DoorH + 0.02f, leafT);
            leaf.AddComponent<SoundBlocker>().Transmission = 0.7f;

            foreach (float s in new[] { 1f, -1f })
            {
                float hx = width - 0.09f;
                SliceKit.Piece("Rose", pivot, new Vector3(hx, 1.02f, s * (leafT * 0.5f + 0.006f)), new Vector3(0.05f, 0.16f, 0.012f), _brass);
                SliceKit.Piece("Stem", pivot, new Vector3(hx, 1.04f, s * (leafT * 0.5f + 0.03f)), new Vector3(0.018f, 0.018f, 0.05f), _brass);
                SliceKit.Piece("Lever", pivot, new Vector3(hx - 0.05f, 1.04f, s * (leafT * 0.5f + 0.05f)), new Vector3(0.12f, 0.02f, 0.018f), _brass);
            }

            // Number / name plate at eye level on the corridor side.
            float pz = plateSide * (leafT * 0.5f + 0.004f);
            SliceKit.Piece("Plate", pivot, new Vector3(width * 0.5f, 1.62f, pz), new Vector3(0.26f, 0.09f, 0.008f), _darkMetal);
            var textGo = new GameObject("PlateText");
            textGo.transform.SetParent(pivot, false);
            textGo.transform.localPosition = new Vector3(width * 0.5f, 1.62f, plateSide * (leafT * 0.5f + 0.0095f));
            textGo.transform.localRotation = Quaternion.Euler(0f, plateSide > 0 ? 180f : 0f, 0f);
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = label.Length > 3 ? 0.0072f : 0.0092f;
            tm.color = new Color(0.92f, 0.86f, 0.7f);
            var textRenderer = textGo.GetComponent<MeshRenderer>();
            if (textRenderer == null) textRenderer = textGo.AddComponent<MeshRenderer>();
            textRenderer.shadowCastingMode = ShadowCastingMode.Off;
            // The default 3D-text material draws through walls; use the depth-tested one from the start.
            textRenderer.sharedMaterial = _signMat;
            var sign = textGo.AddComponent<WorldSignLabel>();
            sign.ChineseLabel = label;
            sign.SignShaderTemplate = _signMat;

            if (lightUnderDoor)
            {
                var glow = SliceKit.Emissive("DoorGlow", new Color(1f, 0.8f, 0.5f), new Color(2.6f, 1.7f, 0.8f));
                SliceKit.Piece("Glow", root, new Vector3(0f, 0.007f, plateSide * 0.03f), new Vector3(width - 0.08f, 0.012f, 0.02f), glow);
                var l = NewLight("GlowLight", root, Vector3.zero, LightType.Point, new Color(1f, 0.74f, 0.45f), 1.6f, 2.2f, false);
                l.transform.localPosition = new Vector3(0f, 0.06f, plateSide * 0.3f);
            }

            var door = root.gameObject.AddComponent<DoorInteractable>();
            door.DoorName = label.Length <= 3 ? label + " 房门" : label + "的门";
            door.HingePivot = pivot;
            door.Width = width;
            door.Lock = doorLock;
            door.SealedSpeaker = sealedSpeaker;
            door.SealedMessage = sealedMessage;
            NavIgnore.Add(new NavMeshBuildMarkup { root = root, ignoreFromBuild = true });
            return door;
        }

        // ------------------------------------------------------------------ furniture built from boxes

        private static HidingSpot Wardrobe(string name, float x, float z, float yaw, string displayName = "衣柜")
        {
            const float w = 1.0f, d = 0.58f, ht = 2.0f;
            var root = new GameObject(name).transform;
            root.SetParent(_props, false);
            root.position = new Vector3(x, 0f, z);
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            SliceKit.Piece("Back", root, new Vector3(0f, ht * 0.5f, -d * 0.5f + 0.01f), new Vector3(w, ht, 0.02f), _furnitureWood);
            SliceKit.Piece("SideL", root, new Vector3(-w * 0.5f + 0.0125f, ht * 0.5f, 0f), new Vector3(0.025f, ht, d), _furnitureWood);
            SliceKit.Piece("SideR", root, new Vector3(w * 0.5f - 0.0125f, ht * 0.5f, 0f), new Vector3(0.025f, ht, d), _furnitureWood);
            SliceKit.Piece("Top", root, new Vector3(0f, ht - 0.015f, 0f), new Vector3(w, 0.03f, d), _furnitureWood);
            SliceKit.Piece("Crown", root, new Vector3(0f, ht + 0.025f, 0.01f), new Vector3(w + 0.05f, 0.05f, d + 0.03f), _trimWood);
            SliceKit.Piece("Plinth", root, new Vector3(0f, 0.04f, 0f), new Vector3(w, 0.08f, d), _trimWood);
            float dh = ht - 0.13f;
            // Louvred doors: from inside, the player really does look out between the slats.
            float dw = w * 0.5f - 0.016f, dz = d * 0.5f - 0.011f, y0 = 0.09f;
            const float stile = 0.045f, rail = 0.07f, pitch = 0.054f;
            foreach (float s in new[] { -1f, 1f })
            {
                float cx = s * (w * 0.25f - 0.002f);
                SliceKit.Piece("StileA", root, new Vector3(cx - dw * 0.5f + stile * 0.5f, y0 + dh * 0.5f, dz), new Vector3(stile, dh, 0.022f), _doorWood);
                SliceKit.Piece("StileB", root, new Vector3(cx + dw * 0.5f - stile * 0.5f, y0 + dh * 0.5f, dz), new Vector3(stile, dh, 0.022f), _doorWood);
                SliceKit.Piece("RailBottom", root, new Vector3(cx, y0 + rail * 0.5f, dz), new Vector3(dw - stile * 2f, rail, 0.022f), _doorWood);
                SliceKit.Piece("RailTop", root, new Vector3(cx, y0 + dh - rail * 0.5f, dz), new Vector3(dw - stile * 2f, rail, 0.022f), _doorWood);
                for (float y = y0 + rail + pitch * 0.5f; y < y0 + dh - rail - pitch * 0.4f; y += pitch)
                {
                    var slat = SliceKit.Piece("Slat", root, new Vector3(cx, y, dz), new Vector3(dw - stile * 2f, 0.027f, 0.006f), _doorWood);
                    slat.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                }
                SliceKit.Piece("Knob", root, new Vector3(s * 0.045f, 1.02f, d * 0.5f + 0.012f), new Vector3(0.022f, 0.09f, 0.022f), _brass);
            }
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, ht * 0.5f, 0f);
            box.size = new Vector3(w, ht, d);

            var spot = root.gameObject.AddComponent<HidingSpot>();
            spot.DisplayName = displayName;
            spot.SpotType = HidingType.Wardrobe;
            spot.EyeHeight = 1.45f;
            spot.EntryNoiseRadius = 4.5f;
            spot.HidePoint = Child(root, "HidePoint", new Vector3(0f, 0f, 0.05f));
            spot.ExitPoint = Child(root, "ExitPoint", new Vector3(0f, 0f, d * 0.5f + 0.55f));
            spot.CheckPoint = Child(root, "CheckPoint", new Vector3(0f, 0f, d * 0.5f + 0.9f));
            return spot;
        }

        private static HidingSpot HideCrate(string name, float x, float z, float yaw)
        {
            var root = SliceKit.Prop("wooden_crate_02", _props, new Vector3(x, 0f, z), yaw, 1.8f);
            root.name = name;
            var size = root.GetComponent<BoxCollider>().size;
            var spot = root.AddComponent<HidingSpot>();
            spot.DisplayName = "木箱";
            spot.SpotType = HidingType.WoodenCrate;
            spot.EyeHeight = 0.6f;
            spot.EntryNoiseRadius = 6.5f;
            // Climb in and out over the long side.
            bool longX = size.x >= size.z;
            Vector3 side = longX ? Vector3.forward : Vector3.right;
            float half = (longX ? size.z : size.x) * 0.5f;
            spot.HidePoint = Child(root.transform, "HidePoint", Vector3.zero);
            spot.HidePoint.localRotation = Quaternion.LookRotation(side);
            spot.ExitPoint = Child(root.transform, "ExitPoint", side * (half + 0.55f));
            spot.ExitPoint.localRotation = Quaternion.LookRotation(side);
            spot.CheckPoint = Child(root.transform, "CheckPoint", side * (half + 0.9f));
            return spot;
        }

        private static Transform Child(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        private static void StaffBed(float x, float z, float yaw)
        {
            var root = new GameObject("StaffBed").transform;
            root.SetParent(_props, false);
            root.position = new Vector3(x, 0f, z);
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
            // Long axis is local X, head at -X.
            SliceKit.Piece("Frame", root, new Vector3(0f, 0.27f, 0f), new Vector3(2.0f, 0.14f, 0.95f), _furnitureWood);
            foreach (float sx in new[] { -0.93f, 0.93f })
                foreach (float sz in new[] { -0.42f, 0.42f })
                    SliceKit.Piece("Leg", root, new Vector3(sx, 0.1f, sz), new Vector3(0.07f, 0.2f, 0.07f), _furnitureWood);
            SliceKit.Piece("Headboard", root, new Vector3(-0.98f, 0.62f, 0f), new Vector3(0.045f, 0.84f, 0.95f), _furnitureWood);
            SliceKit.Piece("Mattress", root, new Vector3(0.01f, 0.42f, 0f), new Vector3(1.9f, 0.16f, 0.9f), _fabricWhite);
            SliceKit.Piece("Pillow", root, new Vector3(-0.66f, 0.54f, 0f), new Vector3(0.42f, 0.09f, 0.62f), _fabricWhite);
            SliceKit.Piece("Blanket", root, new Vector3(0.36f, 0.505f, 0f), new Vector3(1.22f, 0.03f, 0.94f), _fabricDark);
            SliceKit.Piece("BlanketFold", root, new Vector3(-0.2f, 0.525f, 0f), new Vector3(0.16f, 0.05f, 0.94f), _fabricDark);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.3f, 0f);
            box.size = new Vector3(2.0f, 0.6f, 0.95f);
            root.gameObject.AddComponent<BedInteractable>();
        }

        private static GameObject Paper(string name, Vector3 pos, float yaw)
        {
            var go = SliceKit.Piece(name, _props, Vector3.zero, new Vector3(0.21f, 0.004f, 0.297f), _paper);
            go.transform.position = pos + Vector3.up * 0.002f;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(0.3f, 0.08f, 0.38f);
            box.center = new Vector3(0f, 0.03f, 0f);
            NavIgnore.Add(new NavMeshBuildMarkup { root = go.transform, ignoreFromBuild = true });
            return go;
        }

        private static void LinenStack(Vector3 pos, float yaw, int folds)
        {
            for (int i = 0; i < folds; i++)
            {
                var p = SliceKit.Piece("Linen", _props, Vector3.zero, new Vector3(0.42f, 0.045f, 0.3f), _fabricWhite);
                p.transform.position = pos + Vector3.up * (0.0225f + i * 0.047f);
                p.transform.rotation = Quaternion.Euler(0f, yaw + (i % 2 == 0 ? 1.5f : -2f), 0f);
            }
        }

        // ------------------------------------------------------------------ rooms

        private static void FurnishDorm()
        {
            StaffBed(-5.9f, -9.55f, 0f);
            SliceKit.Prop("ClassicConsole_01", _props, new Vector3(-2.82f, 0f, -7.6f), 90f);
            SliceKit.Prop("desk_lamp_arm_01", _props, new Vector3(-2.8f, 0.95f, -8.15f), 200f, 1f, false);
            SliceKit.Prop("ArmChair_01", _props, new Vector3(-6.0f, 0f, -5.82f), 180f);
            Wardrobe("Spot_DormWardrobe", -3.3f, -9.8f, 0f);
            SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(-6.85f, 0f, -6.0f), 90f);
            SliceKit.Prop("vintage_suitcase", _props, new Vector3(-4.55f, 0f, -9.75f), 10f, 0.42f);
            SliceKit.Prop("metal_toolbox", _props, new Vector3(-6.8f, 0.0f, -6.9f), 70f);

            var note = Paper("Note_Warning", new Vector3(-2.82f, 0.95f, -7.35f), 82f).AddComponent<NoteInteractable>();
            note.NoteId = "warning";
            note.Title = "压在台灯下面的纸条";
            note.Prompt = "[E] 看纸条";
            note.Body =
                "给下一个来顶班的人：\n\n" +
                "别信管家说的“提前离职”。我没走成。\n\n" +
                "夜里别在走廊上跑，穿黑衣服的那个听得见。他开枪之前会先喊话、先瞄准，那一两秒就是你的命——躲到拐角后面去，让他看不见你。\n\n" +
                "布草间最里面那排架子，床单底下，我藏了一把档案室的备用钥匙。去看看六号那天的安排，看完你就明白我为什么要跑。\n\n" +
                "路过 008 的时候蹲下来走。里面的东西听得见脚步。\n\n" +
                "——还没来得及走的人";
        }

        private static void FurnishLinen()
        {
            float[] xs = { -4.3f, -3.1f, -1.9f };
            GameObject keyShelf = null;
            foreach (float x in xs)
            {
                var shelf = SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(x, 0f, -2.62f), 0f);
                if (keyShelf == null) keyShelf = shelf;
            }
            // Where the boards really are: cluster the heights of the model's upward-facing vertices.
            var levels = new SortedSet<int>();
            foreach (var mf in keyShelf.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                var vs = mesh.vertices;
                var ns = mesh.normals;
                for (int i = 0; i < vs.Length; i++)
                {
                    if (mf.transform.TransformDirection(ns[i]).y < 0.9f) continue;
                    levels.Add(Mathf.RoundToInt(mf.transform.TransformPoint(vs[i]).y * 100f));
                }
            }
            Report.AppendLine("shelf upward faces at (cm): " + string.Join(", ", levels));
            // Top of the board nearest waist height, and of the one below it. Things placed on a
            // shelf must sit on these, not on a guessed height: the key was once buried in the wood.
            float boardHigh = levels.Where(l => l >= 100 && l <= 125).DefaultIfEmpty(115).Max() / 100f + 0.005f;
            float boardLow = levels.Where(l => l >= 50 && l <= 75).DefaultIfEmpty(64).Max() / 100f + 0.005f;
            SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(-4.62f, 0f, -0.6f), 90f);
            SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(-4.62f, 0f, 0.7f), 90f);
            SliceKit.Prop("drawer_cabinet", _props, new Vector3(-0.38f, 0f, -1.4f), -90f);
            SliceKit.Prop("WetFloorSign_01", _props, new Vector3(-1.6f, 0f, 0.4f), 30f, 1f, false);
            SliceKit.Prop("wooden_crate_01", _props, new Vector3(-0.6f, 0f, 2.3f), 15f);
            HideCrate("Spot_LinenCrate", -3.6f, 1.7f, 90f);

            // Folded sheets on the shelf boards (measured from the model: boards every ~0.5 m).
            foreach (float x in xs)
            {
                LinenStack(new Vector3(x - 0.2f, boardLow, -2.62f), 0f, 3);
                LinenStack(new Vector3(x + 0.22f, boardHigh, -2.62f), 4f, 2);
            }
            LinenStack(new Vector3(-4.62f, boardLow, -0.6f), 90f, 4);
            LinenStack(new Vector3(-4.62f, boardHigh, 0.7f), 90f, 3);

            // The hidden key: far shelf, half under a sheet.
            var key = new GameObject("Pickup_ServiceKey").transform;
            key.SetParent(_props, false);
            // At the front edge of the board: the shelf unit has one box collider around all of it,
            // so the key's own collider has to stick out of that box to be reachable.
            key.position = new Vector3(-4.46f, boardHigh, -2.43f);
            key.rotation = Quaternion.Euler(0f, 15f, 0f);
            SliceKit.Piece("Shaft", key, new Vector3(0.035f, 0.004f, 0f), new Vector3(0.07f, 0.008f, 0.01f), _brass);
            SliceKit.Piece("Bit", key, new Vector3(0.062f, 0.004f, 0.01f), new Vector3(0.016f, 0.008f, 0.014f), _brass);
            SliceKit.Piece("Bow", key, new Vector3(-0.014f, 0.004f, 0f), new Vector3(0.034f, 0.008f, 0.034f), _brass);
            // A paper tag big enough to catch the torch from across the room.
            SliceKit.Piece("Tag", key, new Vector3(-0.075f, 0.003f, 0.02f), new Vector3(0.085f, 0.004f, 0.05f), _paper);
            // The sheet it was hidden under, pulled half aside.
            var sheet = SliceKit.Piece("Sheet", key, new Vector3(0.1f, 0.02f, -0.12f), new Vector3(0.36f, 0.04f, 0.26f), _fabricWhite);
            sheet.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
            var kb = key.gameObject.AddComponent<BoxCollider>();
            kb.size = new Vector3(0.24f, 0.12f, 0.3f);
            kb.center = new Vector3(0f, 0.04f, 0.02f);
            var pick = key.gameObject.AddComponent<PickupInteractable>();
            pick.Item = ItemId.ServiceKey;
            pick.Prompt = "[E] 拿走钥匙";
            pick.PersistId = "service_key";
        }

        private static void FurnishArchive()
        {
            foreach (float z in new[] { -2.0f, -0.8f, 0.4f })
                SliceKit.Prop("drawer_cabinet", _props, new Vector3(0.38f, 0f, z), 90f);
            SliceKit.Prop("vintage_cabinet_01", _props, new Vector3(1.9f, 0f, 2.55f), 180f);
            SliceKit.Prop("ClassicConsole_01", _props, new Vector3(2.7f, 0f, -2.58f), 0f);
            SliceKit.Prop("desk_lamp_arm_01", _props, new Vector3(3.2f, 0.95f, -2.6f), -30f, 1f, false);
            SliceKit.Prop("WoodenChair_01", _props, new Vector3(2.7f, 0f, -1.75f), 180f, 0.55f);
            Wardrobe("Spot_ArchiveCabinet", 4.1f, 2.6f, 180f, "立柜");

            var notice = Paper("Note_SealNotice", new Vector3(2.55f, 0.95f, -2.52f), -8f).AddComponent<NoteInteractable>();
            notice.NoteId = "seal_notice";
            notice.Title = "内部通知　不得张贴";
            notice.Prompt = "[E] 看这份通知";
            notice.TakenAfterRead = true;
            notice.PersistId = "seal_notice";
            notice.NoiseOnTake = 14f;
            notice.LineOnTake = "（抽屉被带了一下，哐地一声撞回去。太响了。）";
            notice.Body =
                "事由：第六日封楼安排\n\n" +
                "一、第六日 18:00 起，本楼全部出入口执行物理封闭。\n\n" +
                "二、撤离名单：管理层 4 人，疗程医师 2 人，疗程记录与样本全部随行。\n\n" +
                "三、在册住客、临时员工不在撤离名单内，封楼前不得告知。\n\n" +
                "四、夜班提神茶照常向留守员工供应，剂量按对照组方案执行，直至封楼。\n\n" +
                "五、008 房按“已退房”登记，不再另行处置。\n\n" +
                "　　　　　　　　　　　　　　　　管家办公室";
        }

        private static void FurnishPantry()
        {
            SliceKit.Prop("CoffeeCart_01", _props, new Vector3(3.35f, 0f, -9.35f), 90f, 0.6f);
            SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(6.82f, 0f, -8.6f), -90f);
            SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(6.82f, 0f, -7.4f), -90f);
            SliceKit.Prop("WoodenTable_01", _props, new Vector3(4.9f, 0f, -7.6f), 0f);
            SliceKit.Prop("korean_fire_extinguisher_01", _props, new Vector3(2.75f, 0f, -5.65f), 0f, 1f, false);
            SliceKit.Prop("wooden_crate_01", _props, new Vector3(6.6f, 0f, -6.1f), 80f);
            HideCrate("Spot_PantryCrate", 5.3f, -9.5f, 0f);

            var med = SliceKit.Prop("medical_box", _props, new Vector3(4.9f, 0.55f, -7.6f), 20f);
            med.name = "Pickup_Medkit";
            var pick = med.AddComponent<PickupInteractable>();
            pick.Item = ItemId.Medkit;
            pick.Prompt = "[E] 拿走医疗包";
            pick.PersistId = "medkit_pantry";
            NavIgnore.Add(new NavMeshBuildMarkup { root = med.transform, ignoreFromBuild = true });
        }

        private static void FurnishRoom006()
        {
            SliceKit.Prop("GothicBed_01", _props, new Vector3(1.05f, 0f, 9.03f), 180f);
            SliceKit.Prop("ClassicNightstand_01", _props, new Vector3(2.2f, 0f, 9.84f), 180f);
            SliceKit.Prop("ArmChair_01", _props, new Vector3(0.75f, 0f, 6.1f), 40f);
            Wardrobe("Spot_006Wardrobe", 3.2f, 7.4f, -90f);
        }

        private static void DressCorridor()
        {
            SliceKit.Prop("Sofa_01", _props, new Vector3(-5.5f, 0f, 0f), 90f);
            SliceKit.Prop("korean_fire_extinguisher_01", _props, new Vector3(6.9f, 0f, -4.85f), -90f, 1f, false);
            SliceKit.Prop("WetFloorSign_01", _props, new Vector3(4.55f, 0f, 4.75f), -20f, 1f, false);
            SliceKit.Prop("ClassicNightstand_01", _props, new Vector3(1.5f, 0f, -4.85f), 0f);
            HideCrate("Spot_CorridorCrate", 6.55f, -1.9f, -90f);

            // The "red wine stain" outside 008, and the tray nobody collects.
            var stainTex = MakeStainTexture();
            var stain = SliceKit.Transparent("Stain", new Color(0.16f, 0.015f, 0.015f, 0.92f), 0.55f, stainTex);
            var s = SliceKit.Piece("Stain_008", _props, Vector3.zero, new Vector3(1.3f, 0.002f, 0.9f), stain);
            s.transform.position = new Vector3(5.5f, 0.004f, 4.72f);
            s.transform.rotation = Quaternion.Euler(0f, 12f, 0f);
            s.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            // The stain's UVs are in metres; stretch one copy of the texture over it.
            stain.SetTextureScale("_BaseMap", new Vector2(1f / 1.3f, 1f / 0.9f));
            stain.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0.5f));

            var tray = new GameObject("Tray_008").transform;
            tray.SetParent(_props, false);
            tray.position = new Vector3(6.15f, 0f, 4.9f);
            tray.rotation = Quaternion.Euler(0f, -8f, 0f);
            SliceKit.Piece("Tray", tray, new Vector3(0f, 0.012f, 0f), new Vector3(0.46f, 0.024f, 0.32f), _darkMetal);
            SliceKit.Piece("Plate", tray, new Vector3(-0.07f, 0.03f, 0f), new Vector3(0.22f, 0.012f, 0.22f), _paper);
            SliceKit.Piece("Cover", tray, new Vector3(-0.07f, 0.07f, 0f), new Vector3(0.18f, 0.07f, 0.18f), _brass);
            SliceKit.Piece("Cup", tray, new Vector3(0.15f, 0.06f, 0.06f), new Vector3(0.07f, 0.08f, 0.07f), _paper);
        }

        private static Texture2D MakeStainTexture()
        {
            string path = SliceKit.ArtDir + "/Stain.png";
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float wobble = Mathf.PerlinNoise(u * 2.3f + 5f, v * 2.3f + 9f) * 0.5f + Mathf.PerlinNoise(u * 7f, v * 7f) * 0.18f;
                    float a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.25f, 0.78f, r + wobble * 0.55f - 0.2f));
                    float streak = Mathf.PerlinNoise(u * 11f + 3f, v * 1.5f) > 0.62f ? 0.85f : 1f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * streak));
                }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ lighting

        private static Light NewLight(string name, Transform parent, Vector3 pos, LightType type, Color color, float intensity, float range, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            l.shadowNearPlane = 0.08f;
            return l;
        }

        private static void Sconce(string name, Vector3 wallPoint, Vector3 normal, bool lit, float intensity, float instability)
        {
            var root = new GameObject(name).transform;
            root.SetParent(_lights, false);
            root.position = wallPoint;
            root.rotation = Quaternion.LookRotation(normal, Vector3.up);
            SliceKit.Piece("Backplate", root, new Vector3(0f, -0.03f, 0.008f), new Vector3(0.07f, 0.2f, 0.016f), _brass);
            SliceKit.Piece("Arm", root, new Vector3(0f, -0.07f, 0.06f), new Vector3(0.016f, 0.016f, 0.11f), _brass);
            SliceKit.Cylinder("Cup", root, new Vector3(0f, -0.06f, 0.115f), 0.05f, 0.03f, _brass);

            Color warm = new Color(1f, 0.7f, 0.4f);
            var shadeMat = lit
                ? SliceKit.Emissive("SconceShade_On", new Color(0.9f, 0.8f, 0.62f), warm * 3.2f)
                : SliceKit.Plain("SconceShade_Off", new Color(0.42f, 0.38f, 0.32f), 0.3f);
            var shade = SliceKit.Cylinder("Shade", root, new Vector3(0f, 0.04f, 0.115f), 0.13f, 0.17f, shadeMat);
            shade.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (!lit) return;

            var l = NewLight("Light", root, Vector3.zero, LightType.Point, warm, intensity, 7.5f, true);
            l.transform.localPosition = new Vector3(0f, 0.08f, 0.27f);
            if (instability > 0f)
            {
                var f = root.gameObject.AddComponent<FlickerLight>();
                f.Target = l;
                f.Shade = shade.GetComponent<MeshRenderer>();
                f.EmissionColor = warm * 3.2f;
                f.BaseIntensity = intensity;
                f.Instability = instability;
            }
        }

        private static void BuildLighting()
        {
            RenderSettings.skybox = null;
            var atmosphere = new GameObject("Atmosphere").AddComponent<SceneAtmosphere>();
            atmosphere.transform.SetParent(_lights, false);
            atmosphere.Ambient = new Color(0.012f, 0.014f, 0.02f);
            atmosphere.Apply();

            // Shadowless fill from three directions stands in for bounced light, so the dark
            // parts of the floor keep some shape instead of going to pure black.
            Color fillColor = new Color(0.5f, 0.6f, 0.85f);
            NewLight("Fill_A", _lights, Vector3.up * 9f, LightType.Directional, fillColor, 0.085f, 0f, false).transform.rotation = Quaternion.Euler(50f, 35f, 0f);
            NewLight("Fill_B", _lights, Vector3.up * 9f, LightType.Directional, fillColor, 0.085f, 0f, false).transform.rotation = Quaternion.Euler(50f, 215f, 0f);
            NewLight("Fill_Up", _lights, Vector3.up * 9f, LightType.Directional, fillColor, 0.04f, 0f, false).transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.012f, 0.016f, 0.026f);
            RenderSettings.fogDensity = 0.04f;

            // Moonlight from the west, through the corridor and dormitory windows.
            var moon = NewLight("Moon", _lights, new Vector3(0f, 8f, 0f), LightType.Directional, new Color(0.56f, 0.68f, 1f), 5f, 0f, true);
            moon.transform.rotation = Quaternion.Euler(24f, 76f, 0f);
            moon.shadowStrength = 1f;

            // Night mode: most wall lamps are off. One per stretch stays on, some of them failing.
            Sconce("Sconce_N_West", new Vector3(-3.6f, 1.85f, 5.1f), Vector3.back, true, 11f, 0.75f);
            Sconce("Sconce_N_East", new Vector3(3.6f, 1.85f, 5.1f), Vector3.back, false, 0f, 0f);
            Sconce("Sconce_S_West", new Vector3(-2.5f, 1.85f, -5.1f), Vector3.forward, true, 10f, 0f);
            Sconce("Sconce_S_East", new Vector3(2.5f, 1.85f, -5.1f), Vector3.forward, false, 0f, 0f);
            Sconce("Sconce_E", new Vector3(7.1f, 1.85f, 1.6f), Vector3.left, true, 9f, 0.4f);
            Sconce("Sconce_W", new Vector3(-5.1f, 1.85f, 1.5f), Vector3.left, false, 0f, 0f);

            // Green emergency sign over the stairwell door.
            var exit = SliceKit.Emissive("ExitSign", new Color(0.1f, 0.5f, 0.25f), new Color(0.25f, 2.2f, 0.8f));
            var sign = SliceKit.Piece("ExitSign", _lights, Vector3.zero, new Vector3(0.42f, 0.17f, 0.05f), exit);
            sign.transform.position = new Vector3(0f, 2.36f, -5.07f);
            NewLight("ExitGlow", _lights, new Vector3(0f, 2.25f, -4.75f), LightType.Point, new Color(0.3f, 1f, 0.55f), 2.2f, 4f, false);

            // Desk lamps: the dormitory's, and the one somebody left on in the archive.
            var dorm = NewLight("DormLamp", _lights, new Vector3(-2.95f, 1.5f, -7.85f), LightType.Spot, new Color(1f, 0.76f, 0.5f), 14f, 6f, true);
            dorm.spotAngle = 115f;
            dorm.innerSpotAngle = 60f;
            dorm.transform.rotation = Quaternion.Euler(72f, -70f, 0f);
            NewLight("DormFill", _lights, new Vector3(-3.4f, 1.3f, -7.8f), LightType.Point, new Color(1f, 0.74f, 0.5f), 1.4f, 5f, false);

            var arch = NewLight("ArchiveLamp", _lights, new Vector3(3.05f, 1.5f, -2.45f), LightType.Spot, new Color(1f, 0.8f, 0.55f), 13f, 6f, true);
            arch.spotAngle = 110f;
            arch.innerSpotAngle = 55f;
            arch.transform.rotation = Quaternion.Euler(74f, -100f, 0f);

            // A cold glow from the pantry's warming cabinet.
            NewLight("PantryGlow", _lights, new Vector3(3.5f, 1.0f, -9.3f), LightType.Point, new Color(0.55f, 0.8f, 1f), 2.5f, 4f, false);

            // Post-processing.
            string profilePath = SliceKit.ArtDir + "/NightSlice_Volume.asset";
            AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            TC Add<TC>() where TC : VolumeComponent
            {
                var c = profile.Add<TC>(true);
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }
            var tone = Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>();
            bloom.intensity.Override(0.55f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.68f);
            var vig = Add<Vignette>();
            vig.intensity.Override(0.34f);
            vig.smoothness.Override(0.45f);
            var grain = Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.28f);
            grain.response.Override(0.7f);
            var color = Add<ColorAdjustments>();
            color.postExposure.Override(0.5f);
            color.contrast.Override(10f);
            color.saturation.Override(-14f);
            var wb = Add<WhiteBalance>();
            wb.temperature.Override(-6f);
            var ca = Add<ChromaticAberration>();
            ca.intensity.Override(0.07f);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vol = new GameObject("PostProcessing").AddComponent<Volume>();
            vol.transform.SetParent(_lights, false);
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        // ------------------------------------------------------------------ markers and test views

        private static void BuildMarkers()
        {
            Mark("Mark_DormSpawn", -5.0f, -7.5f);
            Mark("Mark_HearInDorm", -6.4f, -7.6f);
            Mark("Mark_HearCorridor", -3.4f, -4.1f);
            Mark("Mark_HearCorridorFar", 1.0f, -4.1f);
            Mark("Mark_AimLane", -6.3f, -2.6f);
            Mark("Mark_AimLaneEnd", -6.3f, 3.4f);

            View("01_Dorm_Desk", -5.0f, -7.5f, 95f, 6f);
            View("02_Dorm_Bed", -3.6f, -6.4f, 222f, 14f);
            View("03_Corridor_South", -6.2f, -4.1f, 90f, 2f);
            View("04_Corridor_West", -6.1f, -4.4f, 0f, 2f);
            View("05_Corridor_North", -6.2f, 4.1f, 90f, 2f);
            View("06_Door_008", 3.6f, 3.6f, 48f, 12f);
            View("07_Corridor_East", 6.1f, 4.4f, 180f, 2f);
            View("08_Linen_F", -2.5f, 2.3f, 190f, 6f);
            View("09_Archive", 4.3f, 0.2f, 232f, 10f);
            View("10_Pantry_F", 4.8f, -5.9f, 180f, 10f);
            View("11_Room006_F", 1.8f, 5.9f, 0f, 6f);
            View("12_Corridor_South_F", -6.2f, -4.1f, 90f, 2f);
            View("13_Inspector_F", 2.6f, 4.1f, 90f, 0f);
            View("14_Dorm_Door", -4.8f, -6.6f, 0f, 2f);
            View("15_Key_Shelf_F", -4.2f, -1.55f, 195f, 24f);
            View("16_Wardrobe_F", -3.9f, -8.0f, 160f, 4f);
        }

        private static void Mark(string name, float x, float z)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_marks, false);
            t.position = new Vector3(x, 0f, z);
        }

        private static void View(string name, float x, float z, float yaw, float pitch)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_views, false);
            t.position = new Vector3(x, 1.62f, z);
            t.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        // ------------------------------------------------------------------ player, inspector, systems

        private static FirstPersonController BuildPlayer()
        {
            var go = new GameObject("Player") { layer = 2 };
            go.transform.position = new Vector3(-5.0f, 0.02f, -7.5f);
            go.transform.rotation = Quaternion.Euler(0f, 95f, 0f);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.03f;

            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera", layer = 2 };
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.018f, 0.034f);
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.renderShadows = true;

            var torch = NewLight("Flashlight", camGo.transform, Vector3.zero, LightType.Spot, new Color(1f, 0.95f, 0.86f), 55f, 20f, true);
            torch.transform.localPosition = new Vector3(0.16f, -0.14f, 0.08f);
            torch.transform.localRotation = Quaternion.identity;
            torch.spotAngle = 62f;
            torch.innerSpotAngle = 30f;
            torch.gameObject.layer = 2;

            var fpc = go.AddComponent<FirstPersonController>();
            fpc.PlayerCamera = cam;
            fpc.Flashlight = torch;
            go.AddComponent<PlayerInteractor>();
            return fpc;
        }

        private static AnimationClip Clip(string folder, string name)
        {
            string path = $"{AnimDir}/{folder}/{name}.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) Report.AppendLine("MISSING CLIP " + path);
            return clip;
        }

        private static InspectorAI BuildInspector()
        {
            // Built at the origin facing +Z so the gun can be fitted in world axes, then moved into place.
            var root = new GameObject("Inspector") { layer = 2 };

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{AvatarDir}/Police_Male_02/Export/Police_Male_02.fbx");
            if (prefab == null)
            {
                string found = AssetDatabase.FindAssets("Police_Male_02 t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(found);
                Report.AppendLine("inspector model resolved to " + found);
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            SliceKit.SetLayerRecursive(model, 2);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Locomotion blend tree whose thresholds are the clips' own ground speeds, so feet do not slide.
            var idle = Clip("static", "m_idle_neutral_01");
            var walk = Clip("xy", "m_walk_neutral_01");
            var brisk = Clip("xy", "m_walk_fast_01");
            var run = Clip("xy", "m_run_neutral_01");
            var look = Clip("static", "m_idle_look_around_01");
            var tryDoor = Clip("static", "m_try_door_inwards");
            float vWalk = Speed(walk, 1.3f), vBrisk = Speed(brisk, 1.9f), vRun = Speed(run, 4f);
            if (vBrisk <= vWalk + 0.1f) vBrisk = vWalk + 0.5f;
            if (vRun <= vBrisk + 0.3f) vRun = vBrisk + 1.5f;
            Report.AppendLine($"clip speeds: walk {vWalk:F2}  brisk {vBrisk:F2}  run {vRun:F2} m/s");

            string ctrlPath = SliceKit.ArtDir + "/Inspector.controller";
            AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Look", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("TryDoor", AnimatorControllerParameterType.Trigger);
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, vWalk);
            tree.AddChild(brisk, vBrisk);
            tree.AddChild(run, vRun);
            // Play the clips a little faster than authored; the thresholds below scale with them.
            const float walkScale = 1.2f, runScale = 1.35f;
            var kids = tree.children;
            kids[1].timeScale = walkScale; kids[1].threshold = vWalk * walkScale;
            kids[2].timeScale = walkScale; kids[2].threshold = vBrisk * walkScale;
            kids[3].timeScale = runScale; kids[3].threshold = vRun * runScale;
            tree.children = kids;
            vWalk *= walkScale; vBrisk *= walkScale; vRun *= runScale;
            var sm = ctrl.layers[0].stateMachine;
            sm.defaultState = loco;
            foreach (var (trigger, clip) in new[] { ("Look", look), ("TryDoor", tryDoor) })
            {
                var st = sm.AddState(trigger);
                st.motion = clip;
                var enter = sm.AddAnyStateTransition(st);
                enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                enter.duration = 0.25f;
                enter.canTransitionToSelf = false;
                var done = st.AddTransition(loco);
                done.hasExitTime = true;
                done.exitTime = 0.9f;
                done.duration = 0.25f;
                var moved = st.AddTransition(loco);
                moved.hasExitTime = false;
                moved.duration = 0.2f;
                moved.AddCondition(AnimatorConditionMode.Greater, 0.25f, "Speed");
            }
            anim.runtimeAnimatorController = ctrl;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.85f;
            agent.speed = vWalk;
            agent.angularSpeed = 300f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.15f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.enabled = false;

            var body = root.AddComponent<CapsuleCollider>();
            body.radius = 0.28f;
            body.height = 1.8f;
            body.center = new Vector3(0f, 0.9f, 0f);

            var eye = Child(root.transform, "Eye", new Vector3(0f, 1.68f, 0.14f));

            var torch = NewLight("Torch", root.transform, Vector3.zero, LightType.Spot, new Color(0.82f, 0.9f, 1f), 45f, 20f, true);
            torch.transform.localPosition = new Vector3(0.05f, 1.42f, 0.3f);
            torch.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            torch.spotAngle = 64f;
            torch.innerSpotAngle = 30f;
            torch.gameObject.layer = 2;
            // A glowing lens, so the player can see where the beam comes from in the dark.
            var lensMat = SliceKit.Emissive("TorchLens", new Color(0.85f, 0.92f, 1f), new Color(7f, 8f, 9f));
            var lens = SliceKit.Cylinder("Lens", torch.transform, new Vector3(0f, 0f, -0.02f), 0.045f, 0.02f, lensMat);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lens.layer = 2;
            lens.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Gun: an empty pivot at the grip (+Z barrel, +Y up) that AimRig drives every frame.
            var gunPivot = Child(root.transform, "GunPivot", new Vector3(0.3f, 1.0f, 0.2f));
            var gun = SliceKit.Prop("service_pistol", gunPivot, Vector3.zero, 0f, 1f, false, "_a");
            DescribeHierarchy(gun, "pistol");
            OrientGun(gun.transform);
            SliceKit.SetLayerRecursive(gunPivot.gameObject, 2);
            var muzzle = Child(gunPivot, "Muzzle", new Vector3(0f, 0.07f, 0.18f));
            var flash = NewLight("MuzzleFlash", muzzle, Vector3.zero, LightType.Point, new Color(1f, 0.82f, 0.5f), 40f, 9f, false);
            flash.transform.localPosition = Vector3.zero;
            flash.enabled = false;

            var laserGo = new GameObject("Laser") { layer = 2 };
            laserGo.transform.SetParent(root.transform, false);
            var laser = laserGo.AddComponent<LineRenderer>();
            laser.positionCount = 2;
            laser.useWorldSpace = true;
            laser.widthMultiplier = 0.006f;
            laser.sharedMaterial = SliceKit.Unlit("Laser", new Color(3f, 0.5f, 0.3f));
            laser.shadowCastingMode = ShadowCastingMode.Off;
            laser.receiveShadows = false;
            laser.enabled = false;

            var rig = root.AddComponent<AimRig>();
            rig.Anim = anim;
            rig.GunPivot = gunPivot;
            rig.Muzzle = muzzle;
            var hand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var knuckle = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
            if (hand == null) hand = FindDeep(model.transform, "R Hand");
            if (knuckle == null) knuckle = FindDeep(model.transform, "R Finger2");
            Report.AppendLine($"hand bone: {(hand != null ? hand.name : "none")}, knuckle: {(knuckle != null ? knuckle.name : "none")}");
            if (hand != null && knuckle != null)
                rig.GripLocal = hand.InverseTransformPoint(Vector3.Lerp(hand.position, knuckle.position, 0.8f));
            else
                Report.AppendLine("WARNING no hand bones on the inspector model (isHuman=" + anim.isHuman + ")");

            var patrol = new GameObject("PatrolPoints").transform;
            patrol.SetParent(_marks, false);
            Vector3[] pts = { new Vector3(6.1f, 0f, 4.1f), new Vector3(-6.1f, 0f, 4.1f), new Vector3(-6.1f, 0f, -4.1f), new Vector3(5.9f, 0f, -4.1f) };
            var patrolPoints = new List<Transform>();
            for (int i = 0; i < pts.Length; i++)
            {
                var p = Child(patrol, "P" + i, Vector3.zero);
                p.position = pts[i];
                patrolPoints.Add(p);
            }

            var ai = root.AddComponent<InspectorAI>();
            ai.Agent = agent;
            ai.Anim = anim;
            ai.Rig = rig;
            ai.Eye = eye;
            ai.Torch = torch;
            ai.MuzzleLight = flash;
            ai.Laser = laser;
            ai.PatrolPoints = patrolPoints.ToArray();
            ai.PatrolSpeed = vWalk;
            ai.InvestigateSpeed = vBrisk;
            ai.ChaseSpeed = vRun;

            root.transform.position = new Vector3(6.1f, 0f, 4.1f);
            root.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
            return ai;
        }

        private static Transform FindDeep(Transform root, string nameEndsWith)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.EndsWith(nameEndsWith)) return t;
            return null;
        }

        private static float Speed(AnimationClip clip, float fallback)
        {
            if (clip == null) return fallback;
            float v = new Vector3(clip.averageSpeed.x, 0f, clip.averageSpeed.z).magnitude;
            return v > 0.2f ? v : fallback;
        }

        /// <summary>
        /// Rotates and offsets the pistol model under its pivot so that the barrel runs
        /// along +Z, the sights point +Y and the grip sits at the pivot.
        /// </summary>
        private static void OrientGun(Transform gun)
        {
            Bounds b = SliceKit.WorldBounds(gun.gameObject);
            Report.AppendLine($"pistol bounds before orient: size {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3}");
            // The Poly Haven pistol lies in its local XY plane with the muzzle toward -X.
            gun.localRotation = Quaternion.Euler(0f, 90f, 0f);
            b = SliceKit.WorldBounds(gun.gameObject);
            Vector3 pivot = gun.parent.position;
            // Grip: bottom rear of the gun. Put the pivot a little above the bottom, toward the back.
            Vector3 grip = new Vector3(b.center.x, b.min.y + b.size.y * 0.35f, b.min.z + b.size.z * 0.17f);
            gun.position += pivot - grip;
        }

        private static void DescribeHierarchy(GameObject go, string label)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Bounds b = r.bounds;
                Report.AppendLine($"{label}: renderer '{r.name}' centre ({b.center.x:F3},{b.center.y:F3},{b.center.z:F3}) size {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3}");
            }
        }

        private static void BuildSystems(FirstPersonController player)
        {
            var go = new GameObject("GameSystems");
            var gm = go.AddComponent<GameManager>();
            gm.Player = player;
            BuildAudio(go);
            var hud = go.AddComponent<GameHUD>();
            hud.Player = player;
            hud.Interactor = player.GetComponent<PlayerInteractor>();
        }

        // ------------------------------------------------------------------ audio

        private const string AudioDir = "Assets/ThirdParty/Audio";

        private static AudioClip Clip(string relativePath)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + relativePath);
            if (clip == null) Report.AppendLine("MISSING AUDIO " + relativePath);
            return clip;
        }

        private static AudioClip[] Clips(string folder, params string[] names) =>
            names.Select(n => Clip(folder + "/" + n)).Where(c => c != null).ToArray();

        private static void BuildAudio(GameObject systems)
        {
            const string cc0 = "OpenGameArt_CC0";
            const string lib = "LittleRobotSoundFactory_HorrorLibrary";

            // The five-minute ambience bed is streamed instead of being held in memory.
            string bedPath = AudioDir + "/" + cc0 + "/ambience/horror_atmosphere.ogg";
            if (AssetImporter.GetAtPath(bedPath) is AudioImporter bed)
            {
                var s = bed.defaultSampleSettings;
                if (s.loadType != AudioClipLoadType.Streaming)
                {
                    s.loadType = AudioClipLoadType.Streaming;
                    bed.defaultSampleSettings = s;
                    bed.SaveAndReimport();
                }
            }

            var a = systems.AddComponent<GameAudio>();
            a.Ambience = Clip(cc0 + "/ambience/horror_atmosphere.ogg");
            a.HeartbeatSlow = Clip(cc0 + "/body/heartbeat_slow_0.wav");
            a.HeartbeatFast = Clip(cc0 + "/body/heartbeat_fast_0.wav");

            a.Steps = Clips(cc0 + "/steps_and_hits", "sfx100v2_footstep_wood_01.ogg", "sfx100v2_footstep_wood_02.ogg",
                "sfx100v2_footstep_wood_03.ogg", "sfx100v2_footstep_wood_04.ogg", "kdd_wood01.ogg", "kdd_wood02.ogg", "kdd_wood03.ogg");
            a.BootSteps = Clips(cc0 + "/steps_and_hits", "sfx100v2_footstep_01.ogg", "sfx100v2_footstep_02.ogg",
                "sfx100v2_footstep_wood_02.ogg", "sfx100v2_footstep_wood_04.ogg");
            a.Breaths = Clips(lib, Enumerable.Range(0, 8).Select(i => $"Breath_Scared_{i:00}.wav").ToArray());
            a.Hurt = Clips(lib, "Stab_Knife_00.wav", "Stab_Knife_02.wav", "Bonecrack_00.wav");

            string props = cc0 + "/doors_and_props/";
            a.SwitchOn = Clip(props + "switch_on.wav");
            a.SwitchOff = Clip(props + "switch_off.wav");
            a.PageTurn = Clip(props + "turn_page.wav");
            a.PickupKeys = Clip(props + "pickup_keys.wav");
            a.PickupItem = Clip(cc0 + "/steps_and_hits/sfx100v2_items_01.ogg");
            a.HideIn = Clip(props + "drawer_open.wav");
            a.DoorOpen = Clip(props + "door_open.wav");
            a.DoorClose = Clip(props + "door_close.wav");
            a.DoorCreakOpen = Clip(props + "door_creak_open.wav");
            a.DoorCreakClose = Clip(props + "door_creak_close.wav");
            a.DoorRattle = Clip(props + "cant_open.wav");
            a.Unlock = Clip(props + "lock.wav");
            a.DrawerSlam = Clip(props + "drawer_close.wav");
            a.FloorCreaks = Clips(cc0 + "/doors_and_props", "floor_creak1.wav", "floor_creak2.wav", "floor_creak3.wav");

            a.Gunshots = Clips(cc0 + "/gun", "pistol_shot_1.wav", "pistol_shot_2.wav", "pistol_shot_3.wav");
            a.GunCock = Clip(cc0 + "/gun/gunreload1.wav");
            a.DoorPound = Clips(cc0 + "/steps_and_hits", "sfx100v2_wood_hit_01.ogg", "sfx100v2_wood_hit_02.ogg", "sfx100v2_wood_hit_03.ogg");
            a.Growls = Clips(lib, "Zombie_00.wav", "Zombie_02.wav", "Zombie_04.wav", "Monster_02.wav")
                .Concat(Clips(cc0 + "/creature", "Monster-1.wav", "Monster-2.wav", "Monster-3.wav")).ToArray();

            // Everything indoors gets a little corridor reverb, so recordings from different
            // sources sit in the same space.
            var reverb = new GameObject("Reverb").AddComponent<AudioReverbZone>();
            reverb.transform.SetParent(_lights, false);
            reverb.minDistance = 40f;
            reverb.maxDistance = 60f;
            reverb.reverbPreset = AudioReverbPreset.Hallway;

            // Two sounds that live in the building: something breathing behind the door of 008,
            // and the slow drip onto the "wine stain" outside it.
            Loop("Loop_008_Presence", new Vector3(5.4f, 1.1f, 5.6f), Clip(lib + "/Ambience_MonstersBelly_00.mp3"), 0.5f, 1.0f, 6.5f);
            Loop("Loop_008_Drip", new Vector3(5.5f, 0.1f, 4.75f), Clip(lib + "/Blood_Dripping_Loop_00.wav"), 0.35f, 0.6f, 5f);
        }

        private static void Loop(string name, Vector3 pos, AudioClip clip, float volume, float minDistance, float maxDistance)
        {
            if (clip == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(_lights, false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = true;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = minDistance;
            s.maxDistance = maxDistance;
            s.volume = volume;
        }

        // ------------------------------------------------------------------ navigation

        private static void BakeNavMesh(InspectorAI inspector)
        {
            Physics.SyncTransforms();
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.3f;
            settings.agentHeight = 1.9f;
            settings.agentClimb = 0.25f;
            settings.agentSlope = 30f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.075f;
            settings.minRegionArea = 2f;

            var bounds = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(16f, 3.2f, 22f));
            var sources = new List<NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(bounds, 1, NavMeshCollectGeometry.PhysicsColliders, 0, NavIgnore, sources);
            var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (data == null)
            {
                Report.AppendLine("ERROR NavMesh build returned null");
                return;
            }
            string path = SliceKit.ArtDir + "/NightSlice_NavMesh.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(data, path);

            var loader = new GameObject("NavMesh").AddComponent<NavMeshDataLoader>();
            loader.Data = data;

            // Sanity check: every patrol point and every hiding spot's check point must be reachable.
            var instance = NavMesh.AddNavMeshData(data);
            var tri = NavMesh.CalculateTriangulation();
            Report.AppendLine($"navmesh: {sources.Count} sources, {tri.vertices.Length} vertices, {tri.indices.Length / 3} triangles");
            Vector3 start = inspector.PatrolPoints[0].position;
            var path2 = new NavMeshPath();
            void Reach(string what, Vector3 p)
            {
                bool on = NavMesh.SamplePosition(p, out var hit, 1.0f, NavMesh.AllAreas);
                bool ok = on && NavMesh.CalculatePath(start, hit.position, NavMesh.AllAreas, path2) && path2.status == NavMeshPathStatus.PathComplete;
                Report.AppendLine((ok ? "nav ok   " : "NAV FAIL ") + what + (on ? "" : " (not on the mesh)"));
            }
            foreach (var p in inspector.PatrolPoints) Reach("patrol " + p.name, p.position);
            foreach (var s in UnityEngine.Object.FindObjectsByType<HidingSpot>(FindObjectsSortMode.None)) Reach("check point of " + s.name, s.CheckPoint.position);
            foreach (Transform m in _marks) if (m.name.StartsWith("Mark_")) Reach(m.name, m.position);
            // Nothing may stand where the player steps out of a hiding spot.
            foreach (var s in UnityEngine.Object.FindObjectsByType<HidingSpot>(FindObjectsSortMode.None))
            {
                Vector3 p = s.ExitPoint.position;
                var hits = Physics.OverlapCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.3f, 1, QueryTriggerInteraction.Ignore);
                var blockers = hits.Where(h => !h.transform.IsChildOf(s.transform)).Select(h => h.name).Distinct().ToArray();
                Report.AppendLine(blockers.Length == 0 ? "exit ok  " + s.name : "EXIT BLOCKED " + s.name + " by " + string.Join(", ", blockers));
            }
            instance.Remove();
        }

        // ------------------------------------------------------------------ editor-side screenshots

        /// <summary>Renders every DevViews pose with the player's own camera, for a quick look without a build.</summary>
        public static void RenderViews(string outDir)
        {
            var player = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            var views = GameObject.Find("DevViews");
            if (player == null || views == null) return;
            var cam = player.PlayerCamera;
            var torch = player.Flashlight;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            int n = 0;
            foreach (Transform v in views.transform)
            {
                cam.transform.SetPositionAndRotation(v.position, v.rotation);
                torch.enabled = v.name.EndsWith("_F");
                cam.targetTexture = rt;
                cam.Render();
                if (n == 0) cam.Render();   // the very first frame has unloaded textures
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"view_{v.name}.png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(tex);
                n++;
            }
            // Debug pass: flat bright light and a plan view, to check geometry rather than mood.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ckBright") >= 0)
            {
                var atmo = UnityEngine.Object.FindFirstObjectByType<SceneAtmosphere>();
                atmo.Ambient = new Color(0.5f, 0.5f, 0.5f);
                atmo.Apply();
                RenderSettings.fog = false;
                foreach (Transform v in views.transform)
                {
                    cam.transform.SetPositionAndRotation(v.position, v.rotation);
                    torch.enabled = false;
                    Capture(cam, rt, Path.Combine(outDir, $"bright_{v.name}.png"));
                }
                var ceiling = GameObject.Find("Ceiling");
                if (ceiling != null) ceiling.SetActive(false);
                cam.orthographic = true;
                cam.orthographicSize = 11.2f;
                cam.transform.SetPositionAndRotation(new Vector3(0f, 20f, 0f), Quaternion.Euler(90f, 0f, 0f));
                var square = new RenderTexture(1500, 1500, 24, RenderTextureFormat.ARGB32);
                Capture(cam, square, Path.Combine(outDir, "top.png"));
                square.Release();
            }
            cam.targetTexture = null;
            rt.Release();
            Report.AppendLine($"{n} editor views rendered");
        }

        private static void Capture(Camera cam, RenderTexture rt, string file)
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
