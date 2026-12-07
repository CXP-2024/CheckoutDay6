using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Strict, sequence-locked vertical-slice progression for Day 1 -> Night 1 -> Day 2 Morning.
    /// Prevents sequence breaking (e.g., no daytime tool retrieval or daytime escape).
    /// </summary>
    public enum Day1Step
    {
        WakeUp_ReportToButler,      // 1. Go to Lobby counter and report to Butler
        Day_DeliverToMsLin,         // 2. Deliver meal to Room 002 (Ms. Lin warns you & hints to stash tool)
        Day_AuditToolRoom,          // 3. Audit Tool Room ([E] normal audit, [Q] optional secret stash for night)
        Day_ReturnToDormForNight,   // 4. Return to Dorm bed ([E]) to enter Night 1 curfew
        Night_GetScrewdriver,       // 5. Sneak out at night: retrieve stashed tool (or steal loudly in Tool Room)
        Night_PryArchiveCabinet,    // 6. Hold [E] for 3s to pry open Lobby Archive Cabinet (makes noise!)
        Night_ReturnToDormSurvive,  // 7. Evade Inspector & return to Dorm bed to survive until Day 2 morning
        Day2_ButlerInspection,      // 8. Morning! Report to Butler in Lobby for his inspection verdict
        SliceComplete               // 9. Vertical slice finished with full stats summary
    }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Scene References")]
        public FirstPersonController Player;
        public Transform DormSpawnPoint;
        public DoorInteractable ToolRoomDoor;
        public DoorInteractable Room002Door;
        public GameObject StashedScrewdriverVisual;

        [Header("Guided Waypoint Targets (Indexed by Day1Step)")]
        public Transform TargetButler;
        public Transform TargetMsLin;
        public Transform TargetToolRack;
        public Transform TargetDormBed;
        public Transform TargetStashedTool;
        public Transform TargetArchiveCabinet;

        [Header("Lighting & Enemies")]
        public List<Light> DayWarmLights = new List<Light>();
        public List<Light> CorridorMainLights = new List<Light>();
        public List<Light> NightEmergencyLights = new List<Light>();
        public List<HotelEnemyAI> NightEnemies = new List<HotelEnemyAI>();
        public List<GameObject> DaytimeOnlyProps = new List<GameObject>();

        [Header("Strict State")]
        public Day1Step CurrentStep = Day1Step.WakeUp_ReportToButler;
        public int CurrentDay = 1;
        public bool IsNight;
        public int SuspicionLevel;

        [Header("Day 1 / Night 1 Persistent Flags")]
        public bool TalkedToButler;
        public bool DeliveredToMsLin;
        public bool AuditedToolRoom;
        public bool StashedToolForNight;
        public bool StoleToolLoudlyAtNight;
        public bool HasScrewdriver;
        public bool SabotagedBreaker;
        public bool CorridorLightsOut;
        public bool HasArchiveFile;
        public bool HasKeycard;
        public bool HasInhibitor;
        public bool HasControlGroupEvidence;
        public bool HelpedMsLin;
        public int TimesSpotted;
        public int TimesHid;

        // Compatibility fields for HUD
        public int DayTasksCompleted => (DeliveredToMsLin ? 1 : 0) + (AuditedToolRoom ? 1 : 0);
        public int DayTasksRequired => 2;

        public bool IsReadingNote { get; private set; }
        public string ActiveNoteTitle { get; private set; }
        public string ActiveNoteBody { get; private set; }

        public bool IsEnded { get; private set; }
        public bool IsVictory { get; private set; }
        public string EndingTitle { get; private set; }
        public string EndingDescription { get; private set; }

        public string CurrentToast { get; private set; }
        public float ToastTimer { get; private set; }

        public bool AimWarningActive { get; private set; }
        public float AimWarningProgress { get; private set; }

        public bool HoldProgressActive { get; private set; }
        public float HoldProgress01 { get; private set; }
        public string HoldProgressLabel { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (Player == null) Player = FindAnyObjectByType<FirstPersonController>();
            InitializeDay1State();
        }

        public void InitializeDay1State()
        {
            if (Instance == null) Instance = this;
            CurrentStep = Day1Step.WakeUp_ReportToButler;
            CurrentDay = 1;
            IsNight = false;
            SuspicionLevel = 0;

            TalkedToButler = false;
            DeliveredToMsLin = false;
            AuditedToolRoom = false;
            StashedToolForNight = false;
            StoleToolLoudlyAtNight = false;
            HasScrewdriver = false;
            SabotagedBreaker = false;
            CorridorLightsOut = false;
            HasArchiveFile = false;
            HasControlGroupEvidence = false;
            TimesSpotted = 0;
            TimesHid = 0;
            IsEnded = false;
            IsReadingNote = false;

            // Strict sequence locks at Day 1 start: Tool Room & 002 unlock once Butler assigns work
            if (ToolRoomDoor != null)
            {
                ToolRoomDoor.IsLocked = true;
                ToolRoomDoor.IsOpen = false;
            }
            if (Room002Door != null)
            {
                Room002Door.IsLocked = true;
                Room002Door.IsOpen = false;
            }
            if (StashedScrewdriverVisual != null)
                StashedScrewdriverVisual.SetActive(false);

            ApplyPhaseVisualsAndActors();
            ShowToast("【第 1 天 · 上岗】你受雇来到偏远疗养酒店当临时工。先走出宿舍，跟着屏幕金色路标去【门厅前台】找陈管家报到！", 6.0f);
        }

        private void Update()
        {
            if (ToastTimer > 0f) ToastTimer -= Time.deltaTime;

            if (IsReadingNote && (GameInput.GetCloseOrPausePressed() || GameInput.GetInteractPressed()))
            {
                CloseNote();
            }

            if (IsEnded && GameInput.GetRestartPressed())
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(
                    UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex
                );
            }

            if (IsNight && Player != null && !Player.IsDead && !IsEnded)
            {
                float danger = HotelEnemyAI.GetClosestDanger01(Player.transform.position);
                ProceduralAudio.Instance?.UpdateHeartbeat(danger);
            }
        }

        public Transform GetCurrentWaypointTarget()
        {
            switch (CurrentStep)
            {
                case Day1Step.WakeUp_ReportToButler: return TargetButler;
                case Day1Step.Day_DeliverToMsLin: return TargetMsLin;
                case Day1Step.Day_AuditToolRoom: return TargetToolRack;
                case Day1Step.Day_ReturnToDormForNight: return TargetDormBed;
                case Day1Step.Night_GetScrewdriver:
                    return StashedToolForNight ? TargetStashedTool : TargetToolRack;
                case Day1Step.Night_PryArchiveCabinet: return TargetArchiveCabinet;
                case Day1Step.Night_ReturnToDormSurvive: return TargetDormBed;
                case Day1Step.Day2_ButlerInspection: return TargetButler;
                default: return null;
            }
        }

        public string GetCurrentWaypointLabel()
        {
            switch (CurrentStep)
            {
                case Day1Step.WakeUp_ReportToButler: return "门厅前台 · 找陈管家报到";
                case Day1Step.Day_DeliverToMsLin: return "北侧 002 房 · 给林女士送餐";
                case Day1Step.Day_AuditToolRoom: return "东侧工具间 · 清点工具（可按Q偷藏）";
                case Day1Step.Day_ReturnToDormForNight: return "西南宿舍 · 上床等待入夜宵禁";
                case Day1Step.Night_GetScrewdriver:
                    return StashedToolForNight ? "维护通道口 · 取出藏好的螺丝刀" : "东侧工具间 · 冒险硬偷螺丝刀";
                case Day1Step.Night_PryArchiveCabinet: return "门厅档案柜 · 长按[E]撬锁查真相";
                case Day1Step.Night_ReturnToDormSurvive: return "西南宿舍 · 甩开追兵安全回房";
                case Day1Step.Day2_ButlerInspection: return "门厅前台 · 应付陈管家次日清点";
                default: return "";
            }
        }

        public void ShowToast(string msg, float duration = 3.6f)
        {
            CurrentToast = msg;
            ToastTimer = duration;
        }

        public void OpenNote(string title, string body)
        {
            IsReadingNote = true;
            ActiveNoteTitle = title;
            ActiveNoteBody = body;
            if (Player != null) Player.LockCursor(false);
        }

        public void CloseNote()
        {
            IsReadingNote = false;
            if (Player != null && !IsEnded && !Player.IsDead) Player.LockCursor(true);
        }

        public void SetAimWarning(bool active, float progress01)
        {
            AimWarningActive = active;
            AimWarningProgress = progress01;
        }

        public void SetHoldProgress(bool active, float progress01, string label = "")
        {
            HoldProgressActive = active;
            HoldProgress01 = Mathf.Clamp01(progress01);
            HoldProgressLabel = label;
        }

        // =========================================================================
        // STRICT STEP TRANSITIONS (Each step checks preconditions!)
        // =========================================================================

        public void OnButlerDay1Briefing()
        {
            if (CurrentStep != Day1Step.WakeUp_ReportToButler) return;
            TalkedToButler = true;
            CurrentStep = Day1Step.Day_DeliverToMsLin;
            if (Room002Door != null) Room002Door.IsLocked = false;
            if (ToolRoomDoor != null) ToolRoomDoor.IsLocked = false;

            ProceduralAudio.Instance?.PlayChime();
            OpenNote(
                "陈管家 · 第 1 天值班交代",
                "陈管家推了推金丝眼镜，露出无懈可击的礼貌微笑：\n\n" +
                "“欢迎顶班。酒店正在进行封闭疗程，合同期内正门统一管控，切勿私自外出。\n" +
                "你今天的白班只有两件事：\n" +
                "  1. 先去北侧【002 房】给林女士送餐（她近来神经衰弱，送完就走，别多问）；\n" +
                "  2. 再去东侧【工具间】清点维修工具并归位——明早我会逐件核对，一件也不能少。\n\n" +
                "晚 22:00 宵禁，持枪检查员会整夜巡逻。干完活乖乖回宿舍休息。”"
            );
        }

        public void OnMsLinDay1Delivery()
        {
            if (CurrentStep != Day1Step.Day_DeliverToMsLin) return;
            DeliveredToMsLin = true;
            CurrentStep = Day1Step.Day_AuditToolRoom;

            ProceduralAudio.Instance?.PlayPaper();
            OpenNote(
                "002 房 · 林女士的低语（重要提示！）",
                "林女士接过餐盘时，手指抖得几乎端不住水杯。她飞快瞥了眼走廊，压低声音对你说：\n\n" +
                "“新来的……听好，你的上一任根本没离职！这里晚上不让人走，档案都在门厅那只上锁的【铁皮档案柜】里。\n" +
                "待会你去【工具间】清点时，千万别把螺丝刀直接揣身上——管家会检查！\n" +
                "按 [Q] 把螺丝刀偷偷塞进工具间北墙底下的【维护通道口】，等今晚熄灯后，再按 [C] 蹲伏溜出来取走它！”"
            );
        }

        public void OnToolRoomAuditComplete()
        {
            if (CurrentStep != Day1Step.Day_AuditToolRoom) return;
            AuditedToolRoom = true;
            CurrentStep = Day1Step.Day_ReturnToDormForNight;
            ProceduralAudio.Instance?.PlayChime();
            ShowToast("工具清点完成！趁管家不在，强烈建议按 [Q] 把螺丝刀偷偷藏进维护通道口（也可直接回宿舍入夜）。", 5.0f);
        }

        public bool TryStashToolInDaytime()
        {
            if (IsNight || !TalkedToButler || StashedToolForNight || HasScrewdriver) return false;
            StashedToolForNight = true;
            if (StashedScrewdriverVisual != null) StashedScrewdriverVisual.SetActive(true);
            ProceduralAudio.Instance?.PlayLocker(TargetToolRack != null ? TargetToolRack.position : Vector3.zero);

            if (CurrentStep == Day1Step.Day_AuditToolRoom)
            {
                AuditedToolRoom = true;
                CurrentStep = Day1Step.Day_ReturnToDormForNight;
            }

            ShowToast("干得漂亮！螺丝刀已藏进北侧维护通道暗格（并用废铁管顶替了空位）。现在回【员工宿舍】对床按 [E] 等待入夜！", 5.2f);
            return true;
        }

        public bool TryPickupStashedTool()
        {
            if (!StashedToolForNight || HasScrewdriver) return false;
            // STRICT LOGIC GUARD: Cannot carry contraband around during Daytime!
            if (!IsNight)
            {
                ShowToast("螺丝刀已经藏好在维护通道里了——白天拿在身上会被管家发现，等今晚入夜后再来取！", 3.6f);
                return false;
            }

            HasScrewdriver = true;
            if (StashedScrewdriverVisual != null) StashedScrewdriverVisual.SetActive(false);
            if (CurrentStep == Day1Step.Night_GetScrewdriver)
                CurrentStep = Day1Step.Night_PryArchiveCabinet;

            ProceduralAudio.Instance?.PlayChime();
            ShowToast("成功取出藏好的【维修螺丝刀】！现在避开检查员，潜行去门厅【档案柜】长按 [E] 撬锁！", 4.5f);
            return true;
        }

        public bool TryStealToolAtNight(Vector3 pos, GameObject actor)
        {
            if (!IsNight || HasScrewdriver) return false;
            HasScrewdriver = true;
            StoleToolLoudlyAtNight = true;
            SuspicionLevel += 2;
            if (CurrentStep == Day1Step.Night_GetScrewdriver)
                CurrentStep = Day1Step.Night_PryArchiveCabinet;

            ProceduralAudio.Instance?.PlayLocker(pos);
            SoundEmitter.Emit(pos, 14f, SoundCategory.PlayerDoorOrProp, actor);
            ShowToast("硬撬拿到了【维修螺丝刀】！声响很大且留下空缺，快走——去门厅【档案柜】撬锁！", 4.2f);
            return true;
        }

        public void OnArchiveCabinetOpened()
        {
            if (HasArchiveFile) return;
            HasArchiveFile = true;
            HasControlGroupEvidence = true;
            if (CurrentStep == Day1Step.Night_PryArchiveCabinet)
                CurrentStep = Day1Step.Night_ReturnToDormSurvive;

            ProceduralAudio.Instance?.PlayPaper();
            OpenNote(
                "绝密档案：008 房与第六日封楼计划",
                "你撬开铁柜，在泛黄的文件夹里抽出一页带红章的内部纪要：\n\n" +
                "• 【008 房】登记为“已退房”，实际关押着出现夜间失控症状的上一任临时工 #07；\n" +
                "• 酒店的“六日封闭疗程”已引发感染，住客夜间尸变、清晨靠药压制并失忆；\n" +
                "• 【第六日午夜】管理方将转移重要人员并彻底封锁酒店——临时员工不在撤离名单内。\n\n" +
                "★ 当务之急：天亮前安全溜回【员工宿舍】锁门睡下，明早别在管家面前露馅！"
            );
        }

        public void TriggerNightBlackout(Vector3 breakerPos)
        {
            CorridorLightsOut = true;
            foreach (var l in CorridorMainLights)
                if (l != null) l.enabled = false;
            ProceduralAudio.Instance?.PlayBreaker(breakerPos);
            SoundEmitter.Emit(breakerPos, 40f, SoundCategory.ElectricalSabotage, gameObject);
            ShowToast("滋啦——走廊照明全部切断！检查员正朝【配电室】赶来，趁现在绕路去门厅！", 4.2f);
        }

        public bool TryAdvancePhaseFromDormBed()
        {
            if (!IsNight)
            {
                if (CurrentStep == Day1Step.WakeUp_ReportToButler)
                {
                    ShowToast("刚上岗还没去门厅找【陈管家】报到呢，先出门往南大厅走吧！", 3.2f);
                    return false;
                }
                if (CurrentStep == Day1Step.Day_DeliverToMsLin)
                {
                    ShowToast("今天还没给 002 房【林女士】送餐，先顺着金色路标去北走廊 002 房！", 3.2f);
                    return false;
                }
                if (CurrentStep == Day1Step.Day_AuditToolRoom)
                {
                    ShowToast("今天还没去东侧【工具间】清点工具，先完成白班工作再入夜！", 3.2f);
                    return false;
                }
                if (CurrentStep == Day1Step.Day2_ButlerInspection)
                {
                    ShowToast("天已经亮了！先去门厅前台应付【陈管家】的晨间清点吧。", 3.2f);
                    return false;
                }

                // Enter Night 1!
                IsNight = true;
                CorridorLightsOut = false;
                CurrentStep = Day1Step.Night_GetScrewdriver;
                ApplyPhaseVisualsAndActors();
                ProceduralAudio.Instance?.PlayChime();

                string nightTip = StashedToolForNight
                    ? "【第 1 夜 · 22:00 宵禁】持枪检查员已开始巡逻！按 [C] 蹲伏钻维护通道去取白天藏好的螺丝刀（按 [F] 开关手电，躲进衣柜按 [E]）！"
                    : "【第 1 夜 · 22:00 宵禁】白天没藏工具——现在必须避开检查员，冒险潜进东侧【工具间】硬偷螺丝刀！";
                ShowToast(nightTip, 6.0f);
                return true;
            }
            else
            {
                // Night -> Day 2 Morning
                if (!HasArchiveFile)
                {
                    ShowToast("还没撬开门厅【档案柜】拿到真相记录呢！顺着金色路标去查清前任失踪的真相再回房。", 3.8f);
                    return false;
                }

                IsNight = false;
                CurrentDay = 2;
                CorridorLightsOut = false;
                CurrentStep = Day1Step.Day2_ButlerInspection;
                if (TimesSpotted > 0) SuspicionLevel += 1;
                if (SabotagedBreaker && CorridorLightsOut) SuspicionLevel += 1;
                ApplyPhaseVisualsAndActors();
                ProceduralAudio.Instance?.PlayChime();

                ShowToast("【第 2 天 · 清晨】你惊险熬过了第一夜！现在去门厅前台，看看【陈管家】有没有察觉昨晚的异样……", 5.2f);
                return true;
            }
        }

        public void OnDay2ButlerInspection()
        {
            if (CurrentStep != Day1Step.Day2_ButlerInspection) return;
            CurrentStep = Day1Step.SliceComplete;
            ProceduralAudio.Instance?.PlayChime();

            string verdict;
            if (SuspicionLevel == 0)
            {
                verdict = "陈管家仔细核对完工具架与门厅账本，微微颔首：\n“不错，工具一件不少，昨晚走廊也没听说出什么乱子。继续保持这份安分吧。”\n\n★ 评价：【完美潜行】—— 你的伪装天衣无缝，次日警戒维持最低！";
            }
            else if (SuspicionLevel == 1)
            {
                verdict = "陈管家停在工具架前皱起眉头，缓缓回头盯住你：\n“3 号螺丝刀换了位置，而且配电箱昨晚跳了闸……刚好都是你白班经手的区域，真巧啊。今晚走廊会多盯几眼。”\n\n★ 评价：【露出破绽】—— 次日警戒已升至中等！";
            }
            else
            {
                verdict = "陈管家啪地合上账本，脸上的笑容彻底消失：\n“工具间缺了件工具，夜间检查员也报告有人撬了档案柜。别耍小聪明——从今晚起，工具间与门厅将进入最高警戒封锁！”\n\n★ 评价：【高度怀疑】—— 昨晚留下的痕迹直接引爆了酒店封锁！";
            }

            string summary =
                verdict + "\n\n" +
                $"—— 第 1 天完整闭环测试报告 ——\n" +
                $"白天暗藏工具：{(StashedToolForNight ? "是（隐蔽调包）" : "否（夜间硬偷）")}   |   配电断电引怪：{(CorridorLightsOut ? "是" : "否")}\n" +
                $"被检查员目击次数：{TimesSpotted}   |   箱柜躲藏次数：{TimesHid}   |   最终怀疑度：{SuspicionLevel}\n\n" +
                "按 [R] 重新体验第一天（可尝试不藏工具/触发断电/被发现等不同分支！）";

            TriggerEnding("第一天垂直切片通关 · 《第六日退房》", summary, true);
        }

        public void ApplyPhaseVisualsAndActors()
        {
            if (!IsNight)
            {
                RenderSettings.ambientLight = new Color(0.50f, 0.46f, 0.41f);
                RenderSettings.fog = true;
                RenderSettings.fogColor = new Color(0.24f, 0.22f, 0.20f);
                RenderSettings.fogDensity = 0.012f;
            }
            else
            {
                RenderSettings.ambientLight = new Color(0.08f, 0.10f, 0.16f);
                RenderSettings.fog = true;
                RenderSettings.fogColor = new Color(0.03f, 0.04f, 0.07f);
                RenderSettings.fogDensity = 0.045f;
            }

            foreach (var l in DayWarmLights)
                if (l != null) l.enabled = !IsNight;

            foreach (var l in CorridorMainLights)
                if (l != null) l.enabled = !IsNight || !CorridorLightsOut;

            foreach (var l in NightEmergencyLights)
                if (l != null) l.enabled = IsNight;

            foreach (var prop in DaytimeOnlyProps)
                if (prop != null) prop.SetActive(!IsNight);

            foreach (var enemy in NightEnemies)
            {
                if (enemy == null) continue;
                // Day 1 vertical slice: Night 1 features the Armed Inspector patrolling the ring corridor!
                bool active = IsNight && enemy.Role == EnemyRole.Inspector;
                enemy.gameObject.SetActive(active);
                if (active)
                {
                    enemy.ResetToSpawn();
                }
            }

            ProceduralAudio.Instance?.SetNightAmbience(IsNight);
        }

        public void TriggerEscapeVictory(string routeName)
        {
            ShowToast("第一天白天正门由陈管家严密把守！请先完成白班工作并在今晚查明真相。", 3.8f);
        }

        public void TriggerEnding(string title, string desc, bool victory)
        {
            IsEnded = true;
            IsVictory = victory;
            EndingTitle = title;
            EndingDescription = desc;
            SetAimWarning(false, 0f);
            SetHoldProgress(false, 0f);
            if (Player != null) Player.LockCursor(false);
        }

        public void OnPlayerCaughtOrDied(string reason)
        {
            SetAimWarning(false, 0f);
            SetHoldProgress(false, 0f);
            ShowToast(reason, 99f);
            if (Player != null) Player.LockCursor(false);
        }

        public void RestartFromCheckpoint()
        {
            if (Player == null) return;
            Player.ResetVitals();
            if (DormSpawnPoint != null)
                Player.TeleportTo(DormSpawnPoint.position, DormSpawnPoint.rotation);
            ApplyPhaseVisualsAndActors();
            Player.LockCursor(true);
            ShowToast("已回到员工宿舍检查点（保留白天的准备和进度）。", 3.5f);
        }
    }
}
