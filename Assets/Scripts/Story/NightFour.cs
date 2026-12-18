using System.Collections.Generic;
namespace CheckoutDay6
{
    /// <summary>Night four, 23:40. Nobody is coming to take over.</summary>
    public class NightFour : Chapter
    {
        public override string TitleLine => "第四日 · 夜";
        public override string TitleSubLine => "23:40　员工宿舍";
        public override int ClockStart => 23 * 3600 + 40 * 60;

        public override string Objective
        {
            get
            {
                switch (S.Stage)
                {
                    case NightStage.ReadWarning: return "看看书桌上那张纸条";
                    case NightStage.FindKey: return "去布草间，找档案室的备用钥匙";
                    case NightStage.FindNotice: return "进档案室，找第六日的安排";
                    case NightStage.ReturnToDorm: return "回员工宿舍，躺回床上";
                    default: return "";
                }
            }
        }

        public override List<ChapterTask> Tasks
        {
            get
            {
                switch (S.Stage)
                {
                    case NightStage.ReadWarning: return Tips("就在宿舍里，台灯底下", "走到跟前，按 E 拿起来");
                    case NightStage.FindKey: return Tips("布草间：在客房走廊，005 斜对面", "钥匙：最里面那排架子，床单底下", "护士在巡夜，脚步要轻");
                    case NightStage.FindNotice: return Tips("出布草间右转，走到头再右转", "右手边，门牌写着“档案室”", "通知：进门左手，台灯下的桌上");
                    case NightStage.ReturnToDorm: return Tips("出档案室右转，走到头再右转", "宿舍：左手边，最里面那扇门", "刚才那一声很响，她会过来看");
                    default: return null;
                }
            }
        }

        private static List<ChapterTask> Tips(params string[] lines)
        {
            var t = new List<ChapterTask>();
            foreach (var l in lines) t.Add(ChapterTask.Tip(l));
            return t;
        }

        public override void Open(bool resumed)
        {
            if (!resumed)
            {
                G.Say("广播", "各位员工，晚上好。夜间查房已经开始，请留在宿舍内。", 4.5f, G.IntroDuration);
                G.Say("广播", "祝您休息愉快。", 2.5f, G.IntroDuration + 0.2f);
                return;
            }
            // Say what was kept, so nobody goes looking for something already in their pocket.
            string kept = S.HasSealNotice ? "封楼通知还在口袋里。"
                : S.HasServiceKey ? "档案室的钥匙还在口袋里。"
                : "外面的脚步声还在。";
            G.Say("", (Placed ? "接着刚才的地方。" : "你又回到了宿舍。") + kept, 4f, 1.5f);
        }

        public override void NoteClosed(NoteInteractable note)
        {
            switch (note.NoteId)
            {
                case "warning":
                    G.AdvanceTo(NightStage.FindKey);
                    break;
                case "seal_notice":
                    if (S.HasSealNotice) return;
                    S.HasSealNotice = true;
                    G.MarkConsumed(note.PersistId);
                    G.AdvanceTo(NightStage.ReturnToDorm);
                    G.Say("", "你把通知折好，塞进了制服口袋。", 3f);
                    note.OnTaken();
                    break;
            }
        }

        public override void ItemPicked(ItemId item)
        {
            if (item != ItemId.ServiceKey) return;
            G.Say("", "一把贴着“档案”标签的钥匙。", 3f);
            G.AdvanceTo(NightStage.FindNotice);
        }

        public override string BedPrompt => S.Stage == NightStage.ReturnToDorm ? "[E] 躺下，等天亮" : "[E] 床";

        public override bool TryBed()
        {
            if (S.Stage != NightStage.ReturnToDorm)
            {
                G.Say("", "现在还睡不着。", 2.2f);
                return false;
            }
            if (Threats.AnyoneAlerted)
            {
                G.Say("", "她就在外面。现在躺下等于送死。", 2.6f);
                return false;
            }
            S.Stage = NightStage.Complete;
            return true;
        }

        public override StoryPhase? Next => StoryPhase.DayFive;
        public override string EndWhen => "第六日　18:00　封楼";
        public override string EndHead => "第四夜结束";
        public override string EndLine => "撤离名单上没有你。";
        public override string[] EndNotes
        {
            get
            {
                var t = NightTally;
                return new[] { t[0], t[1], t[2], t[3], "通知在我口袋里。" };
            }
        }
    }
}
