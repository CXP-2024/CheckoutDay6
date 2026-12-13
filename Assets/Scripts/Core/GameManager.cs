using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CheckoutDay6
{
    public enum NightStage
    {
        ReadWarning = 0,
        FindKey = 1,
        FindNotice = 2,
        ReturnToDorm = 3,
        Complete = 4
    }

    public enum ItemId
    {
        None,
        ServiceKey,
        Medkit
    }

    /// <summary>
    /// Runs the night-four slice: objective chain, subtitles, note reading, pause,
    /// death / retry from the last checkpoint and the end-of-night card.
    /// The HUD only reads state from here; nothing here draws anything.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public FirstPersonController Player;

        [Header("Intro")]
        public string TitleLine = "第四日 · 夜";
        public string TitleSubLine = "23:40　员工宿舍";
        public float IntroDuration = 4.5f;

        // ---- progression ----
        public NightStage Stage { get; private set; }
        public bool HasServiceKey { get; private set; }
        public bool HasSealNotice { get; private set; }
        public float ObjectiveChangedAt { get; private set; } = -100f;

        // ---- modal state ----
        public bool IsPaused { get; private set; }
        /// <summary>The title screen is up and the night has not started. Only the first load of a run shows it.</summary>
        public bool AtTitle { get; private set; }
        /// <summary>The pause page has a second page open (settings): Esc closes that, not the pause.</summary>
        [System.NonSerialized] public bool PauseSubpage;
        public bool IsReadingNote { get; private set; }
        public bool IsEnded { get; private set; }
        public bool IsDead => Player != null && Player.IsDead;
        public string DeathReason { get; private set; } = "";
        public string NoteTitle { get; private set; } = "";
        public string NoteBody { get; private set; } = "";
        public float IntroProgress => Mathf.Clamp01(_sinceStart / Mathf.Max(0.1f, IntroDuration));
        public float EndFade { get; private set; }
        /// <summary>Seconds since the player died, in real time; drives the fall, the fade and the card.</summary>
        public float DeathAge => IsDead ? Time.unscaledTime - _diedAt : 0f;
        /// <summary>The paper is up in front of the face and can be put down.</summary>
        public bool NoteReady => IsReadingNote && (Player == null || Player.Actions == null || Player.Actions.NoteReady);
        public bool NoteWillBeKept => _openNote != null && _openNote.TakenAfterRead && !IsConsumed(_openNote.PersistId);

        /// <summary>Player input (move, look, interact) is ignored while this is true.</summary>
        public bool InputBlocked => AtTitle || IsPaused || IsReadingNote || IsEnded || IsDead || _sinceStart < 1.2f;

        public bool IsNight => true;

        // ---- stats shown on the end card ----
        public float NightElapsed { get; private set; }
        public int TimesSpotted { get; private set; }
        public int TimesShot { get; private set; }
        public int TimesHid { get; set; }

        // ---- subtitles ----
        public struct Line
        {
            public string Speaker;
            public string Text;
            public float Duration;
        }

        public Line CurrentLine { get; private set; }
        public bool HasLine => _lineEndsAt > Time.unscaledTime;
        public float LineAge => Time.unscaledTime - _lineStartedAt;
        public float LineRemaining => _lineEndsAt - Time.unscaledTime;

        private readonly Queue<Line> _lines = new Queue<Line>();
        private float _lineEndsAt;
        private float _lineStartedAt;
        private float _sinceStart;
        private int _noteOpenedFrame;
        private float _diedAt;
        private NoteInteractable _openNote;
        private readonly HashSet<string> _consumed = new HashSet<string>();

        // ---- checkpoint: survives the scene reload done on retry ----
        private static bool s_hasCheckpoint;
        private static bool s_titleSeen;
        private static NightStage s_stage;
        private static bool s_key, s_notice;
        private static int s_medkits;
        private static readonly HashSet<string> s_consumed = new HashSet<string>();

        private void Awake()
        {
            Instance = this;
            GameSettings.Load();
            AtTitle = !s_titleSeen;
            Time.timeScale = AtTitle ? 0f : 1f;
            Application.runInBackground = true;

            if (s_hasCheckpoint)
            {
                Stage = s_stage;
                HasServiceKey = s_key;
                HasSealNotice = s_notice;
                foreach (var id in s_consumed) _consumed.Add(id);
            }
        }

        private void Start()
        {
            if (Player == null) Player = FindFirstObjectByType<FirstPersonController>();
            if (s_hasCheckpoint && Player != null) Player.Medkits = s_medkits;

            GameAudio.Instance?.SetNightAmbience(true);
            SetCursorLocked(!AtTitle);
            if (!AtTitle) OpenNight();
        }

        /// <summary>Leaves the title screen and starts the night.</summary>
        public void BeginNight()
        {
            if (!AtTitle) return;
            AtTitle = false;
            s_titleSeen = true;
            _sinceStart = 0f;
            Time.timeScale = 1f;
            SetCursorLocked(true);
            OpenNight();
        }

        private void OpenNight()
        {
            ObjectiveChangedAt = Time.unscaledTime + IntroDuration;

            if (!s_hasCheckpoint)
            {
                Say("广播", "各位员工，晚上好。夜间查房已经开始，请留在宿舍内。", 4.5f, IntroDuration);
                Say("广播", "祝您休息愉快。", 2.5f);
            }
            else
            {
                // Say what was kept, so nobody goes looking for something already in their pocket.
                string kept = HasSealNotice ? "封楼通知还在口袋里。"
                    : HasServiceKey ? "档案室的钥匙还在口袋里。"
                    : "外面的脚步声还在。";
                Say("", "你又回到了宿舍。" + kept, 4f, 1.5f);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            // The title screen runs itself (GameHUD); nothing in the night moves until it is left.
            if (AtTitle) return;
            _sinceStart += Time.unscaledDeltaTime;
            UpdateLines();

            if (IsEnded)
            {
                EndFade = Mathf.MoveTowards(EndFade, 1f, Time.unscaledDeltaTime * 0.6f);
                if (GameInput.GetRestartPressed()) { GameAudio.Instance?.PlayMenuConfirm(true); RestartNight(true); }
                else if (GameInput.GetPausePressed()) QuitGame();
                return;
            }

            if (IsDead)
            {
                if (DeathAge > 1.6f && GameInput.GetRestartPressed()) { GameAudio.Instance?.PlayMenuConfirm(true); RestartNight(false); }
                else if (DeathAge > 3.4f && GameInput.GetPausePressed()) { GameAudio.Instance?.PlayMenuConfirm(false); ReturnToTitle(); }
                return;
            }

            if (GameInput.GetPausePressed() && !IsReadingNote && !(IsPaused && PauseSubpage)) SetPaused(!IsPaused);
            if (IsPaused)
            {
                // On the settings page A and D turn things; nothing there restarts or quits.
                if (PauseSubpage) return;
                if (GameInput.GetRestartPressed()) { GameAudio.Instance?.PlayMenuConfirm(true); RestartNight(false); }
                else if (GameInput.GetQuitPressed()) QuitGame();
                return;
            }

            // Reading does not stop the clock: the paper is in the hand and the corridor
            // outside carries on. E or Esc puts it down.
            if (IsReadingNote && Time.frameCount > _noteOpenedFrame &&
                (GameInput.GetInteractPressed() || GameInput.GetPausePressed()))
            {
                GameInput.ConsumeInteract();
                if (Player != null && Player.Actions != null) Player.Actions.FinishNote();
                else CloseNote();
            }

            NightElapsed += Time.deltaTime;
            // Danger is what the player feels: being noticed, being hunted, or simply having
            // him close by, even through a wall.
            float near = Player != null ? Mathf.Clamp01(1f - InspectorAI.NearestDistance(Player.transform.position) / 8f) * 0.6f : 0f;
            float danger = Mathf.Max(InspectorAI.MaxDetection * 0.7f, InspectorAI.AnyoneAlerted ? 1f : 0f, near);
            GameAudio.Instance?.SetDanger(danger);
        }

        // ------------------------------------------------------------------ objectives

        public string ObjectiveText
        {
            get
            {
                switch (Stage)
                {
                    case NightStage.ReadWarning: return "看看桌上那张纸条";
                    case NightStage.FindKey: return "去布草间，找前任藏起来的备用钥匙";
                    case NightStage.FindNotice: return "用钥匙进档案室，找第六日的安排";
                    case NightStage.ReturnToDorm: return "回员工宿舍，躺回床上";
                    default: return "";
                }
            }
        }

        public void AdvanceTo(NightStage stage)
        {
            if (stage <= Stage) return;
            Stage = stage;
            ObjectiveChangedAt = Time.unscaledTime;
            SaveCheckpoint();
        }

        public bool IsConsumed(string persistId) => !string.IsNullOrEmpty(persistId) && _consumed.Contains(persistId);

        public void MarkConsumed(string persistId)
        {
            if (!string.IsNullOrEmpty(persistId)) _consumed.Add(persistId);
        }

        public void OnItemPicked(ItemId item, string persistId)
        {
            MarkConsumed(persistId);
            switch (item)
            {
                case ItemId.ServiceKey:
                    HasServiceKey = true;
                    Say("", "一把贴着“档案”标签的钥匙。", 3f);
                    AdvanceTo(NightStage.FindNotice);
                    break;
                case ItemId.Medkit:
                    if (Player != null) Player.Medkits++;
                    Say("", "拿到一个医疗包。按 H 使用。", 2.6f);
                    break;
            }
            SaveCheckpoint();
        }

        public void UseServiceKeyOn(DoorInteractable door)
        {
            GameAudio.Instance?.PlayUnlock(door.transform.position);
            Say("", "钥匙转动了。", 2f);
        }

        private void SaveCheckpoint()
        {
            s_hasCheckpoint = true;
            s_stage = Stage;
            s_key = HasServiceKey;
            s_notice = HasSealNotice;
            s_medkits = Player != null ? Player.Medkits : 1;
            s_consumed.Clear();
            foreach (var id in _consumed) s_consumed.Add(id);
        }

        public static void ClearCheckpoint()
        {
            s_hasCheckpoint = false;
            s_consumed.Clear();
        }

        // ------------------------------------------------------------------ notes

        public void OpenNote(NoteInteractable note)
        {
            if (note == null || IsReadingNote) return;
            _openNote = note;
            NoteTitle = note.Title;
            NoteBody = note.Body;
            IsReadingNote = true;
            _noteOpenedFrame = Time.frameCount;
        }

        /// <summary>The paper went back without being read through (the player was hit, say).</summary>
        public void CancelNote()
        {
            IsReadingNote = false;
            _openNote = null;
        }

        /// <summary>The paper has been read and put away: apply whatever it unlocks.</summary>
        public void CloseNote()
        {
            if (!IsReadingNote) return;
            IsReadingNote = false;
            var note = _openNote;
            _openNote = null;
            if (Player != null && Player.Actions != null) Player.Actions.OnNoteClosedExternally();
            if (note == null) return;

            switch (note.NoteId)
            {
                case "warning":
                    AdvanceTo(NightStage.FindKey);
                    break;
                case "seal_notice":
                    if (!HasSealNotice)
                    {
                        HasSealNotice = true;
                        MarkConsumed(note.PersistId);
                        AdvanceTo(NightStage.ReturnToDorm);
                        Say("", "你把通知折好，塞进了制服口袋。", 3f);
                        note.OnTaken();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ subtitles

        /// <summary>Queue a subtitle line. An empty speaker is shown as plain narration.</summary>
        public void Say(string speaker, string text, float duration = 3f, float delay = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (delay > 0f)
            {
                StartCoroutine(SayLater(speaker, text, duration, delay));
                return;
            }
            // Never let the queue lag behind the action: keep at most two pending lines.
            while (_lines.Count >= 2) _lines.Dequeue();
            _lines.Enqueue(new Line { Speaker = speaker ?? "", Text = text, Duration = duration });
        }

        /// <summary>Show a line right away, replacing whatever is on screen.</summary>
        public void SayNow(string speaker, string text, float duration = 2.5f)
        {
            _lines.Clear();
            _lineEndsAt = 0f;
            Say(speaker, text, duration);
            UpdateLines();
        }

        private System.Collections.IEnumerator SayLater(string speaker, string text, float duration, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Say(speaker, text, duration);
        }

        private void UpdateLines()
        {
            if (Time.unscaledTime < _lineEndsAt || _lines.Count == 0) return;
            CurrentLine = _lines.Dequeue();
            _lineStartedAt = Time.unscaledTime;
            _lineEndsAt = Time.unscaledTime + CurrentLine.Duration;
        }

        // ------------------------------------------------------------------ flow

        public void NotifySpotted() => TimesSpotted++;
        public void NotifyShot() => TimesShot++;

        public void OnPlayerDied(string reason)
        {
            GameAudio.Instance?.SetDanger(0f);
            DeathReason = reason;
            _diedAt = Time.unscaledTime;
            SetCursorLocked(true);
        }

        public bool TryCompleteNight()
        {
            if (Stage != NightStage.ReturnToDorm)
            {
                Say("", "现在还睡不着。", 2.2f);
                return false;
            }
            if (InspectorAI.AnyoneAlerted)
            {
                Say("", "她就在外面。现在躺下等于送死。", 2.6f);
                return false;
            }
            Stage = NightStage.Complete;
            IsEnded = true;
            ClearCheckpoint();
            return true;
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            SetCursorLocked(!paused);
        }

        public void RestartNight(bool fromScratch)
        {
            if (fromScratch) ClearCheckpoint();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Back to the title screen; the checkpoint is kept, so the night can be picked up again.</summary>
        public void ReturnToTitle()
        {
            s_titleSeen = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame() => GameExit.Quit();

        public static void SetCursorLocked(bool locked)
        {
            // An unattended self-test must never capture the mouse of whoever is at the PC.
            if (GameInput.Suppressed) locked = false;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
