using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Doors open away from whoever pushes them, so every leaf may swing either way. This
    /// turns each one through both arcs and reports any piece of furniture it would pass
    /// through, triangle by triangle: bounding boxes cry wolf at every table with legs.
    /// </summary>
    public static partial class NightSliceBuilder
    {
        private static void CheckDoorSwings()
        {
            var doors = Object.FindObjectsByType<DoorInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var things = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.enabled && r.GetComponentInParent<DoorInteractable>(true) == null && r.GetComponent<MeshFilter>() != null && r.GetComponent<MeshFilter>().sharedMesh != null
                    && r.GetComponentInParent<FirstPersonController>(true) == null && r.GetComponentInParent<InspectorAI>(true) == null
                    && (_titleSet == null || !r.transform.IsChildOf(_titleSet.transform))).ToArray();
            int clean = 0;
            foreach (var door in doors.OrderBy(d => d.name))
            {
                var leaf = door.HingePivot.Find("Leaf");
                float width = leaf.localPosition.x * 2f, height = leaf.GetComponent<BoxCollider>().size.y;
                Vector3 hinge = door.HingePivot.position;
                var sweep = new Bounds(hinge + Vector3.up * height * 0.5f, new Vector3(width * 2f + 0.1f, height, width * 2f + 0.1f));
                var hits = new Dictionary<string, string>();
                foreach (var r in things)
                {
                    if (!r.bounds.Intersects(sweep)) continue;
                    var tris = Triangles(r, sweep);
                    if (tris.Count == 0) continue;
                    foreach (int way in new[] { 1, -1 })
                        for (float angle = 12f; (door.SwingOnly == 0 || door.SwingOnly == way) && angle <= door.OpenAngle + 0.1f; angle += 4f)
                        {
                            Quaternion turn = door.transform.rotation * Quaternion.Euler(0f, angle * way, 0f);
                            // The leaf but for the hand's breadth at the hinge, which belongs to the frame; and the levers.
                            bool hit = Touches(tris, hinge + turn * new Vector3((width + 0.14f) * 0.5f, height * 0.5f, 0f), turn, new Vector3((width - 0.14f) * 0.5f - 0.008f, height * 0.5f - 0.03f, 0.022f))
                                || Touches(tris, hinge + turn * new Vector3(width - 0.12f, 1.03f, 0f), turn, new Vector3(0.09f, 0.07f, 0.075f));
                            if (!hit) continue;
                            string what = Named(r.transform);
                            if (!hits.ContainsKey(what)) hits[what] = $"{what} at {angle * way:F0}";
                            break;
                        }
                }
                if (hits.Count == 0) clean++;
                else Report.AppendLine($"DOOR HITS {door.name}: {string.Join(", ", hits.Values)}");
            }
            Report.AppendLine($"doors that swing clear both ways: {clean} of {doors.Length}");
        }

        private static string Named(Transform t)
        {
            while (t.parent != null && t.parent.parent != null && t.parent.parent.parent != null) t = t.parent;
            return t.parent != null ? t.parent.name + "/" + t.name : t.name;
        }

        private static List<Vector3> Triangles(MeshRenderer r, Bounds within)
        {
            var mesh = r.GetComponent<MeshFilter>().sharedMesh;
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] = r.transform.TransformPoint(v[i]);
            var t = mesh.triangles;
            var kept = new List<Vector3>();
            for (int i = 0; i < t.Length; i += 3)
            {
                var b = new Bounds(v[t[i]], Vector3.zero);
                b.Encapsulate(v[t[i + 1]]);
                b.Encapsulate(v[t[i + 2]]);
                if (!b.Intersects(within)) continue;
                kept.Add(v[t[i]]); kept.Add(v[t[i + 1]]); kept.Add(v[t[i + 2]]);
            }
            return kept;
        }

        private static bool Touches(List<Vector3> tris, Vector3 centre, Quaternion turn, Vector3 half)
        {
            Quaternion back = Quaternion.Inverse(turn);
            for (int i = 0; i < tris.Count; i += 3)
                if (BoxMeets(back * (tris[i] - centre), back * (tris[i + 1] - centre), back * (tris[i + 2] - centre), half)) return true;
            return false;
        }

        /// <summary>Separating axes between a triangle and a box about the origin.</summary>
        private static bool BoxMeets(Vector3 a, Vector3 b, Vector3 c, Vector3 h)
        {
            bool Apart(Vector3 n)
            {
                if (n.sqrMagnitude < 1e-12f) return false;
                float p = Vector3.Dot(a, n), q = Vector3.Dot(b, n), s = Vector3.Dot(c, n);
                float reach = h.x * Mathf.Abs(n.x) + h.y * Mathf.Abs(n.y) + h.z * Mathf.Abs(n.z);
                return Mathf.Min(p, Mathf.Min(q, s)) > reach || Mathf.Max(p, Mathf.Max(q, s)) < -reach;
            }
            if (Apart(Vector3.right) || Apart(Vector3.up) || Apart(Vector3.forward)) return false;
            Vector3 e0 = b - a, e1 = c - b, e2 = a - c;
            if (Apart(Vector3.Cross(e0, e1))) return false;
            foreach (var e in new[] { e0, e1, e2 })
                if (Apart(Vector3.Cross(Vector3.right, e)) || Apart(Vector3.Cross(Vector3.up, e)) || Apart(Vector3.Cross(Vector3.forward, e))) return false;
            return true;
        }
    }
}
