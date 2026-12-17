using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Everyone in the building who means the player harm, asked as one: the HUD, the music
    /// and the bed do not care whether it is the nurse or a guest.
    /// </summary>
    public static class Threats
    {
        public static bool AnyoneAlerted => InspectorAI.AnyoneAlerted || InfectedAI.AnyoneHunting;
        public static bool AnyoneSeesPlayer => InspectorAI.AnyoneSeesPlayer || InfectedAI.AnyoneSeesPlayer;
        public static float MaxDetection => Mathf.Max(InspectorAI.MaxDetection, InfectedAI.MaxDetection);
        public static float NearestDistance(Vector3 p) => Mathf.Min(InspectorAI.NearestDistance(p), InfectedAI.NearestDistance(p));

        public static void NotifyPlayerHid(HidingSpot spot, bool seen)
        {
            InspectorAI.NotifyPlayerHid(spot, seen);
            if (!seen) return;
            for (int i = 0; i < InfectedAI.All.Count; i++) InfectedAI.All[i].OnWatchedPlayerHide(spot);
        }
    }
}
