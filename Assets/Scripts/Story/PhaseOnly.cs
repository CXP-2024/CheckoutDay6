using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// This object belongs to some days and not to others, and may depend on one choice
    /// as well. <see cref="PhaseDirector"/> switches it when the scene opens; chapters ask
    /// for a second look when a flag changes under the player's eyes.
    /// </summary>
    public class PhaseOnly : MonoBehaviour
    {
        public bool NightFour, DayFive, NightFive;
        /// <summary>Name of a StoryState flag this also needs, or empty. "!Name" asks for the opposite.</summary>
        public string Flag = "";

        public bool Wanted(StoryState s)
        {
            bool phase = s.Phase == StoryPhase.NightFour ? NightFour : s.Phase == StoryPhase.DayFive ? DayFive : NightFive;
            if (!phase) return false;
            if (string.IsNullOrEmpty(Flag)) return true;
            return Flag[0] == '!' ? !s.Flag(Flag.Substring(1)) : s.Flag(Flag);
        }
    }
}
