using System.Collections;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// What the two last nights have in common: a crowbar to find, a plate in the linen room's
    /// floor to force, a breaker to pull, and nothing to be gained by being seen doing it.
    /// </summary>
    public abstract class AfterDark : Chapter
    {
        protected static bool Dark => PowerGrid.Instance != null && PowerGrid.Instance.IsCut;

        protected virtual string BreakerPrompt => "[E] 拉下总闸";
        protected virtual void PullBreaker(StoryProp prop) =>
            P.Actions.Handle(prop.Hand, 0.35f, false, () => PowerGrid.Instance?.Cut(true));

        public override string PropPrompt(StoryProp prop)
        {
            switch (prop.Id)
            {
                case "crowbar": return !S.HasCrowbar ? "[E] 取下撬棍" : "";
                case "stash": return !S.HasCrowbar ? "[E] 把撬棍抽出来" : "";
                case "breaker": return !Dark ? BreakerPrompt : "";
                case "hatch_up": return S.ShortcutOpened ? "[E] 爬上去（布草间）" : S.HasCrowbar ? "[E] 撬开头顶的盖板" : "";
                case "hatch_down": return S.ShortcutOpened ? "[E] 爬下去（工具间）" : "";
            }
            return base.PropPrompt(prop);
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
                        if (prop.Id == "crowbar") S.TookBarAtNight = true;
                        GameAudio.Instance?.PlayMetal(prop.transform.position);
                        Noise(prop.transform.position, 5f);
                        if (prop.Part != null) prop.Part.gameObject.SetActive(false);
                        G.Say("", "撬棍，冷的，比想的沉。", 2.6f);
                        G.ObjectiveChanged();
                        G.Commit();
                    });
                    break;
                case "breaker":
                    PullBreaker(prop);
                    break;
                case "hatch_up":
                    if (S.ShortcutOpened) Climb("Mark_HatchTop");
                    else G.StartCoroutine(ForceHatch(prop.transform.position));
                    break;
                case "hatch_down":
                    Climb("Mark_HatchBottom");
                    break;
                default:
                    base.PropUsed(prop);
                    break;
            }
        }

        /// <summary>The bar goes in beside a door's handle and the lock gives.</summary>
        protected void PryAt(DoorInteractable door, float noise, System.Action gives)
        {
            P.Actions.Pry(door.LeverFacing(P.transform.position).position + Vector3.up * 0.24f, () =>
            {
                Noise(door.transform.position, noise);
                gives();
            });
        }

        /// <summary>Up the ladder in the dark with the bar over one's head: heard, not seen.</summary>
        private IEnumerator ForceHatch(Vector3 at)
        {
            yield return G.Blink(3.0f, () =>
            {
                GameAudio.Instance?.PlayLadder();
                G.StartCoroutine(Strain(at));
            });
            S.ShortcutOpened = true;
            Noise(at, 12f);
            PhaseDirector.Instance?.Refresh();
            G.Say("", "锁扣崩了。上面是布草间。从今往后，这儿都能走。", 4f);
            G.Commit();
        }

        private static IEnumerator Strain(Vector3 at)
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
    }
}
