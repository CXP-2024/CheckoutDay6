using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// A thing in the building that means something to the story: a lamp to be put out, a
    /// tool on its hook, the stain by 008. It carries only its name and its parts; whether it
    /// can be used, and what then happens, is the running chapter's business.
    /// </summary>
    public class StoryProp : MonoBehaviour, IInteractable
    {
        public string Id = "";
        /// <summary>Where the hand goes. Defaults to this object.</summary>
        public Transform Grip;
        /// <summary>The part that moves, goes out or leaves with the player.</summary>
        public Transform Part;
        public Light Light;
        public Renderer Glow;
        /// <summary>Shown as narration when there is nothing to do with it but look.</summary>
        [TextArea(2, 4)] public string Look = "";
        public string LookPrompt = "";

        public Transform Hand => Grip != null ? Grip : transform;

        public string GetPromptText(FirstPersonController player)
        {
            string p = GameManager.Instance?.Chapter?.PropPrompt(this);
            if (!string.IsNullOrEmpty(p)) return p;
            return string.IsNullOrEmpty(Look) || GoodsLift.Speechless(Id) ? "" : "[E] " + (LookPrompt.Length > 0 ? LookPrompt : "看看");
        }

        public string GetSecondaryPromptText(FirstPersonController player) => "";

        public void Interact(FirstPersonController player)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Chapter == null) return;
            if (!string.IsNullOrEmpty(gm.Chapter.PropPrompt(this))) gm.Chapter.PropUsed(this);
            else if (Look.Length > 0 && !GoodsLift.Speechless(Id)) gm.SayNow("", Look, Mathf.Clamp(Look.Length * 0.13f, 2.6f, 6.5f));
        }

        public void SecondaryInteract(FirstPersonController player) { }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        /// <summary>Put a lamp out, or light it again: the light and the bulb you can see.</summary>
        public void SetLit(bool on)
        {
            if (Light != null) Light.enabled = on;
            if (Glow == null) return;
            if (on) { Glow.SetPropertyBlock(null); return; }
            var b = new MaterialPropertyBlock();
            b.SetColor(EmissionId, Color.black);
            Glow.SetPropertyBlock(b);
        }

        public static StoryProp Find(string id)
        {
            foreach (var p in FindObjectsByType<StoryProp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p.Id == id) return p;
            return null;
        }
    }
}
