using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// The three things a player may want to turn: how fast the view follows the mouse,
    /// how loud the building is, how much film grain the lens puts on the room (none at all at nought). Each is kept
    /// as 0..1 (the pause page draws it as a brush stroke that long) and remembered
    /// between runs.
    /// </summary>
    public static class GameSettings
    {
        private static float _look = 0.5f, _volume = 0.8f, _grain = 0.5f;
        private static bool _loaded;

        /// <summary>The self-test turns the strokes to photograph them; that must not become the player's settings.</summary>
        public static bool ReadOnly;

        public static float Look
        {
            get { Load(); return _look; }
            set { Load(); _look = Mathf.Clamp01(value); }
        }

        public static float Volume
        {
            get { Load(); return _volume; }
            set { Load(); _volume = Mathf.Clamp01(value); Apply(); }
        }

        public static float Grain
        {
            get { Load(); return _grain; }
            set { Load(); _grain = Mathf.Clamp01(value); }
        }

        /// <summary>What mouse movement is multiplied by: 1 at the middle of the stroke.</summary>
        public static float LookScale => Mathf.Lerp(0.4f, 1.6f, Look);

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _look = PlayerPrefs.GetFloat("ck.look", _look);
            _volume = PlayerPrefs.GetFloat("ck.volume", _volume);
            _grain = PlayerPrefs.GetFloat("ck.grain", _grain);
            Apply();
        }

        public static void Apply() => AudioListener.volume = _volume;

        public static void Save()
        {
            if (ReadOnly) return;
            PlayerPrefs.SetFloat("ck.look", _look);
            PlayerPrefs.SetFloat("ck.volume", _volume);
            PlayerPrefs.SetFloat("ck.grain", _grain);
            PlayerPrefs.Save();
        }
    }
}
