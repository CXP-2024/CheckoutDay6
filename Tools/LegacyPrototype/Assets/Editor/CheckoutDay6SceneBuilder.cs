using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Builds the focused, tightly guided Day 1 -> Night 1 -> Day 2 Morning vertical-slice scene
    /// ("HotelPrototype.unity") with Butler NPC, Lobby Archive Cabinet, depth-tested 3D plaques,
    /// crouch-only Maintenance Vents, hiding spots, and zero-dependency RuntimeNavMeshBaker.
    /// </summary>
    [InitializeOnLoad]
    public static class CheckoutDay6SceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/HotelPrototype.unity";
        private const string MatFolder = "Assets/Materials";

        static CheckoutDay6SceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!System.IO.File.Exists(ScenePath) && !Application.isBatchMode)
                {
                    BuildSceneInternal();
                    Debug.Log("[CheckoutDay6] First-open prototype scene auto-generated: " + ScenePath);
                }
            };
        }

        [MenuItem("CheckoutDay6/Build Prototype Scene")]
        public static void BuildSceneMenu()
        {
            BuildSceneInternal();
            EditorUtility.DisplayDialog("CheckoutDay6", "《第六日退房》第一天引导切片场景已重建！按 Play 即可试玩。", "好耶");
        }

        public static void BuildSceneBatch()
        {
            BuildSceneInternal();
            Debug.Log("[CheckoutDay6] Batch scene build completed successfully: " + ScenePath);
        }

        private static void BuildSceneInternal()
        {
            if (!AssetDatabase.IsValidFolder(MatFolder))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Stylized retro-3D URP Lit materials
            Material matFloor = CreateMat("Mat_Floor", new Color(0.26f, 0.23f, 0.21f), 0.22f);
            Material matCarpet = CreateMat("Mat_Carpet", new Color(0.36f, 0.14f, 0.14f), 0.10f);
            Material matWall = CreateMat("Mat_Wall", new Color(0.68f, 0.64f, 0.56f), 0.12f);
            Material matWallDark = CreateMat("Mat_WallDark", new Color(0.32f, 0.34f, 0.36f), 0.20f);
            Material matCeiling = CreateMat("Mat_Ceiling", new Color(0.45f, 0.43f, 0.40f), 0.08f);
            Material matWood = CreateMat("Mat_Wood", new Color(0.38f, 0.24f, 0.15f), 0.25f);
            Material matMetal = CreateMat("Mat_Metal", new Color(0.25f, 0.29f, 0.33f), 0.55f);
            Material matBlood = CreateMat("Mat_RedStain", new Color(0.42f, 0.03f, 0.03f), 0.60f);
            Material matPaper = CreateMat("Mat_Paper", new Color(0.92f, 0.88f, 0.76f), 0.05f);
            Material matGold = CreateMat("Mat_GoldKey", new Color(0.92f, 0.74f, 0.22f), 0.70f);
            Material matMedkit = CreateMat("Mat_Medkit", new Color(0.86f, 0.20f, 0.20f), 0.25f);
            Material matButler = CreateMat("Mat_Butler", new Color(0.10f, 0.10f, 0.12f), 0.35f);
            Material matInspector = CreateMat("Mat_Inspector", new Color(0.11f, 0.14f, 0.22f), 0.35f);
            Material matInfected = CreateMat("Mat_Infected", new Color(0.66f, 0.58f, 0.55f), 0.15f);
            Material matExitDoor = CreateMat("Mat_ExitDoor", new Color(0.22f, 0.12f, 0.10f), 0.30f);

            var systemsRoot = new GameObject("--- SYSTEMS ---");
            var levelGeoRoot = new GameObject("--- LEVEL_GEOMETRY ---");
            var dynamicRoot = new GameObject("--- DYNAMIC_WORLD ---");
            var lightsRoot = new GameObject("--- LIGHTING ---");
            var actorsRoot = new GameObject("--- ACTORS ---");

            var audioGo = new GameObject("ProceduralAudio");
            audioGo.transform.SetParent(systemsRoot.transform);
            audioGo.AddComponent<ProceduralAudio>();

            var gmGo = new GameObject("GameManager");
            gmGo.transform.SetParent(systemsRoot.transform);
            var gm = gmGo.AddComponent<GameManager>();

            var hudGo = new GameObject("GameHUD");
            hudGo.transform.SetParent(systemsRoot.transform);
            hudGo.AddComponent<GameHUD>();

            // =========================================================================
            // 1. FLOOR, CEILING & OUTER BOUNDARY SHELL (X: -10.2..10.2, Z: -11.7..11.4)
            // =========================================================================
            CreateBox("MainFloor", levelGeoRoot.transform, new Vector3(0f, -0.2f, -0.15f), new Vector3(21.2f, 0.4f, 23.8f), matFloor);
            CreateBox("MainCeiling", levelGeoRoot.transform, new Vector3(0f, 3.6f, -0.15f), new Vector3(21.2f, 0.4f, 23.8f), matCeiling);

            CreateCarpet("Carpet_North", dynamicRoot.transform, new Vector3(0f, 0.01f, 4.0f), new Vector3(17.8f, 0.02f, 1.8f), matCarpet);
            CreateCarpet("Carpet_South", dynamicRoot.transform, new Vector3(0f, 0.01f, -4.0f), new Vector3(17.8f, 0.02f, 1.8f), matCarpet);
            CreateCarpet("Carpet_West", dynamicRoot.transform, new Vector3(-8.0f, 0.01f, 0f), new Vector3(1.8f, 0.02f, 9.8f), matCarpet);
            CreateCarpet("Carpet_East", dynamicRoot.transform, new Vector3(8.0f, 0.01f, 0f), new Vector3(1.8f, 0.02f, 9.8f), matCarpet);

            CreateBox("OuterWall_West", levelGeoRoot.transform, new Vector3(-10.2f, 1.7f, -0.15f), new Vector3(0.4f, 3.4f, 23.4f), matWall);
            CreateBox("OuterWall_East", levelGeoRoot.transform, new Vector3(10.2f, 1.7f, -0.15f), new Vector3(0.4f, 3.4f, 23.4f), matWall);
            CreateBox("OuterWall_North", levelGeoRoot.transform, new Vector3(0f, 1.7f, 11.4f), new Vector3(20.8f, 3.4f, 0.4f), matWall);
            CreateWallWithOpeningZ("OuterWall_South", levelGeoRoot.transform, -11.7f, -10.2f, 10.2f, 1.4f, 2.0f, 2.6f, matWall);

            // =========================================================================
            // 2. INNER CORE: BREAKER ROOM (West) + TOOL ROOM (East) + CROUCH VENTS
            // =========================================================================
            CreateBox("CoreDivider", levelGeoRoot.transform, new Vector3(0f, 1.7f, 0f), new Vector3(0.4f, 3.4f, 4.4f), matWallDark);
            CreateWallWithOpeningX("BreakerWall_West", levelGeoRoot.transform, -6.2f, -2.2f, 2.2f, 0f, 1.6f, 2.5f, matWallDark);
            CreateWallWithOpeningX("ToolWall_East", levelGeoRoot.transform, 6.2f, -2.2f, 2.2f, 0f, 1.6f, 2.5f, matWallDark);
            // Crouch-only maintenance vents (1.38m clearance)
            CreateWallWithOpeningZ("CoreWall_North", levelGeoRoot.transform, 2.2f, -6.2f, 6.2f, 3.2f, 1.5f, 1.38f, matWallDark);
            CreateWallWithOpeningZ("CoreWall_South", levelGeoRoot.transform, -2.2f, -6.2f, 6.2f, -3.2f, 1.5f, 1.38f, matWallDark);

            // =========================================================================
            // 3. SOUTH WING: DORMITORY (-10..-2.8), LOBBY (-2.8..5.6), OFFICE (5.6..10)
            // =========================================================================
            CreateBox("Div_DormLobby", levelGeoRoot.transform, new Vector3(-2.8f, 1.7f, -8.75f), new Vector3(0.4f, 3.4f, 5.9f), matWall);
            CreateBox("Div_LobbyOffice", levelGeoRoot.transform, new Vector3(5.6f, 1.7f, -8.75f), new Vector3(0.4f, 3.4f, 5.9f), matWall);

            CreateWallWithOpeningZ("DormWall_North", levelGeoRoot.transform, -5.8f, -10.2f, -2.8f, -6.5f, 1.6f, 2.5f, matWall);
            CreateWallWithOpeningZ("LobbyWall_North", levelGeoRoot.transform, -5.8f, -2.8f, 5.6f, 1.4f, 2.8f, 2.7f, matWall);
            CreateWallWithOpeningZ("OfficeWall_North", levelGeoRoot.transform, -5.8f, 5.6f, 10.2f, 7.8f, 1.6f, 2.5f, matWall);

            // =========================================================================
            // 4. NORTH WING: GUEST ROOMS 002, 005, 008
            // =========================================================================
            CreateBox("Div_002_005", levelGeoRoot.transform, new Vector3(-3.4f, 1.7f, 8.6f), new Vector3(0.4f, 3.4f, 5.6f), matWall);
            CreateBox("Div_005_008", levelGeoRoot.transform, new Vector3(3.4f, 1.7f, 8.6f), new Vector3(0.4f, 3.4f, 5.6f), matWall);

            CreateWallWithOpeningZ("Room002Wall_South", levelGeoRoot.transform, 5.8f, -10.2f, -3.4f, -6.8f, 1.6f, 2.5f, matWall);
            CreateWallWithOpeningZ("Room005Wall_South", levelGeoRoot.transform, 5.8f, -3.4f, 3.4f, 0.0f, 1.6f, 2.5f, matWall);
            CreateWallWithOpeningZ("Room008Wall_South", levelGeoRoot.transform, 5.8f, 3.4f, 10.2f, 6.8f, 1.6f, 2.5f, matWall);

            // =========================================================================
            // 5. STATIC FURNITURE
            // =========================================================================
            CreateBox("Dorm_Desk", levelGeoRoot.transform, new Vector3(-4.0f, 0.42f, -10.4f), new Vector3(1.6f, 0.84f, 0.8f), matWood);
            CreateBox("Lobby_Counter", levelGeoRoot.transform, new Vector3(-1.0f, 0.55f, -8.8f), new Vector3(2.2f, 1.1f, 0.85f), matWood);
            CreateBox("Tool_Bench", levelGeoRoot.transform, new Vector3(1.4f, 0.48f, -1.2f), new Vector3(1.8f, 0.96f, 0.8f), matMetal);
            CreateBox("Room002_Bed", levelGeoRoot.transform, new Vector3(-5.0f, 0.35f, 9.8f), new Vector3(1.6f, 0.7f, 2.2f), matCarpet);
            CreateBox("Room002_Table", levelGeoRoot.transform, new Vector3(-8.4f, 0.42f, 10.2f), new Vector3(1.2f, 0.84f, 0.8f), matWood);

            // =========================================================================
            // 6. RUNTIME NAVMESH BAKER (zero external packages!)
            // =========================================================================
            Physics.SyncTransforms();
            var navBaker = levelGeoRoot.AddComponent<RuntimeNavMeshBaker>();
            navBaker.AgentRadius = 0.36f;
            navBaker.AgentHeight = 1.85f;
            navBaker.BoundsCenter = new Vector3(0f, 1.5f, 0f);
            navBaker.BoundsSize = new Vector3(30f, 8f, 30f);

            // =========================================================================
            // 7. DYNAMIC DOORS (strictly wired to GameManager Day 1 sequence!)
            // =========================================================================
            CreateDoor("Door_Dorm", dynamicRoot.transform, new Vector3(-7.3f, 0f, -5.8f), 1.56f, 2.45f, 0f, "员工宿舍门", false, false, matWood);
            CreateDoor("Door_Office", dynamicRoot.transform, new Vector3(7.0f, 0f, -5.8f), 1.56f, 2.45f, 0f, "管家办公室门", true, false, matWood);
            CreateDoor("Door_Breaker", dynamicRoot.transform, new Vector3(-6.2f, 0f, -0.8f), 1.56f, 2.45f, -90f, "配电室门", false, false, matMetal);
            var toolDoor = CreateDoor("Door_ToolRoom", dynamicRoot.transform, new Vector3(6.2f, 0f, -0.8f), 1.56f, 2.45f, -90f, "工具间门", true, false, matMetal);
            var room002Door = CreateDoor("Door_002", dynamicRoot.transform, new Vector3(-7.6f, 0f, 5.8f), 1.56f, 2.45f, 0f, "002 房门（林女士）", true, false, matWood);
            CreateDoor("Door_005", dynamicRoot.transform, new Vector3(-0.8f, 0f, 5.8f), 1.56f, 2.45f, 0f, "005 房门（周先生）", true, false, matWood);
            CreateDoor("Door_008", dynamicRoot.transform, new Vector3(6.0f, 0f, 5.8f), 1.56f, 2.45f, 0f, "008 房门（已退房）", true, false, matWood);
            CreateDoor("Door_MainExit", dynamicRoot.transform, new Vector3(0.4f, 0f, -11.7f), 1.96f, 2.55f, 0f, "酒店正门出口", true, true, matExitDoor);

            gm.ToolRoomDoor = toolDoor;
            gm.Room002Door = room002Door;

            // =========================================================================
            // 8. HIDING SPOTS (along corridors & lobby for thrilling Night 1 escapes!)
            // =========================================================================
            CreateHidingSpot("Wardrobe_WestCorridor", dynamicRoot.transform, new Vector3(-9.35f, 0f, 1.5f), 90f, HidingType.Wardrobe, "西走廊衣柜", matWood);
            CreateHidingSpot("Wardrobe_EastCorridor", dynamicRoot.transform, new Vector3(9.35f, 0f, -2.0f), -90f, HidingType.Wardrobe, "东走廊衣柜", matWood);
            CreateHidingSpot("Crate_NorthCorridor", dynamicRoot.transform, new Vector3(2.2f, 0f, 5.05f), 180f, HidingType.WoodenCrate, "北走廊木箱", matWood);
            CreateHidingSpot("Wardrobe_Lobby", dynamicRoot.transform, new Vector3(4.85f, 0f, -7.2f), -90f, HidingType.Wardrobe, "门厅衣柜", matWood);
            CreateHidingSpot("Crate_BreakerRoom", dynamicRoot.transform, new Vector3(-4.8f, 0f, 1.35f), 180f, HidingType.WoodenCrate, "配电室木箱", matWood);
            CreateHidingSpot("Wardrobe_Dorm", dynamicRoot.transform, new Vector3(-9.35f, 0f, -8.5f), 90f, HidingType.Wardrobe, "宿舍衣柜", matWood);

            // =========================================================================
            // 9. DAY 1 GUIDED ACTORS, TASKS & CLUES
            // =========================================================================
            // Butler NPC behind Lobby Counter (Daytime only!)
            var butlerGo = CreateSilhouette("NPC_Butler", dynamicRoot.transform, new Vector3(-1.0f, 0f, -10.0f), matButler, false);
            var butlerTask = butlerGo.AddComponent<DayTaskInteractable>();
            butlerTask.TaskType = HotelTaskType.ButlerNPC;
            // Also make counter front trigger Butler conversation smoothly
            var counterInteract = CreateTaskProp("Lobby_ButlerBell", dynamicRoot.transform, new Vector3(-1.0f, 1.15f, -8.6f), new Vector3(0.45f, 0.14f, 0.35f), matGold, HotelTaskType.ButlerNPC);
            gm.DaytimeOnlyProps.Add(butlerGo);
            gm.DaytimeOnlyProps.Add(counterInteract.gameObject);
            gm.TargetButler = counterInteract.transform;

            // Dormitory Bed & Welcome Shift Note
            var dormBed = CreateTaskProp("Dorm_Bed", dynamicRoot.transform, new Vector3(-8.5f, 0.35f, -10.3f), new Vector3(1.8f, 0.7f, 1.2f), matCarpet, HotelTaskType.DormBedAdvance);
            gm.TargetDormBed = dormBed.transform;

            CreateNoteProp(
                "Note_DormShiftRule", dynamicRoot.transform, new Vector3(-4.0f, 0.87f, -10.35f), matPaper,
                "《临时员工值班守则》",
                "1. 白天必须服从【陈管家】安排，不得私自携带工具或在白班期间擅闯禁区。\n" +
                "2. 晚 22:00 熄灯宵禁，持枪检查员会沿主走廊巡逻。切忌奔跑发声或迎面开手电！\n" +
                "3. 紧急避险：按 [E] 躲进走廊衣柜/木箱；按 [C] 蹲伏钻过低矮【维护通道】绕到敌人背后。\n" +
                "4. 第一天请先前往南侧【门厅前台】向陈管家报到。",
                false
            );

            // Guest 002: Ms. Lin (Daytime silhouette)
            var msLinGo = CreateSilhouette("NPC_MsLin_Daytime", dynamicRoot.transform, new Vector3(-6.8f, 0f, 9.2f), matInfected, false);
            var msLinTask = msLinGo.AddComponent<DayTaskInteractable>();
            msLinTask.TaskType = HotelTaskType.Guest002_MsLin;
            gm.DaytimeOnlyProps.Add(msLinGo);
            gm.TargetMsLin = msLinGo.transform;

            // Stashed screwdriver pickup right inside North Maintenance Vent mouth (hidden until Day 1 [Q] stash!)
            var stashedScrewdriver = CreateTaskProp("Prop_StashedScrewdriver", dynamicRoot.transform, new Vector3(3.2f, 0.18f, 2.55f), new Vector3(0.48f, 0.18f, 0.24f), matGold, HotelTaskType.StashedToolPickup);
            stashedScrewdriver.gameObject.SetActive(false);
            gm.StashedScrewdriverVisual = stashedScrewdriver.gameObject;
            gm.TargetStashedTool = stashedScrewdriver.transform;

            // Tool Room Audit Workbench
            var toolRack = CreateTaskProp("Prop_ToolRack", dynamicRoot.transform, new Vector3(1.4f, 1.08f, -1.2f), new Vector3(1.25f, 0.34f, 0.48f), matGold, HotelTaskType.ToolRoomAudit);
            gm.TargetToolRack = toolRack.transform;

            // Breaker Box inside Breaker Room (optional sabotage for Night 1 blackout lure!)
            CreateTaskProp("Prop_BreakerBox", dynamicRoot.transform, new Vector3(-0.6f, 1.45f, 0.0f), new Vector3(0.35f, 0.9f, 0.75f), matMetal, HotelTaskType.BreakerBox);

            // Lobby Encrypted Archive Cabinet (Night 1 primary heist target: Hold [E] 3 seconds!)
            var archiveCab = CreateTaskProp("Prop_ArchiveCabinet", dynamicRoot.transform, new Vector3(4.3f, 0.92f, -10.5f), new Vector3(1.1f, 1.84f, 0.75f), matMetal, HotelTaskType.ArchiveCabinet);
            // Glowing red lock accent on cabinet front
            var lockBadge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lockBadge.name = "LockBadge";
            lockBadge.transform.SetParent(archiveCab.transform, false);
            lockBadge.transform.localPosition = new Vector3(0f, 0.15f, 0.52f);
            lockBadge.transform.localScale = new Vector3(0.22f, 0.12f, 0.08f);
            lockBadge.GetComponent<Renderer>().sharedMaterial = matMedkit;
            Object.DestroyImmediate(lockBadge.GetComponent<Collider>());
            gm.TargetArchiveCabinet = archiveCab.transform;

            // Optional Atmospheric Clues (Room 005 Mr. Zhou + Room 008 Red Wine Stain)
            CreateTaskProp("Prop_005Plaque", dynamicRoot.transform, new Vector3(0.95f, 1.3f, 5.52f), new Vector3(0.45f, 0.35f, 0.14f), matWood, HotelTaskType.Guest005_MrZhou);
            CreateTaskProp("Prop_008RedStain", dynamicRoot.transform, new Vector3(6.8f, 0.025f, 5.0f), new Vector3(1.1f, 0.04f, 0.9f), matBlood, HotelTaskType.Room008_RedWineStain);

            // Extra Medkit in Tool Room
            CreateTaskProp("Pickup_Medkit_Tool", dynamicRoot.transform, new Vector3(4.6f, 0.24f, -1.6f), new Vector3(0.42f, 0.22f, 0.32f), matMedkit, HotelTaskType.MedkitPickup);

            // =========================================================================
            // 10. 3D AREA SIGNAGE (Depth-Tested + Backface-Culled Brass Plaques!)
            // =========================================================================
            Material signTextMat = CreateSignShaderMat();
            CreateSign("DORM", "员工宿舍", dynamicRoot.transform, new Vector3(-6.5f, 2.82f, -5.56f), 180f, matWood, signTextMat);
            CreateSign("MAIN EXIT", "酒店正门", dynamicRoot.transform, new Vector3(1.4f, 2.88f, -11.45f), 180f, matExitDoor, signTextMat);
            CreateSign("ARCHIVE", "加密档案柜", dynamicRoot.transform, new Vector3(4.3f, 2.25f, -10.5f), 180f, matMetal, signTextMat);
            CreateSign("OFFICE", "管家办公室", dynamicRoot.transform, new Vector3(7.8f, 2.82f, -5.56f), 180f, matWood, signTextMat);
            CreateSign("BREAKER", "配电室", dynamicRoot.transform, new Vector3(-6.44f, 2.82f, 0f), 90f, matMetal, signTextMat);
            CreateSign("TOOL ROOM", "工具间", dynamicRoot.transform, new Vector3(6.44f, 2.82f, 0f), -90f, matMetal, signTextMat);
            CreateSign("VENT [C]", "维护通道 [C蹲伏]", dynamicRoot.transform, new Vector3(3.2f, 1.66f, 2.44f), 180f, matMetal, signTextMat);
            CreateSign("VENT [C]", "维护通道 [C蹲伏]", dynamicRoot.transform, new Vector3(3.2f, 1.66f, 1.96f), 0f, matMetal, signTextMat);
            CreateSign("VENT [C]", "维护通道 [C蹲伏]", dynamicRoot.transform, new Vector3(-3.2f, 1.66f, -2.44f), 0f, matMetal, signTextMat);
            CreateSign("VENT [C]", "维护通道 [C蹲伏]", dynamicRoot.transform, new Vector3(-3.2f, 1.66f, -1.96f), 180f, matMetal, signTextMat);
            CreateSign("ROOM 002", "002 林女士", dynamicRoot.transform, new Vector3(-6.8f, 2.82f, 5.56f), 0f, matWood, signTextMat);
            CreateSign("ROOM 005", "005 周先生", dynamicRoot.transform, new Vector3(0.0f, 2.82f, 5.56f), 0f, matWood, signTextMat);
            CreateSign("ROOM 008", "008 已退房", dynamicRoot.transform, new Vector3(6.8f, 2.82f, 5.56f), 0f, matWood, signTextMat);

            // =========================================================================
            // 11. DAY & NIGHT LIGHTING RIG
            // =========================================================================
            gm.DayWarmLights.Add(CreatePointLight("DayLight_Dorm", lightsRoot.transform, new Vector3(-6.5f, 3.0f, -8.5f), new Color(1.0f, 0.90f, 0.72f), 13f, 11f));
            gm.DayWarmLights.Add(CreatePointLight("DayLight_Lobby", lightsRoot.transform, new Vector3(1.4f, 3.1f, -8.5f), new Color(1.0f, 0.92f, 0.76f), 17f, 14f));
            gm.DayWarmLights.Add(CreatePointLight("DayLight_002", lightsRoot.transform, new Vector3(-6.8f, 3.0f, 8.5f), new Color(1.0f, 0.88f, 0.68f), 12f, 11f));
            gm.DayWarmLights.Add(CreatePointLight("DayLight_Tool", lightsRoot.transform, new Vector3(3.2f, 3.0f, 0f), new Color(0.98f, 0.88f, 0.70f), 11f, 10f));
            gm.DayWarmLights.Add(CreatePointLight("DayLight_Breaker", lightsRoot.transform, new Vector3(-3.2f, 3.0f, 0f), new Color(1.0f, 0.76f, 0.45f), 10f, 10f));

            gm.CorridorMainLights.Add(CreatePointLight("CorrLight_NorthW", lightsRoot.transform, new Vector3(-4.5f, 3.1f, 4.0f), new Color(0.92f, 0.88f, 0.78f), 9f, 11f));
            gm.CorridorMainLights.Add(CreatePointLight("CorrLight_NorthE", lightsRoot.transform, new Vector3(4.5f, 3.1f, 4.0f), new Color(0.92f, 0.88f, 0.78f), 9f, 11f));
            gm.CorridorMainLights.Add(CreatePointLight("CorrLight_South", lightsRoot.transform, new Vector3(0.0f, 3.1f, -4.0f), new Color(0.92f, 0.88f, 0.78f), 9f, 11f));
            gm.CorridorMainLights.Add(CreatePointLight("CorrLight_East", lightsRoot.transform, new Vector3(8.0f, 3.1f, 0.0f), new Color(0.92f, 0.88f, 0.78f), 9f, 11f));
            gm.CorridorMainLights.Add(CreatePointLight("CorrLight_West", lightsRoot.transform, new Vector3(-8.0f, 3.1f, 0.0f), new Color(0.92f, 0.88f, 0.78f), 9f, 11f));

            gm.NightEmergencyLights.Add(CreatePointLight("NightEmerg_Archive", lightsRoot.transform, new Vector3(4.0f, 2.7f, -9.8f), new Color(0.95f, 0.18f, 0.14f), 5.5f, 8f));
            gm.NightEmergencyLights.Add(CreatePointLight("NightEmerg_Dorm", lightsRoot.transform, new Vector3(-6.5f, 2.9f, -8.5f), new Color(0.28f, 0.50f, 0.82f), 5.0f, 9f));
            gm.NightEmergencyLights.Add(CreatePointLight("NightEmerg_Breaker", lightsRoot.transform, new Vector3(-3.2f, 2.8f, 0.0f), new Color(0.95f, 0.45f, 0.12f), 4.5f, 8f));
            gm.NightEmergencyLights.Add(CreatePointLight("NightEmerg_North", lightsRoot.transform, new Vector3(0.0f, 2.9f, 4.0f), new Color(0.22f, 0.40f, 0.72f), 4.2f, 10f));
            gm.NightEmergencyLights.Add(CreatePointLight("NightEmerg_008", lightsRoot.transform, new Vector3(6.8f, 2.7f, 5.1f), new Color(0.90f, 0.14f, 0.14f), 3.8f, 7f));

            // =========================================================================
            // 12. PLAYER & SPAWN POINT
            // =========================================================================
            var spawnGo = new GameObject("DormSpawnPoint");
            spawnGo.transform.SetParent(actorsRoot.transform);
            spawnGo.transform.position = new Vector3(-6.5f, 0.05f, -8.8f);
            spawnGo.transform.rotation = Quaternion.identity;
            gm.DormSpawnPoint = spawnGo.transform;

            var player = CreatePlayer(actorsRoot.transform, spawnGo.transform.position);
            gm.Player = player;

            // =========================================================================
            // 13. PATROL WAYPOINTS & NIGHT 1 INSPECTOR (spawns far from Dorm!)
            // =========================================================================
            var wpRoot = new GameObject("PatrolWaypoints");
            wpRoot.transform.SetParent(actorsRoot.transform);
            Transform[] ringWaypoints =
            {
                CreateWaypoint("WP_NE", wpRoot.transform, new Vector3(8.0f, 0f, 4.0f)),
                CreateWaypoint("WP_SE", wpRoot.transform, new Vector3(8.0f, 0f, -4.0f)),
                CreateWaypoint("WP_Lobby", wpRoot.transform, new Vector3(1.4f, 0f, -7.2f)),
                CreateWaypoint("WP_SW", wpRoot.transform, new Vector3(-8.0f, 0f, -4.0f)),
                CreateWaypoint("WP_NW", wpRoot.transform, new Vector3(-8.0f, 0f, 4.0f)),
                CreateWaypoint("WP_NorthMid", wpRoot.transform, new Vector3(0.0f, 0f, 4.0f))
            };

            var inspector = CreateEnemy("Enemy_Inspector", actorsRoot.transform, new Vector3(8.0f, 0f, 4.0f), EnemyRole.Inspector, "持枪检查员", matInspector, ringWaypoints);
            gm.NightEnemies.Add(inspector);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static Material CreateMat(string name, Color color, float smoothness)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateSignShaderMat()
        {
            string path = $"{MatFolder}/Mat_WorldSignText.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("CheckoutDay6/WorldSignText") ?? Shader.Find("GUI/Text Shader");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        private static void CreateCarpet(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        private static void CreateWallWithOpeningZ(string name, Transform parent, float z, float xMin, float xMax, float openCenterX, float openWidth, float openHeight, Material mat)
        {
            const float wallH = 3.4f;
            const float thick = 0.4f;
            float leftEnd = openCenterX - openWidth * 0.5f;
            float rightStart = openCenterX + openWidth * 0.5f;

            if (leftEnd > xMin + 0.05f)
            {
                float w = leftEnd - xMin;
                CreateBox(name + "_L", parent, new Vector3(xMin + w * 0.5f, wallH * 0.5f, z), new Vector3(w, wallH, thick), mat);
            }
            if (xMax > rightStart + 0.05f)
            {
                float w = xMax - rightStart;
                CreateBox(name + "_R", parent, new Vector3(rightStart + w * 0.5f, wallH * 0.5f, z), new Vector3(w, wallH, thick), mat);
            }
            if (wallH > openHeight + 0.05f)
            {
                float topH = wallH - openHeight;
                CreateBox(name + "_Top", parent, new Vector3(openCenterX, openHeight + topH * 0.5f, z), new Vector3(openWidth, topH, thick), mat);
            }
        }

        private static void CreateWallWithOpeningX(string name, Transform parent, float x, float zMin, float zMax, float openCenterZ, float openWidth, float openHeight, Material mat)
        {
            const float wallH = 3.4f;
            const float thick = 0.4f;
            float backEnd = openCenterZ - openWidth * 0.5f;
            float frontStart = openCenterZ + openWidth * 0.5f;

            if (backEnd > zMin + 0.05f)
            {
                float d = backEnd - zMin;
                CreateBox(name + "_B", parent, new Vector3(x, wallH * 0.5f, zMin + d * 0.5f), new Vector3(thick, wallH, d), mat);
            }
            if (zMax > frontStart + 0.05f)
            {
                float d = zMax - frontStart;
                CreateBox(name + "_F", parent, new Vector3(x, wallH * 0.5f, frontStart + d * 0.5f), new Vector3(thick, wallH, d), mat);
            }
            if (wallH > openHeight + 0.05f)
            {
                float topH = wallH - openHeight;
                CreateBox(name + "_Top", parent, new Vector3(x, openHeight + topH * 0.5f, openCenterZ), new Vector3(thick, topH, openWidth), mat);
            }
        }

        private static DoorInteractable CreateDoor(string name, Transform parent, Vector3 hingePos, float width, float height, float yawDeg, string displayName, bool locked, bool isExit, Material mat)
        {
            var pivot = new GameObject(name);
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = hingePos;
            pivot.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "DoorLeaf";
            leaf.transform.SetParent(pivot.transform, false);
            leaf.transform.localPosition = new Vector3(width * 0.5f, height * 0.5f, 0f);
            leaf.transform.localScale = new Vector3(width, height, 0.12f);
            leaf.GetComponent<Renderer>().sharedMaterial = mat;

            var handle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            handle.name = "Handle";
            handle.transform.SetParent(leaf.transform, false);
            handle.transform.localPosition = new Vector3(0.38f, -0.05f, 0.65f);
            handle.transform.localScale = new Vector3(0.08f, 0.06f, 0.9f);
            Object.DestroyImmediate(handle.GetComponent<Collider>());

            var door = pivot.AddComponent<DoorInteractable>();
            door.DoorName = displayName;
            door.HingePivot = pivot.transform;
            door.IsLocked = locked;
            door.IsMainExit = isExit;
            return door;
        }

        private static void CreateHidingSpot(string name, Transform parent, Vector3 pos, float yawDeg, HidingType type, string displayName, Material mat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            float h = type == HidingType.Wardrobe ? 2.25f : 1.35f;
            float w = type == HidingType.Wardrobe ? 1.15f : 1.1f;
            float d = type == HidingType.Wardrobe ? 0.9f : 1.0f;

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            body.transform.localScale = new Vector3(w, h, d);
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var hidePt = new GameObject("HidePoint");
            hidePt.transform.SetParent(root.transform, false);
            hidePt.transform.localPosition = new Vector3(0f, 0.1f, d * 0.55f);
            hidePt.transform.localRotation = Quaternion.identity;

            var exitPt = new GameObject("ExitPoint");
            exitPt.transform.SetParent(root.transform, false);
            exitPt.transform.localPosition = new Vector3(0f, 0.05f, d * 0.5f + 0.95f);
            exitPt.transform.localRotation = Quaternion.identity;

            var spot = root.AddComponent<HidingSpot>();
            spot.DisplayName = displayName;
            spot.SpotType = type;
            spot.EntryNoiseRadius = type == HidingType.WoodenCrate ? 8.0f : 5.0f;
            spot.HidePoint = hidePt.transform;
            spot.ExitPoint = exitPt.transform;
        }

        private static DayTaskInteractable CreateTaskProp(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, HotelTaskType type)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var task = go.AddComponent<DayTaskInteractable>();
            task.TaskType = type;
            return task;
        }

        private static void CreateNoteProp(string name, Transform parent, Vector3 pos, Material mat, string title, string body, bool grantsEvidence)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.42f, 0.03f, 0.30f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var note = go.AddComponent<NoteInteractable>();
            note.NoteTitle = title;
            note.NoteBody = body;
            note.GrantsEvidence = grantsEvidence;
        }

        private static void CreateSign(string editorFallback, string chineseText, Transform parent, Vector3 pos, float yawDeg, Material plaqueMat, Material signTextMat)
        {
            var holder = new GameObject("Sign_" + editorFallback);
            holder.transform.SetParent(parent, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var plaque = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plaque.name = "Plaque";
            plaque.transform.SetParent(holder.transform, false);
            plaque.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            plaque.transform.localScale = new Vector3(1.55f, 0.34f, 0.04f);
            plaque.GetComponent<Renderer>().sharedMaterial = plaqueMat;
            Object.DestroyImmediate(plaque.GetComponent<Collider>());

            var textGo = new GameObject("Label");
            textGo.transform.SetParent(holder.transform, false);
            textGo.transform.localPosition = Vector3.zero;
            textGo.transform.localRotation = Quaternion.identity;
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = editorFallback;
            tm.fontSize = 36;
            tm.characterSize = 0.052f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.98f, 0.92f, 0.78f);
            var lbl = textGo.AddComponent<WorldSignLabel>();
            lbl.ChineseLabel = chineseText;
            lbl.SignShaderTemplate = signTextMat;
        }

        private static Light CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.Soft;
            return l;
        }

        private static FirstPersonController CreatePlayer(Transform parent, Vector3 spawnPos)
        {
            var go = new GameObject("Player");
            go.tag = "Player";
            go.transform.SetParent(parent, false);
            go.transform.position = spawnPos;

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.34f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.25f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.fieldOfView = 68f;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.06f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.AddComponent<AudioListener>();

            var flashGo = new GameObject("Flashlight");
            flashGo.transform.SetParent(camGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0.18f, -0.14f, 0.12f);
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.color = new Color(1.0f, 0.95f, 0.84f);
            flash.intensity = 22f;
            flash.range = 17f;
            flash.spotAngle = 54f;
            flash.innerSpotAngle = 28f;
            flash.shadows = LightShadows.Soft;

            var fpc = go.AddComponent<FirstPersonController>();
            fpc.PlayerCamera = cam;
            fpc.Flashlight = flash;
            go.AddComponent<PlayerInteractor>();
            return fpc;
        }

        private static GameObject CreateSilhouette(string name, Transform parent, Vector3 pos, Material mat, bool addRifle)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            body.transform.localScale = new Vector3(0.58f, 0.92f, 0.42f);
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            head.transform.localScale = new Vector3(0.36f, 0.40f, 0.36f);
            head.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(head.GetComponent<Collider>());

            if (addRifle)
            {
                var gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gun.name = "RifleProp";
                gun.transform.SetParent(root.transform, false);
                gun.transform.localPosition = new Vector3(0.28f, 1.25f, 0.45f);
                gun.transform.localScale = new Vector3(0.08f, 0.12f, 0.75f);
                Object.DestroyImmediate(gun.GetComponent<Collider>());
            }

            return root;
        }

        private static HotelEnemyAI CreateEnemy(string name, Transform parent, Vector3 pos, EnemyRole role, string displayName, Material mat, Transform[] waypoints)
        {
            var root = CreateSilhouette(name, parent, pos, mat, role == EnemyRole.Inspector);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.36f;
            agent.height = 1.85f;
            agent.speed = 2.4f;
            agent.angularSpeed = 360f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.6f;

            var lightGo = new GameObject("InspectorFlashlight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.55f, 0.25f);
            var spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(0.85f, 0.92f, 1.0f);
            spot.intensity = 26f;
            spot.range = 16f;
            spot.spotAngle = 52f;
            spot.shadows = LightShadows.Soft;

            var ai = root.AddComponent<HotelEnemyAI>();
            ai.Role = role;
            ai.DisplayName = displayName;
            ai.Waypoints = waypoints;
            ai.EnemyFlashlight = spot;
            return ai;
        }

        private static Transform CreateWaypoint(string name, Transform parent, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            return go.transform;
        }
    }
}
