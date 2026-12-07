using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>
    /// Decides whether a sound reaches a listener. A sound is heard either straight through
    /// the building, losing most of its reach at every wall or closed door it crosses, or
    /// around corners along the walkable route, which only closed doors muffle.
    /// </summary>
    public static class Hearing
    {
        /// <summary>Sound bends around corners less well than it travels in a straight line.</summary>
        public const float IndirectFactor = 0.8f;

        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static NavMeshPath _path;

        public static bool CanHear(Vector3 source, float radius, Vector3 ear)
        {
            return CanHear(source, radius, ear, out _);
        }

        public static bool CanHear(Vector3 source, float radius, Vector3 ear, out string how)
        {
            how = "too far";
            Vector3 src = source + Vector3.up * 1.0f;
            float direct = Vector3.Distance(src, ear);
            if (direct > radius) return false;

            float reach = radius * Transmission(src, ear);
            if (direct <= reach)
            {
                how = "direct";
                return true;
            }

            // Around the corner: follow the walkable route between the two points.
            if (_path == null) _path = new NavMeshPath();
            if (NavMesh.SamplePosition(source, out var a, 2f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(ear, out var b, 2.5f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, _path) &&
                _path.status == NavMeshPathStatus.PathComplete)
            {
                var c = _path.corners;
                float length = 0f;
                float through = 1f;
                for (int i = 1; i < c.Length; i++)
                {
                    length += Vector3.Distance(c[i - 1], c[i]);
                    through *= Transmission(c[i - 1] + Vector3.up, c[i] + Vector3.up);
                }
                if (length <= radius * IndirectFactor * through)
                {
                    how = "around the corner";
                    return true;
                }
            }

            how = "muffled by walls";
            return false;
        }

        /// <summary>Fraction of a sound's reach left after crossing everything between two points.</summary>
        public static float Transmission(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.01f) return 1f;
            int n = Physics.RaycastNonAlloc(from, d / dist, Hits, dist, 1, QueryTriggerInteraction.Ignore);
            float t = 1f;
            for (int i = 0; i < n; i++)
            {
                var blocker = Hits[i].collider.GetComponentInParent<SoundBlocker>();
                if (blocker != null) t *= blocker.Transmission;
            }
            return t;
        }
    }
}
