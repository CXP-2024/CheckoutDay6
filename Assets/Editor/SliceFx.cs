using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Generated art for the night slice that is not geometry: the readable papers (text
    /// baked into a texture, so the sheet in the player's hand is the thing they read), and
    /// the small textures and particle systems behind a gunshot.
    /// </summary>
    public static class SliceFx
    {
        public const string NoteDir = SliceKit.ArtDir + "/Notes";
        public const string FxDir = SliceKit.ArtDir + "/Fx";

        public enum NoteStyle
        {
            /// <summary>A page torn from a ruled notebook, written by hand.</summary>
            Handwritten,
            /// <summary>A typed internal memo with a red heading and a red office stamp.</summary>
            Official
        }

        private struct Glyph
        {
            public Font Font;
            public char Ch;
            public int Size;
            public float X, Baseline;
            public bool Red;
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>
        /// A sheet of paper lying in the XZ plane: sub-mesh 0 is the written face (+Y) with
        /// UVs 0..1 (u along +X, v along +Z), sub-mesh 1 the blank back.
        /// </summary>
        public static Mesh Sheet(Vector2 size, string name)
        {
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            const float t = 0.0005f;
            var m = new Mesh { name = name };
            m.vertices = new[]
            {
                new Vector3(-hx, t, -hz), new Vector3(-hx, t, hz), new Vector3(hx, t, hz), new Vector3(hx, t, -hz),
                new Vector3(-hx, -t, -hz), new Vector3(-hx, -t, hz), new Vector3(hx, -t, hz), new Vector3(hx, -t, -hz)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            m.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.down, Vector3.down, Vector3.down, Vector3.down
            };
            m.subMeshCount = 2;
            m.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            m.SetTriangles(new[] { 4, 6, 5, 4, 7, 6 }, 1);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ notes

        /// <summary>
        /// Lays out the text, rasterises it with an OS font and composes it onto aged paper.
        /// Returns a Lit material with the result as its base map.
        /// </summary>
        public static Material BakeNote(string name, NoteStyle style, string title, string body, System.Text.StringBuilder report)
        {
            const int W = 1024, H = 1448;
            Directory.CreateDirectory(NoteDir);

            bool hand = style == NoteStyle.Handwritten;
            Font font = Font.CreateDynamicFontFromOSFont(hand
                ? new[] { "KaiTi", "STKaiti", "Microsoft YaHei" }
                : new[] { "FangSong", "STFangsong", "SimSun", "Microsoft YaHei" }, 48);
            Font heading = Font.CreateDynamicFontFromOSFont(new[] { "SimHei", "Microsoft YaHei" }, 48);

            var glyphs = new List<Glyph>();
            var rules = new List<float>();
            var redBars = new List<Rect>();
            Vector2 seal = new Vector2(W - 290f, H - 280f);
            var rng = new System.Random(name.GetHashCode());
            float Jitter(float amount) => (float)(rng.NextDouble() * 2.0 - 1.0) * amount;

            float left = hand ? 96f : 110f, right = W - (hand ? 84f : 110f);
            int size = hand ? 54 : 46;

            // Shrink the text until it fits the page.
            for (; size >= 30; size -= 2)
            {
                glyphs.Clear();
                rules.Clear();
                redBars.Clear();
                float pitch = Mathf.Round(size * (hand ? 1.42f : 1.62f));
                float y;
                if (hand)
                {
                    y = 150f;
                }
                else
                {
                    // Red letterhead, a rule under it, then the subject line.
                    string headText = "内部通知";
                    int hs = 92;
                    float hw = Measure(heading, headText, hs, 26f);
                    Place(glyphs, heading, headText, hs, (W - hw) * 0.5f, 208f, true, 26f, null);
                    redBars.Add(new Rect(left - 20f, 250f, right - left + 40f, 6f));
                    redBars.Add(new Rect(left - 20f, 262f, right - left + 40f, 2f));
                    string tag = "不得张贴";
                    Place(glyphs, heading, tag, 30, right - Measure(heading, tag, 30, 4f), 312f, true, 4f, null);
                    y = 392f;
                }

                foreach (string para in body.Split('\n'))
                {
                    if (para.Length == 0) { y += pitch * (hand ? 0.5f : 0.34f); continue; }
                    // The signature and the office name sit on the right, on one line.
                    if (para.StartsWith("——") || para.StartsWith("　　　　"))
                    {
                        string sig = para.Trim('　', ' ');
                        if (!hand) y += pitch * 0.5f;
                        float sx = right - Measure(font, sig, size, 0f) - (hand ? 10f : 60f);
                        Place(glyphs, font, sig, size, sx, y, false, 0f, hand ? (Func<float>)(() => Jitter(1.6f)) : null);
                        if (hand) rules.Add(y + size * 0.16f);
                        seal = new Vector2(sx + Measure(font, sig, size, 0f) * 0.5f, y - size * 0.35f);
                        y += pitch;
                        continue;
                    }
                    foreach (string line in Wrap(font, para, size, right - left))
                    {
                        Place(glyphs, font, line, size, left + (hand ? Jitter(5f) : 0f), y, false, 0f, hand ? (Func<float>)(() => Jitter(1.6f)) : null);
                        if (hand) rules.Add(y + size * 0.16f);
                        y += pitch;
                    }
                }
                float bottom = y - pitch + size * 0.3f;
                if (bottom < H - (hand ? 70f : 170f)) break;
            }
            report?.AppendLine($"note {name}: font size {size}, {glyphs.Count} glyphs");

            // Every character must be in the font atlases before any of them is drawn:
            // asking for more can rebuild an atlas and move the ones already placed.
            var wanted = new Dictionary<(Font, int), System.Text.StringBuilder>();
            foreach (var g in glyphs)
            {
                if (!wanted.TryGetValue((g.Font, g.Size), out var sb)) wanted[(g.Font, g.Size)] = sb = new System.Text.StringBuilder();
                sb.Append(g.Ch);
            }
            foreach (var kv in wanted) kv.Key.Item1.RequestCharactersInTexture(kv.Value.ToString(), kv.Key.Item2, FontStyle.Normal);
            foreach (var kv in wanted) kv.Key.Item1.RequestCharactersInTexture(kv.Value.ToString(), kv.Key.Item2, FontStyle.Normal);

            // Coverage masks: red channel = dark ink, green channel = red ink.
            Color32[] Raster(Func<Glyph, bool> wantGlyph)
            {
                var rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, W, H, 0f);
                foreach (Font f in new[] { font, heading })
                {
                    f.material.SetPass(0);
                    GL.Begin(GL.QUADS);
                    foreach (var g in glyphs)
                    {
                        if (g.Font != f || !wantGlyph(g)) continue;
                        if (!f.GetCharacterInfo(g.Ch, out CharacterInfo ci, g.Size, FontStyle.Normal)) continue;
                        GL.Color(g.Red ? new Color(0f, 1f, 0f, 1f) : new Color(1f, 0f, 0f, 1f));
                        // Drawn twice, a pixel apart: thin strokes otherwise fade to grey once
                        // the page is seen smaller than it was drawn.
                        for (int pass = 0; pass < 2; pass++)
                        {
                            float x0 = g.X + ci.minX + pass, x1 = g.X + ci.maxX + pass, y0 = g.Baseline - ci.maxY, y1 = g.Baseline - ci.minY;
                            GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y0, 0f);
                            GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y0, 0f);
                            GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y1, 0f);
                            GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y1, 0f);
                        }
                    }
                    GL.End();
                }
                GL.PopMatrix();
                var mask = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
                mask.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                mask.Apply();
                RenderTexture.active = previous;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                Color32[] px = mask.GetPixels32();
                UnityEngine.Object.DestroyImmediate(mask);
                return px;
            }

            // Which way up does the read-back come? Draw only the top third of the page and
            // see which half of the buffer the ink lands in.
            Color32[] probe = Raster(g => g.Baseline < H / 3f);
            long firstHalf = 0, secondHalf = 0;
            for (int i = 0; i < probe.Length; i += 7)
            {
                int v = probe[i].r + probe[i].g;
                if (i < probe.Length / 2) firstHalf += v; else secondHalf += v;
            }
            bool textureRowZeroIsTop = firstHalf > secondHalf;
            report?.AppendLine($"note {name}: read-back row zero is the top of the page = {textureRowZeroIsTop} ({firstHalf} vs {secondHalf})");
            Color32[] m = Raster(g => true);

            Color paper = hand ? new Color(0.7f, 0.66f, 0.53f) : new Color(0.74f, 0.72f, 0.65f);
            Color ink = hand ? new Color(0.03f, 0.035f, 0.11f) : new Color(0.03f, 0.028f, 0.026f);
            Color red = new Color(0.66f, 0.07f, 0.06f);
            Color ruleColor = new Color(0.45f, 0.55f, 0.72f);

            // Stamp: a ring with a star, pressed unevenly, over the office's name.
            const float sealR = 128f;

            var outPx = new Color32[W * H];
            for (int py = 0; py < H; py++)          // py counts from the top of the page
            {
                int srcRow = textureRowZeroIsTop ? py : H - 1 - py;
                int dstRow = H - 1 - py;            // textures are stored bottom row first
                for (int px = 0; px < W; px++)
                {
                    Color32 c = m[srcRow * W + px];
                    float dark = c.r / 255f, redInk = c.g / 255f;

                    // Paper: blotchy, darker toward the edges, creased where it was folded.
                    float n = Mathf.PerlinNoise(px * 0.006f + 3.1f, py * 0.006f + 7.7f) * 0.6f + Mathf.PerlinNoise(px * 0.035f, py * 0.035f) * 0.3f + Mathf.PerlinNoise(px * 0.4f, py * 0.4f) * 0.1f;
                    float shade = 0.9f + n * 0.14f;
                    float ex = Mathf.Min(px, W - 1 - px) / 90f, ey = Mathf.Min(py, H - 1 - py) / 90f;
                    shade *= 0.9f + 0.1f * Mathf.Clamp01(Mathf.Min(ex, ey));
                    foreach (float fold in new[] { H / 3f, H * 2f / 3f })
                    {
                        float d = py - fold;
                        if (Mathf.Abs(d) < 5f) shade *= d < 0f ? 1f - 0.07f * (1f - Mathf.Abs(d) / 5f) : 1f + 0.035f * (1f - d / 5f);
                    }
                    Color col = paper * shade;

                    if (hand)
                    {
                        foreach (float ry in rules)
                            if (Mathf.Abs(py - ry) < 1.1f) col = Color.Lerp(col, ruleColor, 0.38f);
                        // Margin line down the left, the way exercise books have.
                        if (Mathf.Abs(px - 70f) < 1.2f) col = Color.Lerp(col, new Color(0.75f, 0.4f, 0.4f), 0.4f);
                    }
                    else
                    {
                        foreach (var bar in redBars)
                            if (bar.Contains(new Vector2(px, py))) redInk = Mathf.Max(redInk, 0.9f);
                        float sd = Vector2.Distance(new Vector2(px, py), seal);
                        float press = 0.55f + 0.45f * Mathf.PerlinNoise(px * 0.05f + 11f, py * 0.05f + 5f);
                        if (Mathf.Abs(sd - sealR) < 5f) redInk = Mathf.Max(redInk, 0.8f * press);
                        if (sd < sealR * 0.42f && InStar(new Vector2(px, py) - seal, sealR * 0.4f)) redInk = Mathf.Max(redInk, 0.8f * press);
                    }

                    // Ink sinks in unevenly.
                    float bite = 0.86f + 0.14f * Mathf.PerlinNoise(px * 0.21f, py * 0.21f);
                    col = Color.Lerp(col, ink, Mathf.Clamp01(dark * 2.1f) * bite);
                    col = Color.Lerp(col, red, Mathf.Clamp01(redInk) * 0.86f);
                    col.a = 1f;
                    outPx[dstRow * W + px] = col;
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels32(outPx);
            tex.Apply();
            string path = $"{NoteDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 2048;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            imp.SaveAndReimport();

            // The page can light itself: PlayerActions turns this up while it is held to be
            // read, so the words do not depend on what lamp happens to be near.
            var baked = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Material mat = LitMaterial("Note_" + name, baked, Color.white, 0.08f);
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", baked);
            mat.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Five-pointed star, one point up. The edge from a tip to the next notch is a straight line.</summary>
        private static bool InStar(Vector2 p, float r)
        {
            float a = Mathf.Atan2(p.x, -p.y);
            float half = Mathf.PI / 5f;
            float local = Mathf.Abs(Mathf.Repeat(a + half, half * 2f) - half);
            float inner = r * 0.382f;
            float edge = r * inner * Mathf.Sin(half) / (r * Mathf.Sin(local) + inner * Mathf.Sin(half - local));
            return p.magnitude < edge;
        }

        private static float Advance(Font font, char ch, int size)
        {
            font.RequestCharactersInTexture(ch.ToString(), size, FontStyle.Normal);
            return font.GetCharacterInfo(ch, out CharacterInfo ci, size, FontStyle.Normal) ? ci.advance : size;
        }

        private static float Measure(Font font, string s, int size, float spacing)
        {
            float w = 0f;
            foreach (char ch in s) w += Advance(font, ch, size) + spacing;
            return w - spacing;
        }

        private static void Place(List<Glyph> glyphs, Font font, string s, int size, float x, float baseline, bool red, float spacing, Func<float> wobble)
        {
            foreach (char ch in s)
            {
                glyphs.Add(new Glyph { Font = font, Ch = ch, Size = size, X = x, Baseline = baseline + (wobble != null ? wobble() : 0f), Red = red });
                x += Advance(font, ch, size) + spacing;
            }
        }

        private const string NoLineStart = "，。、；：！？”’）》…—";

        private static List<string> Wrap(Font font, string para, int size, float width)
        {
            var lines = new List<string>();
            var cur = new System.Text.StringBuilder();
            float w = 0f;
            foreach (char ch in para)
            {
                float a = Advance(font, ch, size);
                // Closing punctuation may hang over the margin rather than start a line.
                if (w + a > width && cur.Length > 0 && NoLineStart.IndexOf(ch) < 0)
                {
                    lines.Add(cur.ToString());
                    cur.Clear();
                    w = 0f;
                }
                cur.Append(ch);
                w += a;
            }
            if (cur.Length > 0) lines.Add(cur.ToString());
            return lines;
        }

        // ------------------------------------------------------------------ materials

        public static Material LitMaterial(string name, Texture2D map, Color tint, float smoothness)
        {
            string path = $"{SliceKit.ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", map);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Unlit, textured, blended material for sprites in the world (flash, smoke, bullet hole).</summary>
        public static Material SpriteMaterial(string name, Texture2D map, Color tint, bool additive)
        {
            string path = $"{SliceKit.ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", map);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent + (additive ? 10 : 0);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ textures

        private static Texture2D SaveTexture(string name, int n, Func<float, float, Color> pixel)
        {
            Directory.CreateDirectory(FxDir);
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, pixel((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f));
            tex.Apply();
            string path = $"{FxDir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A hot core with a few uneven spikes: the gas that leaves the barrel with the bullet.</summary>
        public static Texture2D FlashTexture() => SaveTexture("MuzzleFlash", 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Atan2(y, x);
            float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 2.5f + 0.4f)), 6f) * 0.75f + Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 3.5f - 1.1f)), 10f) * 0.4f;
            float core = Mathf.Clamp01(1f - r / 0.34f);
            float star = Mathf.Clamp01(1f - r / (0.3f + spikes * 0.7f));
            float v = Mathf.Clamp01(core * core * 1.4f + star * star * 0.9f);
            return new Color(1f, Mathf.Lerp(0.62f, 0.95f, core), Mathf.Lerp(0.22f, 0.8f, core * core), v);
        });

        public static Texture2D PuffTexture() => SaveTexture("Puff", 64, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float lump = Mathf.PerlinNoise(x * 2.3f + 5f, y * 2.3f + 9f);
            float v = Mathf.Clamp01(1f - r / (0.75f + lump * 0.25f));
            return new Color(1f, 1f, 1f, v * v * (0.6f + lump * 0.4f));
        });

        /// <summary>A small dark pit with a ring of chipped plaster round it.</summary>
        public static Texture2D HoleTexture() => SaveTexture("BulletHole", 64, (x, y) =>
        {
            float a = Mathf.Atan2(y, x);
            float r = Mathf.Sqrt(x * x + y * y) * (1f + 0.18f * Mathf.Sin(a * 5f + 1f) + 0.1f * Mathf.Sin(a * 11f));
            float pit = Mathf.Clamp01((0.24f - r) / 0.06f);
            float chip = Mathf.Clamp01((0.62f - r) / 0.3f) * (1f - pit);
            Color c = Color.Lerp(new Color(0.78f, 0.76f, 0.7f), new Color(0.02f, 0.02f, 0.02f), pit);
            return new Color(c.r, c.g, c.b, Mathf.Clamp01(pit + chip * 0.55f));
        });

        // ------------------------------------------------------------------ particles

        /// <summary>A burst-only particle system: nothing is emitted until code asks for it.</summary>
        public static ParticleSystem Burst(string name, Transform parent, Material mat, float life, float speed, float size, float growth, float angle, Color tint, float gravity, bool worldSpace)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = tint;
            main.gravityModifier = gravity;
            main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.maxParticles = 64;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = 0.01f;
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.12f;
            limit.limit = speed * 0.25f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, growth)));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }
    }
}
