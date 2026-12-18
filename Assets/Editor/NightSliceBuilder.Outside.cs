using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Out of doors: the house as it is seen from the drive, and the drive as far as the gate.
    ///
    /// The road comes in at the top of the slope, so the front of the house is the hall and one
    /// storey over it; nobody goes up there, and it is only a shell with dark behind its windows.
    /// Plan (metres, +Z north, the drive at +2.6):
    ///   the front wall           z 10.3, five bays, the door in the middle under a porch
    ///   steps                    four risers down to the drive
    ///   forecourt                x -13 .. 13, z 10.3 .. 31, gravel, a round bed with the flagpole
    ///   gate                     z 31, two piers, one leaf left open
    ///   road                     north of the gate, down into the trees
    /// Everything of stone, render and iron is from the porch, facade and yard sets; trees, lamps
    /// and the rest are scanned ones.
    /// </summary>
    public static partial class NightSliceBuilder
    {
        private const float Face = 10.2f + T * 0.5f, Yard = Above - 0.6f, GateZ = 31f, YardX = 13f;
        private const float Upper = Above + HallH, UpperH = 3.5f, Eaves = Upper + UpperH, Proud = 0.12f;
        private static Transform _out;
        private static Finish _fOut;
        private static Material _render, _rough, _roofTiles;

        /// <summary>A blind over a window of the front, and where it is: 0 the hall's row, 1 the row above.</summary>
        private static readonly List<(Transform blind, int row, int bay)> Blinds = new List<(Transform, int, int)>();
        private const float BlindDrop = 1.37f;

        private static void OutsideMaterials()
        {
            _render = SliceKit.Textured("Out_Render", "grey_plaster_03", 2.6f, new Color(0.60f, 0.585f, 0.54f), 0.06f, 0.9f);
            _rough = SliceKit.Textured("Out_GardenWall", "worn_mossy_plasterwall", 3.0f, new Color(0.56f, 0.56f, 0.52f), 0.05f, 1.2f);
            _fOut = new Finish { Wall = SliceKit.Textured("Out_Wall", "worn_plaster_wall", 3.4f, new Color(0.78f, 0.75f, 0.68f), 0.05f, 1.1f) };
        }

        private static void BuildOutside()
        {
            Blinds.Clear();
            _out = new GameObject("Outside").transform;
            _out.SetParent(_geo, false);
            BuildUpperStorey();
            DressFront();
            BuildPorch();
            BuildForecourt();
            BuildRoad();
            PlantTrees();
            LightOutside();
        }

        // ------------------------------------------------------------------ the house

        /// <summary>The storey nobody goes up to, and the roof on it.</summary>
        private static void BuildUpperStorey()
        {
            int first = _geo.childCount;
            _level = Upper;
            _h = UpperH;
            Finish F = _fOut, N = _fNone;
            Wall(-7.2f, 10.2f, 7.2f, 10.2f, F, N, true, true, WindowAt(1.8f), WindowAt(4.2f), WindowAt(7.2f), WindowAt(10.2f), WindowAt(12.6f));
            Wall(-7.2f, -10.2f, -7.2f, 10.2f, F, N, true, false, WindowAt(9.0f), WindowAt(12.0f), WindowAt(15.6f), WindowAt(18.4f));
            Wall(7.2f, -10.2f, 7.2f, 10.2f, N, F, true, false, WindowAt(10.8f), WindowAt(15.6f), WindowAt(18.4f));
            Wall(-7.2f, -10.2f, 7.2f, -10.2f, N, F, false, false);
            _level = 0f;
            _h = H;
            var shell = Child(_out, "UpperStorey", Vector3.zero);
            while (_geo.childCount > first)
            {
                var w = _geo.GetChild(first);
                foreach (var c in w.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var b in w.GetComponentsInChildren<SoundBlocker>()) Object.DestroyImmediate(b);
                w.SetParent(shell, true);
            }
            // Nothing behind the glass but curtains and the dark.
            Plain("Dark", -7.05f, 7.05f, -10.05f, 9.82f, Upper + 0.26f, Eaves, _cap, false, shell);
            float[] gaps = { 0.1f, 0.74f, 0.1f, 0.34f, 0.1f };
            for (int i = 0; i < 5; i++)
            {
                var drapes = Curtains(new[] { -5.4f, -3f, 0f, 3f, 5.4f }[i], 10.2f - 0.12f, 180f, gaps[i]);
                drapes.transform.SetParent(shell, true);
                drapes.transform.position += Vector3.up * Upper;
                NoShadow(drapes);
            }

            // In the last hour somebody is still up there with the lamps on, behind three of the five.
            var lit = Child(shell, "LitRooms", Vector3.zero);
            var glow = SliceKit.Emissive("Out_WindowGlow", new Color(0.5f, 0.38f, 0.22f), new Color(1.5f, 0.86f, 0.36f));
            foreach (float x in new[] { -5.4f, 0f, 3f })
                NoShadow(SliceKit.Piece("Glow", lit, new Vector3(x, Upper + SillH + WinH * 0.5f, 9.9f), new Vector3(WinW + 0.5f, WinH + 0.4f, 0.02f), glow));
            When(lit.gameObject, false, false, false, "", false, true);

            // The roof: hipped, the ridge running back from the road.
            const float over = 0.62f, pitch = 30f;
            float x1 = 7.3f + over, z1 = 10.3f + over;
            var tiles = _roofTiles = SliceKit.Textured("Out_RoofTiles", "grey_roof_tiles_02", 2.2f, new Color(0.40f, 0.41f, 0.44f), 0.22f, 1.2f);
            var roof = new GameObject("Roof");
            roof.transform.SetParent(shell, false);
            roof.AddComponent<MeshFilter>().sharedMesh = SliceKit.Register(HipRoof(-x1, x1, -z1, z1, Eaves + 0.09f, pitch));
            roof.AddComponent<MeshRenderer>().sharedMaterial = tiles;
            Plain("Soffit", -x1, x1, -z1, z1, Eaves, Eaves + 0.09f, _render, false, shell);
            Plain("Fascia", -x1 - 0.02f, x1 + 0.02f, z1 - 0.03f, z1 + 0.035f, Eaves - 0.03f, Eaves + 0.14f, _darkMetal, false, shell);
            foreach (float s in new[] { -1f, 1f })
                Plain("Fascia", s * x1 - 0.035f, s * x1 + 0.035f, -z1, z1, Eaves - 0.03f, Eaves + 0.14f, _darkMetal, false, shell);
            float rise = x1 * Mathf.Tan(pitch * Mathf.Deg2Rad), ridge = Eaves + 0.09f + rise;
            Plain("Ridge", -0.11f, 0.11f, -z1 + x1, z1 - x1, ridge - 0.05f, ridge + 0.07f, _darkMetal, false, shell);
            var brick = SliceKit.Textured("Out_Brick", "red_brick_03", 1.6f, new Color(0.46f, 0.40f, 0.38f), 0.08f, 1.2f);
            foreach (float s in new[] { -1f, 1f })
            {
                float cx = s * 4.3f, cz = s * 1.2f, foot = Eaves + (x1 - 4.9f) * Mathf.Tan(pitch * Mathf.Deg2Rad);
                Plain("Chimney", cx - 0.55f, cx + 0.55f, cz - 0.36f, cz + 0.36f, foot, ridge + 0.85f, brick, false, shell);
                Plain("ChimneyCap", cx - 0.63f, cx + 0.63f, cz - 0.44f, cz + 0.44f, ridge + 0.85f, ridge + 0.97f, _render, false, shell);
                foreach (float p in new[] { -0.27f, 0.27f })
                    Round("Pot", shell, new Vector3(cx + p, ridge + 1.17f, cz), 0.25f, 0.4f, brick);
            }
        }

        /// <summary>A hipped roof over a rectangle, the ridge along Z. Its texture runs in metres, up the slope.</summary>
        private static Mesh HipRoof(float x0, float x1, float z0, float z1, float y, float pitch)
        {
            float a = (x1 - x0) * 0.5f, top = y + a * Mathf.Tan(pitch * Mathf.Deg2Rad), xc = (x0 + x1) * 0.5f;
            Vector3 A = new Vector3(x0, y, z0), B = new Vector3(x1, y, z0), C = new Vector3(x1, y, z1), D = new Vector3(x0, y, z1);
            Vector3 R0 = new Vector3(xc, top, z0 + a), R1 = new Vector3(xc, top, z1 - a);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            void Slope(params Vector3[] p)
            {
                // p[0] -> p[1] is the eave, the rest are up the slope, in order round the face.
                Vector3 along = (p[1] - p[0]).normalized;
                Vector3 normal = Vector3.Cross(p[1] - p[0], p[p.Length - 1] - p[0]).normalized;
                bool flip = normal.y < 0f;
                if (flip) normal = -normal;
                Vector3 up = Vector3.Cross(normal, along).normalized;
                if (up.y < 0f) up = -up;
                int at = v.Count;
                foreach (var q in p)
                {
                    v.Add(q);
                    n.Add(normal);
                    uv.Add(new Vector2(Vector3.Dot(q - p[0], along), Vector3.Dot(q - p[0], up)));
                }
                for (int i = 1; i < p.Length - 1; i++)
                {
                    tri.Add(at);
                    tri.Add(flip ? at + i : at + i + 1);
                    tri.Add(flip ? at + i + 1 : at + i);
                }
            }
            Slope(D, C, R1);
            Slope(B, A, R0);
            Slope(A, D, R1, R0);
            Slope(C, B, R0, R1);
            var m = new Mesh { name = "HipRoof" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A moulding of the facade set laid from a to b along its foot, by whole lengths squeezed to fit.</summary>
        private static void Moulding(string mesh, Vector3 a, Vector3 b, Vector3 outward, Transform parent, float module = 1.2f, string set = "facade")
        {
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / module));
            var rot = Quaternion.LookRotation(outward);
            for (int i = 0; i < n; i++)
                Made(set, mesh, parent, Vector3.Lerp(a, b, (i + 0.5f) / n), rot).transform.localScale = new Vector3(len / (n * module), 1f, 1f);
        }

        /// <summary>What the front and the two sides are dressed with: plinth, band, cornice, surrounds, blinds, corners, pipes.</summary>
        private static void DressFront()
        {
            var d = Child(_out, "Dressing", Vector3.zero);
            float fx = 7.3f, fz = Face, bx = fx + Proud, bz = fz + Proud;
            Vector3 north = Vector3.forward, west = Vector3.left, east = Vector3.right;

            // The floors come out a hand past the walls: the band and the plinth are built out over them.
            Plain("BandCore", -bx, bx, fz - 0.01f, bz, Upper - 0.012f, Upper + 0.262f, _render, false, d);
            foreach (float s in new[] { -1f, 1f })
                Plain("BandCore", s > 0f ? fx - 0.01f : -bx, s > 0f ? bx : -fx + 0.01f, -10.42f, bz, Upper - 0.012f, Upper + 0.262f, _render, false, d);
            Moulding("BandRun", new Vector3(-bx, Upper, bz), new Vector3(bx, Upper, bz), north, d);
            Moulding("BandRun", new Vector3(-bx, Upper, -10.42f), new Vector3(-bx, Upper, bz), west, d);
            Moulding("BandRun", new Vector3(bx, Upper, -10.42f), new Vector3(bx, Upper, bz), east, d);
            float cy = Eaves - 0.5f;
            Moulding("CorniceRun", new Vector3(-fx, cy, fz), new Vector3(fx, cy, fz), north, d);
            Moulding("CorniceRun", new Vector3(-fx, cy, -10.3f), new Vector3(-fx, cy, fz), west, d);
            Moulding("CorniceRun", new Vector3(fx, cy, -10.3f), new Vector3(fx, cy, fz), east, d);
            foreach (float s in new[] { -1f, 1f })
            {
                Made("facade", "BandCorner", d, new Vector3(s * bx, Upper, bz));
                Made("facade", "CorniceCorner", d, new Vector3(s * fx, cy, fz));
                // The plinth stops against the steps.
                float x0 = s > 0f ? 2.52f : -bx, x1 = s > 0f ? bx : -2.52f;
                Plain("PlinthCore", x0, x1, fz - 0.01f, bz, Yard - 0.1f, Yard + 0.752f, _stairStone, false, d);
                Moulding("PlinthRun", new Vector3(x0, Yard, bz), new Vector3(x1, Yard, bz), north, d);
                Made("facade", "PlinthCorner", d, new Vector3(s * bx, Yard, bz));
                Made("facade", "Downpipe", d, new Vector3(s * 6.5f, Above - 0.42f, fz));
            }

            // Corners: long and short stones turn about, a finger proud of the wall.
            var quoin = SliceKit.Textured("Out_Quoin", "grey_plaster_03", 1.4f, new Color(0.66f, 0.64f, 0.58f), 0.07f, 1.1f);
            foreach (float s in new[] { -1f, 1f })
                foreach (var (y0, y1) in new[] { (Yard + 0.752f, Upper - 0.012f), (Upper + 0.262f, cy) })
                {
                    int n = Mathf.RoundToInt((y1 - y0) / 0.4f);
                    float h = (y1 - y0) / n;
                    for (int i = 0; i < n; i++)
                    {
                        float y = y0 + (i + 0.5f) * h, a = i % 2 == 0 ? 0.62f : 0.34f, b = i % 2 == 0 ? 0.34f : 0.62f;
                        var q = Child(d, "Quoin", new Vector3(s * fx, y, fz));
                        SliceKit.Piece("N", q, new Vector3(s * (0.032f - a) * 0.5f, 0f, 0.016f), new Vector3(a + 0.032f, h - 0.03f, 0.032f), quoin);
                        SliceKit.Piece("S", q, new Vector3(s * 0.016f, 0f, (0.032f - b) * 0.5f), new Vector3(0.032f, h - 0.03f, b + 0.032f), quoin);
                    }
                }

            // Windows: (where along the wall, which storey, which way it faces, its place in the row).
            void Window(Vector3 sill, float yaw, int row, int bay)
            {
                var rot = Quaternion.Euler(0f, yaw, 0f);
                Made("facade", "WindowSurround", d, sill, rot);
                var blind = Child(d, "Blind", sill + new Vector3(0f, WinH + 0.01f + BlindDrop, 0f) - rot * Vector3.forward * 0.022f);
                blind.localRotation = rot;
                Made("facade", "WindowBlind", blind, Vector3.zero);
                if (bay >= 0) Blinds.Add((blind, row, bay));
            }
            float[] bays = { -5.4f, -3f, 0f, 3f, 5.4f };
            for (int i = 0; i < bays.Length; i++)
            {
                if (i != 2) Window(new Vector3(bays[i], Above + SillH, fz), 0f, 0, i);
                Window(new Vector3(bays[i], Upper + SillH, fz), 0f, 1, i);
            }
            foreach (float z in new[] { -1.2f, 1.8f, 5.4f, 8.2f })
            {
                Window(new Vector3(-fx, Above + SillH, z), -90f, 0, -1);
                Window(new Vector3(-fx, Upper + SillH, z), -90f, 1, -1);
            }
            Window(new Vector3(fx, Above + SillH, 0.6f), 90f, 0, -1);
            foreach (float z in new[] { 0.6f, 5.4f, 8.2f }) Window(new Vector3(fx, Upper + SillH, z), 90f, 1, -1);
        }

        private static void BuildPorch()
        {
            var porch = Child(_out, "Porch", new Vector3(0f, Above, Face));
            Made("porch", "PorchSteps", porch, Vector3.zero);
            Made("porch", "DoorSurround", porch, Vector3.zero);
            Made("porch", "PorchCanopy", porch, new Vector3(0f, 2.9f, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                Made("porch", "PorchPier", porch, new Vector3(s * 1.92f, 0f, 1.71f)).AddComponent<BoxCollider>();
                Made("porch", "PorchPilaster", porch, new Vector3(s * 1.92f, 0f, 0f));
                // The cheek of the steps, and the stone it ends in.
                var cheek = Child(porch, "Cheek", new Vector3(s * 2.37f, -0.08f, 1.9f));
                cheek.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.36f, 1.05f, 3.8f);
            }
            float drop = Above - Yard;
            var landing = Child(porch, "Landing", new Vector3(0f, -drop * 0.5f - 0.05f, 1.0f));
            landing.gameObject.AddComponent<BoxCollider>().size = new Vector3(4.4f, drop + 0.1f, 2.0f);
            // Feet go down a ramp through the nosings.
            Vector3 a = new Vector3(0f, 0f, 2.0f), b = new Vector3(0f, -drop, 2.0f + 0.34f * 4f);
            var slope = Quaternion.LookRotation(b - a);
            var ramp = Child(porch, "Ramp", (a + b) * 0.5f + slope * Vector3.down * 0.13f);
            ramp.localRotation = slope;
            ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(4.4f, 0.2f, Vector3.Distance(a, b) + 0.05f);

            // A lantern on a bracket either side of it.
            foreach (float s in new[] { -1f, 1f }) Lantern(porch, new Vector3(s * 4.2f, Above + 1.05f, Face), true);
        }

        // ------------------------------------------------------------------ the forecourt

        /// <summary>The low wall with its railings from a to b, a post at either end and between lengths.</summary>
        private static void Railings(Vector3 a, Vector3 b, Vector3 outward, Transform parent, bool postA = true, bool postB = true)
        {
            const float module = 2.4f;
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / module));
            Moulding("WallRun", a, b, outward, parent, module, "yard");
            for (int i = 0; i <= n; i++)
            {
                if ((i == 0 && !postA) || (i == n && !postB)) continue;
                Made("yard", "WallPost", parent, Vector3.Lerp(a, b, i / (float)n));
            }
            var c = Child(parent, "RailingsCollider", (a + b) * 0.5f + Vector3.up * 1.15f);
            c.localRotation = Quaternion.LookRotation(outward);
            c.gameObject.AddComponent<BoxCollider>().size = new Vector3(len + 0.5f, 2.3f, 0.5f);
        }

        private static void BuildForecourt()
        {
            var y = Child(_out, "Forecourt", Vector3.zero);
            var gravel = SliceKit.Textured("Ground_Gravel", "gravel_floor_02", 2.6f, new Color(0.60f, 0.585f, 0.55f), 0.07f, 1.3f);
            var cobble = SliceKit.Textured("Ground_Cobble", "cobblestone_floor_08", 2.2f, new Color(0.55f, 0.55f, 0.53f), 0.16f, 1.2f);
            var wood = SliceKit.Textured("Ground_Forest", "forrest_ground_01", 3.4f, new Color(0.50f, 0.50f, 0.45f), 0.05f, 1.2f);
            var mud = SliceKit.Textured("Ground_Mud", "brown_mud_leaves_01", 2.8f, new Color(0.52f, 0.5f, 0.45f), 0.08f, 1.2f);

            Plain("Ground_Wood", -60f, 60f, Face, 96f, Yard - 0.5f, Yard - 0.03f, wood, true, y);
            Plain("Ground_Drive", -YardX, YardX, Face, GateZ, Yard - 0.2f, Yard, gravel, true, y);
            // Under the walls the gravel gives out into leaf mould; before the steps it is set stone.
            foreach (float s in new[] { -1f, 1f })
                Plain("Ground_Border", s > 0f ? YardX - 1.7f : -YardX, s > 0f ? YardX : -YardX + 1.7f, Face, GateZ, Yard - 0.1f, Yard + 0.006f, mud, false, y);
            Plain("Ground_Apron", -3.9f, 3.9f, Face + 3.0f, Face + 6.4f, Yard - 0.1f, Yard + 0.01f, cobble, false, y);
            Plain("Ground_Kerb", -4.02f, 4.02f, Face + 6.4f, Face + 6.56f, Yard - 0.1f, Yard + 0.03f, _stairStone, false, y);

            // The garden walls that run out from the corners of the house, and shut the slope off from the drive.
            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s > 0f ? 7.42f : -YardX - 0.25f, x1 = s > 0f ? YardX + 0.25f : -7.42f;
                Plain("GardenWall", x0, x1, Face - 0.28f, Face + 0.06f, Yard - 0.3f, Yard + 2.7f, _rough, true, y);
                Moulding("CopingRun", new Vector3(x0, Yard + 2.7f, Face - 0.11f), new Vector3(x1, Yard + 2.7f, Face - 0.11f), Vector3.forward, y);
                Plain("GardenWallFoot", x0, x1, Face + 0.06f, Face + 0.13f, Yard - 0.1f, Yard + 0.42f, _stairStone, false, y);
            }

            // Railings down both sides and across the front, as far as the gate's piers.
            const float pier = 1.92f;
            foreach (float s in new[] { -1f, 1f })
            {
                Railings(new Vector3(s * YardX, Yard, Face + 0.35f), new Vector3(s * YardX, Yard, GateZ), s * Vector3.right, y, false, true);
                Railings(new Vector3(s * YardX, Yard, GateZ), new Vector3(s * (pier + 0.42f), Yard, GateZ), Vector3.forward, y, false, false);
                Made("yard", "GatePier", y, new Vector3(s * pier, Yard, GateZ)).AddComponent<BoxCollider>();
            }
            // The board with the name on, on the pier one passes on the right coming in.
            Made("yard", "SignBoard", y, new Vector3(-pier, Yard + 1.72f, GateZ + 0.377f));

            // The gate itself: one leaf stands open into the drive, the other was never unbolted.
            var gate = SliceKit.Prop("large_iron_gate", y, new Vector3(0f, Yard, GateZ), 0f, 1f, false);
            gate.name = "Gate";
            // Its leaves are to be hung on hinges of their own, which a linked copy of the model would not allow.
            foreach (Transform part in gate.transform)
                if (PrefabUtility.IsPartOfPrefabInstance(part)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(part.gameObject), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var r in gate.GetComponentsInChildren<Renderer>())
            {
                bool left = r.name.Contains("left_door"), right = r.name.Contains("right_door");
                if (!left && !right) continue;
                Bounds b = r.bounds;
                float side = Mathf.Sign(b.center.x);
                var hinge = Child(gate.transform, "Hinge", Vector3.zero);
                hinge.position = new Vector3(b.center.x + side * b.extents.x, Yard, GateZ);
                r.transform.SetParent(hinge, true);
                var bar = Child(hinge, "Leaf", Vector3.zero);
                bar.position = new Vector3(b.center.x, b.center.y, GateZ);
                bar.gameObject.AddComponent<BoxCollider>().size = new Vector3(b.size.x, b.size.y, 0.08f);
                hinge.localRotation = Quaternion.Euler(0f, side < 0f ? 82f : -7f, 0f);
            }

            // The round bed in the middle, with the pole in it.
            Vector3 bed = new Vector3(0f, Yard, 21.6f);
            Made("yard", "Planter", y, bed).AddComponent<MeshCollider>();
            Made("yard", "Flagpole", y, bed + Vector3.up * 0.30f).AddComponent<BoxCollider>();
            var rng = new System.Random(84);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            for (int i = 0; i < 9; i++)
            {
                float ang = i * 40f + R(-12f, 12f), r = R(0.85f, 1.65f);
                Vector3 at = bed + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * r + Vector3.up * 0.31f;
                if (i % 3 == 0) Plant("fern_02", y, at, R(0f, 360f), R(0.8f, 1.1f), "abcd"[rng.Next(4)].ToString());
                else Plant(i % 3 == 1 ? "shrub_03" : "shrub_04", y, at, R(0f, 360f), i % 3 == 1 ? R(2.2f, 3.0f) : R(2.6f, 3.6f), "abcd"[rng.Next(4)] + "_LOD0");
            }
            // And what has seeded itself along the foot of the walls.
            for (int i = 0; i < 26; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f, z = R(Face + 0.8f, GateZ - 0.6f);
                Vector3 at = new Vector3(s * (YardX - R(0.45f, 1.5f)), Yard, z);
                if (i % 5 == 4) Plant("shrub_04", y, at, R(0f, 360f), R(2.4f, 3.4f), "abcd"[rng.Next(4)] + "_LOD0");
                else Plant("fern_02", y, at, R(0f, 360f), R(0.7f, 1.2f), "abcd"[rng.Next(4)].ToString());
            }
            for (int i = 0; i < 8; i++)
                Plant("fern_02", y, new Vector3(R(3.2f, 12.4f) * (i % 2 == 0 ? -1f : 1f), Yard, Face + R(0.25f, 0.6f)), R(0f, 360f), R(0.6f, 0.95f), "abcd"[rng.Next(4)].ToString());

            // Things left standing about.
            SliceKit.Prop("painted_wooden_bench", y, new Vector3(-4.2f, Yard, Face + 0.52f), 180f, 1.15f);
            SliceKit.Prop("painted_wooden_bench", y, new Vector3(4.25f, Yard, Face + 0.52f), 184f, 1.15f);
            SliceKit.Prop("covered_car", y, new Vector3(8.9f, Yard, 17.4f), 14f, 1f);
            Part("rock_moss_set_01", "rock03", y, new Vector3(-11.4f, Yard - 0.25f, 28.6f), 40f, 0.55f, true);
            Part("rock_moss_set_01", "rock04", y, new Vector3(11.3f, Yard - 0.3f, 12.4f), 110f, 0.5f, true);
            SliceKit.Prop("tree_stump_01", y, new Vector3(-10.6f, Yard - 0.04f, 15.2f), 30f, 0.9f);
            foreach (var (x, z, sc, tree) in new[] { (-11.6f, 24.2f, 1.9f, "fir_sapling"), (11.2f, 26.9f, 1.7f, "pine_sapling_small"), (-11.9f, 12.6f, 1.5f, "pine_sapling_small") })
                NoShadow(Plant(tree, y, new Vector3(x, Yard - 0.03f, z), R(0f, 360f), sc, "_a"));

            // Two lamps on posts either side of the drive.
            foreach (float s in new[] { -1f, 1f }) LampPost(y, new Vector3(s * 5.6f, Yard, 18.4f), s > 0f ? 200f : 160f, s < 0f);
        }

        private static void BuildRoad()
        {
            var r = Child(_out, "Road", Vector3.zero);
            var road = SliceKit.Textured("Ground_Road", "road_damaged", 5.2f, new Color(0.50f, 0.50f, 0.50f), 0.12f, 1.2f);
            Plain("Road", -3.3f, 3.3f, GateZ + 0.5f, 80f, Yard - 0.2f, Yard + 0.012f, road, true, r);
            Plain("GateSill", -1.6f, 1.6f, GateZ - 0.2f, GateZ + 0.5f, Yard - 0.2f, Yard + 0.016f, _stairStone, true, r);
            // Nobody gets round the outside of the wall, or far down the road.
            foreach (float s in new[] { -1f, 1f })
            {
                var stop = Child(r, "Stop", new Vector3(s * 9f, Yard + 1.5f, GateZ + 2.2f));
                stop.gameObject.AddComponent<BoxCollider>().size = new Vector3(11f, 3f, 0.3f);
                var side = Child(r, "Stop", new Vector3(s * 3.6f, Yard + 1.5f, GateZ + 8f));
                side.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.3f, 3f, 12f);
            }
            Child(r, "Stop", new Vector3(0f, Yard + 1.5f, GateZ + 14f)).gameObject.AddComponent<BoxCollider>().size = new Vector3(8f, 3f, 0.3f);

            // On the valley side, concrete blocks, one of them knocked round; on the other the hill.
            for (int i = 0; i < 9; i++)
                Part("concrete_road_barrier", "LOD1", r, new Vector3(-4.0f - (i == 5 ? 0.35f : 0f), Yard - 0.02f, GateZ + 3.4f + i * 1.62f), 90f + (i == 5 ? 19f : (i * 37 % 7) - 3f), 1f, false);
            Part("mountainside", "LOD1", r, new Vector3(12.5f, Yard - 1.2f, GateZ + 13f), 250f, 1.6f, false);
            Part("mountainside", "LOD2", r, new Vector3(13.5f, Yard - 1.6f, GateZ + 33f), 205f, 1.9f, false);
            Part("rock_moss_set_01", "rock01", r, new Vector3(5.6f, Yard - 0.3f, GateZ + 5.4f), 70f, 0.6f, false);
            Part("rock_moss_set_01", "rock06", r, new Vector3(-6.4f, Yard - 0.4f, GateZ + 20f), 10f, 0.8f, false);
            Part("dead_tree_trunk_02", "LOD1", r, new Vector3(6.2f, Yard - 0.12f, GateZ + 9.5f), 62f, 1f, false);
            Pole(r, new Vector3(4.5f, Yard, GateZ + 2.6f), 8f);
            Pole(r, new Vector3(4.8f, Yard, GateZ + 24f), -5f);
            Pole(r, new Vector3(4.7f, Yard, GateZ + 45f), 3f);
        }

        /// <summary>One named part of a scanned set that comes as several, standing on the point given.</summary>
        private static GameObject Part(string id, string part, Transform parent, Vector3 floorPoint, float yaw, float scale, bool collider)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SliceKit.PropDir}/{id}/{id}_1k.fbx");
            var root = new GameObject($"Prop_{id}_{part}");
            root.transform.SetParent(parent, false);
            if (prefab == null)
            {
                Debug.LogError("[NightSlice] missing prop " + id);
                return root;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.position = Vector3.zero;
            model.transform.rotation = prefab.transform.rotation;
            model.transform.localScale = prefab.transform.localScale * scale;
            // The library's own switching between coarse and fine would hide the one part kept.
            foreach (var g in model.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.EndsWith(part)) Object.DestroyImmediate(r.gameObject);
                else r.enabled = true;
            }
            var kept = model.GetComponentsInChildren<Renderer>(true);
            if (kept.Length == 0)
            {
                Debug.LogError($"[NightSlice] MISSING part {id}/{part}");
                Object.DestroyImmediate(model);
                return root;
            }
            Bounds b = kept[0].bounds;
            foreach (var r in kept) b.Encapsulate(r.bounds);
            root.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            model.transform.SetParent(root.transform, true);
            if (collider)
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, b.size.y * 0.5f, 0f);
                box.size = b.size * 0.8f;
            }
            root.transform.SetPositionAndRotation(floorPoint, Quaternion.Euler(0f, yaw, 0f));
            return root;
        }

        /// <summary>One of the ready-made poles of the set, with all that is bolted to it.</summary>
        private static void Pole(Transform parent, Vector3 foot, float yaw)
        {
            const string id = "modular_electricity_poles", preset = "preset_01_";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SliceKit.PropDir}/{id}/{id}_1k.fbx");
            if (prefab == null)
            {
                Debug.LogError("[NightSlice] missing prop " + id);
                return;
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            model.transform.position = Vector3.zero;
            model.transform.rotation = prefab.transform.rotation;
            Vector3 stands = Vector3.zero;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.StartsWith(preset)) Object.DestroyImmediate(r.gameObject);
                else if (r.name == preset + "pole") stands = new Vector3(r.bounds.center.x, r.bounds.min.y, r.bounds.center.z);
            }
            var root = new GameObject("Pole");
            root.transform.position = stands;
            model.transform.SetParent(root.transform, true);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            NoShadow(root);
        }

        private static readonly List<Light> YardLamps = new List<Light>();
        private static GameObject _duskLight;

        /// <summary>Glass in a scanned lamp, and its bulb alight or dead.</summary>
        private static void Glaze(GameObject lamp, bool lit)
        {
            var bulb = lit ? SliceKit.Emissive("Out_LampBulb", new Color(1f, 0.8f, 0.5f), new Color(3.4f, 2.1f, 0.9f)) : SliceKit.Plain("Out_LampDead", new Color(0.32f, 0.3f, 0.26f), 0.4f);
            foreach (var r in lamp.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name.EndsWith("_bulb")) mats[i] = bulb;
                    else if (mats[i].name.EndsWith("_glass")) mats[i] = _clearGlass;
                }
                r.sharedMaterials = mats;
            }
        }

        private static void LampPost(Transform parent, Vector3 foot, float yaw, bool lit)
        {
            var post = SliceKit.Prop("street_lamp_01", parent, foot, yaw, 1f);
            var box = post.GetComponent<BoxCollider>();
            box.size = new Vector3(0.3f, box.size.y, 0.3f);
            Glaze(post, lit);
            if (!lit) return;
            float top = SliceKit.WorldBounds(post).max.y;
            YardLamps.Add(NewLight("YardLamp", post.transform, new Vector3(foot.x, top - 0.5f, foot.z), LightType.Point, new Color(1f, 0.66f, 0.36f), 7.5f, 7.8f, false));
        }

        /// <summary>A lantern on an iron bracket, its back on the wall at the point given.</summary>
        private static void Lantern(Transform parent, Vector3 onWall, bool lit)
        {
            var lamp = SliceKit.Prop("street_lamp_02", parent, onWall, 0f, 1f, false);
            Bounds b = SliceKit.WorldBounds(lamp);
            // Whichever way it was scanned, its long way out goes north from the wall.
            if (b.size.x > b.size.z + 0.05f)
            {
                lamp.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                b = SliceKit.WorldBounds(lamp);
            }
            lamp.transform.position += new Vector3(onWall.x - b.center.x, 0f, onWall.z - b.min.z);
            Glaze(lamp, lit);
            if (!lit) return;
            b = SliceKit.WorldBounds(lamp);
            // Its light goes out over the drive; none of it is let through the wall behind into the hall.
            Vector3 flame = new Vector3(b.center.x, b.max.y - 0.42f, b.max.z - 0.2f);
            var throwOut = NewLight("Lantern", lamp.transform, flame, LightType.Spot, new Color(1f, 0.7f, 0.4f), 30f, 10f, false);
            throwOut.transform.rotation = Quaternion.LookRotation(new Vector3(0f, -0.55f, 1f));
            throwOut.spotAngle = 150f;
            throwOut.innerSpotAngle = 90f;
            YardLamps.Add(throwOut);
            YardLamps.Add(NewLight("LanternGlow", lamp.transform, flame + Vector3.forward * 0.25f, LightType.Point, new Color(1f, 0.7f, 0.4f), 1.6f, 1.9f, false));
        }

        // ------------------------------------------------------------------ growing things

        private static readonly Dictionary<string, Material> Leaves = new Dictionary<string, Material>();

        /// <summary>
        /// A plant of the library. Those come with their leaves' outline as a picture of its own;
        /// here it is put into the colour's fourth channel and the leaves are cut by it.
        /// </summary>
        private static GameObject Plant(string id, Transform parent, Vector3 at, float yaw, float scale, string part)
        {
            var go = Part(id, part, parent, at, yaw, scale, false);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null) mats[i] = Leafy(id, mats[i]);
                r.sharedMaterials = mats;
            }
            return go;
        }

        private static Material Leafy(string id, Material from)
        {
            string name = from.name.Replace(" (Instance)", "");
            if (Leaves.TryGetValue(name, out var done)) return done;
            string dir = $"{SliceKit.PropDir}/{id}/textures";
            string alpha = $"{dir}/{name}_alpha_1k.png";
            string diff = File.Exists($"{dir}/{name}_diff_1k.png") ? $"{dir}/{name}_diff_1k.png" : $"{dir}/{name}_diff_1k.jpg";
            if (!File.Exists(diff)) return Leaves[name] = from;
            bool cut = File.Exists(alpha);
            Texture2D map = cut ? CutOut(name, diff, alpha) : AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
            var m = SliceFx.LitMaterial("Out_" + name, map, cut ? new Color(0.62f, 0.66f, 0.56f) : new Color(0.7f, 0.68f, 0.64f), 0.08f);
            string nor = $"{dir}/{name}_nor_gl_1k.png";
            if (File.Exists(nor))
            {
                m.SetTexture("_BumpMap", Surface(nor, true, true));
                m.EnableKeyword("_NORMALMAP");
            }
            if (cut)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.4f);
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.doubleSidedGI = true;
            }
            EditorUtility.SetDirty(m);
            return Leaves[name] = m;
        }

        private const string OutArt = "Assets/Art/Outside";

        private static Texture2D CutOut(string name, string diff, string alpha)
        {
            string path = $"{OutArt}/{name}_cut.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(OutArt);
                var c = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                var a = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                c.LoadImage(File.ReadAllBytes(diff));
                a.LoadImage(File.ReadAllBytes(alpha));
                var cp = c.GetPixels32();
                var ap = a.GetPixels32();
                if (cp.Length == ap.Length)
                    for (int i = 0; i < cp.Length; i++) cp[i].a = ap[i].r;
                else Debug.LogError($"[NightSlice] {name}: colour and outline differ in size");
                var o = new Texture2D(c.width, c.height, TextureFormat.RGBA32, false);
                o.SetPixels32(cp);
                File.WriteAllBytes(path, o.EncodeToPNG());
                Object.DestroyImmediate(c);
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(path);
            }
            return Cut(path);
        }

        /// <summary>A picture with holes in it, imported so that the holes stay sharp at a distance.</summary>
        private static Texture2D Cut(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null)
            {
                Debug.LogError("[NightSlice] missing picture " + path);
                return null;
            }
            if (!imp.alphaIsTransparency || !imp.mipMapsPreserveCoverage || imp.anisoLevel != 4)
            {
                imp.alphaIsTransparency = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.4f;
                imp.anisoLevel = 4;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Two upright sheets crossed, a metre wide and a metre high, standing on the origin.</summary>
        private static Mesh TreeCard()
        {
            var m = new Mesh { name = "TreeCard" };
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var n = new List<Vector3>();
            var tri = new List<int>();
            foreach (var across in new[] { Vector3.right, Vector3.forward })
            {
                int at = v.Count;
                v.Add(-across * 0.5f);
                v.Add(across * 0.5f);
                v.Add(across * 0.5f + Vector3.up);
                v.Add(-across * 0.5f + Vector3.up);
                uv.AddRange(new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
                // Lit as a mass from above, not as a board from one side.
                for (int i = 0; i < 4; i++) n.Add(new Vector3(0f, 0.9f, 0.44f).normalized);
                tri.AddRange(new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
            }
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        private static readonly List<Material> TreeKinds = new List<Material>();
        private static Mesh _treeCard;

        private static void TreeAt(Transform parent, Vector3 foot, float tall, System.Random rng)
        {
            if (TreeKinds.Count == 0) return;
            var t = new GameObject("Tree");
            t.transform.SetParent(parent, false);
            t.transform.position = foot;
            t.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
            float wide = tall * Mathf.Lerp(0.40f, 0.5f, (float)rng.NextDouble());
            t.transform.localScale = new Vector3(wide, tall, wide);
            t.AddComponent<MeshFilter>().sharedMesh = _treeCard;
            var r = t.AddComponent<MeshRenderer>();
            r.sharedMaterial = TreeKinds[rng.Next(TreeKinds.Count)];
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>The wood the house stands in: pictures of firs on crossed sheets, thick enough that nothing shows between them.</summary>
        private static void PlantTrees()
        {
            var wood = Child(_out, "Wood", Vector3.zero);
            var card = SliceKit.Register(TreeCard());
            var kinds = TreeKinds;
            kinds.Clear();
            _treeCard = card;
            foreach (string k in new[] { "tree_fir_a", "tree_fir_b", "tree_pine_a" })
            {
                var map = Cut($"{OutArt}/{k}.png");
                if (map == null) continue;
                var m = SliceFx.LitMaterial("Out_" + k, map, new Color(0.42f, 0.46f, 0.42f), 0.03f);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.42f);
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                EditorUtility.SetDirty(m);
                kinds.Add(m);
            }
            if (kinds.Count == 0) return;
            var rng = new System.Random(1984);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            void Tree(float x, float z, float foot, float tall) => TreeAt(wood, new Vector3(x, foot, z), tall, rng);
            void Belt(float x0, float x1, float z0, float z1, int count, float foot, float fall)
            {
                for (int i = 0; i < count; i++)
                {
                    float x = R(x0, x1), z = R(z0, z1);
                    // Away from the top of the slope the ground, and the trees' feet, are lower.
                    float low = foot - fall * Mathf.Clamp01((Face - z) / 14f);
                    Tree(x, z, low - R(0.2f, 0.9f), R(9f, 16.5f));
                }
            }
            // Either side of the forecourt, behind the railings; beyond the gate; and down the slope by the house.
            foreach (float s in new[] { -1f, 1f })
            {
                Belt(s * 15.2f, s * 27f, Face + 1f, GateZ + 4f, 22, Yard, 0f);
                Belt(s * 6.5f, s * 28f, GateZ + 5f, GateZ + 46f, 30, Yard, 0f);
                // The floor below runs out further to the east than the hall does.
                Belt(s > 0f ? 19.5f : -14.6f, s * 32f, -16f, Face - 1.5f, 24, Yard, 5.5f);
            }
            Belt(-30f, 30f, -30f, -17f, 16, Yard - 5f, 0f);
            // Where the road turns out of sight.
            Belt(-46f, 46f, GateZ + 40f, GateZ + 47f, 70, Yard, 0f);
        }

        // ------------------------------------------------------------------ light

        /// <summary>
        /// What lights the front of the house. By night the lamp in the porch and the one on its
        /// post; in the last hour what is left of the sun as well, low down the valley.
        /// </summary>
        private static void LightOutside()
        {
            var lights = Child(_out, "OutsideLights", Vector3.zero);
            var night = Child(lights, "ByNight", Vector3.zero);
            foreach (var l in YardLamps) l.transform.SetParent(night, true);
            YardLamps.Clear();
            When(night.gameObject, true, false, true, "", false, true);

            // 17:30 and after: the sun is behind the hill across the valley, and what comes over it is red.
            var dusk = NewLight("Dusk", lights, new Vector3(-34f, Yard + 20f, GateZ + 30f), LightType.Spot, new Color(1f, 0.42f, 0.26f), 16000f, 130f, true);
            dusk.transform.rotation = Quaternion.LookRotation(new Vector3(0f, Above + 1.5f, Face + 6f) - dusk.transform.position);
            dusk.spotAngle = 42f;
            dusk.innerSpotAngle = 28f;
            dusk.shadowNearPlane = 6f;
            _duskLight = dusk.gameObject;
            When(dusk.gameObject, false, false, false, "", false, true);

            // By day, the same fog the windows have had all week, with the sun somewhere in it.
            var day = NewLight("Day", lights, new Vector3(16f, Yard + 20f, GateZ + 8f), LightType.Spot, new Color(0.82f, 0.88f, 0.94f), 3800f, 80f, true);
            day.transform.rotation = Quaternion.LookRotation(new Vector3(0f, Above + 2.5f, Face) - day.transform.position);
            day.spotAngle = 62f;
            day.innerSpotAngle = 40f;
            day.shadowNearPlane = 3f;
            When(day.gameObject, false, true, false, "", true, false);

            var moon = NewLight("Moon", lights, new Vector3(18f, Yard + 22f, GateZ + 6f), LightType.Spot, new Color(0.5f, 0.6f, 0.78f), 900f, 80f, true);
            moon.transform.rotation = Quaternion.LookRotation(new Vector3(0f, Above + 2.5f, Face) - moon.transform.position);
            moon.spotAngle = 62f;
            moon.innerSpotAngle = 40f;
            moon.shadowNearPlane = 4f;
            // Nobody is in the hall on the fourth night to see it.
            When(moon.gameObject, false, false, true, "", false, false);
        }

        // ------------------------------------------------------------------ the last pictures taken out here

        private static PhaseLook Thinner(PhaseLook of, float fog) => new PhaseLook { Ambient = of.Ambient, Fog = of.Fog, FogDensity = fog, Grade = of.Grade, Sky = of.Sky, Outside = of.Outside };

        /// <summary>From the road, back through the gate: the blinds of the front come down by rows.</summary>
        private static EndingStage.Cut LookBack(Transform stage, Ending ending, AudioClip slam, AudioClip wind, params EndingStage.Line[] lines)
        {
            var dusk = Object.FindFirstObjectByType<PhaseDirector>().Looks[(int)StoryPhase.LastHour];
            var moves = new List<EndingStage.Move>();
            foreach (var (blind, row, bay) in Blinds)
                moves.Add(new EndingStage.Move
                {
                    What = blind, By = new Vector3(0f, -BlindDrop, 0f), Drops = true, Seconds = 0.42f,
                    At = (row == 1 ? 4.4f : 7.0f) + bay * 0.16f,
                    Sound = bay == 0 || (row == 0 && bay == 1) ? slam : null, Volume = row == 1 ? 0.5f : 0.75f
                });
            // What is left of the sky, on the front of the house, for as long as it is looked at.
            var set = new GameObject("End_Back_" + ending);
            set.transform.SetParent(stage, false);
            var sky = NewLight("Sky", set.transform, new Vector3(-6f, Yard + 15f, GateZ + 4f), LightType.Spot, new Color(1f, 0.5f, 0.34f), 2600f, 60f, false);
            sky.transform.rotation = Quaternion.LookRotation(new Vector3(0f, Above + 2.4f, Face) - sky.transform.position);
            sky.spotAngle = 56f;
            sky.innerSpotAngle = 30f;
            return new EndingStage.Cut
            {
                Ending = ending, Set = set, Outside = true, Look = Thinner(dusk, 0.019f),
                From = Aim(stage, "From", new Vector3(-0.9f, Yard + 1.58f, GateZ + 4.6f), new Vector3(0f, Above + 2.5f, Face)),
                To = Aim(stage, "To", new Vector3(0.3f, Yard + 1.66f, GateZ + 10.2f), new Vector3(0f, Above + 2.9f, Face)),
                Fov = 46f, FovTo = 39f, Seconds = 13.5f, Bed = wind, BedVolume = 0.4f, Moves = moves.ToArray(), Lines = lines
            };
        }

        /// <summary>Down the only road there is, on foot, with the fog closing behind.</summary>
        private static EndingStage.Cut DownTheRoad(Transform stage, Ending ending, AudioClip wind, params EndingStage.Line[] lines)
        {
            var dusk = Object.FindFirstObjectByType<PhaseDirector>().Looks[(int)StoryPhase.LastHour];
            return new EndingStage.Cut
            {
                Ending = ending, Outside = true, Walking = true, Look = Thinner(dusk, 0.03f),
                From = Aim(stage, "From", new Vector3(0.6f, Yard + 1.6f, GateZ + 3.4f), new Vector3(-0.3f, Yard + 1.7f, GateZ + 30f)),
                To = Aim(stage, "To", new Vector3(-0.5f, Yard + 1.6f, GateZ + 12.4f), new Vector3(0.6f, Yard + 1.5f, GateZ + 40f)),
                Fov = 52f, FovTo = 48f, Seconds = 9.5f, Bed = wind, BedVolume = 0.45f, Moves = new EndingStage.Move[0], Lines = lines
            };
        }

        /// <summary>Before it is light: a lamp going round on the roof of a car, across the gate and the name on it.</summary>
        private static EndingStage.Cut CarsAtTheGate(GameObject set, AudioClip siren, params EndingStage.Line[] lines)
        {
            Transform s = set.transform;
            var car = Child(s, "Beacon", new Vector3(4.6f, Yard + 1.55f, GateZ + 7.6f));
            car.rotation = Quaternion.LookRotation(new Vector3(-1.4f, Yard + 1.9f, GateZ) - car.position);
            foreach (var (name, colour, lag) in new[] { ("Red", new Color(1f, 0.07f, 0.04f), 0f), ("Blue", new Color(0.1f, 0.22f, 1f), 0.5f) })
            {
                var head = Child(car, name, new Vector3(name == "Red" ? -0.9f : 0.9f, 0f, 0f));
                var sweep = NewLight(name, head, Vector3.zero, LightType.Spot, colour, 240f, 26f, true);
                sweep.transform.localPosition = Vector3.zero;
                sweep.transform.localRotation = Quaternion.identity;
                sweep.spotAngle = 70f;
                sweep.innerSpotAngle = 24f;
                sweep.shadowNearPlane = 0.6f;
                var b = head.gameObject.AddComponent<Beacon>();
                b.Light = sweep;
                b.TurnsPerSecond = 0.55f + lag * 0.12f;
            }
            var dawn = NewLight("Dawn", s, new Vector3(20f, Yard + 18f, GateZ + 22f), LightType.Spot, new Color(0.55f, 0.66f, 0.85f), 3400f, 70f, true);
            dawn.transform.rotation = Quaternion.LookRotation(new Vector3(0f, Yard + 1.5f, GateZ) - dawn.transform.position);
            dawn.spotAngle = 48f;
            dawn.innerSpotAngle = 30f;
            dawn.shadowNearPlane = 4f;
            var fog = new Color(0.115f, 0.13f, 0.165f);
            return new EndingStage.Cut
            {
                Ending = Ending.Exposed, Set = set, Outside = true, Hide = new[] { _duskLight },
                Look = new PhaseLook { Ambient = new Color(0.11f, 0.125f, 0.16f), Fog = fog, FogDensity = 0.03f, Grade = _stageGrade, Outside = fog },
                From = Aim(s, "From", new Vector3(3.1f, Yard + 1.12f, GateZ + 6.4f), new Vector3(-1.5f, Yard + 1.95f, GateZ + 0.3f)),
                To = Aim(s, "To", new Vector3(1.75f, Yard + 1.3f, GateZ + 3.9f), new Vector3(-1.92f, Yard + 1.8f, GateZ + 0.4f)),
                Fov = 42f, FovTo = 35f, Seconds = 10.5f, Bed = siren, BedVolume = 0.5f, Moves = new EndingStage.Move[0], Lines = lines
            };
        }

        /// <summary>The seventh morning, from where the next one will come in.</summary>
        private static EndingStage.Cut NextMorning(Transform stage, AudioClip bed, params EndingStage.Line[] lines)
        {
            var fog = Object.FindFirstObjectByType<PhaseDirector>().Looks[(int)StoryPhase.DaySix];
            return new EndingStage.Cut
            {
                Ending = Ending.CheckedIn, InHouse = true, Walking = true, Look = Thinner(fog, 0.027f),
                From = Aim(stage, "From", new Vector3(0.7f, Yard + 1.6f, GateZ + 8.5f), new Vector3(-0.4f, Yard + 2.6f, GateZ)),
                To = Aim(stage, "To", new Vector3(-0.62f, Yard + 1.6f, GateZ + 1.2f), new Vector3(0f, Above + 2.2f, Face)),
                Fov = 46f, FovTo = 42f, Seconds = 9f, Bed = bed, BedVolume = 0.3f, Moves = new EndingStage.Move[0], Lines = lines
            };
        }

        private static void BuildOutsideViews()
        {
            Close("PF6_O01_FromGate", new Vector3(0.8f, Yard + 1.62f, GateZ - 1.2f), new Vector3(0f, Above + 2.6f, Face));
            Close("PF6_O02_Drive", new Vector3(-6.5f, Yard + 1.62f, 23.5f), new Vector3(1.5f, Above + 2.4f, Face));
            Close("PF6_O03_Porch", new Vector3(3.4f, Yard + 1.62f, 15.6f), new Vector3(-0.3f, Above + 1.5f, Face));
            Close("PF6_O04_Door", new Vector3(0.5f, Above + 1.62f, Face + 1.7f), new Vector3(0f, Above + 1.35f, Face));
            Close("PF6_O05_FromDoor", new Vector3(0f, Above + 1.62f, Face + 0.6f), new Vector3(0.4f, Yard + 1.4f, GateZ));
            Close("PF6_O06_Gate", new Vector3(-2.6f, Yard + 1.62f, GateZ - 5.5f), new Vector3(-0.4f, Yard + 1.7f, GateZ));
            Close("PF6_O07_Road", new Vector3(1.2f, Yard + 1.62f, GateZ + 9f), new Vector3(-0.6f, Yard + 2.6f, GateZ));
            Close("PF6_O08_Window", new Vector3(-4.3f, Yard + 1.62f, Face + 2.7f), new Vector3(-4.3f, Above + 1.7f, Face));
            Close("PF6_O09_Corner", new Vector3(-10.6f, Yard + 1.62f, 16.5f), new Vector3(-6.6f, Above + 3.6f, Face));
            Close("PD6_O11_FromGate", new Vector3(0.8f, Yard + 1.62f, GateZ - 1.2f), new Vector3(0f, Above + 2.6f, Face));
            Close("PN5_O12_FromGate", new Vector3(0.8f, Yard + 1.62f, GateZ - 1.2f), new Vector3(0f, Above + 2.6f, Face));
            Close("PF6_O13_HallWindow", new Vector3(-3.6f, Above + 1.62f, 7.2f), new Vector3(-3f, Above + 1.5f, Face));
            Close("PF6_O10_High", new Vector3(9f, Yard + 9f, GateZ + 6f), new Vector3(0f, Above + 2f, 14f));
        }
    }
}
