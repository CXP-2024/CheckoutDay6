using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// What a pistol shot looks like, the way a film shows it: for two or three frames a
    /// flame at the muzzle (a different shape every shot, seen as a star from the front and
    /// as a tongue from the side) that lights the corridor, then burning powder, a breath of
    /// smoke and the spent case thrown out to the right. The bullet itself is never seen.
    /// Where it lands there is a hole, plaster chips, dust and the crack of the impact, so a
    /// miss is something the player finds in the wall next to them.
    /// </summary>
    public class GunEffects : MonoBehaviour
    {
        [Header("Muzzle")]
        /// <summary>Two planes through the barrel, at right angles: the flame seen from the side.</summary>
        public Renderer[] FlashSides;
        /// <summary>A plane across the barrel: the flame seen from where the gun points.</summary>
        public Renderer FlashFront;
        public Texture2D[] SideShapes;
        public Texture2D[] FrontShapes;
        public float FlashSeconds = 0.045f;
        public ParticleSystem Smoke;
        public ParticleSystem Sparks;
        public ParticleSystem Casing;

        [Header("Impact")]
        public ParticleSystem Dust;
        public ParticleSystem Chips;
        public Transform[] Holes;

        public int Impacts { get; private set; }
        public int Shots { get; private set; }

        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private MaterialPropertyBlock _block;
        private Vector3[] _sideScale;
        private Vector3 _frontScale;
        private float _flashUntil;
        private int _nextHole;

        private void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (FlashSides != null)
            {
                _sideScale = new Vector3[FlashSides.Length];
                for (int i = 0; i < FlashSides.Length; i++)
                    if (FlashSides[i] != null) _sideScale[i] = FlashSides[i].transform.localScale;
            }
            if (FlashFront != null) _frontScale = FlashFront.transform.localScale;
            ShowFlash(false);
            // Dust, chips and holes stay where the bullet hit, not with whoever fired it.
            if (Dust != null) Dust.transform.SetParent(null, true);
            if (Chips != null) Chips.transform.SetParent(null, true);
            if (Holes != null)
                foreach (var h in Holes)
                    if (h != null)
                    {
                        h.SetParent(null, true);
                        h.gameObject.SetActive(false);
                    }
        }

        public void Fire(Vector3 muzzle, Vector3 aimPoint, bool hitPlayer, LayerMask occluders)
        {
            Shots++;
            Flash();
            if (Smoke != null) Smoke.Emit(5);
            if (Sparks != null) Sparks.Emit(Random.Range(7, 12));
            if (Casing != null) Casing.Emit(1);

            if (hitPlayer) return;
            Vector3 dir = (aimPoint - muzzle).normalized;
            dir = (dir + Random.insideUnitSphere * 0.025f).normalized;
            if (Physics.Raycast(muzzle, dir, out var hit, 60f, occluders, QueryTriggerInteraction.Ignore)) Impact(hit);
        }

        private void Flash()
        {
            if (FlashSides != null)
            {
                Texture2D shape = SideShapes != null && SideShapes.Length > 0 ? SideShapes[Random.Range(0, SideShapes.Length)] : null;
                float size = Random.Range(0.8f, 1.25f);
                for (int i = 0; i < FlashSides.Length; i++)
                {
                    if (FlashSides[i] == null) continue;
                    SetShape(FlashSides[i], shape);
                    // Mirrored at random, so the same five shapes do not read as five shapes.
                    Vector3 s = _sideScale[i] * size;
                    if (Random.value < 0.5f) s.x = -s.x;
                    FlashSides[i].transform.localScale = s;
                }
            }
            if (FlashFront != null)
            {
                SetShape(FlashFront, FrontShapes != null && FrontShapes.Length > 0 ? FrontShapes[Random.Range(0, FrontShapes.Length)] : null);
                FlashFront.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                FlashFront.transform.localScale = _frontScale * Random.Range(0.8f, 1.3f);
            }
            ShowFlash(true);
            _flashUntil = Time.time + FlashSeconds;
        }

        private void SetShape(Renderer r, Texture2D shape)
        {
            if (shape == null) return;
            r.GetPropertyBlock(_block);
            _block.SetTexture(BaseMap, shape);
            r.SetPropertyBlock(_block);
        }

        private void ShowFlash(bool on)
        {
            if (FlashSides != null)
                foreach (var r in FlashSides)
                    if (r != null) r.enabled = on;
            if (FlashFront != null) FlashFront.enabled = on;
        }

        private void Impact(RaycastHit hit)
        {
            Impacts++;
            if (Holes != null && Holes.Length > 0)
            {
                var hole = Holes[_nextHole++ % Holes.Length];
                if (hole != null)
                {
                    hole.SetParent(hit.collider.transform, true);
                    hole.SetPositionAndRotation(hit.point + hit.normal * 0.004f,
                        Quaternion.LookRotation(-hit.normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
                    hole.gameObject.SetActive(true);
                }
            }
            Quaternion outward = Quaternion.LookRotation(hit.normal);
            if (Dust != null)
            {
                Dust.transform.SetPositionAndRotation(hit.point + hit.normal * 0.02f, outward);
                Dust.Emit(12);
            }
            if (Chips != null)
            {
                Chips.transform.SetPositionAndRotation(hit.point + hit.normal * 0.01f, outward);
                Chips.Emit(Random.Range(9, 15));
            }
            GameAudio.Instance?.PlayImpact(hit.point, 0.9f, 1.35f);
        }

        private void Update()
        {
            if (_flashUntil > 0f && Time.time > _flashUntil)
            {
                _flashUntil = 0f;
                ShowFlash(false);
            }
        }
    }
}
