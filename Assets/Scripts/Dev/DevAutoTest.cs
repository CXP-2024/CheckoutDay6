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
    public class DevAutoTest : MonoBehaviour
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
            Application.Quit(_fails == 0 ? 0 : 3);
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
                yield return new WaitForSeconds(0.15f);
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
                Check("hiding unseen is not flagged as seen", !nearest.WasPlayerSeenEntering);
                SoundEmitter.Emit(nearest.transform.position, 40f, SoundCategory.PlayerDoorOrProp, _player.gameObject);
                t0 = Time.time;
                yield return Until(() => _inspector.SpotsChecked > checked0, 40f);
                Check("a loud noise next to a hiding spot gets that spot checked", _inspector.SpotsChecked > checked0,
                    $"{Time.time - t0:F0} s");
                yield return new WaitForSeconds(0.5f);
                Check("being found in the spot hurts and throws the player out", _player.Health < hp2 || _player.IsDead || !_player.IsHiding,
                    $"health {hp2} -> {_player.Health}");
            }
            Time.timeScale = 1f;

            // ---------------- death and retry ----------------
            if (!_player.IsDead) _player.TakeDamage(999f, "self-test");
            yield return null;
            Check("death shows the retry screen and blocks input", _gm.IsDead && _gm.InputBlocked);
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
                yield return Face(looks[1].stand, looks[1].target);
                yield return PressE();
                Check("E opens the door", dorm.IsOpen);
                yield return new WaitForSeconds(1.2f);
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

                var wardrobeSpot = dormWardrobe.GetComponent<HidingSpot>();
                yield return Face(looks[2].stand, looks[2].target);
                yield return PressE();
                Check("E hides the player and they stay hidden", _player.IsHiding && _player.CurrentHidingSpot == wardrobeSpot);
                yield return new WaitForSecondsRealtime(0.9f);
                Check("the player ends up inside the wardrobe", Vector3.Distance(_player.transform.position, wardrobeSpot.HidePoint.position) < 0.05f && !_player.IsGliding);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_inside_wardrobe.png"));
                yield return null;
                yield return null;
                yield return PressE();
                Check("E leaves the hiding spot and they stay out", !_player.IsHiding);
                yield return new WaitForSecondsRealtime(0.6f);
                Check("the player is standing in front of it again and can move",
                    Vector3.Distance(_player.transform.position, wardrobeSpot.ExitPoint.position) < 0.2f && !_player.IsGliding &&
                    _player.GetComponent<CharacterController>().enabled);

                yield return Face(looks[0].stand, looks[0].target);
                yield return PressE();
                Check("E picks up the note", _gm.IsReadingNote);
                Check("reading pauses time", _gm.IsReadingNote && Time.timeScale == 0f);
                yield return PressE();
                Check("E puts the note down and it stays down", !_gm.IsReadingNote && Time.timeScale == 1f);
                if (_gm.IsReadingNote) _gm.CloseNote();
                Check("the warning note starts the key objective", _gm.Stage == NightStage.FindKey, _gm.Stage.ToString());

                DoorInteractable archive = null;
                foreach (var d in DoorInteractable.All) if (d.Lock == DoorLock.NeedsServiceKey) archive = d;
                if (archive != null)
                {
                    archive.Interact(_player);
                    Check("the archive door stays locked without the key", !archive.IsOpen && archive.Lock == DoorLock.NeedsServiceKey);
                }
                foreach (var p in FindObjectsByType<PickupInteractable>(FindObjectsSortMode.None))
                    if (p.Item == ItemId.ServiceKey) { p.Interact(_player); break; }
                Check("picking up the key advances the objective", _gm.HasServiceKey && _gm.Stage == NightStage.FindNotice, _gm.Stage.ToString());
                if (archive != null)
                {
                    archive.Interact(_player);
                    Check("the key opens the archive door", archive.IsOpen);
                }
                foreach (var n in FindObjectsByType<NoteInteractable>(FindObjectsSortMode.None))
                    if (n.NoteId == "seal_notice") { n.Interact(_player); break; }
                yield return null;
                yield return null;
                _gm.CloseNote();
                Check("taking the notice sends the player back to the dorm", _gm.HasSealNotice && _gm.Stage == NightStage.ReturnToDorm, _gm.Stage.ToString());
                var bed = FindFirstObjectByType<BedInteractable>();
                if (bed != null) bed.Interact(_player);
                yield return new WaitForSecondsRealtime(2.5f);
                Check("lying down ends the night", _gm.IsEnded);
                ScreenCapture.CaptureScreenshot(Path.Combine(_dir, "shot_end_card.png"));
                yield return null;
                yield return null;
            }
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
