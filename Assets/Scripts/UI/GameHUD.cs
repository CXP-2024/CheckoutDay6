using UnityEngine;
using UnityEngine.UI;

namespace CheckoutDay6
{
    /// <summary>
    /// Deliberately small HUD: a dot, one prompt line, subtitles, an "am I seen" ring, and
    /// screen-edge effects for health. The objective and item counts only appear when they
    /// change or while Tab is held. Everything is built in code, nothing to wire in the scene.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        public FirstPersonController Player;
        public PlayerInteractor Interactor;

        private Font _font;
        private CanvasGroup _playGroup;
        private Image _dot;
        private Text _prompt;
        private Text _subtitle;
        private Text _objective;
        private Text _status;
        private Text _controls;
        private Image _ringBack, _ringFill;
        private Image _damage, _damageLeft, _damageRight, _hideDark;
        private bool _hideInCrate;
        private Image _fade;
        private Text _titleA, _titleB;
        private Text _noteHint;
        private float _noteHintAlpha;
        private Text _centerBig, _centerSmall;

        private float _objectiveAlpha;
        private float _hideAmount;

        private void Awake()
        {
            _font = LoadFont();
            Build();
        }

        private static Font LoadFont()
        {
            try
            {
                var f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Segoe UI", "Arial" }, 24);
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
            var root = canvasGo.GetComponent<RectTransform>();

            // Screen-edge effects sit under everything else.
            _damage = MakeImage(root, "Damage", MakeVignette(new Color(0.55f, 0.02f, 0.02f)), Color.white);
            Stretch(_damage.rectTransform);
            // Which side the hurt came from: a red wash down that edge of the screen.
            var sideSprite = MakeSideWash(new Color(0.6f, 0.02f, 0.02f));
            _damageLeft = MakeImage(root, "DamageLeft", sideSprite, Color.white);
            Anchor(_damageLeft.rectTransform, new Vector2(0f, 0f), new Vector2(0.42f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            _damageRight = MakeImage(root, "DamageRight", sideSprite, Color.white);
            Anchor(_damageRight.rectTransform, new Vector2(0.58f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            _damageRight.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            _damageRight.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _hideDark = MakeImage(root, "HideDark", MakeVignette(Color.black), Color.white);
            Stretch(_hideDark.rectTransform);

            var play = new GameObject("Play", typeof(RectTransform), typeof(CanvasGroup));
            play.transform.SetParent(root, false);
            Stretch((RectTransform)play.transform);
            _playGroup = play.GetComponent<CanvasGroup>();
            var playRt = (RectTransform)play.transform;

            _dot = MakeImage(playRt, "Dot", MakeDisc(), new Color(1f, 1f, 1f, 0.55f));
            Anchor(_dot.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(6f, 6f));

            _prompt = MakeText(playRt, "Prompt", 26, TextAnchor.MiddleCenter, new Color(0.95f, 0.93f, 0.88f));
            Anchor(_prompt.rectTransform, Center, Center, Center, new Vector2(0f, -64f), new Vector2(900f, 44f));

            _subtitle = MakeText(playRt, "Subtitle", 30, TextAnchor.LowerCenter, new Color(0.96f, 0.95f, 0.92f));
            Anchor(_subtitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 110f), new Vector2(1400f, 120f));

            _objective = MakeText(playRt, "Objective", 24, TextAnchor.UpperLeft, new Color(0.9f, 0.88f, 0.8f));
            Anchor(_objective.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -44f), new Vector2(900f, 40f));

            _status = MakeText(playRt, "Status", 20, TextAnchor.UpperLeft, new Color(0.75f, 0.74f, 0.7f));
            Anchor(_status.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -84f), new Vector2(900f, 34f));

            _controls = MakeText(playRt, "Controls", 20, TextAnchor.LowerCenter, new Color(0.72f, 0.71f, 0.68f));
            Anchor(_controls.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1500f, 34f));
            _controls.text = "WASD 移动　Shift 奔跑　C 蹲下　E 互动　F 手电　H 医疗包　Tab 目标　Esc 暂停";

            var ring = MakeRing();
            _ringBack = MakeImage(playRt, "SeenBack", ring, new Color(1f, 1f, 1f, 0.12f));
            Anchor(_ringBack.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(46f, 46f));
            _ringFill = MakeImage(playRt, "SeenFill", ring, Color.white);
            Anchor(_ringFill.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(46f, 46f));
            _ringFill.type = Image.Type.Filled;
            _ringFill.fillMethod = Image.FillMethod.Radial360;
            _ringFill.fillOrigin = (int)Image.Origin360.Top;
            _ringFill.fillClockwise = true;

            // The paper itself is in the player's hand; all the HUD adds is how to put it down.
            _noteHint = MakeText(root, "NoteHint", 22, TextAnchor.MiddleCenter, new Color(0.8f, 0.78f, 0.74f));
            Anchor(_noteHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(800f, 40f));

            // Fades and full-screen text sit on top.
            _fade = MakeImage(root, "Fade", null, Color.black);
            Stretch(_fade.rectTransform);
            _titleA = MakeText(root, "TitleA", 64, TextAnchor.MiddleCenter, new Color(0.92f, 0.9f, 0.85f));
            Anchor(_titleA.rectTransform, Center, Center, Center, new Vector2(0f, 30f), new Vector2(1400f, 100f));
            _titleB = MakeText(root, "TitleB", 28, TextAnchor.MiddleCenter, new Color(0.7f, 0.68f, 0.64f));
            Anchor(_titleB.rectTransform, Center, Center, Center, new Vector2(0f, -40f), new Vector2(1400f, 50f));
            _centerBig = MakeText(root, "CenterBig", 54, TextAnchor.MiddleCenter, new Color(0.93f, 0.91f, 0.86f));
            Anchor(_centerBig.rectTransform, Center, Center, Center, new Vector2(0f, 90f), new Vector2(1500f, 90f));
            _centerSmall = MakeText(root, "CenterSmall", 26, TextAnchor.UpperCenter, new Color(0.8f, 0.78f, 0.74f));
            _centerSmall.lineSpacing = 1.4f;
            Anchor(_centerSmall.rectTransform, Center, Center, Center, new Vector2(0f, -110f), new Vector2(1300f, 320f));
        }

        private static Sprite MakeSideWash(Color tint)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = 1f - (x + 0.5f) / n;
                    float fy = 1f - Mathf.Abs((y + 0.5f) / n * 2f - 1f) * 0.35f;
                    tex.SetPixel(x, y, new Color(tint.r, tint.g, tint.b, fx * fx * fy));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private Text MakeText(RectTransform parent, string name, int size, TextAnchor anchor, Color color, bool shadow = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            if (shadow)
            {
                var s = go.AddComponent<Shadow>();
                s.effectColor = new Color(0f, 0f, 0f, 0.85f);
                s.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return t;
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

        private static Sprite MakeDisc()
        {
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 6f)));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        private static Sprite MakeRing()
        {
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                    float a = Mathf.Clamp01((d - 0.78f) * 22f) * Mathf.Clamp01((0.97f - d) * 22f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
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

        private void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || Player == null) return;
            float dt = Time.unscaledDeltaTime;

            bool modal = gm.IsPaused || gm.IsEnded || gm.IsDead;
            _playGroup.alpha = Mathf.MoveTowards(_playGroup.alpha, modal ? 0f : 1f, dt * 6f);

            // Dot and prompt.
            string prompt = Interactor != null ? Interactor.PrimaryPrompt : "";
            _prompt.text = prompt;
            bool handsBusy = Player.IsHiding || gm.IsReadingNote || Player.Scripted || Player.Frozen;
            _dot.color = new Color(1f, 1f, 1f, handsBusy ? 0f : (string.IsNullOrEmpty(prompt) ? 0.35f : 0.9f));

            // Subtitles.
            if (gm.HasLine)
            {
                var line = gm.CurrentLine;
                float a = Mathf.Clamp01(gm.LineAge * 5f) * Mathf.Clamp01(gm.LineRemaining * 3f);
                // A colour tag overrides the text's own alpha, so the fade has to go into the tag too.
                string alphaHex = Mathf.RoundToInt(a * 255f).ToString("x2");
                _subtitle.text = string.IsNullOrEmpty(line.Speaker)
                    ? line.Text
                    : $"<color=#b9a57a{alphaHex}>{line.Speaker}</color>　{line.Text}";
                SetAlpha(_subtitle, a);
            }
            else
            {
                // Clear the text too: the speaker tag carries its own alpha and would linger.
                _subtitle.text = "";
                SetAlpha(_subtitle, 0f);
            }

            // Objective: on change, or while Tab is held.
            bool show = GameInput.GetObjectiveHeld() || Time.unscaledTime - gm.ObjectiveChangedAt < 7f;
            _objectiveAlpha = Mathf.MoveTowards(_objectiveAlpha, show ? 1f : 0f, dt * 2.5f);
            _objective.text = string.IsNullOrEmpty(gm.ObjectiveText) ? "" : "· " + gm.ObjectiveText;
            SetAlpha(_objective, _objectiveAlpha * 0.95f);
            _status.text = $"医疗包 ×{Player.Medkits}" + (gm.HasServiceKey ? "　档案室钥匙" : "") + (gm.HasSealNotice ? "　封楼通知" : "");
            SetAlpha(_status, GameInput.GetObjectiveHeld() ? 0.85f : 0f);
            SetAlpha(_controls, Mathf.Clamp01((gm.IntroDuration + 12f - Time.timeSinceLevelLoad) * 0.5f) * (gm.IntroProgress >= 1f ? 0.8f : 0f));

            // "Am I seen" ring: fills as the inspector works out what he is looking at.
            float det = InspectorAI.MaxDetection;
            bool alerted = InspectorAI.AnyoneAlerted;
            _ringFill.fillAmount = alerted ? 1f : det;
            Color ringColor = alerted
                ? Color.Lerp(new Color(1f, 0.15f, 0.1f), new Color(1f, 0.5f, 0.4f), Mathf.PingPong(Time.unscaledTime * 3f, 1f))
                : Color.Lerp(new Color(1f, 1f, 1f, 0.8f), new Color(1f, 0.7f, 0.2f), det);
            _ringFill.color = ringColor;
            bool ringOn = (det > 0.02f || alerted) && !Player.IsHiding;
            _ringFill.enabled = ringOn;
            _ringBack.enabled = ringOn;

            // Health lives on the screen edges, not in a bar.
            float hurt = 1f - Mathf.Clamp01(Player.Health / Player.MaxHealth);
            float pulse = hurt > 0.4f ? 0.12f * Mathf.Sin(Time.unscaledTime * 4.5f) : 0f;
            SetAlpha(_damage, Mathf.Clamp01(hurt * 0.75f + pulse * hurt + Player.LastDamageFlash * 0.8f));
            float sideFlash = Player.LastDamageFlash * Player.LastDamageFlash;
            SetAlpha(_damageLeft, sideFlash * Mathf.Clamp01(-Player.LastDamageSide) * 0.9f);
            SetAlpha(_damageRight, sideFlash * Mathf.Clamp01(Player.LastDamageSide) * 0.9f);

            // Hiding. The louvred doors and the gaps between the crate's boards are real, so
            // all the screen adds is the dark closing in once the player is shut inside.
            if (Player.IsHiding && Player.CurrentHidingSpot != null)
                _hideInCrate = Player.CurrentHidingSpot.SpotType == HidingType.WoodenCrate;
            _hideAmount = Mathf.MoveTowards(_hideAmount, Player.IsConcealed ? 1f : 0f, dt * 3f);
            SetAlpha(_hideDark, _hideAmount * (_hideInCrate ? 0.85f : 0.8f));

            // Note: only the hint, once the paper is up.
            bool hint = gm.NoteReady && !modal;
            _noteHintAlpha = Mathf.MoveTowards(_noteHintAlpha, hint ? 1f : 0f, dt * 3f);
            if (hint) _noteHint.text = gm.NoteWillBeKept ? "E　折好带走" : "E　放回去";
            SetAlpha(_noteHint, _noteHintAlpha * 0.85f);

            // Fades, title card and full-screen states.
            float fade = 0f;
            float titleAlpha = 0f;
            string big = "", small = "";
            if (gm.IntroProgress < 1f)
            {
                float p = gm.IntroProgress;
                fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, p));
                titleAlpha = Mathf.Clamp01(p * 6f) * Mathf.Clamp01((0.8f - p) * 5f);
            }
            if (gm.IsDead)
            {
                // The fall first, then the dark, then the words.
                float age = gm.DeathAge;
                fade = Mathf.SmoothStep(0f, 0.86f, Mathf.InverseLerp(0.7f, 2.2f, age));
                if (age > 2.0f)
                {
                    big = "你没能撑过这一夜";
                    small = gm.DeathReason + "\n\nR　从上一个检查点重试";
                }
            }
            else if (gm.IsEnded)
            {
                fade = gm.EndFade;
                if (gm.EndFade > 0.7f)
                {
                    int sec = Mathf.RoundToInt(gm.NightElapsed);
                    big = "第四夜结束";
                    small = "第六日 18:00 封楼。撤离名单上没有你。\n\n" +
                            $"用时 {sec / 60} 分 {sec % 60:00} 秒　　被发现 {gm.TimesSpotted} 次　　中枪 {gm.TimesShot} 次　　躲藏 {gm.TimesHid} 次\n\n" +
                            "R　重新开始　　Esc　退出";
                }
            }
            else if (gm.IsPaused)
            {
                fade = 0.6f;
                big = "已暂停";
                small = "Esc　继续　　R　从检查点重试　　Q　退出";
            }

            _fade.color = new Color(0f, 0f, 0f, fade);
            _titleA.text = gm.TitleLine;
            _titleB.text = gm.TitleSubLine;
            SetAlpha(_titleA, titleAlpha);
            SetAlpha(_titleB, titleAlpha * 0.9f);
            _centerBig.text = big;
            _centerSmall.text = small;
        }

        private static void SetAlpha(Graphic g, float a)
        {
            var c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
