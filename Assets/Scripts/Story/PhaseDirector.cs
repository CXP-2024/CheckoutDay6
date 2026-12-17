using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheckoutDay6
{
    /// <summary>The light of one phase: the air, the grade, what is outside the windows.</summary>
    [Serializable]
    public class PhaseLook
    {
        public Color Ambient = Color.black;
        public Color Fog = Color.black;
        public float FogDensity = 0.04f;
        public VolumeProfile Grade;
        /// <summary>What the windows look out on: the dark, or fog with the sun somewhere in it.</summary>
        public Color Outside = Color.black;
        /// <summary>Or a real sky, where there is light enough to see one.</summary>
        public Material Sky;
    }

    /// <summary>
    /// Dresses the building for the phase being played, before anything else in it wakes up.
    /// There is one scene; this is the only thing that knows which day it is showing.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    public class PhaseDirector : MonoBehaviour
    {
        public static PhaseDirector Instance { get; private set; }

        /// <summary>One per StoryPhase, in order.</summary>
        public PhaseLook[] Looks;
        public SceneAtmosphere Atmosphere;
        public Volume Grade;
        public Camera PlayerCamera;

        private PhaseOnly[] _parts;

        private void Awake()
        {
            Instance = this;
            var gm = GameManager.Instance;
            if (gm == null) return;
            Show(gm.Story);
            if (gm.Story.Phase == StoryPhase.LastHour && gm.Story.AlarmOn) ApplyLook(Alarm);
            else ApplyLook(gm.Story.Phase);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Look at every part again: a choice has just changed what should be here.</summary>
        public void Refresh() => Show(GameManager.Instance.Story);

        public void Show(StoryState s)
        {
            if (_parts == null) _parts = FindObjectsByType<PhaseOnly>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var p in _parts)
            {
                if (p == null) continue;
                bool want = p.Wanted(s);
                if (p.gameObject.activeSelf != want) p.gameObject.SetActive(want);
            }
        }

        public void ApplyLook(StoryPhase phase)
        {
            if (Looks == null || (int)phase >= Looks.Length) return;
            ApplyLook(Looks[(int)phase]);
        }

        /// <summary>After this the last hour is lit by what runs on batteries.</summary>
        public PhaseLook Alarm;

        public void ApplyLook(PhaseLook look)
        {
            if (look == null) return;
            if (Atmosphere != null)
            {
                Atmosphere.Ambient = look.Ambient;
                Atmosphere.Apply();
            }
            RenderSettings.fogColor = look.Fog;
            RenderSettings.fogDensity = look.FogDensity;
            if (Grade != null && look.Grade != null) Grade.sharedProfile = look.Grade;
            if (PlayerCamera != null) Open(PlayerCamera, look);
        }

        /// <summary>What a camera sees past the last wall.</summary>
        public static void Open(Camera cam, PhaseLook look)
        {
            cam.backgroundColor = look.Outside;
            cam.clearFlags = look.Sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (look.Sky != null) RenderSettings.skybox = look.Sky;
        }
    }
}
