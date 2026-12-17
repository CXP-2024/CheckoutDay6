using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Day five, 07:10. The same corridor with the lamps on and good manners in it. Nothing
    /// here can hurt the player; everything they do, and how they do it, is for tonight.
    /// </summary>
    public class DayFive : Chapter
    {
        public override string TitleLine => "第五日 · 晨";
        public override string TitleSubLine => "07:10　员工宿舍";
        public override string ShiftName => "白班";
        public override int ClockStart => 7 * 3600 + 10 * 60;
        public override bool IsNight => false;

        private bool _lampsAllowed;
        private int _lampsOut;
        private string _tray = "";

        private bool WorkDone => S.FedLin && S.FedZhou && S.StainWiped && S.Inventoried;

        public override string Objective
        {
            get
            {
                if (!S.MetButler) return "去餐厅见管家，领今天的活";
                if (WorkDone) return "回宿舍躺下，等天黑";
                return "把管家交代的四件活干完";
            }
        }

        public override List<ChapterTask> Tasks
        {
            get
            {
                var t = new List<ChapterTask>();
                if (!S.MetButler)
                {
                    t.Add(ChapterTask.Tip("餐厅：出宿舍右转，走廊尽头那扇门"));
                    return t;
                }
                if (WorkDone) t.Add(ChapterTask.Tip("活都干完了。躺到床上，就到晚上"));
                else
                {
                    t.Add(new ChapterTask("从餐厅端早餐，送到 002", S.FedLin));
                    t.Add(new ChapterTask("从餐厅端早餐，送到 005", S.FedZhou));
                    t.Add(new ChapterTask("擦掉 008 门口地上的污渍", S.StainWiped));
                    t.Add(new ChapterTask("下楼去工具间，核对墙上的清点表", S.Inventoried));
                }
                // Nobody has to; but tonight is easier for it.
                if (S.KnowsCircuit) t.Add(new ChapterTask("可做可不做：楼下配电室，拧松二号闸", S.SabotagedBreaker));
                else if (_lampsAllowed) t.Add(new ChapterTask("可做可不做：拧下 002 屋里三只灯泡", false));
                return t;
            }
        }

        public override void Dress()
        {
            Lock("Door_002", S.FedLin ? DoorLock.None : DoorLock.Sealed);
            Lock("Door_005", DoorLock.Sealed, "", "（里面没有动静。有人在听。）");
            Lock("Door_008", DoorLock.Sealed, "", "（门把手是凉的。白天，里面一点声音也没有。）");
            Lock("Door_Stairs", S.HasKeyring ? DoorLock.None : DoorLock.Sealed, "", "（锁着。钥匙在管家那里。）");
            Lock("Door_Archive", DoorLock.Sealed, "", "（锁芯是新换的，还带着油。）");
            Lock("Door_Dining", DoorLock.None);
            Lock("Door_Treatment", DoorLock.Sealed, "", "（门上亮着一盏小红灯。电磁锁。）");
            Lock("Door_Bolt", DoorLock.Sealed, "", "（从另一边插上了。）");
            Lock("Door_Tools", DoorLock.None);
            var dining = Door("Door_Dining");
            if (dining != null) dining.SetOpenNow(true);
            if (S.HelpedRemoveLights) for (int i = 0; i < 3; i++) StoryProp.Find("lamp_" + i)?.SetLit(false);
            var stain = StoryProp.Find("stain");
            if (stain != null && S.StainWiped) stain.gameObject.SetActive(false);
            var thumper = Object.FindFirstObjectByType<NoiseReactiveDoor>();
            if (thumper != null) thumper.enabled = false;
        }

        public override void Open(bool resumed)
        {
            if (!resumed)
            {
                G.Say("广播", "各位住客，各位员工，早上好。昨夜一切安好。", 4.2f, G.IntroDuration);
                G.Say("广播", "早餐已在餐厅备好，请趁热用。", 3.4f);
                return;
            }
            G.Say("", WorkDone ? "活干完了。窗外的雾还没散。" : "早晨的雾贴在窗上。活还没干完。", 4f, 1.5f);
        }

        // ------------------------------------------------------------------ people

        public override string NpcPrompt(Npc npc) => Talk.Active ? "" : npc.Id == "zhou" ? "" : "[E] 和" + npc.DisplayName + "说话";

        public override void NpcUsed(Npc npc)
        {
            if (Talk.Active) return;
            IEnumerator script = null;
            switch (npc.Id)
            {
                case "butler": script = S.MetButler ? ButlerAgain() : Butler(npc); break;
                case "lin": script = LinScript(); break;
                case "nurse": script = Nurse(); break;
                case "guest_a": script = Lines("女住客", "今天的肉很新鲜。您也坐。", "……您身上有楼道的味道。"); break;
                case "guest_b": script = Lines("", "（他没有抬头。他一直在嚼，盘子是空的。）", "（餐刀的木柄上有一圈牙印，咬得很深。）"); break;
                case "guest_c": script = Lines("男住客", "昨晚我睡得特别好。一个梦都没有。", "就是早上起来，指甲缝里全是木屑。"); break;
            }
            if (script != null) T.Run(script, npc.Face != null ? npc.Face : npc.transform, npc);
        }

        private IEnumerator Lines(string who, params string[] lines)
        {
            foreach (var l in lines) yield return T.Say(who, l);
        }

        private IEnumerator Butler(Npc npc)
        {
            yield return T.Say("管家", "早上好。昨晚睡得好吗？");
            yield return T.Ask("睡得很好。", "外面很吵。");
            if (T.Choice == 0) yield return T.Say("管家", "那就好。这里的空气，最养人。");
            else yield return T.Say("管家", "楼老了，夜里总要响几声。您不必出来看。");
            yield return T.Say("管家", "对了。档案室有一只抽屉没有关严。想必是风。");
            yield return T.Say("管家", "今天的活不多。002 和 005 的早餐，008 门口有一点红酒渍，再把楼下的工具清点一遍。");
            S.MetButler = true;
            S.HasKeyring = true;
            GameAudio.Instance?.PlayPickup(ItemId.Keyring);
            yield return T.Say("管家", "钥匙您先拿着。楼上就不必去了，今天不开放。");
            var tea = StoryProp.Find("tea");
            if (tea != null) T.Look(tea.transform, npc);
            yield return T.Say("管家", "茶是给您泡的，杯子上有号。夜班提神，请趁热喝。");
            yield return T.Say("管家", "喝完杯子放着，我们要送回疗程室登记。就是档案室对面，门边亮红灯的那间。您不必进去。");
            Lock("Door_Stairs", DoorLock.None);
            G.ObjectiveChanged();
            G.Commit();
        }

        private IEnumerator ButlerAgain()
        {
            if (WorkDone)
            {
                yield return T.Say("管家", "都办妥了？辛苦。");
                yield return T.Say("管家", "天黑以后请留在宿舍。门，不必锁。");
            }
            else if (S.StainWiped && S.WroteBlood)
            {
                yield return T.Say("管家", "登记表我看过了。您写的是“血”。");
                yield return T.Say("管家", "我替您改了。年轻人眼神好，有时候也不是好事。");
            }
            else if (S.DrankTea) yield return T.Say("管家", "茶喝完了？很好。杯子放着就行，我们要留。");
            else yield return T.Say("管家", "住客们不喜欢等。");
        }

        private IEnumerator Nurse()
        {
            yield return T.Say("夜班护士", "疗程室不对员工开放。");
            if (S.StainWiped) yield return T.Say("夜班护士", "您的袖口脏了。红酒，对吗？");
            else yield return T.Say("夜班护士", "晚上也一样。");
        }

        // ------------------------------------------------------------------ 002

        private IEnumerator KnockLin(DoorInteractable door)
        {
            yield return P.Actions.Knock(door);
            yield return new WaitForSeconds(0.7f);
            yield return T.Say("林女士", "……门没锁。进来吧，快一点，外面太亮了。");
            door.Lock = DoorLock.None;
            door.Toggle(P.gameObject, true);
        }

        private IEnumerator LinScript()
        {
            if (!S.FedLin)
            {
                Person("lin")?.Shiver();
                yield return T.Say("林女士", "放桌上就好。……别看我的手，一阵一阵的，过会儿就停。");
                yield break;
            }
            if (S.HelpedRemoveLights)
            {
                yield return T.Say("林女士", "晚上……要是听见我这边有动静，别过来。");
                yield break;
            }
            if (!S.TalkedLin)
            {
                S.TalkedLin = true;
                Person("lin")?.Shiver(3.5f);
                yield return T.Say("林女士", "谢谢你。对不起，手一直这样，从昨天夜里就停不下来。");
                yield return T.Say("林女士", "你是新来的吧。晚上别出门。那个护士……她不是来照顾人的。");
            }
            if (_lampsAllowed)
            {
                yield return T.Say("林女士", "三盏。都拧下来就好。");
                yield break;
            }
            yield return T.Say("林女士", "能不能求你一件事。把这屋里的灯都拆了吧，三盏都拆。光照过来，眼睛里像进了针。");
            yield return T.Ask("我来拧。", "管家说灯不能动。");
            if (T.Choice == 0)
            {
                _lampsAllowed = true;
                yield return T.Say("林女士", "谢谢……慢一点，别烫着手。");
            }
            else yield return T.Say("林女士", "……是吗。那我把被子蒙上。没关系的。");
        }

        private void LampOut(StoryProp lamp)
        {
            lamp.SetLit(false);
            _lampsOut++;
            GameAudio.Instance?.PlayBulb(lamp.Hand.position);
            if (_lampsOut < 3) return;
            S.HelpedRemoveLights = true;
            S.KnowsCircuit = true;
            G.Commit();
            var lin = Person("lin");
            T.Run(LinInTheDark(), lin != null ? lin.Face : null, lin);
        }

        private IEnumerator LinInTheDark()
        {
            yield return new WaitForSeconds(0.9f);
            yield return T.Say("林女士", "……好多了。现在看得清你的脸了。");
            yield return T.Say("林女士", "上回来修灯的师傅说，走廊和疗程室走的是同一路，二号闸。螺丝一松，整层都会黑。");
            yield return T.Say("林女士", "黑着的时候，我反而没那么怕。");
            G.ObjectiveChanged();
        }

        // ------------------------------------------------------------------ 005

        private IEnumerator KnockZhou(DoorInteractable door, bool delivering)
        {
            yield return P.Actions.Knock(door);
            yield return new WaitForSeconds(0.6f);
            yield return T.Say("周先生", delivering ? "谁？……又是早餐。放门口。" : "还没走？");
            if (delivering)
            {
                var place = StoryProp.Find("place_005");
                T.Look(null);
                yield return P.Actions.PutTray(place.Hand.position, place.Hand.eulerAngles.y);
                _tray = "";
                S.FedZhou = true;
                T.Look(door.transform.Find("Eyeline"));
            }
            yield return T.Ask("药也得当面喝。管家交代的。", "（压低声音）我看过封楼的通知。", "放下了。");
            if (T.Choice == 0)
            {
                yield return T.Say("周先生", "回去告诉他，蓝瓶子我倒进马桶了。三天，一滴没剩。");
                yield return T.Say("周先生", "你去看看隔壁。按时喝药的那位，手抖成什么样了。");
            }
            else if (T.Choice == 1)
            {
                yield return new WaitForSeconds(0.9f);
                GameAudio.Instance?.PlayUnlock(door.transform.position);
                // Inwards, on the chain.
                door.SetOpenNow(false, -1f);
                door.AjarAngle = 34f;
                yield return new WaitForSeconds(0.8f);
                var zhou = Person("zhou");
                if (zhou != null) T.Look(zhou.Face, zhou);
                yield return T.Say("周先生", "……小声点。给我看。");
                GameAudio.Instance?.PlayPaper();
                yield return T.Say("周先生", "十八点。全部出入口。果然。");
                yield return T.Say("周先生", "我三天没碰那个蓝瓶子，三天没断过片。隔壁的按时喝，按时发疯。发疯不是因为病，是因为药。");
                yield return T.Say("周先生", "每个人喝多少，疗程室里都有一张单子。你那杯茶也在上头。");
                yield return T.Say("周先生", "大门的卡在一楼，管家的办公室。钥匙，让我想想办法。");
                S.TrustMrZhou = true;
                T.Look(door.transform.Find("Eyeline"));
                door.AjarAngle = 0f;
                yield return new WaitForSeconds(0.7f);
                GameAudio.Instance?.PlayUnlock(door.transform.position);
            }
            else yield return T.Say("周先生", "嗯。");
            G.ObjectiveChanged();
            G.Commit();
        }

        // ------------------------------------------------------------------ doors

        public override string DoorPrompt(DoorInteractable door)
        {
            if (Talk.Active) return "";
            switch (door.name)
            {
                case "Door_002": return S.FedLin || door.IsOpen || door.Lock == DoorLock.None ? null : "[E] 敲 002 的门";
                case "Door_005": return S.TrustMrZhou ? null : "[E] 敲 005 的门";
            }
            return null;
        }

        public override bool DoorUsed(DoorInteractable door)
        {
            if (Talk.Active) return true;
            switch (door.name)
            {
                case "Door_002":
                    if (door.Lock == DoorLock.None) return false;
                    if (_tray != "002") G.SayNow("", S.MetButler ? "空着手敲门，不像话。先去餐厅拿她的早餐。" : "还没到送早餐的时候。", 3f);
                    else T.Run(KnockLin(door), door.transform.Find("Eyeline"));
                    return true;
                case "Door_005":
                    if (S.TrustMrZhou) return false;
                    if (!S.FedZhou && _tray != "005") G.SayNow("", S.MetButler ? "先去餐厅拿他的早餐。" : "还没到送早餐的时候。", 3f);
                    else T.Run(KnockZhou(door, !S.FedZhou), door.transform.Find("Eyeline"));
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
                case "tray_002": return S.MetButler && !S.FedLin && _tray == "" ? "[E] 端起 002 的早餐" : "";
                case "tray_005": return S.MetButler && !S.FedZhou && _tray == "" ? "[E] 端起 005 的早餐" : "";
                case "place_002": return _tray == "002" ? "[E] 把早餐放下" : "";
                case "tea": return S.MetButler && !S.DrankTea && !S.RefusedTea ? "[E] 写着“08”的茶" : "";
                case "stain": return S.MetButler && !S.StainWiped && _tray == "" ? "[E] 擦掉" : "";
                case "inventory": return S.MetButler && !S.Inventoried ? "[E] 清点工具" : "";
                case "breaker": return S.KnowsCircuit && !S.SabotagedBreaker ? "[E] 拧松二号闸的螺丝" : "";
                case "lamp_0":
                case "lamp_1":
                case "lamp_2": return _lampsAllowed && prop.Light != null && prop.Light.enabled ? "[E] 拧下灯泡" : "";
            }
            return "";
        }

        public override void PropUsed(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "tray_002":
                case "tray_005":
                    _tray = prop.Id.Substring(5);
                    P.Actions.TakeTray(prop.Part);
                    foreach (var c in prop.GetComponents<Collider>()) c.enabled = false;
                    break;
                case "place_002":
                    T.Run(FeedLin(prop), null);
                    break;
                case "tea":
                    T.Run(Tea(prop), prop.transform);
                    break;
                case "stain":
                    T.Run(Stain(prop), null);
                    break;
                case "inventory":
                    T.Run(Inventory(), prop.transform);
                    break;
                case "breaker":
                    P.Actions.Handle(prop.Hand, 1.1f, true, () =>
                    {
                        S.SabotagedBreaker = true;
                        GameAudio.Instance?.PlayBulb(prop.Hand.position);
                        G.Say("", "松了两圈。平时看不出来，一吃重就会跳。备餐间那只电水壶，就够重了。", 5.5f);
                        G.ObjectiveChanged();
                        G.Commit();
                    });
                    break;
                case "lamp_0":
                case "lamp_1":
                case "lamp_2":
                    P.Actions.Handle(prop.Hand, 1.2f, true, () => LampOut(prop));
                    break;
            }
        }

        private IEnumerator FeedLin(StoryProp place)
        {
            yield return P.Actions.PutTray(place.Hand.position, place.Hand.eulerAngles.y);
            _tray = "";
            S.FedLin = true;
            G.ObjectiveChanged();
            G.Commit();
            var lin = Person("lin");
            if (lin == null) yield break;
            T.Look(lin.Face, lin);
            yield return new WaitForSeconds(0.5f);
            yield return LinScript();
        }

        private IEnumerator Tea(StoryProp tea)
        {
            yield return T.Say("", "杯底沉着一点没化开的粉。杯身上用红笔写着：08。");
            yield return T.Ask("喝掉。", "倒进旁边的花盆。");
            if (T.Choice == 0)
            {
                S.DrankTea = true;
                GameAudio.Instance?.PlayCup(tea.transform.position);
                yield return T.Say("", "甜的。甜得发苦。");
            }
            else
            {
                S.RefusedTea = true;
                GameAudio.Instance?.PlayCup(tea.transform.position);
                yield return T.Say("", "花盆里的土一直是湿的。这株花早就死了。");
            }
            if (tea.Part != null) tea.Part.gameObject.SetActive(false);
            G.Commit();
        }

        private IEnumerator Stain(StoryProp stain)
        {
            yield return P.Actions.Wipe(stain);
            stain.gameObject.SetActive(false);
            yield return T.Say("", "抹布拧出来的水是褐色的。登记表夹在门边：008 门外，污渍一处，性质：");
            yield return T.Ask("红酒。", "血。");
            S.WroteBlood = T.Choice == 1;
            S.StainWiped = true;
            GameAudio.Instance?.PlayPaper();
            yield return new WaitForSeconds(0.8f);

            // Whoever is in there has been listening to someone scrub their floor.
            var door = Door("Door_008");
            if (door != null) T.Look(door.transform.Find("Threshold"));
            for (int i = 0; i < 3; i++)
            {
                GameAudio.Instance?.PlayKnock(door != null ? door.transform.position : stain.transform.position, 0.35f);
                yield return new WaitForSeconds(0.42f);
            }
            yield return new WaitForSeconds(0.5f);
            PhaseDirector.Instance?.Refresh();
            var badge = GameObject.Find("Pickup_Badge07");
            if (badge != null)
            {
                Vector3 end = badge.transform.position, start = end + Vector3.forward * 0.42f;
                GameAudio.Instance?.PlaySlide(end);
                float t = 0f;
                while (t < 1f)
                {
                    t = Mathf.Min(1f, t + Time.deltaTime / 0.75f);
                    badge.transform.position = Vector3.Lerp(start, end, 1f - (1f - t) * (1f - t) * (1f - t));
                    yield return null;
                }
            }
            yield return T.Say("", "（有人从门缝底下，慢慢推出来一样东西。）");
            G.ObjectiveChanged();
            G.Commit();
        }

        private IEnumerator Inventory()
        {
            yield return T.Say("", "活扳手一把，管钳一把，锤子一把。撬棍一根。清点表上只差一个签名。");
            yield return T.Ask("照实登记，放回原处。", "挂一截旧铁管顶数，真的藏到楼梯底下。", "别管表了，直接揣走。");
            S.Tool = (ToolAction)T.Choice;
            S.Inventoried = true;
            if (S.Tool != ToolAction.None) yield return G.Blink(0.9f, () =>
            {
                GameAudio.Instance?.PlayMetal(P.transform.position);
                PhaseDirector.Instance?.Refresh();
            });
            if (S.Tool == ToolAction.Loud) S.HasCrowbar = true;
            yield return T.Say("", S.Tool == ToolAction.None ? "签了字。撬棍挂回钉子上，夜里想要，得自己下来拿。"
                : S.Tool == ToolAction.Stashed ? "铁管挂在原处，远看一模一样。撬棍塞进了楼梯底下的检修口。"
                : "墙上空了一个钩子，灰上留着撬棍的影子。谁进来都看得见。");
            G.ObjectiveChanged();
            G.Commit();
        }

        public override void ItemPicked(ItemId item)
        {
            if (item != ItemId.Badge07) return;
            S.HasBadge07 = true;
            G.Say("", "一张员工牌。07 号。", 2.8f);
            G.Say("", "背面用指甲划了三道。第三道只划了一半。", 4.2f);
        }

        // ------------------------------------------------------------------ the end of the shift

        public override string BedPrompt => WorkDone ? "[E] 躺下，等天黑" : "[E] 床";

        public override bool TryBed()
        {
            if (WorkDone) return true;
            G.Say("", "活还没干完。管家会来找。", 2.4f);
            return false;
        }

        public override StoryPhase? Next => StoryPhase.NightFive;
        public override string EndWhen => "第五日　日落";
        public override string EndHead => "白班结束";
        public override string EndLine => "晚上，他们会换一副样子。";
        public override string EndSheet => "静养楼　白班交接";
        public override string[] EndNotes => new[]
        {
            S.HelpedRemoveLights ? "002　灯都拆了" : "002　灯还亮着",
            S.TrustMrZhou ? "005　他没病" : "005　不肯开门",
            S.WroteBlood ? "008　写的是血" : "008　写的是红酒",
            S.Tool == ToolAction.Stashed ? "撬棍藏在楼梯底下" : S.Tool == ToolAction.Loud ? "撬棍在我身上" : "撬棍在工具间",
            S.DrankTea ? "茶，喝了" : "茶，没喝"
        };
        public override string[] EndLast => new[] { "接班的人：", "——还是我。" };
        public override string EndHint => "天黑了";
    }
}
