using UnityEngine;

namespace CheckoutDay6
{
    public enum HotelTaskType
    {
        ButlerNPC,
        DormBedAdvance,
        ToolRoomAudit,
        StashedToolPickup,
        BreakerBox,
        ArchiveCabinet,
        Guest002_MsLin,
        Guest005_MrZhou,
        Room008_RedWineStain,
        MedkitPickup
    }

    /// <summary>
    /// Strict, step-aware Day 1 -> Night 1 -> Day 2 Morning interactable tasks,
    /// including hold-[E] 3-second Archive Cabinet prying with live acoustic tension.
    /// </summary>
    public class DayTaskInteractable : MonoBehaviour, IInteractable
    {
        public HotelTaskType TaskType;
        public float PryDuration = 3.0f;

        private float _pryProgress;
        private float _nextPryClankTime;
        private bool _isHoldingHere;

        private void Update()
        {
            if (TaskType != HotelTaskType.ArchiveCabinet) return;

            var gm = GameManager.Instance;
            if (gm == null || !gm.IsNight || gm.HasArchiveFile || !gm.HasScrewdriver || gm.IsReadingNote || gm.IsEnded)
            {
                if (_isHoldingHere)
                {
                    _isHoldingHere = false;
                    gm?.SetHoldProgress(false, 0f);
                }
                return;
            }

            var interactor = gm.Player != null ? gm.Player.GetComponent<PlayerInteractor>() : null;
            bool aimingHere = interactor != null && ReferenceEquals(interactor.CurrentTarget, this);

            if (aimingHere && GameInput.GetInteractHeld() && !gm.Player.IsHiding && !gm.Player.IsDead)
            {
                _isHoldingHere = true;
                _pryProgress += Time.deltaTime;
                gm.SetHoldProgress(true, _pryProgress / PryDuration, "正在用螺丝刀强撬档案柜（金属声可能引来检查员！）");

                if (Time.time >= _nextPryClankTime)
                {
                    _nextPryClankTime = Time.time + 0.85f;
                    ProceduralAudio.Instance?.PlayLocker(transform.position);
                    SoundEmitter.Emit(transform.position, 13.5f, SoundCategory.PlayerDoorOrProp, gm.Player.gameObject);
                }

                if (_pryProgress >= PryDuration)
                {
                    _isHoldingHere = false;
                    gm.SetHoldProgress(false, 0f);
                    gm.OnArchiveCabinetOpened();
                }
            }
            else if (_isHoldingHere)
            {
                _isHoldingHere = false;
                // Keep partial progress decay slowly so ducking into cover and returning feels fair!
                gm.SetHoldProgress(false, 0f);
            }
            else if (_pryProgress > 0f)
            {
                _pryProgress = Mathf.Max(0f, _pryProgress - Time.deltaTime * 0.25f);
            }
        }

        public string GetPromptText(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm == null) return "";

            switch (TaskType)
            {
                case HotelTaskType.ButlerNPC:
                    if (gm.CurrentStep == Day1Step.WakeUp_ReportToButler)
                        return "[E] 向陈管家报到，领取第一天白班工作";
                    if (gm.CurrentStep == Day1Step.Day2_ButlerInspection)
                        return "[E] 接受陈管家的第二天清晨清点与盘问";
                    return "[E] 与陈管家交谈";

                case HotelTaskType.DormBedAdvance:
                    if (!gm.IsNight)
                    {
                        if (gm.CurrentStep == Day1Step.Day_ReturnToDormForNight)
                            return "[E] 上床休息，等待 22:00 宵禁开始夜间调查";
                        return "[E] 宿舍床铺（请先按左上角指引完成白班任务）";
                    }
                    return gm.HasArchiveFile
                        ? "[E] 锁好宿舍门熬过今夜 → 进入第二天清晨！"
                        : "[E] 宿舍床铺（尚未查到档案真相，先去门厅撬档案柜！）";

                case HotelTaskType.Guest002_MsLin:
                    if (gm.IsNight) return "002 房（房门虚掩，林女士不在床边……）";
                    if (gm.CurrentStep == Day1Step.Day_DeliverToMsLin)
                        return "[E] 给 002 房林女士送餐";
                    return "[E] 与林女士交谈";

                case HotelTaskType.ToolRoomAudit:
                    if (!gm.IsNight)
                    {
                        if (!gm.TalkedToButler) return "工具架（请先去门厅找陈管家报到）";
                        if (gm.AuditedToolRoom) return "工具架（白班清点已完成）";
                        return "[E] 正常清点工具并归位";
                    }
                    if (gm.HasScrewdriver) return "工具架（你已拿到维修螺丝刀）";
                    return "[E] 冒险从工具架硬偷【维修螺丝刀】（噪音大、明天必露馅！）";

                case HotelTaskType.StashedToolPickup:
                    if (!gm.StashedToolForNight || gm.HasScrewdriver) return "";
                    if (!gm.IsNight)
                        return "[E] 藏好的螺丝刀（等今晚熄灯后再来取，白天拿身上会暴露）";
                    return "[E] 取出白天藏在维护通道口的【维修螺丝刀】";

                case HotelTaskType.BreakerBox:
                    if (!gm.IsNight)
                    {
                        if (!gm.TalkedToButler) return "配电箱（先找陈管家报到）";
                        return gm.SabotagedBreaker
                            ? "配电箱（已暗中松动东廊断路器，今晚可拉闸引怪）"
                            : "[E] 检查配电箱（可选：按 [Q] 做手脚留给今晚断电引怪）";
                    }
                    if (gm.CorridorLightsOut) return "配电箱（走廊照明已切断）";
                    return gm.SabotagedBreaker
                        ? "[E] 触发手脚：切断走廊照明并把检查员引来配电室！"
                        : "[E] 强行拉下主闸断电（引来检查员！）";

                case HotelTaskType.ArchiveCabinet:
                    if (gm.HasArchiveFile) return "门厅加密档案柜（已被撬开）";
                    if (!gm.IsNight) return "[E] 门厅加密档案柜（白天管家就在旁边盯着，绝不能乱动！）";
                    if (!gm.HasScrewdriver) return "[E] 门厅加密档案柜（锁死了，需要先拿到【维修螺丝刀】）";
                    return "[长按 E 3秒] 用螺丝刀撬开档案柜（会发出金属声！）";

                case HotelTaskType.Guest005_MrZhou:
                    return "[E] 敲门查看 005 房（周先生）";

                case HotelTaskType.Room008_RedWineStain:
                    return "[E] 查看 008 房门外的暗红污渍";

                case HotelTaskType.MedkitPickup:
                    return "[E] 拾取【急救医疗包】";
            }
            return "";
        }

        public string GetSecondaryPromptText(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm == null) return "";

            if (TaskType == HotelTaskType.ToolRoomAudit && !gm.IsNight && gm.TalkedToButler && !gm.StashedToolForNight && !gm.HasScrewdriver)
                return "[Q] 趁无人注意，把螺丝刀偷藏进北侧维护通道口！（推荐）";

            if (TaskType == HotelTaskType.BreakerBox && !gm.IsNight && gm.TalkedToButler && !gm.SabotagedBreaker)
                return "[Q] 偷偷松动东廊断路器（今晚可一键断电引开检查员）";

            return "";
        }

        public void Interact(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            switch (TaskType)
            {
                case HotelTaskType.ButlerNPC:
                    if (gm.CurrentStep == Day1Step.WakeUp_ReportToButler)
                        gm.OnButlerDay1Briefing();
                    else if (gm.CurrentStep == Day1Step.Day2_ButlerInspection)
                        gm.OnDay2ButlerInspection();
                    else
                        gm.ShowToast($"陈管家微笑着提醒你：“别偷懒，先按安排去做：{gm.GetCurrentWaypointLabel()}。”", 3.2f);
                    break;

                case HotelTaskType.DormBedAdvance:
                    gm.TryAdvancePhaseFromDormBed();
                    break;

                case HotelTaskType.Guest002_MsLin:
                    if (gm.IsNight)
                    {
                        gm.ShowToast("002 房空荡荡的，林女士不知去了哪里……", 2.6f);
                    }
                    else if (gm.CurrentStep == Day1Step.Day_DeliverToMsLin)
                    {
                        gm.OnMsLinDay1Delivery();
                    }
                    else
                    {
                        gm.ShowToast("林女士小声催促：“快去东侧【工具间】吧，记住按 [Q] 把螺丝刀藏进维护通道口！”", 3.2f);
                    }
                    break;

                case HotelTaskType.ToolRoomAudit:
                    if (!gm.IsNight)
                    {
                        if (!gm.TalkedToButler)
                            gm.ShowToast("还没找门厅【陈管家】报到呢！", 2.5f);
                        else if (!gm.AuditedToolRoom)
                            gm.OnToolRoomAuditComplete();
                        else
                            gm.ShowToast("清点已经完成了。按 [Q] 可偷偷藏一把螺丝刀，或直接回宿舍等待入夜！", 3.0f);
                    }
                    else
                    {
                        gm.TryStealToolAtNight(transform.position, player.gameObject);
                    }
                    break;

                case HotelTaskType.StashedToolPickup:
                    gm.TryPickupStashedTool();
                    break;

                case HotelTaskType.BreakerBox:
                    if (!gm.IsNight)
                    {
                        if (!gm.TalkedToButler)
                            gm.ShowToast("请先去门厅找【陈管家】报到。", 2.5f);
                        else
                            gm.ShowToast("配电箱运转正常。（按 [Q] 可偷偷松动线路，留给今晚断电引开检查员！）", 3.2f);
                    }
                    else if (!gm.CorridorLightsOut)
                    {
                        gm.TriggerNightBlackout(transform.position);
                    }
                    break;

                case HotelTaskType.ArchiveCabinet:
                    if (gm.HasArchiveFile)
                        gm.ShowToast("档案已经拿到了，快回西南角【员工宿舍】锁门熬过今夜！", 3.0f);
                    else if (!gm.IsNight)
                        gm.ShowToast("白天陈管家就在前台盯着，绝对不能这时候撬档案柜！等今晚熄灯后再来。", 3.5f);
                    else if (!gm.HasScrewdriver)
                        gm.ShowToast("铁柜锁得很死！先去拿【维修螺丝刀】再来长按 [E] 撬开。", 3.2f);
                    break;

                case HotelTaskType.Guest005_MrZhou:
                    ProceduralAudio.Instance?.PlayDoor(transform.position);
                    gm.ShowToast("005 房门后传来暴躁低吼：“滚开！我没病，绝不喝你们的蓝药水！”（支线线索）", 3.5f);
                    break;

                case HotelTaskType.Room008_RedWineStain:
                    ProceduralAudio.Instance?.PlayPaper();
                    gm.ShowToast("暗红污渍散发着铁锈味……管家登记表上却硬写成“红酒污渍”，门内隐约有抓挠声。", 3.8f);
                    break;

                case HotelTaskType.MedkitPickup:
                    player.Medkits++;
                    ProceduralAudio.Instance?.PlayChime();
                    gm.ShowToast($"拾取急救医疗包（当前持有：{player.Medkits}，按 [H] 使用）", 2.5f);
                    gameObject.SetActive(false);
                    break;
            }
        }

        public void SecondaryInteract(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            if (TaskType == HotelTaskType.ToolRoomAudit)
            {
                gm.TryStashToolInDaytime();
            }
            else if (TaskType == HotelTaskType.BreakerBox && !gm.IsNight && gm.TalkedToButler && !gm.SabotagedBreaker)
            {
                gm.SabotagedBreaker = true;
                ProceduralAudio.Instance?.PlayBreaker(transform.position);
                gm.ShowToast("已偷偷松动东廊断路器！今晚来配电室按 [E] 即可全走廊断电并把检查员引开！", 3.8f);
            }
        }
    }
}
