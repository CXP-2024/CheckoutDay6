using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Day six, half past five to six. One door leads out, and it is shut twice: magnets that
    /// live on the current and bolts that live on a motor. A card opens both. Without one, the
    /// current can be cut in the power room and the bolts broken with a crowbar, before
    /// somebody walks down and puts the current back. How to get up there, with what, and past
    /// whom, is the player's business; at eighteen hundred it is over.
    /// </summary>
    public class LastHour : AfterDark
    {
        public override string TitleLine => "第六日 · 暮";
        public override string TitleSubLine => "17:30　员工宿舍";
        public override string ShiftName => "封楼";
        public override int ClockStart => 17 * 3600 + 30 * 60;

        /// <summary>The half hour goes by in twelve minutes.</summary>
        public const float Pace = 2.5f;
        private const float Length = 30 * 60f, AlarmAt = 20 * 60f;
        /// <summary>However late the checkpoint was, coming back to it leaves this long, in real seconds.</summary>
        private const float LeastLeft = 240f;

        private float Gone => S.Elapsed * Pace;
        private float Left => Mathf.Max(0f, Length - Gone);
        public override float ClockNow(float elapsed) => ClockStart + Mathf.Min(elapsed * Pace, Length);
        public override string Countdown => $"距封楼 {Mathf.CeilToInt(Left) / 60:00}:{Mathf.CeilToInt(Left) % 60:00}";
        public override float Urgency => Mathf.Clamp01(1f - Left / 600f);

        private bool Out => S.BoltsDrawn || S.DoorForced;
        /// <summary>North of this one is off the premises.</summary>
        public const float GateLine = 31.8f;
        /// <summary>
        /// The front door is held twice over: two bolts, which a bar breaks whether the current
        /// is on or not, and two magnets, which let go for a card, for a dead circuit, or,
        /// with the bolts gone, for somebody throwing their whole weight on the bar.
        /// </summary>
        private bool BoltsBroken => S.FrontBolts >= 2;
        private int _said, _heaves;
        private bool _wasDark, _swiped;
        private InspectorAI _nurse;

        public override string Objective => Out ? (P != null && P.transform.position.z > 10.4f ? "穿过前院，出院门" : "门开了，跑出去") : BoltsBroken ? "插销断了，只差磁锁" : Dark ? "趁停电，用撬棍撬开正门" : S.HasMasterCard ? "去一楼正门刷卡" : "18:00 以前，从一楼正门出去";

        private string Crowbar => S.HasCrowbar ? "撬棍在身上" : S.Tool == ToolAction.Stashed ? "撬棍藏在楼下的楼梯底下" : "撬棍在工具间，从配电室绕进去";

        public override List<ChapterTask> Tasks
        {
            get
            {
                var t = new List<ChapterTask>();
                if (Out) { t.Add(ChapterTask.Tip("别停，别回头")); return t; }
                if (BoltsBroken)
                {
                    t.Add(ChapterTask.Tip("两根插销都断了，门只剩磁铁吸着。做一个就行："));
                    t.Add(new ChapterTask("拉闸：去楼下配电室，电一断门自己会开", false));
                    t.Add(new ChapterTask("硬撬：在门口按 E，要两下，整层都听得见", false));
                    return t;
                }
                if (Dark)
                {
                    t.Add(ChapterTask.Tip(Crowbar));
                    t.Add(ChapterTask.Tip(S.FrontBolts == 1 ? "磁锁松了：再撬断一根插销，门就开" : "磁锁松了：撬断两根插销，门就开"));
                    t.Add(ChapterTask.Tip("电一来，磁锁又会咬死"));
                    return t;
                }
                t.Add(ChapterTask.Tip(!S.FinaleLockdown || S.GateForced ? "上一楼：走楼梯，或者坐货梯" : "上一楼：坐货梯。楼梯铁门锁着，撬棍能撬"));
                t.Add(ChapterTask.Tip("开正门有两个办法，做一个就行："));
                t.Add(new ChapterTask(S.HasMasterCard ? "刷卡：读卡器在正门右手边" : S.HasOfficeKey || S.OfficeOpened ? "刷卡：总门禁卡在一楼管家办公室" : "刷卡：卡在一楼管家办公室，门得撬", false));
                t.Add(new ChapterTask(S.FrontBolts == 1 ? "撬门：还有一根插销；磁锁靠配电室拉闸" : "撬门：两根插销用撬棍撬；磁锁靠配电室拉闸", false));
                t.Add(ChapterTask.Tip(Crowbar));
                return t;
            }
        }

        // ------------------------------------------------------------------ setting out

        public override void Dress()
        {
            for (int i = 0; i < 3; i++) StoryProp.Find("lamp_" + i)?.SetLit(false);
            if (S.GaveInhibitorToMsLin) Lock("Door_002", DoorLock.Sealed, "林女士", "（隔着门，声音很稳）我醒着。别进来，也别等我。快走。");
            else
            {
                Lock("Door_002", DoorLock.None);
                Door("Door_002")?.SetOpenNow(true);
            }
            Lock("Door_005", DoorLock.Sealed, "周先生", S.TrustMrZhou ? "（门里，压得极低）钥匙用上了吗？别管我，我这儿顶得住。" : "（门后有什么很重的东西，又往前顶了一寸。）");
            Lock("Door_008", DoorLock.Sealed);
            Lock("Door_Stairs", DoorLock.None);
            Lock("Door_Archive", DoorLock.Sealed, "", "（锁芯是新换的，还带着油。）");
            Lock("Door_Dining", DoorLock.None);
            Lock("Door_Treatment", DoorLock.Sealed, "", "（锁着。里面已经搬空了。）");
            Lock("Door_Bolt", DoorLock.Sealed, "", "（从另一边插上了。）");
            Lock("Door_Tools", DoorLock.Sealed, "", "（工具间从里面闩上了。配电室那边能绕过去。）");
            Lock("Door_Gate", S.FinaleLockdown && !S.GateForced ? DoorLock.Sealed : DoorLock.None, "", "（铁门锁上了，缠着新链子。要么撬断，要么去坐货梯。）");
            Lock("Door_Office", S.OfficeOpened ? DoorLock.None : DoorLock.Sealed, "", "（锁着。里面的电话不响了。）");
            Lock("Door_OfficeBack", DoorLock.Sealed, "", "（插销在里面那一侧。）");
            Lock("Door_Front", Out ? DoorLock.None : DoorLock.Sealed, "", "（两块磁铁咬得死死的，红灯亮着，上下还各插着一根插销。要么刷卡，要么撬棍加断电。）");
            GoodsLift.Instance?.StandAt(2);

            var grid = PowerGrid.Instance;
            var front = GameObject.Find("FrontCircuit");
            if (grid != null && front != null) grid.Serve(front.GetComponent<PowerCircuit>());
            if (Out) grid?.KillLockLamp();

            _nurse = Object.FindFirstObjectByType<InspectorAI>();
            var route = GameObject.Find(S.FinaleLockdown ? "PatrolLobby" : "PatrolLastHour");
            if (_nurse != null && route != null)
            {
                var pts = new List<Transform>();
                foreach (Transform t in route.transform) pts.Add(t);
                _nurse.PatrolPoints = pts.ToArray();
                // She has nothing left to be patient for.
                _nurse.PatrolSpeed *= S.FinaleLockdown ? 1.2f : 1.05f;
                _nurse.transform.SetPositionAndRotation(pts[0].position, pts[0].rotation);
            }
            // Watched or not: with the stairs shut there is a guest loose in the hall as well.
            if (S.FinaleLockdown)
                foreach (var g in InfectedAI.All)
                {
                    var haunt = GameObject.Find("Haunt_Lobby");
                    if (g.Id != "guest_b" || haunt == null) continue;
                    var h = new List<Transform>();
                    foreach (Transform t in haunt.transform) h.Add(t);
                    g.Haunts = h.ToArray();
                    g.transform.position = h[0].position;
                }
        }

        public override void Open(bool resumed)
        {
            if (!resumed)
            {
                // From here on a finished story can always be taken up again.
                S.Dusk = "";
                S.Dusk = JsonUtility.ToJson(S);
                G.Commit();
                G.Say("广播", "各位住客，傍晚好。本楼将于十八时整封闭，请回到各自的房间。", 5f, G.IntroDuration);
                G.Say("广播", "感谢各位六天来的配合。再见。", 3.6f);
                G.Say("", "（窗外的雾是红的。正门在一楼。）", 3.4f, G.IntroDuration + 1f);
                return;
            }
            S.Elapsed = Mathf.Min(S.Elapsed, Length / Pace - LeastLeft);
            _said = Gone > 25 * 60f ? 3 : Gone > AlarmAt ? 2 : Gone > 15 * 60f ? 1 : 0;
            if (S.AlarmOn) GameAudio.Instance?.SetAlarm(true);
            G.Say("", Placed ? "接着刚才的地方。还有时间，不多了。" : "宿舍的天花板。还有时间，不多了。", 3.4f, 1.5f);
        }

        // ------------------------------------------------------------------ the half hour

        public override void Tick(float dt)
        {
            Announce();
            if (Left <= 0f) { Sealed(); return; }

            if (Dark != _wasDark)
            {
                _wasDark = Dark;
                if (!Out)
                {
                    // Nothing is left to hold it: it does not wait for anybody.
                    if (Dark && BoltsBroken) Spring();
                    else G.SayNow("", Dark ? "头顶上传来“咔”的一声，很远。正门的磁锁松了，插销还要靠撬棍。" : "来电了。正门那两块磁铁，又咬了回去。", 4f);
                }
                G.ObjectiveChanged();
            }
            UpdateSpell(dt);
            if (S.GaveInhibitorToMsLin && !S.LinHelped) ListenForLin();

            // Down the drive and out between the gate's piers.
            Vector3 p = P.transform.position;
            if (Out && p.y > 2.2f && p.z > GateLine) G.Finish(How());
        }

        private Ending How() => !S.HasControlGroupFile || !S.HasSealNotice ? Ending.Fled : S.GaveInhibitorToMsLin ? Ending.Lucid : Ending.Exposed;

        private void Announce()
        {
            if (_said == 0 && Gone > 15 * 60f)
            {
                _said = 1;
                G.Say("广播", "距封楼还有十五分钟。请各位住客不要开窗，不要应声。", 4.4f);
            }
            else if (_said == 1 && Gone > AlarmAt)
            {
                _said = 2;
                S.AlarmOn = true;
                GameAudio.Instance?.SetAlarm(true);
                PhaseDirector.Instance?.Refresh();
                PhaseDirector.Instance?.ApplyLook(PhaseDirector.Instance.Alarm);
                G.Say("广播", "距封楼还有十分钟。现在开始清点。听见敲门，请不要开门。", 4.6f);
            }
            else if (_said == 2 && Gone > 25 * 60f)
            {
                _said = 3;
                G.Say("广播", "最后五分钟。08 号，08 号。请回到您的房间。", 4.6f);
            }
            else if (_said == 3 && Left < 60f)
            {
                _said = 4;
                G.Say("广播", "时间到了。各位，晚安。", 3f);
            }
        }

        private void Sealed()
        {
            if (G.IsOver || P.IsDead) return;
            GameAudio.Instance?.SetAlarm(false);
            GameAudio.Instance?.PlayShutter(P.transform.position);
            G.Finish(Ending.CheckedIn);
        }

        // ------------------------------------------------------------------ what was in the tea

        private float _spell, _nextSpell = 55f;
        private bool _asked;
        public override float Spell => _spell > 0f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(_spell / SpellLength)) : 0f;
        private const float SpellLength = 7f;

        /// <summary>
        /// For those who drank it on the fifth morning: now and then the floor tips, and they
        /// cannot keep quiet. The ampoule that could have gone to 002 stops it.
        /// </summary>
        private void UpdateSpell(float dt)
        {
            if (!S.DrankTea || S.UsedInhibitor || P.IsDead) return;
            if (_spell > 0f)
            {
                _spell -= dt;
                P.AddKick(new Vector3(Mathf.Sin(Time.time * 1.9f), Mathf.Sin(Time.time * 1.3f + 1f), Mathf.Sin(Time.time * 0.9f) * 1.6f) * (0.05f * Spell));
                return;
            }
            _nextSpell -= dt;
            if (_nextSpell > 0f || P.Scripted || Talk.Active || G.IsReadingNote) return;
            _nextSpell = Random.Range(70f, 95f);
            _spell = SpellLength;
            GameAudio.Instance?.PlayRunBreath(0.8f);
            if (!P.IsHiding) Noise(P.transform.position, 8f);
            if (!S.HadSpell)
            {
                S.HadSpell = true;
                G.Say("", "眼前一黑，又一亮。嘴里泛上来一股甜味。是那杯茶。", 4.2f);
            }
            if (S.HasInhibitor && !_asked && !Threats.AnyoneAlerted)
            {
                _asked = true;
                T.Run(Inject(), null);
            }
        }

        private IEnumerator Inject()
        {
            yield return T.Say("", "手在抖。不是冷。口袋里还有那支抑制剂。");
            yield return T.Ask("打掉它。", "忍着。");
            if (T.Choice == 1) yield break;
            S.UsedInhibitor = true;
            S.HasInhibitor = false;
            _spell = Mathf.Min(_spell, 1.2f);
            GameAudio.Instance?.PlayCup(P.transform.position);
            yield return T.Say("", "针头很凉。过了几秒，走廊重新变成了一条直线。");
            G.Commit();
        }

        // ------------------------------------------------------------------ 002, awake

        private float _cutOff;

        /// <summary>
        /// She has been listening to the whole house. When the nurse is between the player and
        /// the door, or on them, she makes certain that there is something louder.
        /// </summary>
        private void ListenForLin()
        {
            if (_nurse == null || Talk.Active || P.IsDead) return;
            Vector3 p = P.transform.position, n = _nurse.transform.position;
            bool atDoor = p.y > 2.4f && p.z > -3f && (_swiped || Out || Dark || S.HasMasterCard);
            bool close = Mathf.Abs(n.y - p.y) < 1.8f && Vector3.Distance(n, p) < 13f;
            bool onThem = _nurse.IsAlerted || _nurse.Detection > 0.6f || (close && (_swiped || Out));
            _cutOff = atDoor && onThem ? _cutOff + Time.deltaTime : 0f;
            if (_cutOff < 0.35f) return;
            S.LinHelped = true;
            G.StartCoroutine(LinCalls());
        }

        private IEnumerator LinCalls()
        {
            var mark = GameObject.Find("Mark_LinCalls");
            Vector3 at = mark != null ? mark.transform.position : new Vector3(-5.4f, 0f, 4.2f);
            GameAudio.Instance?.PlayGlassBreak(at);
            _nurse.DrawAway(at, 16f);
            G.SayNow("", "（楼下，002 的方向，一整扇窗碎在了地上。）", 2.4f);
            foreach (var g in InfectedAI.All) g.DrawAway(at);
            yield return new WaitForSeconds(0.9f);
            GameAudio.Instance?.PlayCrash(at);
            G.Say("林女士", "我在这儿！——你们不是在找我吗？我醒着！", 3.4f);
            yield return new WaitForSeconds(1.6f);
            GameAudio.Instance?.PlayCrash(at);
            G.Say("夜班护士", "……002。", 1.8f);
        }

        // ------------------------------------------------------------------ doors

        private bool InOffice => P.transform.position.x > 3f && P.transform.position.z > -3f && P.transform.position.z < 3.8f;

        public override string DoorPrompt(DoorInteractable door)
        {
            switch (door.name)
            {
                case "Door_Gate":
                    return door.Lock == DoorLock.Sealed ? S.HasCrowbar ? "[E] 用撬棍撬断链子" : "[E] 楼梯的铁门（锁着）" : null;
                case "Door_Office":
                    if (door.Lock != DoorLock.Sealed || InOffice) return null;
                    return S.HasOfficeKey ? "[E] 用周先生给的钥匙开门" : S.HasCrowbar ? "[E] 用撬棍撬开管家办公室" : "[E] 管家办公室（锁着）";
                case "Door_OfficeBack":
                    return door.Lock == DoorLock.Sealed ? InOffice ? "[E] 拔开插销" : "[E] 管家办公室的后门（插着）" : null;
                case "Door_Front":
                    if (door.Lock != DoorLock.Sealed) return door.IsOpen ? "" : "[E] 推开正门";
                    if (!S.HasCrowbar) return "[E] 正门（锁着）";
                    return BoltsBroken ? "[E] 用撬棍硬撬磁锁" : "[E] 用撬棍撬正门的插销";
            }
            return null;
        }

        public override bool DoorUsed(DoorInteractable door)
        {
            bool shut = door.Lock == DoorLock.Sealed;
            switch (door.name)
            {
                case "Door_Gate":
                    if (!shut || !S.HasCrowbar) return false;
                    PryAt(door, 18f, () =>
                    {
                        S.GateForced = true;
                        GameAudio.Instance?.PlayChain(door.transform.position);
                        door.Lock = DoorLock.None;
                        PhaseDirector.Instance?.Refresh();
                        door.Toggle(P.gameObject, true);
                        G.ObjectiveChanged();
                        G.Commit();
                    });
                    return true;
                case "Door_Office":
                    if (!shut) return false;
                    if (InOffice || S.HasOfficeKey)
                    {
                        GameAudio.Instance?.PlayUnlock(door.transform.position);
                        OpenOffice(door, true);
                        P.Actions.TouchDoor(door, 0.5f);
                        return true;
                    }
                    if (!S.HasCrowbar) return false;
                    PryAt(door, 20f, () => OpenOffice(door, false));
                    return true;
                case "Door_OfficeBack":
                    if (!shut || !InOffice) return false;
                    door.Lock = DoorLock.None;
                    GameAudio.Instance?.PlayUnlock(door.transform.position);
                    door.Toggle(P.gameObject, true);
                    P.Actions.TouchDoor(door, 0.5f);
                    return true;
                case "Door_Front":
                    if (!shut) return false;
                    if (!S.HasCrowbar)
                    {
                        if (!Dark) return false;
                        GameAudio.Instance?.PlayRattle(door.transform.position);
                        Noise(door.transform.position, 4.5f);
                        G.SayNow("", "磁锁松了，插销还咬着。得有根撬棍。", 3f);
                        return true;
                    }
                    if (BoltsBroken) PryAt(door, 30f, () => Heave(door));
                    else PryAt(door, 22f, () => BreakBolt(door));
                    return true;
            }
            return false;
        }

        private void OpenOffice(DoorInteractable door, bool quiet)
        {
            S.OfficeOpened = true;
            door.Lock = DoorLock.None;
            door.Toggle(P.gameObject, quiet || P.IsCrouching);
            G.Say("", "（桌上有只绿铁盒。窗户外面，是红的。）", 3.2f, 0.8f);
            G.ObjectiveChanged();
            G.Commit();
        }

        /// <summary>One bolt less. They stay broken whatever the current does afterwards.</summary>
        private void BreakBolt(DoorInteractable door)
        {
            S.FrontBolts++;
            var rods = Object.FindFirstObjectByType<DoorBolts>();
            if (rods != null) rods.Show(rods.Broken(S.FrontBolts));
            if (!BoltsBroken) G.SayNow("", "上面那根插销断了。还有一根。", 2.6f);
            else if (Dark) { Force(door); return; }
            else G.SayNow("", "两根插销都断了。门还被磁铁吸着，红灯亮着。要么去拉闸，要么硬撬。", 4.2f);
            G.ObjectiveChanged();
            G.Commit();
        }

        /// <summary>The magnets, with the current still in them: twice, with everything one has.</summary>
        private void Heave(DoorInteractable door)
        {
            if (!Dark && ++_heaves < 2)
            {
                GameAudio.Instance?.PlayRattle(door.transform.position);
                G.SayNow("", "磁铁没有松，整扇门在门框里晃了一下。再来一次。", 3f);
                return;
            }
            Force(door);
        }

        private void Force(DoorInteractable door)
        {
            S.DoorForced = true;
            PowerGrid.Instance?.KillLockLamp();
            PhaseDirector.Instance?.Refresh();
            GiveWay(door);
            G.Commit();
        }

        /// <summary>The bolts were broken earlier, and now the current has gone: the door opens by itself.</summary>
        private void Spring()
        {
            var door = Door("Door_Front");
            if (door == null) return;
            bool near = Mathf.Abs(P.transform.position.y - door.transform.position.y) < 1.8f && Vector3.Distance(P.transform.position, door.transform.position) < 14f;
            S.DoorForced = true;
            PowerGrid.Instance?.KillLockLamp();
            PhaseDirector.Instance?.Refresh();
            door.Lock = DoorLock.None;
            door.Toggle(P.gameObject, false);
            GameAudio.Instance?.PlayFrontDoor(door.transform.position);
            G.SayNow("", near ? "磁铁一松，门自己弹开了。冷风灌了进来。" : "很远的地方，“咣”的一声。正门没有东西拉着了，自己弹开了。", 4f);
            G.Commit();
        }

        private void GiveWay(DoorInteractable door)
        {
            door.Lock = DoorLock.None;
            door.Toggle(P.gameObject, false);
            GameAudio.Instance?.PlayFrontDoor(door.transform.position);
            G.SayNow("", "冷风灌了进来。外面全是雾。", 3f);
            G.ObjectiveChanged();
        }

        // ------------------------------------------------------------------ things

        protected override string BreakerPrompt => S.KnowsFrontCircuit ? "[E] 拉下第三个闸（正门磁锁）" : "[E] 一个一个试着拉闸";

        protected override void PullBreaker(StoryProp prop)
        {
            if (S.KnowsFrontCircuit) { P.Actions.Handle(prop.Hand, 0.35f, false, () => PowerGrid.Instance?.Cut(true)); return; }
            P.Actions.Handle(prop.Hand, 2.6f, true, () =>
            {
                // Two wrong ones first, and everybody hears about it.
                S.KnowsFrontCircuit = true;
                Noise(prop.transform.position, 14f);
                PowerGrid.Instance?.Cut(true);
            });
        }

        public override string PropPrompt(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "cashbox": return !S.HasMasterCard ? "[E] 打开铁盒" : "";
                case "file_back": return S.GaveUpFile && !S.HasControlGroupFile ? "[E] 拿回那张剂量单" : "";
                case "reader":
                    if (Out || _swiped) return "";
                    return Dark ? "[E] 读卡器（没有电）" : S.HasMasterCard ? "[E] 刷总门禁卡" : "[E] 读卡器";
            }
            return base.PropPrompt(prop);
        }

        public override void PropUsed(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "cashbox":
                    P.Actions.Handle(prop.Hand, 0.3f, false, () => G.StartCoroutine(OpenBox(prop)));
                    break;
                case "file_back":
                    P.Actions.Handle(prop.Hand, 0.2f, false, () =>
                    {
                        S.HasControlGroupFile = true;
                        GameAudio.Instance?.PlayPaper();
                        prop.gameObject.SetActive(false);
                        G.Say("", "剂量单。他在“08”旁边，用铅笔打了一个问号。", 3.8f);
                        G.Commit();
                    });
                    break;
                case "reader":
                    if (Dark) G.SayNow("", "屏是黑的。没有电，卡也没用。", 2.6f);
                    else if (!S.HasMasterCard)
                    {
                        GameAudio.Instance?.PlayReaderNo(prop.transform.position);
                        G.SayNow("", "红灯。要总门禁卡，在管家办公室。", 2.8f);
                    }
                    else P.Actions.Swipe(prop.Hand, () => G.StartCoroutine(DrawBolts(prop)));
                    break;
                default:
                    base.PropUsed(prop);
                    break;
            }
        }

        private IEnumerator OpenBox(StoryProp box)
        {
            GameAudio.Instance?.PlayUnlock(box.transform.position);
            if (box.Part != null)
                for (float t = 0f; t < 0.4f; t += Time.deltaTime)
                {
                    box.Part.localRotation = Quaternion.Euler(-104f * Mathf.SmoothStep(0f, 1f, t / 0.4f), 0f, 0f);
                    yield return null;
                }
            var pick = GameObject.Find("Pickup_MasterCard");
            if (pick != null) pick.GetComponent<PickupInteractable>().Interact(P);
        }

        public override void ItemPicked(ItemId item)
        {
            if (item != ItemId.MasterCard) return;
            S.HasMasterCard = true;
            G.Say("", "总门禁卡，01 号。背面用铅笔写着：只用一次。", 3.8f);
            G.ObjectiveChanged();
        }

        /// <summary>The card is good. The bolts take their time, and the whole hall hears them.</summary>
        private IEnumerator DrawBolts(StoryProp reader)
        {
            _swiped = true;
            var door = Door("Door_Front");
            Vector3 at = door.transform.position;
            GameAudio.Instance?.PlayLockBuzz(reader.transform.position);
            PowerGrid.Instance?.KillLockLamp();
            if (reader.Part != null) reader.Part.gameObject.SetActive(true);
            G.SayNow("", "绿灯。插销在退，一根，一根。", 3f);
            GameAudio.Instance?.PlayBolts(at);
            var rods = Object.FindFirstObjectByType<DoorBolts>();
            const float length = 6.4f;
            float nextNoise = 0f;
            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                if (rods != null) rods.Show(t / length);
                if (t >= nextNoise) { nextNoise += 1.6f; Noise(at, 19f); }
                yield return null;
            }
            if (G.IsOver || P.IsDead) yield break;
            rods?.Show(1f);
            S.BoltsDrawn = true;
            GiveWay(door);
        }

        // ------------------------------------------------------------------ the other way to end it

        public override string BedPrompt => "[E] 躺下，不走了";

        public override bool TryBed()
        {
            if (Threats.AnyoneAlerted) { G.Say("", "外面的已经看见你了。", 2.4f); return false; }
            T.Run(StayHere(), null);
            return false;
        }

        private IEnumerator StayHere()
        {
            yield return T.Say("", "床还是热的。躺下的话，就不用再听见外面的声音了。");
            yield return T.Ask("站起来。还有时间。", "躺下，等十八点。");
            if (T.Choice == 1) { GameAudio.Instance?.SetAlarm(false); G.Finish(Ending.CheckedIn); }
        }

        // ------------------------------------------------------------------ the page it ends on

        private Ending E => (Ending)S.Ending;

        public override StoryPhase? Next => null;
        public override string EndWhen => (E == Ending.CheckedIn ? "第七日　08:00" : "第六日　" + Hour(ClockNow(S.Elapsed))) + $"　　结局 {StorySave.EndingsSeen().Count} / 4";
        private static string Hour(float t) => $"{Mathf.FloorToInt(t / 3600f):00}:{Mathf.FloorToInt(t / 60f) % 60:00}";
        public override string EndHead
        {
            get
            {
                switch (E)
                {
                    case Ending.Fled: return "仓皇脱身";
                    case Ending.Exposed: return "失控档案";
                    case Ending.Lucid: return "最后一次清醒";
                    default: return "第六日入住";
                }
            }
        }

        public override string EndLine
        {
            get
            {
                switch (E)
                {
                    case Ending.Fled: return "你走出来了。招聘启事，还在登。";
                    case Ending.Exposed: return "单子上的八个名字，被一个一个念了出来。";
                    case Ending.Lucid: return "那天夜里，有一个人从头到尾都醒着。";
                    default: return "登记簿上多了一行。字迹是你自己的。";
                }
            }
        }

        public override string EndSheet => E == Ending.CheckedIn ? "静养楼　住客登记" : "静养楼　最后一张交接单";

        public override string[] EndNotes
        {
            get
            {
                string way = S.BoltsDrawn ? "正门　刷卡开的" : S.DoorForced ? "正门　撬开的" : "正门　没有打开";
                string lin = S.GaveInhibitorToMsLin ? S.LinHelped ? "002　她替我引开了人" : "002　她醒着" : "002　没有跟上来";
                string seen = $"被看见 {S.TotalSpotted + S.TimesSpotted} 次，中枪 {S.TimesShot} 次";
                switch (E)
                {
                    case Ending.Fled: return new[] { way, lin, "剂量单　没带出来", seen, "没有人问我从哪儿来" };
                    case Ending.Exposed: return new[] { way, "剂量单　交了", "封楼通知　交了", lin, seen };
                    case Ending.Lucid: return new[] { way, lin, "剂量单　交了", "封楼通知　交了", seen };
                    default: return new[] { "房号　009", "姓名　" + (S.WroteLeave ? "（划掉了）" : "员工 08"), "入住　第六日 18:00", "退房　", "用药　每日一杯，当面服下" };
                }
            }
        }

        public override string[] EndLast
        {
            get
            {
                switch (E)
                {
                    case Ending.Fled: return new[] { "接班的人：", "——已经在路上了。" };
                    case Ending.Exposed: return new[] { "接班的人：", "——不用来了。" };
                    case Ending.Lucid: return new[] { "接班的人：", "——她说，天亮了。" };
                    default: return new[] { "接班的人：", "——早上好。" };
                }
            }
        }

        public override string EndHint => "回到 17:30";
    }
}
