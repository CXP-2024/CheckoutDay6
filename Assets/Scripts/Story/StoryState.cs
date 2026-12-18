using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>One stretch of the six days. The scene is loaded afresh for each, dressed for it.</summary>
    public enum StoryPhase
    {
        NightFour = 0,
        DayFive = 1,
        NightFive = 2,
        DaySix = 3,
        /// <summary>Half past five on the sixth day, until the doors are sealed.</summary>
        LastHour = 4
    }

    /// <summary>How it ended.</summary>
    public enum Ending
    {
        None = 0,
        /// <summary>仓皇脱身: out, with nothing to show for it.</summary>
        Fled = 1,
        /// <summary>失控档案: out, with the papers.</summary>
        Exposed = 2,
        /// <summary>最后一次清醒: out, and somebody else awake to see it.</summary>
        Lucid = 3,
        /// <summary>第六日入住: not out.</summary>
        CheckedIn = 4
    }

    /// <summary>What became of the crowbar when the player did the tool-room inventory.</summary>
    public enum ToolAction
    {
        None = 0,
        Stashed = 1,
        Loud = 2
    }

    /// <summary>
    /// Everything the story remembers, across days and across runs of the game. Plain public
    /// fields, so it goes to disk and back as JSON and a scene object can ask for a flag by name.
    /// </summary>
    [Serializable]
    public class StoryState
    {
        public StoryPhase Phase = StoryPhase.NightFour;
        /// <summary>How far the night-four errand has got.</summary>
        public NightStage Stage = NightStage.ReadWarning;
        /// <summary>The opening of this phase has been seen; coming back to it is a return, not a beginning.</summary>
        public bool PhaseOpened;

        // ---- carried ----
        public bool HasServiceKey, HasSealNotice;
        public bool HasKeyring, HasBadge07, HasCrowbar, HasControlGroupFile, HasInhibitor;
        public int Medkits = 1;

        // ---- day five ----
        public bool MetButler, DrankTea, RefusedTea;
        public bool FedLin, TalkedLin, HelpedRemoveLights, KnowsCircuit;
        public bool FedZhou, TrustMrZhou;
        public bool StainWiped, WroteBlood;
        public bool Inventoried, SabotagedBreaker;
        public ToolAction Tool = ToolAction.None;

        // ---- night five ----
        public bool SawLin, ShortcutOpened, TreatmentOpened, PowerCutOnce;

        /// <summary>The treatment room's lock was bent, not merely dead; the bar came off its nail in the night.</summary>
        public bool PriedTreatment, TookBarAtNight;
        /// <summary>Times seen on every night so far. The nurse keeps count.</summary>
        public int TotalSpotted;

        // ---- day six ----
        /// <summary>The butler has been through his list.</summary>
        public bool Reckoned;
        /// <summary>What he made of it, and whether that shuts the main stairs tonight.</summary>
        public int SuspicionLevel;
        public bool FinaleLockdown;
        public bool ReturnedTool, GaveUpFile;
        public bool CheckedRegister, WroteLeave, HasFuse, LiftRepaired;
        public bool HasKey002, HasKey005, HasOfficeKey;
        public bool GaveInhibitorToMsLin, KeptInhibitor;
        /// <summary>Told which breaker feeds the front door's magnets.</summary>
        public bool KnowsFrontCircuit;
        /// <summary>The hours the day's work has eaten, on top of the minutes actually played.</summary>
        public int MinutesSpent;

        // ---- the last hour ----
        public bool HasMasterCard, OfficeOpened, GateForced, BoltsDrawn, DoorForced;
        /// <summary>How many of the front door's two bolts the bar has broken. The magnets are another matter.</summary>
        public int FrontBolts;
        public bool AlarmOn, LinHelped, UsedInhibitor, HadSpell;
        /// <summary>The state this phase opened with, as JSON: where a finished story is picked up again.</summary>
        public string Dusk = "";
        public int Ending;

        // ---- the tally on the handover slip, kept per phase ----
        public float Elapsed;
        public int TimesSpotted, TimesShot, TimesHid;

        public List<string> Consumed = new List<string>();

        // ---- where it was written down ----
        /// <summary>Where the player stood when this was saved. Without it they wake in the dormitory.</summary>
        public bool HasPlace;
        public Vector3 Place;
        public float PlaceYaw, PlacePitch;
        public bool PlaceCrouched;
        /// <summary>When it was saved, by the clock of whoever is playing: "12-18 14:05".</summary>
        public string SavedOn = "";

        public StoryState Copy() => JsonUtility.FromJson<StoryState>(JsonUtility.ToJson(this));

        /// <summary>A flag by its field name. Unknown names are a mistake in the scene, so say so.</summary>
        public bool Flag(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            int and = name.IndexOf('&');
            if (and >= 0) return Flag(name.Substring(0, and)) && Flag(name.Substring(and + 1));
            if (name[0] == '!') return !Flag(name.Substring(1));
            if (name.StartsWith("Tool:")) return Tool.ToString() == name.Substring(5);
            FieldInfo f = typeof(StoryState).GetField(name);
            if (f == null || f.FieldType != typeof(bool))
            {
                Debug.LogError("[Story] no such flag: " + name);
                return false;
            }
            return (bool)f.GetValue(this);
        }

        /// <summary>Turn the page: the pockets and the choices go along, the night's tally does not.</summary>
        public StoryState Next(StoryPhase phase)
        {
            var s = Copy();
            s.Phase = phase;
            s.PhaseOpened = false;
            s.HasPlace = false;
            s.Elapsed = 0f;
            s.TotalSpotted += s.TimesSpotted;
            s.TimesSpotted = s.TimesShot = s.TimesHid = 0;
            return s;
        }

        /// <summary>
        /// What anyone could work out by daylight from what was left lying about. Fills in, if
        /// asked, which of the traces there are.
        /// </summary>
        public int CountSuspicion(List<string> traces = null)
        {
            int n = 0;
            void Add(string what, int weight) { n += weight; traces?.Add(what); }
            if (Tool == ToolAction.Loud) Add("hook", 2);
            else if (TookBarAtNight) Add("nail", 1);
            if (PriedTreatment) Add("lock", 2);
            if (ShortcutOpened) Add("hatch", 1);
            if (WroteBlood) Add("blood", 1);
            if (RefusedTea) Add("tea", 1);
            if (TotalSpotted + TimesSpotted >= 4) Add("seen", 1);
            return n;
        }

        /// <summary>From here up the house stops pretending.</summary>
        public const int Suspected = 3;
    }

    /// <summary>
    /// The one checkpoint. It is kept in memory for a retry and on disk for tomorrow; a file
    /// that cannot be read is treated as no file at all.
    /// </summary>
    public static class StorySave
    {
        /// <summary>Set by the self-test so that it never touches the player's own save.</summary>
        public static string Folder;

        private static StoryState s_checkpoint;

        private static string FilePath => Path.Combine(string.IsNullOrEmpty(Folder) ? Application.persistentDataPath : Folder, "story.json");

        public static bool Has => s_checkpoint != null;

        public static void Commit(StoryState state)
        {
            s_checkpoint = state.Copy();
            s_checkpoint.SavedOn = DateTime.Now.ToString("MM-dd HH:mm");
            try
            {
                string temp = FilePath + ".new";
                File.WriteAllText(temp, JsonUtility.ToJson(s_checkpoint, true));
                // Written beside the old one first: losing power half-way leaves the old save whole.
                if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
                else File.Move(temp, FilePath);
            }
            catch (Exception e) { Debug.LogWarning("[Story] save not written: " + e.Message); }
        }

        /// <summary>The checkpoint, ready to be played from; null when there is none.</summary>
        public static StoryState Restore() => s_checkpoint?.Copy();

        /// <summary>The checkpoint itself, to be read and not changed: what the title screen says about it.</summary>
        public static StoryState Peek => s_checkpoint;

        /// <summary>Picks up the save of an earlier run, unless this run already has its own.</summary>
        public static void LoadFromDisk()
        {
            if (s_checkpoint != null) return;
            try
            {
                if (!File.Exists(FilePath)) return;
                var s = JsonUtility.FromJson<StoryState>(File.ReadAllText(FilePath));
                if (s != null && Enum.IsDefined(typeof(StoryPhase), s.Phase)) s_checkpoint = s;
            }
            catch (Exception e) { Debug.LogWarning("[Story] save not read: " + e.Message); }
        }

        private static string EndingsPath => Path.Combine(string.IsNullOrEmpty(Folder) ? Application.persistentDataPath : Folder, "endings.txt");

        /// <summary>The endings this player has come to, kept apart from the save: starting over does not unsee them.</summary>
        public static List<int> EndingsSeen()
        {
            var seen = new List<int>();
            try
            {
                if (File.Exists(EndingsPath))
                    foreach (string s in File.ReadAllText(EndingsPath).Split(' '))
                        if (int.TryParse(s, out int e) && e >= 1 && e <= 4 && !seen.Contains(e)) seen.Add(e);
            }
            catch (Exception e) { Debug.LogWarning("[Story] endings not read: " + e.Message); }
            return seen;
        }

        public static void MarkEnding(Ending ending)
        {
            var seen = EndingsSeen();
            if (seen.Contains((int)ending)) return;
            seen.Add((int)ending);
            try { File.WriteAllText(EndingsPath, string.Join(" ", seen)); }
            catch (Exception e) { Debug.LogWarning("[Story] endings not written: " + e.Message); }
        }

        /// <summary>Self-test: forget what is in memory, as if the game had been closed.</summary>
        public static void ForgetMemory() => s_checkpoint = null;

        public static void Clear()
        {
            s_checkpoint = null;
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch (Exception e) { Debug.LogWarning("[Story] save not removed: " + e.Message); }
        }
    }
}
