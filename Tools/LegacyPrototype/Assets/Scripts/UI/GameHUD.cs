using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CheckoutDay6
{
    /// <summary>
    /// Clean, zero-overlap Chinese HUD with 3D-projected objective waypoint beacon,
    /// hold-to-pry tension bar, sequential Day 1 -> Night 1 checklist, compass, and vitals.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        private Font _font;
        private Text _phaseText;
        private Text _nextStepText;
        private Text _objectiveText;
        private Text _compassText;
        private Text _vitalsText;
        private Text _inventoryText;
        private Text _promptText;
        private Text _secondaryPromptText;
        private Text _toastText;
        private Image _toastBg;
        private Image _damageOverlay;
        private Image _aimOverlay;
        private Text _aimText;
        private Image _noiseFill;

        // 3D floating screen-space objective marker
        private RectTransform _waypointRect;
        private Text _waypointText;

        // Hold-[E] progress bar (Archive Cabinet prying)
        private GameObject _holdBarRoot;
        private Image _holdBarFill;
        private Text _holdBarText;

        private GameObject _notePanel;
        private Text _noteTitleText;
        private Text _noteBodyText;

        private GameObject _endPanel;
        private Text _endTitleText;
        private Text _endBodyText;

        private FirstPersonController _player;
        private PlayerInteractor _interactor;

        private void Start()
        {
            _player = FindAnyObjectByType<FirstPersonController>();
            _interactor = FindAnyObjectByType<PlayerInteractor>();
            LoadFont();
            BuildCanvasUI();
        }

        private void LoadFont()
        {
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Segoe UI", "Arial" }, 20);
            }
            catch
            {
                _font = null;
            }
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void BuildCanvasUI()
        {
            var canvasGo = new GameObject("HotelHUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Damage flash vignette
            _damageOverlay = CreateFullPanel(canvasGo.transform, "DamageFlash", new Color(0.75f, 0.05f, 0.05f, 0f));

            // 3D Objective Waypoint Marker (placed behind modals)
            var wpBg = CreateAnchoredBox(canvasGo.transform, "WaypointMarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(310f, 40f), new Color(0.08f, 0.07f, 0.04f, 0.78f));
            _waypointRect = wpBg.rectTransform;
            _waypointText = CreateInsetText(wpBg.transform, "WaypointText", "", 17, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.42f), 8f, 2f, 8f, 2f);
            _waypointRect.gameObject.SetActive(false);

            // Aim warning banner
            _aimOverlay = CreateAnchoredBox(canvasGo.transform, "AimWarn", new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 62f), new Color(0.72f, 0.06f, 0.06f, 0.88f));
            _aimText = CreateInsetText(_aimOverlay.transform, "AimText", "", 24, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.86f), 12f, 6f, 12f, 6f);
            _aimOverlay.gameObject.SetActive(false);

            // TOP-LEFT: Phase + Current Guided Goal + Sequential Checklist (offset down for FPS overlays)
            var topLeft = CreateAnchoredBox(
                canvasGo.transform, "TopLeftPanel",
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -68f), new Vector2(540f, 250f),
                new Color(0.05f, 0.06f, 0.09f, 0.80f)
            );
            var headerBg = CreateInsetPanel(topLeft.transform, "HeaderBg", new Color(0.12f, 0.14f, 0.20f, 0.92f), 0f, 0f, 0f, 204f);
            _phaseText = CreateInsetText(headerBg.transform, "PhaseText", "", 21, TextAnchor.MiddleLeft, new Color(0.98f, 0.85f, 0.54f), 16f, 4f, 16f, 4f);

            var nextBg = CreateInsetPanel(topLeft.transform, "NextStepBg", new Color(0.20f, 0.15f, 0.07f, 0.78f), 12f, 54f, 12f, 146f);
            _nextStepText = CreateInsetText(nextBg.transform, "NextStepText", "", 18, TextAnchor.MiddleLeft, new Color(1f, 0.91f, 0.56f), 12f, 4f, 12f, 4f);

            _objectiveText = CreateInsetText(topLeft.transform, "ObjectiveText", "", 16, TextAnchor.UpperLeft, new Color(0.86f, 0.89f, 0.94f), 16f, 114f, 16f, 10f);

            // TOP-RIGHT: Orientation Compass & Floor Legend
            var topRight = CreateAnchoredBox(
                canvasGo.transform, "TopRightCompass",
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -24f), new Vector2(360f, 164f),
                new Color(0.05f, 0.06f, 0.09f, 0.76f)
            );
            _compassText = CreateInsetText(topRight.transform, "CompassText", "", 15, TextAnchor.UpperLeft, new Color(0.84f, 0.88f, 0.92f), 14f, 12f, 14f, 12f);

            // BOTTOM-LEFT: Vitals + Inventory + Noise Bar
            var botLeft = CreateAnchoredBox(
                canvasGo.transform, "BotLeftPanel",
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(24f, 24f), new Vector2(540f, 122f),
                new Color(0.05f, 0.06f, 0.09f, 0.80f)
            );
            _vitalsText = CreateInsetText(botLeft.transform, "VitalsText", "", 18, TextAnchor.MiddleLeft, Color.white, 16f, 10f, 16f, 76f);
            _inventoryText = CreateInsetText(botLeft.transform, "InvText", "", 17, TextAnchor.MiddleLeft, new Color(0.72f, 0.88f, 1f), 16f, 48f, 16f, 38f);

            var noiseLabel = CreateInsetText(botLeft.transform, "NoiseLbl", "噪音", 14, TextAnchor.MiddleLeft, new Color(0.75f, 0.78f, 0.82f), 16f, 90f, 480f, 10f);
            noiseLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            var noiseBg = CreateInsetPanel(botLeft.transform, "NoiseBg", new Color(0.20f, 0.22f, 0.27f, 0.95f), 58f, 94f, 16f, 14f);
            var noiseFillGo = new GameObject("NoiseFill");
            noiseFillGo.transform.SetParent(noiseBg.transform, false);
            _noiseFill = noiseFillGo.AddComponent<Image>();
            _noiseFill.color = new Color(0.35f, 0.85f, 0.55f, 0.95f);
            _noiseFill.rectTransform.anchorMin = Vector2.zero;
            _noiseFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _noiseFill.rectTransform.offsetMin = Vector2.zero;
            _noiseFill.rectTransform.offsetMax = Vector2.zero;

            // CENTER CROSSHAIR & INTERACT PROMPTS
            CreateAnchoredBox(canvasGo.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.92f));

            var promptBox = CreateAnchoredBox(canvasGo.transform, "PromptBox", new Vector2(0.5f, 0.39f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 84f), new Color(0f, 0f, 0f, 0f));
            _promptText = CreateInsetText(promptBox.transform, "PrimaryPrompt", "", 22, TextAnchor.MiddleCenter, Color.white, 8f, 0f, 8f, 42f);
            _secondaryPromptText = CreateInsetText(promptBox.transform, "SecondaryPrompt", "", 19, TextAnchor.MiddleCenter, new Color(1f, 0.84f, 0.42f), 8f, 44f, 8f, 0f);

            // HOLD-TO-PRY TENSION PROGRESS BAR
            var holdBg = CreateAnchoredBox(canvasGo.transform, "HoldBarRoot", new Vector2(0.5f, 0.30f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 54f), new Color(0.08f, 0.08f, 0.12f, 0.88f));
            _holdBarRoot = holdBg.gameObject;
            _holdBarText = CreateInsetText(holdBg.transform, "HoldText", "", 16, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.45f), 10f, 4f, 10f, 26f);
            var barTrack = CreateInsetPanel(holdBg.transform, "HoldTrack", new Color(0.22f, 0.24f, 0.28f, 1f), 16f, 34f, 16f, 8f);
            var barFillGo = new GameObject("HoldFill");
            barFillGo.transform.SetParent(barTrack.transform, false);
            _holdBarFill = barFillGo.AddComponent<Image>();
            _holdBarFill.color = new Color(0.95f, 0.62f, 0.18f, 1f);
            _holdBarFill.rectTransform.anchorMin = Vector2.zero;
            _holdBarFill.rectTransform.anchorMax = new Vector2(0f, 1f);
            _holdBarFill.rectTransform.offsetMin = Vector2.zero;
            _holdBarFill.rectTransform.offsetMax = Vector2.zero;
            _holdBarRoot.SetActive(false);

            // TOP-CENTER TOAST
            _toastBg = CreateAnchoredBox(canvasGo.transform, "ToastBg", new Vector2(0.5f, 0.90f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(820f, 76f), new Color(0.07f, 0.08f, 0.12f, 0.90f));
            _toastText = CreateInsetText(_toastBg.transform, "ToastText", "", 19, TextAnchor.MiddleCenter, new Color(0.96f, 0.94f, 0.88f), 18f, 8f, 18f, 8f);

            // NOTE READER MODAL
            var noteImg = CreateAnchoredBox(canvasGo.transform, "NotePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 560f), new Color(0.10f, 0.09f, 0.08f, 0.96f));
            _notePanel = noteImg.gameObject;
            var noteHeader = CreateInsetPanel(_notePanel.transform, "NoteHeader", new Color(0.16f, 0.14f, 0.12f, 1f), 0f, 0f, 0f, 486f);
            _noteTitleText = CreateInsetText(noteHeader.transform, "NoteTitle", "", 26, TextAnchor.MiddleCenter, new Color(0.98f, 0.86f, 0.58f), 24f, 8f, 24f, 8f);
            _noteBodyText = CreateInsetText(_notePanel.transform, "NoteBody", "", 20, TextAnchor.UpperLeft, new Color(0.92f, 0.90f, 0.84f), 42f, 94f, 42f, 64f);
            CreateInsetText(_notePanel.transform, "NoteFooter", "按 [E] 或 [ESC] 关闭并继续", 17, TextAnchor.MiddleCenter, new Color(0.70f, 0.73f, 0.78f), 24f, 504f, 24f, 14f);
            _notePanel.SetActive(false);

            // ENDING MODAL
            var endImg = CreateAnchoredBox(canvasGo.transform, "EndPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 520f), new Color(0.04f, 0.05f, 0.08f, 0.96f));
            _endPanel = endImg.gameObject;
            _endTitleText = CreateInsetText(_endPanel.transform, "EndTitle", "", 32, TextAnchor.MiddleCenter, new Color(0.98f, 0.82f, 0.48f), 32f, 28f, 32f, 410f);
            _endBodyText = CreateInsetText(_endPanel.transform, "EndBody", "", 20, TextAnchor.MiddleCenter, new Color(0.92f, 0.93f, 0.95f), 48f, 118f, 48f, 36f);
            _endPanel.SetActive(false);
        }

        private Image CreateFullPanel(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return img;
        }

        private Image CreateAnchoredBox(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return img;
        }

        private Image CreateInsetPanel(Transform parent, string name, Color color, float left, float top, float right, float bottom)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return img;
        }

        private Text CreateInsetText(Transform parent, string name, string content, int size, TextAnchor align, Color color, float left, float top, float right, float bottom)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.lineSpacing = 1.18f;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return t;
        }

        private string GetFacingCardinal()
        {
            if (_player == null) return "北";
            float yaw = Mathf.Repeat(_player.transform.eulerAngles.y, 360f);
            if (yaw >= 315f || yaw < 45f) return "北 (002/005/008 客房区)";
            if (yaw >= 45f && yaw < 135f) return "东 (工具间)";
            if (yaw >= 135f && yaw < 225f) return "南 (员工宿舍 / 门厅前台)";
            return "西 (配电室)";
        }

        private static string Mark(Day1Step current, Day1Step target)
        {
            if (current > target) return "[✓]";
            if (current == target) return "[▶]";
            return "[ ]";
        }

        private void UpdateWaypointMarker(GameManager gm)
        {
            Transform target = gm.GetCurrentWaypointTarget();
            Camera cam = _player != null ? _player.PlayerCamera : null;
            if (target == null || cam == null || gm.IsReadingNote || gm.IsEnded || _player.IsDead || _player.IsHiding)
            {
                _waypointRect.gameObject.SetActive(false);
                return;
            }

            _waypointRect.gameObject.SetActive(true);
            Vector3 worldPos = target.position + Vector3.up * 1.65f;
            float dist = Vector3.Distance(_player.transform.position, target.position);
            Vector3 vp = cam.WorldToViewportPoint(worldPos);

            bool behind = vp.z < 0f;
            if (behind)
            {
                vp.x = 1f - vp.x;
                vp.y = 0.08f;
            }

            string arrow = "";
            if (behind || vp.x < 0.06f) arrow = "◄ ";
            else if (vp.x > 0.94f) arrow = "► ";

            float cx = Mathf.Clamp(vp.x, 0.10f, 0.90f);
            float cy = Mathf.Clamp(vp.y, 0.14f, 0.84f);

            // Map viewport (0..1) to reference canvas space (-960..960, -540..540)
            _waypointRect.anchoredPosition = new Vector2((cx - 0.5f) * 1920f, (cy - 0.5f) * 1080f);
            _waypointText.text = $"{arrow}◆ {gm.GetCurrentWaypointLabel()} ({Mathf.RoundToInt(dist)}m)";
        }

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || _player == null) return;

            UpdateWaypointMarker(gm);

            // Phase header
            string phaseTag = gm.IsNight
                ? "第 1 夜 · 22:00 宵禁潜行"
                : (gm.CurrentDay == 1 ? "第 1 天 · 白班值班" : "第 2 天 · 清晨清点");
            string suspTag = gm.SuspicionLevel == 0 ? "低" : (gm.SuspicionLevel == 1 ? "中" : "高");
            _phaseText.text = $"《第六日退房》 {phaseTag}  |  怀疑度：{suspTag}";
            _phaseText.color = gm.IsNight ? new Color(0.60f, 0.82f, 1f) : new Color(0.98f, 0.85f, 0.54f);

            // Current step highlight
            _nextStepText.text = $"▶ 当前目标：{gm.GetCurrentWaypointLabel()}";

            // Clean sequential checklist
            var sb = new StringBuilder();
            if (!gm.IsNight && gm.CurrentDay == 1)
            {
                sb.AppendLine($"{Mark(gm.CurrentStep, Day1Step.WakeUp_ReportToButler)} 1. 去门厅前台向【陈管家】报到");
                sb.AppendLine($"{Mark(gm.CurrentStep, Day1Step.Day_DeliverToMsLin)} 2. 给北侧 002 房【林女士】送餐");
                sb.AppendLine($"{Mark(gm.CurrentStep, Day1Step.Day_AuditToolRoom)} 3. 东侧【工具间】清点（按 Q 偷藏螺丝刀：{(gm.StashedToolForNight ? "已藏✓" : "未藏")}）");
                sb.Append($"{Mark(gm.CurrentStep, Day1Step.Day_ReturnToDormForNight)} 4. 回西南角【员工宿舍】上床等待入夜");
            }
            else if (gm.IsNight)
            {
                sb.AppendLine($"{Mark(gm.CurrentStep, Day1Step.Night_GetScrewdriver)} 1. 取得【维修螺丝刀】（{(gm.StashedToolForNight ? "维护通道暗格" : "工具间硬偷")}）");
                sb.AppendLine($"{Mark(gm.CurrentStep, Day1Step.Night_PryArchiveCabinet)} 2. 门厅【档案柜】长按 E 撬锁查真相（可去配电室断电引怪）");
                sb.Append($"{Mark(gm.CurrentStep, Day1Step.Night_ReturnToDormSurvive)} 3. 甩掉持枪检查员，安全溜回【员工宿舍】熬过今夜");
            }
            else
            {
                sb.AppendLine("[✓] 已熬过第一夜并拿到 008 房失踪真相档案！");
                sb.Append($"{Mark(gm.CurrentStep, Day1Step.Day2_ButlerInspection)} 前往门厅前台，应付【陈管家】的第二天清晨清点");
            }
            _objectiveText.text = sb.ToString();

            // Compass
            var cs = new StringBuilder();
            cs.AppendLine($"朝向：{GetFacingCardinal()}");
            cs.AppendLine("── 酒店一楼布局 ──");
            cs.AppendLine("北：002林女士 / 005周先生 / 008红酒污渍");
            cs.AppendLine("南：员工宿舍(西) / 门厅前台与档案柜(中)");
            cs.AppendLine("西：配电室(断电引怪)  东：工具间(藏螺丝刀)");
            cs.Append("操作：E交互 Q做手脚 C蹲伏 F手电 H回血 Esc光标");
            _compassText.text = cs.ToString();

            // Vitals & Inventory
            string posture = _player.IsHiding ? "躲藏" : (_player.IsCrouching ? "蹲伏" : (_player.IsSprinting ? "冲刺" : "步行"));
            string flash = _player.IsFlashlightOn ? "开" : "关";
            _vitalsText.text = $"HP {Mathf.CeilToInt(_player.Health)}/{Mathf.CeilToInt(_player.MaxHealth)}  |  医疗包[H]: {_player.Medkits}  |  姿态: {posture}  |  手电[F]: {flash}";

            var inv = new StringBuilder("物品：");
            bool any = false;
            if (gm.HasScrewdriver) { inv.Append("[维修螺丝刀] "); any = true; }
            if (gm.HasArchiveFile) { inv.Append("[008失踪真相档案] "); any = true; }
            if (!any) inv.Append("无");
            _inventoryText.text = inv.ToString();

            // Noise bar
            float noise = SoundEmitter.GetCurrentNoiseGauge();
            _noiseFill.rectTransform.anchorMax = new Vector2(noise, 1f);
            _noiseFill.color = Color.Lerp(new Color(0.35f, 0.85f, 0.55f), new Color(0.95f, 0.25f, 0.2f), noise);

            // Prompts
            if (_interactor != null && !gm.IsReadingNote && !gm.IsEnded && !_player.IsDead)
            {
                _promptText.text = _interactor.PrimaryPrompt;
                _secondaryPromptText.text = _interactor.SecondaryPrompt;
            }
            else
            {
                _promptText.text = "";
                _secondaryPromptText.text = "";
            }

            // Hold-to-pry bar
            _holdBarRoot.SetActive(gm.HoldProgressActive && !gm.IsReadingNote && !gm.IsEnded);
            if (gm.HoldProgressActive)
            {
                _holdBarText.text = $"{gm.HoldProgressLabel} ({Mathf.RoundToInt(gm.HoldProgress01 * 100f)}%)";
                _holdBarFill.rectTransform.anchorMax = new Vector2(gm.HoldProgress01, 1f);
            }

            // Toast
            bool showToast = gm.ToastTimer > 0f && !string.IsNullOrEmpty(gm.CurrentToast);
            _toastBg.gameObject.SetActive(showToast);
            if (showToast) _toastText.text = gm.CurrentToast;

            // Damage flash
            _damageOverlay.color = new Color(0.75f, 0.05f, 0.05f, _player.LastDamageFlash * 0.45f);

            // Aim warning
            _aimOverlay.gameObject.SetActive(gm.AimWarningActive && !gm.IsEnded && !_player.IsDead);
            if (gm.AimWarningActive)
            {
                _aimOverlay.color = new Color(0.75f, 0.05f, 0.05f, 0.5f + 0.35f * gm.AimWarningProgress);
                _aimText.text = $"! 检查员正在举枪瞄准 ({Mathf.RoundToInt(gm.AimWarningProgress * 100f)}%) —— 快闪进拐角掩体 !";
            }

            // Note reader
            _notePanel.SetActive(gm.IsReadingNote);
            if (gm.IsReadingNote)
            {
                _noteTitleText.text = gm.ActiveNoteTitle;
                _noteBodyText.text = gm.ActiveNoteBody;
            }

            // Ending overlay
            _endPanel.SetActive(gm.IsEnded);
            if (gm.IsEnded)
            {
                _endTitleText.text = gm.EndingTitle;
                _endBodyText.text = gm.EndingDescription;
            }
        }
    }
}
