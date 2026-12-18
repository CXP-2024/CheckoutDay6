using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// The second half of the self-test: day five and night five, played through the real
    /// crosshair, the real E key and the real save file. Runs after the night-four checks, or
    /// on its own with
    ///   -ckStory day | night | pry | shots
    /// </summary>
    public partial class DevAutoTest
    {
        private static string StoryArg()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-ckStory");
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : "";
        }

        private static StoryState Past(StoryPhase phase)
        {
            var s = new StoryState { Phase = phase, Stage = NightStage.Complete, HasServiceKey = true, HasSealNotice = true };
            if (phase < StoryPhase.NightFive) return s;
            s.HasKeyring = s.MetButler = s.FedLin = s.TalkedLin = s.HelpedRemoveLights = s.KnowsCircuit = true;
            s.FedZhou = s.TrustMrZhou = s.StainWiped = s.Inventoried = s.SabotagedBreaker = s.RefusedTea = true;
            s.Tool = ToolAction.Stashed;
            if (phase == StoryPhase.NightFive) return s;
            s.SawLin = s.TreatmentOpened = s.PowerCutOnce = s.HasControlGroupFile = s.HasInhibitor = s.WroteBlood = true;
            if (phase == StoryPhase.DaySix) return s;
            s.Reckoned = s.CheckedRegister = s.LiftRepaired = s.HasKey002 = s.HasKey005 = s.HasOfficeKey = s.KnowsFrontCircuit = true;
            s.HasInhibitor = false;
            return s;
        }

        private IEnumerator StoryOnly(string what)
        {
            if (what == "shots")
            {
                yield return Jump(Past(StoryPhase.DayFive));
                yield return PhaseShots("D5");
                yield return Jump(Past(StoryPhase.NightFive));
                yield return PhaseShots("N5");
                yield break;
            }
            if (what == "six" || what == "last" || what == "ends" || what == "tea" || what == "save" || what == "shots6")
            {
                yield return LaterOnly(what);
                yield break;
            }
            if (what == "slips")
            {
                yield return Slips();
                yield break;
            }
            if (what == "day")
            {
                yield return Jump(Past(StoryPhase.DayFive));
                yield return DayFiveFlow();
                yield break;
            }
            if (what == "night")
            {
                yield return Jump(Past(StoryPhase.NightFive));
                yield return NightFiveFlow();
            }
            yield return PryFlow();
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator Jump(StoryState s)
        {
            GameManager.JumpTo(s);
            yield return Arrive();
        }

        private IEnumerator Arrive()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            _gm = GameManager.Instance;
            _player = _gm.Player;
            _inspector = FindFirstObjectByType<InspectorAI>();
            FilmLight();
            yield return new WaitForSecondsRealtime(1.2f);
        }

        /// <summary>The slip as it reads at every turn of the story: photographed, and measured against its paper.</summary>
        private IEnumerator Slips()
        {
            var four = new StoryState { Phase = StoryPhase.NightFour };
            yield return Jump(four.Copy());
            Quiet(true);
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1f);
            yield return Slip("n4_a_note", s => { });
            yield return Slip("n4_b_key", s => s.Stage = NightStage.FindKey);
            yield return Slip("n4_c_notice", s => { s.Stage = NightStage.FindNotice; s.HasServiceKey = true; });
            yield return Slip("n4_d_bed", s => { s.Stage = NightStage.ReturnToDorm; s.HasSealNotice = true; });

            yield return Jump(Past(StoryPhase.DayFive));
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1f);
            yield return Slip("d5_a_butler", s => { });
            yield return Slip("d5_b_work", s => { s.MetButler = s.HasKeyring = s.FedLin = true; });
            yield return Slip("d5_c_circuit", s => { s.KnowsCircuit = s.HelpedRemoveLights = s.StainWiped = s.HasBadge07 = true; });
            yield return Slip("d5_d_done", s => { s.FedZhou = s.Inventoried = s.HasCrowbar = true; s.Tool = ToolAction.Loud; });

            var five = Past(StoryPhase.NightFive);
            five.SawLin = true;
            yield return Jump(five);
            Quiet(true);
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1f);
            yield return Slip("n5_a_kettle", s => { });
            yield return Slip("n5_b_breaker", s => { s.SabotagedBreaker = false; s.Tool = ToolAction.None; });
            yield return Slip("n5_c_crowbar", s => { s.HasCrowbar = s.HasBadge07 = true; });
            PowerGrid.Instance.Cut(false);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Slip("n5_d_dark", s => { });
            // What is seen from the doorway of the dark room, without a torch and with one.
            _player.TeleportTo(new Vector3(7.75f, 0.02f, 0.2f), Quaternion.identity);
            _player.SetLook(118f, 6f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("slip_n5_e_doorway_dark");
            var cold = GameObject.Find("ColdLight");
            Check("the cold cabinet is lit when nothing else is", cold != null && cold.GetComponent<Light>().enabled);
            _player.TeleportTo(new Vector3(9.0f, 0.02f, 0.75f), Quaternion.identity);
            _player.SetLook(180f, 8f);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("slip_n5_f_cabinet");
            yield return Slip("n5_g_inside", s => s.TreatmentOpened = true);
            yield return Slip("n5_h_vial_left", s => s.HasControlGroupFile = true);
            yield return Slip("n5_i_home", s => s.HasInhibitor = true);
            Quiet(false);

            var six = Past(StoryPhase.DaySix);
            six.HasBadge07 = six.HasCrowbar = true;
            yield return Begin(six);
            yield return Slip("d6_a_butler", s => { });
            yield return Slip("d6_b_work", s => s.Reckoned = true);
            yield return Slip("d6_c_fuse", s => s.HasFuse = s.CheckedRegister = true);
            yield return Slip("d6_d_done", s => s.LiftRepaired = s.HasKey002 = s.HasKey005 = s.HasOfficeKey = true);

            yield return Begin(Dusk(true, false, true));
            Quiet(true);
            yield return Slip("f6_a_start", s => { });
            yield return Slip("f6_b_all", s => s.HasCrowbar = s.HasBadge07 = s.HasMasterCard = s.HasInhibitor = true);
            PowerGrid.Instance.Cut(false);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Slip("f6_c_dark", s => { });
            yield return Slip("f6_d_out", s => s.DoorForced = true);
        }

        private IEnumerator Slip(string name, Action<StoryState> change)
        {
            change(_gm.Story);
            _gm.ObjectiveChanged();
            var hud = FindFirstObjectByType<GameHUD>();
            hud.DebugTab = true;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("slip_" + name);
            string trouble = hud.SlipTrouble();
            Check("the slip stays on its paper: " + name, trouble == "", trouble);
            hud.DebugTab = false;
            yield return new WaitForSecondsRealtime(0.6f);
        }

        private IEnumerator PhaseShots(string prefix)
        {
            Quiet(true);
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1f);
            foreach (Transform v in GameObject.Find("DevViews").transform)
            {
                if (!v.name.StartsWith(prefix)) continue;
                _player.TeleportTo(new Vector3(v.position.x, v.position.y - 1.6f, v.position.z), v.rotation);
                float pitch = v.eulerAngles.x > 180f ? v.eulerAngles.x - 360f : v.eulerAngles.x;
                _player.SetLook(v.eulerAngles.y, pitch);
                _player.SetFlashlight(v.name.EndsWith("_F"));
                yield return new WaitForSecondsRealtime(0.7f);
                yield return Shot("shot_" + v.name);
                // Frames a second with nothing holding them back.
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                yield return new WaitForSecondsRealtime(0.2f);
                int from = Time.frameCount;
                float at = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(0.6f);
                Note($"{v.name}: {(Time.frameCount - from) / (Time.realtimeSinceStartup - at):F0} fps at {Screen.width}x{Screen.height}");
            }
            _player.SetFlashlight(false);
            Quiet(false);
        }

        /// <summary>Hold everyone who hunts, so a thing can be tested without being shot at.</summary>
        private void Quiet(bool on)
        {
            foreach (var i in FindObjectsByType<InspectorAI>(FindObjectsSortMode.None)) { i.enabled = !on; if (i.Agent.enabled) i.Agent.isStopped = on; }
            foreach (var i in FindObjectsByType<InfectedAI>(FindObjectsSortMode.None)) { i.enabled = !on; if (i.Agent.enabled) i.Agent.isStopped = on; }
        }

        private IEnumerator Aim(Vector3 stand, Vector3 target)
        {
            _player.TeleportTo(stand + Vector3.up * 0.02f, Quaternion.identity);
            yield return null;
            Vector3 d = target - _player.PlayerCamera.transform.position;
            _player.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
            for (int i = 0; i < 3; i++) yield return null;
        }

        private string Prompt => _player.GetComponent<PlayerInteractor>().PrimaryPrompt;

        private IEnumerator Press()
        {
            GameInput.SimulateInteractNextFrame();
            for (int i = 0; i < 3; i++) yield return null;
        }

        private float _trayFastest, _trayInDoor;
        private string _trayWhen = "";

        /// <summary>Follow a tray frame by frame: the quickest it ever moves, and how deep its front goes into a door.</summary>
        private IEnumerator WatchTray(Transform tray, float seconds, Transform door = null)
        {
            _trayFastest = _trayInDoor = 0f;
            Vector3 was = tray.position;
            float before = 0f;
            for (float until = Time.time + seconds; Time.time < until;)
            {
                yield return new WaitForEndOfFrame();
                // The camera answers a frame late, so a step belongs to the longer of the last two frames.
                float span = Mathf.Max(Time.deltaTime, before);
                before = Time.deltaTime;
                float speed = span > 0f ? (tray.position - was).magnitude / span : 0f;
                if (speed > _trayFastest) { _trayFastest = speed; _trayWhen = $"{seconds - (until - Time.time):F2} s in, {(tray.position - was).magnitude * 100f:F1} cm in {Time.deltaTime * 1000f:F0} ms"; }
                was = tray.position;
                if (door == null) continue;
                foreach (float x in new[] { -0.23f, 0.23f })
                    foreach (float z in new[] { -0.16f, 0.16f })
                    {
                        Vector3 corner = door.InverseTransformPoint(tray.TransformPoint(new Vector3(x, 0f, z)));
                        _trayInDoor = Mathf.Max(_trayInDoor, corner.z + 0.0225f);
                    }
            }
        }

        private void TrayMoved(string what) => Check(what, _trayFastest > 0.1f && _trayFastest < 4.5f, $"fastest {_trayFastest:F1} m/s, {_trayWhen}");

        private IEnumerator Press(GameInput.Press press)
        {
            GameInput.SimulateNextFrame(press);
            for (int i = 0; i < 3; i++) yield return null;
        }

        /// <summary>Look at it, read what the crosshair offers, press E.</summary>
        private IEnumerator Do(string what, Vector3 stand, Vector3 target, string expect)
        {
            yield return Aim(stand, target);
            string seen = Prompt;
            Check(what, seen.Contains(expect), seen.Length > 0 ? seen : "no prompt");
            yield return Press();
        }

        private static void Answers(params int[] picks) => Talk.Auto = new Queue<int>(picks);

        private IEnumerator TalkedOut(float timeout = 40f)
        {
            yield return Until(() => !Talk.Active, timeout);
            yield return Settle(10f);
            if (Talk.Active) Check("the conversation comes to an end", false);
        }

        private static Vector3 At(StoryProp p) => p.GetComponent<Collider>().bounds.center;

        private static Npc Who(string id)
        {
            foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None)) if (n.Id == id) return n;
            return null;
        }

        private static InfectedAI Sick(string id)
        {
            foreach (var n in InfectedAI.All) if (n.Id == id) return n;
            return null;
        }

        private static DoorInteractable DoorNamed(string name)
        {
            foreach (var d in DoorInteractable.All) if (d.name == name) return d;
            return null;
        }

        /// <summary>Walks the character controller itself along straight stretches, as legs would.</summary>
        private IEnumerator WalkAlong(params Vector3[] points)
        {
            var cc = _player.GetComponent<CharacterController>();
            foreach (var p in points)
            {
                float end = Time.time + 8f;
                while (Time.time < end && !_gm.IsOver)
                {
                    Vector3 d = Flat(p - _player.transform.position);
                    if (d.magnitude < 0.12f) break;
                    cc.Move(d.normalized * Mathf.Min(d.magnitude, 2.6f * Time.deltaTime));
                    yield return null;
                }
            }
            yield return new WaitForSeconds(0.3f);
        }

        // ------------------------------------------------------------------ day five

        private IEnumerator DayFiveFlow()
        {
            Talk.AutoPace = 0.25f;
            Check("day five opens with its people in place and nobody hunting", _gm.Story.Phase == StoryPhase.DayFive && _inspector == null && InfectedAI.All.Count == 0 &&
                FindObjectsByType<Npc>(FindObjectsSortMode.None).Length == 7, $"{FindObjectsByType<Npc>(FindObjectsSortMode.None).Length} people, nurse AI {_inspector != null}, infected {InfectedAI.All.Count}");
            yield return Shot("day_0_card");
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1f);

            // Work before the butler has given it out: refused.
            var door2 = DoorNamed("Door_002");
            yield return Do("the door of 002 can be knocked on", door2.transform.position + new Vector3(0f, 0f, -1.1f), door2.transform.position + Vector3.up * 1.35f, "敲 002");
            Check("but not empty-handed", !Talk.Active && !door2.IsOpen);

            var butler = Who("butler");
            Vector3 front = butler.transform.position + butler.transform.forward * 1.25f;
            yield return Aim(front, butler.Face.position);
            Check("the butler can be spoken to", Prompt.Contains("管家"), Prompt);
            Talk.Auto = null;
            yield return Press();
            yield return new WaitForSecondsRealtime(1.4f);
            yield return Shot("day_1_butler");
            // The first line is moved along by the key itself, as a player would.
            yield return Press();
            yield return Until(() => Talk.Instance.Options != null, 4f);
            Check("E moves the conversation on to the answers", Talk.Instance.Options != null);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Shot("day_1b_answers");
            var hud = FindFirstObjectByType<GameHUD>();
            yield return Press(GameInput.Press.WheelDown);
            int down = hud.AnswerSelected;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("day_1b_answers_wheel");
            yield return Press(GameInput.Press.WheelUp);
            Check("the wheel goes down the answers and back up", down == 1 && hud.AnswerSelected == 0, $"{down}, {hud.AnswerSelected}");
            bool lampWas = _player.IsFlashlightOn;
            yield return Press(GameInput.Press.Flashlight);
            Check("F gives the answer, and does not touch the torch", Talk.Instance.Options == null && _player.IsFlashlightOn == lampWas);
            Answers();
            yield return TalkedOut();
            Check("the butler hands out the keys and the work", _gm.Story.MetButler && _gm.Story.HasKeyring && DoorNamed("Door_Stairs").Lock == DoorLock.None && _gm.Chapter.Tasks.Count == 4);
            yield return new WaitForSecondsRealtime(0.8f);
            hud.DebugTab = true;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("day_1c_tasks");
            hud.DebugTab = false;

            // ---- 002
            var tray = StoryProp.Find("tray_002");
            yield return Aim(At(tray) + new Vector3(0.95f, -0.97f, 0f), At(tray));
            Check("the tray for 002 can be taken", Prompt.Contains("002"), Prompt);
            yield return Press();
            StartCoroutine(WatchTray(tray.Part, 1.5f));
            yield return Film("tray_up", 1.6f, 8);
            yield return Settle();
            TrayMoved("the tray comes up off the table in one movement");
            Check("it is in the player's hand", _player.Actions.Carrying);
            yield return Aim(door2.transform.position + new Vector3(0f, 0f, -1.1f), door2.transform.position + Vector3.up * 1.35f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("day_2_tray_at_door");
            Answers(0);
            yield return Press();
            StartCoroutine(WatchTray(tray.Part, 1.5f, door2.transform));
            yield return Film("knock", 1.6f, 8);
            Check("knocking does not push the tray into the door", _trayInDoor <= 0f, $"{_trayInDoor * 100f:F1} cm");
            yield return TalkedOut();
            Check("knocking with her breakfast opens 002", door2.IsOpen);
            yield return new WaitForSeconds(0.8f);
            var place = StoryProp.Find("place_002");
            yield return Aim(new Vector3(-5.45f, 0f, 6.45f), place.Hand.position);
            Check("the tray can be put on her table", Prompt.Contains("放下"), Prompt);
            yield return Press();
            StartCoroutine(WatchTray(tray.Part, 2.5f));
            yield return Film("tray_down", 1.8f, 9);
            yield return TalkedOut();
            TrayMoved("and goes down on it in one movement");
            Check("she has her breakfast, and has asked for the dark", _gm.Story.FedLin && !_player.Actions.Carrying);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Aim(new Vector3(-5.2f, 0f, 6.9f), Who("lin").Face.position);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("day_3_lin");
            // Her hands over twelve seconds: still most of the time, shaking in spells, never by much.
            var linHand = Who("lin").RightHand;
            float gesture = Who("lin").FidgetSeconds;
            Who("lin").FidgetSeconds = 0f;
            float quiet = 0f, all = 0f, most = 0f;
            Quaternion lastTurn = linHand.localRotation;
            for (float until = Time.time + 12f; Time.time < until;)
            {
                yield return new WaitForEndOfFrame();
                float rate = Quaternion.Angle(lastTurn, linHand.localRotation) / Mathf.Max(Time.deltaTime, 0.001f);
                lastTurn = linHand.localRotation;
                all += Time.deltaTime;
                if (rate < 25f) quiet += Time.deltaTime;
                most = Mathf.Max(most, rate);
            }
            Check("her hands are still more than they shake", quiet > all * 0.5f, $"still {quiet:F1} of {all:F1} s, fastest {most:F0} deg/s");
            Who("lin").FidgetSeconds = gesture;
            Who("lin").DoFidget();
            yield return new WaitForSecondsRealtime(2.3f);
            yield return Shot("day_3a_lin_shades_eyes");
            Vector3[] lampStand = { new Vector3(-5.0f, 0f, 8.95f), new Vector3(-4.65f, 0f, 7.9f), new Vector3(-5.95f, 0f, 7.2f) };
            for (int i = 0; i < 3; i++)
            {
                var lamp = StoryProp.Find("lamp_" + i);
                yield return Do("lamp " + i + " can be unscrewed", lampStand[i], At(lamp), "灯泡");
                if (i == 1) yield return Film("bulb", 2.0f, 8); else yield return new WaitForSeconds(2.2f);
                yield return Settle();
                Check("lamp " + i + " is out", !lamp.Light.enabled);
            }
            yield return TalkedOut();
            Check("in the dark she tells about circuit two", _gm.Story.HelpedRemoveLights && _gm.Story.KnowsCircuit);
            yield return Aim(new Vector3(-5.2f, 0f, 6.9f), Who("lin").Face.position);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("day_3b_lin_dark");

            // ---- 005
            var tray5 = StoryProp.Find("tray_005");
            yield return Do("the tray for 005 can be taken", At(tray5) + new Vector3(0.95f, -0.97f, 0f), At(tray5), "005");
            yield return Settle();
            var door5 = DoorNamed("Door_005");
            Answers(1);
            Talk.AutoPace = 1.0f;
            yield return Do("005 can be knocked on", door5.transform.position + new Vector3(0f, 0f, -1.15f), door5.transform.position + Vector3.up * 1.35f, "敲 005");
            yield return Until(() => _player.Scripted, 12f);
            StartCoroutine(WatchTray(tray5.Part, 2.4f));
            yield return Film("tray_floor", 2.6f, 12);
            TrayMoved("the tray for 005 is set down on the floor, not dropped there");
            yield return Until(() => door5.AjarAngle > 0f, 25f);
            yield return new WaitForSeconds(2.0f);
            yield return Shot("day_4_zhou");
            yield return TalkedOut();
            Talk.AutoPace = 0.25f;
            Check("the man in 005 trusts someone who has read the notice", _gm.Story.FedZhou && _gm.Story.TrustMrZhou && door5.AjarAngle == 0f);
            yield return new WaitForSeconds(0.8f);
            Check("and his door is shut again", Quaternion.Angle(door5.HingePivot.localRotation, door5.ClosedLocalRotation) < 1f);

            // ---- the tea
            var tea = StoryProp.Find("tea");
            Answers(1);
            yield return Do("the cup marked 08 can be dealt with", At(tea) + new Vector3(0.9f, -1.0f, 0f), At(tea), "08");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("day_5_tea");
            yield return TalkedOut();
            Check("the tea goes into the plant pot", _gm.Story.RefusedTea && !_gm.Story.DrankTea);

            // ---- 008's doorstep
            var stain = StoryProp.Find("stain");
            yield return Aim(new Vector3(5.0f, 0f, 3.75f), At(stain));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("day_6_stain");
            Check("the stain can be wiped up", Prompt.Contains("擦"), Prompt);
            Answers(1);
            yield return Press();
            yield return Film("wipe", 6.6f, 12);
            yield return TalkedOut();
            Check("the stain is gone and the register says blood", _gm.Story.StainWiped && _gm.Story.WroteBlood && !stain.gameObject.activeInHierarchy);
            var badge = GameObject.Find("Pickup_Badge07");
            Check("something has been pushed out under the door of 008", badge != null && badge.activeInHierarchy);
            if (badge != null)
            {
                yield return Aim(badge.transform.position + new Vector3(0f, 0f, -0.75f), badge.transform.position + Vector3.up * 0.02f);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot("day_6b_badge");
                Check("it can be picked up", Prompt.Contains("捡"), Prompt);
                yield return Press();
                yield return Film("badge", 1.6f, 6);
                yield return Settle();
                Check("it is 07's card", _gm.Story.HasBadge07);
            }

            // ---- down the stairs, on foot
            var stairs = DoorNamed("Door_Stairs");
            yield return Do("the stairs are open to a man with keys", new Vector3(0f, 0f, -4.1f), stairs.transform.position + Vector3.up * 1.3f, "楼梯间");
            yield return new WaitForSeconds(1.4f);
            Check("the stair door opens", stairs.IsOpen);
            _player.TeleportTo(new Vector3(0f, 0.02f, -4.2f), Quaternion.Euler(0f, 180f, 0f));
            yield return WalkAlong(new Vector3(0f, 0f, -5.8f), new Vector3(-1.2f, 0f, -6.1f), new Vector3(-1.2f, 0f, -9.6f), new Vector3(1.2f, 0f, -9.6f), new Vector3(1.2f, 0f, -5.9f), new Vector3(0f, 0f, -5.75f));
            Check("the stairs can be walked down to the service floor", Mathf.Abs(_player.transform.position.y + 3.2f) < 0.12f && Flat(_player.transform.position - new Vector3(0f, 0f, -5.75f)).magnitude < 0.4f,
                _player.transform.position.ToString("F2"));
            yield return WalkAlong(new Vector3(1.2f, 0f, -5.9f), new Vector3(1.2f, 0f, -9.6f), new Vector3(-1.2f, 0f, -9.6f), new Vector3(-1.2f, 0f, -5.9f));
            Check("and back up", Mathf.Abs(_player.transform.position.y) < 0.12f, _player.transform.position.ToString("F2"));

            // ---- the tool room
            var list = StoryProp.Find("inventory");
            Talk.Auto = null;
            yield return Do("the tools can be counted", new Vector3(-2.35f, -3.2f, 1.75f), At(list), "清点");
            for (int i = 0; i < 8 && Talk.Instance.Options == null; i++)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                if (Talk.Instance.Options == null) yield return Press(GameInput.Press.Click);
            }
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("day_7_inventory");
            yield return Press(GameInput.Press.WheelDown);
            yield return Press(GameInput.Press.Click);
            Check("a click gives the answer the wheel stopped at", Talk.Instance.Options == null && Talk.Instance.Choice == 1, $"choice {Talk.Instance.Choice}");
            Answers();
            yield return TalkedOut();
            Check("the crowbar is hidden and a pipe hangs in its place", _gm.Story.Tool == ToolAction.Stashed && _gm.Story.Inventoried && GameObject.Find("Pipe_OnNail") != null && GameObject.Find("Crowbar_OnNail") == null);
            var breaker = StoryProp.Find("breaker");
            yield return Do("circuit two can be tampered with", new Vector3(1.0f, -3.2f, 1.7f), At(breaker) + Vector3.left * 0.1f, "二号闸");
            yield return Film("screw", 1.8f, 6);
            yield return Settle();
            Check("its screws are loose", _gm.Story.SabotagedBreaker);
            Check("the day's work is done", _gm.ObjectiveText.Contains("等天黑") && _gm.Chapter.BedPrompt.Contains("天黑"), _gm.ObjectiveText);

            // ---- what the disk remembers
            string before = JsonUtility.ToJson(_gm.Story);
            _gm.Commit();
            string committed = JsonUtility.ToJson(StorySave.Restore());
            StorySave.ForgetMemory();
            Check("with the game closed there is nothing in memory", !StorySave.Has);
            StorySave.LoadFromDisk();
            Check("and everything comes back off the disk", StorySave.Has && JsonUtility.ToJson(StorySave.Restore()) == committed && committed.Length > 200, $"{committed.Length} characters, {before.Length} before");
            _gm.RestartNight(false);
            yield return Arrive();
            Check("coming back later, the day is as it was left", _gm.Story.Phase == StoryPhase.DayFive && _gm.Story.StainWiped && _gm.Story.Tool == ToolAction.Stashed && _gm.Story.HasBadge07 &&
                DoorNamed("Door_002").Lock == DoorLock.None && !StoryProp.Find("lamp_0").Light.enabled && GameObject.Find("Pickup_Badge07")?.GetComponent<Collider>()?.enabled != true && GameObject.Find("Pipe_OnNail") != null);

            // ---- sundown
            yield return new WaitForSecondsRealtime(1f);
            var bed = FindFirstObjectByType<BedInteractable>();
            yield return Do("the bed is there for waiting till dark", bed.transform.position + new Vector3(0.3f, 0f, 1.2f), bed.transform.position + Vector3.up * 0.45f, "天黑");
            Check("lying down ends the day", _gm.IsEnded);
            yield return new WaitForSecondsRealtime(6f);
            yield return Shot("day_9_end_page");
            _gm.TurnPage();
            yield return Arrive();
            Check("turning the page leads to night five, with everything carried over", _gm.Story.Phase == StoryPhase.NightFive && _gm.Story.SabotagedBreaker && _gm.Story.TrustMrZhou && _gm.Story.TimesHid == 0);
            Talk.Auto = null;
        }

        // ------------------------------------------------------------------ night five

        private IEnumerator NightFiveFlow()
        {
            var lin = Sick("lin");
            var man = Sick("guest_b");
            Check("night five has the nurse and two guests out of their rooms, and no day people", _inspector != null && lin != null && man != null && FindObjectsByType<Npc>(FindObjectsSortMode.None).Length == 0);
            if (_inspector == null || lin == null || man == null) yield break;
            yield return Shot("night_0_card");
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 0.5f);

            // ---- the meeting under the green sign
            var dorm = DoorNamed("Door_Dorm");
            dorm.Toggle(_player.gameObject, true);
            _player.TeleportTo(new Vector3(-3.9f, 0.02f, -4.35f), Quaternion.Euler(0f, 90f, 0f));
            _player.SetLook(89f, 1f);
            float t0 = Time.time;
            int frame = 0;
            while (Time.time - t0 < 16f && _inspector.GuestsShot == 0)
            {
                yield return Shot($"night_1_meet_{frame++:00}");
                yield return Until(() => _inspector.GuestsShot > 0, 0.7f);
            }
            for (int i = 0; i < 5; i++) { yield return Shot($"night_1_shot_{i:00}"); yield return new WaitForSeconds(i < 3 ? 0.05f : 0.5f); }
            Check("the nurse finds Miss Lin in the corridor and shoots her down", _inspector.GuestsShot >= 1 && lin.TimesShot >= 1 && lin.IsDown, $"after {Time.time - t0:F1} s, nurse {_inspector.Current}, Lin {lin.Current}");
            yield return new WaitForSeconds(1.2f);
            yield return Shot("night_1_weeping");
            yield return Until(() => _inspector.Current != InspectorAI.State.Steady, 6f);
            Quiet(true);
            _player.SetFlashlight(true);
            yield return Aim(lin.transform.position + new Vector3(-1.9f, 0f, -0.5f), lin.transform.position + Vector3.up * 0.5f);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("night_1c_lin_down_close");
            Vector3 manAt = man.transform.position;
            man.StandAt(new Vector3(-6.1f, 0f, -1.0f), 0f);
            // Held still by the clock, not switched off: the torch has to know they are there.
            Quiet(false);
            Time.timeScale = 0.02f;
            foreach (var (who, name) in new[] { (lin, "lin"), (man, "man") })
            {
                yield return Aim(who.transform.position + who.transform.forward * 1.5f + who.transform.right * 0.2f, who.transform.position + Vector3.up * (who == lin ? 0.75f : 1.45f));
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("night_1d_face_" + name);
            }
            Time.timeScale = 1f;
            man.StandAt(manAt, 200f);
            _player.SetFlashlight(false);
            _player.TeleportTo(Mark("Mark_DormSpawn"), Quaternion.identity);
            dorm.SetOpenNow(false);
            yield return new WaitForSecondsRealtime(0.2f);
            _inspector.enabled = false;
            Time.timeScale = 3f;
            yield return Until(() => !lin.IsDown, 12f);
            Time.timeScale = 1f;
            Check("she gets up again", !lin.IsDown, lin.Current.ToString());

            // ---- what they hear, and what a door is to them
            _inspector.Agent.Warp(new Vector3(6.1f, 0f, 4.1f));
            lin.StandAt(new Vector3(-4.8f, 0f, -4.1f), 0f);
            int heard = lin.SoundsHeard, blows = lin.DoorBlows;
            SoundEmitter.Emit(_player.transform.position, 12f, SoundCategory.PlayerDoorOrProp, _player.gameObject);
            yield return null;
            Check("a noise in the dormitory brings her to the door", lin.SoundsHeard > heard && lin.Current == InfectedAI.State.Investigate, lin.Current.ToString());
            yield return Until(() => lin.DoorBlows >= blows + 3, 12f);
            Check("she cannot work the handle: she beats on it", lin.DoorBlows > blows, $"{lin.DoorBlows - blows} blows");
            yield return Until(() => lin.Current != InfectedAI.State.Pound, 12f);
            Check("the dormitory door holds", !dorm.IsOpen && _player.Health >= _player.MaxHealth, $"{lin.DoorBlows - blows} blows, {lin.Current}");

            var pantry = DoorNamed("Door_Pantry");
            pantry.SetOpenNow(false);
            lin.StandAt(new Vector3(4.2f, 0f, -4.0f), 180f);
            blows = lin.DoorBlows;
            SoundEmitter.Emit(new Vector3(4.8f, 0f, -6.6f), 9f, SoundCategory.PlayerDoorOrProp, _player.gameObject);
            yield return Until(() => pantry.IsOpen, 15f);
            Check("an ordinary door gives way to them", pantry.IsOpen && lin.DoorBlows > blows, $"{lin.DoorBlows - blows} blows");

            // ---- light, teeth
            lin.StandAt(new Vector3(-6.3f, 0f, -2.6f), 0f);
            man.enabled = false;
            _player.TeleportTo(new Vector3(-6.3f, 0.02f, 1.4f), Quaternion.Euler(0f, 180f, 0f));
            _player.SetLook(180f, 1f);
            _player.SetFlashlight(true);
            int dazzled = lin.TimesDazzled;
            yield return Until(() => lin.TimesDazzled > dazzled, 4f);
            yield return new WaitForSeconds(0.45f);
            yield return Shot("night_2_dazzled");
            Check("a torch in the eyes stops her for a moment", lin.TimesDazzled > dazzled && lin.Current == InfectedAI.State.Cower, lin.Current.ToString());
            float hp = _player.Health;
            for (int i = 0; i < 14 && _player.Health >= hp; i++)
            {
                yield return Shot($"night_3_charge_{i:00}");
                yield return Until(() => _player.Health < hp, 0.28f);
            }
            Check("and then she comes", _player.Health < hp && lin.Blows > 0, $"health {hp} -> {_player.Health}");
            _player.SetFlashlight(false);
            _player.TeleportTo(Mark("Mark_DormSpawn"), Quaternion.identity);
            dorm.SetOpenNow(false);
            lin.enabled = false;

            // ---- guest against nurse
            _inspector.enabled = true;
            man.enabled = true;
            _inspector.PutAt(new Vector3(-6.1f, 0f, 1.5f), 0f);
            man.StandAt(new Vector3(-6.1f, 0f, -1.8f), 0f);
            t0 = Time.time;
            yield return Until(() => _inspector.TimesGrabbed > 0 || man.TimesShot > 0, 12f);
            Check("from behind, they go for her too", _inspector.TimesGrabbed > 0 || man.TimesShot > 0, $"grabbed {_inspector.TimesGrabbed}, shot {man.TimesShot}, after {Time.time - t0:F1} s");
            yield return Until(() => man.TimesShot > 0, 8f);
            Check("and she ends it", man.TimesShot > 0 && man.IsDown, man.Current.ToString());
            man.enabled = false;

            // ---- the dark way in
            var lockDoor = DoorNamed("Door_Treatment");
            Check("the treatment room is locked while the power is on", lockDoor.Lock == DoorLock.Sealed && !PowerGrid.Instance.IsCut);
            yield return Until(() => _inspector.Current == InspectorAI.State.Patrol, 8f);
            _inspector.PutAt(new Vector3(-6.1f, 0f, 3f), 0f);
            var kettle = StoryProp.Find("kettle");
            yield return Do("with the screws loose, the kettle can be plugged in", new Vector3(5.2f, 0f, -6.55f), At(kettle), "电水壶");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("night_4_kettle");
            yield return Until(() => PowerGrid.Instance.IsCut, 9f);
            Check("a few seconds later the floor goes dark and the lock lets go", PowerGrid.Instance.IsCut && PowerGrid.Instance.TimesCut == 1);
            yield return new WaitForSeconds(0.5f);
            Check("the magnetic lock has released", lockDoor.Lock == DoorLock.None);
            Check("the nurse sets off for the breaker", _inspector.Current == InspectorAI.State.Repair, _inspector.Current.ToString());
            _player.TeleportTo(new Vector3(5.7f, 0.02f, -2.2f), Quaternion.identity);
            _player.SetLook(22f, 2f);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("night_4b_dark_corridor");
            yield return Do("the door only has to be pulled", lockDoor.transform.position + new Vector3(-1.1f, 0f, 0f), lockDoor.transform.position + Vector3.up * 1.3f, "疗程室");
            Check("the treatment room is open for good", _gm.Story.TreatmentOpened && lockDoor.IsOpen);
            _player.TeleportTo(new Vector3(8.4f, 0.02f, 1.2f), Quaternion.Euler(0f, 60f, 0f));
            _player.SetLook(55f, 6f);
            _player.SetFlashlight(true);
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("night_5_treatment_dark");
            _player.SetFlashlight(false);
            // Her way to the stairs goes past this open door; nobody waits for her in the middle of the room.
            _player.TeleportTo(Mark("Mark_DormSpawn"), Quaternion.identity);
            dorm.SetOpenNow(false);
            Time.timeScale = 3f;
            t0 = Time.time;
            yield return Until(() => !PowerGrid.Instance.IsCut, 40f);
            Time.timeScale = 1f;
            Check("she walks down, throws the breaker, and the lights come back", !PowerGrid.Instance.IsCut && _inspector.Repairs == 1 && _inspector.transform.position.y < -2.5f, $"{Time.time - t0:F0} s, at {_inspector.transform.position.ToString("F1")}");
            Check("the forced door stays open", lockDoor.Lock == DoorLock.None);
            Quiet(true);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("night_5b_treatment_lit");

            // ---- what it was all for
            NoteInteractable file = null;
            foreach (var n in FindObjectsByType<NoteInteractable>(FindObjectsSortMode.None)) if (n.NoteId == "control_file") file = n;
            yield return Do("the dosage sheet is on the desk", file.transform.position + new Vector3(0.05f, -file.transform.position.y, -0.95f), file.transform.position, "剂量单");
            yield return Until(() => _gm.NoteReady, 5f);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("night_6_file");
            yield return Press();
            yield return Until(() => !_gm.IsReadingNote, 5f);
            yield return Settle();
            Check("the player knows what number 08 is", _gm.Story.HasControlGroupFile);
            var vial = GameObject.Find("Pickup_Inhibitor");
            yield return Do("the last inhibitor is in the cold cabinet", vial.transform.position + new Vector3(0f, -vial.transform.position.y, 0.95f), vial.transform.position + Vector3.up * 0.05f, "抑制剂");
            yield return Film("vial", 1.8f, 6);
            yield return Settle();
            Check("and now in a pocket", _gm.Story.HasInhibitor);

            // ---- dawn
            var bed = FindFirstObjectByType<BedInteractable>();
            yield return Do("the night can be slept off", bed.transform.position + new Vector3(0.3f, 0f, 1.2f), bed.transform.position + Vector3.up * 0.45f, "天亮");
            Check("lying down ends night five", _gm.IsEnded);
            yield return new WaitForSecondsRealtime(6f);
            yield return Shot("night_9_end_page");
            _gm.TurnPage();
            yield return Arrive();
            Check("the page after night five is the sixth morning, with the sheet and the ampoule along", !_gm.AtTitle && _gm.Story.Phase == StoryPhase.DaySix && _gm.Story.HasInhibitor && _gm.Story.HasControlGroupFile);
        }

        // ------------------------------------------------------------------ the loud way

        private IEnumerator PryFlow()
        {
            var past = Past(StoryPhase.NightFive);
            past.SabotagedBreaker = false;
            past.SawLin = true;
            yield return Jump(past);
            Quiet(true);
            yield return new WaitForSecondsRealtime(_gm.IntroDuration);
            var stash = StoryProp.Find("stash");
            yield return Aim(new Vector3(-1.1f, -3.2f, -5.75f), At(stash));
            _player.SetFlashlight(true);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("pry_0_stash");
            Check("the hidden crowbar is where it was put", Prompt.Contains("撬棍"), Prompt);
            yield return Press();
            yield return new WaitForSeconds(1.6f);
            yield return Settle();
            Check("the crowbar is carried", _gm.Story.HasCrowbar);

            var hatch = StoryProp.Find("hatch_up");
            yield return Aim(new Vector3(-2.25f, -3.2f, 1.5f), At(hatch) + Vector3.up * 0.35f);
            Check("the plate over the ladder can be forced", Prompt.Contains("盖板"), Prompt);
            yield return Press();
            yield return Until(() => _gm.Story.ShortcutOpened, 8f);
            yield return new WaitForSecondsRealtime(0.6f);
            Check("the way up into the linen room is open", _gm.Story.ShortcutOpened);
            yield return Press();
            yield return new WaitForSecondsRealtime(3.2f);
            Check("and it can be climbed", _player.transform.position.y > -0.3f && Flat(_player.transform.position - Mark("Mark_HatchTop")).magnitude < 0.5f, _player.transform.position.ToString("F2"));

            var door = DoorNamed("Door_Treatment");
            _player.SetFlashlight(false);
            yield return Aim(door.transform.position + new Vector3(-1.15f, 0f, 0.1f), door.LeverFacing(door.transform.position + Vector3.left).position);
            Check("the treatment room can be pried open", Prompt.Contains("撬棍"), Prompt);
            int heard = 0;
            void Ear(SoundEvent e) { if (e.Radius >= 18f) heard++; }
            SoundEmitter.OnSoundEmitted += Ear;
            yield return Press();
            yield return Film("pry_door", 3.0f, 12);
            yield return Settle();
            SoundEmitter.OnSoundEmitted -= Ear;
            Check("it opens, and the whole floor hears it", _gm.Story.TreatmentOpened && door.IsOpen && heard > 0, $"{heard} loud noises");
            yield return new WaitForSecondsRealtime(0.5f);
            Quiet(false);

            // The old save, put back after a death.
            _player.TakeDamage(999f, "self-test", _player.transform.position + Vector3.forward);
            yield return new WaitForSecondsRealtime(0.5f);
            _gm.RestartNight(false);
            yield return Arrive();
            Check("after dying, the opened door and the shortcut are still there", _gm.Story.TreatmentOpened && _gm.Story.ShortcutOpened && _gm.Story.HasCrowbar && DoorNamed("Door_Treatment").Lock == DoorLock.None && !_player.IsDead);
        }
    }
}
