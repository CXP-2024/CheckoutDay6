using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// All sound in the slice, played from recorded clips (see THIRD_PARTY_ASSETS.md for
    /// where each one comes from). The clip fields are filled in by NightSliceBuilder.
    ///
    /// Besides one-shots it runs four continuous layers: the ambience bed, a heartbeat and
    /// scared breathing that rise with danger, and the odd floorboard creak somewhere out
    /// of sight while nothing is happening.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        public static GameAudio Instance { get; private set; }

        [Header("Loops")]
        public AudioClip Ambience;
        public AudioClip HeartbeatSlow;
        public AudioClip HeartbeatFast;

        [Header("Player")]
        public AudioClip[] Steps;
        public AudioClip[] Breaths;
        public AudioClip[] Hurt;
        public AudioClip SwitchOn, SwitchOff;
        public AudioClip PageTurn;
        public AudioClip PickupKeys, PickupItem;
        public AudioClip HideIn;

        [Header("Doors and furniture")]
        public AudioClip DoorOpen;
        public AudioClip DoorClose;
        public AudioClip DoorCreakOpen, DoorCreakClose;
        public AudioClip DoorRattle;
        public AudioClip Unlock;
        public AudioClip DrawerSlam;

        [Header("Inspector")]
        public AudioClip[] BootSteps;
        public AudioClip[] Gunshots;
        public AudioClip GunCock;

        [Header("Room 008")]
        public AudioClip[] DoorPound;
        public AudioClip[] Growls;

        [Header("Guests, by night")]
        public AudioClip[] InfectedIdle;
        public AudioClip[] InfectedHunt;
        public AudioClip[] Screams;
        public AudioClip[] BareSteps;
        public AudioClip Weeping;
        public AudioClip BodyFall;

        [Header("Work")]
        public AudioClip KnockWood;
        public AudioClip[] TraySounds;
        public AudioClip CupDown;
        public AudioClip Bulb;
        public AudioClip Cloth;
        public AudioClip[] MetalHits;
        public AudioClip[] WoodCracks;
        public AudioClip Ladder;

        [Header("Circuit two")]
        public AudioClip PowerOff;
        public AudioClip BreakerClack;
        public AudioClip Kettle;

        [Header("The lift, the hall, the front door")]
        public AudioClip LiftDoor;
        public AudioClip LiftRide, LiftBell, DeskBell;
        public AudioClip LockBuzz, Bolts, ReaderNo;
        public AudioClip FrontDoor, Chain, ShutterSlam, PhoneRing;
        public AudioClip Alarm;
        public AudioClip RunBreath;
        public AudioClip[] Gravel, GlassBreaks, Crashes;

        [Header("Day")]
        public AudioClip DayAmbience;

        [Header("House")]
        public AudioClip[] FloorCreaks;
        /// <summary>Something hard hitting wood or plaster: a bullet in the wall, a lid dropping, a body.</summary>
        public AudioClip[] Impacts;

        [Header("Interface")]
        public AudioClip MenuTick;
        public AudioClip MenuConfirm;
        public AudioClip MenuLatch;
        public AudioClip PaperOut;
        public AudioClip PaperFlick;

        [Header("Levels")]
        [Range(0f, 1f)] public float AmbienceVolume = 0.32f;
        [Range(0f, 1f)] public float HeartbeatVolume = 0.75f;
        [Range(0f, 1f)] public float BreathVolume = 0.45f;
        [Range(0f, 1f)] public float CreakVolume = 0.55f;

        private AudioSource _ui, _ambience, _heart, _breath;
        private Transform _listener;
        private float _danger;
        private float _nextBreathAt;
        private float _nextCreakAt;
        private int _lastStep = -1, _lastBoot = -1, _lastGravel = -1;
        private float _stun;
        private AudioLowPassFilter _lowPass;
        private float _bed, _duck = 1f;

        // The interface's own voices. They are not part of the building: they outlive a
        // scene load (so "back to the checkpoint" is heard through the reload), keep
        // sounding while the world is held, and are not muffled with it.
        private static AudioSource[] s_menu;
        private static int s_menuNext;
        private static float s_lastTick = -1f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            _ui = NewSource(false, 1f);
            _ambience = NewSource(true, 0f);
            _ambience.ignoreListenerPause = true;
            _heart = NewSource(true, 0f);
            _breath = NewSource(false, 1f);
            _nextCreakAt = Time.time + Random.Range(25f, 45f);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            AudioListener.pause = false;
        }

        private AudioSource NewSource(bool loop, float volume)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            s.loop = loop;
            s.volume = volume;
            return s;
        }

        // ------------------------------------------------------------------ continuous layers

        public void SetAmbience(bool night)
        {
            var bed = night || DayAmbience == null ? Ambience : DayAmbience;
            if (_ambience == null || bed == null) return;
            if (_ambience.clip != bed || !_ambience.isPlaying)
            {
                _ambience.clip = bed;
                _ambience.volume = _bed = 0f;
                _ambience.Play();
            }
        }

        /// <summary>0 = calm, 1 = being aimed at. Drives the heartbeat and the breathing.</summary>
        public void SetDanger(float danger01) => _danger = Mathf.Clamp01(danger01);

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            // Paused, the building stops mid-sound and picks up where it left off: steps,
            // shots, the heartbeat. Only its air stays in the room, turned well down, so the
            // pause page is not dead silence.
            bool held = GameManager.Instance != null && GameManager.Instance.IsPaused;
            if (AudioListener.pause != held) AudioListener.pause = held;
            _duck = Mathf.MoveTowards(_duck, held ? 0.4f : 1f, dt * 1.6f);
            if (_ambience.isPlaying)
            {
                _bed = Mathf.MoveTowards(_bed, AmbienceVolume, dt * 0.15f);
                _ambience.volume = _bed * _duck;
            }

            UpdateStun(dt);

            // Heartbeat: slow loop when uneasy, fast loop when hunted.
            AudioClip wanted = _danger > 0.7f ? HeartbeatFast : HeartbeatSlow;
            float target = _danger < 0.12f ? 0f : Mathf.Lerp(0.2f, 1f, _danger) * HeartbeatVolume;
            if (wanted != null)
            {
                if (_heart.clip != wanted && (target > 0f || !_heart.isPlaying))
                {
                    _heart.clip = wanted;
                    if (target > 0f) _heart.Play();
                }
                if (target > 0f && !_heart.isPlaying) _heart.Play();
                _heart.volume = Mathf.MoveTowards(_heart.volume, target, dt * 0.9f);
                if (target <= 0f && _heart.volume <= 0.001f && _heart.isPlaying) _heart.Stop();
            }

            // Breathing: only when it is really bad.
            if (_danger > 0.55f && Time.time >= _nextBreathAt && Breaths != null && Breaths.Length > 0 && Time.timeScale > 0f)
            {
                var clip = Breaths[Random.Range(0, Breaths.Length)];
                if (clip != null)
                {
                    _breath.pitch = Random.Range(0.95f, 1.05f);
                    _breath.PlayOneShot(clip, BreathVolume * Mathf.InverseLerp(0.4f, 1f, _danger));
                    _nextBreathAt = Time.time + clip.length + Random.Range(0.15f, 0.7f);
                }
            }

            // A floorboard settling somewhere nearby, now and then, while nothing is going on.
            if (Time.time >= _nextCreakAt && Time.timeScale > 0f)
            {
                _nextCreakAt = Time.time + Random.Range(22f, 50f);
                if (_danger < 0.2f && FloorCreaks != null && FloorCreaks.Length > 0)
                {
                    if (_listener == null)
                    {
                        var l = FindFirstObjectByType<AudioListener>();
                        if (l != null) _listener = l.transform;
                    }
                    if (_listener != null)
                    {
                        Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(5f, 9f);
                        Vector3 pos = _listener.position + new Vector3(dir.x, Random.Range(-1.2f, 1.0f), dir.y);
                        PlayAt(FloorCreaks[Random.Range(0, FloorCreaks.Length)], pos, CreakVolume, 0.1f, 16f);
                    }
                }
            }
        }

        /// <summary>
        /// A gunshot wound or a blow to the head: everything goes dull and far away, then comes
        /// back over a couple of seconds. Done with a low-pass on the listener, no added tone.
        /// </summary>
        public void Stun(float strength) => _stun = Mathf.Max(_stun, Mathf.Clamp01(strength));

        /// <summary>Holds the world muffled, for being shut in a box or lying on the floor.</summary>
        public float Muffle { get; set; }

        private void UpdateStun(float dt)
        {
            _stun = Mathf.MoveTowards(_stun, 0f, dt * 0.42f);
            float amount = Mathf.Max(_stun, Muffle);
            if (amount <= 0.001f && _lowPass == null) return;
            if (_lowPass == null)
            {
                var l = FindFirstObjectByType<AudioListener>();
                if (l == null) return;
                _lowPass = l.gameObject.GetComponent<AudioLowPassFilter>();
                if (_lowPass == null) _lowPass = l.gameObject.AddComponent<AudioLowPassFilter>();
            }
            // Perceptually even sweep between open (22 kHz) and under a pillow (600 Hz).
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(600f), Mathf.SmoothStep(0f, 1f, amount)));
            _lowPass.cutoffFrequency = Mathf.Lerp(_lowPass.cutoffFrequency, cutoff, dt * 10f);
            _lowPass.enabled = _lowPass.cutoffFrequency < 21000f;
        }

        // ------------------------------------------------------------------ one-shots

        public void PlayAt(AudioClip clip, Vector3 pos, float volume = 0.7f, float pitchJitter = 0.06f, float maxDist = 22f, float pitch = 1f)
        {
            if (clip == null) return;
            var go = new GameObject("SFX");
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1f;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.2f;
            src.maxDistance = maxDist;
            src.volume = volume;
            src.pitch = pitch * (1f + Random.Range(-pitchJitter, pitchJitter));
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.3f, src.pitch) + 0.2f);
        }

        private static AudioClip Pick(AudioClip[] set, ref int last)
        {
            if (set == null || set.Length == 0) return null;
            int i = Random.Range(0, set.Length);
            if (set.Length > 1 && i == last) i = (i + 1) % set.Length;
            last = i;
            return set[i];
        }

        private void Ui(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            _ui.pitch = pitch;
            _ui.PlayOneShot(clip, volume);
        }

        /// <summary>Player footstep. Carpet in the corridor swallows most of it.</summary>
        public void PlayFootstep(Vector3 pos, bool sprint, bool crouch)
        {
            bool known = Physics.Raycast(pos + Vector3.up * 0.3f, Vector3.down, out var hit, 1f, 1, QueryTriggerInteraction.Ignore);
            bool outside = known && hit.collider.name.StartsWith("Ground_");
            var clip = outside && Gravel != null && Gravel.Length > 0 ? Pick(Gravel, ref _lastGravel) : Pick(Steps, ref _lastStep);
            if (clip == null) return;
            bool carpet = known && hit.collider.name.StartsWith("Floor_Corridor");
            float volume = sprint ? 0.75f : (crouch ? 0.12f : 0.38f);
            float pitch = sprint ? 1.05f : 0.95f;
            if (carpet)
            {
                volume *= 0.55f;
                pitch *= 0.8f;
            }
            Ui(clip, volume, pitch * Random.Range(0.94f, 1.06f));
        }

        public void PlayHeavyStep(Vector3 pos, float volume = 0.6f)
        {
            // The night nurse wears ward shoes, not boots: the same recordings, not pitched down.
            PlayAt(Pick(BootSteps, ref _lastBoot), pos, volume, 0.06f, 24f, 1.02f);
        }

        public void PlayDoor(Vector3 pos, bool quiet, bool closing)
        {
            if (quiet) PlayAt(closing ? DoorCreakClose : DoorCreakOpen, pos, 0.3f, 0.05f, 9f);
            else PlayAt(closing ? DoorClose : DoorOpen, pos, 0.85f, 0.06f, 22f);
        }

        public void PlayRattle(Vector3 pos) => PlayAt(DoorRattle, pos, 0.8f, 0.05f, 16f);
        public void PlayUnlock(Vector3 pos) => PlayAt(Unlock, pos, 0.8f, 0.03f, 14f);
        public void PlayHide(Vector3 pos) => PlayAt(HideIn, pos, 0.65f, 0.06f, 14f);
        public void PlaySpotCheck(Vector3 pos) => PlayAt(DoorCreakOpen, pos, 0.9f, 0.05f, 18f, 1.15f);
        public void PlayDrawerSlam(Vector3 pos) => PlayAt(DrawerSlam, pos, 1f, 0.03f, 26f, 0.9f);

        public void PlayImpact(Vector3 pos, float volume = 0.8f, float pitch = 1f)
        {
            if (Impacts == null || Impacts.Length == 0) return;
            PlayAt(Impacts[Random.Range(0, Impacts.Length)], pos, volume, 0.08f, 24f, pitch);
        }

        /// <summary>Wardrobe doors and crate lids: a short creak, softer and higher than a room door.</summary>
        public void PlayFurniture(Vector3 pos, bool closing, float volume = 0.4f)
        {
            PlayAt(closing ? DoorCreakClose : DoorCreakOpen, pos, volume, 0.08f, 10f, 1.3f);
        }

        // ------------------------------------------------------------------ guests, work, the power

        private AudioClip Any(AudioClip[] set) => set == null || set.Length == 0 ? null : set[Random.Range(0, set.Length)];

        public void PlayInfected(Vector3 pos, bool hunting) =>
            PlayAt(Any(hunting ? InfectedHunt : InfectedIdle), pos, hunting ? 0.95f : 0.6f, 0.08f, hunting ? 22f : 13f);
        public void PlayScream(Vector3 pos) => PlayAt(Any(Screams), pos, 1f, 0.05f, 34f);
        public void PlayBareStep(Vector3 pos, bool running) => PlayAt(Any(BareSteps), pos, running ? 0.7f : 0.38f, 0.1f, running ? 18f : 10f);
        public void PlayFall(Vector3 pos) => PlayAt(BodyFall, pos, 0.9f, 0.05f, 20f);
        public void PlayHurtAt(Vector3 pos) => PlayAt(Any(Hurt), pos, 0.8f, 0.05f, 18f);

        /// <summary>Somebody crying on the floor, for as long as they stay there.</summary>
        public void PlayWeeping(Transform who, float seconds)
        {
            if (Weeping == null || who == null) return;
            var go = new GameObject("Weeping");
            go.transform.SetParent(who, false);
            go.transform.localPosition = Vector3.up * 0.7f;
            var s = go.AddComponent<AudioSource>();
            s.clip = Weeping;
            s.loop = true;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1f;
            s.maxDistance = 14f;
            s.volume = 0.7f;
            s.PlayDelayed(0.8f);
            Destroy(go, Mathf.Max(1f, seconds));
        }

        public void PlayKnock(Vector3 pos, float volume) => PlayAt(KnockWood, pos, volume, 0.05f, 14f);
        public void PlayTray(Vector3 pos) => PlayAt(Any(TraySounds), pos, 0.6f, 0.05f, 10f);
        public void PlayCup(Vector3 pos) => PlayAt(CupDown, pos, 0.7f, 0.03f, 10f);
        public void PlayBulb(Vector3 pos) => PlayAt(Bulb, pos, 0.8f, 0.06f, 10f);
        public void PlayTwist(Vector3 pos) => PlayAt(Bulb, pos, 0.25f, 0.12f, 8f, 1.5f);
        public void PlayCloth(Vector3 pos) => PlayAt(Cloth, pos, 0.5f, 0.1f, 8f);
        public void PlayWipe(Vector3 pos) => PlayAt(Cloth, pos, 0.4f, 0.16f, 8f, 1.25f);
        public void PlaySlide(Vector3 pos) => PlayAt(PageTurn, pos, 0.5f, 0.02f, 9f, 0.7f);
        public void PlayMetal(Vector3 pos) => PlayAt(Any(MetalHits), pos, 0.75f, 0.06f, 18f);
        public void PlayLadder() => Ui(Ladder, 0.7f);

        /// <summary>0 = the bar goes in, 1 = it strains, 2 = it gives.</summary>
        public void PlayPry(Vector3 pos, int step)
        {
            if (step == 0) PlayAt(Any(MetalHits), pos, 0.5f, 0.06f, 14f);
            else if (step == 1) PlayAt(Any(FloorCreaks), pos, 0.8f, 0.1f, 14f, 1.3f);
            else { PlayAt(Any(WoodCracks), pos, 1f, 0.05f, 30f, 0.85f); PlayAt(Any(MetalHits), pos, 0.9f, 0.05f, 26f, 0.8f); }
        }

        /// <summary>The whole floor going quiet, and the breaker that did it.</summary>
        public void PlayPowerDown(Vector3 box)
        {
            PlayAt(BreakerClack, box, 1f, 0.02f, 24f);
            Ui(PowerOff, 0.75f);
        }

        public void PlayPowerUp(Vector3 box)
        {
            PlayAt(BreakerClack, box, 1f, 0.02f, 24f);
            Ui(SwitchOn, 0.5f, 0.6f);
        }

        public void PlayKettle(Vector3 pos) => PlayAt(Kettle, pos, 0.9f, 0f, 14f);

        // ------------------------------------------------------------------ the lift and the front door

        public void PlayLiftDoor(Vector3 pos) => PlayAt(LiftDoor, pos, 0.8f, 0.03f, 20f);
        public void PlayLiftBell(Vector3 pos) => PlayAt(LiftBell, pos, 0.6f, 0f, 18f);

        /// <summary>The motor, for as long as it runs: all round whoever is in the cabin, behind a wall for anyone else.</summary>
        public void PlayLiftRide(Vector3 pos, float seconds, bool inside)
        {
            if (LiftRide == null) return;
            var go = new GameObject("LiftRide");
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.clip = LiftRide;
            s.loop = true;
            s.spatialBlend = inside ? 0f : 1f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = 22f;
            s.volume = inside ? 0.55f : 0.8f;
            s.Play();
            Destroy(go, seconds);
        }

        public void PlaySwitch(Vector3 pos) => PlayAt(SwitchOn, pos, 0.7f, 0.04f, 12f, 0.8f);
        public void PlayPhone(Vector3 pos) => PlayAt(PhoneRing, pos, 0.75f, 0f, 16f);
        public void PlayLockBuzz(Vector3 pos) => PlayAt(LockBuzz, pos, 0.8f, 0f, 16f);
        public void PlayReaderNo(Vector3 pos) => PlayAt(ReaderNo, pos, 0.6f, 0f, 10f);
        public void PlayBolts(Vector3 pos) => PlayAt(Bolts, pos, 1f, 0f, 34f);
        public void PlayFrontDoor(Vector3 pos) => PlayAt(FrontDoor, pos, 1f, 0.02f, 34f, 0.9f);
        public void PlayChain(Vector3 pos) => PlayAt(Chain, pos, 0.9f, 0.04f, 22f);
        public void PlayShutter(Vector3 pos) => PlayAt(ShutterSlam, pos, 1f, 0.02f, 40f);
        public void PlayGlassBreak(Vector3 pos) => PlayAt(Any(GlassBreaks), pos, 1f, 0.05f, 60f, 0.8f);
        public void PlayCrash(Vector3 pos) => PlayAt(Any(Crashes), pos, 1f, 0.06f, 60f, 0.9f);
        /// <summary>The player's own lungs.</summary>
        public void PlayRunBreath(float volume) => Ui(RunBreath, volume);

        private AudioSource _alarm;

        /// <summary>The house alarm: in every corridor at once, and not loud enough to hide anything.</summary>
        public void SetAlarm(bool on)
        {
            if (!on) { if (_alarm != null) _alarm.Stop(); return; }
            if (Alarm == null) return;
            if (_alarm == null) { _alarm = NewSource(true, 0.16f); _alarm.clip = Alarm; }
            if (!_alarm.isPlaying) _alarm.Play();
        }

        /// <summary>Everything that belongs to the building stops; what comes next has its own sound.</summary>
        public void Hush()
        {
            SetAlarm(false);
            SetDanger(0f);
            AmbienceVolume = 0f;
            _heart.Stop();
            _breath.Stop();
        }

        // ------------------------------------------------------------------ interface

        private static void Menu(AudioClip clip, float volume, float pitch = 1f)
        {
            if (clip == null) return;
            if (s_menu == null || s_menu[0] == null)
            {
                var go = new GameObject("MenuSound");
                DontDestroyOnLoad(go);
                s_menu = new AudioSource[4];
                for (int i = 0; i < s_menu.Length; i++)
                {
                    var s = s_menu[i] = go.AddComponent<AudioSource>();
                    s.spatialBlend = 0f;
                    s.playOnAwake = false;
                    s.ignoreListenerPause = true;
                    s.bypassListenerEffects = true;
                    s.bypassReverbZones = true;
                }
            }
            // One voice each, in turn: a tick must not bend the pitch of the paper still sounding.
            var src = s_menu[s_menuNext];
            s_menuNext = (s_menuNext + 1) % s_menu.Length;
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.Play();
        }

        /// <summary>For the self-test: is this interface sound playing at this moment?</summary>
        public static bool MenuSounding(AudioClip clip)
        {
            if (clip == null || s_menu == null) return false;
            foreach (var s in s_menu)
                if (s != null && s.clip == clip && s.isPlaying) return true;
            return false;
        }

        /// <summary>The mark moving to another line. Sweeping the mouse down a menu gives a few ticks, not a rattle.</summary>
        public void PlayMenuMove()
        {
            if (Time.unscaledTime - s_lastTick < 0.05f) return;
            s_lastTick = Time.unscaledTime;
            Menu(MenuTick, 0.3f, Random.Range(0.84f, 0.9f));
        }

        /// <summary>One notch of a setting, a little higher the further along the stroke is.</summary>
        public void PlayMenuDial(float value01) => Menu(MenuTick, 0.32f, Mathf.Lerp(0.8f, 1.2f, value01));

        /// <summary>A line chosen. Those that throw something away (the night so far, the game) close like a bolt.</summary>
        public void PlayMenuConfirm(bool final)
        {
            if (final) Menu(MenuLatch, 0.55f, 0.92f);
            else Menu(MenuConfirm, 0.42f, 0.86f);
        }

        /// <summary>The slip coming out as the game is paused, and going back.</summary>
        public void PlayPause(bool open) => Menu(open ? PaperOut : PaperFlick, open ? 0.7f : 0.5f, open ? 1f : 1.1f);

        /// <summary>Turning to the settings and back.</summary>
        public void PlayPage() => Menu(PaperFlick, 0.45f, 1.28f);

        public void PlayFlashlight(bool on) => Ui(on ? SwitchOn : SwitchOff, 0.5f);
        public void PlayPaper() => Ui(PageTurn, 0.8f);
        public void PlayHeal() => Ui(PickupItem, 0.7f, 0.9f);
        public void PlayPickup(ItemId item) => Ui(item == ItemId.ServiceKey || item == ItemId.Keyring ? PickupKeys : PickupItem, 0.8f);

        public void PlayHurt()
        {
            if (Hurt == null || Hurt.Length == 0) return;
            Ui(Hurt[Random.Range(0, Hurt.Length)], 0.9f);
            // A sharp breath right after the hit.
            _nextBreathAt = Time.time + 0.25f;
        }

        public void PlayGunCock(Vector3 pos) => PlayAt(GunCock, pos, 0.9f, 0.02f, 26f);

        public void PlayGunshot(Vector3 pos)
        {
            if (Gunshots == null || Gunshots.Length == 0) return;
            PlayAt(Gunshots[Random.Range(0, Gunshots.Length)], pos, 1f, 0.03f, 70f);
        }

        /// <summary>Something heavy hitting the inside of a door.</summary>
        public void PlayBang(Vector3 pos)
        {
            if (DoorPound == null || DoorPound.Length == 0) return;
            PlayAt(DoorPound[Random.Range(0, DoorPound.Length)], pos, 1f, 0.08f, 34f, 0.55f);
        }

        public void PlayGrowl(Vector3 pos)
        {
            if (Growls == null || Growls.Length == 0) return;
            PlayAt(Growls[Random.Range(0, Growls.Length)], pos, 0.55f, 0.08f, 12f, 0.85f);
        }
    }
}
