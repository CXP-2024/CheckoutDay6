using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CheckoutDay6
{
    /// <summary>
    /// The whole interface, in one hand: brush-written headings and menu lines, hairline
    /// serif for what the building prints, a pen for what the player writes down, a
    /// typewriter for clocks and keys. Its pictures are the painted pieces in
    /// Assets/Art/UI/CodexPack — the title lettering, a torn sheet of the house notepaper,
    /// the red checkout stamp, one stroke of a dry red brush, a brass key, a roll of bandage.
    /// Nothing sits in a box. In play it is a dot, one prompt, subtitles and a timecode;
    /// being seen is told by the lens closing in. Everything the player needs to look up is
    /// on a slip of notepaper they carry (Tab). The title is filmed in the corridor
    /// (TitleStage); pause, death and the end of the night are laid over the live scene.
    /// Everything is built in code; the builder only hands over fonts, textures and volumes.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        public FirstPersonController Player;
        public PlayerInteractor Interactor;

        [Header("Type")]
        public Font Brush;
        public Font Hand;
        public Font SerifRegular;
        public Font SerifLight;
        public Font Typewriter;

        [Header("Painted art")]
        public Texture2D Logo;
        public Texture2D Paper;
        public Texture2D Stamp;
        public Texture2D Slash;
        public Texture2D KeyIcon;
        public Texture2D Bandage;
        public Texture2D Seal;

        [Header("Masks")]
        public Texture2D Fog;
        public Shader InkShader;

        [Header("Lens")]
        // The scene's own grade; the film grain in it is turned from the settings page.
        public Volume LookVolume;
        public Volume DangerVolume;
        public Volume BlurVolume;

        // ---- for the self-test's screenshots; never set in play ----
        [NonSerialized] public float DebugDanger = -1f;
        [NonSerialized] public bool DebugShowAll;
        [NonSerialized] public bool DebugTab;
        public void DebugSelect(int item) => Select(CurrentMenu(), item);
        public void DebugSettings(bool open) => SetSettings(open);

        private static readonly Color Bone = new Color(0.87f, 0.8f, 0.69f);
        private static readonly Color Ash = new Color(0.56f, 0.53f, 0.47f);
        private static readonly Color Red = new Color(0.6f, 0.12f, 0.08f);
        private static readonly Color DryRed = new Color(0.76f, 0.27f, 0.2f);
        /// <summary>Fountain-pen ink on the notepaper.</summary>
        private static readonly Color Pen = new Color(0.08f, 0.08f, 0.17f, 0.94f);
        /// <summary>What the notepaper has printed on it.</summary>
        private static readonly Color Printed = new Color(0.5f, 0.1f, 0.08f, 0.82f);
        private static readonly int UiTime = Shader.PropertyToID("_CkUiTime");

        private Font _fallback;
        private Material _inkBreath;
        private RectTransform _root;

        // play
        private CanvasGroup _playGroup, _objGroup, _cornerGroup;
        private Image _dot, _objSlash, _kitIcon, _keyIcon;
        private Hint _prompt, _noteHint, _tabHint;
        private Text _subtitle, _speaker, _objective, _clock, _kit;
        private Image _damage, _damageLeft, _damageRight, _hideDark, _readDark;
        private Slip _slip, _pauseSlip;
        private bool _hideInCrate;
        private float _objectiveAlpha, _hideAmount, _noteHintAlpha, _danger, _beat, _beatNow, _read, _tab, _objSeenAt = -100f;
        private string _objectiveShown = "";

        // full-screen layers
        private Image _fade, _fog;
        private float _fadeNow, _fogNow;
        private CanvasGroup _titleGroup, _titleFront, _chapterGroup, _pauseGroup, _deathGroup, _endGroup;
        private RectTransform _logo, _sheet;
        private Image _keyOnSheet;
        private Text _chapA, _chapB, _chapC, _pauseWhere, _pauseClock;
        private Image _chapSeal, _chapSlash;
        private Text _deathWhen, _deathClock, _deathHead, _deathWhy, _endHead;
        private Text[] _endLines;
        private Shadow _deathGhost;
        private Image _stamp;
        private bool _stampLanded;
        private Menu _titleMenu, _pauseMenu, _settingsMenu;
        private bool _settings;
        private float _modalSince, _titleAge;

        private DepthOfField _dof;
        private LensDistortion _lens;
        private FilmGrain _film;
        private bool _wasPaused;

        private void Awake()
        {
            _fallback = LoadFallbackFont();
            if (Brush == null) Brush = _fallback;
            if (Hand == null) Hand = _fallback;
            if (SerifRegular == null) SerifRegular = _fallback;
            if (SerifLight == null) SerifLight = _fallback;
            if (Typewriter == null) Typewriter = _fallback;
            Build();
        }

        private static Font LoadFallbackFont()
        {
            // Only reached if the builder could not find the bundled fonts.
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "STKaiti", "SimSun", "Songti SC", "Arial" }, 24);
                if (f != null) return f;
            }
            catch { /* fall through to the built-in font */ }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ------------------------------------------------------------------ construction

        private void Build()
        {
            var canvasGo = new GameObject("HUD");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            _root = canvasGo.GetComponent<RectTransform>();

            // Ink that is never quite still: brush headings breathe a little.
            if (InkShader != null)
            {
                _inkBreath = new Material(InkShader);
                _inkBreath.SetFloat("_Wear", 0f);
                _inkBreath.SetFloat("_Breath", 0.07f);
            }

            // Screen-edge effects sit under everything else.
            _damage = MakeImage(_root, "Damage", MakeVignette(new Color(0.5f, 0.02f, 0.015f)), Color.white);
            Stretch(_damage.rectTransform);
            // Which side the hurt came from: a red wash down that edge of the screen.
            var sideSprite = MakeSideWash(new Color(0.55f, 0.02f, 0.015f));
            _damageLeft = MakeImage(_root, "DamageLeft", sideSprite, Color.white);
            Anchor(_damageLeft.rectTransform, new Vector2(0f, 0f), new Vector2(0.42f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            _damageRight = MakeImage(_root, "DamageRight", sideSprite, Color.white);
            Anchor(_damageRight.rectTransform, new Vector2(0.58f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            _damageRight.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _damageRight.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var dark = MakeVignette(Color.black);
            _hideDark = MakeImage(_root, "HideDark", dark, Color.white);
            Stretch(_hideDark.rectTransform);
            // A page held up to read: the room falls away round it.
            _readDark = MakeImage(_root, "ReadDark", dark, Color.white);
            Stretch(_readDark.rectTransform);

            BuildPlay();

            // The paper itself is in the player's hand; all the HUD adds is how to put it down.
            _noteHint = MakeHint(_root, "NoteHint", new Vector2(0.5f, 0f), new Vector2(0f, 62f), true);

            // Black, then fog, then whichever page is up.
            _fade = MakeImage(_root, "Fade", null, Color.black);
            Stretch(_fade.rectTransform);
            _fog = MakeImage(_root, "Fog", Spr(Fog), new Color(1f, 1f, 1f, 0f));
            Anchor(_fog.rectTransform, Vector2.zero, Vector2.one, Center, Vector2.zero, new Vector2(160f, 90f));

            BuildTitle();
            BuildChapter();
            BuildPause();
            BuildDeath();
            BuildEnd();
        }

        private void BuildPlay()
        {
            _playGroup = Group(_root, "Play");
            var play = (RectTransform)_playGroup.transform;

            _dot = MakeImage(play, "Dot", MakeDisc(), Fade(Bone, 0.55f));
            Anchor(_dot.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(5f, 5f));

            // Well below the dot, so the words never lie on the thing being looked at.
            _prompt = MakeHint(play, "Prompt", Center, new Vector2(0f, -132f), true);

            // Who is speaking, written in red; what they say, set in the building's serif.
            _subtitle = Print(play, "Subtitle", SerifRegular, 31, 0.06f, Bone, TextAnchor.UpperCenter, new Vector2(0.5f, 0f), new Vector2(0f, 196f));
            _subtitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _subtitle.rectTransform.sizeDelta = new Vector2(1240f, 120f);
            _subtitle.lineSpacing = 1.08f;
            Legible(_subtitle);
            _speaker = Print(play, "Speaker", Brush, 38, 0.1f, DryRed, TextAnchor.UpperRight, new Vector2(0.5f, 0f), new Vector2(0f, 204f));
            Legible(_speaker);

            // What to do next, the way one would jot it down: a hairline word, the line in
            // the player's own hand, a stroke of red under it when it changes.
            _objGroup = Group(play, "Objective");
            var obj = (RectTransform)_objGroup.transform;
            var tag = Print(obj, "Tag", SerifLight, 16, 0.9f, Fade(Bone, 0.55f), TextAnchor.UpperLeft, TopLeft, new Vector2(70f, -56f));
            tag.text = "眼下";
            Legible(tag);
            _objSlash = MakeImage(obj, "Slash", Spr(Slash), Color.white);
            Wipe(_objSlash);
            Anchor(_objSlash.rectTransform, TopLeft, TopLeft, new Vector2(0f, 0.5f), new Vector2(58f, -136f), new Vector2(360f, 30f));
            _objective = Print(obj, "Text", Hand, 40, 0.04f, Bone, TextAnchor.UpperLeft, TopLeft, new Vector2(68f, -80f));
            Legible(_objective);

            // The corner of the frame: shift, timecode, what is in the pockets.
            _cornerGroup = Group(play, "Corner");
            var corner = (RectTransform)_cornerGroup.transform;
            var shift = Print(corner, "Shift", SerifLight, 17, 0.6f, Fade(Bone, 0.5f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(64f, 54f));
            shift.text = "夜班";
            Legible(shift);
            _clock = Print(corner, "Clock", Typewriter, 19, 0.22f, Fade(Bone, 0.58f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(138f, 53f));
            Legible(_clock);
            _kitIcon = MakeImage(corner, "Bandage", Spr(Bandage), new Color(1f, 1f, 1f, 0f));
            Anchor(_kitIcon.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), new Vector2(322f, 66f), new Vector2(58f, 37f));
            _kit = Print(corner, "Kit", Typewriter, 18, 0.1f, Fade(Bone, 0f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(388f, 53f));
            Legible(_kit);
            _keyIcon = MakeImage(corner, "Key", Spr(KeyIcon), new Color(1f, 1f, 1f, 0f));
            Anchor(_keyIcon.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), new Vector2(446f, 66f), new Vector2(86f, 35f));

            // Said once, at the start of the shift, and then never again.
            _tabHint = MakeHint(play, "TabHint", new Vector2(1f, 0f), new Vector2(-318f, 62f), false);
            SetHint(_tabHint, "TAB", "随身记的那张纸");

            // The slip of notepaper in the breast pocket.
            _slip = MakeSlip(play, "Slip", 600f, true);
            Anchor(_slip.Root, Vector2.zero, Vector2.zero, Center, new Vector2(372f, -460f), _slip.Root.sizeDelta);
        }

        // Bottom-right corner of the title: the register, and the key lying on its edge.
        private static readonly Vector2 SheetAt = new Vector2(-330f, -69f), KeyAt = new Vector2(-694f, 150f);

        private void BuildTitle()
        {
            _titleGroup = Group(_root, "Title");
            var t = (RectTransform)_titleGroup.transform;

            // The right of the frame goes to black for the lettering to stand on; no edge anywhere.
            var shade = MakeImage(t, "Shade", MakeSideWash(Color.black, 0.62f, 0f), new Color(1f, 1f, 1f, 0.93f));
            Anchor(shade.rectTransform, new Vector2(0.36f, 0f), Vector2.one, Center, Vector2.zero, Vector2.zero);
            shade.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            var foot = MakeImage(t, "Foot", MakeSideWash(Color.black), new Color(1f, 1f, 1f, 0.7f));
            Anchor(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Center, new Vector2(0f, 150f), new Vector2(300f, 2400f));
            foot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            _titleFront = Group(t, "Front");
            var f = (RectTransform)_titleFront.transform;

            // The lettering, as painted.
            var logo = MakeImage(f, "Logo", Spr(Logo), Color.white);
            if (_inkBreath != null) logo.material = _inkBreath;
            float logoH = 730f, logoW = Logo != null ? logoH * Logo.width / Logo.height : 460f;
            Anchor(logo.rectTransform, TopRight, TopRight, new Vector2(1f, 1f), new Vector2(-272f, -6f), new Vector2(logoW, logoH));
            _logo = logo.rectTransform;

            // File number up the edge of the frame, the way the archive marks its folders.
            var file = Print(f, "File", SerifLight, 15, 0f, Fade(Bone, 0.4f), TextAnchor.UpperCenter, TopRight, new Vector2(-58f, -64f));
            file.lineSpacing = 1.2f;
            file.text = Down("档案号");
            var code = Print(f, "Code", Typewriter, 15, 0f, Fade(Bone, 0.4f), TextAnchor.UpperCenter, TopRight, new Vector2(-58f, -146f));
            code.lineSpacing = 1.12f;
            code.text = Down("M-SH-1984-006");

            // The guest register, lying in the bottom corner in the dark, the key to 008 on it.
            var sheetGo = new GameObject("Register", typeof(RectTransform));
            sheetGo.transform.SetParent(f, false);
            _sheet = (RectTransform)sheetGo.transform;
            const float sheetW = 760f;
            float k = sheetW / PaperW;
            Anchor(_sheet, new Vector2(1f, 0f), new Vector2(1f, 0f), Center, SheetAt, new Vector2(sheetW, sheetW * PaperH / PaperW));
            _sheet.localRotation = Quaternion.Euler(0f, 0f, 5.5f);
            var paper = MakeImage(_sheet, "Paper", Spr(Paper), new Color(0.36f, 0.31f, 0.26f, 1f));
            Stretch(paper.rectTransform);
            Color print = new Color(0.05f, 0.04f, 0.035f, 0.8f);
            var head = OnPaper(_sheet, "Head", SerifRegular, 25, print, 86f, 112f, k, 0.5f);
            head.text = "静养楼　住客登记";
            var cols = OnPaper(_sheet, "Cols", SerifLight, 17, print, 96f, 216f, k, 0.3f);
            cols.text = "房号　　　　姓名　　　　　入住　　　　　　退房";
            // The lines under the heads are left to the menu: tonight's entry is not written yet.

            _keyOnSheet = MakeImage(f, "Key", Spr(KeyIcon), new Color(0.82f, 0.78f, 0.72f, 1f));
            Anchor(_keyOnSheet.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), Center, KeyAt, new Vector2(330f, 136f));
            _keyOnSheet.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -24f);

            _titleMenu = MakeMenu(f, "Menu", new Vector2(1f, 0f), new Vector2(-478f, 210f), 84f, 62,
                Do("开始夜班", "ENTER", false, () => GameManager.Instance.BeginNight()),
                Do("离开", "Q", true, () => GameManager.Instance.QuitGame()));

            var when = Print(f, "When", Typewriter, 19, 0.24f, Fade(Bone, 0.5f), TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-62f, 40f));
            when.text = "23:40  //  NO.008";
            var house = Print(f, "House", SerifLight, 15, 1.1f, Fade(Bone, 0.32f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(64f, 44f));
            house.text = "静养楼　一九八四";
        }

        private void BuildChapter()
        {
            // The card each night opens on: the day, brush-written, the seal for a full stop.
            _chapterGroup = Group(_root, "Chapter");
            var t = (RectTransform)_chapterGroup.transform;
            _chapSlash = MakeImage(t, "Slash", Spr(Slash), Color.white);
            Wipe(_chapSlash);
            Anchor(_chapSlash.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), new Vector2(128f, 398f), new Vector2(620f, 76f));
            _chapA = Print(t, "A", Brush, 170, 0.04f, Bone, TextAnchor.LowerLeft, Vector2.zero, new Vector2(150f, 388f), _inkBreath);
            _chapC = Print(t, "C", Brush, 170, 0.04f, Bone, TextAnchor.LowerLeft, Vector2.zero, new Vector2(150f, 388f), _inkBreath);
            _chapSeal = MakeImage(t, "Seal", Spr(Seal), Color.white);
            Anchor(_chapSeal.rectTransform, Vector2.zero, Vector2.zero, Center, new Vector2(150f, 500f), new Vector2(54f, 76f));
            _chapSeal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);
            _chapB = Print(t, "B", SerifLight, 27, 0.7f, Fade(Bone, 0.78f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(158f, 318f));
        }

        private void BuildPause()
        {
            _pauseGroup = Group(_root, "Pause");
            var t = (RectTransform)_pauseGroup.transform;
            _pauseWhere = Print(t, "Where", SerifLight, 22, 0.7f, Fade(Bone, 0.6f), TextAnchor.UpperLeft, TopLeft, new Vector2(160f, -150f));
            _pauseClock = Print(t, "Clock", Typewriter, 20, 0.22f, Fade(Bone, 0.55f), TextAnchor.UpperLeft, TopLeft, new Vector2(360f, -152f));
            var head = Print(t, "Head", Brush, 250, 0.02f, Bone, TextAnchor.UpperLeft, TopLeft, new Vector2(132f, -168f), _inkBreath);
            head.text = "暂停";
            Ghost(head, new Vector2(-4f, -3f), 0.5f);

            _pauseMenu = MakeMenu(t, "Menu", TopLeft, new Vector2(166f, -560f), 96f, 60,
                Do("继续", "ESC", false, () => GameManager.Instance.SetPaused(false)),
                Do("回到检查点", "R", true, () => GameManager.Instance.RestartNight(false)),
                Do("设置", "", false, () => SetSettings(true)),
                Do("离开这栋楼", "Q", true, () => GameManager.Instance.QuitGame()));

            _settingsMenu = MakeMenu(t, "Settings", TopLeft, new Vector2(166f, -560f), 96f, 60,
                Dial("视角", () => GameSettings.Look, v => GameSettings.Look = v),
                Dial("音量", () => GameSettings.Volume, v => GameSettings.Volume = v),
                Dial("颗粒", () => GameSettings.Grain, v => GameSettings.Grain = v),
                Do("返回", "ESC", false, () => SetSettings(false)));

            // The same slip the player carries, laid beside the menu: nothing else on this
            // page says what the keys are.
            _pauseSlip = MakeSlip(t, "Slip", 560f, true);
            Anchor(_pauseSlip.Root, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Center, new Vector2(-420f, -18f), _pauseSlip.Root.sizeDelta);
            _pauseSlip.Root.localRotation = Quaternion.Euler(0f, 0f, -3.5f);
            _pauseSlip.Group.alpha = 1f;
        }

        private void BuildDeath()
        {
            _deathGroup = Group(_root, "Death");
            var t = (RectTransform)_deathGroup.transform;

            _deathWhen = Print(t, "When", SerifLight, 22, 0.8f, Fade(Bone, 0.56f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(158f, 392f));
            _deathClock = Print(t, "Clock", Typewriter, 21, 0.2f, Fade(Bone, 0.56f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(360f, 391f));
            _deathHead = Print(t, "Head", Brush, 112, 0.03f, Bone, TextAnchor.LowerLeft, Vector2.zero, new Vector2(146f, 232f), _inkBreath);
            _deathHead.text = "你没能撑过这一夜";
            _deathGhost = Ghost(_deathHead, new Vector2(-3f, -2f), 0.45f);
            _deathWhy = Print(t, "Why", SerifLight, 28, 0.18f, Fade(Bone, 0.8f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(158f, 184f));

            // Struck over the end of the line, the way the front desk closes an entry.
            _stamp = MakeImage(t, "Stamp", Spr(Stamp), new Color(1f, 1f, 1f, 0f));
            Anchor(_stamp.rectTransform, Vector2.zero, Vector2.zero, Center, new Vector2(1010f, 318f), new Vector2(338f, 280f));
            _stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3f);

            var retry = MakeHint(t, "Retry", Vector2.zero, new Vector2(158f, 108f), false);
            SetHint(retry, "R", "回到检查点");
            var back = MakeHint(t, "Back", Vector2.zero, new Vector2(470f, 108f), false);
            SetHint(back, "ESC", "回到标题");
        }

        private void BuildEnd()
        {
            _endGroup = Group(_root, "End");
            var t = (RectTransform)_endGroup.transform;
            var when = Print(t, "When", SerifLight, 22, 0.8f, Fade(Bone, 0.56f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(158f, 500f));
            when.text = "第六日　18:00　封楼";
            var slash = MakeImage(t, "Slash", Spr(Slash), Color.white);
            Anchor(slash.rectTransform, Vector2.zero, Vector2.zero, new Vector2(0f, 0.5f), new Vector2(126f, 346f), new Vector2(640f, 76f));
            _endHead = Print(t, "Head", Brush, 150, 0.03f, Bone, TextAnchor.LowerLeft, Vector2.zero, new Vector2(146f, 336f), _inkBreath);
            _endHead.text = "第四夜结束";
            var why = Print(t, "Why", SerifRegular, 30, 0.18f, Fade(Bone, 0.82f), TextAnchor.LowerLeft, Vector2.zero, new Vector2(158f, 262f));
            why.text = "撤离名单上没有你。";

            var again = MakeHint(t, "Again", Vector2.zero, new Vector2(158f, 124f), false);
            SetHint(again, "R", "重新开始");
            var quit = MakeHint(t, "Quit", Vector2.zero, new Vector2(430f, 124f), false);
            SetHint(quit, "ESC", "离开");

            // The handover slip the night shift leaves on the desk: the night, in the player's hand.
            var go = new GameObject("Handover", typeof(RectTransform));
            go.transform.SetParent(t, false);
            var sheet = (RectTransform)go.transform;
            const float w = 560f;
            float k = w / PaperW;
            Anchor(sheet, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Center, new Vector2(-430f, -6f), new Vector2(w, w * PaperH / PaperW));
            sheet.localRotation = Quaternion.Euler(0f, 0f, 3f);
            Under(sheet, w);
            var paper = MakeImage(sheet, "Paper", Spr(Paper), new Color(0.8f, 0.76f, 0.7f, 1f));
            Stretch(paper.rectTransform);
            var head = OnPaper(sheet, "Head", SerifRegular, 19, Printed, 76f, 114f, k, 0.4f);
            head.text = "静养楼　夜班交接";
            _endLines = new Text[5];
            for (int i = 0; i < _endLines.Length; i++)
                _endLines[i] = OnPaper(sheet, "Line" + i, Hand, 40, Pen, 84f, Rule(1 + i * 2) - 5f, k, 0.02f);
            var next = OnPaper(sheet, "Next", Hand, 40, Pen, 84f, Rule(13) - 5f, k, 0.02f);
            next.text = "接班的人：";
            var nobody = OnPaper(sheet, "Nobody", Hand, 40, Pen, 420f, Rule(15) - 5f, k, 0.02f);
            nobody.text = "——没有人来。";
            var seal = MakeImage(sheet, "Seal", Spr(Seal), new Color(1f, 1f, 1f, 0.88f));
            Anchor(seal.rectTransform, TopLeft, TopLeft, Center, new Vector2(800f * k, -Rule(18.4f) * k), new Vector2(74f, 104f));
            seal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -9f);
        }

        // ------------------------------------------------------------------ parts

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 TopRight = new Vector2(1f, 1f);

        private static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, a);

        private static string Down(string s) => string.Join("\n", s.ToCharArray());

        private readonly Dictionary<Texture2D, Sprite> _sprites = new Dictionary<Texture2D, Sprite>();

        private Sprite Spr(Texture2D tex)
        {
            if (tex == null) return null;
            if (!_sprites.TryGetValue(tex, out var s))
            {
                s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Center, 100f);
                _sprites[tex] = s;
            }
            return s;
        }

        private static CanvasGroup Group(RectTransform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var g = go.GetComponent<CanvasGroup>();
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
            return g;
        }

        /// <summary>A line of type hung from one point; it grows away from that point and never wraps.</summary>
        private Text Print(RectTransform parent, string name, Font font, int size, float em, Color color,
            TextAnchor align, Vector2 anchor, Vector2 pos, Material ink = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;
            if (ink != null) t.material = ink;
            if (!Mathf.Approximately(em, 0f)) go.AddComponent<LetterSpacing>().Em = em;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(((int)align % 3) * 0.5f, 1f - ((int)align / 3) * 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(8f, 8f);
            return t;
        }

        /// <summary>How wide a line of type comes out, tracking included.</summary>
        private static float Width(Text t)
        {
            var spacing = t.GetComponent<LetterSpacing>();
            int n = string.IsNullOrEmpty(t.text) ? 0 : t.text.Length;
            return t.preferredWidth + (spacing != null ? Mathf.Max(0, n - 1) * spacing.Em * t.fontSize : 0f);
        }

        /// <summary>Type that has to be read over a lit room: a dark edge all round, no plate behind it.</summary>
        private static void Legible(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.5f);
            o.effectDistance = new Vector2(1.4f, -1.4f);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0f, 0f, 0f, 0.75f);
            s.effectDistance = new Vector2(0.8f, -2.2f);
        }

        /// <summary>A second, red impression of the same mark, struck a little off.</summary>
        private static Shadow Ghost(Graphic g, Vector2 offset, float alpha)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = Fade(Red, alpha);
            s.effectDistance = offset;
            return s;
        }

        private static Image MakeImage(RectTransform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A stroke that is drawn in from its left end rather than switched on.</summary>
        private static void Wipe(Image stroke)
        {
            stroke.type = Image.Type.Filled;
            stroke.fillMethod = Image.FillMethod.Horizontal;
            stroke.fillOrigin = (int)Image.OriginHorizontal.Left;
            stroke.fillAmount = 0f;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        // ---- the house notepaper: where its printed rules are, and writing that sits on them ----

        /// <summary>The painted sheet, in its own pixels: its size, its first rule, the gap between rules.</summary>
        private const float PaperW = 1093f, PaperH = 1464f, Rule0 = 234f, RulePitch = 53.7f;

        private static float Rule(float n) => Rule0 + RulePitch * n;

        /// <summary>Distance from the top of a line of this type down to its baseline.</summary>
        private static float Ascent(Font font, int size)
        {
            return font != null && font.ascent > 0 && font.fontSize > 0 ? font.ascent * size / (float)font.fontSize : size * 0.86f;
        }

        /// <summary>A line on a sheet: x and baseline in the sheet's own pixels, k = units per pixel.</summary>
        private Text OnPaper(RectTransform sheet, string name, Font font, int size, Color color, float xPx, float baselinePx, float k, float em)
        {
            return Print(sheet, name, font, size, em, color, TextAnchor.UpperLeft, TopLeft, new Vector2(xPx * k, -(baselinePx * k - Ascent(font, size))));
        }

        /// <summary>The soft dark a sheet lying on something throws round itself.</summary>
        private Image Under(RectTransform sheet, float width)
        {
            var shadow = MakeImage(sheet, "Shadow", MakeDisc(0.9f), new Color(0f, 0f, 0f, 0.7f));
            Anchor(shadow.rectTransform, Vector2.zero, Vector2.one, Center, new Vector2(10f, -16f), new Vector2(width * 0.5f, width * 0.5f));
            return shadow;
        }

        private class Slip
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Text Objective;
            public readonly Text[] Items = new Text[3];
            public readonly Image[] Icons = new Image[3];
            public float K;
            public string Shown;
        }

        /// <summary>
        /// The slip the player keeps notes on: what to do now, what is in the pockets, and
        /// the few things worth remembering about getting around. Written on the house
        /// notepaper, each line on a printed rule.
        /// </summary>
        private Slip MakeSlip(RectTransform parent, string name, float width, bool withKeys)
        {
            var s = new Slip { K = width / PaperW };
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            s.Root = (RectTransform)go.transform;
            s.Root.sizeDelta = new Vector2(width, width * PaperH / PaperW);
            s.Group = go.GetComponent<CanvasGroup>();
            s.Group.blocksRaycasts = false;
            s.Group.alpha = 0f;
            Under(s.Root, width);
            var paper = MakeImage(s.Root, "Paper", Spr(Paper), new Color(0.84f, 0.8f, 0.74f, 1f));
            Stretch(paper.rectTransform);
            float k = s.K;
            int body = Mathf.RoundToInt(width * 0.07f), small = Mathf.RoundToInt(width * 0.047f), label = Mathf.RoundToInt(width * 0.028f);

            var head = OnPaper(s.Root, "Head", SerifRegular, Mathf.RoundToInt(width * 0.032f), Printed, 76f, 114f, k, 0.4f);
            head.text = "静养楼　员工便笺";

            var l0 = OnPaper(s.Root, "L0", SerifRegular, label, Printed, 80f, Rule(0) - 8f, k, 0.7f);
            l0.text = "眼下";
            // Two rules to a line: a hand this size does not fit between one pair.
            s.Objective = OnPaper(s.Root, "Objective", Hand, body, Pen, 84f, Rule(2) - 5f, k, 0.02f);
            s.Objective.horizontalOverflow = HorizontalWrapMode.Wrap;
            s.Objective.rectTransform.sizeDelta = new Vector2((PaperW - 170f) * k, 8f);
            float line = Hand != null && Hand.fontSize > 0 ? Hand.lineHeight * body / (float)Hand.fontSize : body * 1.2f;
            s.Objective.lineSpacing = RulePitch * 2f * k / Mathf.Max(1f, line);

            var l1 = OnPaper(s.Root, "L1", SerifRegular, label, Printed, 80f, Rule(6) - 8f, k, 0.7f);
            l1.text = "身上";
            for (int i = 0; i < s.Items.Length; i++)
            {
                float y = Rule(8 + i * 2) - 5f;
                s.Icons[i] = MakeImage(s.Root, "Icon" + i, null, new Color(0.9f, 0.86f, 0.8f, 1f));
                s.Icons[i].preserveAspect = true;
                Anchor(s.Icons[i].rectTransform, TopLeft, TopLeft, new Vector2(0f, 0f), new Vector2(84f * k, -(y + 6f) * k), new Vector2(width * 0.15f, width * 0.075f));
                s.Items[i] = OnPaper(s.Root, "Item" + i, Hand, body, Pen, 84f, y, k, 0.02f);
            }

            if (withKeys)
            {
                var l2 = OnPaper(s.Root, "L2", SerifRegular, label, Printed, 80f, Rule(14) - 8f, k, 0.7f);
                l2.text = "记着";
                string[] left = { "WASD 走", "C 蹲下，走得轻", "F 手电", "TAB 看这张纸" };
                string[] right = { "SHIFT 跑，会响", "E 伸手", "H 包扎", "ESC 停一停" };
                for (int i = 0; i < left.Length; i++)
                {
                    OnPaper(s.Root, "KeyL" + i, Hand, small, Pen, 84f, Rule(16 + i) - 4f, k, 0f).text = left[i];
                    OnPaper(s.Root, "KeyR" + i, Hand, small, Pen, 590f, Rule(16 + i) - 4f, k, 0f).text = right[i];
                }
            }
            return s;
        }

        private void FillSlip(Slip s, GameManager gm)
        {
            string objective = gm.ObjectiveText ?? "";
            string shown = objective + "|" + gm.HasServiceKey + gm.HasSealNotice + Player.Medkits;
            if (s.Shown == shown) return;
            s.Shown = shown;
            s.Objective.text = string.IsNullOrEmpty(objective) ? "回去睡觉。" : objective;
            int n = 0;
            void Put(Texture2D icon, string text)
            {
                if (n >= s.Items.Length) return;
                s.Icons[n].sprite = Spr(icon);
                s.Icons[n].enabled = icon != null;
                s.Items[n].text = text;
                // One column of words, whether or not the thing has a picture beside it.
                float indent = s.Root.sizeDelta.x * 0.18f;
                var p = s.Items[n].rectTransform.anchoredPosition;
                s.Items[n].rectTransform.anchoredPosition = new Vector2(84f * s.K + indent, p.y);
                n++;
            }
            if (gm.HasServiceKey) Put(KeyIcon, "档案室的钥匙");
            if (Player.Medkits > 0) Put(Bandage, "绷带 " + Player.Medkits + " 卷");
            if (gm.HasSealNotice) Put(null, "封楼通知，折着");
            if (n == 0) Put(null, "什么也没有。");
            for (int i = n; i < s.Items.Length; i++)
            {
                s.Items[i].text = "";
                s.Icons[i].enabled = false;
            }
        }

        // ---- a key and what it does: typed letter, a lick of red under it, the words ----

        private class Hint
        {
            public CanvasGroup Group;
            public Text Key, Label;
            public Image Line, InkA, InkB;
            public bool Centred;
            public string Shown;
        }

        private const int HintKeySize = 25, HintLabelSize = 25;
        private const float HintEm = 0.22f;

        private Hint MakeHint(RectTransform parent, string name, Vector2 anchor, Vector2 pos, bool centred)
        {
            var h = new Hint { Centred = centred };
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Anchor(rt, anchor, anchor, new Vector2(0f, 0.5f), pos, new Vector2(8f, 8f));
            h.Group = go.GetComponent<CanvasGroup>();
            h.Group.blocksRaycasts = false;
            // Over a lit page the words need dark under them: two strokes of a brush loaded
            // with black, crossing, so the ink is thickest where the words are.
            if (centred)
            {
                h.InkA = MakeImage(rt, "InkA", Spr(Slash), new Color(0f, 0f, 0f, 0.86f));
                h.InkB = MakeImage(rt, "InkB", Spr(Slash), new Color(0f, 0f, 0f, 0.8f));
            }
            h.Line = MakeImage(rt, "Line", Spr(Slash), Color.white);
            h.Key = Print(rt, "Key", Typewriter, HintKeySize, 0.06f, Bone, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), Vector2.zero);
            Legible(h.Key);
            h.Label = Print(rt, "Label", SerifRegular, HintLabelSize, HintEm, Bone, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), Vector2.zero);
            Legible(h.Label);
            return h;
        }

        private void SetHint(Hint h, string key, string label)
        {
            string shown = key + "\n" + label;
            if (h.Shown == shown) return;
            h.Shown = shown;
            h.Key.text = key;
            h.Label.text = label;
            bool hasKey = !string.IsNullOrEmpty(key);
            float keyW = hasKey ? Width(h.Key) : 0f;
            float gap = hasKey ? 18f : 0f;
            float labelW = Width(h.Label);
            float total = keyW + gap + labelW;
            float x = h.Centred ? -total * 0.5f : 0f;
            h.Key.rectTransform.anchoredPosition = new Vector2(x, -3f);
            h.Label.rectTransform.anchoredPosition = new Vector2(x + keyW + gap, 0f);
            h.Line.enabled = hasKey;
            var left = new Vector2(0f, 0.5f);
            Anchor(h.Line.rectTransform, left, left, left, new Vector2(x - 8f, -21f), new Vector2(keyW + 30f, 9f));
            if (h.InkA != null)
            {
                float w = total + 210f;
                Anchor(h.InkA.rectTransform, left, left, Center, new Vector2(x + total * 0.5f + 24f, -2f), new Vector2(w, 86f));
                h.InkA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.5f);
                Anchor(h.InkB.rectTransform, left, left, Center, new Vector2(x + total * 0.5f - 24f, 0f), new Vector2(w, 74f));
                h.InkB.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
                h.InkB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1f);
            }
        }

        /// <summary>"[E] 拿起" as the game writes its prompts: the key, then the words.</summary>
        private static void SplitPrompt(string prompt, out string key, out string label)
        {
            key = "";
            label = prompt ?? "";
            if (label.Length > 2 && label[0] == '[')
            {
                int close = label.IndexOf(']');
                if (close > 1)
                {
                    key = label.Substring(1, close - 1);
                    label = label.Substring(close + 1).Trim();
                }
            }
        }

        // ---- menus: a short column of brush-written lines; a stroke of red goes under the chosen one ----

        private readonly struct MenuEntry
        {
            public readonly string Text, Key;
            public readonly bool Danger;
            public readonly Action Act;
            public readonly Func<float> Get;
            public readonly Action<float> Set;
            public MenuEntry(string text, string key, bool danger, Action act, Func<float> get, Action<float> set)
            { Text = text; Key = key; Danger = danger; Act = act; Get = get; Set = set; }
        }

        private static MenuEntry Do(string text, string key, bool danger, Action act) => new MenuEntry(text, key, danger, act, null, null);
        private static MenuEntry Dial(string text, Func<float> get, Action<float> set) => new MenuEntry(text, "", false, null, get, set);

        private class MenuItem
        {
            public Text Label, Key;
            public Shadow Ghost;
            public Vector2 Pos;
            public float Shown;
            public bool Danger;
            public Action Act;
            public Func<float> Get;
            public Action<float> Set;
            public Image Track, Fill;
        }

        private class Menu
        {
            public readonly List<MenuItem> Items = new List<MenuItem>();
            public CanvasGroup Group;
            public Image Stroke;
            public Vector2 Anchor;
            public int Size;
            public int Selected;
            public float SelectedAt = -10f;
            public Vector2 Pointer;
        }

        private const float DialX = 250f, DialW = 420f;

        private Menu MakeMenu(RectTransform parent, string name, Vector2 anchor, Vector2 first, float stepY, int size, params MenuEntry[] entries)
        {
            var menu = new Menu { Anchor = anchor, Size = size };
            menu.Group = Group(parent, name);
            menu.Group.alpha = 1f;
            var root = (RectTransform)menu.Group.transform;
            menu.Stroke = MakeImage(root, "Stroke", Spr(Slash), new Color(1f, 1f, 1f, 0f));
            Wipe(menu.Stroke);
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                var item = new MenuItem { Pos = first + new Vector2(0f, -stepY * i), Danger = e.Danger, Act = e.Act, Get = e.Get, Set = e.Set };
                if (e.Get != null)
                {
                    // A setting is the same red stroke, drawn out as far as the setting goes.
                    var left = new Vector2(0f, 0.5f);
                    item.Track = MakeImage(root, "Track" + i, Spr(Slash), new Color(1f, 1f, 1f, 0.16f));
                    Anchor(item.Track.rectTransform, anchor, anchor, left, item.Pos + new Vector2(DialX, -6f), new Vector2(DialW, 58f));
                    item.Fill = MakeImage(root, "Fill" + i, Spr(Slash), Color.white);
                    Wipe(item.Fill);
                    Anchor(item.Fill.rectTransform, anchor, anchor, left, item.Pos + new Vector2(DialX, -6f), new Vector2(DialW, 58f));
                }
                item.Label = Print(root, "Item" + i, Brush, size, 0.05f, Bone, TextAnchor.MiddleLeft, anchor, item.Pos);
                item.Label.text = e.Text;
                item.Ghost = Ghost(item.Label, new Vector2(-3f, -2f), 0f);
                item.Key = Print(root, "Key" + i, Typewriter, 16, 0.3f, Ash, TextAnchor.MiddleLeft, anchor, item.Pos);
                item.Key.text = e.Key;
                menu.Items.Add(item);
            }
            return menu;
        }

        private Menu CurrentMenu()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.AtTitle) return _titleMenu;
            return _settings ? _settingsMenu : _pauseMenu;
        }

        private void SetSettings(bool open)
        {
            _settings = open;
            var gm = GameManager.Instance;
            if (gm != null) gm.PauseSubpage = open;
            var menu = open ? _settingsMenu : _pauseMenu;
            menu.Selected = open ? 0 : 2;
            menu.SelectedAt = Time.unscaledTime;
            _modalSince = Time.unscaledTime - 0.15f;
            if (!open) GameSettings.Save();
            GameAudio.Instance?.PlayPage();
        }

        private void Select(Menu menu, int index)
        {
            if (menu == null || menu.Items.Count == 0) return;
            index = (index % menu.Items.Count + menu.Items.Count) % menu.Items.Count;
            if (index == menu.Selected) return;
            menu.Selected = index;
            menu.SelectedAt = Time.unscaledTime;
            GameAudio.Instance?.PlayMenuMove();
        }

        /// <summary>Which line the pointer is on, and how far along its setting stroke (or -1).</summary>
        private int Hit(Menu menu, Vector2 screen, out float along)
        {
            along = -1f;
            for (int i = 0; i < menu.Items.Count; i++)
            {
                var it = menu.Items[i];
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(it.Label.rectTransform, screen, null, out var p)) continue;
                float reach = it.Track != null ? DialX + DialW + 30f : Width(it.Label) + 150f;
                if (p.x < -50f || p.x > reach || Mathf.Abs(p.y) > menu.Size * 0.72f) continue;
                if (it.Track != null && p.x > DialX - 12f) along = Mathf.Clamp01((p.x - DialX) / (DialW * 0.92f));
                return i;
            }
            return -1;
        }

        private void RunMenu(Menu menu, bool open, float dt)
        {
            float now = Time.unscaledTime;
            if (open && now - _modalSince > 0.25f)
            {
                int step = GameInput.GetMenuStep();
                if (step != 0) Select(menu, menu.Selected + step);
                int over = -1;
                float along = -1f;
                if (GameInput.GetPointer(out var pointer))
                {
                    over = Hit(menu, pointer, out along);
                    if ((pointer - menu.Pointer).sqrMagnitude > 9f)
                    {
                        menu.Pointer = pointer;
                        if (over >= 0) Select(menu, over);
                    }
                }
                var chosen = menu.Items[menu.Selected];
                bool click = GameInput.GetLeftClickPressed() && over == menu.Selected;
                if (chosen.Set != null)
                {
                    float was = chosen.Get();
                    int side = GameInput.GetMenuSide();
                    if (side != 0) chosen.Set(Mathf.Clamp01(Mathf.Round((chosen.Get() + side * 0.1f) * 10f) / 10f));
                    else if (click && along >= 0f) chosen.Set(Mathf.Round(along * 10f) / 10f);
                    // Each notch is heard, a little higher the further along; at either end, nothing.
                    if (!Mathf.Approximately(chosen.Get(), was)) GameAudio.Instance?.PlayMenuDial(chosen.Get());
                }
                else if (GameInput.GetConfirmPressed() || click)
                {
                    GameInput.ConsumeInteract();
                    GameAudio.Instance?.PlayMenuConfirm(chosen.Danger);
                    chosen.Act?.Invoke();
                    return;
                }
            }

            float since = now - menu.SelectedAt;
            for (int i = 0; i < menu.Items.Count; i++)
            {
                var it = menu.Items[i];
                bool on = i == menu.Selected;
                it.Shown = Mathf.MoveTowards(it.Shown, on ? 1f : 0f, dt * 7f);
                it.Label.color = Color.Lerp(Fade(Ash, 0.7f), Bone, it.Shown);
                float w = Width(it.Label);
                it.Key.rectTransform.anchoredPosition = it.Pos + new Vector2(w + 26f, -menu.Size * 0.16f);
                SetAlpha(it.Key, Mathf.Lerp(0.4f, 0.85f, it.Shown));
                // A line that undoes something shudders for a moment as it is picked.
                float shudder = on && it.Danger ? Mathf.Clamp01(1f - since / 0.32f) : 0f;
                var off = new Vector2(-3f, -2f);
                if (shudder > 0f) off += new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f)) * (7f * shudder);
                it.Ghost.effectDistance = off;
                it.Ghost.effectColor = Fade(Red, it.Danger ? it.Shown * (0.55f + 0.4f * shudder) : 0f);
                if (it.Fill != null)
                {
                    it.Fill.fillAmount = Mathf.MoveTowards(it.Fill.fillAmount, 0.08f + 0.92f * it.Get(), dt * 3f);
                    SetAlpha(it.Fill, Mathf.Lerp(0.5f, 1f, it.Shown));
                }
            }

            // The stroke: drawn in from the left under the chosen line, never quite the same weight.
            var sel = menu.Items[menu.Selected];
            float arrive = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / 0.24f));
            float breathe = 0.9f + 0.1f * Mathf.Sin(now * 1.7f);
            float width = Mathf.Max(250f, Width(sel.Label) + 130f);
            Anchor(menu.Stroke.rectTransform, menu.Anchor, menu.Anchor, new Vector2(0f, 0.5f),
                sel.Pos + new Vector2(-34f, -menu.Size * 0.34f), new Vector2(width, Mathf.Clamp(width * 0.16f, 40f, 66f)));
            menu.Stroke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            menu.Stroke.fillAmount = sel.Fill != null ? 0f : arrive;
            menu.Stroke.color = new Color(1f, 1f, 1f, 0.95f * breathe);
        }

        // ---- small procedural marks (soft falloffs only; nothing with an edge) ----

        /// <summary>
        /// Full at the left edge, gone by <paramref name="reach"/> of the way across;
        /// <paramref name="taper"/> is how much it thins toward the top and bottom.
        /// </summary>
        private static Sprite MakeSideWash(Color tint, float reach = 1f, float taper = 0.35f)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = Mathf.Clamp01((1f - (x + 0.5f) / n) / reach);
                    float fy = 1f - Mathf.Abs((y + 0.5f) / n * 2f - 1f) * taper;
                    tex.SetPixel(x, y, new Color(tint.r, tint.g, tint.b, Mathf.SmoothStep(0f, 1f, fx) * fy));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeDisc(float soft = 0.17f)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - d) / soft))));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeVignette(Color tint)
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.3f, d));
                    tex.SetPixel(x, y, new Color(tint.r, tint.g, tint.b, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        // ------------------------------------------------------------------ per-frame

        /// <summary>The night's clock as a film timecode. The shift starts at 23:40.</summary>
        private static string Clock(float nightSeconds)
        {
            int s = (23 * 3600 + 40 * 60 + Mathf.FloorToInt(Mathf.Max(0f, nightSeconds))) % 86400;
            return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
        }

        /// <summary>"第四日 · 夜" without its spaces, for the serif (which has the dot).</summary>
        private static string Where(GameManager gm) => gm.TitleLine.Replace(" ", "");

        private bool _wasModal;

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || Player == null) return;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            Shader.SetGlobalFloat(UiTime, now);

            bool title = gm.AtTitle;
            bool dead = gm.IsDead, ended = gm.IsEnded;
            bool paused = gm.IsPaused && !dead && !ended && !title;
            bool modal = title || paused || ended || dead;
            if (modal && !_wasModal)
            {
                _modalSince = now;
                if (paused) { _pauseMenu.Selected = 0; _pauseMenu.SelectedAt = now; }
            }
            if (!paused && _settings) SetSettings(false);
            _wasModal = modal;
            _playGroup.alpha = Mathf.MoveTowards(_playGroup.alpha, modal || gm.IntroProgress < 0.7f ? 0f : 1f, dt * 6f);

            UpdatePlay(gm, dt, now, modal);

            // ---- black, fog and the pages ----
            float fade = 0f, fog = 0f, chapter = 0f, blur = 0f;
            if (title)
            {
                // The corridor comes up out of black, then the lettering, then the desk.
                _titleAge += dt;
                fade = 1f - Mathf.SmoothStep(0f, 1f, _titleAge / 1.6f);
            }
            else if (gm.IntroProgress < 1f)
            {
                float p = gm.IntroProgress;
                fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, p));
                chapter = Mathf.Clamp01(p * 6f) * Mathf.Clamp01((0.8f - p) * 5f);
                _chapSlash.fillAmount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.3f, p));
            }
            float deathPage = 0f;
            if (dead)
            {
                // The fall first, then the dark, then the words, then the stamp. The floor
                // the player is lying on stays in the picture.
                float age = gm.DeathAge;
                fade = Mathf.SmoothStep(0f, 0.6f, Mathf.InverseLerp(0.7f, 2.2f, age));
                fog = Mathf.InverseLerp(1.2f, 2.4f, age) * 0.85f;
                blur = Mathf.InverseLerp(1.0f, 2.2f, age) * 0.3f;
                deathPage = Mathf.InverseLerp(2.0f, 2.6f, age);
            }
            else if (ended)
            {
                fade = gm.EndFade * 0.9f;
                fog = gm.EndFade;
                blur = gm.EndFade;
            }
            else if (paused)
            {
                fade = 0.5f;
                fog = 1f;
                blur = 1f;
            }

            _fadeNow = fade > _fadeNow && !title ? Mathf.MoveTowards(_fadeNow, fade, dt * 3.5f) : fade;
            _fogNow = Mathf.MoveTowards(_fogNow, fog, dt * (fog > _fogNow ? 3.5f : 6f));
            _fade.color = new Color(0f, 0f, 0f, _fadeNow);
            SetAlpha(_fog, _fogNow);

            _titleGroup.alpha = Mathf.MoveTowards(_titleGroup.alpha, title ? 1f : 0f, title ? 1f : dt * 5f);
            if (title || _titleGroup.alpha > 0f) UpdateTitle(gm, title, dt, now);

            _chapterGroup.alpha = chapter;
            if (chapter > 0f) LayChapter(gm);

            if (gm.IsPaused != _wasPaused)
            {
                // The slip comes out of the pocket, and goes back.
                _wasPaused = gm.IsPaused;
                GameAudio.Instance?.PlayPause(gm.IsPaused);
            }
            _pauseGroup.alpha = Mathf.MoveTowards(_pauseGroup.alpha, paused ? 1f : 0f, dt * (paused ? 5f : 9f));
            if (paused || _pauseGroup.alpha > 0f)
            {
                _pauseWhere.text = Where(gm);
                _pauseClock.rectTransform.anchoredPosition = new Vector2(160f + Width(_pauseWhere) + 34f, -152f);
                _pauseClock.text = Clock(gm.NightElapsed);
                FillSlip(_pauseSlip, gm);
                _pauseMenu.Group.alpha = Mathf.MoveTowards(_pauseMenu.Group.alpha, _settings ? 0f : 1f, dt * 8f);
                _settingsMenu.Group.alpha = Mathf.MoveTowards(_settingsMenu.Group.alpha, _settings ? 1f : 0f, dt * 8f);
                if (gm.IsPaused)
                {
                    if (_settings && GameInput.GetPausePressed()) SetSettings(false);
                    else RunMenu(_settings ? _settingsMenu : _pauseMenu, paused, dt);
                }
            }

            UpdateDeath(gm, dead, deathPage, now);

            bool endPage = ended && gm.EndFade > 0.7f;
            _endGroup.alpha = Mathf.MoveTowards(_endGroup.alpha, endPage ? 1f : 0f, dt * 1.6f);
            if (endPage)
            {
                int sec = Mathf.RoundToInt(gm.NightElapsed);
                _endLines[0].text = $"用时 {sec / 60} 分 {sec % 60:00} 秒";
                _endLines[1].text = $"被看见 {gm.TimesSpotted} 次";
                _endLines[2].text = $"中枪 {gm.TimesShot} 次";
                _endLines[3].text = $"躲起来 {gm.TimesHid} 次";
                _endLines[4].text = "通知在我口袋里。";
            }

            UpdateLens(dt, modal, blur);

            UpdateGrain();
        }

        /// <summary>
        /// Film grain belongs to the lens, so it lies on the room and nowhere else: URP's
        /// own, which thins out in the highlights the way film does. Nothing is laid over
        /// the interface. A grain multiplied over a lit sheet of paper makes the paper
        /// crawl while the ink on it sits still, and that reads as a fault. The settings
        /// stroke runs from none at all to twice the usual; being hunted roughens it.
        /// </summary>
        private void UpdateGrain()
        {
            if (LookVolume == null) return;
            if (_film == null && !LookVolume.profile.TryGet(out _film)) return;
            float amount = GameSettings.Grain * 2f * Mathf.Lerp(1f, 1.8f, Mathf.SmoothStep(0f, 1f, _danger));
            _film.active = amount > 0.001f;
            _film.intensity.value = Mathf.Min(1f, FilmGrainAtRest * amount);
        }

        /// <summary>URP film grain intensity with the settings stroke at its middle and nobody about.</summary>
        public const float FilmGrainAtRest = 0.14f;

        private void UpdateTitle(GameManager gm, bool title, float dt, float now)
        {
            _titleFront.alpha = title ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.9f, 2.4f, _titleAge)) : 1f;
            // The lettering and the desk sit at different depths: they part a little as the eye moves.
            Vector2 look = Vector2.zero;
            if (GameInput.GetPointer(out var p) && Screen.width > 0)
                look = new Vector2(Mathf.Clamp(p.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(p.y / Screen.height * 2f - 1f, -1f, 1f));
            _logo.anchoredPosition = new Vector2(-272f - look.x * 5f, -6f - look.y * 3f + Mathf.Sin(now * 0.5f) * 1.5f);
            _sheet.anchoredPosition = SheetAt + new Vector2(-look.x * 12f, -look.y * 7f);
            _keyOnSheet.rectTransform.anchoredPosition = KeyAt + new Vector2(-look.x * 15f, -look.y * 9f);
            RunMenu(_titleMenu, title && _titleAge > 2f, dt);
            if (title && gm.AtTitle && _titleAge > 2f && GameInput.GetQuitPressed()) gm.QuitGame();
        }

        /// <summary>The day in brush, the hour in hairline; where the title line has a dot, the seal goes.</summary>
        private void LayChapter(GameManager gm)
        {
            string line = gm.TitleLine ?? "";
            int dot = line.IndexOf('·');
            string a = dot >= 0 ? line.Substring(0, dot).Trim() : line;
            string c = dot >= 0 ? line.Substring(dot + 1).Trim() : "";
            if (_chapA.text == a && _chapC.text == c) return;
            _chapA.text = a;
            _chapC.text = c;
            float w = Width(_chapA);
            _chapSeal.enabled = c.Length > 0;
            _chapSeal.rectTransform.anchoredPosition = new Vector2(150f + w + 62f, 470f);
            _chapC.rectTransform.anchoredPosition = new Vector2(150f + w + 124f, 388f);
            _chapB.text = gm.TitleSubLine;
        }

        private void UpdatePlay(GameManager gm, float dt, float now, bool modal)
        {
            // Dot and prompt.
            string prompt = Interactor != null ? Interactor.PrimaryPrompt : "";
            bool hasPrompt = !string.IsNullOrEmpty(prompt);
            if (hasPrompt)
            {
                SplitPrompt(prompt, out string key, out string label);
                SetHint(_prompt, key, label);
            }
            _prompt.Group.alpha = Mathf.MoveTowards(_prompt.Group.alpha, hasPrompt ? 1f : 0f, dt * (hasPrompt ? 10f : 6f));
            bool handsBusy = Player.IsHiding || gm.IsReadingNote || Player.Scripted || Player.Frozen;
            SetAlpha(_dot, handsBusy ? 0f : (hasPrompt ? 0.9f : 0.32f));

            // Subtitles. The house loudspeaker crackles; everything else is steady.
            if (gm.HasLine)
            {
                var line = gm.CurrentLine;
                float a = Mathf.Clamp01(gm.LineAge * 5f) * Mathf.Clamp01(gm.LineRemaining * 3f);
                bool speaker = !string.IsNullOrEmpty(line.Speaker);
                if (line.Speaker == "广播") a *= 0.86f + 0.14f * Mathf.PerlinNoise(now * 9f, 0.3f);
                _subtitle.text = line.Text;
                _speaker.text = speaker ? line.Speaker : "";
                float w = Mathf.Min(Width(_subtitle), _subtitle.rectTransform.sizeDelta.x);
                float lead = speaker ? (Width(_speaker) + 26f) * 0.5f : 0f;
                _subtitle.rectTransform.anchoredPosition = new Vector2(lead, 196f);
                _speaker.rectTransform.anchoredPosition = new Vector2(lead - w * 0.5f - 26f, 204f);
                SetAlpha(_subtitle, a);
                SetAlpha(_speaker, a);
            }
            else
            {
                SetAlpha(_subtitle, 0f);
                SetAlpha(_speaker, 0f);
            }

            // Objective: for a few seconds when it changes; the rest of the time it is on the slip.
            string objective = gm.ObjectiveText ?? "";
            if (objective != _objectiveShown)
            {
                _objectiveShown = objective;
                _objective.text = objective;
                _objSeenAt = -100f;
            }
            bool show = (DebugShowAll || now - gm.ObjectiveChangedAt < 7f) && objective.Length > 0 && now >= gm.ObjectiveChangedAt;
            if (show && _objSeenAt < 0f) _objSeenAt = now;
            if (!show) _objSeenAt = -100f;
            _objectiveAlpha = Mathf.MoveTowards(_objectiveAlpha, show ? 1f : 0f, dt * 2.5f);
            _objGroup.alpha = _objectiveAlpha;
            float ow = Width(_objective);
            _objSlash.rectTransform.sizeDelta = new Vector2(Mathf.Max(220f, ow * 0.72f), 30f);
            _objSlash.fillAmount = show ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.75f, now - _objSeenAt)) : _objSlash.fillAmount;

            // The corner: always there, always faint. What is carried shows as the thing itself.
            _clock.text = Clock(gm.NightElapsed);
            float hurt = 1f - Mathf.Clamp01(Player.Health / Player.MaxHealth);
            bool kit = Player.Medkits > 0;
            // A bandage worth reaching for asks to be noticed.
            float want = kit ? (hurt > 0.35f ? 0.72f + 0.2f * Mathf.Sin(now * 3.2f) : 0.6f) : 0f;
            SetAlpha(_kitIcon, Mathf.MoveTowards(_kitIcon.color.a, want, dt * 2f));
            _kit.text = kit ? "x" + Player.Medkits : "";
            SetAlpha(_kit, _kitIcon.color.a * 0.9f);
            SetAlpha(_keyIcon, Mathf.MoveTowards(_keyIcon.color.a, gm.HasServiceKey ? 0.62f : 0f, dt * 2f));
            _keyIcon.rectTransform.anchoredPosition = new Vector2(kit ? 446f : 322f, 66f);
            _cornerGroup.alpha = 1f - _tab;

            // The slip comes up out of the pocket while Tab is held.
            bool tab = (GameInput.GetObjectiveHeld() || DebugTab) && !modal && !gm.IsReadingNote;
            _tab = Mathf.MoveTowards(_tab, tab ? 1f : 0f, dt * (tab ? 4.5f : 6f));
            if (_tab > 0f) FillSlip(_slip, gm);
            float up = 1f - Mathf.Pow(1f - _tab, 3f);
            _slip.Group.alpha = Mathf.Clamp01(_tab * 3f);
            _slip.Root.anchoredPosition = new Vector2(372f, Mathf.Lerp(-470f, 452f, up));
            _slip.Root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(11f, 3.2f, up));
            float firstMinute = gm.IntroProgress >= 1f ? Mathf.Clamp01((gm.IntroDuration + 11f - Time.timeSinceLevelLoad) * 0.5f) : 0f;
            _tabHint.Group.alpha = Mathf.MoveTowards(_tabHint.Group.alpha, firstMinute * (1f - _tab) * 0.8f, dt * 2f);

            // Health lives on the screen edges, not in a bar.
            float pulse = hurt > 0.4f ? 0.12f * Mathf.Sin(now * 4.5f) : 0f;
            // Once a page is up the red has said what it had to; the page is black and bone.
            float page = 1f - _fogNow;
            SetAlpha(_damage, Mathf.Clamp01(hurt * 0.75f + pulse * hurt + Player.LastDamageFlash * 0.8f) * page);
            float sideFlash = Player.LastDamageFlash * Player.LastDamageFlash;
            SetAlpha(_damageLeft, sideFlash * Mathf.Clamp01(-Player.LastDamageSide) * 0.9f);
            SetAlpha(_damageRight, sideFlash * Mathf.Clamp01(Player.LastDamageSide) * 0.9f);

            // Hiding. The louvred doors and the gaps between the crate's boards are real, so
            // all the screen adds is the dark closing in — and closing further, on the
            // pulse, the nearer he comes.
            if (Player.IsHiding && Player.CurrentHidingSpot != null)
                _hideInCrate = Player.CurrentHidingSpot.SpotType == HidingType.WoodenCrate;
            _hideAmount = Mathf.MoveTowards(_hideAmount, Player.IsConcealed ? 1f : 0f, dt * 3f);
            float close = Player.IsConcealed ? Closeness() : 0f;
            SetAlpha(_hideDark, _hideAmount * Mathf.Clamp01((_hideInCrate ? 0.85f : 0.8f) + close * (0.06f + 0.1f * _beatNow)));
            float squeeze = 1f + _hideAmount * close * (0.05f + 0.05f * _beatNow);
            _hideDark.rectTransform.localScale = new Vector3(1f / squeeze, 1f / squeeze, 1f);

            // Reading: the room falls away round the page, and one line says how to put it down.
            bool reading = gm.IsReadingNote && Player.Actions != null && Player.Actions.HoldingPaper && !modal;
            _read = Mathf.MoveTowards(_read, reading ? 1f : 0f, dt * (reading ? 1.6f : 4f));
            SetAlpha(_readDark, _read * 0.85f);
            bool hint = gm.NoteReady && !modal;
            _noteHintAlpha = Mathf.MoveTowards(_noteHintAlpha, hint ? 1f : 0f, dt * 3f);
            if (hint) SetHint(_noteHint, "E", gm.NoteWillBeKept ? "折好带走" : "放回去");
            _noteHint.Group.alpha = _noteHintAlpha * 0.92f;
        }

        /// <summary>How near the inspector is to someone holding still: 0 beyond six metres, 1 at arm's length.</summary>
        private float Closeness()
        {
            return Mathf.Clamp01(1f - (InspectorAI.NearestDistance(Player.transform.position) - 0.8f) / 5.2f);
        }

        private void UpdateDeath(GameManager gm, bool dead, float page, float now)
        {
            const float slamAt = 3.0f, slamLen = 0.13f;
            _deathGroup.alpha = dead ? page : 0f;
            var rt = (RectTransform)_deathGroup.transform;
            if (!dead)
            {
                _stampLanded = false;
                SetAlpha(_stamp, 0f);
                rt.anchoredPosition = Vector2.zero;
                return;
            }

            _deathWhen.text = Where(gm);
            _deathClock.rectTransform.anchoredPosition = new Vector2(158f + Width(_deathWhen) + 34f, 391f);
            _deathClock.text = Clock(gm.NightElapsed);
            _deathWhy.text = gm.DeathReason;
            // At the end of the line, catching its last stroke, the way a clerk closes an entry.
            _stamp.rectTransform.anchoredPosition = new Vector2(146f + Width(_deathHead) + 178f, 338f);

            // The stamp comes down hard: fast in, a jolt through the page, then still.
            float k = (gm.DeathAge - slamAt) / slamLen;
            float after = gm.DeathAge - slamAt - slamLen;
            float scale = 1f, alpha = 0f;
            if (k >= 0f && k < 1f)
            {
                scale = Mathf.Lerp(2.6f, 1f, k * k * k);
                alpha = Mathf.Clamp01(k * 2.2f);
            }
            else if (k >= 1f)
            {
                scale = 1f + 0.03f * Mathf.Exp(-after * 16f) * Mathf.Cos(after * 40f);
                alpha = 0.96f;
                if (!_stampLanded)
                {
                    _stampLanded = true;
                    if (Player.PlayerCamera != null) GameAudio.Instance?.PlayImpact(Player.PlayerCamera.transform.position, 0.9f, 0.6f);
                }
            }
            _stamp.rectTransform.localScale = Vector3.one * scale;
            SetAlpha(_stamp, alpha);

            float jolt = after > 0f ? Mathf.Exp(-after * 11f) : 0f;
            rt.anchoredPosition = jolt > 0.02f
                ? new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f)) * (9f * jolt)
                : Vector2.zero;
            var off = new Vector2(-3f, -2f);
            if (jolt > 0.05f) off += new Vector2(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f)) * (10f * jolt);
            _deathGhost.effectDistance = off;
        }

        /// <summary>
        /// Being seen is felt through the lens: the edges close in and redden, colours part,
        /// and the picture swells on each heartbeat. Hidden, the same lens tightens as he
        /// comes near. Menus throw the room out of focus; a page held up to read keeps its
        /// own focus and lets the room go soft behind it.
        /// </summary>
        private void UpdateLens(float dt, bool modal, float blur)
        {
            float target = InspectorAI.AnyoneAlerted ? 1f : InspectorAI.MaxDetection;
            if (Player.IsHiding) target = Player.IsConcealed ? Closeness() * 0.55f : 0f;
            if (DebugDanger >= 0f) target = DebugDanger;
            if (modal) target = 0f;
            _danger = Mathf.MoveTowards(_danger, target, dt * (target > _danger ? 2.2f : 0.7f));

            _beat += Time.deltaTime * Mathf.Lerp(64f, 126f, _danger) / 60f;
            float phase = _beat - Mathf.Floor(_beat);
            float lub = Mathf.Exp(-Mathf.Pow((phase - 0.08f) / 0.05f, 2f));
            float dub = 0.65f * Mathf.Exp(-Mathf.Pow((phase - 0.28f) / 0.06f, 2f));
            float beat = _beatNow = Mathf.Max(lub, dub);

            float eased = Mathf.SmoothStep(0f, 1f, _danger);
            if (DangerVolume != null)
            {
                if (_lens == null && !DangerVolume.profile.TryGet(out _lens)) _lens = null;
                DangerVolume.weight = eased * (0.82f + 0.18f * beat);
                if (_lens != null) _lens.intensity.value = -(0.16f + 0.14f * beat);
            }

            // Close to being caught the focus slips with the pulse.
            if (_danger > 0.6f) blur = Mathf.Max(blur, (0.1f + 0.2f * beat) * Mathf.InverseLerp(0.6f, 1f, _danger));
            if (BlurVolume != null)
            {
                if (_dof == null && !BlurVolume.profile.TryGet(out _dof)) _dof = null;
                bool reading = _read > 0.04f && _read >= blur;
                bool on = blur > 0.04f || reading;
                BlurVolume.weight = on ? 1f : 0f;
                if (on && _dof != null)
                {
                    if (reading)
                    {
                        // Focused on the sheet in the hand, stopped well down so the whole
                        // page is sharp; only what is behind it goes.
                        var note = Player.Actions != null ? Player.Actions.CurrentNote : null;
                        _dof.focusDistance.value = 0.185f + (note != null ? note.Size.y : 0.27f) * 0.36f;
                        _dof.focalLength.value = Mathf.Lerp(12f, 34f, _read);
                        _dof.aperture.value = 20f;
                    }
                    else
                    {
                        // Focused a hand's width away through a 10 mm lens: the stop alone sets how soft the room is.
                        _dof.focusDistance.value = 0.1f;
                        _dof.focalLength.value = 10f;
                        _dof.aperture.value = Mathf.Clamp(1.11f / blur, 1f, 32f);
                    }
                }
            }
        }

        private static void SetAlpha(Graphic g, float a)
        {
            var c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
