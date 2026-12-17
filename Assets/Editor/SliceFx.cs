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
    /// written onto the painted notepaper, so the sheet in the player's hand is the thing they read), and
    /// the small textures and particle systems behind a gunshot.
    /// </summary>
    public static class SliceFx
    {
        public const string NoteDir = SliceKit.ArtDir + "/Notes";
        private const float NoteRest = CheckoutDay6.NoteInteractable.RestTone;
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

        private const string PaperArt = "Assets/Art/UI/CodexPack/paper_note_blank.png";
        private const string SealArt = "Assets/Art/UI/seal_small.png";
        private const string FontDir = "Assets/ThirdParty/Fonts";

        private static Font NoteFont(string file, System.Text.StringBuilder report)
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + file);
            if (f == null)
            {
                report?.AppendLine("MISSING FONT " + file + " (run Tools/ThirdPartyAssets/fetch_third_party.py)");
                f = Font.CreateDynamicFontFromOSFont(new[] { "KaiTi", "SimSun" }, 48);
            }
            return f;
        }

        /// <summary>A PNG as it is on disk, top row first, whatever its import settings are.</summary>
        private static Color32[] ReadPng(string path, out int w, out int h)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            w = tex.width;
            h = tex.height;
            Color32[] up = tex.GetPixels32();
            var px = new Color32[up.Length];
            for (int y = 0; y < h; y++) Array.Copy(up, (h - 1 - y) * w, px, y * w, w);
            UnityEngine.Object.DestroyImmediate(tex);
            return px;
        }

        /// <summary>
        /// Writes a note on the house notepaper: the painted sheet (torn top edge, a fold,
        /// tea stains, printed rules) with the text laid on its rules — by hand in pen, or
        /// typed for an office memo, which also gets the office's seal. The sheet keeps its
        /// torn outline: the material cuts it out. Returns the written face; the blank back
        /// comes out in <paramref name="back"/>.
        /// </summary>
        public static Material BakeNote(string name, NoteStyle style, string title, string body, System.Text.StringBuilder report, out Material back)
        {
            // The sheet inside the painted file, and where its rules are printed.
            const int CropX = 16, CropY = 16, W = 1061, H = 1432, Rules = 22;
            const float Rule0 = 218f, Pitch = 53.7f;
            Directory.CreateDirectory(NoteDir);

            bool hand = style == NoteStyle.Handwritten;
            Font font = NoteFont(hand ? "LongCang-Regular.ttf" : "SourceHanSerifCN-Regular.otf", report);
            Font heading = NoteFont("SourceHanSerifCN-Regular.otf", report);

            // An office memo is the same pad turned over left to right, so the two sheets
            // do not share one torn edge.
            Color32[] art = ReadPng(PaperArt, out int aw, out int ah);
            var paper = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    paper[y * W + x] = art[Mathf.Min(ah - 1, CropY + y) * aw + Mathf.Min(aw - 1, CropX + (hand ? x : W - 1 - x))];

            var glyphs = new List<Glyph>();
            Vector2 seal = new Vector2(W - 290f, H - 280f);
            var rng = new System.Random(name.GetHashCode());
            float Jitter(float amount) => (float)(rng.NextDouble() * 2.0 - 1.0) * amount;

            float left = hand ? 64f : 80f, right = W - (hand ? 60f : 80f);
            int size = hand ? 52 : 38;

            // Shrink the text until it fits on the rules.
            for (; size >= 30; size -= 2)
            {
                glyphs.Clear();
                // The pad's printed head, above its red rule.
                if (hand)
                {
                    Place(glyphs, heading, "静养楼　员工便笺", 32, left + 6f, 98f, true, 9f, null);
                }
                else
                {
                    // "Heading　stamp", as the titles are written.
                    string[] head = title.Split('　');
                    Place(glyphs, heading, head[0], 46, left + 2f, 100f, true, 24f, null);
                    string tag = head.Length > 1 ? head[1] : "";
                    Place(glyphs, heading, tag, 26, right - Measure(heading, tag, 26, 6f), 98f, true, 6f, null);
                }

                int n = 0;
                float Line() => Rule0 + Pitch * n - (hand ? 7f : 10f);
                foreach (string para in body.Split('\n'))
                {
                    if (para.Length == 0) { n++; continue; }
                    // The signature and the office name sit on the right, on one line.
                    if (para.StartsWith("——") || para.StartsWith("　　　　"))
                    {
                        string sig = para.Trim('　', ' ');
                        float sx = right - Measure(font, sig, size, 0f) - (hand ? 8f : 70f);
                        Place(glyphs, font, sig, size, sx, Line(), false, 0f, hand ? (Func<float>)(() => Jitter(2f)) : null);
                        seal = new Vector2(sx + Measure(font, sig, size, 0f) * 0.5f, Line() - size * 0.4f);
                        n++;
                        continue;
                    }
                    foreach (string line in Wrap(font, para, size, right - left))
                    {
                        Place(glyphs, font, line, size, left + (hand ? Jitter(6f) : 0f), Line(), false, 0f, hand ? (Func<float>)(() => Jitter(2f)) : null);
                        n++;
                    }
                }
                if (n <= Rules) break;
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
            var fonts = new HashSet<Font> { font, heading };

            // Coverage masks: red channel = dark ink, green channel = red ink.
            Color32[] Raster(Func<Glyph, bool> wantGlyph)
            {
                var rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var previous = RenderTexture.active;
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.black);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, W, H, 0f);
                foreach (Font f in fonts)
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

            Color ink = hand ? new Color(0.07f, 0.075f, 0.18f) : new Color(0.06f, 0.055f, 0.05f);
            Color red = new Color(0.56f, 0.09f, 0.07f);
            // Lamplight is warm and the sheet is pale: a little off the top keeps it from burning out.
            const float tone = 0.9f;

            // The office's seal, struck a little crooked over its name.
            int sealW = 0, sealH = 0;
            Color32[] sealArt = hand ? null : ReadPng(SealArt, out sealW, out sealH);
            const float sealScale = 1.5f;
            float sealCos = Mathf.Cos(-7f * Mathf.Deg2Rad), sealSin = Mathf.Sin(-7f * Mathf.Deg2Rad);

            var facePx = new Color32[W * H];
            var backPx = new Color32[W * H];
            for (int py = 0; py < H; py++)          // py counts from the top of the page
            {
                int srcRow = textureRowZeroIsTop ? py : H - 1 - py;
                int dstRow = H - 1 - py;            // textures are stored bottom row first
                for (int px = 0; px < W; px++)
                {
                    Color32 p = paper[py * W + px];
                    // Outside the torn edge the file may hold anything; give it the sheet's
                    // own colour so nothing odd bleeds in along the cut.
                    Color sheet = p.a > 24 ? new Color(p.r / 255f, p.g / 255f, p.b / 255f) * tone : new Color(0.8f, 0.71f, 0.58f);
                    sheet.a = p.a / 255f;
                    backPx[dstRow * W + px] = sheet;

                    Color32 c = m[srcRow * W + px];
                    float dark = c.r / 255f, redInk = c.g / 255f;
                    Color col = sheet;
                    // Ink sinks in unevenly, and a pen presses harder in some words than others.
                    float bite = 0.84f + 0.16f * Mathf.PerlinNoise(px * 0.21f, py * 0.21f);
                    if (hand) bite *= 0.82f + 0.18f * Mathf.PerlinNoise(px * 0.011f + 4f, py * 0.03f + 9f);
                    col = Color.Lerp(col, ink, Mathf.Clamp01(dark * 1.9f) * bite);
                    col = Color.Lerp(col, red, Mathf.Clamp01(redInk) * 0.8f * bite);

                    if (sealArt != null)
                    {
                        float dx = (px - seal.x) / sealScale, dy = (py - seal.y) / sealScale;
                        float u = dx * sealCos - dy * sealSin + sealW * 0.5f, v = dx * sealSin + dy * sealCos + sealH * 0.5f;
                        if (u >= 0f && v >= 0f && u < sealW - 1 && v < sealH - 1)
                        {
                            int ux = (int)u, vy = (int)v;
                            float fu = u - ux, fv = v - vy;
                            Color s00 = sealArt[vy * sealW + ux], s10 = sealArt[vy * sealW + ux + 1], s01 = sealArt[(vy + 1) * sealW + ux], s11 = sealArt[(vy + 1) * sealW + ux + 1];
                            float a = Mathf.Lerp(Mathf.Lerp(s00.a, s10.a, fu), Mathf.Lerp(s01.a, s11.a, fu), fv);
                            float press = 0.62f + 0.38f * Mathf.PerlinNoise(px * 0.05f + 11f, py * 0.05f + 5f);
                            col = Color.Lerp(col, red, a * 0.82f * press);
                        }
                    }
                    col.a = sheet.a;
                    facePx[dstRow * W + px] = col;
                }
            }

            Texture2D Save(string file, Color32[] px)
            {
                var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply();
                string path = $"{NoteDir}/{file}.png";
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.alphaIsTransparency = true;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.5f;
                imp.anisoLevel = 8;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            Material Cutout(string matName, Texture2D map)
            {
                Material mat = LitMaterial(matName, map, Color.white, 0.08f);
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
                EditorUtility.SetDirty(mat);
                return mat;
            }

            back = Cutout("Note_" + name + "_back", Save(name + "_back", backPx));

            // The page can light itself: PlayerActions turns this up while it is held to be
            // read, so the words do not depend on what lamp happens to be near.
            var baked = Save(name, facePx);
            Material face = Cutout("Note_" + name, baked);
            // Lying under a desk lamp a white sheet burns out to a blank; old paper is not white.
            face.SetColor("_BaseColor", new Color(NoteRest, NoteRest, NoteRest, 1f));
            face.EnableKeyword("_EMISSION");
            face.SetTexture("_EmissionMap", baked);
            face.SetColor("_EmissionColor", new Color(0.002f, 0.002f, 0.002f));
            // The flag is what makes URP keep _EMISSION on the saved material. Without it the
            // keyword is only switched on at run time, the build has no "cut-out and glowing"
            // variant to give, and the torn edge comes back as a straight one.
            face.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(face);
            return face;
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
        /// <summary>
        /// A sprite from Kenney's Particle Pack (CC0), under Assets/Art/FX/Kenney. They are
        /// white on black with no alpha of their own: the brightness is read as the alpha, so
        /// the same sprite serves a flame that is added and smoke that is blended.
        /// </summary>
        public static Texture2D KenneyTexture(string name)
        {
            string path = $"Assets/Art/FX/Kenney/{name}.png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            if (ti.alphaSource != TextureImporterAlphaSource.FromGrayScale || !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaSource = TextureImporterAlphaSource.FromGrayScale;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// One spent pistol case at a time: a brass cylinder thrown out of the port, spinning,
        /// that falls, bounces off whatever <paramref name="world"/> names and lies there a while.
        /// </summary>
        public static ParticleSystem Casing(string name, Transform port, LayerMask world)
        {
            string path = $"{SliceKit.ArtDir}/Materials/{name}.mat";
            var brass = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (brass == null)
            {
                brass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(brass, path);
            }
            brass.SetColor("_BaseColor", new Color(0.83f, 0.62f, 0.27f));
            brass.SetFloat("_Metallic", 0.9f);
            brass.SetFloat("_Smoothness", 0.62f);
            brass.enableInstancing = true;
            EditorUtility.SetDirty(brass);

            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(port, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = 7f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.7f, 2.5f);
            // Unity's cylinder is 1 across and 2 tall: a 9 x 19 mm case.
            main.startSize3D = true;
            main.startSizeX = 0.009f;
            main.startSizeY = 0.0095f;
            main.startSizeZ = 0.009f;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 12;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.002f;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(6f, 14f);
            spin.y = new ParticleSystem.MinMaxCurve(-3f, 3f);
            spin.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
            var hit = ps.collision;
            hit.enabled = true;
            hit.type = ParticleSystemCollisionType.World;
            hit.mode = ParticleSystemCollisionMode.Collision3D;
            hit.collidesWith = world;
            hit.bounce = 0.32f;
            hit.dampen = 0.45f;
            hit.lifetimeLoss = 0f;
            hit.radiusScale = 1f;
            hit.quality = ParticleSystemCollisionQuality.High;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Mesh;
            rend.mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            rend.sharedMaterial = brass;
            rend.alignment = ParticleSystemRenderSpace.World;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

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
