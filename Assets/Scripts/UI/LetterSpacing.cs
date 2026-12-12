using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CheckoutDay6
{
    /// <summary>
    /// Tracking for a legacy UI Text: opens every line up by a fixed amount between glyphs,
    /// keeping the line where its alignment puts it. Must sit above any Shadow on the same
    /// object, because effects run in component order and a shadow doubles the glyphs.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class LetterSpacing : BaseMeshEffect
    {
        /// <summary>Extra space after each glyph, in ems (1 = one font size).</summary>
        public float Em;

        private static readonly List<UIVertex> Verts = new List<UIVertex>();
        private static readonly List<int> Line = new List<int>();

        /// <summary>How much wider the tracking makes a single line of <paramref name="glyphs"/> glyphs.</summary>
        public float Extra(int glyphs, int fontSize) => Mathf.Max(0, glyphs - 1) * Em * fontSize;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || Mathf.Approximately(Em, 0f)) return;
            var text = GetComponent<Text>();
            if (text == null) return;

            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            float step = Em * text.fontSize;
            float align = ((int)text.alignment % 3) * 0.5f;   // left 0, centre 0.5, right 1

            // Glyphs come six vertices at a time, left to right; a glyph that starts further
            // left than the one before it has begun a new line. Empty quads (spaces, rich
            // text tags) carry no ink and are left out of the count.
            Line.Clear();
            float lastLeft = float.NegativeInfinity;
            for (int q = 0; q + 5 < Verts.Count; q += 6)
            {
                float left = float.PositiveInfinity, right = float.NegativeInfinity;
                for (int k = 0; k < 6; k++)
                {
                    float x = Verts[q + k].position.x;
                    if (x < left) left = x;
                    if (x > right) right = x;
                }
                if (right - left < 0.01f) continue;
                if (left < lastLeft - 0.01f) Flush(step, align);
                Line.Add(q);
                lastLeft = left;
            }
            Flush(step, align);

            vh.Clear();
            vh.AddUIVertexTriangleStream(Verts);
        }

        private static void Flush(float step, float align)
        {
            int n = Line.Count;
            for (int i = 0; i < n; i++)
            {
                float shift = (i - align * (n - 1)) * step;
                int q = Line[i];
                for (int k = 0; k < 6; k++)
                {
                    var v = Verts[q + k];
                    v.position.x += shift;
                    Verts[q + k] = v;
                }
            }
            Line.Clear();
        }
    }
}
