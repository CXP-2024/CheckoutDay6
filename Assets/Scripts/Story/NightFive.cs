using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Night five, 22:00. The people from this morning are out of their rooms. Three sides:
    /// the player, the nurse with the gun, and whoever the drug has let go of tonight.
    /// The treatment room can be got into two ways, loud (a crowbar) or dark (the power out).
    /// </summary>
    public class NightFive : Chapter
    {
        public override string TitleLine => "第五日 · 夜";
        public override string TitleSubLine => "22:00　员工宿舍";
        public override int ClockStart => 22 * 3600;

        private bool _met;
        private float _bothSince = -1f;
        private bool _announcedDark;

        private bool HasBoth => S.HasControlGroupFile && S.HasInhibitor;

        public override string Objective
        {
            get
            {
                if (HasBoth) return "回宿舍躺下，等天亮";
                if (S.TreatmentOpened) return S.HasControlGroupFile ? "拿走疗程室冷柜里的抑制剂" : S.HasInhibitor ? "在疗程室找到剂量单" : "在疗程室找剂量单和抑制剂";
                return Dark ? "停电了，快去推开疗程室的门" : "想办法进疗程室，查清茶里有什么";
            }
        }

        public override List<ChapterTask> Tasks
        {
            get
            {
                var t = new List<ChapterTask>();
                if (HasBoth)
                {
                    t.Add(ChapterTask.Tip("出疗程室左转，走到头再右转"));
                    t.Add(ChapterTask.Tip("宿舍：左手边，最里面那扇门"));
                    return t;
                }
                if (!S.TreatmentOpened)
                {
                    t.Add(ChapterTask.Tip(Dark ? "疗程室：档案室对面" : "疗程室：档案室对面，门边亮着红灯"));
                    if (Dark)
                    {
                        t.Add(ChapterTask.Tip("电一来，门又会锁上"));
                        return t;
                    }
                    t.Add(ChapterTask.Tip("门是电锁。两个办法，做一个就行："));
                    t.Add(new ChapterTask(S.SabotagedBreaker ? "断电：去备餐间，插上电水壶" : "断电：去楼下配电室，拉下总闸", false));
                    t.Add(new ChapterTask(S.HasCrowbar ? "撬门：撬棍在身上，到门口按 E，很响"
                        : S.Tool == ToolAction.Stashed ? "撬门：撬棍藏在楼下，楼梯底下" : "撬门：撬棍在工具间，从配电室绕进去", false));
                }
                else
                {
                    t.Add(new ChapterTask("剂量单：进门左手，靠墙的铁桌上", S.HasControlGroupFile));
                    t.Add(new ChapterTask("抑制剂：进门右手，亮着灯的药品冷柜", S.HasInhibitor));
                }
                return t;
            }
        }

        public override void Dress()
        {
            // She could not bear them. Those the player left, she has seen to herself.
            for (int i = 0; i < 3; i++) StoryProp.Find("lamp_" + i)?.SetLit(false);
            Lock("Door_002", DoorLock.None);
            var d = Door("Door_002");
            if (d != null) d.SetOpenNow(true);
            Lock("Door_005", DoorLock.Sealed, "周先生", S.TrustMrZhou
                ? "（门里，压得极低）是你。她们怕光，也怕那个护士的枪。别停在这儿。"
                : "（门后有什么很重的东西，被一点一点顶了过来。）");
            Lock("Door_008", DoorLock.Sealed);
            Lock("Door_Stairs", DoorLock.None);
            Lock("Door_Archive", DoorLock.Sealed, "", "（锁芯是新换的，还带着油。）");
            Lock("Door_Dining", DoorLock.None);
            Lock("Door_Treatment", S.TreatmentOpened ? DoorLock.None : DoorLock.Sealed, "", "（电磁锁，拉不动。要么断电，要么拿撬棍撬。）");
            Lock("Door_Bolt", DoorLock.None);
            Lock("Door_Tools", DoorLock.Sealed, "", "（工具间从里面闩上了。配电室那边也许能绕过去。）");

            var nurse = Object.FindFirstObjectByType<InspectorAI>();
            var route = GameObject.Find("PatrolNightFive");
            if (nurse != null && route != null)
            {
                // A bare hook in the tool room means somebody walks down to look at it tonight.
                var pts = new List<Transform>();
                foreach (Transform t in route.transform)
                    if (S.Tool == ToolAction.Loud || !t.name.StartsWith("Below")) pts.Add(t);
                nurse.PatrolPoints = pts.ToArray();
            }
        }

        public override void Open(bool resumed)
        {
            if (resumed)
            {
                G.Say("", S.TreatmentOpened ? "又是宿舍的天花板。疗程室的门，已经开了。" : "又是宿舍的天花板。外面有人在走，不止一个。", 4f, 1.5f);
                return;
            }
            G.Say("广播", "各位员工，晚上好。今夜部分住客睡眠不安，如遇走动，请勿搭话。", 5f, G.IntroDuration);
            G.Say("", "（写着 08 的那只杯子，送去了疗程室。档案室对面，亮红灯的那扇门。）", 5f, G.IntroDuration + 0.2f);
        }

        public override void Tick(float dt)
        {
            if (!_met && !S.SawLin && P != null && P.transform.position.z > -5.1f && P.transform.position.y > -1f) Meet();
            if (PowerGrid.Instance != null && PowerGrid.Instance.IsCut && !_announcedDark)
            {
                _announcedDark = true;
                S.PowerCutOnce = true;
                if (!S.TreatmentOpened) Lock("Door_Treatment", DoorLock.None);
                G.Say("", "整层都黑了。疗程室的锁“咔”地松开了。得赶在来电以前进去。", 4f, 1.2f);
                G.ObjectiveChanged();
            }
            else if (_announcedDark && PowerGrid.Instance != null && !PowerGrid.Instance.IsCut)
            {
                _announcedDark = false;
                if (!S.TreatmentOpened)
                {
                    Lock("Door_Treatment", DoorLock.Sealed);
                    G.Say("", "来电了。疗程室的门又锁上了。", 3.4f);
                }
                G.ObjectiveChanged();
            }
            if (HasBoth && _bothSince < 0f) _bothSince = Time.time;
        }

        /// <summary>
        /// The first thing seen on leaving the dormitory: a woman in this morning's clothes under
        /// the green sign with her back turned, and a torch coming round the far corner at her.
        /// Nobody is puppeted; the two are only put where they will meet.
        /// </summary>
        private void Meet()
        {
            _met = true;
            S.SawLin = true;
            InfectedAI lin = null;
            foreach (var i in InfectedAI.All) if (i.Id == "lin") lin = i;
            var nurse = Object.FindFirstObjectByType<InspectorAI>();
            var a = GameObject.Find("Mark_MeetLin");
            var b = GameObject.Find("Mark_MeetNurse");
            if (lin == null || nurse == null || a == null || b == null) return;
            lin.StandAt(a.transform.position, a.transform.eulerAngles.y);
            nurse.PutAt(b.transform.position, b.transform.eulerAngles.y);
            nurse.BeginInvestigate(a.transform.position, nurse.PatrolSpeed, false);
            nurse.Unaware(6f);
        }

        // ------------------------------------------------------------------ doors

        public override string DoorPrompt(DoorInteractable door)
        {
            if (door.name == "Door_Treatment" && door.Lock == DoorLock.Sealed)
                return S.HasCrowbar ? "[E] 用撬棍撬开疗程室" : "[E] 疗程室（锁着）";
            if (door.name == "Door_Bolt" && !door.IsOpen && !Inside()) return "[E] 通疗程室的门（插着）";
            return null;
        }

        /// <summary>The bolt on the door between the dining room and the treatment room is on the treatment side.</summary>
        private bool Inside() => P.transform.position.z > -1.4f;

        public override bool DoorUsed(DoorInteractable door)
        {
            if (door.name == "Door_Treatment")
            {
                if (door.Lock == DoorLock.Sealed)
                {
                    if (!S.HasCrowbar) return false;
                    P.Actions.Pry(door.LeverFacing(P.transform.position).position + Vector3.up * 0.24f, () =>
                    {
                        SoundEmitter.Emit(door.transform.position, 20f, SoundCategory.PlayerDoorOrProp, P.gameObject);
                        OpenTreatment(door);
                    });
                    return true;
                }
                if (!S.TreatmentOpened) { OpenTreatment(door); return true; }
            }
            if (door.name == "Door_Bolt" && !door.IsOpen && !Inside())
            {
                GameAudio.Instance?.PlayRattle(door.transform.position);
                P.Actions.TouchDoor(door, 0.5f);
                SoundEmitter.Emit(door.transform.position, 4.5f, SoundCategory.PlayerDoorOrProp, P.gameObject);
                G.SayNow("", "插销在里面那一侧。", 2.4f);
                return true;
            }
            return false;
        }

        private void OpenTreatment(DoorInteractable door)
        {
            door.Lock = DoorLock.None;
            door.Toggle(P.gameObject, P.IsCrouching);
            S.TreatmentOpened = true;
            PowerGrid.Instance?.KillLockLamp();
            G.Say("", "（剂量单该在左边的桌上。右手边亮着灯的，是药品冷柜。）", 5f, 1.4f);
            G.ObjectiveChanged();
            G.Commit();
        }

        // ------------------------------------------------------------------ things

        private static bool Dark => PowerGrid.Instance != null && PowerGrid.Instance.IsCut;

        public override string PropPrompt(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "crowbar": return !S.HasCrowbar ? "[E] 取下撬棍" : "";
                case "stash": return !S.HasCrowbar ? "[E] 把撬棍抽出来" : "";
                case "kettle": return S.SabotagedBreaker && !Dark ? "[E] 插上电水壶" : "";
                case "breaker": return !Dark ? "[E] 拉下总闸" : "";
                case "hatch_up": return S.ShortcutOpened ? "[E] 爬上去（布草间）" : S.HasCrowbar ? "[E] 撬开头顶的盖板" : "";
                case "hatch_down": return S.ShortcutOpened ? "[E] 爬下去（工具间）" : "";
            }
            return "";
        }

        public override void PropUsed(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "crowbar":
                case "stash":
                    P.Actions.Handle(prop.Hand, 0.25f, false, () =>
                    {
                        S.HasCrowbar = true;
                        GameAudio.Instance?.PlayMetal(prop.transform.position);
                        SoundEmitter.Emit(prop.transform.position, 5f, SoundCategory.PlayerDoorOrProp, P.gameObject);
                        if (prop.Part != null) prop.Part.gameObject.SetActive(false);
                        G.Say("", "撬棍，冷的，比想的沉。", 2.6f);
                        G.ObjectiveChanged();
                        G.Commit();
                    });
                    break;
                case "kettle":
                    P.Actions.Handle(prop.Hand, 0.3f, false, () =>
                    {
                        GameAudio.Instance?.PlayKettle(prop.transform.position);
                        G.Say("", "水壶响了起来。灯暗了一下，又暗了一下——", 3.2f);
                        PowerGrid.Instance?.CutSoon(4.2f);
                    });
                    break;
                case "breaker":
                    P.Actions.Handle(prop.Hand, 0.35f, false, () => PowerGrid.Instance?.Cut(true));
                    break;
                case "hatch_up":
                    if (S.ShortcutOpened) Climb("Mark_HatchTop");
                    else G.StartCoroutine(ForceHatch(prop.transform.position));
                    break;
                case "hatch_down":
                    Climb("Mark_HatchBottom");
                    break;
            }
        }

        /// <summary>Up the ladder in the dark with the bar over one's head: heard, not seen.</summary>
        private System.Collections.IEnumerator ForceHatch(Vector3 at)
        {
            yield return G.Blink(3.0f, () =>
            {
                GameAudio.Instance?.PlayLadder();
                G.StartCoroutine(Strain(at));
            });
            S.ShortcutOpened = true;
            SoundEmitter.Emit(at, 12f, SoundCategory.PlayerDoorOrProp, P.gameObject);
            PhaseDirector.Instance?.Refresh();
            G.Say("", "锁扣崩了。上面是布草间。从今往后，这儿都能走。", 4f);
            G.Commit();
        }

        private static System.Collections.IEnumerator Strain(Vector3 at)
        {
            yield return new WaitForSeconds(1.2f);
            for (int i = 0; i < 3; i++)
            {
                GameAudio.Instance?.PlayPry(at, i);
                yield return new WaitForSeconds(0.6f);
            }
        }

        private void Climb(string to)
        {
            var mark = GameObject.Find(to);
            if (mark == null) return;
            G.StartCoroutine(G.Blink(1.1f, () =>
            {
                GameAudio.Instance?.PlayLadder();
                P.TeleportTo(mark.transform.position + Vector3.up * 0.03f, mark.transform.rotation);
            }));
        }

        public override void NoteClosed(NoteInteractable note)
        {
            if (note.NoteId != "control_file" || S.HasControlGroupFile) return;
            S.HasControlGroupFile = true;
            G.MarkConsumed(note.PersistId);
            G.Say("", S.DrankTea ? "08 号。今天早上那一格，打了勾。" : "08 号。今天早上那一格，也打了勾。他们以为你喝了。", 4.5f);
            if (!S.HasInhibitor) G.Say("", "单子上说还剩一支强效抑制剂，能压住发作。就在这屋的冷柜里。", 5f);
            note.OnTaken();
            G.ObjectiveChanged();
            G.Commit();
        }

        public override void ItemPicked(ItemId item)
        {
            if (item != ItemId.Inhibitor) return;
            S.HasInhibitor = true;
            G.Say("", "最后一支抑制剂，能压住发作。标签上写着：仅限撤离人员。", 4f);
            G.ObjectiveChanged();
        }

        // ------------------------------------------------------------------ the end of the night

        public override string BedPrompt => HasBoth ? "[E] 躺下，等天亮" : "[E] 床";

        public override bool TryBed()
        {
            if (!HasBoth)
            {
                G.Say("", !S.HasControlGroupFile ? "睡不着。得先去疗程室，弄清楚那杯茶里是什么。" : "还不能睡。疗程室冷柜里那支抑制剂还没拿。", 3.4f);
                return false;
            }
            if (Threats.AnyoneAlerted)
            {
                G.Say("", "外面的还没走。现在躺下等于送死。", 2.6f);
                return false;
            }
            return true;
        }

        public override StoryPhase? Next => null;
        public override string EndWhen => "第六日　18:00　封楼";
        public override string EndHead => "第五夜结束";
        public override string EndLine => "天一亮，她会什么都不记得。";
        public override string[] EndNotes
        {
            get
            {
                var t = NightTally;
                return new[] { t[0], t[1], t[2], "我是 08 号。", "抑制剂，只有一支。" };
            }
        }
        public override string[] EndLast => new[] { "接班的人：", "——别来。" };
        public override string EndHint => "未完";
    }
}
