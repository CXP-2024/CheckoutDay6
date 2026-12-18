using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// The last part of the self-test: the sixth morning, the last half hour by both doors, the
    /// four endings, and the choices the straight way through leaves out. On its own:
    ///   -ckStory six | last | ends | tea | save | shots6
    /// </summary>
    public partial class DevAutoTest
    {
        private const float Hall = 3.2f, Under = -3.2f;

        private IEnumerator LaterOnly(string what)
        {
            Talk.AutoPace = 0.25f;
            switch (what)
            {
                case "six":
                    yield return Jump(Past(StoryPhase.DaySix));
                    yield return DaySixFlow();
                    break;
                case "last":
                    yield return CardWay();
                    yield return CrowbarWay();
                    yield return BoltsFirst();
                    break;
                case "ends":
                    yield return OtherEndings();
                    break;
                case "tea":
                    yield return OtherChoices();
                    break;
                case "save":
                    yield return SaveFlow();
                    break;
                case "shots6":
                    yield return Jump(Past(StoryPhase.DaySix));
                    yield return PhaseShots("D6");
                    yield return Jump(Past(StoryPhase.DaySix));
                    yield return PhaseShots("PD6");
                    yield return Jump(Past(StoryPhase.LastHour));
                    yield return PhaseShots("F6");
                    var late = Past(StoryPhase.LastHour);
                    late.Elapsed = 20 * 60f / LastHour.Pace + 1f;
                    late.PhaseOpened = true;
                    yield return Jump(late);
                    yield return PhaseShots("A6");
                    yield return Jump(Past(StoryPhase.LastHour));
                    PowerGrid.Instance.Cut(false);
                    yield return PhaseShots("B6");
                    break;
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Stand at a thing, on whichever floor it is, and look at it.</summary>
        private IEnumerator At(Vector3 thing, Vector3 from)
        {
            float floor = thing.y > Hall - 0.1f ? Hall : thing.y > -0.1f ? 0f : Under;
            Vector3 stand = thing + from;
            stand.y = floor;
            yield return Aim(stand, thing);
        }

        private IEnumerator Use(string what, StoryProp prop, Vector3 from, string expect)
        {
            if (prop == null) { Check(what, false, "no such thing"); yield break; }
            yield return At(At(prop), from);
            string seen = Prompt;
            Check(what, seen.Contains(expect), seen.Length > 0 ? seen : "no prompt");
            yield return Press();
        }

        /// <summary>The one of several like it that is nearest: every cabin has its own panel.</summary>
        private StoryProp Nearest(string id)
        {
            StoryProp best = null;
            foreach (var p in FindObjectsByType<StoryProp>(FindObjectsSortMode.None))
                if (p.Id == id && (best == null || Vector3.Distance(At(p), _player.transform.position) < Vector3.Distance(At(best), _player.transform.position))) best = p;
            return best;
        }

        private IEnumerator Begin(StoryState s)
        {
            yield return Jump(s);
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 0.5f);
        }

        /// <summary>Along the gallery of last pictures, one frame early in each and one late, to the page at the end.</summary>
        private IEnumerator WatchEnding(Ending ending, string head, bool film = true)
        {
            yield return Until(() => _gm.InEnding || _gm.IsEnded, 6f);
            Check($"it ends as {head}", _gm.InEnding && _gm.Story.Ending == (int)ending, ((Ending)_gm.Story.Ending).ToString());
            var stage = EndingStage.Instance;
            int cut = -1, shown = 0;
            bool early = false, lateShot = false;
            float end = Time.realtimeSinceStartup + 120f;
            while (!_gm.IsEnded && Time.realtimeSinceStartup < end)
            {
                if (stage.Showing != cut)
                {
                    cut = stage.Showing;
                    shown++;
                    early = lateShot = false;
                    Check($"picture {cut} belongs to it", stage.Cuts[cut].Ending == ending);
                }
                if (cut >= 0 && film)
                {
                    float k = stage.ShowingFor / stage.Cuts[cut].Seconds;
                    if (!early && k > 0.3f) { early = true; yield return Shot($"end_{(int)ending}_{cut}_a"); }
                    if (!lateShot && k > 0.78f) { lateShot = true; yield return Shot($"end_{(int)ending}_{cut}_b"); }
                }
                yield return null;
            }
            Check("its pictures run and lead to the page", _gm.IsEnded && shown > 0, $"{shown} pictures");
            yield return new WaitForSecondsRealtime(3.2f);
            yield return Shot($"end_{(int)ending}_page");
            Check("the page is headed as it should be", _gm.Chapter.EndHead == head && _gm.Chapter.EndNotes.Length == 5, _gm.Chapter.EndHead + " / " + _gm.Chapter.EndWhen);
            Check("the ending is remembered", StorySave.EndingsSeen().Contains((int)ending), string.Join(" ", StorySave.EndingsSeen()));
        }

        // ------------------------------------------------------------------ the sixth morning

        private IEnumerator DaySixFlow()
        {
            Talk.AutoPace = 0.25f;
            var s = _gm.Story;
            Check("day six opens by daylight, with its people in place and nobody hunting", s.Phase == StoryPhase.DaySix && FindFirstObjectByType<InspectorAI>() == null && InfectedAI.All.Count == 0 &&
                Who("butler6") != null && Who("nurse6") != null && Who("lin6") != null, $"{FindObjectsByType<Npc>(FindObjectsSortMode.None).Length} people");
            yield return new WaitForSecondsRealtime(_gm.IntroDuration * 0.45f);
            yield return Shot("six_0_card");
            yield return new WaitForSecondsRealtime(_gm.IntroDuration * 0.55f + 1f);
            Check("the time left is counted", _gm.Chapter.Countdown.Contains("10"), _gm.Chapter.Countdown);

            // ---- up to the hall, on foot
            var stairs = DoorNamed("Door_Stairs");
            stairs.Toggle(_player.gameObject, true);
            yield return new WaitForSeconds(1.4f);
            _player.TeleportTo(new Vector3(0f, 0.02f, -4.2f), Quaternion.Euler(0f, 180f, 0f));
            yield return WalkAlong(new Vector3(0f, 0f, -5.75f), new Vector3(1.6f, 0f, -5.95f), new Vector3(1.6f, 0f, -9.6f), new Vector3(-1.2f, 0f, -9.6f), new Vector3(-1.2f, 0f, -5.8f), new Vector3(0f, 0f, -5.6f), new Vector3(0f, 0f, -4.1f));
            Check("the stairs go on up, through the gate, to the hall", Mathf.Abs(_player.transform.position.y - Hall) < 0.12f, _player.transform.position.ToString("F2"));
            yield return WalkAlong(new Vector3(-1.6f, 0f, -4.0f), new Vector3(-1.6f, 0f, -1.8f));
            Check("and in behind the counter", Mathf.Abs(_player.transform.position.z + 1.8f) < 0.3f, _player.transform.position.ToString("F2"));

            // ---- what the butler has laid out
            var found = new List<string>();
            int level = s.CountSuspicion(found);
            Note("traces: " + string.Join(" ", found));
            foreach (string t in found) Check("there is something on the counter for: " + t, GameObject.Find("Trace_" + t) != null);
            var butler = Who("butler6");
            yield return Aim(butler.transform.position + butler.transform.forward * 1.2f, butler.Face.position);
            Check("the butler is waiting", Prompt.Contains("管家"), Prompt);
            Talk.AutoPace = 1.1f;
            Answers(0);
            yield return Press();
            for (int i = 0; i < 4 && Talk.Active; i++)
            {
                yield return new WaitForSecondsRealtime(2.6f);
                yield return Shot("six_1_butler_" + i);
            }
            Talk.AutoPace = 0.25f;
            yield return TalkedOut(60f);
            Check("he goes through the list, and the evening is settled by it", s.Reckoned && s.SuspicionLevel == level && s.FinaleLockdown == (level >= StoryState.Suspected), $"{level}, shut {s.FinaleLockdown}");
            Check("three jobs, four lines", _gm.Chapter.Tasks.Count == 4);
            var hud = FindFirstObjectByType<GameHUD>();
            hud.DebugTab = true;
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("six_1b_tasks");
            Check("they fit on the slip", hud.SlipTrouble() == "", hud.SlipTrouble());
            hud.DebugTab = false;

            // ---- the register
            float before = _gm.Chapter.ClockNow(s.Elapsed);
            yield return At(At(StoryProp.Find("register")), new Vector3(0f, 0f, -0.75f));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("six_2_register");
            Answers(1);
            yield return Use("the register can be gone through", StoryProp.Find("register"), new Vector3(0f, 0f, -0.75f), "登记簿");
            yield return TalkedOut(30f);
            Check("it has been, and one line is crossed out", s.CheckedRegister && s.WroteLeave);
            Check("and it took the morning", _gm.Chapter.ClockNow(s.Elapsed) - before > 3600f, _gm.Chapter.Countdown);

            // ---- the lift
            var fuse = GameObject.Find("Pickup_Fuse");
            yield return At(fuse.transform.position + Vector3.up * 0.05f, new Vector3(0.15f, 0f, -0.95f));
            Check("there is a spare fuse in the power room", Prompt.Contains("保险丝"), Prompt);
            yield return Press();
            yield return Film("fuse", 1.5f, 5);
            yield return Settle();
            Check("it is in a pocket", s.HasFuse);
            var lift = GoodsLift.Instance;
            Check("the lift is dead until it is in", lift.Prompt("lift_call_0") == "");
            yield return Use("the fuse goes into the box by the lift", StoryProp.Find("lift_fuse"), new Vector3(0.1f, 0f, 0.85f), "保险丝");
            yield return Film("lift_fuse", 1.2f, 4);
            yield return Until(() => s.LiftRepaired, 5f);
            yield return new WaitForSecondsRealtime(3.5f);
            Check("the lift is alive", s.LiftRepaired && !s.HasFuse);
            _player.TeleportTo(new Vector3(-5.6f, Under + 0.02f, -4.1f), Quaternion.identity);
            yield return Use("it can be called", Nearest("lift_call_0"), new Vector3(0.85f, 0f, -0.4f), "叫货梯");
            yield return Until(() => lift.IsOpen(0) && !lift.Busy, 20f);
            Check("its doors open", lift.IsOpen(0));
            yield return Aim(new Vector3(-5.4f, Under, -4.1f), new Vector3(-7.6f, Under + 1.3f, -4.1f));
            yield return Shot("six_3_lift");
            yield return WalkAlong(lift.Floors[0].Cabin.position);
            Check("one can walk in", lift.PlayerIn == 0, _player.transform.position.ToString("F2"));
            var up = Nearest("lift_go_2");
            Vector3 stood = _player.transform.position;
            yield return Aim(new Vector3(stood.x, Under, stood.z - 0.2f), At(up));
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("six_3b_panel");
            Check("and choose the hall", Prompt.Contains("一楼"), Prompt);
            yield return Press();
            yield return Until(() => !lift.Busy && lift.At == 2, 25f);
            yield return Until(() => lift.IsOpen(2), 6f);
            Check("and be taken there", lift.PlayerIn == 2 && Mathf.Abs(_player.transform.position.y - Hall) < 0.2f, _player.transform.position.ToString("F2"));
            yield return WalkAlong(new Vector3(-5.4f, 0f, -4.1f));
            Check("and walk out", lift.PlayerIn < 0 && _player.transform.position.x > -5.8f, _player.transform.position.ToString("F2"));

            // ---- 002
            var door2 = DoorNamed("Door_002");
            if (!door2.IsOpen) door2.Toggle(_player.gameObject, true);
            var lin = Who("lin6");
            yield return new WaitForSeconds(1.2f);
            yield return Aim(lin.transform.position + lin.transform.forward * 1.45f, lin.Gaze.position);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("six_4_cuff");
            yield return Aim(lin.transform.position + lin.transform.forward * 1.35f, lin.Face.position);
            Check("Miss Lin can be spoken to", Prompt.Contains("林女士"), Prompt);
            bool vial = s.HasInhibitor;
            Check("the inhibitor is still in a pocket", vial);
            Answers(0, 0);
            Talk.AutoPace = 1.0f;
            yield return Press();
            for (int i = 0; i < 6 && Talk.Active; i++)
            {
                yield return new WaitForSecondsRealtime(2.8f);
                yield return Shot("six_4b_lin_" + i);
            }
            Talk.AutoPace = 0.25f;
            yield return TalkedOut(60f);
            Check("she has given up her key, and been left the last ampoule", s.HasKey002 && s.GaveInhibitorToMsLin && !s.HasInhibitor);

            // ---- 005
            var door5 = DoorNamed("Door_005");
            Talk.AutoPace = 1.0f;
            yield return Do("005 can be knocked on again", door5.transform.position + new Vector3(0f, 0f, -1.15f), door5.transform.position + Vector3.up * 1.35f, "敲 005");
            yield return Until(() => door5.AjarAngle > 0f, 20f);
            yield return new WaitForSeconds(2.2f);
            yield return Shot("six_5_zhou");
            Talk.AutoPace = 0.25f;
            yield return TalkedOut(60f);
            Check("a man who trusts the player gives two keys and a hint", s.HasKey005 && s.HasOfficeKey && s.KnowsFrontCircuit && door5.AjarAngle == 0f);

            // ---- not yet
            var office = DoorNamed("Door_Office");
            yield return Do("the office is there, and not for the daytime", office.transform.position + new Vector3(0f, 0f, 1.1f), office.transform.position + Vector3.up * 1.3f, "管家办公室");
            yield return null;
            Check("it stays shut while he is looking", !office.IsOpen && office.Lock == DoorLock.Sealed);

            // ---- the afternoon
            var bed = FindFirstObjectByType<BedInteractable>();
            yield return Do("the bed will do until evening", bed.transform.position + new Vector3(0.3f, 0f, 1.2f), bed.transform.position + Vector3.up * 0.45f, "傍晚");
            Check("lying down ends the morning", _gm.IsEnded);
            yield return new WaitForSecondsRealtime(6f);
            yield return Shot("six_9_end_page");
            _gm.TurnPage();
            yield return Arrive();
            Check("and it is half past five, with everything carried over", _gm.Story.Phase == StoryPhase.LastHour && _gm.Story.GaveInhibitorToMsLin && _gm.Story.HasOfficeKey && _gm.Story.LiftRepaired && _gm.Story.HasControlGroupFile && _gm.Story.HasSealNotice);
        }

        // ------------------------------------------------------------------ by the card

        private StoryState Dusk(bool file, bool lin, bool shut)
        {
            var s = Past(StoryPhase.LastHour);
            s.HasControlGroupFile = file;
            s.GaveInhibitorToMsLin = lin;
            s.FinaleLockdown = shut;
            return s;
        }

        /// <summary>The key, the box, the card, the reader. Whoever is about is put where the test wants them.</summary>
        private IEnumerator TakeCard(bool film)
        {
            var s = _gm.Story;
            var office = DoorNamed("Door_Office");
            yield return Do("the office can be opened", office.transform.position + new Vector3(0f, 0f, 1.1f), office.transform.position + Vector3.up * 1.3f, s.HasOfficeKey ? "钥匙" : "撬");
            if (film) yield return Film("office_door", 1.4f, 5);
            yield return Until(() => s.OfficeOpened && office.IsOpen, 6f);
            yield return Settle();
            Check("it opens", s.OfficeOpened && office.IsOpen);
            var box = StoryProp.Find("cashbox");
            yield return At(At(box), new Vector3(-0.85f, 0f, 0f));
            yield return new WaitForSecondsRealtime(0.5f);
            if (film) yield return Shot("last_1_office_desk");
            Check("the tin box is on the desk", Prompt.Contains("铁盒"), Prompt);
            yield return Press();
            if (film) yield return Film("card_pickup", 3.0f, 10);
            yield return Until(() => s.HasMasterCard, 6f);
            yield return Settle();
            Check("the red card is in it", s.HasMasterCard && _gm.ObjectiveText.Contains("刷卡"), _gm.ObjectiveText);
        }

        private IEnumerator WalkOut(bool film)
        {
            var front = DoorNamed("Door_Front");
            yield return new WaitForSeconds(1.2f);
            _player.TeleportTo(new Vector3(0f, Hall + 0.02f, 8.2f), Quaternion.identity);
            _player.SetLook(0f, 0f);
            yield return new WaitForSecondsRealtime(0.3f);
            if (film) yield return Shot("last_5_open");
            Check("the front door is open", front.IsOpen && front.Lock == DoorLock.None);
            yield return WalkAlong(new Vector3(0f, 0f, 9.4f), new Vector3(0f, 0f, 11.4f));
            Check("through the door there is the porch, and it is not the end yet", !_gm.InEnding && _player.transform.position.z > 10.6f && _gm.ObjectiveText.Contains("院门"), _gm.ObjectiveText);
            if (film) yield return Shot("last_6_porch");
            yield return WalkAlong(new Vector3(0f, 0f, 14.2f), new Vector3(-3.4f, 0f, 19.4f), new Vector3(-3.4f, 0f, 24.2f));
            Check("the steps go down to the drive", !_gm.InEnding && _player.transform.position.y < Hall - 0.4f && _player.transform.position.z > 23.5f, _player.transform.position.ToString("F2"));
            if (film)
            {
                _player.SetLook(158f, -9f);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("last_7_house");
                _player.SetLook(8f, 0f);
                yield return new WaitForSecondsRealtime(0.3f);
                yield return Shot("last_8_gate");
            }
            yield return WalkAlong(new Vector3(-0.72f, 0f, 29.2f), new Vector3(-0.72f, 0f, 32.6f));
            Check("and the gate is the way out", _gm.InEnding, _player.transform.position.ToString("F2"));
        }

        private IEnumerator CardWay()
        {
            yield return Begin(Dusk(true, true, false));
            yield return LastHourByCard();
        }

        private IEnumerator LastHourByCard()
        {
            var s = _gm.Story;
            Talk.AutoPace = 0.25f;
            _inspector = FindFirstObjectByType<InspectorAI>();
            Check("half past five: the nurse is out, and the clock runs", s.Phase == StoryPhase.LastHour && _inspector != null && _gm.Chapter.Countdown.StartsWith("距封楼 2"), _gm.Chapter.Countdown);
            Check("with 002 awake, Miss Lin is not among those who wander", Sick("lin") == null && DoorNamed("Door_002").Lock == DoorLock.Sealed);
            var gate = DoorNamed("Door_Gate");
            Check("the gate on the stairs is as the butler said", gate.Lock == (s.FinaleLockdown ? DoorLock.Sealed : DoorLock.None));
            Quiet(true);

            // ---- a reader without a card
            var reader = StoryProp.Find("reader");
            yield return Use("the reader is by the door", reader, new Vector3(0f, 0f, -0.8f), "读卡器");
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("last_0_reader");
            Check("and wants a card", !s.BoltsDrawn && DoorNamed("Door_Front").Lock == DoorLock.Sealed);

            yield return TakeCard(true);

            // ---- the swipe; and she comes in between
            yield return Use("the card goes in the reader", reader, new Vector3(0.05f, 0f, -0.72f), "刷");
            yield return Film("swipe", 1.6f, 10);
            yield return new WaitForSeconds(0.3f);
            yield return Shot("last_2_green");
            Quiet(false);
            _inspector.PutAt(new Vector3(4.6f, Hall, 5.0f), -45f);
            yield return Aim(new Vector3(0.2f, Hall, 8.6f), new Vector3(4.6f, Hall + 1.4f, 5.0f));
            yield return Shot("last_3_cut_off");
            yield return Until(() => s.LinHelped, 5f);
            Check("with the nurse in the way, Miss Lin makes herself heard", s.LinHelped && _inspector.TimesDrawnAway == 1);
            yield return new WaitForSeconds(1.0f);
            yield return Shot("last_3b_lin_calls");
            Check("and the nurse turns and goes", _inspector.Current == InspectorAI.State.Investigate && !_inspector.SeesPlayer, $"{_inspector.Current}, path {_inspector.Agent.hasPath} {_inspector.Agent.pathStatus}, {_inspector.Agent.remainingDistance:F1} m to {_inspector.Agent.destination.ToString("F1")}");
            float hp = _player.Health;
            yield return Until(() => s.BoltsDrawn, 9f);
            Check("the bolts draw, and nobody has been shot", s.BoltsDrawn && _player.Health >= hp, $"health {_player.Health}");
            yield return Until(() => _inspector.transform.position.y < Hall - 0.5f, 20f);
            Check("she is on her way down the stairs", _inspector.transform.position.y < Hall - 0.5f, _inspector.transform.position.ToString("F1"));
            yield return WalkOut(true);
            EndingStage.Speed = 1.6f;
            yield return WatchEnding(Ending.Lucid, "最后一次清醒");

            // ---- and back to half past five
            _gm.TurnPage();
            yield return Arrive();
            Check("a finished story is taken up again at half past five", !_gm.AtTitle && _gm.Story.Phase == StoryPhase.LastHour && _gm.Story.Ending == 0 && !_gm.Story.HasMasterCard && !_gm.Story.LinHelped && _gm.Story.GaveInhibitorToMsLin && !string.IsNullOrEmpty(_gm.Story.Dusk),
                $"{_gm.Story.Phase}, ending {_gm.Story.Ending}");
        }

        // ------------------------------------------------------------------ by the crowbar

        private IEnumerator CrowbarWay()
        {
            var past = Dusk(false, false, true);
            past.HasOfficeKey = past.KnowsFrontCircuit = false;
            yield return Begin(past);
            var s = _gm.Story;
            _inspector = FindFirstObjectByType<InspectorAI>();
            Check("shut in: a guest is loose in the hall, and 002 stands open", Sick("guest_b") != null && Sick("guest_b").transform.position.y > 2.5f && Sick("lin") != null && DoorNamed("Door_002").IsOpen);
            Quiet(true);
            var front = DoorNamed("Door_Front");
            yield return Use("the crowbar is under the stairs", StoryProp.Find("stash"), new Vector3(0.6f, 0f, 1.1f), "撬棍");
            yield return new WaitForSeconds(1.6f);
            yield return Settle();
            Check("and now it is not", s.HasCrowbar);

            // ---- the gate
            var gate = DoorNamed("Door_Gate");
            yield return Aim(new Vector3(1.0f, 0f, -5.55f), gate.LeverFacing(new Vector3(1.0f, 1f, -5.5f)).position);
            Check("the chain on the gate can be broken", Prompt.Contains("撬"), Prompt);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot("last_6_gate");
            yield return Press();
            yield return Film("pry_gate", 3.0f, 8);
            yield return Until(() => s.GateForced, 5f);
            yield return Settle();
            Check("it is", s.GateForced && gate.IsOpen);

            // ---- the front door, with the current on: a bolt is a bolt
            yield return Aim(new Vector3(0f, Hall, 9.1f), front.LeverFacing(new Vector3(0f, Hall + 1f, 9f)).position);
            Check("with the current on, the bar still has the bolts to work on", Prompt.Contains("插销"), Prompt);
            yield return Press();
            yield return Settle(8f);
            Check("one of the two breaks, and the door stays shut", s.FrontBolts == 1 && !s.DoorForced && !front.IsOpen, $"bolts {s.FrontBolts}");

            // ---- the breaker, not knowing which
            var breaker = StoryProp.Find("breaker");
            Vector3 standAt = new Vector3(1.0f, Under, 1.7f);
            yield return Do("not knowing the breaker, one has to try them", standAt, At(breaker) + Vector3.left * 0.1f, "一个一个");
            yield return Until(() => PowerGrid.Instance.IsCut, 6f);
            yield return Settle();
            Check("and the front door's goes in the end", PowerGrid.Instance.IsCut && s.KnowsFrontCircuit);

            // ---- left to herself, the nurse puts it back
            _player.TeleportTo(Mark("Mark_DormSpawn"), Quaternion.identity);
            foreach (var g in InfectedAI.All) g.gameObject.SetActive(false);
            _inspector.enabled = true;
            _inspector.Agent.isStopped = false;
            _inspector.PutAt(new Vector3(1.2f, Hall, 6.6f), 180f);
            _inspector.OnPowerCut();
            Time.timeScale = 3f;
            float t0 = Time.time;
            yield return Until(() => !PowerGrid.Instance.IsCut, 50f);
            Time.timeScale = 1f;
            Check("the nurse walks from the hall to the box and puts it back", !PowerGrid.Instance.IsCut && _inspector.transform.position.y < -2.5f, $"{Time.time - t0:F0} s, at {_inspector.transform.position.ToString("F1")}");
            Quiet(true);

            // ---- again, and quickly
            yield return Do("the second time one knows which", standAt, At(breaker) + Vector3.left * 0.1f, "第三个闸");
            yield return Until(() => PowerGrid.Instance.IsCut, 6f);
            yield return Settle();
            _player.TeleportTo(new Vector3(-3.4f, Hall + 0.02f, 3.2f), Quaternion.identity);
            _player.SetLook(28f, 2f);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("last_7_hall_dark");
            yield return Use("a card is no use now", StoryProp.Find("reader"), new Vector3(0f, 0f, -0.8f), "没有电");
            Check("the dark does not open it while a bolt holds", !s.DoorForced && !front.IsOpen);
            yield return Aim(new Vector3(0f, Hall, 9.1f), front.LeverFacing(new Vector3(0f, Hall + 1f, 9f)).position);
            Check("but the bar is: there is the second bolt", Prompt.Contains("插销"), Prompt);
            yield return Press();
            yield return Film("pry_front_1", 3.0f, 8);
            yield return Settle(8f);
            yield return Until(() => s.DoorForced, 4f);
            Check("the front door gives", s.DoorForced && front.IsOpen && s.FrontBolts == 2);
            yield return WalkOut(true);
            EndingStage.Speed = 1.6f;
            yield return WatchEnding(Ending.Fled, "仓皇脱身");
        }

        /// <summary>The other order: the bolts first, with the current on, and then the magnets one way or the other.</summary>
        private IEnumerator BoltsFirst()
        {
            StoryState Broken()
            {
                var past = Dusk(false, false, false);
                past.HasCrowbar = past.KnowsFrontCircuit = true;
                past.FrontBolts = 2;
                return past;
            }
            yield return Begin(Broken());
            var s = _gm.Story;
            Quiet(true);
            var front = DoorNamed("Door_Front");
            Check("two broken bolts do not open a door the magnets hold", front.Lock == DoorLock.Sealed && !front.IsOpen && _gm.ObjectiveText.Contains("磁锁"), _gm.ObjectiveText);
            yield return Aim(new Vector3(0f, Hall, 9.1f), front.LeverFacing(new Vector3(0f, Hall + 1f, 9f)).position);
            Check("they can be forced", Prompt.Contains("硬撬"), Prompt);
            yield return Press();
            yield return Settle(8f);
            Check("not at the first go", !s.DoorForced && !front.IsOpen);
            yield return Aim(new Vector3(0f, Hall, 9.1f), front.LeverFacing(new Vector3(0f, Hall + 1f, 9f)).position);
            yield return Press();
            yield return Settle(8f);
            yield return Until(() => s.DoorForced, 4f);
            Check("at the second the door comes off them", s.DoorForced && front.IsOpen);

            // ---- or the breaker, from two floors down
            yield return Begin(Broken());
            s = _gm.Story;
            Quiet(true);
            front = DoorNamed("Door_Front");
            var breaker = StoryProp.Find("breaker");
            yield return Do("or the breaker can be pulled", new Vector3(1.0f, Under, 1.7f), At(breaker) + Vector3.left * 0.1f, "第三个闸");
            yield return Until(() => s.DoorForced, 6f);
            yield return new WaitForSeconds(1.5f);
            Check("and with nothing left to hold it the door opens by itself", PowerGrid.Instance.IsCut && s.DoorForced && front.IsOpen && front.Lock == DoorLock.None);
            Check("which the slip knows", _gm.ObjectiveText.Contains("跑出去"), _gm.ObjectiveText);
            PowerGrid.Instance.Restore();
            yield return new WaitForSeconds(0.5f);
            Check("the current coming back does not shut it again", front.IsOpen && front.Lock == DoorLock.None);
        }

        // ------------------------------------------------------------------ saving

        /// <summary>Saved by hand in a corridor, the game closed, and opened again: the same corridor.</summary>
        private IEnumerator SaveFlow()
        {
            yield return Begin(Past(StoryPhase.NightFive));
            Quiet(true);
            Vector3 spot = Mark("Mark_MeetLin") + new Vector3(0.4f, 0.02f, 0.3f);
            const float yaw = 123f;
            _player.TeleportTo(spot, Quaternion.Euler(0f, yaw, 0f));
            _player.SetLook(yaw, 9f);
            _player.SetCrouching(true);
            yield return new WaitForSeconds(0.8f);
            spot = _player.transform.position;
            Check("in an empty corridor nothing stands in the way of saving", _gm.SaveRefusal.Length == 0, _gm.SaveRefusal);
            _gm.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("save_1_pause");
            Check("saving from the pause page works", _gm.SaveHere());
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("save_2_saved");
            _gm.SetPaused(false);
            var kept = StorySave.Peek;
            Check("the save knows where, and when", kept != null && kept.HasPlace && Vector3.Distance(kept.Place, spot) < 0.2f && kept.PlaceCrouched && kept.SavedOn.Length > 0,
                kept == null ? "nothing kept" : $"{kept.Place.ToString("F1")} {kept.SavedOn}");

            // ---- the game is closed, and opened
            _player.TeleportTo(Mark("Mark_DormSpawn"), Quaternion.identity);
            StorySave.ForgetMemory();
            StorySave.LoadFromDisk();
            _gm.RestartNight(false);
            yield return Arrive();
            Quiet(true);
            yield return new WaitForSecondsRealtime(0.6f);
            Vector3 now = _player.transform.position;
            Check("coming back, one stands where one saved, looking the same way", Vector3.Distance(Flat(now), Flat(spot)) < 0.4f && Mathf.Abs(now.y - spot.y) < 0.3f &&
                Mathf.Abs(Mathf.DeltaAngle(_player.transform.eulerAngles.y, yaw)) < 2f && _player.IsCrouching, $"{now.ToString("F1")} yaw {_player.transform.eulerAngles.y:F0}");
            Check("and nobody's round begins on top of it", Threats.NearestDistance(now) > 6f, $"{Threats.NearestDistance(now):F1} m");
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 1.5f);
            yield return Shot("save_3_back");

            // ---- where there is no saving
            var lift = GoodsLift.Instance;
            _player.TeleportTo(lift.Floors[1].Cabin.position + Vector3.up * 0.05f, Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            Check("in the lift there is no saving, and the page says why", _gm.SaveRefusal.Contains("货梯") && !_gm.SaveHere(), _gm.SaveRefusal);
            _gm.SetPaused(true);
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("save_4_refused");
            _gm.SetPaused(false);
            Check("the earlier save is still the one kept", StorySave.Peek.HasPlace && Vector3.Distance(StorySave.Peek.Place, spot) < 0.2f);

            // ---- and the title screen
            _gm.ReturnToTitle();
            yield return Arrive();
            yield return new WaitForSecondsRealtime(4.5f);
            Check("the title offers to go on from it", _gm.AtTitle && _gm.CanContinue);
            yield return Shot("save_5_title");
        }

        // ------------------------------------------------------------------ the other two

        private IEnumerator OtherEndings()
        {
            // With the papers, and nobody told: in through the office with the bar.
            var papers = Dusk(true, false, false);
            papers.HasOfficeKey = false;
            papers.HasCrowbar = true;
            papers.TrustMrZhou = false;
            yield return Begin(papers);
            Quiet(true);
            yield return TakeCard(false);
            yield return Use("the card goes in the reader once more", StoryProp.Find("reader"), new Vector3(0.05f, 0f, -0.72f), "刷");
            yield return Until(() => _gm.Story.BoltsDrawn, 12f);
            yield return WalkOut(false);
            EndingStage.Speed = 1.6f;
            yield return WatchEnding(Ending.Exposed, "失控档案");

            // Dying late does not leave one without time.
            var late = Dusk(true, false, false);
            yield return Begin(late);
            Quiet(true);
            _gm.Story.Elapsed = 29 * 60f / LastHour.Pace;
            yield return new WaitForSeconds(0.3f);
            Check("ten minutes to six, the alarm is on", _gm.Story.AlarmOn);
            yield return new WaitForSeconds(1f);
            _player.TeleportTo(new Vector3(-3.4f, Hall + 0.02f, 3.2f), Quaternion.identity);
            _player.SetLook(28f, 2f);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot("last_8_alarm");
            _gm.Commit();
            _player.TakeDamage(999f, "self-test", _player.transform.position + Vector3.forward);
            yield return new WaitForSecondsRealtime(0.5f);
            _gm.RestartNight(false);
            yield return Arrive();
            Check("after a death there is still time to make it", (30 * 60f - _gm.Story.Elapsed * LastHour.Pace) / LastHour.Pace > 200f, _gm.Chapter.Countdown);

            // Six o'clock.
            Quiet(true);
            yield return new WaitForSecondsRealtime(1.5f);
            _gm.Story.Elapsed = (30 * 60f - 8f) / LastHour.Pace;
            yield return new WaitForSeconds(1.0f);
            yield return Shot("last_9_last_seconds");
            EndingStage.Speed = 1.6f;
            yield return WatchEnding(Ending.CheckedIn, "第六日入住");

            // Or of one's own accord.
            _gm.TurnPage();
            yield return Arrive();
            yield return new WaitForSecondsRealtime(_gm.IntroDuration + 0.5f);
            Quiet(true);
            var bed = FindFirstObjectByType<BedInteractable>();
            Vector3 by = bed.transform.position + new Vector3(0.3f, 0f, 1.2f), on = bed.transform.position + Vector3.up * 0.45f;
            Answers(0);
            yield return Do("the bed is still there", by, on, "不走了");
            yield return TalkedOut();
            Check("one may lie down and get up again", !_gm.IsOver);
            Answers(1);
            yield return Press();
            yield return Until(() => _gm.IsOver, 12f);
            Check("or not get up", _gm.InEnding && _gm.Story.Ending == (int)Ending.CheckedIn);
            yield return new WaitForSecondsRealtime(2f);
            EndingStage.Instance.Hurry();
            yield return Until(() => _gm.IsEnded, 6f);
            Check("the pictures can be skipped", _gm.IsEnded);
            EndingStage.Speed = 1f;
        }

        // ------------------------------------------------------------------ what the straight way leaves out

        private IEnumerator OtherChoices()
        {
            // ---- the tea, drunk, and the bar simply taken
            var five = Past(StoryPhase.DayFive);
            five.MetButler = five.HasKeyring = true;
            yield return Begin(five);
            var tea = StoryProp.Find("tea");
            Answers(0);
            yield return Do("the cup marked 08 is there to be drunk", At(tea) + new Vector3(0.9f, -1.0f, 0f), At(tea), "08");
            yield return TalkedOut();
            Check("it is drunk", _gm.Story.DrankTea && !_gm.Story.RefusedTea);
            Answers(2);
            yield return Do("the tools can be counted otherwise", new Vector3(-2.35f, Under, 1.75f), At(StoryProp.Find("inventory")), "清点");
            yield return TalkedOut();
            Check("the crowbar is simply carried off", _gm.Story.Tool == ToolAction.Loud && _gm.Story.HasCrowbar && GameObject.Find("Crowbar_OnNail") == null);
            var carried = _gm.Story.Next(StoryPhase.NightFive);
            yield return Jump(carried);
            Quiet(true);
            Check("it is still in hand at night", _gm.Story.HasCrowbar && _gm.Story.DrankTea && GameObject.Find("Crowbar_OnNail") == null);

            // ---- a loud night, and what the butler makes of it
            var six = carried.Next(StoryPhase.DaySix);
            six.PriedTreatment = six.ShortcutOpened = six.TreatmentOpened = six.HasControlGroupFile = six.HasInhibitor = true;
            six.TrustMrZhou = false;
            yield return Begin(six);
            var traces = new List<string>();
            int level = _gm.Story.CountSuspicion(traces);
            Check("the missing bar, the bent lock and the plate are all found", traces.Contains("hook") && traces.Contains("lock") && traces.Contains("hatch") && level >= 5, $"{level}: {string.Join(" ", traces)}");
            foreach (string t in traces) Check("laid out on the counter: " + t, GameObject.Find("Trace_" + t) != null);
            yield return Aim(new Vector3(-0.22f, Hall, 0.5f), new Vector3(-0.22f, Hall + 1.06f, 1.26f));
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot("six_7_traces_loud");
            var butler = Who("butler6");
            yield return Aim(butler.transform.position + butler.transform.forward * 1.2f, butler.Face.position);
            Answers(1);
            yield return Press();
            yield return TalkedOut(60f);
            Check("giving the bar back softens it, but the gate is still to be shut", _gm.Story.ReturnedTool && !_gm.Story.HasCrowbar && _gm.Story.SuspicionLevel == level - 2 && _gm.Story.FinaleLockdown == (level - 2 >= StoryState.Suspected), $"{_gm.Story.SuspicionLevel}");

            // ---- a door that does not open, and an ampoule kept
            var door5 = DoorNamed("Door_005");
            yield return Do("005, who trusts nobody, can be knocked on", door5.transform.position + new Vector3(0f, 0f, -1.15f), door5.transform.position + Vector3.up * 1.35f, "敲 005");
            yield return TalkedOut(40f);
            Check("he gives the one key, and a word about a breaker", _gm.Story.HasKey005 && !_gm.Story.HasOfficeKey && _gm.Story.KnowsFrontCircuit);
            var lin = Who("lin6");
            yield return Aim(lin.transform.position + lin.transform.forward * 1.35f, lin.Face.position);
            Answers(2, 1);
            yield return Press();
            yield return TalkedOut(60f);
            Check("the ampoule can be kept", _gm.Story.KeptInhibitor && _gm.Story.HasInhibitor && !_gm.Story.GaveInhibitorToMsLin);

            // ---- what was in the tea
            var last = _gm.Story.Next(StoryPhase.LastHour);
            last.LiftRepaired = last.CheckedRegister = last.HasKey002 = true;
            yield return Begin(last);
            Quiet(true);
            Answers(0);
            Time.timeScale = 4f;
            yield return Until(() => _gm.Chapter.Spell > 0.3f, 30f);
            Time.timeScale = 1f;
            Check("the tea comes back in the last hour", _gm.Story.HadSpell && _gm.Chapter.Spell > 0f);
            yield return new WaitForSeconds(0.8f);
            yield return Shot("last_10_spell");
            yield return TalkedOut(30f);
            Check("and the ampoule stops it", _gm.Story.UsedInhibitor && !_gm.Story.HasInhibitor);

            // ---- the sheet handed over can be had back
            var gave = Dusk(false, false, false);
            gave.GaveUpFile = gave.OfficeOpened = true;
            yield return Begin(gave);
            Quiet(true);
            yield return Use("a sheet given up to the butler lies in his office", StoryProp.Find("file_back"), new Vector3(-0.85f, 0f, 0f), "剂量单");
            yield return Settle();
            yield return new WaitForSeconds(0.6f);
            Check("and can be taken back", _gm.Story.HasControlGroupFile);

            // ---- she has the whole house to count tonight
            _inspector = FindFirstObjectByType<InspectorAI>();
            foreach (var g in InfectedAI.All) g.gameObject.SetActive(false);
            _player.TeleportTo(Mark("Mark_DormSpawn"), Quaternion.identity);
            DoorNamed("Door_Dorm").SetOpenNow(false);
            _inspector.enabled = true;
            _inspector.Agent.isStopped = false;
            _inspector.PutAt(new Vector3(-5.1f, Hall, 2.0f), 180f);
            float low = 9f;
            Time.timeScale = 5f;
            float end = Time.realtimeSinceStartup + 30f;
            while (low > 0.3f && Time.realtimeSinceStartup < end) { low = Mathf.Min(low, _inspector.transform.position.y); yield return null; }
            Time.timeScale = 1f;
            Check("her round takes her from the hall to the guest floor", low < 0.3f, $"lowest {low:F1}, now {_inspector.transform.position.ToString("F1")} {_inspector.Current}");
            Talk.Auto = null;
        }
    }
}
