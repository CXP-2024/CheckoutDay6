using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>One line on the player's slip, struck through once it is done.</summary>
    public struct ChapterTask
    {
        public string Text;
        public bool Done;
        /// <summary>Not a thing to do but where it is or how: written lighter, without a dash.</summary>
        public bool IsTip;
        public ChapterTask(string text, bool done) { Text = text; Done = done; IsTip = false; }
        public static ChapterTask Tip(string text) => new ChapterTask(text, false) { IsTip = true };
    }

    /// <summary>
    /// The rules of one phase: what there is to do, what doors, people and things answer, and
    /// when it is over. The building itself knows nothing about the story; it asks the
    /// chapter that is running.
    /// </summary>
    public abstract class Chapter
    {
        protected GameManager G { get; private set; }
        protected StoryState S => G.Story;
        protected FirstPersonController P => G.Player;
        protected Talk T => Talk.Instance;
        /// <summary>Taken up where it was saved, not from the bed.</summary>
        protected bool Placed => S.HasPlace;

        public void Attach(GameManager gm) => G = gm;

        public static Chapter For(StoryPhase phase)
        {
            switch (phase)
            {
                case StoryPhase.DayFive: return new DayFive();
                case StoryPhase.NightFive: return new NightFive();
                case StoryPhase.DaySix: return new DaySix();
                case StoryPhase.LastHour: return new LastHour();
                default: return new NightFour();
            }
        }

        // ---- the card it opens on, and the corner of the frame ----
        public abstract string TitleLine { get; }
        public abstract string TitleSubLine { get; }
        public virtual string ShiftName => "夜班";
        /// <summary>The hour it starts at, in seconds since midnight.</summary>
        public abstract int ClockStart { get; }
        public virtual bool IsNight => true;
        /// <summary>What the clocks say, in seconds since midnight. They need not keep pace with the player.</summary>
        public virtual float ClockNow(float elapsed) => ClockStart + Mathf.Max(0f, elapsed);
        /// <summary>How long is left, where that matters; empty where it does not.</summary>
        public virtual string Countdown => "";
        /// <summary>How near the end is, 0..1: the HUD stops being quiet about it.</summary>
        public virtual float Urgency => 0f;
        /// <summary>Something is wrong with the player's own head, 0..1.</summary>
        public virtual float Spell => 0f;

        // ---- what to do ----
        public abstract string Objective { get; }
        public virtual List<ChapterTask> Tasks => null;

        /// <summary>Doors, lamps and people put where this phase (and this checkpoint) wants them.</summary>
        public virtual void Dress() { }
        /// <summary>The card has gone up. Say what there is to say.</summary>
        public abstract void Open(bool resumed);
        public virtual void Tick(float dt) { }

        // ---- what the building asks ----
        /// <summary>The prompt on a door, or null for the door's own.</summary>
        public virtual string DoorPrompt(DoorInteractable door) => null;
        /// <summary>True if the chapter dealt with it and the door should do nothing more.</summary>
        public virtual bool DoorUsed(DoorInteractable door) => false;
        public virtual string NpcPrompt(Npc npc) => "";
        public virtual void NpcUsed(Npc npc) { }
        public virtual string PropPrompt(StoryProp prop) => GoodsLift.Instance != null ? GoodsLift.Instance.Prompt(prop.Id) : "";
        public virtual void PropUsed(StoryProp prop) => GoodsLift.Instance?.Use(prop);
        public virtual void NoteClosed(NoteInteractable note) { }
        public virtual void ItemPicked(ItemId item) { }

        public abstract string BedPrompt { get; }
        /// <summary>The player lies down. True ends the phase.</summary>
        public abstract bool TryBed();

        // ---- the page it ends on ----
        /// <summary>What comes after; null while the story stops here.</summary>
        public abstract StoryPhase? Next { get; }
        public abstract string EndWhen { get; }
        public abstract string EndHead { get; }
        public abstract string EndLine { get; }
        public virtual string EndSheet => "静养楼　夜班交接";
        public abstract string[] EndNotes { get; }
        public virtual string[] EndLast => new[] { "接班的人：", "——没有人来。" };
        public virtual string EndHint => "天亮了";

        /// <summary>Decided in a conversation by the bed: on to the next page, lying down.</summary>
        protected void LieDownAndEnd()
        {
            if (!G.EndPhase()) return;
            foreach (var bed in Object.FindObjectsByType<BedInteractable>(FindObjectsSortMode.None))
                if (bed.Pillow != null && Vector3.Distance(bed.transform.position, P.transform.position) < 3f) { P.Actions.PlayLieDown(bed.Pillow); return; }
        }

        protected void Noise(Vector3 at, float radius) => SoundEmitter.Emit(at, radius, SoundCategory.PlayerDoorOrProp, P.gameObject);

        protected static DoorInteractable Door(string name)
        {
            foreach (var d in DoorInteractable.All) if (d != null && d.name == name) return d;
            return null;
        }

        protected static void Lock(string name, DoorLock how, string speaker = null, string message = null)
        {
            var d = Door(name);
            if (d == null) return;
            d.Lock = how;
            if (speaker != null) d.SealedSpeaker = speaker;
            if (message != null) d.SealedMessage = message;
        }

        protected static Npc Person(string id)
        {
            foreach (var n in Object.FindObjectsByType<Npc>(FindObjectsSortMode.None)) if (n.Id == id) return n;
            return null;
        }

        protected static string Until(float seconds)
        {
            int m = Mathf.Max(0, Mathf.CeilToInt(seconds / 60f));
            return m >= 60 ? (m % 60 == 0 ? $"{m / 60} 小时" : $"{m / 60} 小时 {m % 60} 分") : $"{m} 分钟";
        }

        protected string[] NightTally => new[]
        {
            $"用时 {Mathf.RoundToInt(S.Elapsed) / 60} 分 {Mathf.RoundToInt(S.Elapsed) % 60:00} 秒",
            $"被看见 {S.TimesSpotted} 次",
            $"中枪 {S.TimesShot} 次",
            $"躲起来 {S.TimesHid} 次"
        };
    }
}
