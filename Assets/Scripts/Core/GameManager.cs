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
        Medkit,
        Keyring,
        Badge07,
        Crowbar,
        Inhibitor,
        Fuse,
        MasterCard
    }

    /// <summary>
    /// Runs whichever phase of the story is being played: subtitles, note reading, pause,
    /// death / retry from the last checkpoint and the page each phase ends on. What there is
    /// to do, and what things answer, is the <see cref="CheckoutDay6.Chapter"/>'s business.
    /// The HUD only reads state from here; nothing here draws anything.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public FirstPersonController Player;

        [Header("Intro")]
        public float IntroDuration = 4.5f;

        // ---- progression ----
        /// <summary>Everything the story remembers, as it is now.</summary>
        public StoryState Story { get; private set; } = new StoryState();
        public Chapter Chapter { get; private set; }
        public string TitleLine => Chapter.TitleLine;
        public string TitleSubLine => Chapter.TitleSubLine;
        public NightStage Stage => Story.Stage;
        public bool HasServiceKey => Story.HasServiceKey;
        public bool HasSealNotice => Story.HasSealNotice;
        public float ObjectiveChangedAt { get; private set; } = -100f;

        // ---- modal state ----
        public bool IsPaused { get; private set; }
        /// <summary>The title screen is up and the night has not started. Only the first load of a run shows it.</summary>
        public bool AtTitle { get; private set; }
        /// <summary>The pause page has a second page open (settings): Esc closes that, not the pause.</summary>
        [System.NonSerialized] public bool PauseSubpage;
        public bool IsReadingNote { get; private set; }
        public bool IsEnded { get; private set; }
        /// <summary>The last pictures are running; the page they lead to is not up yet.</summary>
        public bool InEnding { get; private set; }
        public bool IsOver => IsEnded || InEnding;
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
        public bool InputBlocked => AtTitle || IsPaused || IsReadingNote || IsOver || IsDead || Talk.Active || Blackout > 0.5f || _sinceStart < 1.2f;

        public bool IsNight => Chapter.IsNight;
        /// <summary>The screen dipped to black for a moment while something is done off it.</summary>
        public float Blackout { get; private set; }

        // ---- stats shown on the end card ----
        public float NightElapsed => Story.Elapsed;
        public int TimesSpotted => Story.TimesSpotted;
        public int TimesShot => Story.TimesShot;
        public int TimesHid { get => Story.TimesHid; set => Story.TimesHid = value; }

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
        private bool _resumed;

        private static bool s_titleSeen;
        /// <summary>The title was left by "go on": play from the checkpoint. Otherwise from the beginning.</summary>
        private static bool s_fromCheckpoint;

        private void Awake()
        {
            Instance = this;
            GameSettings.Load();
            AtTitle = !s_titleSeen;
            Time.timeScale = AtTitle ? 0f : 1f;
            Application.runInBackground = true;

            StorySave.LoadFromDisk();
            // The title is always filmed on the fourth night, whatever the save says.
            if (!AtTitle && s_fromCheckpoint && StorySave.Has) Story = StorySave.Restore();
            _resumed = Story.PhaseOpened;
            Chapter = Chapter.For(Story.Phase);
            Chapter.Attach(this);
        }

        private void Start()
        {
            if (Player == null) Player = FindFirstObjectByType<FirstPersonController>();
            if (Player != null) Player.Medkits = Story.Medkits;
            Chapter.Dress();
            if (!AtTitle && _resumed) TakePlace();

            GameAudio.Instance?.SetAmbience(Chapter.IsNight);
            SetCursorLocked(!AtTitle);
            if (!AtTitle) OpenNight();
        }

        /// <summary>Leaves the title screen and starts the night.</summary>
        public void BeginNight()
        {
            if (!AtTitle) return;
            AtTitle = false;
            s_titleSeen = true;
            s_fromCheckpoint = true;
            StorySave.Clear();
            _sinceStart = 0f;
            Time.timeScale = 1f;
            SetCursorLocked(true);
            OpenNight();
        }

        /// <summary>There is a night to go back to.</summary>
        public bool CanContinue => StorySave.Has;

        /// <summary>From the title: back into the story where it was left.</summary>
        public void ContinueStory()
        {
            if (!AtTitle || !StorySave.Has) return;
            s_titleSeen = true;
            s_fromCheckpoint = true;
            Reload();
        }

        private void OpenNight()
        {
            ObjectiveChangedAt = Time.unscaledTime + IntroDuration;
            Chapter.Open(_resumed);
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
                if (EndFade > 0.95f && GameInput.GetConfirmPressed()) { GameAudio.Instance?.PlayMenuConfirm(true); TurnPage(); }
                else if (GameInput.GetPausePressed()) { GameAudio.Instance?.PlayMenuConfirm(false); ReturnToTitle(); }
                return;
            }

            if (IsDead)
            {
                if (DeathAge > 1.6f && GameInput.GetRestartPressed()) { GameAudio.Instance?.PlayMenuConfirm(true); RestartNight(false); }
                else if (DeathAge > 3.4f && GameInput.GetPausePressed()) { GameAudio.Instance?.PlayMenuConfirm(false); ReturnToTitle(); }
                return;
            }

            if (InEnding)
            {
                // Seen before, or seen enough.
                if (GameInput.GetPausePressed() && EndingStage.Instance != null) EndingStage.Instance.Hurry();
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

            Story.Elapsed += Time.deltaTime;
            Chapter.Tick(Time.deltaTime);
            // Danger is what the player feels: being noticed, being hunted, or simply having
            // him close by, even through a wall.
            float near = Player != null ? Mathf.Clamp01(1f - Threats.NearestDistance(Player.transform.position) / 8f) * 0.6f : 0f;
            float danger = Mathf.Max(Threats.MaxDetection * 0.7f, Threats.AnyoneAlerted ? 1f : 0f, near);
            GameAudio.Instance?.SetDanger(danger);
        }

        // ------------------------------------------------------------------ objectives

        public string ObjectiveText => Chapter.Objective;

        /// <summary>Show the objective again: it, or the list under it, has changed.</summary>
        public void ObjectiveChanged() => ObjectiveChangedAt = Time.unscaledTime;

        public void AdvanceTo(NightStage stage)
        {
            if (stage <= Stage) return;
            Story.Stage = stage;
            ObjectiveChanged();
            Commit();
        }

        public bool IsConsumed(string persistId) => !string.IsNullOrEmpty(persistId) && Story.Consumed.Contains(persistId);

        public void MarkConsumed(string persistId)
        {
            if (!string.IsNullOrEmpty(persistId) && !Story.Consumed.Contains(persistId)) Story.Consumed.Add(persistId);
        }

        public void OnItemPicked(ItemId item, string persistId)
        {
            MarkConsumed(persistId);
            switch (item)
            {
                case ItemId.ServiceKey:
                    Story.HasServiceKey = true;
                    break;
                case ItemId.Medkit:
                    if (Player != null) Player.Medkits++;
                    Say("", "拿到一个医疗包。按 H 使用。", 2.6f);
                    break;
            }
            Chapter.ItemPicked(item);
            Commit();
        }

        public void UseServiceKeyOn(DoorInteractable door)
        {
            GameAudio.Instance?.PlayUnlock(door.transform.position);
            Say("", "钥匙转动了。", 2f);
        }

        /// <summary>This is where the player comes back to, now and after the game is closed.</summary>
        public void Commit()
        {
            if (Player != null) Story.Medkits = Player.Medkits;
            Story.PhaseOpened = true;
            s_fromCheckpoint = true;
            // Where they stand goes with it, unless standing there again would be no kindness.
            if (PlaceRefusal.Length == 0) MarkPlace();
            StorySave.Commit(Story);
            SavedAt = Time.unscaledTime;
        }

        // ------------------------------------------------------------------ saving

        /// <summary>When the save was last written, in unscaled time; far in the past if never.</summary>
        public float SavedAt { get; private set; } = -1000f;
        /// <summary>The player asked for the last one themself (the pause page says so).</summary>
        public float SavedByHandAt { get; private set; } = -1000f;

        /// <summary>Why this spot cannot be come back to; empty when it can.</summary>
        private string PlaceRefusal
        {
            get
            {
                if (Player == null || AtTitle || IsOver || IsDead) return "现在不行";
                if (Player.IsHiding) return "先从藏身的地方出来";
                if (Player.Scripted || !Player.OnGround) return "手上的事还没有做完";
                var lift = GoodsLift.Instance;
                if (lift != null && (lift.Busy || lift.PlayerIn >= 0)) return "先从货梯里出来";
                if (Threats.AnyoneAlerted || Threats.MaxDetection > 0.25f) return "有人正盯着这边";
                return "";
            }
        }

        /// <summary>Why the player cannot save by hand just now; empty when they can.</summary>
        public string SaveRefusal
        {
            get
            {
                string place = PlaceRefusal;
                if (place.Length > 0) return place;
                if (Talk.Active) return "话还没有说完";
                if (IsReadingNote) return "先把手上的纸放下";
                if (Player.Actions != null && Player.Actions.Carrying) return "手上还端着东西";
                if (Player.Actions != null && Player.Actions.Busy) return "手上的事还没有做完";
                return "";
            }
        }

        /// <summary>Asked for from the pause page: everything so far, and this very spot.</summary>
        public bool SaveHere()
        {
            if (SaveRefusal.Length > 0) return false;
            Commit();
            SavedByHandAt = Time.unscaledTime;
            GameAudio.Instance?.PlayPaper();
            return true;
        }

        private void MarkPlace()
        {
            Story.HasPlace = true;
            Story.Place = Player.transform.position;
            Story.PlaceYaw = Player.transform.eulerAngles.y;
            Story.PlacePitch = Player.Pitch;
            Story.PlaceCrouched = Player.IsCrouching;
        }

        /// <summary>
        /// Back where the save was made. The house has gone back to its rounds meanwhile, so
        /// anybody whose round begins on top of the player is started somewhere else on it.
        /// </summary>
        private void TakePlace()
        {
            if (Player == null || !Story.HasPlace) return;
            Player.TeleportTo(Story.Place + Vector3.up * 0.02f, Quaternion.Euler(0f, Story.PlaceYaw, 0f));
            Player.SetLook(Story.PlaceYaw, Story.PlacePitch);
            Player.SetCrouching(Story.PlaceCrouched);
            Vector3 p = Story.Place;
            bool Near(Vector3 q, float within) => Mathf.Abs(q.y - p.y) < 2.2f && Vector3.Distance(q, p) < within;
            foreach (var nurse in InspectorAI.All)
            {
                if (nurse == null || !nurse.isActiveAndEnabled || !Near(nurse.transform.position, 14f)) continue;
                Transform far = Farthest(nurse.PatrolPoints, p);
                if (far != null) nurse.PutAt(far.position, far.eulerAngles.y);
            }
            foreach (var guest in InfectedAI.All)
            {
                if (guest == null || !guest.isActiveAndEnabled || !Near(guest.transform.position, 9f)) continue;
                Transform far = Farthest(guest.Haunts, p);
                if (far != null) guest.PutAt(far.position);
            }
        }

        private static Transform Farthest(Transform[] points, Vector3 from)
        {
            Transform best = null;
            float most = 0f;
            if (points == null) return null;
            foreach (var t in points)
            {
                if (t == null) continue;
                // Another floor counts for a good deal more than the same distance along a corridor.
                float d = Vector3.Distance(t.position, from) + Mathf.Abs(t.position.y - from.y) * 4f;
                if (d > most) { most = d; best = t; }
            }
            return best;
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
            if (note != null) Chapter.NoteClosed(note);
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

        /// <summary>Take down whatever is on screen.</summary>
        public void ClearLine()
        {
            _lines.Clear();
            _lineEndsAt = 0f;
        }

        /// <summary>The screen dips to black, something is done, and it comes back.</summary>
        public System.Collections.IEnumerator Blink(float held, System.Action done)
        {
            while (Blackout < 1f) { Blackout = Mathf.MoveTowards(Blackout, 1f, Time.deltaTime * 3.4f); yield return null; }
            done?.Invoke();
            yield return new WaitForSeconds(held);
            while (Blackout > 0f) { Blackout = Mathf.MoveTowards(Blackout, 0f, Time.deltaTime * 2.2f); yield return null; }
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

        public void NotifySpotted() => Story.TimesSpotted++;
        public void NotifyShot() => Story.TimesShot++;

        public void OnPlayerDied(string reason)
        {
            GameAudio.Instance?.SetDanger(0f);
            DeathReason = reason;
            _diedAt = Time.unscaledTime;
            SetCursorLocked(true);
        }

        public bool TryCompleteNight()
        {
            if (Talk.Active || IsOver || !Chapter.TryBed()) return false;
            return EndPhase();
        }

        /// <summary>Over to the page this phase ends on.</summary>
        public bool EndPhase()
        {
            if (IsOver) return false;
            IsEnded = true;
            if (Player != null) Story.Medkits = Player.Medkits;
            // From here on, coming back means waking up in the next phase.
            if (Chapter.Next.HasValue) StorySave.Commit(Story.Next(Chapter.Next.Value));
            return true;
        }

        /// <summary>It is over, one way or another: a few pictures, and the page.</summary>
        public void Finish(Ending ending)
        {
            if (IsOver || IsDead) return;
            InEnding = true;
            Story.Ending = (int)ending;
            if (Player != null)
            {
                Player.Actions?.Abort();
                Player.SetFlashlight(false);
            }
            ClearLine();
            StorySave.MarkEnding(ending);
            // A finished story is picked up again at the last moment it was still open.
            if (!string.IsNullOrEmpty(Story.Dusk))
            {
                var dusk = JsonUtility.FromJson<StoryState>(Story.Dusk);
                if (dusk != null) StorySave.Commit(dusk);
            }
            GameAudio.Instance?.SetDanger(0f);
            StartCoroutine(RunEnding(ending));
        }

        private System.Collections.IEnumerator RunEnding(Ending ending)
        {
            while (Blackout < 1f) { Blackout = Mathf.MoveTowards(Blackout, 1f, Time.deltaTime * 1.1f); yield return null; }
            if (EndingStage.Instance != null) yield return EndingStage.Instance.Play(ending);
            InEnding = false;
            IsEnded = true;
            // The last picture stays up, dark, behind the page.
            EndFade = 0.8f;
            Blackout = 0f;
        }

        public void SetBlackout(float amount) => Blackout = Mathf.Clamp01(amount);

        /// <summary>On from the page a phase ends on: the next one, or the title if this is as far as it goes.</summary>
        public void TurnPage()
        {
            if (!Chapter.Next.HasValue && Story.Ending == 0) { ReturnToTitle(); return; }
            s_titleSeen = true;
            s_fromCheckpoint = true;
            Reload();
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            SetCursorLocked(!paused);
        }

        public void RestartNight(bool fromScratch)
        {
            if (fromScratch) { StorySave.Clear(); s_fromCheckpoint = false; }
            Reload();
        }

        private static void Reload()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        /// <summary>Self-test: open a given phase with a given past.</summary>
        public static void JumpTo(StoryState state)
        {
            StorySave.Commit(state);
            s_titleSeen = true;
            s_fromCheckpoint = true;
            Reload();
        }

        /// <summary>Back to the title screen; the checkpoint is kept, so the night can be picked up again.</summary>
        public void ReturnToTitle()
        {
            s_titleSeen = false;
            Reload();
        }

        /// <summary>Leaving by the pause page keeps what has been done, where that can be kept.</summary>
        public void QuitGame()
        {
            if (!AtTitle && SaveRefusal.Length == 0) Commit();
            GameExit.Quit();
        }

        public static void SetCursorLocked(bool locked)
        {
            // An unattended self-test must never capture the mouse of whoever is at the PC.
            if (GameInput.Suppressed) locked = false;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
