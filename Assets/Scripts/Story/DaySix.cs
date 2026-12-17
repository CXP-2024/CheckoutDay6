using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Day six, 07:40. The fog has come down to the windows and nobody is having breakfast.
    /// The butler has a short list of what was found this morning; what he makes of it decides
    /// how tonight is guarded. Three small jobs, each of which eats a piece of the day.
    /// </summary>
    public class DaySix : Chapter
    {
        public override string TitleLine => "第六日 · 晨";
        public override string TitleSubLine => "07:40　员工宿舍";
        public override string ShiftName => "白班";
        public override int ClockStart => 7 * 3600 + 40 * 60;
        public override bool IsNight => false;
        public const float Sealing = 18 * 3600f;

        // The day's work is hours long; only its beginnings and ends are played.
        private const int DeskMinutes = 20, RegisterMinutes = 95, LiftMinutes = 140, KeyMinutes = 50;

        public override float ClockNow(float elapsed) => base.ClockNow(elapsed) + S.MinutesSpent * 60f;
        public override string Countdown => "距封楼 " + Until(Sealing - ClockNow(S.Elapsed));

        private bool KeysIn => S.HasKey002 && S.HasKey005;
        private bool WorkDone => S.Reckoned && S.CheckedRegister && S.LiftRepaired && KeysIn;

        public override string Objective
        {
            get
            {
                if (!S.Reckoned) return "去一楼前台见管家";
                return WorkDone ? "回宿舍躺下，等到傍晚" : "把管家交代的三件事办完";
            }
        }

        public override List<ChapterTask> Tasks
        {
            get
            {
                var t = new List<ChapterTask>();
                if (!S.Reckoned)
                {
                    t.Add(ChapterTask.Tip("楼梯间：出宿舍右转，绿灯下面那扇门"));
                    t.Add(ChapterTask.Tip("往上走一层。楼梯的铁门今天开着"));
                    return t;
                }
                if (WorkDone)
                {
                    t.Add(ChapterTask.Tip("宿舍在客房层。走楼梯或坐货梯下去"));
                    return t;
                }
                t.Add(new ChapterTask("核对一楼前台的登记簿", S.CheckedRegister));
                t.Add(new ChapterTask(S.HasFuse || S.LiftRepaired ? "给货梯换保险丝：楼下走廊最西头" : "去楼下配电室，拿备用保险丝", S.LiftRepaired));
                t.Add(new ChapterTask("到客房层，向 002 收回房门钥匙", S.HasKey002));
                t.Add(new ChapterTask("到客房层，向 005 收回房门钥匙", S.HasKey005));
                return t;
            }
        }

        public override void Dress()
        {
            for (int i = 0; i < 3; i++) StoryProp.Find("lamp_" + i)?.SetLit(false);
            Lock("Door_002", DoorLock.None);
            Lock("Door_005", DoorLock.Sealed, "周先生", "（门里）钥匙给你了。别让人看见你在这儿站着。");
            Lock("Door_008", DoorLock.Sealed, "", "（门框上新钉了两根木条。里面安静得像没有人住过。）");
            Lock("Door_Stairs", DoorLock.None);
            Lock("Door_Archive", DoorLock.Sealed, "", "（锁芯是新换的，还带着油。）");
            Lock("Door_Dining", DoorLock.Sealed, "", "（餐厅锁着。今天没有人吃早饭。）");
            Lock("Door_Treatment", DoorLock.Sealed, "", S.PriedTreatment ? "（锁换了新的，门框上的撬痕还在。）" : "（锁着。里面的灯关了，东西像是搬空了。）");
            Lock("Door_Bolt", DoorLock.Sealed, "", "（从另一边插上了。）");
            Lock("Door_Tools", DoorLock.None);
            Lock("Door_Gate", DoorLock.None);
            Lock("Door_Office", DoorLock.Sealed, "", "（锁着。里面电话在响，没有人接。）");
            Lock("Door_OfficeBack", DoorLock.Sealed, "", "（从里面插上了。）");
            Lock("Door_Front", DoorLock.Sealed, "", "（两块磁铁咬得死死的，门框上亮着红灯。旁边有个读卡器。）");
            Door("Door_Gate")?.SetOpenNow(true);
            Door("Door_Reception")?.SetOpenNow(true);
            GoodsLift.Instance?.StandAt(0);
            var thumper = Object.FindFirstObjectByType<NoiseReactiveDoor>();
            if (thumper != null) thumper.enabled = false;
        }

        public override void Open(bool resumed)
        {
            if (!resumed)
            {
                G.Say("广播", "各位住客，早上好。今日有大雾，请不要外出。", 4.2f, G.IntroDuration);
                G.Say("广播", "请各位员工到一楼前台，办理今日事务。", 4f);
                return;
            }
            G.Say("", WorkDone ? "事情都办完了。雾还贴在窗上，一点没动。" : "窗外什么也看不见。只有雾。", 4f, 1.5f);
        }

        public override void Tick(float dt)
        {
            if (S.OfficeOpened || P == null) return;
            // There is a telephone in the office, and nobody goes to it.
            if (Time.time < _ringAt) return;
            _ringAt = Time.time + 6.5f;
            var phone = StoryProp.Find("phone");
            if (phone != null && P.transform.position.y > 1.5f) GameAudio.Instance?.PlayPhone(phone.transform.position);
        }
        private float _ringAt;

        // ------------------------------------------------------------------ people

        public override string NpcPrompt(Npc npc) => Talk.Active || npc.Id.StartsWith("zhou") ? "" : "[E] 和" + npc.DisplayName + "说话";

        public override void NpcUsed(Npc npc)
        {
            if (Talk.Active) return;
            IEnumerator script = npc.Id == "butler6" ? (S.Reckoned ? ButlerAgain() : Reckoning(npc)) : npc.Id == "lin6" ? (S.HasKey002 ? LinAgain() : Lin(npc)) : npc.Id == "nurse6" ? Nurse() : null;
            if (script != null) T.Run(script, npc.Face != null ? npc.Face : npc.transform, npc);
        }

        /// <summary>
        /// He has laid out, side by side on the counter, whatever the night left behind. Not one
        /// of the sentences is an accusation.
        /// </summary>
        private IEnumerator Reckoning(Npc npc)
        {
            var traces = new List<string>();
            int level = S.CountSuspicion(traces);
            yield return T.Say("管家", "早上好。请过来，有几样东西想跟您核对一下。");
            if (traces.Count == 0)
            {
                yield return T.Say("管家", "……没有。昨夜一切安好，什么也没有少。");
                yield return T.Say("管家", S.Tool == ToolAction.Stashed ? "工具间我也去看过了。撬棍好好地挂在墙上。您做事，我放心。" : "您是本楼最让人放心的员工。");
            }
            foreach (string trace in Worst(traces))
            {
                var thing = GameObject.Find("Trace_" + trace);
                if (thing != null) T.Look(thing.transform, npc);
                yield return T.Say("管家", Remark(trace));
            }
            if (npc.Face != null) T.Look(npc.Face, npc);
            if (traces.Count > 0)
            {
                yield return T.Say("管家", "我不是在问是谁。我只是把东西放在这儿。");
                var options = new List<string> { "我不清楚。" };
                int tool = -1, file = -1;
                if (S.HasCrowbar) { tool = options.Count; options.Add("撬棍在我这儿。还给您。"); }
                if (S.HasControlGroupFile) { file = options.Count; options.Add("（把剂量单放到台面上）"); }
                yield return T.Ask(options.ToArray());
                if (T.Choice == tool && tool > 0)
                {
                    S.HasCrowbar = false;
                    S.Tool = ToolAction.None;
                    S.ReturnedTool = true;
                    level -= 2;
                    GameAudio.Instance?.PlayMetal(P.transform.position + P.transform.forward);
                    yield return T.Say("管家", "谢谢。我让人把它挂回钉子上。东西归了位，人心里就踏实了。");
                }
                else if (T.Choice == file && file > 0)
                {
                    S.HasControlGroupFile = false;
                    S.GaveUpFile = true;
                    level -= 2;
                    GameAudio.Instance?.PlayPaper();
                    yield return T.Say("管家", "……您看过了。没关系，看过的人，最后都说看不懂。我收进办公室里。");
                }
                else yield return T.Say("管家", "没关系。记性不好，在这里不算缺点。");
            }
            level = Mathf.Max(0, level);
            S.SuspicionLevel = level;
            S.FinaleLockdown = level >= StoryState.Suspected;
            if (S.FinaleLockdown)
            {
                yield return T.Say("管家", "今天傍晚，楼梯的铁门会上锁，夜班护士就坐在门厅里。您不必紧张，这是为了安静。");
            }
            else yield return T.Say("管家", "楼梯的铁门今天开着。您上上下下，都方便。");
            yield return T.Say("管家", "今天有三件事。登记簿就在您手边，核对一遍。货梯的保险丝烧了，配电室有备用的，换上。");
            yield return T.Say("管家", "还有，把 002 和 005 的房门钥匙收回来。十八点以后，就用不着钥匙了。");
            S.Reckoned = true;
            S.MinutesSpent += DeskMinutes;
            // The spare fuse is put out now, and not before.
            PhaseDirector.Instance?.Refresh();
            G.ObjectiveChanged();
            G.Commit();
        }

        /// <summary>No more than three of them: he is a tactful man.</summary>
        private static IEnumerable<string> Worst(List<string> traces)
        {
            int n = 0;
            foreach (string t in new[] { "lock", "hook", "nail", "hatch", "blood", "seen", "tea" })
                if (traces.Contains(t) && n++ < 3) yield return t;
        }

        private static string Remark(string trace)
        {
            switch (trace)
            {
                case "lock": return "疗程室的锁，是从外面撬开的。撬得很不讲究。";
                case "hook": return "工具间少了一根撬棍。清点表上，是您签的名。";
                case "nail": return "工具间的撬棍，昨夜离开过它的钉子。灰上有印子。";
                case "hatch": return "布草间的盖板，锁扣断了。断口是新的，还亮着。";
                case "blood": return "008 门口的登记，我替您改成了红酒。请您也记住，是红酒。";
                case "seen": return "夜班护士说，这几夜在走廊里见过您。不止一次。";
                default: return "餐厅那盆花死了。我们从来不浇它，是有人替我们，浇了一杯茶。";
            }
        }

        private IEnumerator ButlerAgain()
        {
            if (WorkDone)
            {
                yield return T.Say("管家", "都办妥了？辛苦。回宿舍歇一歇吧。");
                yield return T.Say("管家", "傍晚我会在广播里，跟大家道别。");
            }
            else if (S.WroteLeave) yield return T.Say("管家", "登记簿上您写的那几个字，我看见了。字很好看。");
            else if (!S.LiftRepaired) yield return T.Say("管家", "货梯要紧。今天有些东西，要从地下层搬走。");
            else yield return T.Say("管家", "住客那边，请您客气一点。今天对他们，也是特别的日子。");
        }

        private IEnumerator Nurse()
        {
            yield return T.Say("夜班护士", "今晚我最后一次查房。");
            yield return T.Say("夜班护士", S.TotalSpotted > 0 ? "您走路的声音，我已经记住了。" : "您睡得真安静。几乎像不在床上。");
        }

        // ------------------------------------------------------------------ 002

        private IEnumerator Lin(Npc npc)
        {
            yield return T.Say("林女士", "……是你啊。进来吧，门没锁。反正锁也坏了。");
            yield return T.Say("林女士", "昨晚外面好吵。我醒过来，手就成了这样。护士说，是我自己抓的。");
            var scrap = npc.Gaze;
            if (scrap != null) T.Look(scrap, npc);
            yield return new WaitForSeconds(1.1f);
            yield return T.Say("林女士", "这块布，挂在我袖口上。深蓝的。……和你身上的，是一样的布。");
            if (npc.Face != null) T.Look(npc.Face, npc);
            npc.Shiver(3.4f);
            yield return T.Say("林女士", "我没伤到你吧？");
            yield return T.Ask("没有。你一直在屋里。", "袖子破了。人没事。", "（什么也没说）");
            if (T.Choice == 0) yield return T.Say("林女士", "……谢谢你骗我。管家骗人的时候，从来不看我的手。");
            else if (T.Choice == 1) yield return T.Say("林女士", "那就好。……对不起。我一点都不记得了。对不起。");
            else yield return T.Say("林女士", "（她把那块布慢慢抚平，又放回自己膝上。）");
            yield return T.Say("林女士", "今晚要是又听见我叫，你就把门从外面顶上。不管我说什么，都别开。");
            yield return T.Say("林女士", "钥匙你拿走吧。在那边的柜子上。我留着，也只会用来划墙。");
            GameAudio.Instance?.PlayPickup(ItemId.Keyring);
            S.HasKey002 = true;
            S.MinutesSpent += KeyMinutes;
            if (S.HasInhibitor)
            {
                yield return T.Say("", "（口袋里那支抑制剂，只有一支。打下去，一整晚都会是清醒的。）");
                yield return T.Ask("趁她低头，把抑制剂留在床头柜上。", "不动声色，自己留着。");
                if (T.Choice == 0)
                {
                    S.HasInhibitor = false;
                    S.GaveInhibitorToMsLin = true;
                    GameAudio.Instance?.PlayCup(npc.transform.position);
                    PhaseDirector.Instance?.Refresh();
                    yield return new WaitForSeconds(0.7f);
                    yield return T.Say("林女士", "……他们说，只剩一支了。");
                    yield return T.Say("林女士", "那今晚，我会醒着。很久没有醒着过夜了。");
                    yield return T.Say("林女士", "要是听见我这边砸东西，别回头。那是我在砸，不是它。");
                }
                else
                {
                    S.KeptInhibitor = true;
                    yield return T.Say("", "（你把手从口袋里拿出来，空的。她没有抬头。）");
                }
            }
            yield return T.Say("林女士", "对了。那个护士从来不坐货梯，宁可爬楼梯。她说，里面关着回声。");
            G.ObjectiveChanged();
            G.Commit();
        }

        private IEnumerator LinAgain()
        {
            if (S.GaveInhibitorToMsLin) yield return T.Say("林女士", "去忙你的吧。我就坐在这儿，把今天记住。");
            else yield return T.Say("林女士", "雾真大。……你说，外面的路，还在吗？");
        }

        // ------------------------------------------------------------------ 005

        private IEnumerator KnockZhou(DoorInteractable door)
        {
            yield return P.Actions.Knock(door);
            yield return new WaitForSeconds(0.6f);
            if (S.TrustMrZhou)
            {
                yield return T.Say("周先生", "是你？站近一点，别出声。");
                GameAudio.Instance?.PlayUnlock(door.transform.position);
                door.SetOpenNow(false, -1f);
                door.AjarAngle = 34f;
                yield return new WaitForSeconds(0.8f);
                var zhou = Person("zhou6");
                if (zhou != null) T.Look(zhou.Face, zhou);
                yield return T.Say("周先生", "房门钥匙，拿去交差。还有这一把，别给他看见。");
                GameAudio.Instance?.PlayPickup(ItemId.ServiceKey);
                yield return T.Say("周先生", "昨晚他来量血压，钥匙就挂在腰上。一楼，管家办公室。我这双手，以前是修锁的。");
                yield return T.Say("周先生", "总门禁卡在他桌上的铁盒里，红颜色的。刷了卡，正门的插销自己会退。");
                yield return T.Say("周先生", "要是刷不了，就去配电室，左数第三个闸，专管正门的磁锁。拉了闸，再拿撬棍撬。");
                S.HasOfficeKey = true;
                T.Look(door.transform.Find("Eyeline"));
                door.AjarAngle = 0f;
                yield return new WaitForSeconds(0.7f);
                GameAudio.Instance?.PlayUnlock(door.transform.position);
            }
            else
            {
                yield return T.Say("周先生", "钥匙？……从门缝底下给你。拿了就走。");
                GameAudio.Instance?.PlaySlide(door.transform.position);
                yield return new WaitForSeconds(0.8f);
                yield return T.Say("周先生", "……喂。正门那两块磁铁，吃的是电。配电室里有一个闸专管它，左数第三个。别的，我不会再说了。");
            }
            S.KnowsFrontCircuit = true;
            S.HasKey005 = true;
            S.MinutesSpent += KeyMinutes;
            G.ObjectiveChanged();
            G.Commit();
        }

        // ------------------------------------------------------------------ doors

        public override string DoorPrompt(DoorInteractable door)
        {
            if (Talk.Active) return "";
            if (door.name == "Door_005" && S.Reckoned && !S.HasKey005) return "[E] 敲 005 的门";
            return null;
        }

        public override bool DoorUsed(DoorInteractable door)
        {
            if (Talk.Active) return true;
            switch (door.name)
            {
                case "Door_002":
                    if (S.Reckoned || door.IsOpen) return false;
                    G.SayNow("", "先去一楼前台。管家在等。", 2.6f);
                    return true;
                case "Door_005":
                    if (S.HasKey005) return false;
                    if (!S.Reckoned) G.SayNow("", "先去一楼前台。管家在等。", 2.6f);
                    else T.Run(KnockZhou(door), door.transform.Find("Eyeline"));
                    return true;
                case "Door_Office":
                    if (!S.HasOfficeKey) return false;
                    G.SayNow("", "口袋里有钥匙。可是管家就坐在旁边看着。得等到傍晚。", 3.6f);
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ things

        public override string PropPrompt(StoryProp prop)
        {
            if (Talk.Active) return "";
            switch (prop.Id)
            {
                case "register": return S.Reckoned && !S.CheckedRegister ? "[E] 核对登记簿" : "";
                case "lift_fuse": return S.HasFuse && !S.LiftRepaired ? "[E] 换上保险丝" : "";
            }
            return base.PropPrompt(prop);
        }

        public override void PropUsed(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "register": T.Run(Register(), prop.transform); break;
                case "lift_fuse":
                    P.Actions.Handle(prop.Hand, 1.2f, true, () =>
                    {
                        S.LiftRepaired = true;
                        S.HasFuse = false;
                        G.StartCoroutine(LiftAlive(prop.transform.position));
                    });
                    break;
                default: base.PropUsed(prop); break;
            }
        }

        private IEnumerator LiftAlive(Vector3 at)
        {
            GameAudio.Instance?.PlaySwitch(at);
            yield return G.Blink(1.6f, () =>
            {
                S.MinutesSpent += LiftMinutes;
                PhaseDirector.Instance?.Refresh();
            });
            G.Say("", "搬了一上午的箱子，全是空的。货梯能用了，三层都到。", 4.4f);
            G.ObjectiveChanged();
            G.Commit();
        }

        private IEnumerator Register()
        {
            GameAudio.Instance?.PlayPaper();
            yield return T.Say("", "登记簿。每一行都写着入住日期。退房日期，也都已经填好了。");
            yield return T.Say("", "002　林。退房：第六日 18:00。005　周。退房：第六日 18:00。008　空着。");
            yield return T.Say("", "最后一行是今天早上添的。员工 08。退房：第六日 18:00。墨还没有干。");
            yield return T.Ask("合上登记簿。", "划掉自己那行，写上：自行离开。");
            if (T.Choice == 1)
            {
                S.WroteLeave = true;
                GameAudio.Instance?.PlayPaper();
                yield return T.Say("", "笔尖划破了纸。管家在旁边理着钥匙，没有抬头。");
            }
            S.CheckedRegister = true;
            yield return G.Blink(1.2f, () => S.MinutesSpent += RegisterMinutes);
            yield return T.Say("", "一百多个名字，对了一遍。没有一个人，真正从正门走出去过。");
            G.ObjectiveChanged();
            G.Commit();
        }

        public override void ItemPicked(ItemId item)
        {
            if (item != ItemId.Fuse) return;
            S.HasFuse = true;
            G.Say("", "备用保险丝，瓷的。货梯在走廊最西头。", 3.4f);
            G.ObjectiveChanged();
        }

        // ------------------------------------------------------------------ the end of the day

        public override string BedPrompt => WorkDone ? "[E] 躺下，等到傍晚" : "[E] 床";

        public override bool TryBed()
        {
            if (WorkDone) return true;
            G.Say("", S.Reckoned ? "事情还没办完。" : "管家在一楼前台等着。", 2.4f);
            return false;
        }

        public override StoryPhase? Next => StoryPhase.LastHour;
        public override string EndWhen => "第六日　17:30";
        public override string EndHead => "还剩半个钟头";
        public override string EndLine => S.FinaleLockdown ? "楼梯的铁门，已经锁上了。" : "广播里在放一支很老的曲子。";
        public override string EndSheet => "静养楼　白班交接";
        public override string[] EndNotes => new[]
        {
            S.GaveInhibitorToMsLin ? "002　抑制剂给她了" : "002　她问有没有伤到我",
            S.HasOfficeKey ? "005　给了我办公室钥匙" : "005　正门的锁吃电",
            S.WroteLeave ? "登记簿　我写了自行离开" : "登记簿　都写着 18:00",
            S.HasCrowbar ? "撬棍在我身上" : S.Tool == ToolAction.Stashed ? "撬棍藏在楼梯底下" : "撬棍在工具间",
            "货梯修好了"
        };
        public override string[] EndLast => new[] { "接班的人：", "——不会再有了。" };
        public override string EndHint => "天要黑了";
    }
}
