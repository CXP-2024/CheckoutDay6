using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// What a shot looks like: a flash and smoke at the muzzle, a streak for one frame, and
    /// where the bullet lands a hole, a puff of plaster dust and the crack of the impact.
    /// A miss is something the player can see in the wall next to them.
    /// </summary>
    public class GunEffects : MonoBehaviour
    {
        public Renderer Flash;
        public ParticleSystem Smoke;
        public ParticleSystem Dust;
        public LineRenderer Tracer;
        public Transform[] Holes;

        public int Impacts { get; private set; }

        private float _flashUntil, _tracerUntil;
        private int _nextHole;

        private void Awake()
        {
            if (Flash != null) Flash.enabled = false;
            if (Tracer != null) Tracer.enabled = false;
            // Dust and holes stay where the bullet hit, not with the man who fired it.
            if (Dust != null) Dust.transform.SetParent(null, true);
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
            if (Flash != null)
            {
                Flash.enabled = true;
                Flash.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                Flash.transform.localScale = Vector3.one * Random.Range(0.16f, 0.24f);
                _flashUntil = Time.time + 0.045f;
            }
            if (Smoke != null) Smoke.Emit(7);

            Vector3 dir = (aimPoint - muzzle).normalized;
            if (!hitPlayer) dir = (dir + Random.insideUnitSphere * 0.025f).normalized;
            Vector3 end = hitPlayer ? aimPoint : muzzle + dir * 40f;
            if (!hitPlayer && Physics.Raycast(muzzle, dir, out var hit, 60f, occluders, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                Impact(hit);
            }

            if (Tracer != null)
            {
                Tracer.SetPosition(0, muzzle + dir * 0.3f);
                Tracer.SetPosition(1, end);
                Tracer.enabled = true;
                _tracerUntil = Time.time + 0.04f;
            }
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
            if (Dust != null)
            {
                Dust.transform.SetPositionAndRotation(hit.point + hit.normal * 0.02f, Quaternion.LookRotation(hit.normal));
                Dust.Emit(18);
            }
            GameAudio.Instance?.PlayImpact(hit.point, 0.9f, 1.35f);
        }

        private void Update()
        {
            if (Flash != null && Flash.enabled && Time.time > _flashUntil) Flash.enabled = false;
            if (Tracer != null && Tracer.enabled && Time.time > _tracerUntil) Tracer.enabled = false;
        }
    }
}
