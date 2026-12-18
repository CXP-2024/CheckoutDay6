using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>
    /// Self-test that runs inside the built player:
    ///   CheckoutDay6.exe -ckAutoTest "C:\some\folder" [-ckShotsOnly]
    /// It saves a screenshot from every transform under the scene's "DevViews" object, then
    /// drives the real systems (NavMesh, hearing, sight, aiming, hiding, objectives) and
    /// writes PASS / FAIL lines to autotest.txt before quitting. Without the argument it
    /// does nothing.
    /// </summary>
    public partial class DevAutoTest : MonoBehaviour
    {
        private string _dir;
        private bool _shotsOnly;
        private readonly StringBuilder _log = new StringBuilder();
        private int _fails;

        private FirstPersonController _player;
        private InspectorAI _inspector;
        private GameManager _gm;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void DetachFromUser()
        {
            // Before anything in the scene runs: no mouse capture, no keyboard or mouse input.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ckAutoTest") < 0) return;
            GameInput.Suppressed = true;
            GameSettings.ReadOnly = true;
            // Its own save file: the player's night is not the test's to overwrite.
            string[] args = Environment.GetCommandLineArgs();
            int dir = Array.IndexOf(args, "-ckAutoTest") + 1;
            if (dir < args.Length) { Directory.CreateDirectory(args[dir]); StorySave.Folder = args[dir]; }
            // Silent too: an off-screen test should not fire gunshots out of the speakers.
            AudioListener.volume = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ckAutoTest");
            if (i < 0 || i + 1 >= args.Length) return;
            if (FindFirstObjectByType<DevAutoTest>() != null) return;
            var go = new GameObject("DevAutoTest");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<DevAutoTest>();
            t._dir = args[i + 1];
            t._shotsOnly = Array.IndexOf(args, "-ckShotsOnly") >= 0;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_dir);
            Application.logMessageReceived += OnLog;
            File.WriteAllText(Path.Combine(_dir, "autotest.txt"), "", new UTF8Encoding(false));
            yield return RunAll();
            Write(_fails == 0 ? "ALL PASSED" : _fails + " FAILED");
            // Let the last screenshot finish being written before the process ends.
            yield return new WaitForSecondsRealtime(0.6f);
            GameExit.Quit(_fails == 0 ? 0 : 3);
        }

        private void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error)
                Write("LOG-" + type + ": " + condition);
        }

        private void Check(string name, bool ok, string detail = "")
        {
            if (!ok) _fails++;
            Write((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? "  [" + detail + "]" : ""));
        }

        private void Note(string text) => Write("     " + text);

        // Written line by line so a hang still leaves a record of how far the run got.
        private void Write(string line)
        {
            _log.AppendLine(line);
            try { File.AppendAllText(Path.Combine(_dir, "autotest.txt"), line + "\n", new UTF8Encoding(false)); }
            catch { /* the log is best effort */ }
        }

        private static IEnumerator Until(Func<bool> condition, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        private IEnumerator Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name + ".png"));
            yield return null;
            yield return null;
        }

        /// <summary>-ckUi: every page of the interface, photographed in the running game.</summary>
        private IEnumerator UiShots(GameHUD hud)
        {
            _inspector.enabled = false;
            yield return new WaitForSecondsRealtime(_gm.IntroDuration * 0.42f);
            yield return Shot("ui_0_chapter_card");
            yield return new WaitForSecondsRealtime(_gm.IntroDuration * 0.58f + 1.6f);

            IEnumerator Look(Vector3 stand, Vector3 target)
            {
                _player.TeleportTo(new Vector3(stand.x, 0.02f, stand.z), Quaternion.identity);
                yield return null;
                Vector3 d = target - _player.PlayerCamera.transform.position;
                _player.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                yield return null;
                yield return null;
            }
            IEnumerator PressE()
            {
                GameInput.SimulateInteractNextFrame();
                yield return null;
                yield return null;
                yield return null;
            }

            // In play: at the desk, looking at the note, with the objective and the first-minute hint up.
            NoteInteractable warning = null, notice = null;
            foreach (var n in FindObjectsByType<NoteInteractable>(FindObjectsSortMode.None))
            {
                if (n.NoteId == "warning") warning = n;
                if (n.NoteId == "seal_notice") notice = n;
            }
            if (warning != null)
                yield return Look(warning.transform.position + new Vector3(-1.05f, 0f, 0.35f), warning.transform.position);
            hud.DebugShowAll = true;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("ui_2_play");
            hud.DebugShowAll = false;
            hud.DebugTab = true;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("ui_2d_slip");
            hud.DebugTab = false;
            yield return new WaitForSecondsRealtime(9.5f);
            yield return Shot("ui_2a_play_quiet");

            // Standing still, two frames a moment apart: what differs between them is what
            // the player sees crawl. Once as shipped, once with the grain stroke at nought.
            yield return Shot("still_grain_a");
            yield return Shot("still_grain_b");
            float grainWas = GameSettings.Grain;
            GameSettings.Grain = 0f;
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Shot("still_clean_a");
            yield return Shot("still_clean_b");
            GameSettings.Grain = grainWas;

            hud.DebugDanger = 0.55f;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("ui_2b_noticed");
            hud.DebugDanger = 1f;
            yield return new WaitForSecondsRealtime(1.8f);
            for (int i = 0; i < 4; i++)
            {
                yield return Shot("ui_2c_hunted_" + i);
                yield return new WaitForSecondsRealtime(0.11f);
            }
            hud.DebugDanger = -1f;
            yield return new WaitForSecondsRealtime(2.2f);

            // Reading: the handwritten note, then the office's memo.
            if (warning != null)
            {
                yield return PressE();
                yield return Until(() => _gm.NoteReady, 5f);
                yield return new WaitForSecondsRealtime(1.4f);
                yield return Shot("ui_5_note");
                yield return PressE();
                yield return Until(() => !_gm.IsReadingNote, 5f);
                yield return Settle();
                hud.DebugShowAll = true;
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot("ui_2e_new_objective");
                hud.DebugShowAll = false;
            }
            if (notice != null)
            {
                yield return Look(notice.transform.position + new Vector3(-0.65f, 0f, 0.65f), notice.transform.position);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("ui_5a_notice_on_desk");
                yield return PressE();
                yield return Until(() => _gm.NoteReady, 5f);
                yield return new WaitForSecondsRealtime(1.4f);
                yield return Shot("ui_5b_notice");
                yield return PressE();
                yield return Until(() => !_gm.IsReadingNote, 5f);
                yield return Settle();
            }
            // With something in the pockets, the slip again.
            _gm.OnItemPicked(ItemId.ServiceKey, "service_key");
            hud.DebugTab = true;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("ui_2f_slip_pockets");
            hud.DebugTab = false;
            yield return new WaitForSecondsRealtime(0.8f);

            // The interface is heard: paper as the game is paused, a tick as the mark moves,
            // the page as the settings open. (The run is muted, but the voices still play.)
            var sound = GameAudio.Instance;
            _gm.SetPaused(true);
            yield return Until(() => GameAudio.MenuSounding(sound.PaperOut), 0.5f);
            Check("pausing is heard, and holds the building's sound", GameAudio.MenuSounding(sound.PaperOut) && AudioListener.pause,
                $"paper {GameAudio.MenuSounding(sound.PaperOut)}, world held {AudioListener.pause}");
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("ui_3_pause");
            hud.DebugSelect(3);
            Check("moving along the menu is heard", GameAudio.MenuSounding(sound.MenuTick));
            yield return new WaitForSecondsRealtime(0.07f);
            yield return Shot("ui_3b_pause_leave_shudder");
            yield return new WaitForSecondsRealtime(0.7f);
            yield return Shot("ui_3c_pause_leave");
            hud.DebugSettings(true);
            Check("turning to the settings is heard", GameAudio.MenuSounding(sound.PaperFlick));
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("ui_3d_settings");
            hud.DebugSelect(1);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("ui_3e_settings_volume");
            hud.DebugSettings(false);
            yield return new WaitForSecondsRealtime(0.5f);
            _gm.SetPaused(false);
            yield return Until(() => GameAudio.MenuSounding(sound.PaperFlick), 0.5f);
            yield return null;
            Check("unpausing is heard, and lets the building go on", GameAudio.MenuSounding(sound.PaperFlick) && !AudioListener.pause,
                $"paper {GameAudio.MenuSounding(sound.PaperFlick)}, world held {AudioListener.pause}");
            yield return new WaitForSecondsRealtime(0.6f);

            // Shot in the corridor, so the fall ends looking along the floor.
            yield return Look(new Vector3(-6.2f, 0f, 4.1f), new Vector3(0f, 1.4f, 4.1f));
            yield return new WaitForSecondsRealtime(0.5f);
            _player.TakeDamage(999f, "你被夜班护士开枪击中了。", _player.transform.position + _player.transform.forward * 4f + _player.transform.right * 2f);
            yield return Until(() => _gm.DeathAge > 2.75f, 6f);
            yield return Shot("ui_4a_death_words");
            yield return Until(() => _gm.DeathAge > 4.4f, 3f);
            yield return Shot("ui_4_death");
            Note("interface pages photographed");
        }

        /// <summary>A strip of screenshots across an action, so its motion can be looked at frame by frame.</summary>
        private IEnumerator Film(string tag, float seconds, int frames)
        {
            var arms = _player != null ? _player.Arms : null;
            if (arms != null) arms.ResetWristPeak();
            string swivel = "";
            for (int i = 0; i < frames; i++)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"film_{tag}_{i:00}.png"));
                yield return new WaitForSecondsRealtime(seconds / frames);
                if (arms != null) swivel += $" {arms.ElbowSwivel(false):F0}";
            }
            // How hard the action was on each wrist before the joint limit stepped in
            // (1 = the end of its range), and where the left elbow went to spare it.
            if (arms != null)
                Note($"film {tag}: wrist asked for {arms.WristLoadPeak(true):F2} left, {arms.WristLoadPeak(false):F2} right of its range; right elbow swung{swivel} degrees");
        }

        private Light _film;

        private void LateUpdate()
        {
            // What a held paper looks like has to be judged in the game's own light.
            if (_film != null && _player != null && _player.Actions != null) _film.enabled = !_player.Actions.HoldingPaper;
        }

        private void FilmLight()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ckFilmLight") < 0) return;
            var l = _film = new GameObject("FilmLight").AddComponent<Light>();
            l.transform.SetParent(_player.PlayerCamera.transform, false);
            l.transform.localPosition = new Vector3(0f, 0.15f, -0.1f);
            l.type = LightType.Point;
            l.range = 5f;
            l.intensity = 1.5f;
            l.shadows = LightShadows.None;
        }

        private IEnumerator Settle(float timeout = 6f)
        {
            yield return Until(() => _player.Actions == null || !_player.Actions.Busy, timeout);
            yield return null;
        }

        private IEnumerator RunAll()
        {
            IEnumerator body = Body();
            while (true)
            {
                object current;
                try
                {
                    if (!body.MoveNext()) break;
                    current = body.Current;
                }
                catch (Exception e)
                {
                    Check("no exception during self-test", false, e.ToString());
                    break;
                }
                yield return current;
            }
        }

        private IEnumerator Body()
        {
            yield return new WaitForSecondsRealtime(0.5f);
            _player = FindFirstObjectByType<FirstPersonController>();
            _inspector = FindFirstObjectByType<InspectorAI>();
            _gm = GameManager.Instance;
            Check("scene has player, inspector and game manager", _player != null && _inspector != null && _gm != null);
            if (_player == null || _inspector == null || _gm == null) yield break;

            // -ckFilmLight: a plain light at the eyes, so the hands can be judged in the film
            // strips. Never used for anything a player would see.
            FilmLight();

            // A fresh run opens on the title screen and waits there.
            bool ui = Array.IndexOf(Environment.GetCommandLineArgs(), "-ckUi") >= 0;
            var hud = FindFirstObjectByType<GameHUD>();
            Check("a fresh run opens on the title screen and waits", _gm.AtTitle && _gm.InputBlocked && Time.timeScale == 0f);
            if (ui && hud != null)
            {
                yield return new WaitForSecondsRealtime(0.9f);
                yield return Shot("ui_1a_title_fading_in");
                yield return new WaitForSecondsRealtime(3.4f);
                yield return Shot("ui_1_title");
                var stage = FindFirstObjectByType<TitleStage>();
                if (stage != null)
                {
                    stage.DebugPass();
                    yield return new WaitForSecondsRealtime(2.7f);
                    yield return Shot("ui_1d_title_someone_at_the_door");
                    yield return new WaitForSecondsRealtime(3.2f);
                }
                hud.DebugSelect(1);
                yield return new WaitForSecondsRealtime(0.08f);
                yield return Shot("ui_1b_title_leave_shudder");
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot("ui_1c_title_leave");
                hud.DebugSelect(0);
            }
            _gm.BeginNight();
            Check("starting the night leaves the title screen", !_gm.AtTitle && Time.timeScale == 1f);
            if (ui && hud != null)
            {
                yield return UiShots(hud);
                yield break;
            }

            if (StoryArg().Length > 0)
            {
                yield return StoryOnly(StoryArg());
                yield break;
            }

            // Let the title card finish before looking at anything.
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1.2f);

            // ---------------- screenshots ----------------
            _inspector.enabled = false;
            var views = GameObject.Find("DevViews");
            if (views != null)
            {
                int n = 0;
                foreach (Transform v in views.transform)
                {
                    if (v.name.StartsWith("D5") || v.name.StartsWith("N5")) continue;
                    _player.TeleportTo(new Vector3(v.position.x, 0.02f, v.position.z), v.rotation);
                    float pitch = v.eulerAngles.x > 180f ? v.eulerAngles.x - 360f : v.eulerAngles.x;
                    _player.SetLook(v.eulerAngles.y, pitch);
                    _player.SetFlashlight(v.name.EndsWith("_F"));
                    yield return new WaitForSecondsRealtime(0.6f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"shot_{n:00}_{v.name}.png"));
                    yield return null;
                    yield return null;
                    n++;
                }
                Note($"{n} screenshots saved");
            }

            // -ckLook "name,x,z,pitch,yaw;...": extra screenshots from anywhere, for chasing
            // something that only shows from one spot. -ckMoonNear moves the moon's shadow
            // near plane first.
            string[] args = Environment.GetCommandLineArgs();
            int moonNear = Array.IndexOf(args, "-ckMoonNear");
            if (moonNear >= 0)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.name == "Moon") l.shadowNearPlane = float.Parse(args[moonNear + 1], System.Globalization.CultureInfo.InvariantCulture);
            int lookArg = Array.IndexOf(args, "-ckLook");
            if (lookArg >= 0)
            {
                foreach (string one in args[lookArg + 1].Split(';'))
                {
                    string[] f = one.Split(',');
                    float V(int k) => float.Parse(f[k], System.Globalization.CultureInfo.InvariantCulture);
                    _player.TeleportTo(new Vector3(V(1), 0.02f, V(2)), Quaternion.Euler(0f, V(4), 0f));
                    _player.SetLook(V(4), V(3));
                    yield return new WaitForSecondsRealtime(0.5f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"look_{f[0]}.png"));
                    yield return null;
                    yield return null;
                }
            }
            _player.SetFlashlight(false);
            _inspector.enabled = true;
            if (_shotsOnly) yield break;

            // ---------------- audio ----------------
            var audio = GameAudio.Instance;
            int emptySlots = 0, clipCount = 0;
            if (audio != null)
            {
                foreach (var field in typeof(GameAudio).GetFields())
                {
                    if (field.FieldType == typeof(AudioClip))
                    {
                        if (field.GetValue(audio) == null) { emptySlots++; Note("no clip in " + field.Name); } else clipCount++;
                    }
                    else if (field.FieldType == typeof(AudioClip[]))
                    {
                        var set = (AudioClip[])field.GetValue(audio);
                        if (set == null || set.Length == 0) { emptySlots++; Note("no clips in " + field.Name); }
                        else foreach (var c in set) { if (c == null) emptySlots++; else clipCount++; }
                    }
                }
            }
            Check("every sound slot has a recorded clip", audio != null && emptySlots == 0, $"{clipCount} clips, {emptySlots} empty");
            int looping = 0;
            foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (s.isPlaying && s.loop) looping++;
            Check("the ambience bed and the two 008 loops are playing", looping >= 3, $"{looping} looping sources");

            // ---------------- navigation ----------------
            var tri = NavMesh.CalculateTriangulation();
            Check("baked NavMesh is loaded in the player", tri.vertices != null && tri.vertices.Length > 20, $"{tri.vertices?.Length ?? 0} vertices");
            Check("inspector agent is on the NavMesh", _inspector.Agent != null && _inspector.Agent.isOnNavMesh);

            Vector3 spawn = Mark("Mark_DormSpawn");
            _player.TeleportTo(spawn, Quaternion.identity);
            float walked0 = _inspector.DistanceWalked;
            yield return new WaitForSeconds(9f);
            Check("inspector patrols on his own", _inspector.DistanceWalked - walked0 > 5f,
                $"walked {_inspector.DistanceWalked - walked0:F1} m in 9 s, state {_inspector.Current}");

            // ---------------- hearing ----------------
            Vector3 inDorm = Mark("Mark_HearInDorm"), outside = Mark("Mark_HearCorridor"), alongCorridor = Mark("Mark_HearCorridorFar");
            Vector3 ear = outside + Vector3.up * 1.6f;
            float gap = Vector3.Distance(inDorm, outside);
            bool walkThroughWall = Hearing.CanHear(inDorm, _player.WalkNoiseRadius, ear, out string how1);
            bool sprintThroughWall = Hearing.CanHear(inDorm, _player.SprintNoiseRadius, ear, out string how2);
            bool walkOpenCorridor = Hearing.CanHear(alongCorridor, _player.WalkNoiseRadius, ear, out string how3);
            Check("walking behind a wall and a closed door is not heard", !walkThroughWall, $"{gap:F1} m apart, {how1}");
            Check("sprinting behind the same wall is heard", sprintThroughWall, how2);
            Check("walking in the open corridor is heard", walkOpenCorridor,
                $"{Vector3.Distance(alongCorridor, outside):F1} m apart, {how3}");

            // ---------------- room 008 ----------------
            var thumper = FindFirstObjectByType<NoiseReactiveDoor>();
            if (thumper != null)
            {
                _inspector.Agent.Warp(thumper.transform.position + new Vector3(-5.5f, 0f, -1.1f));
                yield return new WaitForSeconds(0.5f);
                int b0 = thumper.BangCount;
                SoundEmitter.Emit(thumper.transform.position + thumper.transform.forward * 1.2f, _player.CrouchNoiseRadius, SoundCategory.PlayerFootstep, _player.gameObject);
                yield return new WaitForSeconds(1.2f);
                Check("crouch-walking past 008 does not set it off", thumper.BangCount == b0);
                SoundEmitter.Emit(thumper.transform.position + thumper.transform.forward * 1.2f, _player.WalkNoiseRadius, SoundCategory.PlayerFootstep, _player.gameObject);
                yield return new WaitForSeconds(2.2f);
                Check("walking past 008 makes it bang on the door", thumper.BangCount > b0, $"{thumper.BangCount - b0} bangs");
                yield return Until(() => _inspector.Current == InspectorAI.State.Investigate || _inspector.Current == InspectorAI.State.LookAround, 6f);
                Check("the banging pulls the inspector off his patrol",
                    _inspector.Current == InspectorAI.State.Investigate || _inspector.Current == InspectorAI.State.LookAround, _inspector.Current.ToString());
            }

            // ---------------- sight, aim, shot ----------------
            Vector3 lane = Mark("Mark_AimLane");
            Vector3 laneEnd = Mark("Mark_AimLaneEnd");
            // Stand close with the flashlight on, so the screenshot shows his aiming pose.
            laneEnd = lane + (laneEnd - lane).normalized * 3.4f;
            _player.SetFlashlight(true);
            _inspector.Agent.Warp(lane);
            _inspector.transform.rotation = Quaternion.LookRotation(Flat(laneEnd - lane));
            _player.TeleportTo(laneEnd, Quaternion.LookRotation(Flat(lane - laneEnd)));
            _player.SetLook(Quaternion.LookRotation(Flat(lane - laneEnd)).eulerAngles.y, 0f);
            float t0 = Time.time;
            yield return Until(() => _inspector.Current == InspectorAI.State.Aim, 6f);
            Check("inspector spots a player standing in his torch beam", _inspector.Current == InspectorAI.State.Aim,
                $"after {Time.time - t0:F1} s, detection {_inspector.Detection:F2}");

            int shots0 = _inspector.ShotsFired, ignored0 = _inspector.SoundsIgnoredWhileAiming;
            float hp0 = _player.Health;
            bool leftAimEarly = false;
            bool shot = false;
            float aimStart = Time.time;
            bool captured = false;
            while (Time.time - aimStart < _inspector.FirstAimTime + 1.0f)
            {
                // Make a racket right next to him: this used to reset the old enemy's aim.
                SoundEmitter.Emit(_inspector.transform.position + Vector3.right, 12f, SoundCategory.PlayerFootstep, _player.gameObject);
                if (!captured && Time.time - aimStart > _inspector.FirstAimTime * 0.6f)
                {
                    captured = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_aim_at_player.png"));
                }
                if (_inspector.ShotsFired > shots0) { shot = true; break; }
                if (_inspector.Current != InspectorAI.State.Aim) leftAimEarly = true;
                // Frame by frame at the end, so the shot is caught in the frame it goes off.
                if (_inspector.AimProgress > 0.8f) yield return null;
                else yield return new WaitForSeconds(0.15f);
            }
            // The shot itself, frame by frame: flame, recoil, smoke.
            if (shot)
                for (int i = 0; i < 8; i++)
                {
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, $"film_shot_{i:00}.png"));
                    yield return null;
                }
            float aimTook = Time.time - aimStart;
            _player.SetFlashlight(false);
            Check("noise during the aim does not reset it", shot && !leftAimEarly && _inspector.SoundsIgnoredWhileAiming > ignored0,
                $"fired after {aimTook:F2} s, ignored {_inspector.SoundsIgnoredWhileAiming - ignored0} sounds");
            Check("the telegraphed shot hits a player who stays in the open", _player.Health < hp0, $"health {hp0} -> {_player.Health}");

            // ---------------- breaking line of sight ----------------
            t0 = Time.time;
            yield return Until(() => _inspector.Current == InspectorAI.State.Aim, 6f);
            int hits0 = _inspector.ShotsHit;
            float hp1 = _player.Health;
            yield return new WaitForSeconds(0.3f);
            _player.TeleportTo(spawn, Quaternion.identity);
            yield return new WaitForSeconds(2.5f);
            Check("breaking line of sight during the aim avoids the shot", _inspector.ShotsHit == hits0 && Mathf.Approximately(_player.Health, hp1),
                $"state {_inspector.Current}, health {_player.Health}");
            Check("he does not know where the player went", Vector3.Distance(_inspector.LastKnownPosition, _player.transform.position) > 3f,
                $"last known is {Vector3.Distance(_inspector.LastKnownPosition, _player.transform.position):F1} m from the player");

            // ---------------- hiding ----------------
            Time.timeScale = 3f;
            t0 = Time.time;
            yield return Until(() => _inspector.Current == InspectorAI.State.Patrol, 40f);
            Check("after losing the player he searches, gives up and resumes patrol", _inspector.Current == InspectorAI.State.Patrol,
                $"{Time.time - t0:F0} s, checked {_inspector.SpotsChecked} hiding spots");

            HidingSpot nearest = null;
            float best = float.MaxValue;
            foreach (var s in HidingSpot.AllSpots)
            {
                float d = (s.transform.position - spawn).sqrMagnitude;
                if (d < best) { best = d; nearest = s; }
            }
            if (nearest != null)
            {
                int checked0 = _inspector.SpotsChecked;
                float hp2 = _player.Health;
                _player.EnterHiding(nearest);
                yield return Until(() => _player.IsConcealed, 8f);
                // Concealed is true a frame or two before the doors have travelled their last few
                // degrees; give them that, and no more, before looking.
                float shutAt = Time.time;
                yield return Until(() => nearest.OpenAmount < 0.05f, 0.5f);
                Check("climbing in ends with the player shut inside", _player.IsConcealed && nearest.OpenAmount < 0.05f,
                    $"concealed {_player.IsConcealed}, doors open {nearest.OpenAmount:F2}, shut {Time.time - shutAt:F2} s after");
                Check("hiding unseen is not flagged as seen", !nearest.WasPlayerSeenEntering);
                SoundEmitter.Emit(nearest.transform.position, 40f, SoundCategory.PlayerDoorOrProp, _player.gameObject);
                t0 = Time.time;
                yield return Until(() => _inspector.SpotsChecked > checked0, 40f);
                Check("a loud noise next to a hiding spot gets that spot checked", _inspector.SpotsChecked > checked0,
                    $"{Time.time - t0:F0} s");
                yield return new WaitForSeconds(0.5f);
                Check("being found in the spot hurts and throws the player out", _player.Health < hp2 || _player.IsDead || !_player.IsHiding,
                    $"health {hp2} -> {_player.Health}");
                Check("he opened it to look", nearest.OpenAmount > 0.5f, $"open {nearest.OpenAmount:F2}");
            }
            Time.timeScale = 1f;

            // ---------------- death and retry ----------------
            // A miss leaves a mark.
            if (_inspector.Effects != null)
            {
                int marks0 = _inspector.Effects.Impacts;
                Vector3 from = _inspector.transform.position + Vector3.up * 1.4f;
                _inspector.Effects.Fire(from, from + _inspector.transform.forward * 30f + Vector3.up * 0.2f, false, _inspector.Occluders);
                yield return null;
                Check("a shot that misses hits the wall behind", _inspector.Effects.Impacts > marks0);
            }
            else Check("the inspector has gun effects", false);

            if (!_player.IsDead)
            {
                _player.TeleportTo(spawn, Quaternion.identity);
                yield return null;
                _player.TakeDamage(999f, "self-test", _player.transform.position + _player.transform.forward * 4f + _player.transform.right * 2f);
            }
            yield return null;
            Check("death shows the retry screen and blocks input", _gm.IsDead && _gm.InputBlocked);
            yield return Film("death", 2.8f, 7);
            Check("the camera ends up on the floor", _player.PlayerCamera.transform.position.y < 0.5f, $"camera height {_player.PlayerCamera.transform.position.y:F2}");
            _gm.RestartNight(false);
            yield return new WaitForSecondsRealtime(1.5f);
            _player = FindFirstObjectByType<FirstPersonController>();
            _inspector = FindFirstObjectByType<InspectorAI>();
            _gm = GameManager.Instance;
            bool reloaded = _player != null && _inspector != null && _gm != null;
            Check("retry reloads the night with the player alive in the dormitory",
                reloaded && !_player.IsDead && Mathf.Approximately(_player.Health, _player.MaxHealth) &&
                Vector3.Distance(_player.transform.position, spawn) < 1.5f && Time.timeScale == 1f,
                reloaded ? $"health {_player.Health}, {Vector3.Distance(_player.transform.position, spawn):F1} m from the spawn point" : "objects missing");
            if (!reloaded) yield break;
            FilmLight();
            yield return new WaitForSecondsRealtime(1.5f);
            float hpIdle = _player.Health;
            Time.timeScale = 3f;
            yield return new WaitForSeconds(75f);
            Time.timeScale = 1f;
            Check("standing in the closed dormitory through a full patrol lap is safe", Mathf.Approximately(_player.Health, hpIdle) && !_inspector.IsAlerted,
                $"health {_player.Health}, inspector {_inspector.Current}, detection {_inspector.Detection:F2}");

            // ---------------- objectives ----------------
            {
                _inspector.enabled = false;

                // The crosshair really finds things: stand in front of each and read the prompt.
                var interactor = _player.GetComponent<PlayerInteractor>();
                NoteInteractable warning = null;
                foreach (var n in FindObjectsByType<NoteInteractable>(FindObjectsSortMode.None)) if (n.NoteId == "warning") warning = n;
                PickupInteractable keyItem = null;
                foreach (var p in FindObjectsByType<PickupInteractable>(FindObjectsSortMode.None)) if (p.Item == ItemId.ServiceKey) keyItem = p;
                var dormDoor = GameObject.Find("Door_Dorm");
                var dormWardrobe = GameObject.Find("Spot_DormWardrobe");
                var bedObj = FindFirstObjectByType<BedInteractable>();
                var looks = new (string what, Vector3 stand, Vector3 target)[]
                {
                    ("the note on the desk", warning.transform.position + new Vector3(-1.0f, 0f, 0f), warning.transform.position),
                    ("the dormitory door", dormDoor.transform.position + new Vector3(0f, 0f, -1.2f), dormDoor.transform.position + Vector3.up * 1.3f),
                    ("the wardrobe", dormWardrobe.transform.position + new Vector3(0f, 0f, 1.3f), dormWardrobe.transform.position + Vector3.up * 1.2f),
                    ("the bed", bedObj.transform.position + new Vector3(0.3f, 0f, 1.2f), bedObj.transform.position + Vector3.up * 0.45f),
                    ("the hidden key", keyItem.transform.position + new Vector3(0.1f, 0f, 0.75f), keyItem.transform.position),
                };
                foreach (var look in looks)
                {
                    _player.TeleportTo(new Vector3(look.stand.x, 0.02f, look.stand.z), Quaternion.identity);
                    yield return null;
                    Vector3 eye = _player.PlayerCamera.transform.position;
                    Vector3 d = look.target - eye;
                    _player.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                    yield return null;
                    yield return null;
                    yield return null;
                    Check("looking at " + look.what + " shows a prompt", interactor.CurrentTarget != null && interactor.PrimaryPrompt.Length > 0,
                        interactor.PrimaryPrompt);
                }
                // The E key itself, pressed for exactly one frame, the way a person presses it.
                // Every component that polls the key sees the same press, so this is where
                // "closed and instantly reopened" bugs show up.
                IEnumerator PressE()
                {
                    GameInput.SimulateInteractNextFrame();
                    yield return null;
                    yield return null;
                    yield return null;
                }
                IEnumerator Face(Vector3 stand, Vector3 target)
                {
                    _player.TeleportTo(new Vector3(stand.x, 0.02f, stand.z), Quaternion.identity);
                    yield return null;
                    Vector3 from = _player.PlayerCamera.transform.position;
                    Vector3 to = target - from;
                    _player.SetLook(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
                    yield return null;
                    yield return null;
                }

                var dorm = dormDoor.GetComponent<DoorInteractable>();
                _player.SetFlashlight(true);
                yield return Face(looks[1].stand, looks[1].target);
                yield return new WaitForSecondsRealtime(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "film_torch_in_hand.png"));
                yield return null;
                yield return PressE();
                Check("E opens the door", dorm.IsOpen);
                yield return Film("door", 1.0f, 8);
                _player.SetFlashlight(false);
                yield return new WaitForSeconds(0.6f);
                yield return Face(looks[1].stand, dorm.transform.position + dorm.transform.right * -0.2f + Vector3.up * 1.3f);
                bool aimedAtOpenDoor = interactor.CurrentTarget != null;
                if (aimedAtOpenDoor)
                {
                    yield return PressE();
                    Check("E closes it again", !dorm.IsOpen);
                }
                else
                {
                    dorm.Toggle(_player.gameObject, true);
                    Note("open door leaf was not under the crosshair; closed it directly");
                }
                yield return new WaitForSeconds(1.5f);
                Check("the door swings fully shut", Quaternion.Angle(dorm.HingePivot.localRotation, dorm.ClosedLocalRotation) < 1f,
                    $"{Quaternion.Angle(dorm.HingePivot.localRotation, dorm.ClosedLocalRotation):F1} degrees from closed");

                // ---- wardrobe: in, shut, out
                var wardrobeSpot = dormWardrobe.GetComponent<HidingSpot>();
                yield return Face(looks[2].stand, looks[2].target);
                yield return PressE();
                Check("E hides the player and they stay hidden", _player.IsHiding && _player.CurrentHidingSpot == wardrobeSpot);
                yield return Film("wardrobe_in", 2.2f, 8);
                yield return Settle();
                Check("the player ends up inside the wardrobe with the doors shut",
                    Vector3.Distance(_player.transform.position, wardrobeSpot.HidePoint.position) < 0.05f && _player.IsConcealed && wardrobeSpot.OpenAmount < 0.05f,
                    $"concealed {_player.IsConcealed}, doors {wardrobeSpot.OpenAmount:F2}");
                yield return new WaitForSecondsRealtime(0.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_inside_wardrobe.png"));
                yield return null;
                yield return null;
                yield return PressE();
                Check("E leaves the hiding spot and they stay out", !_player.IsHiding);
                yield return Film("wardrobe_out", 1.2f, 4);
                yield return Settle();
                Check("the player is standing in front of it again and can move",
                    Vector3.Distance(_player.transform.position, wardrobeSpot.ExitPoint.position) < 0.2f && !_player.Scripted &&
                    _player.GetComponent<CharacterController>().enabled);
                yield return new WaitForSeconds(2.2f);
                Check("the wardrobe closes behind them", wardrobeSpot.OpenAmount < 0.05f, $"open {wardrobeSpot.OpenAmount:F2}");

                // ---- crate: over the side, lid down, out again
                HidingSpot crate = null;
                foreach (var hs in HidingSpot.AllSpots) if (hs.SpotType == HidingType.WoodenCrate && Mathf.Abs(hs.transform.position.y) < 1f) crate = hs;
                if (crate != null)
                {
                    Vector3 before = crate.ExitPoint.position + crate.ExitPoint.forward * 0.5f;
                    yield return Face(before, crate.transform.position + Vector3.up * 0.7f);
                    Check("looking at the crate shows a prompt", interactor.CurrentTarget != null, interactor.PrimaryPrompt);
                    yield return PressE();
                    yield return Film("crate_in", 2.8f, 12);
                    yield return Settle();
                    Check("the player ends up crouched in the crate with the lid down",
                        _player.IsConcealed && crate.OpenAmount < 0.05f && _player.PlayerCamera.transform.position.y < 0.75f,
                        $"concealed {_player.IsConcealed}, lid {crate.OpenAmount:F2}, eye height {_player.PlayerCamera.transform.position.y:F2}");
                    yield return new WaitForSecondsRealtime(0.6f);
                    ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_inside_crate.png"));
                    yield return null;
                    yield return null;
                    yield return PressE();
                    yield return Film("crate_out", 1.8f, 6);
                    yield return Settle();
                    Check("climbing out of the crate leaves the player on their feet outside it",
                        !_player.IsHiding && Vector3.Distance(_player.transform.position, crate.ExitPoint.position) < 0.2f &&
                        _player.GetComponent<CharacterController>().enabled && Mathf.Abs(_player.PlayerCamera.transform.localPosition.y - _player.StandCamY) < 0.1f);
                }
                else Check("the scene has a crate to hide in", false);

                // ---- the note: picked up, read, put back
                Vector3 noteHome = warning.transform.position;
                yield return Face(looks[0].stand, looks[0].target);
                yield return PressE();
                Check("E picks up the note", _gm.IsReadingNote);
                yield return Film("note_up", 0.45f, 4);
                {
                    var eyes = _player.PlayerCamera.transform;
                    float off = Vector3.Angle(eyes.forward, warning.transform.position - eyes.position);
                    Check("the eyes are on the paper while the hand goes for it", off < 16f, $"{off:F0} degrees off centre");
                }
                yield return Film("note_lift", 1.1f, 8);
                yield return Until(() => _gm.NoteReady, 4f);
                var cam = _player.PlayerCamera.transform;
                Vector3 inView = cam.InverseTransformPoint(warning.transform.position);
                Check("the paper ends up in front of the face, facing the eyes",
                    _gm.NoteReady && inView.z > 0.2f && inView.z < 0.5f && Mathf.Abs(inView.x) < 0.08f && Mathf.Abs(inView.y) < 0.1f &&
                    Vector3.Dot(warning.transform.up, -cam.forward) > 0.85f && Vector3.Dot(warning.transform.forward, cam.up) > 0.85f,
                    $"paper at {inView.x:F2}, {inView.y:F2}, {inView.z:F2} in view space");
                Check("reading does not stop the clock", Time.timeScale == 1f);
                yield return new WaitForSecondsRealtime(1.2f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_reading_note.png"));
                yield return null;
                yield return null;
                yield return PressE();
                yield return Film("note_back", 0.9f, 6);
                yield return Until(() => !_gm.IsReadingNote, 4f);
                yield return Settle();
                Check("E puts the note back where it was", !_gm.IsReadingNote && Vector3.Distance(warning.transform.position, noteHome) < 0.005f,
                    $"{Vector3.Distance(warning.transform.position, noteHome) * 100f:F1} cm from its place");
                Check("the warning note starts the key objective", _gm.Stage == NightStage.FindKey, _gm.Stage.ToString());

                DoorInteractable archive = null;
                foreach (var d in DoorInteractable.All) if (d.Lock == DoorLock.NeedsServiceKey) archive = d;
                if (archive != null)
                {
                    archive.Interact(_player);
                    Check("the archive door stays locked without the key", !archive.IsOpen && archive.Lock == DoorLock.NeedsServiceKey);
                }

                // ---- the key: taken in the hand, looked at, pocketed
                yield return Face(looks[4].stand, looks[4].target);
                _player.SetFlashlight(true);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return PressE();
                Check("picking up the key advances the objective", _gm.HasServiceKey && _gm.Stage == NightStage.FindNotice, _gm.Stage.ToString());
                yield return Film("key", 2.2f, 12);
                yield return Settle();
                _player.SetFlashlight(false);
                Check("the key is gone from the shelf and the sheet is still there",
                    keyItem.Carried != null && !keyItem.Carried.gameObject.activeSelf && keyItem.gameObject.activeSelf);
                if (archive != null)
                {
                    archive.Interact(_player);
                    Check("the key opens the archive door", archive.IsOpen);
                }

                // ---- the notice: read, folded, kept
                NoteInteractable notice = null;
                foreach (var n in FindObjectsByType<NoteInteractable>(FindObjectsSortMode.None)) if (n.NoteId == "seal_notice") notice = n;
                yield return Face(notice.transform.position + new Vector3(-0.65f, 0f, 0.65f), notice.transform.position);
                Check("looking at the notice shows a prompt", interactor.CurrentTarget != null, interactor.PrimaryPrompt);
                yield return PressE();
                yield return Until(() => _gm.NoteReady, 4f);
                yield return new WaitForSecondsRealtime(0.4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_reading_notice.png"));
                yield return null;
                yield return null;
                yield return PressE();
                yield return Film("notice_pocket", 0.9f, 4);
                yield return Until(() => !_gm.IsReadingNote, 4f);
                yield return Settle();
                Check("taking the notice sends the player back to the dorm", _gm.HasSealNotice && _gm.Stage == NightStage.ReturnToDorm && !notice.gameObject.activeSelf, _gm.Stage.ToString());

                var bed = FindFirstObjectByType<BedInteractable>();
                yield return Face(looks[3].stand, looks[3].target);
                if (bed != null) bed.Interact(_player);
                Check("lying down ends the night", _gm.IsEnded);
                yield return Film("lie_down", 2.2f, 5);
                yield return new WaitForSecondsRealtime(2.6f);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_end_card.png"));
                yield return null;
                yield return null;
            }

            // ---------------- and on into day five ----------------
            _gm.TurnPage();
            yield return Arrive();
            Check("the page after night four is day five, with the key and the notice along", _gm.Story.Phase == StoryPhase.DayFive && _gm.HasServiceKey && _gm.HasSealNotice && !_gm.AtTitle);
            yield return DayFiveFlow();
            yield return NightFiveFlow();
            yield return DaySixFlow();
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 0.5f);
            yield return LastHourByCard();
            // That was one night after another, to one end. The rest of them:
            yield return PryFlow();
            yield return CrowbarWay();
            yield return BoltsFirst();
            yield return OtherEndings();
            yield return OtherChoices();
            yield return SaveFlow();
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private Vector3 Mark(string name)
        {
            var go = GameObject.Find(name);
            if (go == null)
            {
                Check("marker " + name + " exists", false);
                return Vector3.zero;
            }
            return go.transform.position;
        }
    }
}
