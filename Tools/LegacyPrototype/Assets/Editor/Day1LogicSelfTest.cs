using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Automated end-to-end logic, sequence-lock, anti-cheat, and NavMesh verification suite
    /// executed directly inside Unity 6 batchmode (`unity run`). Fails with non-zero exit if any rule breaks!
    /// </summary>
    public static class Day1LogicSelfTest
    {
        private const string ScenePath = "Assets/Scenes/HotelPrototype.unity";

        public static void RunAllTests()
        {
            int passed = 0;
            void Assert(bool cond, string name)
            {
                if (!cond)
                {
                    Debug.LogError($"[SELF-TEST FAILED] {name}");
                    throw new Exception("Self-test failed: " + name);
                }
                passed++;
                Debug.Log($"[SELF-TEST PASS #{passed}] {name}");
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var player = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
            var navBaker = UnityEngine.Object.FindAnyObjectByType<RuntimeNavMeshBaker>();
            var signs = UnityEngine.Object.FindObjectsByType<WorldSignLabel>(FindObjectsSortMode.None);
            var doors = UnityEngine.Object.FindObjectsByType<DoorInteractable>(FindObjectsSortMode.None);
            var hidingSpots = UnityEngine.Object.FindObjectsByType<HidingSpot>(FindObjectsSortMode.None);

            // 1. Scene wiring & Sign Shader audit
            Assert(gm != null && player != null && navBaker != null, "Core GameManager, Player, RuntimeNavMeshBaker exist");
            Assert(gm.TargetButler != null && gm.TargetMsLin != null && gm.TargetToolRack != null &&
                   gm.TargetDormBed != null && gm.TargetStashedTool != null && gm.TargetArchiveCabinet != null,
                   "All 6 guided waypoint targets wired");
            Assert(gm.ToolRoomDoor != null && gm.Room002Door != null, "Sequence-locked doors wired");
            Assert(signs.Length >= 12, $"3D doorway signs present ({signs.Length})");
            foreach (var s in signs)
            {
                Assert(s.SignShaderTemplate != null && s.SignShaderTemplate.shader != null &&
                       s.SignShaderTemplate.shader.name == "CheckoutDay6/WorldSignText",
                       $"Sign '{s.ChineseLabel}' uses depth-tested CheckoutDay6/WorldSignText shader");
            }

            // 2. Initial Day 1 state & sequence locks
            gm.InitializeDay1State();
            Assert(gm.CurrentStep == Day1Step.WakeUp_ReportToButler && !gm.IsNight && gm.CurrentDay == 1,
                   "Starts strictly on Day 1 WakeUp_ReportToButler (Daytime)");
            Assert(gm.ToolRoomDoor.IsLocked && gm.Room002Door.IsLocked,
                   "ToolRoom and Room002 locked before Butler briefing");
            Assert(!gm.StashedScrewdriverVisual.activeSelf, "Stashed screwdriver hidden before stashing");
            Assert(gm.NightEnemies.Count == 1 && !gm.NightEnemies[0].gameObject.activeSelf,
                   "Night Inspector inactive during Daytime");

            // 3. Anti-cheat: cannot sleep early & cannot escape Main Exit in Daytime
            Assert(!gm.TryAdvancePhaseFromDormBed(), "Cannot advance to Night before Butler briefing");
            DoorInteractable mainExit = null;
            foreach (var d in doors) if (d.IsMainExit) mainExit = d;
            Assert(mainExit != null, "Main Exit door exists");
            mainExit.Interact(player);
            Assert(!gm.IsEnded && mainExit.IsLocked, "Cannot escape through Main Exit during Day 1");

            // 4. Butler Briefing -> unlocks 002 & ToolRoom
            gm.OnButlerDay1Briefing();
            Assert(gm.TalkedToButler && gm.CurrentStep == Day1Step.Day_DeliverToMsLin, "Butler briefing advances to Day_DeliverToMsLin");
            Assert(!gm.Room002Door.IsLocked && !gm.ToolRoomDoor.IsLocked, "Butler unlocks Room002 and ToolRoom");
            Assert(!gm.TryAdvancePhaseFromDormBed(), "Cannot skip to Night before delivering to Ms. Lin");

            // 5. Ms. Lin Delivery -> advances to Tool Room
            gm.OnMsLinDay1Delivery();
            Assert(gm.DeliveredToMsLin && gm.CurrentStep == Day1Step.Day_AuditToolRoom, "Ms. Lin delivery advances to Day_AuditToolRoom");
            Assert(!gm.TryAdvancePhaseFromDormBed(), "Cannot skip to Night before Tool Room audit");

            // 6. Tool Room [Q] Stash + Anti-Daytime-Pickup guard!
            Assert(gm.TryStashToolInDaytime(), "Daytime [Q] stash succeeds");
            Assert(gm.StashedToolForNight && gm.StashedScrewdriverVisual.activeSelf && gm.CurrentStep == Day1Step.Day_ReturnToDormForNight,
                   "Stashing sets visual active and advances to Day_ReturnToDormForNight");
            Assert(!gm.TryPickupStashedTool() && !gm.HasScrewdriver,
                   "ANTI-CHEAT PASS: Cannot pick up stashed screwdriver during Daytime!");

            // 7. Enter Night 1 -> Inspector activates far from Dorm -> Retrieve tool -> Pry Archive -> Return to Dorm
            Assert(gm.TryAdvancePhaseFromDormBed() && gm.IsNight && gm.CurrentStep == Day1Step.Night_GetScrewdriver,
                   "Dorm bed cleanly advances to Night 1 (Night_GetScrewdriver)");
            var inspector = gm.NightEnemies[0];
            Assert(inspector.gameObject.activeSelf, "Inspector activates at Night 1");
            float spawnDist = Vector3.Distance(inspector.transform.position, gm.DormSpawnPoint.position);
            Assert(spawnDist > 12f, $"Inspector spawns safely far from Dorm ({spawnDist:F1}m > 12m)");
            Assert(!gm.TryAdvancePhaseFromDormBed(), "Cannot sleep through Night 1 before getting Archive File");

            Assert(gm.TryPickupStashedTool() && gm.HasScrewdriver && gm.CurrentStep == Day1Step.Night_PryArchiveCabinet,
                   "Retrieving stashed screwdriver works at Night and advances to Night_PryArchiveCabinet");

            mainExit.Interact(player);
            Assert(!gm.IsEnded, "ANTI-CHEAT PASS: Cannot prematurely escape Main Exit on Night 1");

            gm.OnArchiveCabinetOpened();
            Assert(gm.HasArchiveFile && gm.CurrentStep == Day1Step.Night_ReturnToDormSurvive,
                   "Opening Archive Cabinet sets HasArchiveFile and advances to Night_ReturnToDormSurvive");

            // 8. Return to Dorm -> Day 2 Morning -> Butler Inspection Verdict
            Assert(gm.TryAdvancePhaseFromDormBed() && !gm.IsNight && gm.CurrentDay == 2 && gm.CurrentStep == Day1Step.Day2_ButlerInspection,
                   "Returning to Dorm with file cleanly transitions to Day 2 Morning Butler Inspection");
            Assert(!inspector.gameObject.activeSelf, "Inspector deactivates on Day 2 Morning");

            gm.OnDay2ButlerInspection();
            Assert(gm.CurrentStep == Day1Step.SliceComplete && gm.IsEnded && gm.IsVictory && gm.SuspicionLevel == 0,
                   "Butler Inspection completes vertical slice cleanly with SuspicionLevel=0 for stealth route");

            // 9. Runtime NavMesh Bake & Ring Pathfinding Integrity
            Physics.SyncTransforms();
            navBaker.BakeNow();

            Vector3[] mustBeOnNavMesh =
            {
                gm.DormSpawnPoint.position,
                new Vector3(1.4f, 0f, -7.2f),   // Lobby
                new Vector3(8.0f, 0f, 4.0f),    // Inspector spawn NE
                new Vector3(-8.0f, 0f, -4.0f),  // SW corridor
                new Vector3(-8.0f, 0f, 4.0f),   // NW corridor
                new Vector3(3.0f, 0f, 0f),      // Tool room interior
                new Vector3(-3.0f, 0f, 0f),     // Breaker room interior
                new Vector3(-6.8f, 0f, 8.0f)    // Room 002 interior
            };
            foreach (var pt in mustBeOnNavMesh)
            {
                Assert(NavMesh.SamplePosition(pt, out _, 1.0f, NavMesh.AllAreas), $"NavMesh valid at {pt}");
            }

            foreach (var hs in hidingSpots)
            {
                Assert(hs.ExitPoint != null && NavMesh.SamplePosition(hs.ExitPoint.position, out _, 1.0f, NavMesh.AllAreas),
                       $"HidingSpot '{hs.DisplayName}' ExitPoint is on valid NavMesh");
            }

            // Verify Inspector can pathfind around ring to Lobby AND to Dorm corridor
            var path1 = new NavMeshPath();
            Assert(NavMesh.CalculatePath(inspector.transform.position, new Vector3(1.4f, 0f, -7.2f), NavMesh.AllAreas, path1) &&
                   path1.status == NavMeshPathStatus.PathComplete,
                   "Complete NavMesh path from Inspector NE spawn to Lobby Archive area");

            var path2 = new NavMeshPath();
            Assert(NavMesh.CalculatePath(inspector.transform.position, new Vector3(-6.5f, 0f, -4.0f), NavMesh.AllAreas, path2) &&
                   path2.status == NavMeshPathStatus.PathComplete,
                   "Complete NavMesh path from Inspector NE spawn to Dormitory corridor");

            Debug.Log($"========== ALL {passed} AUTOMATED DAY-1 LOGIC & NAVMESH TESTS PASSED! ==========");
        }
    }
}
