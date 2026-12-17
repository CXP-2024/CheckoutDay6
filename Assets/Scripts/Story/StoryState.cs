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
        NightFive = 2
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

        // ---- the tally on the handover slip, kept per phase ----
        public float Elapsed;
        public int TimesSpotted, TimesShot, TimesHid;

        public List<string> Consumed = new List<string>();

        public StoryState Copy() => JsonUtility.FromJson<StoryState>(JsonUtility.ToJson(this));

        /// <summary>A flag by its field name. Unknown names are a mistake in the scene, so say so.</summary>
        public bool Flag(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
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
            s.Elapsed = 0f;
            s.TimesSpotted = s.TimesShot = s.TimesHid = 0;
            return s;
        }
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
