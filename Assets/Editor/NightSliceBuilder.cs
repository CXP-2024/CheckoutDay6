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
    /// Generates Assets/Scenes/NightSlice.unity from code: the guest floor with its ring
    /// corridor and rooms, the dining and treatment rooms in the east wing, the stairs and the
    /// service floor below, with the player, everybody in the house and a NavMesh baked from
    /// colliders. The new floors are in NightSliceBuilder.Floors.cs; what belongs to one phase
    /// of the story (light, people, sound) is in NightSliceBuilder.Phases.cs.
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
    public static partial class NightSliceBuilder
    {
        public const string ScenePath = "Assets/Scenes/NightSlice.unity";

        private const float T = 0.2f;        // wall thickness
        private const float H = 2.8f;        // ceiling height
        private static float _h = H;         // and of the floor that walls are being built on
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
            /// <summary>How high it goes, if not as high as any door.</summary>
            public float Top;
        }

        private static Opening DoorAt(float s, float leafWidth = DoorW) => new Opening { S = s, W = leafWidth + Frame * 2f };
        private static Opening WindowAt(float s) => new Opening { S = s, W = WinW, Window = true };

        private static Transform _geo, _props, _dyn, _lights, _doors, _marks, _views;
        private static Material _crateWood, _cap, _trimWood, _doorWood, _furnitureWood, _brass, _darkMetal, _paper, _fabricWhite, _fabricDark, _glass, _signMat;
        private static Finish _fNone, _fCorridor, _fDorm, _fGuest, _fService, _fArchive;
        private static readonly StringBuilder Report = new StringBuilder();
        private static readonly List<NavMeshBuildMarkup> NavIgnore = new List<NavMeshBuildMarkup>();

        // ------------------------------------------------------------------ entry points

        [MenuItem("CheckoutDay6/Build Night Slice Scene")]
        public static void Build()
        {
            Report.Clear();
            NavIgnore.Clear();
            _level = 0f;
            _h = H;
            SliceKit.Begin();
            ConfigureProject();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _geo = Group("Geometry");
            _props = Group("Props");
            // Things that move at run time (cupboard doors, lids, papers, pickups) must stay
            // out of the static batch that "Props" is baked into.
            _dyn = Group("Dynamic");
            _lights = Group("Lights");
            _doors = Group("Doors");
            _marks = Group("Markers");
            _views = Group("DevViews");

            MakeMaterials();
            FloorMaterials();
            BuildShell();
            BuildNewFloors();
            BuildHallShell();
            BuildDoors();
            BuildNewDoors();
            BuildHallDoors();
            BuildStairGate();
            BuildFrontDoor();
            FurnishDorm();
            FurnishLinen();
            FurnishArchive();
            FurnishPantry();
            FurnishRoom006();
            DressCorridor();
            FurnishGuests();
            DressDoorstep();
            FurnishDining();
            FurnishTreatment();
            FurnishBelow();
            BuildLift();
            FurnishHall();
            FurnishOffice();
            LayTraces();
            BuildCardInHand();
            BuildLighting();
            BuildPhaseLight();
            BuildSixthLight();
            DressTitle();
            BuildMarkers();
            BuildPhaseViews();
            BuildSixthViews();

            SliceKit.MarkStatic(_geo.gameObject);
            SliceKit.MarkStatic(_props.gameObject);
            SliceKit.SaveMeshes();

            var player = BuildPlayer();
            var inspector = BuildInspector();
            When(inspector.gameObject, true, false, true);
            BuildPeople();
            BuildSixthPeople();
            BuildSystems(player);
            BuildEndings(player);
            SliceKit.SaveMeshes();
            BakeNavMesh(inspector);
            CheckDoorSwings();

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

        /// <summary>
        /// Batch entry: build the Windows player into Builds/NightSlice, or into the folder
        /// given after -ckBuildDir (for when the game in Builds/NightSlice is being played
        /// and its files cannot be replaced).
        /// </summary>
        public static void BuildPlayerBatch()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = (ArgValue("-ckBuildDir") ?? "Builds/NightSlice") + "/CheckoutDay6.exe",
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
            _crateWood = SliceKit.Textured("CrateWood", "wood_floor_worn", 0.8f, new Color(0.66f, 0.54f, 0.4f), 0.12f);
            _furnitureWood = SliceKit.Textured("FurnitureWood", "walnut_veneer", 1.2f, new Color(0.55f, 0.45f, 0.38f), 0.28f, 0.6f);
            _brass = Worn(SliceKit.Plain("Brass", new Color(0.74f, 0.56f, 0.28f), 0.62f, 0.9f), "worn_metal", 0.45f, 0.85f);
            _darkMetal = Worn(SliceKit.Plain("DarkMetal", new Color(0.2f, 0.2f, 0.21f), 0.5f, 0.8f), "worn_metal", 0.6f, 0.7f);
            _paper = SliceKit.Plain("Paper", new Color(0.82f, 0.78f, 0.66f), 0.1f);
            _fabricWhite = Cloth("FabricWhite", 0.32f, new Color(0.80f, 0.76f, 0.67f), 0.9f);
            PropMaterials();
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
            // The ceiling is laid in tiles rather than as one slab: a shadow map bends a
            // triangle that reaches far outside what it covers, and a roof made of two of
            // them let moonlight in along the tops of the walls.
            var roof = new GameObject("Ceiling").transform;
            roof.SetParent(_geo, false);
            const int tilesX = 6, tilesZ = 8;
            for (int i = 0; i < tilesX; i++)
                for (int j = 0; j < tilesZ; j++)
                {
                    // Over the stairs there is no ceiling: they go on up into the hall.
                    if ((i == 2 || i == 3) && j < 2) continue;
                    Slab($"Ceiling_{i}_{j}", Mathf.Lerp(-7.4f, 7.4f, i / (float)tilesX), Mathf.Lerp(-7.4f, 7.4f, (i + 1) / (float)tilesX),
                        Mathf.Lerp(-10.4f, 10.4f, j / (float)tilesZ), Mathf.Lerp(-10.4f, 10.4f, (j + 1) / (float)tilesZ), H, H + 0.25f, ceiling, false, roof);
                }

            Finish N = _fNone, C = _fCorridor, D = _fDorm, G = _fGuest, S = _fService, A = _fArchive, K = _fDining, M = _fClinic, R = _fStair;

            // Exterior. "Left" of a wall is the side to your left walking from the first point to the second.
            Wall(-7.2f, -10.2f, -7.2f, -5.2f, N, D, true, false, WindowAt(2.5f));
            Wall(-7.2f, -5.2f, -7.2f, 5.2f, N, C, false, false, LiftAt(1.1f), WindowAt(3.2f), WindowAt(7.2f));
            Wall(-7.2f, 5.2f, -7.2f, 10.2f, N, G, false, true, WindowAt(2.6f));
            Wall(7.2f, -10.2f, 7.2f, -5.2f, S, K, true, false);
            Wall(7.2f, -5.2f, 7.2f, -1.4f, C, K, false, false, DoorAt(1.3f));
            Wall(7.2f, -1.4f, 7.2f, 5.2f, C, M, false, false, DoorAt(1.6f));
            Wall(7.2f, 5.2f, 7.2f, 10.2f, N, N, false, true);
            Wall(-7.2f, -10.2f, -2.4f, -10.2f, D, N, true, false);
            Wall(-2.4f, -10.2f, 2.4f, -10.2f, R, N, false, false);
            Wall(2.4f, -10.2f, 7.2f, -10.2f, S, N, false, true);
            Wall(-7.2f, 10.2f, 0f, 10.2f, N, G, true, false);
            Wall(0f, 10.2f, 3.6f, 10.2f, N, G, false, false);
            Wall(3.6f, 10.2f, 7.2f, 10.2f, N, N, false, true);

            // Corridor / room walls.
            Wall(-7.2f, 5.2f, 0f, 5.2f, G, C, true, false, DoorAt(1.8f), DoorAt(5.4f));
            Wall(0f, 5.2f, 3.6f, 5.2f, G, C, false, false, DoorAt(1.8f));
            Wall(3.6f, 5.2f, 7.2f, 5.2f, N, C, false, true, DoorAt(1.8f));
            Wall(0f, 5.2f, 0f, 10.2f, G, G, true, true);
            Wall(3.6f, 5.2f, 3.6f, 10.2f, G, N, true, true);

            Wall(-7.2f, -5.2f, -2.4f, -5.2f, C, D, true, false, DoorAt(2.4f));
            Wall(-2.4f, -5.2f, 2.4f, -5.2f, C, R, false, false, DoorAt(2.4f, 1.2f));
            Wall(2.4f, -5.2f, 7.2f, -5.2f, C, S, false, true, DoorAt(2.4f));
            Wall(-2.4f, -10.2f, -2.4f, -5.2f, D, R, true, true);
            Wall(2.4f, -10.2f, 2.4f, -5.2f, R, S, true, true);

            // Core.
            Wall(-5f, 3f, 0f, 3f, C, S, true, false, DoorAt(2.5f));
            Wall(0f, 3f, 5f, 3f, C, A, false, true);
            Wall(-5f, -3f, 0f, -3f, S, C, true, false);
            Wall(0f, -3f, 5f, -3f, A, C, false, true);
            Wall(-5f, -3f, -5f, 3f, C, S, true, true);
            Wall(5f, -3f, 5f, 3f, A, C, true, true, DoorAt(3f));
            Wall(0f, -3f, 0f, 3f, S, A, true, true);
        }

        private static void Slab(string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat, bool collider = true, Transform parent = null)
        {
            var size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            var center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : _geo, false);
            go.transform.position = center;
            go.AddComponent<MeshFilter>().sharedMesh = SliceKit.WorldBox(size, center);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>().size = size;
        }

        private static void Wall(float ax, float az, float bx, float bz, Finish left, Finish right, bool extendA, bool extendB, params Opening[] openings)
        {
            Vector3 a = new Vector3(ax, _level, az), b = new Vector3(bx, _level, bz);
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
                if (s0 > cursor) WallPiece(go.transform, cursor, s0, 0f, _h, left, right);
                if (op.Window)
                {
                    WallPiece(go.transform, s0, s1, 0f, SillH, left, right);
                    WallPiece(go.transform, s0, s1, SillH + WinH, _h, left, right);
                    WindowFrame(go.transform, op.S);
                }
                else
                {
                    WallPiece(go.transform, s0, s1, op.Top > 0f ? op.Top : DoorH + Frame, _h, left, right);
                }
                cursor = s1;
            }
            if (cursor < end) WallPiece(go.transform, cursor, end, 0f, _h, left, right);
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
            if (f.Crown && y1 > _h - 0.01f)
                SliceKit.Piece("Crown", wall, new Vector3(mid, _h - 0.04f, side * (face + 0.02f)), new Vector3(len, 0.08f, 0.04f), f.Trim);
        }

        private static void WindowFrame(Transform wall, float s)
        {
            var root = new GameObject("Window").transform;
            root.SetParent(wall, false);
            root.localPosition = new Vector3(s, SillH, 0f);
            float d = T + 0.06f;
            // The board stands 12 mm proud of the wall below it. Flush, its top and the wall's
            // top share a plane and the two flicker through each other.
            SliceKit.Piece("Sill", root, new Vector3(0f, -0.008f, -0.03f), new Vector3(WinW + 0.12f, 0.04f, d + 0.1f), _trimWood);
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
            root.position = new Vector3(x, _level, z);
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

            // Lever handles turn on their own spindle, one per face; index 0 is the +Z face.
            var levers = new List<Transform>();
            foreach (float s in new[] { 1f, -1f })
            {
                float hx = width - 0.09f;
                Made("brassware", "DoorRose", pivot, new Vector3(hx, 1.02f, s * leafT * 0.5f), s > 0f ? 0f : 180f);
                var spindle = Child(pivot, "Handle", new Vector3(hx, 1.04f, s * (leafT * 0.5f + 0.03f)));
                Made("brassware", s > 0f ? "DoorLeverL" : "DoorLeverR", spindle, new Vector3(0f, 0f, s * -0.03f), s > 0f ? 0f : 180f, null, "Lever");
                levers.Add(spindle);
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
            sign.SignFont = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/SourceHanSerifCN-Regular.otf");
            sign.SignShaderTemplate = _signMat;

            if (lightUnderDoor)
            {
                var glow = SliceKit.Emissive("DoorGlow", new Color(1f, 0.8f, 0.5f), new Color(2.6f, 1.7f, 0.8f));
                SliceKit.Piece("Glow", root, new Vector3(0f, 0.007f, plateSide * 0.03f), new Vector3(width - 0.08f, 0.012f, 0.02f), glow);
                var l = NewLight("GlowLight", root, Vector3.zero, LightType.Point, new Color(1f, 0.74f, 0.45f), 1.6f, 2.2f, false);
                l.transform.localPosition = new Vector3(0f, 0.06f, plateSide * 0.3f);
            }

            var door = root.gameObject.AddComponent<DoorInteractable>();
            door.DoorName = char.IsDigit(label[0]) ? label + " 房门" : label + "的门";
            door.HingePivot = pivot;
            door.Levers = levers.ToArray();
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
            SliceKit.Piece("Floor", root, new Vector3(0f, 0.085f, 0f), new Vector3(w - 0.05f, 0.01f, d - 0.03f), _furnitureWood);

            // The doors really open. They hang on their own root outside the static batch.
            var doors = new GameObject(name + "_Doors").transform;
            doors.SetParent(_dyn, false);
            doors.SetPositionAndRotation(root.position, root.rotation);

            float dh = ht - 0.13f;
            // Louvred doors: from inside, the player really does look out between the slats.
            float dw = w * 0.5f - 0.016f, dz = d * 0.5f - 0.011f, y0 = 0.09f;
            const float stile = 0.045f, rail = 0.07f, pitch = 0.054f;
            var leaf = new Dictionary<float, Transform>();
            var outer = new Dictionary<float, Transform>();
            var inner = new Dictionary<float, Transform>();
            foreach (float s in new[] { -1f, 1f })
            {
                float cx = s * (w * 0.25f - 0.002f);
                Vector3 hp = new Vector3(s * (w * 0.5f - 0.006f), 0f, dz);
                var hinge = Child(doors, s < 0f ? "DoorA" : "DoorB", hp);
                SliceKit.Piece("StileA", hinge, new Vector3(cx - dw * 0.5f + stile * 0.5f, y0 + dh * 0.5f, dz) - hp, new Vector3(stile, dh, 0.022f), _doorWood);
                SliceKit.Piece("StileB", hinge, new Vector3(cx + dw * 0.5f - stile * 0.5f, y0 + dh * 0.5f, dz) - hp, new Vector3(stile, dh, 0.022f), _doorWood);
                SliceKit.Piece("RailBottom", hinge, new Vector3(cx, y0 + rail * 0.5f, dz) - hp, new Vector3(dw - stile * 2f, rail, 0.022f), _doorWood);
                SliceKit.Piece("RailTop", hinge, new Vector3(cx, y0 + dh - rail * 0.5f, dz) - hp, new Vector3(dw - stile * 2f, rail, 0.022f), _doorWood);
                for (float y = y0 + rail + pitch * 0.5f; y < y0 + dh - rail - pitch * 0.4f; y += pitch)
                {
                    var slat = SliceKit.Piece("Slat", hinge, new Vector3(cx, y, dz) - hp, new Vector3(dw - stile * 2f, 0.027f, 0.006f), _doorWood);
                    slat.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                }
                Made("brassware", "Pull", hinge, new Vector3(s * 0.045f, 1.02f, dz + 0.011f) - hp, 0f, null, "Knob");
                leaf[s] = hinge;
                outer[s] = Child(hinge, "GripOutside", new Vector3(s * 0.05f, 1.06f, d * 0.5f + 0.03f) - hp);
                inner[s] = Child(hinge, "GripInside", new Vector3(s * 0.07f, 1.18f, dz - 0.03f) - hp);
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
            spot.ExitPoint = Child(root, "ExitPoint", new Vector3(0f, 0f, d * 0.5f + 0.62f));
            spot.CheckPoint = Child(root, "CheckPoint", new Vector3(0f, 0f, d * 0.5f + 0.9f));
            // Each leaf swings outward: the one hinged on -X turns one way, its twin the other.
            spot.Leaves = new[] { leaf[-1f], leaf[1f] };
            spot.LeafOpenEuler = new[] { new Vector3(0f, -104f, 0f), new Vector3(0f, 104f, 0f) };
            // Left hand first. Standing in front and facing the wardrobe, the left hand is on
            // its +X side; standing inside and facing out, on its -X side.
            spot.OuterGrips = new[] { outer[1f], outer[-1f] };
            spot.InnerGrips = new[] { inner[-1f], inner[1f] };
            return spot;
        }

        /// <summary>
        /// A packing crate nailed together from boards, with a hinged lid and one wider gap
        /// between the boards at eye level for whoever is crouched inside. Front is +Z.
        /// </summary>
        private static HidingSpot HideCrate(string name, float x, float z, float yaw)
        {
            const float w = 1.2f, d = 0.82f, t = 0.022f, board = 0.15f, gap = 0.014f, slit = 0.04f, post = 0.045f;
            var root = new GameObject(name).transform;
            root.SetParent(_props, false);
            root.position = new Vector3(x, 0f, z);
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            float y = 0.02f, eye = 0.5f;
            for (int i = 0; i < 5; i++)
            {
                float cy = y + board * 0.5f;
                // Boards are not all cut to the same length.
                float trim = (i % 2 == 0 ? 0.0f : 0.012f);
                SliceKit.Piece("BoardF", root, new Vector3(0f, cy, d * 0.5f - t * 0.5f), new Vector3(w - trim, board, t), _crateWood);
                SliceKit.Piece("BoardB", root, new Vector3(0f, cy, -d * 0.5f + t * 0.5f), new Vector3(w - trim, board, t), _crateWood);
                SliceKit.Piece("BoardL", root, new Vector3(-w * 0.5f + t * 0.5f, cy, 0f), new Vector3(t, board, d - t * 2f), _crateWood);
                SliceKit.Piece("BoardR", root, new Vector3(w * 0.5f - t * 0.5f, cy, 0f), new Vector3(t, board, d - t * 2f), _crateWood);
                y += board;
                if (i == 2)
                {
                    eye = y + slit * 0.5f;
                    y += slit;
                }
                else
                {
                    y += gap;
                }
            }
            float top = y - gap;
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    SliceKit.Piece("Post", root, new Vector3(sx * (w * 0.5f - t - post * 0.5f), top * 0.5f, sz * (d * 0.5f - t - post * 0.5f)), new Vector3(post, top, post), _crateWood);
            SliceKit.Piece("Bottom", root, new Vector3(0f, 0.012f, 0f), new Vector3(w - 0.01f, 0.022f, d - 0.01f), _crateWood);

            // Lid: five boards on two battens, hinged along the back edge.
            var lidRoot = new GameObject(name + "_Lid").transform;
            lidRoot.SetParent(_dyn, false);
            lidRoot.SetPositionAndRotation(root.position, root.rotation);
            var hinge = Child(lidRoot, "Hinge", new Vector3(0f, top + 0.004f, -d * 0.5f - 0.012f));
            float lidD = d + 0.03f, lidBoard = lidD / 5f;
            for (int i = 0; i < 5; i++)
                SliceKit.Piece("LidBoard", hinge, new Vector3(0f, t * 0.5f, lidBoard * (i + 0.5f)), new Vector3(w + 0.03f, t, lidBoard - 0.007f), _crateWood);
            foreach (float sx in new[] { -0.36f, 0.36f })
                SliceKit.Piece("Batten", hinge, new Vector3(sx, -0.011f, lidD * 0.5f + 0.006f), new Vector3(0.075f, 0.022f, d - 0.14f), _crateWood);

            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, (top + 0.03f) * 0.5f, 0f);
            box.size = new Vector3(w, top + 0.03f, d);

            var spot = root.gameObject.AddComponent<HidingSpot>();
            spot.DisplayName = "木箱";
            spot.SpotType = HidingType.WoodenCrate;
            spot.EyeHeight = eye;
            spot.EntryNoiseRadius = 6.5f;
            spot.HidePoint = Child(root, "HidePoint", new Vector3(0f, 0f, -0.04f));
            spot.ExitPoint = Child(root, "ExitPoint", new Vector3(0f, 0f, d * 0.5f + 0.6f));
            spot.CheckPoint = Child(root, "CheckPoint", new Vector3(0f, 0f, d * 0.5f + 0.9f));
            spot.Leaves = new[] { hinge };
            // Front edge up and back.
            spot.LeafOpenEuler = new[] { new Vector3(-80f, 0f, 0f) };
            var front = Child(hinge, "GripOutside", new Vector3(0.16f, 0f, lidD + 0.01f));
            spot.OuterGrips = new[] { front, front };
            spot.InnerGrips = new[]
            {
                Child(hinge, "GripInsideL", new Vector3(-0.14f, -0.02f, lidD * 0.62f)),
                Child(hinge, "GripInsideR", new Vector3(0.14f, -0.02f, lidD * 0.62f))
            };
            Report.AppendLine($"crate {name}: top {top:F3}, eye slit at {eye:F3}");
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
            // The bedstead is the one the treatment room has.
            var frame = SliceKit.Prop("old_bed_frame", root, Vector3.zero, 90f, 1f, false);
            frame.transform.localPosition = Vector3.zero;
            frame.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Report.AppendLine("staff bedstead " + SliceKit.WorldBounds(frame).size.ToString("F2"));
            const float springs = 0.46f;
            Made("bedding", "Mattress", root, Vector3.up * springs, 0f, _ticking);
            Made("bedding", "Pillow", root, Vector3.up * springs, 0f, _linen);
            Made("bedding", "Blanket", root, Vector3.up * springs, 0f, _blanket);
            Made("bedding", "SheetFold", root, Vector3.up * springs, 0f, _linen);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.34f, 0f);
            box.size = new Vector3(2.0f, 0.68f, 0.92f);
            var bed = root.gameObject.AddComponent<BedInteractable>();
            // Head on the pillow, feet toward +X.
            bed.Pillow = Child(root, "PillowPoint", new Vector3(-0.62f, 0.70f, 0f));
            bed.Pillow.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        /// <summary>A loose sheet with its text baked onto the upper face. Lies flat, long side along local Z.</summary>
        private static GameObject Paper(string name, Vector3 pos, float yaw, Vector2 size, Material face, Material back)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_dyn, false);
            go.transform.position = pos + Vector3.up * 0.002f;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = SliceKit.Register(SliceFx.Sheet(size, "Sheet_" + name));
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { face, back };
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x + 0.09f, 0.08f, size.y + 0.08f);
            box.center = new Vector3(0f, 0.03f, 0f);
            NavIgnore.Add(new NavMeshBuildMarkup { root = go.transform, ignoreFromBuild = true });
            return go;
        }

        private static void LinenStack(Vector3 pos, float yaw, int folds)
        {
            for (int i = 0; i < folds; i++)
            {
                var p = Made("bedding", "Linen" + i % 3, _props, Vector3.zero, 0f, _linen);
                p.transform.position = pos + Vector3.up * (i * 0.0425f);
                p.transform.rotation = Quaternion.Euler(0f, yaw + (i % 2 == 0 ? 1.5f : -2f), 0f);
            }
        }

        // ------------------------------------------------------------------ rooms

        private static void FurnishDorm()
        {
            StaffBed(-5.9f, -9.55f, 0f);
            SliceKit.Prop("ClassicConsole_01", _props, new Vector3(-2.82f, 0f, -7.6f), 90f);
            // The lamp's two arms fold in one plane; that plane runs along the wall, clear of it,
            // with the head coming back over the desk towards the note.
            DeskLamp(new Vector3(-2.75f, 0.95f, -8.07f), 290f);
            SliceKit.Prop("ArmChair_01", _props, new Vector3(-6.0f, 0f, -5.82f), 180f);
            Wardrobe("Spot_DormWardrobe", -3.3f, -9.8f, 0f);
            SliceKit.Prop("steel_frame_shelves_01", _props, new Vector3(-6.85f, 0f, -6.0f), 90f);
            SliceKit.Prop("vintage_suitcase", _props, new Vector3(-4.55f, 0f, -9.75f), 10f, 0.42f);
            SliceKit.Prop("metal_toolbox", _props, new Vector3(-6.8f, 0.0f, -6.9f), 70f);

            const string warningTitle = "压在台灯下面的纸条";
            string warningBody =
                "给下一个来顶班的人：\n\n" +
                "别信管家说的“提前离职”。我没走成。\n\n" +
                "夜里别在走廊上跑，查房的那个护士听得见。她开枪之前会先喊话、先瞄准，那一两秒就是你的命——躲到拐角后面去，让她看不见你。\n\n" +
                "布草间最里面那排架子，床单底下，我藏了一把档案室的备用钥匙。去看看六号那天的安排，看完你就明白我为什么要跑。\n\n" +
                "路过 008 的时候蹲下来走。里面的东西听得见脚步。\n\n" +
                "——还没来得及走的人";
            // The house notepaper is a little squarer than a metric sheet; every note keeps its shape.
            var warningSize = new Vector2(0.2f, 0.27f);
            var warningFace = SliceFx.BakeNote("warning", SliceFx.NoteStyle.Handwritten, warningTitle, warningBody, Report, out var warningBack);
            var note = Paper("Note_Warning", new Vector3(-2.82f, 0.95f, -7.35f), 82f, warningSize, warningFace, warningBack).AddComponent<NoteInteractable>();
            note.NoteId = "warning";
            note.Title = warningTitle;
            note.Prompt = "[E] 拿起纸条";
            note.Size = warningSize;
            note.Body = warningBody;
        }

        /// <summary>
        /// Yaw 200 lays the arms along world X with the head towards -X; every 90 degrees more
        /// turns that a quarter clockwise seen from above. The plane of the arms has to stay
        /// 20 cm off any wall, or the elbow and the shade end up inside it.
        /// </summary>
        private static void DeskLamp(Vector3 at, float yaw)
        {
            var lamp = SliceKit.Prop("desk_lamp_arm_01", _props, at, yaw, 1f, false);
            // The model's flex is a curve that does not survive export; only its two end
            // sleeves do, and they hang in the air beside the lamp.
            foreach (var r in lamp.GetComponentsInChildren<Renderer>(true))
                if (r.name.EndsWith("_wire")) r.enabled = false;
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
            var keySpot = new GameObject("Pickup_ServiceKey").transform;
            keySpot.SetParent(_dyn, false);
            // At the front edge of the board: the shelf unit has one box collider around all of it,
            // so the key's own collider has to stick out of that box to be reachable.
            keySpot.position = new Vector3(-4.46f, boardHigh, -2.43f);
            keySpot.rotation = Quaternion.Euler(0f, 15f, 0f);
            // The key and its tag leave in the player's hand; the sheet it was under stays.
            var key = Child(keySpot, "Key", Vector3.zero);
            Made("brassware", "Key", key, Vector3.zero, 0f, null, "Shaft");
            // A paper tag big enough to catch the torch from across the room.
            Made("brassware", "KeyTag", key, Vector3.zero, 0f, null, "Tag");
            // The sheet it was hidden under, pulled half aside.
            var sheet = Made("bedding", "Linen1", keySpot, new Vector3(0.1f, 0f, -0.12f), 0f, _linen, "Sheet");
            sheet.transform.localScale = new Vector3(0.86f, 0.95f, 0.88f);
            sheet.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
            var kb = keySpot.gameObject.AddComponent<BoxCollider>();
            kb.size = new Vector3(0.24f, 0.12f, 0.3f);
            kb.center = new Vector3(0f, 0.04f, 0.02f);
            var pick = keySpot.gameObject.AddComponent<PickupInteractable>();
            pick.Item = ItemId.ServiceKey;
            pick.Prompt = "[E] 拿走钥匙";
            pick.PersistId = "service_key";
            pick.Carried = key;
            pick.GripSize = 0.012f;
        }

        private static void FurnishArchive()
        {
            foreach (float z in new[] { -2.0f, -0.8f, 0.4f })
                SliceKit.Prop("drawer_cabinet", _props, new Vector3(0.38f, 0f, z), 90f);
            SliceKit.Prop("vintage_cabinet_01", _props, new Vector3(1.9f, 0f, 2.55f), 180f);
            SliceKit.Prop("ClassicConsole_01", _props, new Vector3(2.7f, 0f, -2.58f), 0f);
            DeskLamp(new Vector3(3.2f, 0.95f, -2.58f), 200f);
            SliceKit.Prop("WoodenChair_01", _props, new Vector3(2.7f, 0f, -1.75f), 180f, 0.55f);
            Wardrobe("Spot_ArchiveCabinet", 4.1f, 2.6f, 180f, "立柜");

            const string noticeTitle = "内部通知　不得张贴";
            string noticeBody =
                "事由：第六日封楼安排\n\n" +
                "一、第六日 18:00 起，本楼全部出入口执行物理封闭。\n\n" +
                "二、撤离名单：管理层 4 人，疗程医师 2 人，疗程记录与样本全部随行。\n\n" +
                "三、在册住客、临时员工不在撤离名单内，封楼前不得告知。\n\n" +
                "四、夜班提神茶照常向留守员工供应，剂量按对照组方案执行，直至封楼。\n\n" +
                "五、008 房按“已退房”登记，不再另行处置。\n\n" +
                "　　　　　　　　　　　　　　　　管家办公室";
            var noticeSize = new Vector2(0.21f, 0.2834f);
            var noticeFace = SliceFx.BakeNote("seal_notice", SliceFx.NoteStyle.Official, noticeTitle, noticeBody, Report, out var noticeBack);
            var notice = Paper("Note_SealNotice", new Vector3(2.55f, 0.95f, -2.52f), -8f, noticeSize, noticeFace, noticeBack).AddComponent<NoteInteractable>();
            notice.NoteId = "seal_notice";
            notice.Title = noticeTitle;
            notice.Prompt = "[E] 拿起这份通知";
            notice.Size = noticeSize;
            notice.TakenAfterRead = true;
            notice.PersistId = "seal_notice";
            notice.NoiseOnTake = 14f;
            notice.LineOnTake = "（抽屉被带了一下，哐地一声撞回去。太响了。）";
            notice.Body = noticeBody;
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

            var med = SliceKit.Prop("medical_box", _dyn, new Vector3(4.9f, 0.55f, -7.6f), 20f);
            med.name = "Pickup_Medkit";
            var pick = med.AddComponent<PickupInteractable>();
            pick.GripSize = SliceKit.WorldBounds(med).size.y;
            pick.Item = ItemId.Medkit;
            pick.Prompt = "[E] 拿走医疗包";
            pick.PersistId = "medkit_pantry";
            NavIgnore.Add(new NavMeshBuildMarkup { root = med.transform, ignoreFromBuild = true });
        }

        private static void FurnishRoom006()
        {
            SliceKit.Prop("GothicBed_01", _props, new Vector3(1.05f, 0f, 9.03f), 180f);
            SliceKit.Prop("ClassicNightstand_01", _props, new Vector3(2.2f, 0f, 9.84f), 180f);
            SliceKit.Prop("ArmChair_01", _props, new Vector3(0.72f, 0f, 6.5f), 40f);
            Wardrobe("Spot_006Wardrobe", 3.2f, 7.4f, -90f);
        }

        private static void DressCorridor()
        {
            SliceKit.Prop("Sofa_01", _props, new Vector3(-5.5f, 0f, 0f), 90f);
            SliceKit.Prop("korean_fire_extinguisher_01", _props, new Vector3(6.9f, 0f, -4.85f), -90f, 1f, false);
            _signBy008 = SliceKit.Prop("WetFloorSign_01", _props, new Vector3(4.55f, 0f, 4.75f), -20f, 1f, false);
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

            LaidTray("008", _props, new Vector3(6.15f, 0f, 4.9f), -8f);
        }

        // ------------------------------------------------------------------ the title screen's set

        private static GameObject _titleSet, _signBy008;
        private static Light _titleSpill, _titleLamp;
        private static Transform _titlePasser;
        private static readonly Vector3 PasserFrom = new Vector3(6.25f, 0.9f, 8.8f), PasserTo = new Vector3(6.22f, 0.9f, 5.63f);

        /// <summary>
        /// Behind 008, for the title screen only: a lamp, the lit wall seen through the gap
        /// of the door, something that comes up to the door and stands in the light, and
        /// dust in what falls through into the corridor. Saved switched off; TitleStage
        /// turns it on while the title is up.
        /// </summary>
        private static void DressTitle()
        {
            _titleSet = new GameObject("TitleSet");
            var set = _titleSet.transform;
            Color warm = new Color(1f, 0.64f, 0.34f);

            // What the open door shows: a strip of the room's own wall and floor in lamplight.
            var wall = SliceKit.Textured("Wall_Guest", "beige_wall_001", 2.0f, new Color(0.92f, 0.84f, 0.7f), 0.12f);
            var floor = SliceKit.Textured("Floor_Guest", "herringbone_parquet", 1.6f, new Color(0.72f, 0.6f, 0.5f), 0.45f);
            SliceKit.Piece("Wall", set, new Vector3(7.07f, 1.4f, 6.6f), new Vector3(0.02f, 2.8f, 2.6f), wall);
            SliceKit.Piece("Floor", set, new Vector3(5.6f, -0.01f, 6.6f), new Vector3(3.2f, 0.02f, 2.6f), floor);
            _titleLamp = NewLight("RoomLamp", set, new Vector3(6.2f, 1.7f, 6.3f), LightType.Point, warm, 8.5f, 3.6f, false);

            // The lamp itself stands deep in the room; what leaves through the door falls
            // across the carpet toward whoever is watching.
            _titleSpill = NewLight("Spill", set, new Vector3(6.6f, 1.25f, 6.55f), LightType.Spot, warm, 420f, 10f, true);
            _titleSpill.transform.rotation = Quaternion.LookRotation(new Vector3(5.78f, 0.5f, 5.5f) - _titleSpill.transform.position);
            _titleSpill.spotAngle = 56f;
            _titleSpill.innerSpotAngle = 22f;
            _titleSpill.shadowStrength = 1f;

            // The title is printed darker than the night is played: the corridor sinks, the
            // doorway is the one thing left burning. Gone with the rest of the set.
            var grade = NewProfile("NightSlice_TitleGrade");
            var tone = AddTo<ColorAdjustments>(grade);
            tone.postExposure.Override(-0.4f);
            tone.contrast.Override(14f);
            tone.saturation.Override(-12f);
            tone.colorFilter.Override(new Color(1f, 0.95f, 0.88f));
            var edge = AddTo<Vignette>(grade);
            edge.intensity.Override(0.46f);
            edge.smoothness.Override(0.55f);
            edge.color.Override(Color.black);
            EditorUtility.SetDirty(grade);
            LensVolume("TitleGrade", set, grade, 12f).weight = 1f;

            // Only ever seen as the light going out: it fills the doorway as the eye sees it.
            _titlePasser = SliceKit.Piece("Passer", set, PasserFrom, new Vector3(0.6f, 1.8f, 0.56f), _cap).transform;

            var moteMat = SliceFx.SpriteMaterial("DustMote", SliceFx.PuffTexture(), new Color(1f, 0.8f, 0.55f, 0.5f), true);
            var dustGo = new GameObject("Dust");
            dustGo.transform.SetParent(set, false);
            dustGo.transform.position = new Vector3(4.6f, 1.0f, 4.2f);
            var ps = dustGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.004f, 0.02f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.012f);
            main.startColor = new Color(1f, 1f, 1f, 0.55f);
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 18f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(2.4f, 1.8f, 2.0f);
            shape.randomDirectionAmount = 1f;
            var drift = ps.noise;
            drift.enabled = true;
            drift.strength = 0.012f;
            drift.frequency = 0.35f;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = grad;
            var rend = dustGo.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = moteMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;

            _titleSet.SetActive(false);
        }

        /// <summary>The camera the title is filmed with, and the component that runs the set.</summary>
        private static void BuildTitleStage(FirstPersonController player)
        {
            var root = new GameObject("TitleStage");
            _titleSet.transform.SetParent(root.transform, true);

            var camGo = new GameObject("TitleCamera") { layer = 2 };
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.position = new Vector3(1.5f, 1.0f, 3.45f);
            camGo.transform.rotation = Quaternion.Euler(-1f, 76f, 1.2f);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.018f, 0.034f);
            cam.allowHDR = true;
            cam.depth = 1f;
            cam.enabled = false;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.renderShadows = true;

            var stage = root.AddComponent<TitleStage>();
            stage.StageCamera = cam;
            stage.PlayerCamera = player.PlayerCamera;
            stage.Door = GameObject.Find("Door_008").GetComponent<DoorInteractable>();
            stage.Ajar = -35f;
            stage.Set = _titleSet;
            stage.Spill = _titleSpill;
            stage.Lamp = _titleLamp;
            stage.Passer = _titlePasser;
            stage.PasserFrom = PasserFrom;
            stage.PasserTo = PasserTo;
            // Out of the shot: the plastic floor sign, and the inspector, who has not come up yet.
            var hidden = new List<Renderer>();
            if (_signBy008 != null) hidden.AddRange(_signBy008.GetComponentsInChildren<Renderer>());
            var inspector = UnityEngine.Object.FindFirstObjectByType<InspectorAI>();
            if (inspector != null) hidden.AddRange(inspector.GetComponentsInChildren<Renderer>());
            stage.Hidden = hidden.ToArray();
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
            Color warm = new Color(1f, 0.7f, 0.4f);
            NoShadow(Made("lamps", "Sconce", root, Vector3.zero));
            var shade = NoShadow(Made("lamps", "SconceShade", root, Vector3.zero, 0f, Lampshade(lit ? "SconceShade_On" : "SconceShade_Off", lit ? warm * 1.5f : Color.black), "Shade"));
            if (!lit) return;

            var l = NewLight("Light", root, Vector3.zero, LightType.Point, warm, intensity, 7.5f, true);
            l.transform.localPosition = new Vector3(0f, 0.08f, 0.27f);
            if (instability > 0f)
            {
                var f = root.gameObject.AddComponent<FlickerLight>();
                f.Target = l;
                f.Shade = shade.GetComponent<MeshRenderer>();
                f.EmissionColor = warm * 1.5f;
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
            _atmosphere = atmosphere;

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
            // Everything between the moon and the room has to be in the shadow map as it
            // is. With the default near plane the roof and outer walls lie in front of it
            // and are flattened onto it, which let a wedge of moonlight in under the ceiling
            // from some angles. 32 m is more than the building measures along the light.
            moon.shadowNearPlane = 32f;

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
            var dorm = NewLight("DormLamp", _lights, new Vector3(-2.74f, 1.5f, -7.82f), LightType.Spot, new Color(1f, 0.76f, 0.5f), 14f, 6f, true);
            dorm.spotAngle = 115f;
            dorm.innerSpotAngle = 60f;
            dorm.transform.rotation = Quaternion.Euler(70f, -45f, 0f);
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
            // Fine and light, and nearly gone in the highlights. GameHUD turns the amount
            // with the settings stroke and with how hunted the player is.
            grain.intensity.Override(GameHUD.FilmGrainAtRest);
            grain.response.Override(0.8f);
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
            _look = vol;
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
            View("17_Dorm_Lamp_Side", -3.3f, -9.2f, 15f, -12f);
            View("18_Dorm_Window", -6.3f, -7.2f, 255f, 40f);
            View("19_Archive_Lamp", 2.2f, -1.3f, 140f, 2f);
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
            torch.spotAngle = 66f;
            torch.innerSpotAngle = 16f;
            torch.gameObject.layer = 2;

            var fpc = go.AddComponent<FirstPersonController>();
            fpc.PlayerCamera = cam;
            fpc.Flashlight = torch;
            go.AddComponent<PlayerInteractor>().InteractRange = 2.0f;

            // A faint fill by the eyes for reading: it is what "your eyes adjust" looks like.
            var read = NewLight("ReadLight", camGo.transform, Vector3.zero, LightType.Point, new Color(1f, 0.93f, 0.82f), 0.5f, 1.2f, false);
            read.transform.localPosition = new Vector3(0.05f, 0.06f, 0.04f);
            read.enabled = false;
            var actions = go.AddComponent<PlayerActions>();
            actions.ReadLight = read;
            // The page lights itself while held; this only keeps the hand from going black, and any more bleaches it.
            actions.ReadLightIntensity = 0.16f;

            fpc.Arms = BuildViewArms(camGo.transform, cam, fpc, torch);
            SliceKit.SetLayerRecursive(_crowbarView.gameObject, 2);
            actions.Crowbar = _crowbarView;
            SliceKit.SetLayerRecursive(_cardView.gameObject, 2);
            actions.Card = _cardView;
            return fpc;
        }

        private static readonly (HumanBodyBones first, string biped)[] LeftFingerBones =
        {
            (HumanBodyBones.LeftThumbProximal, "L Finger0"), (HumanBodyBones.LeftIndexProximal, "L Finger1"),
            (HumanBodyBones.LeftMiddleProximal, "L Finger2"), (HumanBodyBones.LeftRingProximal, "L Finger3"),
            (HumanBodyBones.LeftLittleProximal, "L Finger4")
        };

        private static readonly (HumanBodyBones first, string biped)[] RightFingerBones =
        {
            (HumanBodyBones.RightThumbProximal, "R Finger0"), (HumanBodyBones.RightIndexProximal, "R Finger1"),
            (HumanBodyBones.RightMiddleProximal, "R Finger2"), (HumanBodyBones.RightRingProximal, "R Finger3"),
            (HumanBodyBones.RightLittleProximal, "R Finger4")
        };

        /// <summary>
        /// The player's own arms: a ready-made staff character hung from the camera with its
        /// head shrunk away at run time. <see cref="ViewArms"/> poses the arms by limb IK and
        /// the fingers from poses baked here. The torch model sits in the right hand and carries the torch light.
        /// </summary>
        /// <summary>The same arms, alone, for the pose lab.</summary>
        public static ViewArms LabArms(Transform camT, Camera cam, Light torch, StringBuilder report, IList<HandPoseBaker.Def> extraPoses)
        {
            Report.Clear();
            ViewArms arms = BuildViewArms(camT, cam, null, torch, extraPoses);
            report.Append(Report);
            return arms;
        }

        /// <summary>
        /// Removes the loose parts that hang off a prop (a torch's wrist strap): every separate
        /// shell of the mesh that reaches well outside the body it is tied to.
        /// </summary>
        private static void StripDangling(GameObject model)
        {
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
            {
                Mesh src = mf.sharedMesh;
                if (src == null) continue;
                Vector3[] v = src.vertices;
                int n = v.Length;
                if (n == 0) continue;
                var parent = new int[n];
                for (int i = 0; i < n; i++) parent[i] = i;
                int Find(int i)
                {
                    while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
                    return i;
                }
                void Union(int x, int y)
                {
                    x = Find(x); y = Find(y);
                    if (x != y) parent[x] = y;
                }
                // Vertices split by a UV seam still belong to the same shell.
                float q = 20000f / Mathf.Max(1e-6f, src.bounds.size.magnitude);
                var seen = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < n; i++)
                {
                    Vector3Int key = Vector3Int.RoundToInt(v[i] * q);
                    if (seen.TryGetValue(key, out int j)) Union(i, j); else seen[key] = i;
                }
                var tris = new int[src.subMeshCount][];
                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    tris[sm] = src.GetTriangles(sm);
                    for (int k = 0; k + 2 < tris[sm].Length; k += 3) { Union(tris[sm][k], tris[sm][k + 1]); Union(tris[sm][k], tris[sm][k + 2]); }
                }
                Vector3 size = src.bounds.size;
                int ax = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
                var shells = new Dictionary<int, Bounds>();
                for (int i = 0; i < n; i++)
                {
                    int r = Find(i);
                    if (shells.TryGetValue(r, out Bounds sb)) { sb.Encapsulate(v[i]); shells[r] = sb; }
                    else shells[r] = new Bounds(v[i], Vector3.zero);
                }
                int body = -1;
                float longest = -1f;
                foreach (var kv in shells)
                    if (kv.Value.size[ax] > longest) { longest = kv.Value.size[ax]; body = kv.Key; }
                Vector3 centre = shells[body].center;
                float Radial(Vector3 p)
                {
                    Vector3 d = p - centre;
                    d[ax] = 0f;
                    return d.magnitude;
                }
                var reach = new Dictionary<int, float>();
                for (int i = 0; i < n; i++)
                {
                    int r = Find(i);
                    float rad = Radial(v[i]);
                    if (!reach.TryGetValue(r, out float was) || rad > was) reach[r] = rad;
                }
                float limit = reach[body] * 1.25f;
                var drop = new HashSet<int>();
                foreach (var kv in reach)
                    if (kv.Key != body && kv.Value > limit) drop.Add(kv.Key);
                Report.AppendLine($"prop {src.name}: {shells.Count} shells, body reaches {reach[body]:F4} from its centre line, {drop.Count} shells hang further out and are removed");
                if (drop.Count == 0) continue;

                var map = new int[n];
                var keep = new List<int>();
                for (int i = 0; i < n; i++)
                {
                    if (drop.Contains(Find(i))) { map[i] = -1; continue; }
                    map[i] = keep.Count;
                    keep.Add(i);
                }
                var m = new Mesh { name = src.name + "_trimmed", indexFormat = src.indexFormat };
                List<T> Pick<T>(T[] from) => from != null && from.Length == n ? keep.ConvertAll(i => from[i]) : null;
                m.SetVertices(Pick(v));
                var normals = Pick(src.normals);
                if (normals != null) m.SetNormals(normals);
                var tangents = Pick(src.tangents);
                if (tangents != null) m.SetTangents(tangents);
                var uv = Pick(src.uv);
                if (uv != null) m.SetUVs(0, uv);
                m.subMeshCount = src.subMeshCount;
                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    var outTris = new List<int>();
                    for (int k = 0; k + 2 < tris[sm].Length; k += 3)
                    {
                        int a0 = map[tris[sm][k]], a1 = map[tris[sm][k + 1]], a2 = map[tris[sm][k + 2]];
                        if (a0 < 0 || a1 < 0 || a2 < 0) continue;
                        outTris.Add(a0); outTris.Add(a1); outTris.Add(a2);
                    }
                    m.SetTriangles(outTris, sm);
                }
                m.RecalculateBounds();
                mf.sharedMesh = SliceKit.Register(m);
            }
        }

        private static ViewArms BuildViewArms(Transform camT, Camera cam, FirstPersonController fpc, Light torch, IList<HandPoseBaker.Def> extraPoses = null)
        {
            var rig = new GameObject("ViewArms") { layer = 2 };
            rig.transform.SetParent(camT, false);
            var arms = rig.AddComponent<ViewArms>();
            arms.Cam = cam;
            arms.Player = fpc;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{AvatarDir}/Business_Male_02/Export/Business_Male_02.fbx");
            if (prefab == null)
            {
                Report.AppendLine("WARNING no model for the player's arms; hands will not be shown");
                return arms;
            }
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            body.name = "Body";
            body.transform.SetParent(rig.transform, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            SliceKit.SetLayerRecursive(body, 2);
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                // Hung from the camera, the body would throw a shadow that tilts with the view.
                smr.shadowCastingMode = ShadowCastingMode.Off;
            }

            var anim = body.GetComponent<Animator>();
            Transform Bone(HumanBodyBones b, string biped)
            {
                Transform t = anim != null && anim.isHuman ? anim.GetBoneTransform(b) : null;
                return t != null ? t : FindDeep(body.transform, biped);
            }
            void Fill(ViewArms.Arm arm, bool left)
            {
                string p = left ? "L " : "R ";
                arm.Upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm, p + "UpperArm");
                arm.Fore = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm, p + "Forearm");
                arm.Hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand, p + "Hand");
                var chains = new[] { arm.Thumb, arm.Index, arm.Middle, arm.Ring, arm.Little };
                var names = left ? LeftFingerBones : RightFingerBones;
                for (int i = 0; i < 5; i++)
                    for (int j = 0; j < 3; j++)
                        chains[i][j] = Bone((HumanBodyBones)((int)names[i].first + j), names[i].biped + (j == 0 ? "" : j.ToString()));
                int found = chains.Sum(c => c.Count(t => t != null));
                Report.AppendLine($"view arms {(left ? "left" : "right")}: upper '{arm.Upper?.name}', fore '{arm.Fore?.name}', hand '{arm.Hand?.name}', {found}/15 finger bones");
            }
            Fill(arms.Left, true);
            Fill(arms.Right, false);
            arms.Body = body.transform;
            // Finger poses come from the character's own Humanoid definition, not from a formula.
            arms.Head = Bone(HumanBodyBones.Head, " Head");

            if (arms.Left.Upper != null && arms.Right.Upper != null)
            {
                // Shoulders a hand's breadth below and behind the eyes.
                Vector3 mid = camT.InverseTransformPoint((arms.Left.Upper.position + arms.Right.Upper.position) * 0.5f);
                body.transform.localPosition = new Vector3(0f, -0.19f, -0.11f) - mid;
                float span = Vector3.Distance(arms.Left.Upper.position, arms.Right.Upper.position);
                float len = Vector3.Distance(arms.Left.Upper.position, arms.Left.Fore.position) + Vector3.Distance(arms.Left.Fore.position, arms.Left.Hand.position);
                Vector3 palmDown = arms.Left.Middle[0] != null && arms.Left.Index[0] != null && arms.Left.Little[0] != null
                    ? Vector3.Cross(arms.Left.Middle[0].position - arms.Left.Hand.position, arms.Left.Index[0].position - arms.Left.Little[0].position).normalized
                    : Vector3.zero;
                Report.AppendLine($"view arms: shoulder span {span:F3}, arm length {len:F3}, left palm normal vs body up {Mathf.Abs(Vector3.Dot(palmDown, body.transform.up)):F2} (1 = palms flat)");
            }
            // The bones stay where the solver puts them; the Animator must not touch them.
            if (anim != null) anim.enabled = false;

            // Torch: longest axis becomes +Z, the fatter end is the lens, the switch is on top,
            // the grip is the origin. A plain barrel torch if there is one: it sits in a fist
            // the way a box lantern with a carrying handle never will.
            var torchRoot = new GameObject("Torch") { layer = 2 }.transform;
            string torchId = AssetDatabase.LoadAssetAtPath<GameObject>($"{SliceKit.PropDir}/small_plastic_torch/small_plastic_torch_1k.fbx") != null ? "small_plastic_torch" : "vintage_flashlight";
            var model = SliceKit.Prop(torchId, torchRoot, Vector3.zero, 0f, 1f, false);
            bool barrelTorch = torchId == "small_plastic_torch";
            // Its wrist strap would hang straight through the fingers.
            if (barrelTorch) StripDangling(model);
            List<Vector3> Points()
            {
                var pts = new List<Vector3>();
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                    if (mf.sharedMesh != null)
                        foreach (var v in mf.sharedMesh.vertices) pts.Add(mf.transform.TransformPoint(v));
                return pts;
            }
            Bounds Box(List<Vector3> pts)
            {
                var b = new Bounds(pts[0], Vector3.zero);
                foreach (var p in pts) b.Encapsulate(p);
                return b;
            }
            var points = Points();
            if (points.Count > 0)
            {
                Bounds b = Box(points);
                Vector3 axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right : (b.size.y >= b.size.z ? Vector3.up : Vector3.forward);
                Report.AppendLine($"torch model: {points.Count} vertices, size {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3}");
                model.transform.rotation = Quaternion.FromToRotation(axis, Vector3.forward) * model.transform.rotation;
                points = Points();
                b = Box(points);
                // Which end is the head? A strap or a switch can stick out as far as the
                // reflector does, so compare how fat each end is on average around its own
                // middle, not the farthest point from the centre line.
                float EndRadius(float from, float to)
                {
                    var slice = points.FindAll(p =>
                    {
                        float along = Mathf.InverseLerp(b.min.z, b.max.z, p.z);
                        return along >= from && along <= to;
                    });
                    if (slice.Count == 0) return 0f;
                    Vector2 mid = Vector2.zero;
                    foreach (var p in slice) mid += new Vector2(p.x, p.y);
                    mid /= slice.Count;
                    float sum = 0f;
                    foreach (var p in slice) sum += (new Vector2(p.x, p.y) - mid).magnitude;
                    return sum / slice.Count;
                }
                float rBack = EndRadius(0f, 0.18f), rFront = EndRadius(0.82f, 1f);
                if (rBack > rFront) model.transform.RotateAround(b.center, Vector3.up, 180f);
                float length = b.size.z;
                // The barrel torch is made a hand's size: 18 cm long, a barrel that fingers close round.
                float scale = barrelTorch ? 0.18f / length : length > 0.26f ? 0.22f / length : (length < 0.14f ? 0.18f / length : 1f);
                model.transform.localScale *= scale;
                points = Points();
                b = Box(points);
                float Along(Vector3 p) => Mathf.InverseLerp(b.min.z, b.max.z, p.z);
                Vector2 mid2 = new Vector2(b.center.x, b.center.y);
                float barrelRadius = 0.03f, switchOff = 0f;
                if (barrelTorch)
                {
                    // The lens ring is a circle: its middle is the centre line of the whole torch.
                    var ring = points.FindAll(p => Along(p) >= 0.9f);
                    if (ring.Count > 8)
                    {
                        Bounds rb = Box(ring);
                        mid2 = new Vector2(rb.center.x, rb.center.y);
                    }
                    var radii = new List<float>();
                    foreach (var p in points)
                    {
                        float al = Along(p);
                        if (al >= 0.14f && al <= 0.5f) radii.Add((new Vector2(p.x, p.y) - mid2).magnitude);
                    }
                    radii.Sort();
                    if (radii.Count > 0) barrelRadius = radii[radii.Count / 2];
                    // The switch is the one thing that stands proud of the barrel: turn it up,
                    // where the thumb will be.
                    Vector2 Bulge()
                    {
                        Vector2 sum = Vector2.zero;
                        foreach (var p in points)
                        {
                            float al = Along(p);
                            if (al < 0.2f || al > 0.8f) continue;
                            Vector2 d = new Vector2(p.x, p.y) - mid2;
                            float extra = d.magnitude - barrelRadius * 1.08f;
                            if (extra > 0f) sum += d.normalized * extra;
                        }
                        return sum;
                    }
                    Vector2 bulge = Bulge();
                    if (bulge.magnitude > 1e-5f)
                    {
                        model.transform.RotateAround(new Vector3(mid2.x, mid2.y, 0f), Vector3.forward, Vector2.SignedAngle(bulge, Vector2.up));
                        points = Points();
                        b = Box(points);
                        switchOff = Vector2.Angle(Bulge(), Vector2.up);
                    }
                }
                Vector3 grip = barrelTorch ? new Vector3(mid2.x, mid2.y, Mathf.Lerp(b.min.z, b.max.z, 0.36f)) : new Vector3(b.center.x, b.center.y, Mathf.Lerp(b.min.z, b.max.z, 0.42f));
                model.transform.position -= grip;
                b = Box(Points());
                arms.TorchRadius = barrelTorch ? barrelRadius : 0.03f;
                Report.AppendLine($"torch model {torchId}: back radius {rBack:F3}, front radius {rFront:F3}, scaled x{scale:F2}, now {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3}, lens at z {b.max.z:F3}, tail at z {b.min.z:F3}, barrel radius {barrelRadius:F3}, switch {switchOff:F0} degrees off the top");
                torch.transform.SetParent(torchRoot, false);
                torch.transform.localPosition = new Vector3(0f, 0f, b.max.z + 0.015f);
                torch.transform.localRotation = Quaternion.identity;
                var spill = NewLight("TorchSpill", torchRoot, Vector3.zero, LightType.Point, new Color(1f, 0.9f, 0.75f), 0.035f, 0.6f, false);
                // Well clear of the hand: a point light a few centimetres off a knuckle burns it white.
                spill.transform.localPosition = new Vector3(-0.1f, 0.2f, -0.1f);
                spill.enabled = false;
                if (fpc != null) fpc.FlashlightSpill = spill;
            }
            SliceKit.SetLayerRecursive(torchRoot.gameObject, 2);
            foreach (var r in torchRoot.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            // Finger poses come from the character's own Humanoid definition, not from a formula;
            // the grip is closed round the torch that was just measured.
            arms.EditorMeasure();
            arms.Poses = HandPoseBaker.Bake(anim, arms, Report, extraPoses);
            // Reaches lifted from the Mesh2Motion clips (CC0): the stretch of each clip from
            // the hand leaving the side to it closing on the thing. Indexed by ReachStyle.
            arms.Profiles = new[]
            {
                null,
                ClipLab.BakeReach(ClipLab.LoadClip("open_door"), false, 0f, 1.25f, Report),
                ClipLab.BakeReach(ClipLab.LoadClip("chest_open"), true, 0.42f, 0.83f, Report),
                ClipLab.BakeReach(ClipLab.LoadClip("pickup_table"), true, 0f, 0.42f, Report),
            };
            torchRoot.SetParent(rig.transform, false);
            // Out of sight until the hand brings it up.
            torchRoot.localPosition = new Vector3(0.3f, -0.7f, 0f);
            arms.Torch = torchRoot;
            return arms;
        }

        private static AnimationClip Clip(string folder, string name)
        {
            string path = $"{AnimDir}/{folder}/{name}.fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) Report.AppendLine("MISSING CLIP " + path);
            return clip;
        }

        /// <summary>The night nurse who does the rounds: Rocketbox's nurse in whites.</summary>
        private const string PursuerModel = "Medical_Female_01";

        private static InspectorAI BuildInspector()
        {
            // Built at the origin facing +Z so the gun can be fitted in world axes, then moved into place.
            var root = new GameObject("Inspector") { layer = 2 };

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{AvatarDir}/{PursuerModel}/Export/{PursuerModel}.fbx");
            if (prefab == null)
            {
                string found = AssetDatabase.FindAssets(PursuerModel + " t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(found);
                Report.AppendLine("inspector model resolved to " + found);
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            SliceKit.SetLayerRecursive(model, 2);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                // Whites that have been through the laundry too often. Pure white under a torch
                // burns out to a flat shape with no folds in it.
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    bool cloth = mats[i].name.ToLowerInvariant().Contains("body");
                    string matPath = $"{SliceKit.ArtDir}/Materials/Nurse_{mats[i].name}.mat";
                    AssetDatabase.DeleteAsset(matPath);
                    var worn = new Material(mats[i]);
                    worn.SetColor("_BaseColor", cloth ? new Color(0.6f, 0.585f, 0.55f) : new Color(0.8f, 0.78f, 0.76f));
                    AssetDatabase.CreateAsset(worn, matPath);
                    mats[i] = worn;
                    Report.AppendLine($"nurse material {worn.name}: {(cloth ? "uniform and arms, dulled" : "kept close to the original")}");
                }
                smr.sharedMaterials = mats;
            }

            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Locomotion blend tree whose thresholds are the clips' own ground speeds, so feet do not slide.
            var idle = Clip("static", "f_idle_neutral_01");
            var walk = Clip("xy", "f_walk_neutral_01");
            // The library has no hurried walk for women: the same walk, played faster.
            const float briskScale = 1.4f;
            var brisk = walk;
            var run = Clip("xy", "f_run_fast_01");
            var look = Clip("static", "m_idle_look_around_01");
            var tryDoor = Clip("static", "m_try_door_inwards");
            float vWalk = Speed(walk, 1.3f), vBrisk = vWalk * briskScale, vRun = Speed(run, 4f);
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
            kids[2].timeScale = walkScale * briskScale; kids[2].threshold = vBrisk * walkScale;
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
            // Gun handling comes from the library's pistol clips (Mesh2Motion, CC0): the stance
            // she raises the gun into, and the recoil of a shot out of that stance.
            var aimClip = ClipLab.LoadClip("pistol_idle_aim");
            var fireClip = ClipLab.LoadClip("pistol_fire");
            if (aimClip == null || fireClip == null) Report.AppendLine("MISSING CLIP pistol_idle_aim / pistol_fire (run Tools/ThirdPartyAssets/fetch_third_party.py, then glb_to_fbx.py)");
            ctrl.AddParameter("Aim", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            var others = sm.states.Select(s => s.state).ToArray();
            var aimState = sm.AddState("Aim");
            aimState.motion = aimClip;
            var fireState = sm.AddState("Fire");
            fireState.motion = fireClip;
            // The clip is two shots in a row; one kick of it, played briskly, is one shot.
            fireState.speed = 1.5f;
            foreach (var from in others)
            {
                var raise = from.AddTransition(aimState);
                raise.hasExitTime = false;
                raise.duration = 0.22f;
                raise.AddCondition(AnimatorConditionMode.If, 0f, "Aim");
            }
            var lower = aimState.AddTransition(loco);
            lower.hasExitTime = false;
            lower.duration = 0.3f;
            lower.AddCondition(AnimatorConditionMode.IfNot, 0f, "Aim");
            var shoot = aimState.AddTransition(fireState);
            shoot.hasExitTime = false;
            shoot.duration = 0.02f;
            shoot.AddCondition(AnimatorConditionMode.If, 0f, "Fire");
            var settle = fireState.AddTransition(aimState);
            settle.hasExitTime = true;
            settle.exitTime = 0.4f;
            settle.duration = 0.12f;

            // Whatever the body is doing, the left arm holds the torch out in front (the
            // support arm of the pistol stance) and the right hand's fingers stay round the grip.
            AvatarMask Mask(string maskName, params AvatarMaskBodyPart[] on)
            {
                var m = new AvatarMask { name = maskName };
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) m.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
                foreach (var part in on) m.SetHumanoidBodyPartActive(part, true);
                AssetDatabase.AddObjectToAsset(m, ctrl);
                return m;
            }
            void HoldLayer(string layerName, AvatarMask mask)
            {
                var layerSm = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(layerSm, ctrl);
                layerSm.AddState("Hold").motion = aimClip;
                ctrl.AddLayer(new AnimatorControllerLayer { name = layerName, defaultWeight = 1f, avatarMask = mask, stateMachine = layerSm, blendingMode = AnimatorLayerBlendingMode.Override });
            }
            HoldLayer("TorchArm", Mask("TorchArm", AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.LeftFingers));
            HoldLayer("GunFingers", Mask("GunFingers", AvatarMaskBodyPart.RightFingers));
            anim.runtimeAnimatorController = ctrl;

            var agent = root.AddComponent<NavMeshAgent>();
            // Sized to the model: the head bone sits at the base of the skull, the eyes a hand above it.
            var headBone = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            float eyeY = headBone != null ? headBone.position.y + 0.09f : 1.68f;
            float tall = eyeY + 0.14f;
            Report.AppendLine($"pursuer: eye height {eyeY:F2} m, stands {tall:F2} m");
            agent.radius = 0.3f;
            agent.height = tall;
            agent.speed = vWalk;
            agent.angularSpeed = 300f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 0.15f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.enabled = false;

            var body = root.AddComponent<CapsuleCollider>();
            body.radius = 0.28f;
            body.height = tall;
            body.center = new Vector3(0f, tall * 0.5f, 0f);

            var eye = Child(root.transform, "Eye", new Vector3(0f, eyeY, 0.14f));

            var torch = NewLight("Torch", root.transform, Vector3.zero, LightType.Spot, new Color(0.82f, 0.9f, 1f), 45f, 20f, true);
            torch.transform.localPosition = new Vector3(0.05f, eyeY - 0.26f, 0.3f);
            torch.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            torch.spotAngle = 64f;
            torch.innerSpotAngle = 30f;
            torch.gameObject.layer = 2;
            // A glowing lens, so the player can see where the beam comes from in the dark.
            var lensMat = SliceKit.Emissive("TorchLens", new Color(0.85f, 0.92f, 1f), new Color(7f, 8f, 9f));
            var lens = SliceKit.Cylinder("Lens", torch.transform, new Vector3(0f, 0f, 0.002f), 0.026f, 0.004f, lensMat);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lens.layer = 2;
            lens.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // The torch she carries: the same hand torch the player has, held in the left palm.
            // Its model is fitted here in world axes (+Z = lens), grip at the origin of its holder.
            var torchModel = Child(root.transform, "TorchModel", Vector3.zero);
            var torchBody = SliceKit.Prop("small_plastic_torch", torchModel, Vector3.zero, 0f, 1f, false);
            float lensAhead = FitTorch(torchBody.transform);
            SliceKit.SetLayerRecursive(torchModel.gameObject, 2);
            foreach (var r in torchModel.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;

            // Gun: an empty pivot at the grip (+Z barrel, +Y up), fitted in world axes and then
            // handed to the right hand in the pose the library aims in.
            var gunPivot = Child(root.transform, "GunPivot", new Vector3(0.3f, 1.0f, 0.2f));
            var gun = SliceKit.Prop("service_pistol", gunPivot, Vector3.zero, 0f, 1f, false, "_a");
            DescribeHierarchy(gun, "pistol");
            OrientGun(gun.transform);
            SliceKit.SetLayerRecursive(gunPivot.gameObject, 2);
            var muzzle = Child(gunPivot, "Muzzle", new Vector3(0f, 0.07f, 0.18f));
            var port = Child(gunPivot, "EjectionPort", new Vector3(0.012f, 0.085f, 0.06f));
            // Cases leave to the right, a little up and back.
            port.localRotation = Quaternion.LookRotation(new Vector3(1f, 0.55f, -0.3f).normalized);
            // Bright enough to throw the corridor into relief for an instant, not to bleach it.
            var flash = NewLight("MuzzleFlash", muzzle, Vector3.zero, LightType.Point, new Color(1f, 0.8f, 0.5f), 7f, 7f, false);
            flash.transform.localPosition = Vector3.zero;
            flash.enabled = false;

            var rig = root.AddComponent<AimRig>();
            rig.Anim = anim;
            rig.GunPivot = gunPivot;
            rig.Muzzle = muzzle;
            rig.Torch = torch;
            rig.TorchModel = torchModel;
            rig.LensAhead = lensAhead;
            Transform rHand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null, rKnuckle = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
            Transform lHand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null, lKnuckle = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal) : null;
            if (rHand != null && rKnuckle != null && lHand != null && lKnuckle != null && aimClip != null)
            {
                // In the T-pose the model stands in, both palms face the floor: "into the palm" is down.
                var gunGrip = Child(rHand, "GunGrip", Vector3.zero);
                gunGrip.position = Vector3.Lerp(rHand.position, rKnuckle.position, 0.72f) + Vector3.down * 0.022f;
                var torchGrip = Child(lHand, "TorchGrip", Vector3.zero);
                torchGrip.position = Vector3.Lerp(lHand.position, lKnuckle.position, 0.62f) + Vector3.down * 0.034f;
                rig.TorchGrip = torchGrip;
                // In the library's stance the gun points where the body faces. Put it in the hand like that.
                aimClip.SampleAnimation(model, 0f);
                gunPivot.SetParent(rHand, true);
                gunPivot.SetPositionAndRotation(gunGrip.position, Quaternion.LookRotation(root.transform.forward, Vector3.up));
                Vector3 fore = (rHand.position - anim.GetBoneTransform(HumanBodyBones.RightLowerArm).position).normalized;
                Report.AppendLine($"gun in hand: grip {gunPivot.position.x:F2},{gunPivot.position.y:F2},{gunPivot.position.z:F2}, barrel {Vector3.Angle(fore, root.transform.forward):F0} degrees off the forearm; torch grip {torchGrip.position.x:F2},{torchGrip.position.y:F2},{torchGrip.position.z:F2}, hands {(torchGrip.position - gunPivot.position).magnitude * 100f:F0} cm apart");
                // Saved standing, not in the T-pose: the Animator takes over at run time.
                if (idle != null) idle.SampleAnimation(model, 0f);
            }
            else
                Report.AppendLine("WARNING no hand bones or no pistol clips for the night nurse (isHuman=" + anim.isHuman + ")");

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

            // What a shot looks like.
            var fx = root.AddComponent<GunEffects>();
            var puff = SliceFx.PuffTexture();
            GameObject Sprite(string spriteName, Transform parent, Material mat, float size)
            {
                var q = new GameObject(spriteName) { layer = 2 };
                q.transform.SetParent(parent, false);
                q.transform.localScale = Vector3.one * size;
                q.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var qr = q.AddComponent<MeshRenderer>();
                qr.sharedMaterial = mat;
                qr.shadowCastingMode = ShadowCastingMode.Off;
                qr.receiveShadows = false;
                return q;
            }
            // Painted sprites (Kenney's Particle Pack, CC0) in place of shapes drawn by formula.
            Texture2D Fx(string sprite)
            {
                var t = SliceFx.KenneyTexture(sprite);
                if (t == null) Report.AppendLine("MISSING FX SPRITE " + sprite);
                return t ?? puff;
            }
            fx.SideShapes = new[] { Fx("muzzle_01"), Fx("muzzle_02"), Fx("muzzle_03"), Fx("muzzle_04"), Fx("muzzle_05") };
            fx.FrontShapes = new[] { Fx("scorch_01"), Fx("scorch_02") };
            var flameMat = SliceFx.SpriteMaterial("MuzzleFlashSprite", fx.SideShapes[0], new Color(7f, 4.2f, 1.7f, 1f), true);
            // The flame in the sprites rises from the bottom edge: laid along the barrel, its
            // root sits at the muzzle. Two planes at right angles, so it has a shape from any side.
            const float flameLength = 0.3f, flameWidth = 0.19f;
            var sides = new List<Renderer>();
            foreach (float roll in new[] { 0f, 90f })
            {
                var side = Sprite("FlashSide" + roll, muzzle, flameMat, 1f);
                side.transform.localScale = new Vector3(flameWidth, flameLength, 1f);
                side.transform.localRotation = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(90f, 0f, 0f);
                side.transform.localPosition = new Vector3(0f, 0f, flameLength * 0.36f);
                sides.Add(side.GetComponent<MeshRenderer>());
            }
            fx.FlashSides = sides.ToArray();
            // And across the barrel: what the flame is to whoever the gun is pointed at.
            var front = Sprite("FlashFront", muzzle, SliceFx.SpriteMaterial("MuzzleFlashFront", fx.FrontShapes[0], new Color(6f, 3.8f, 1.6f, 1f), true), 0.21f);
            front.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            fx.FlashFront = front.GetComponent<MeshRenderer>();

            fx.Smoke = SliceFx.Burst("GunSmoke", muzzle, SliceFx.SpriteMaterial("GunSmoke", Fx("smoke_04"), new Color(0.74f, 0.74f, 0.77f, 0.2f), false), 1.7f, 1.2f, 0.1f, 4.2f, 13f, Color.white, -0.05f, true);
            // Burning powder: a few bright grains that outrun the flame and are gone in a blink.
            fx.Sparks = SliceFx.Burst("GunSparks", muzzle, SliceFx.SpriteMaterial("GunSpark", Fx("circle_05"), new Color(9f, 5f, 1.6f, 1f), true), 0.17f, 11f, 0.014f, 0.4f, 15f, Color.white, 0.5f, true);
            var sparkRend = fx.Sparks.GetComponent<ParticleSystemRenderer>();
            sparkRend.renderMode = ParticleSystemRenderMode.Stretch;
            sparkRend.velocityScale = 0.035f;
            sparkRend.lengthScale = 1.2f;
            fx.Casing = SliceFx.Casing("SpentCase", port, 1);
            fx.Dust = SliceFx.Burst("ImpactDust", root.transform, SliceFx.SpriteMaterial("PlasterDust", Fx("smoke_01"), new Color(0.78f, 0.75f, 0.68f, 0.42f), false), 1.0f, 2.2f, 0.09f, 3.8f, 34f, Color.white, 0.25f, true);
            // Chips of plaster thrown back out of the hole.
            fx.Chips = SliceFx.Burst("ImpactChips", root.transform, SliceFx.SpriteMaterial("PlasterChips", Fx("dirt_02"), new Color(0.82f, 0.79f, 0.72f, 0.95f), false), 0.75f, 3.6f, 0.06f, 0.9f, 48f, Color.white, 1.5f, true);
            var holeMat = SliceFx.SpriteMaterial("BulletHoleSprite", SliceFx.HoleTexture(), Color.white, false);
            var holes = new List<Transform>();
            for (int i = 0; i < 10; i++) holes.Add(Sprite("BulletHole", root.transform, holeMat, 0.075f).transform);
            fx.Holes = holes.ToArray();

            var ai = root.AddComponent<InspectorAI>();
            ai.Effects = fx;
            ai.Agent = agent;
            ai.Anim = anim;
            ai.Rig = rig;
            ai.Eye = eye;
            ai.Torch = torch;
            ai.MuzzleLight = flash;
            ai.PatrolPoints = patrolPoints.ToArray();
            ai.PatrolSpeed = vWalk;
            ai.InvestigateSpeed = vBrisk;
            ai.ChaseSpeed = vRun;

            root.transform.position = new Vector3(6.1f, 0f, 4.1f);
            root.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
            return ai;
        }

        /// <summary>
        /// Turns the hand torch under its holder so the lens looks along +Z, makes it a hand's
        /// size and puts the part the fingers close round at the holder's origin. Returns how
        /// far ahead of that the lens is.
        /// </summary>
        private static float FitTorch(Transform torch)
        {
            Bounds b = SliceKit.WorldBounds(torch.gameObject);
            Vector3 axis = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right : (b.size.y >= b.size.z ? Vector3.up : Vector3.forward);
            torch.rotation = Quaternion.FromToRotation(axis, Vector3.forward) * torch.rotation;
            // The head of this torch is its fat end. Find which end that is from the vertices.
            var pts = new List<Vector3>();
            foreach (var mf in torch.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null)
                    foreach (var v in mf.sharedMesh.vertices) pts.Add(mf.transform.TransformPoint(v));
            b = SliceKit.WorldBounds(torch.gameObject);
            float Fat(float from, float to)
            {
                float sum = 0f;
                int n = 0;
                foreach (var p in pts)
                {
                    float along = Mathf.InverseLerp(b.min.z, b.max.z, p.z);
                    if (along < from || along > to) continue;
                    sum += new Vector2(p.x - b.center.x, p.y - b.center.y).magnitude;
                    n++;
                }
                return n == 0 ? 0f : sum / n;
            }
            if (Fat(0f, 0.18f) > Fat(0.82f, 1f)) torch.RotateAround(b.center, Vector3.up, 180f);
            torch.localScale *= 0.16f / Mathf.Max(0.01f, b.size.z);
            b = SliceKit.WorldBounds(torch.gameObject);
            Vector3 grip = new Vector3(b.center.x, b.center.y, Mathf.Lerp(b.min.z, b.max.z, 0.4f));
            torch.position += torch.parent.position - grip;
            b = SliceKit.WorldBounds(torch.gameObject);
            Report.AppendLine($"nurse torch: {b.size.x:F3} x {b.size.y:F3} x {b.size.z:F3}, lens {b.max.z - torch.parent.position.z:F3} ahead of the grip");
            return b.max.z - torch.parent.position.z;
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
            BuildStoryAudio(go.GetComponent<GameAudio>());
            BuildSixthAudio(go.GetComponent<GameAudio>());
            BuildDirector(go, player);
            var hud = go.AddComponent<GameHUD>();
            hud.Player = player;
            hud.Interactor = player.GetComponent<PlayerInteractor>();
            EquipHud(hud, go.transform);
            BuildTitleStage(player);
        }

        // ------------------------------------------------------------------ interface

        private const string FontDir = "Assets/ThirdParty/Fonts";
        private const string UiArtDir = "Assets/Art/UI";

        /// <summary>
        /// Hands the HUD its type, the painted art (Assets/Art/UI/CodexPack), the few masks
        /// Tools/UiArt/make_ui_art.py makes, its two shaders and the two lens volumes it
        /// drives. The HUD lays everything out itself.
        /// </summary>
        private static void EquipHud(GameHUD hud, Transform parent)
        {
            hud.Brush = UiFont("ZhiMangXing-Regular.ttf");
            hud.Hand = UiFont("LongCang-Regular.ttf");
            hud.SerifRegular = UiFont("SourceHanSerifCN-Regular.otf");
            hud.SerifLight = UiFont("SourceHanSerifCN-ExtraLight.otf");
            hud.Typewriter = UiFont("SpecialElite-Regular.ttf");

            hud.Logo = UiTexture("CodexPack/title_logo_day6.png", false);
            hud.Paper = UiTexture("CodexPack/paper_note_blank.png", false);
            hud.DeathHead = UiTexture("death_head_red.png", false);
            hud.Slash = UiTexture("CodexPack/brush_slash_red.png", false);
            hud.KeyIcon = UiTexture("CodexPack/icon_key_008.png", false);
            hud.Bandage = UiTexture("CodexPack/icon_bandage.png", false);
            hud.Seal = UiTexture("seal_small.png", false);
            hud.Fog = UiTexture("fog.png", false);

            hud.InkShader = Shader.Find("CheckoutDay6/UIInk");
            if (hud.InkShader == null) Report.AppendLine("MISSING UI SHADER");

            var look = GameObject.Find("PostProcessing");
            hud.LookVolume = look != null ? look.GetComponent<Volume>() : null;
            if (hud.LookVolume == null) Report.AppendLine("MISSING LOOK VOLUME");

            // Being seen: the edges close in and redden, colours part, the picture pinches.
            var danger = NewProfile("NightSlice_DangerLens");
            var vig = AddTo<Vignette>(danger);
            vig.intensity.Override(0.58f);
            vig.smoothness.Override(0.62f);
            vig.color.Override(new Color(0.17f, 0.012f, 0.01f));
            AddTo<ChromaticAberration>(danger).intensity.Override(0.8f);
            AddTo<LensDistortion>(danger).intensity.Override(-0.2f);
            var drained = AddTo<ColorAdjustments>(danger);
            drained.saturation.Override(-44f);
            drained.contrast.Override(22f);
            EditorUtility.SetDirty(danger);
            hud.DangerVolume = LensVolume("DangerLens", parent, danger, 20f);

            // Menus: the room is still there, out of focus. The HUD sets the stop.
            var blur = NewProfile("NightSlice_MenuBlur");
            var dof = AddTo<DepthOfField>(blur);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(0.1f);
            dof.focalLength.Override(10f);
            dof.aperture.Override(1f);
            EditorUtility.SetDirty(blur);
            hud.BlurVolume = LensVolume("MenuBlur", parent, blur, 30f);
            AssetDatabase.SaveAssets();
        }

        private static Font UiFont(string file)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + file);
            if (font == null) Report.AppendLine("MISSING FONT " + file + " (run Tools/ThirdPartyAssets/fetch_third_party.py)");
            return font;
        }

        private static Texture2D UiTexture(string file, bool data)
        {
            string path = UiArtDir + "/" + file;
            if (AssetImporter.GetAtPath(path) is TextureImporter imp)
            {
                // data = a mask read as numbers (grain, wear); otherwise a printed mark with its own alpha.
                bool changed = imp.sRGBTexture == data || imp.mipmapEnabled || imp.alphaIsTransparency == data
                    || imp.textureCompression != TextureImporterCompression.Uncompressed
                    || imp.npotScale != TextureImporterNPOTScale.None
                    || imp.wrapMode != (data ? TextureWrapMode.Repeat : TextureWrapMode.Clamp);
                if (changed)
                {
                    imp.textureType = TextureImporterType.Default;
                    imp.sRGBTexture = !data;
                    imp.alphaIsTransparency = !data;
                    imp.mipmapEnabled = false;
                    imp.npotScale = TextureImporterNPOTScale.None;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.wrapMode = data ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    imp.filterMode = FilterMode.Bilinear;
                    imp.SaveAndReimport();
                }
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) Report.AppendLine("MISSING UI ART " + file);
            return tex;
        }

        private static VolumeProfile NewProfile(string name)
        {
            string path = SliceKit.ArtDir + "/" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static TC AddTo<TC>(VolumeProfile profile) where TC : VolumeComponent
        {
            var c = profile.Add<TC>(true);
            AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        private static Volume LensVolume(string name, Transform parent, VolumeProfile profile, float priority)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = priority;
            v.weight = 0f;
            v.sharedProfile = profile;
            return v;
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

            // The interface: cut from the recordings above by Tools/UiAudio/make_ui_audio.py.
            AudioClip Ui(string file)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Art/Audio/UI/" + file);
                if (clip == null) Report.AppendLine("MISSING AUDIO " + file + " (run Tools/UiAudio/make_ui_audio.py)");
                return clip;
            }
            a.MenuTick = Ui("menu_tick.wav");
            a.MenuConfirm = Ui("menu_confirm.wav");
            a.MenuLatch = Ui("menu_latch.wav");
            a.PaperOut = Ui("paper_out.wav");
            a.PaperFlick = Ui("paper_flick.wav");
            a.FloorCreaks = Clips(cc0 + "/doors_and_props", "floor_creak1.wav", "floor_creak2.wav", "floor_creak3.wav");

            a.Gunshots = Clips(cc0 + "/gun", "pistol_shot_1.wav", "pistol_shot_2.wav", "pistol_shot_3.wav");
            a.GunCock = Clip(cc0 + "/gun/gunreload1.wav");
            a.Impacts = Clips(cc0 + "/steps_and_hits", "kdd_wood01.ogg", "kdd_wood02.ogg", "kdd_wood03.ogg", "sfx100v2_hit_01.ogg");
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
            settings.agentSlope = 36f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.075f;
            settings.minRegionArea = 2f;

            // Three floors, the stairs between them, and the front step.
            var bounds = new Bounds(new Vector3(3.2f, 1.45f, 0.5f), new Vector3(22.4f, 10.1f, 23f));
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
            foreach (Transform m in _marks) {
                if (m.name.StartsWith("Mark_")) Reach(m.name, m.position);
                else if (m.name.StartsWith("Haunt_") || m.name.StartsWith("Patrol"))
                    foreach (Transform p in m) Reach(m.name + "/" + p.name, p.position);
            }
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
            string only = ArgValue("-ckViews");
            _viewPhase = null;
            foreach (Transform v in views.transform)
            {
                if (only != null && !only.Split(',').Any(o => v.name.StartsWith(o))) continue;
                DressForView(v.name);
                cam.transform.SetPositionAndRotation(v.position, v.rotation);
                torch.enabled = v.name.EndsWith("_F");
                if (v.name[0] == 'P')
                {
                    // Close looks are of the thing alone: nobody's collar in them, the torch at the eye.
                    foreach (var r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
                    torch.transform.SetPositionAndRotation(v.position + v.right * 0.22f - v.up * 0.2f, v.rotation * Quaternion.Euler(-6f, -8f, 0f));
                }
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
            if (only == null || only.Split(',').Contains("END")) RenderEndings(outDir);

            // The title screen's set, dressed and filmed with its own camera.
            DressForView("title");
            var stage = UnityEngine.Object.FindFirstObjectByType<TitleStage>();
            if (stage != null && stage.StageCamera != null)
            {
                torch.enabled = false;
                stage.Dress(true);
                stage.StageCamera.enabled = true;
                var wide = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                Capture(stage.StageCamera, wide, Path.Combine(outDir, "title_stage.png"));
                Capture(stage.StageCamera, wide, Path.Combine(outDir, "title_stage.png"));
                stage.StageCamera.targetTexture = null;
                stage.StageCamera.enabled = false;
                stage.Dress(false);
                wide.Release();
            }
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
