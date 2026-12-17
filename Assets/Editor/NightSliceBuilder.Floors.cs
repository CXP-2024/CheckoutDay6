using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// The building beyond the fourth night's corridor: the stairwell, the service floor below,
    /// the dining room and the treatment room, and rooms 002 and 005 with somebody in them.
    ///
    /// Plan (metres, +X east, +Z north):
    ///   east wing, floor 0   x 7.2 .. 14.2   dining z -10.2 .. -1.4 | treatment z -1.4 .. 5.2
    ///   stairwell            x -2.4 .. 2.4, z -10.2 .. -5.2, two flights round a solid spine
    ///   service floor, -3.2  corridor z -5.2 .. -3 | tools x -7.2 .. -1 | power -1 .. 3.4 | stores 3.4 .. 7.2
    /// </summary>
    public static partial class NightSliceBuilder
    {
        /// <summary>Floor height walls and doors are being built on.</summary>
        private static float _level;
        private const float Below = -3.2f;

        private static Finish _fStair, _fBelow, _fDining, _fClinic;
        private static Material _concrete, _stairStone, _iron, _redPaint, _velvet, _greenPaint, _enamel, _vialBlue;
        private static Transform _below;

        private static void FloorMaterials()
        {
            _concrete = SliceKit.Textured("Concrete", "concrete_wall_008", 2.6f, new Color(0.62f, 0.62f, 0.6f), 0.12f);
            _stairStone = SliceKit.Textured("StairStone", "concrete_floor_worn_001", 1.6f, new Color(0.78f, 0.75f, 0.7f), 0.3f);
            _iron = SliceKit.Plain("Iron", new Color(0.17f, 0.18f, 0.17f), 0.35f, 0.7f);
            _redPaint = SliceKit.Plain("RedPaint", new Color(0.42f, 0.05f, 0.04f), 0.4f);
            _greenPaint = SliceKit.Plain("GreenPaint", new Color(0.16f, 0.24f, 0.2f), 0.4f);
            _velvet = SliceKit.Textured("CurtainVelvet", "velour_velvet", 0.7f, new Color(0.42f, 0.13f, 0.12f), 0.08f);
            _enamel = SliceKit.Plain("Enamel", new Color(0.8f, 0.8f, 0.74f), 0.6f);
            _vialBlue = SliceKit.Transparent("VialBlue", new Color(0.08f, 0.28f, 0.75f, 0.78f), 0.9f);

            var stairWall = SliceKit.Textured("Wall_Stair", "painted_plaster_wall", 2.4f, new Color(0.8f, 0.8f, 0.7f), 0.14f);
            var dado = SliceKit.Textured("Dado_Green", "painted_plaster_wall", 2.4f, new Color(0.27f, 0.36f, 0.3f), 0.35f);
            var brick = SliceKit.Textured("Wall_Below", "concrete_wall_008", 2.6f, new Color(0.72f, 0.71f, 0.66f), 0.1f);
            var diningWall = SliceKit.Textured("Wall_Dining", "beige_wall_001", 2.2f, new Color(0.9f, 0.78f, 0.58f), 0.14f);
            var diningPanel = SliceKit.Textured("Wainscot_Dining", "dark_paneled_wood", 1.4f, new Color(0.72f, 0.56f, 0.45f), 0.36f);
            var clinicWall = SliceKit.Textured("Wall_Clinic", "painted_plaster_wall", 2.2f, new Color(0.82f, 0.86f, 0.8f), 0.16f);
            var clinicTile = SliceKit.Textured("Tile_Clinic", "long_white_tiles", 1.2f, new Color(0.82f, 0.86f, 0.82f), 0.55f);

            _fStair = new Finish { Wall = stairWall, Wainscot = dado, WainscotH = 1.25f, Trim = _greenPaint };
            _fBelow = new Finish { Wall = brick, Wainscot = dado, WainscotH = 1.3f, Trim = _greenPaint };
            _fDining = new Finish { Wall = diningWall, Wainscot = diningPanel, WainscotH = 1.1f, Trim = _trimWood, Baseboard = true, Crown = true };
            _fClinic = new Finish { Wall = clinicWall, Wainscot = clinicTile, WainscotH = 1.5f, Trim = _enamel, Baseboard = true };
        }

        private static PhaseOnly When(GameObject go, bool night4, bool day5, bool night5, string flag = "")
        {
            var p = go.AddComponent<PhaseOnly>();
            p.NightFour = night4;
            p.DayFive = day5;
            p.NightFive = night5;
            p.Flag = flag;
            return p;
        }

        // ------------------------------------------------------------------ shell

        private static void BuildNewFloors()
        {
            _below = Group("ServiceFloor");
            Finish N = _fNone, C = _fCorridor, S = _fService, G = _fGuest, K = _fDining, M = _fClinic, B = _fBelow, R = _fStair;
            var ceiling = SliceKit.Textured("Ceiling", "ceiling_interior", 2.5f, new Color(0.85f, 0.85f, 0.8f), 0.06f);
            var parquet = SliceKit.Textured("Floor_Dining", "herringbone_parquet", 1.8f, new Color(0.62f, 0.47f, 0.36f), 0.5f);
            var guestFloor = SliceKit.Textured("Floor_Guest", "herringbone_parquet", 1.6f, new Color(0.72f, 0.6f, 0.5f), 0.45f);
            var lino = SliceKit.Textured("Floor_Clinic", "floor_tiles_06", 2.2f, new Color(0.78f, 0.83f, 0.78f), 0.5f);

            // ---- east wing
            Slab("Floor_Dining", 7.2f, 14.2f, -10.2f, -1.4f, -0.2f, 0f, parquet);
            Slab("Floor_Treatment", 7.2f, 14.2f, -1.4f, 5.2f, -0.2f, 0f, lino);
            var roof = GameObject.Find("Ceiling").transform;
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 6; j++)
                    Slab($"CeilingE_{i}_{j}", Mathf.Lerp(7.4f, 14.4f, i / 3f), Mathf.Lerp(7.4f, 14.4f, (i + 1) / 3f),
                        Mathf.Lerp(-10.4f, 5.4f, j / 6f), Mathf.Lerp(-10.4f, 5.4f, (j + 1) / 6f), H, H + 0.25f, ceiling, false, roof);
            Wall(14.2f, -10.2f, 14.2f, -1.4f, K, N, true, false, WindowAt(1.7f), WindowAt(4.4f), WindowAt(7.1f));
            Wall(14.2f, -1.4f, 14.2f, 5.2f, M, N, false, true);
            Wall(7.2f, -10.2f, 14.2f, -10.2f, K, N, false, false, WindowAt(2.4f), WindowAt(5.2f));
            Wall(7.2f, -1.4f, 14.2f, -1.4f, M, K, true, true, DoorAt(4.6f));
            Wall(7.2f, 5.2f, 14.2f, 5.2f, N, M, true, false);

            // ---- rooms 002 and 005
            Slab("Floor_002", -7.2f, -3.6f, 5.2f, 10.2f, -0.2f, 0f, guestFloor);
            Slab("Floor_005", -3.6f, 0f, 5.2f, 10.2f, -0.2f, 0f, guestFloor);
            Wall(-3.6f, 5.2f, -3.6f, 10.2f, G, G, true, true);

            // ---- what lies under floor 0: the service floor's ceiling, with the stairwell left open
            void Plate(string plateName, float x0, float x1, float z0, float z1)
            {
                var go = Plain(plateName, x0, x1, z0, z1, -0.45f, -0.21f, _concrete);
                go.AddComponent<SoundBlocker>().Transmission = 0.18f;
            }
            Plate("Plate_W", -9f, -2.4f, -12f, 12f);
            Plate("Plate_E", 2.4f, 14.6f, -12f, 12f);
            Plate("Plate_N", -2.4f, 2.4f, -5.2f, 12f);
            Plate("Plate_S", -2.4f, 2.4f, -12f, -10.2f);

            // ---- the stairwell
            BuildStairs(R);

            // ---- the service floor
            _level = Below;
            var belowFloor = SliceKit.Textured("Floor_Below", "concrete_floor_worn_001", 2.8f, new Color(0.66f, 0.66f, 0.63f), 0.34f);
            Slab("Floor_Below_Main", -7.2f, 7.2f, -5.2f, 3f, Below - 0.2f, Below, belowFloor);
            Wall(-7.2f, -5.2f, -2.4f, -5.2f, B, N, true, false);
            Wall(-2.4f, -5.2f, 2.4f, -5.2f, B, R, false, false, DoorAt(2.4f, 1.2f));
            Wall(2.4f, -5.2f, 7.2f, -5.2f, B, N, false, true);
            Wall(-7.2f, -5.2f, -7.2f, 3f, N, B, false, true);
            Wall(7.2f, -5.2f, 7.2f, 3f, B, N, false, true);
            Wall(-7.2f, 3f, 7.2f, 3f, N, B, false, false);
            Wall(-7.2f, -3f, 7.2f, -3f, B, B, false, false, DoorAt(3.1f), DoorAt(8.4f), DoorAt(12.5f));
            Wall(-1f, -3f, -1f, 3f, B, B, false, false, DoorAt(1.7f));
            Wall(3.4f, -3f, 3.4f, 3f, B, B, false, false, DoorAt(1.7f));
            Wall(-2.4f, -10.2f, -2.4f, -5.2f, N, R, true, false);
            Wall(2.4f, -10.2f, 2.4f, -5.2f, R, N, true, false);
            Wall(-2.4f, -10.2f, 2.4f, -10.2f, R, N, false, false);
            _level = 0f;
        }

        private static GameObject Plain(string name, float x0, float x1, float z0, float z1, float y0, float y1, Material mat, bool collider = true, Transform parent = null)
        {
            Slab(name, x0, x1, z0, z1, y0, y1, mat, collider, parent);
            var t = parent != null ? parent : _geo;
            return t.GetChild(t.childCount - 1).gameObject;
        }

        /// <summary>
        /// A round part with the size asked for. (SliceKit.Cylinder comes out twice as wide as it
        /// says; everything already in the house was judged by eye with it, so it stays as it is.)
        /// </summary>
        private static GameObject Round(string name, Transform parent, Vector3 localPos, float diameter, float height, Material mat)
        {
            var go = SliceKit.Cylinder(name, parent, localPos, diameter, height, mat);
            Vector3 b = go.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            go.transform.localScale = new Vector3(diameter / b.x, height / b.y, diameter / b.z);
            return go;
        }

        private const float StairX = 2.3f, Spine = 0.06f, StairTop = -6.5f, StairMid = -9.1f, StairRise = 1.6f;

        private static void BuildStairs(Finish R)
        {
            var wallMat = R.Wall;
            // Landings: at the floor, half-way down, at the bottom, and one half-way up that nobody reaches tonight.
            Slab("Stair_Lobby", -2.3f, 2.3f, StairTop, -5.2f, -0.2f, 0f, _stairStone);
            Slab("Stair_MidDown", -2.3f, 2.3f, -10.1f, StairMid, -StairRise - 0.2f, -StairRise, _stairStone);
            Slab("Stair_Foot", -2.3f, 2.3f, StairTop, -5.2f, Below - 0.2f, Below, _stairStone);
            Slab("Stair_MidUp", Spine, 2.3f, -10.1f, StairMid, StairRise - 0.2f, StairRise, _stairStone);
            Flight("Stair_A", -StairX, -Spine, StairTop, 0f, StairMid, -StairRise);
            Flight("Stair_B", Spine, StairX, StairMid, -StairRise, StairTop, Below);
            Flight("Stair_C", Spine, StairX, StairTop, 0f, StairMid, StairRise);

            // The spine between the flights is solid from bottom to top: from either flight the
            // other cannot be seen, only heard.
            var spine = Plain("Stair_Spine", -Spine, Spine, StairMid, StairTop, Below, 5.9f, wallMat);
            spine.AddComponent<SoundBlocker>().Transmission = 0.6f;
            Plain("Stair_SpineUp", -Spine, Spine, -10.1f, StairMid, StairRise - 0.2f, 5.9f, wallMat);
            // Under the first flight, at the bottom: closed off, with a service grating in it.
            Plain("Stair_Under", -2.3f, -Spine, StairTop - 0.1f, StairTop, Below, -0.2f, wallMat);
            // The band of structure between the two floors.
            Plain("Band_W", -2.5f, -2.3f, -10.3f, -5.1f, -0.42f, 0.001f, wallMat);
            Plain("Band_E", 2.3f, 2.5f, -10.3f, -5.1f, -0.42f, 0.001f, wallMat);
            Plain("Band_S", -2.3f, 2.3f, -10.3f, -10.1f, -0.42f, 0.001f, wallMat);
            // Up the right-hand side the well goes on past the ceiling.
            Plain("Shaft_E", 2.3f, 2.5f, -10.3f, -5.1f, H, 5.9f, wallMat);
            Plain("Shaft_S", -0.1f, 2.4f, -10.3f, -10.1f, H, 5.9f, wallMat);
            Plain("Shaft_N", -0.1f, 2.4f, -5.3f, -5.1f, H, 5.9f, wallMat);
            Plain("Shaft_W", -0.1f, 0f, StairTop, -5.2f, H, 5.9f, wallMat);
            Plain("Shaft_Cap", -0.3f, 2.6f, -10.4f, -5.0f, 5.9f, 6.1f, _cap);

            // Handrails along the outer walls.
            void Rail(string railName, float x, float z0, float y0, float z1, float y1)
            {
                Vector3 a = new Vector3(x, y0 + 0.92f, z0), b = new Vector3(x, y1 + 0.92f, z1);
                var r = SliceKit.Piece(railName, _geo, Vector3.zero, new Vector3(0.05f, 0.06f, Vector3.Distance(a, b) + 0.1f), _furnitureWood);
                r.transform.position = (a + b) * 0.5f;
                r.transform.rotation = Quaternion.LookRotation(b - a);
            }
            Rail("Rail_A", -StairX + 0.09f, StairTop, 0f, StairMid, -StairRise);
            Rail("Rail_B", StairX - 0.09f, StairMid, -StairRise, StairTop, Below);
            Rail("Rail_C", StairX - 0.09f, StairTop, 0f, StairMid, StairRise);

            // The way up to the hall: a barred gate with a chain through it.
            var gate = new GameObject("Gate_Up").transform;
            gate.SetParent(_geo, false);
            gate.position = new Vector3((Spine + StairX) * 0.5f, 0f, StairTop + 0.06f);
            float gw = StairX - Spine;
            foreach (float y in new[] { 0.12f, 1.1f, 2.32f }) SliceKit.Piece("Bar", gate, new Vector3(0f, y, 0f), new Vector3(gw, 0.045f, 0.04f), _iron);
            for (int i = 0; i <= 15; i++)
                Round("Upright", gate, new Vector3(-gw * 0.5f + 0.03f + i * (gw - 0.06f) / 15f, 1.18f, 0f), 0.03f, 2.36f, _iron);
            SliceKit.Piece("Lock", gate, new Vector3(0.05f, 1.0f, 0.05f), new Vector3(0.075f, 0.1f, 0.035f), _brass);
            for (int i = 0; i < 7; i++)
            {
                var link = Round("Link", gate, new Vector3(-0.12f + i * 0.05f, 1.12f - Mathf.Sin(i / 6f * Mathf.PI) * 0.06f, 0.04f), 0.02f, 0.052f, _darkMetal);
                link.transform.localRotation = Quaternion.Euler(0f, i % 2 * 90f, 90f + (i - 3) * 9f);
            }
            var gb = gate.gameObject.AddComponent<BoxCollider>();
            gb.center = new Vector3(0f, 1.2f, 0f);
            gb.size = new Vector3(gw, 2.4f, 0.1f);
            Inspect(gate.gameObject, "（铁门上缠着链子。上面是门厅，再往外就是大门。隔着栏杆，能听见风。）", "通往一楼的铁门");
        }

        private static void Flight(string name, float x0, float x1, float z0, float y0, float z1, float y1)
        {
            const int n = 10;
            var root = new GameObject(name).transform;
            root.SetParent(_geo, false);
            float w = x1 - x0, cx = (x0 + x1) * 0.5f, run = (z1 - z0) / n, rise = (y1 - y0) / n;
            for (int i = 0; i < n; i++)
            {
                // Level with the ramp at its middle: feet neither sink into the treads nor hover over them.
                float top = y0 + rise * (i + 0.5f);
                var step = SliceKit.Piece("Step", root, Vector3.zero, new Vector3(w, 0.2f, Mathf.Abs(run) + 0.02f), _stairStone);
                step.transform.position = new Vector3(cx, top - 0.1f, z0 + run * (i + 0.5f));
            }
            Vector3 a = new Vector3(cx, y0, z0), b = new Vector3(cx, y1, z1);
            float len = Vector3.Distance(a, b);
            var slope = Quaternion.LookRotation(b - a);
            var under = SliceKit.Piece("Underside", root, Vector3.zero, new Vector3(w, 0.14f, len), _concrete);
            under.transform.SetPositionAndRotation((a + b) * 0.5f + slope * Vector3.down * 0.22f, slope);
            // Feet and wheels run on a smooth ramp through the nosings.
            var ramp = new GameObject("Ramp");
            ramp.transform.SetParent(root, false);
            ramp.transform.SetPositionAndRotation((a + b) * 0.5f + slope * Vector3.down * 0.1f, slope);
            ramp.AddComponent<BoxCollider>().size = new Vector3(w, 0.2f, len + 0.04f);
        }

        // ------------------------------------------------------------------ doors of the new rooms

        private static void BuildNewDoors()
        {
            Door("Door_Dining", 7.2f, -3.9f, Vector3.forward, DoorW, DoorLock.Sealed, "餐厅", 1, "",
                "（餐厅夜里上锁。门缝里有一股甜得发腻的酒味。）");
            Door("Door_Treatment", 7.2f, 0.2f, Vector3.forward, DoorW, DoorLock.Sealed, "疗程室", 1, "",
                "（门上亮着一盏小红灯。电磁锁，拉不动。）");
            Door("Door_Bolt", 11.8f, -1.4f, Vector3.right, DoorW, DoorLock.Sealed, "疗程室", -1, "", "（从另一边插上了。）");
            _level = Below;
            Door("Door_BelowStairs", 0f, -5.2f, Vector3.right, 1.2f, DoorLock.None, "楼梯间", 1);
            Door("Door_Tools", -4.1f, -3f, Vector3.right, DoorW, DoorLock.None, "工具间", -1);
            Door("Door_Power", 1.2f, -3f, Vector3.right, DoorW, DoorLock.None, "配电室", -1);
            Door("Door_Stores", 5.3f, -3f, Vector3.right, DoorW, DoorLock.None, "储藏室", -1);
            Door("Door_ToolsPower", -1f, -1.3f, Vector3.forward, DoorW, DoorLock.None, "配电室", 1);
            Door("Door_PowerStores", 3.4f, -1.3f, Vector3.forward, DoorW, DoorLock.None, "储藏室", 1);
            _level = 0f;
            // The dormitory bolts from inside: whatever beats on it gets tired first.
            GameObject.Find("Door_Dorm").GetComponent<DoorInteractable>().Sturdy = true;
            GameObject.Find("Door_005").GetComponent<DoorInteractable>().Sturdy = true;
            foreach (Transform d in _doors)
            {
                // Where to look while talking to someone behind it, and where things come out from under it.
                var door = d.GetComponent<DoorInteractable>();
                float side = d.name.StartsWith("Door_00") ? -1f : 1f;
                Child(d, "Eyeline", new Vector3(0.08f, 1.5f, side * 0.04f));
                Child(d, "Threshold", new Vector3(0f, 0.02f, side * 0.25f));
            }
        }

        // ------------------------------------------------------------------ small parts

        /// <summary>Something that can only be looked at, and what there is to say about it.</summary>
        private static StoryProp Inspect(GameObject go, string look, string prompt, string id = "")
        {
            var p = go.AddComponent<StoryProp>();
            p.Id = id;
            p.Look = look;
            p.LookPrompt = prompt;
            return p;
        }

        private static StoryProp Use(string id, Transform parent, Vector3 at, Vector3 size, string look = "", string prompt = "", bool trigger = true)
        {
            var go = new GameObject("Use_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = trigger;
            return Inspect(go, look, prompt, id);
        }

        private static void Label(Transform parent, string text, Vector3 localPos, Quaternion localRot, float size, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.color = color;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.sharedMaterial = _signMat;
            var sign = go.AddComponent<WorldSignLabel>();
            sign.ChineseLabel = text;
            sign.SignFont = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/SourceHanSerifCN-Regular.otf");
            sign.SignShaderTemplate = _signMat;
        }

        /// <summary>A prop whose middle of the floor of its bounds is put at a point above the ground (on a table, on a wall).</summary>
        private static GameObject Set(string id, Transform parent, float x, float y, float z, float yaw, float scale = 1f, bool collider = false) =>
            SliceKit.Prop(id, parent, new Vector3(x, y, z), yaw, scale, collider);

        /// <summary>Hung on a wall or laid on its side: an extra tilt about the prop's own middle.</summary>
        private static GameObject Hung(string id, Transform parent, Vector3 middle, Quaternion rot, float scale = 1f)
        {
            var go = SliceKit.Prop(id, parent, Vector3.zero, 0f, scale, false);
            Vector3 c = SliceKit.WorldBounds(go).center;
            var holder = new GameObject("Hung_" + id).transform;
            holder.SetParent(parent, false);
            holder.position = c;
            go.transform.SetParent(holder, true);
            holder.SetPositionAndRotation(middle, rot);
            return holder.gameObject;
        }

        private static float TopOf(GameObject go) => SliceKit.WorldBounds(go).max.y;

        /// <summary>Breakfast as it leaves the kitchen: the cover, the roll, the cup, and the blue vial nobody mentions.</summary>
        private static Transform Breakfast(string room, Vector3 at, float yaw)
        {
            var tray = LaidTray(room, _dyn, at, yaw);
            var p = Use("tray_" + room, tray, at + Vector3.up * 0.05f, new Vector3(0.44f, 0.12f, 0.3f));
            p.Part = tray;
            return tray;
        }

        private static Transform LaidTray(string room, Transform parent, Vector3 at, float yaw)
        {
            var tray = new GameObject("Tray_" + room).transform;
            tray.SetParent(parent, false);
            tray.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            SliceKit.Piece("Base", tray, new Vector3(0f, 0.007f, 0f), new Vector3(0.46f, 0.012f, 0.32f), _darkMetal);
            foreach (float s in new[] { -1f, 1f })
            {
                SliceKit.Piece("RimX", tray, new Vector3(s * 0.226f, 0.018f, 0f), new Vector3(0.008f, 0.02f, 0.32f), _darkMetal);
                SliceKit.Piece("RimZ", tray, new Vector3(0f, 0.018f, s * 0.156f), new Vector3(0.452f, 0.02f, 0.008f), _darkMetal);
            }
            Round("Plate", tray, new Vector3(-0.09f, 0.019f, 0.01f), 0.22f, 0.01f, _enamel);
            Set("croissant", tray, -0.09f, 0.024f, 0.02f, 30f, 0.85f).transform.localPosition = new Vector3(-0.09f, 0.024f, 0.02f);
            Round("Saucer", tray, new Vector3(0.1f, 0.016f, 0.07f), 0.13f, 0.006f, _enamel);
            Round("Cup", tray, new Vector3(0.1f, 0.046f, 0.07f), 0.07f, 0.054f, _enamel);
            Round("Milk", tray, new Vector3(0.1f, 0.0735f, 0.07f), 0.06f, 0.0015f, SliceKit.Plain("TeaBrown", new Color(0.2f, 0.09f, 0.03f), 0.8f));
            SliceKit.Piece("Ear", tray, new Vector3(0.143f, 0.046f, 0.07f), new Vector3(0.018f, 0.03f, 0.007f), _enamel);
            Round("Vial", tray, new Vector3(0.13f, 0.042f, -0.07f), 0.026f, 0.058f, _vialBlue);
            Round("VialCap", tray, new Vector3(0.13f, 0.077f, -0.07f), 0.02f, 0.014f, _darkMetal);
            SliceKit.Piece("Tag", tray, new Vector3(-0.02f, 0.016f, -0.125f), new Vector3(0.08f, 0.003f, 0.04f), _paper);
            Label(tray, room, new Vector3(-0.02f, 0.019f, -0.125f), Quaternion.Euler(90f, 180f, 0f), 0.0032f, new Color(0.25f, 0.05f, 0.04f));
            return tray;
        }

        private static GameObject Curtains(float x, float z, float yaw, float gap)
        {
            var root = new GameObject("Curtains").transform;
            root.SetParent(_props, false);
            root.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
            var rod = Round("Rod", root, new Vector3(0f, 2.48f, 0.05f), 0.03f, 1.7f, _brass);
            rod.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            const int folds = 7;
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < folds; i++)
                {
                    float w = (0.78f - gap * 0.5f) / folds;
                    var f = Round("Fold", root, new Vector3(s * (gap * 0.5f + w * (i + 0.5f)), 1.3f, 0.05f + (i % 2) * 0.025f), w * 1.5f, 2.32f, _velvet);
                    f.transform.localScale = Vector3.Scale(f.transform.localScale, new Vector3(1f, 1f, 0.55f));
                }
            return root.gameObject;
        }

        /// <summary>One of the three lamps in 002. Its shade glows with its light; the player takes the bulb.</summary>
        private static void GuestLamp(int index, Transform body, Vector3 bulb, Renderer shade, float intensity)
        {
            var l = NewLight("Light", body, Vector3.zero, LightType.Point, new Color(1f, 0.76f, 0.5f), intensity, 4.6f, true);
            l.transform.position = bulb;
            var p = Use("lamp_" + index, body, bulb, new Vector3(0.26f, 0.32f, 0.26f), "（灯罩里已经空了。）", "灯");
            p.Light = l;
            p.Glow = shade;
        }

        // ------------------------------------------------------------------ 002, 005

        private static void FurnishGuests()
        {
            // ---- 002: kept dark on the window side, tidy, three lamps burning at seven in the morning
            var bed002 = SliceKit.Prop("vintage_day_bed", _props, new Vector3(-6.05f, 0f, 9.6f), 180f);
            When(Curtains(-7.08f, 7.8f, 90f, 0.02f), true, true, false);
            When(Curtains(-7.08f, 7.8f, 90f, 0.7f), false, false, true);
            var stand = SliceKit.Prop("painted_wooden_nightstand", _props, new Vector3(-4.6f, 0f, 9.78f), 180f);
            var table = SliceKit.Prop("side_table_01", _props, new Vector3(-6.4f, 0f, 6.5f), 90f, 1.15f);
            SliceKit.Prop("Rockingchair_01", _props, new Vector3(-4.35f, 0f, 6.35f), 320f);
            Set("round_spectacles", _props, -4.72f, TopOf(stand), 9.62f, 200f);
            Hung("fancy_picture_frame_01", _props, new Vector3(-6.05f, 1.62f, 10.07f), Quaternion.Euler(0f, 180f, 0f));
            var shadeLit = SliceKit.Emissive("GuestShade", new Color(0.9f, 0.82f, 0.66f), new Color(1f, 0.7f, 0.42f) * 1.5f);

            // By the bed, on the wall, and standing by the window.
            float top = TopOf(stand);
            var a = new GameObject("Lamp_Bedside").transform;
            a.SetParent(_dyn, false);
            a.position = new Vector3(-4.52f, top, 9.82f);
            Round("Foot", a, new Vector3(0f, 0.012f, 0f), 0.13f, 0.024f, _brass);
            Round("Stem", a, new Vector3(0f, 0.13f, 0f), 0.018f, 0.24f, _brass);
            var sa = Round("Shade", a, new Vector3(0f, 0.31f, 0f), 0.22f, 0.17f, shadeLit).GetComponent<MeshRenderer>();
            GuestLamp(0, a, a.position + Vector3.up * 0.32f, sa, 2.0f);

            var b = new GameObject("Lamp_Wall").transform;
            b.SetParent(_dyn, false);
            b.position = new Vector3(-3.71f, 1.62f, 7.9f);
            SliceKit.Piece("Backplate", b, new Vector3(-0.01f, -0.03f, 0f), new Vector3(0.016f, 0.2f, 0.07f), _brass);
            SliceKit.Piece("Arm", b, new Vector3(-0.07f, -0.07f, 0f), new Vector3(0.12f, 0.016f, 0.016f), _brass);
            var sb = Round("Shade", b, new Vector3(-0.13f, 0.04f, 0f), 0.14f, 0.18f, shadeLit).GetComponent<MeshRenderer>();
            GuestLamp(1, b, b.position + new Vector3(-0.15f, 0.04f, 0f), sb, 1.5f);

            var c = new GameObject("Lamp_Standing").transform;
            c.SetParent(_dyn, false);
            // Clear of the door's swing: the open leaf must not stand in front of it.
            c.position = new Vector3(-6.78f, 0f, 7.2f);
            Round("Foot", c, new Vector3(0f, 0.015f, 0f), 0.3f, 0.03f, _brass);
            Round("Stem", c, new Vector3(0f, 0.72f, 0f), 0.024f, 1.4f, _brass);
            var sc = Round("Shade", c, new Vector3(0f, 1.5f, 0f), 0.34f, 0.26f, shadeLit).GetComponent<MeshRenderer>();
            GuestLamp(2, c, c.position + Vector3.up * 1.48f, sc, 2.4f);
            foreach (var s in new[] { sa, sb, sc }) s.shadowCastingMode = ShadowCastingMode.Off;

            var place = Use("place_002", _dyn, new Vector3(-6.4f, TopOf(table) + 0.1f, 6.5f), new Vector3(0.7f, 0.5f, 0.62f));
            place.transform.position = new Vector3(-6.4f, TopOf(table) + 0.12f, 6.5f);
            place.Grip = Child(place.transform, "Grip", new Vector3(0f, -0.117f, 0f));
            place.Grip.rotation = Quaternion.identity;

            // By night: the chair over, the curtain rail bare at one end, marks on the inside of the door wall.
            var wreck = new GameObject("002_Wrecked");
            wreck.transform.SetParent(_props, false);
            var fallen = Hung("painted_wooden_nightstand", wreck.transform, new Vector3(-4.9f, 0.27f, 7.0f), Quaternion.Euler(0f, 40f, 88f));
            fallen.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.6f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                var m = SliceKit.Piece("Scratch", wreck.transform, Vector3.zero, new Vector3(0.012f, 0.62f - i * 0.07f, 0.004f), _cap);
                m.transform.position = new Vector3(-4.62f + i * 0.045f, 1.25f - i * 0.02f, 5.303f);
                m.transform.rotation = Quaternion.Euler(0f, 0f, 9f + i * 2f);
            }
            When(wreck, false, false, true);

            // ---- 005: seen only through a hand's width of door. Everything movable is stacked by it.
            var pile = new GameObject("005").transform;
            pile.SetParent(_props, false);
            SliceKit.Prop("GothicCommode_01", pile, new Vector3(-2.75f, 0f, 7.9f), 90f);
            SliceKit.Prop("old_bed_frame", pile, new Vector3(-0.75f, 0f, 8.9f), 0f);
            SliceKit.Prop("WoodenChair_01", pile, new Vector3(-0.6f, 0f, 6.5f), 200f, 0.55f);
            var zl = NewLight("Lamp_005", _dyn, new Vector3(-2.6f, 1.35f, 7.5f), LightType.Point, new Color(1f, 0.72f, 0.45f), 3.2f, 4.2f, true);
            When(zl.gameObject, false, true, false);
            var place5 = Use("place_005", _dyn, new Vector3(-1.2f, 0.02f, 4.72f), Vector3.one * 0.01f);
            place5.Grip = Child(place5.transform, "Grip", new Vector3(0f, -0.016f, 0f));
        }

        // ------------------------------------------------------------------ 008's doorstep

        private static void DressDoorstep()
        {
            var stain = GameObject.Find("Stain_008");
            stain.transform.SetParent(_dyn, true);
            When(stain, true, false, false);
            // By day the same stain is dry: what shines at night under a torch would turn white
            // here, with light coming from everywhere.
            var dry = SliceKit.Transparent("Stain_Dry", new Color(0.1f, 0.012f, 0.01f, 0.94f), 0.04f, AssetDatabase.LoadAssetAtPath<Texture2D>(SliceKit.ArtDir + "/Stain.png"));
            dry.SetTextureScale("_BaseMap", new Vector2(1f / 1.3f, 1f / 0.9f));
            dry.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0.5f));
            dry.SetFloat("_SpecularHighlights", 0f);
            dry.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            dry.SetFloat("_BlendModePreserveSpecular", 0f);
            var byDay = SliceKit.Piece("Stain_Day", _dyn, Vector3.zero, new Vector3(1.3f, 0.002f, 0.9f), dry);
            byDay.transform.SetPositionAndRotation(stain.transform.position, stain.transform.rotation);
            byDay.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            When(byDay, false, true, false, "!StainWiped");
            var spot = Use("stain", _dyn, stain.transform.position + Vector3.up * 0.04f, new Vector3(1.1f, 0.1f, 0.75f));
            spot.Glow = byDay.GetComponent<MeshRenderer>();
            When(spot.gameObject, false, true, false, "!StainWiped");
            var cloth = SliceKit.Textured("RagCloth", "rough_linen", 0.3f, new Color(0.62f, 0.6f, 0.53f), 0.05f);
            // A rag folded over once, not square.
            var rag = new GameObject("Rag");
            rag.transform.SetParent(_dyn, false);
            foreach (var (size, off, turn) in new[] { (new Vector3(0.17f, 0.006f, 0.19f), Vector3.zero, 0f), (new Vector3(0.168f, 0.006f, 0.182f), new Vector3(0.002f, 0.007f, 0.003f), 2.5f) })
                SliceKit.Piece("Fold", rag.transform, off, size, cloth).transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            rag.transform.position = new Vector3(5.5f, -1f, 4.7f);
            rag.SetActive(false);
            spot.Part = rag.transform;

            // 07's card, pushed out under the door.
            var badge = new GameObject("Pickup_Badge07").transform;
            badge.SetParent(_dyn, false);
            badge.SetPositionAndRotation(new Vector3(5.32f, 0.004f, 4.86f), Quaternion.Euler(0f, -14f, 0f));
            var card = Child(badge, "Card", Vector3.zero);
            SliceKit.Piece("Body", card, new Vector3(0f, 0.002f, 0f), new Vector3(0.086f, 0.003f, 0.055f), _enamel);
            SliceKit.Piece("Band", card, new Vector3(0f, 0.0038f, 0.019f), new Vector3(0.086f, 0.0012f, 0.016f), _redPaint);
            SliceKit.Piece("Photo", card, new Vector3(-0.026f, 0.0038f, -0.008f), new Vector3(0.022f, 0.0012f, 0.028f), _darkMetal);
            Label(card, "07", new Vector3(0.016f, 0.0046f, -0.008f), Quaternion.Euler(90f, 0f, 0f), 0.0036f, new Color(0.12f, 0.1f, 0.1f));
            var bb = badge.gameObject.AddComponent<BoxCollider>();
            bb.size = new Vector3(0.22f, 0.1f, 0.2f);
            bb.center = new Vector3(0f, 0.04f, 0f);
            bb.isTrigger = true;
            var pick = badge.gameObject.AddComponent<PickupInteractable>();
            pick.Item = ItemId.Badge07;
            pick.Prompt = "[E] 捡起来";
            pick.PersistId = "badge07";
            pick.Carried = card;
            pick.GripSize = 0.008f;
            When(badge.gameObject, false, true, true, "StainWiped");
        }

        // ------------------------------------------------------------------ dining room

        private static void FurnishDining()
        {
            var r = new GameObject("Dining").transform;
            r.SetParent(_props, false);
            var table = SliceKit.Prop("dining_table", r, new Vector3(11.0f, 0f, -5.9f), 90f, 0.88f);
            float top = TopOf(table);
            foreach (float z in new[] { -6.55f, -5.35f })
            {
                SliceKit.Prop("dining_chair_02", r, new Vector3(9.98f, 0f, z), 90f);
                SliceKit.Prop("dining_chair_02", r, new Vector3(12.02f, 0f, z), -90f);
            }
            // Laid for people who eat the way these do.
            var cloth = SliceKit.Textured("TableLinen", "rough_linen", 0.8f, new Color(0.72f, 0.68f, 0.58f), 0.05f);
            SliceKit.Piece("Runner", r, Vector3.zero, new Vector3(0.5f, 0.006f, 2.2f), cloth).transform.position = new Vector3(11f, top + 0.003f, -5.9f);
            foreach (var (x, z, yaw) in new[] { (10.5f, -6.55f, 90f), (10.5f, -5.35f, 90f), (11.5f, -6.55f, -90f), (11.5f, -5.35f, -90f) })
            {
                var setting = new GameObject("Setting").transform;
                setting.SetParent(r, false);
                setting.SetPositionAndRotation(new Vector3(x, top, z), Quaternion.Euler(0f, yaw, 0f));
                Round("Plate", setting, new Vector3(0f, 0.008f, 0f), 0.25f, 0.012f, _enamel);
                Round("Well", setting, new Vector3(0f, 0.0145f, 0f), 0.16f, 0.002f, _redPaint);
                SliceKit.Piece("Knife", setting, new Vector3(0.17f, 0.005f, 0f), new Vector3(0.018f, 0.006f, 0.2f), _darkMetal);
                SliceKit.Piece("Grip", setting, new Vector3(0.17f, 0.007f, -0.07f), new Vector3(0.022f, 0.012f, 0.09f), _furnitureWood);
                Round("Glass", setting, new Vector3(0.13f, 0.05f, 0.16f), 0.06f, 0.09f, SliceKit.Transparent("WineGlass", new Color(0.28f, 0.01f, 0.02f, 0.85f), 0.9f));
            }
            Set("brass_goblets", r, 11.0f, top, -5.1f, 20f, 0.8f);
            Set("brass_pot_01", r, 11.0f, top, -6.5f, 60f, 0.7f);
            var knife = Use("look_knife", r, new Vector3(11.4f, top + 0.05f, -5.55f), new Vector3(0.45f, 0.14f, 0.5f),
                "（餐刀的木柄上有一圈牙印，咬得很深。盘底那点红的，不是酱汁。）", "看看餐具");
            When(knife.gameObject, false, true, true);

            // Along the wall by the corridor: breakfast to go out, and the staff's tea.
            foreach (float z in new[] { -8.55f, -6.97f }) SliceKit.Prop("ClassicConsole_01", r, new Vector3(7.58f, 0f, z), 90f);
            float side = 0.95f;
            var morning = new GameObject("Dining_Morning").transform;
            morning.SetParent(_dyn, false);
            When(morning.gameObject, false, true, false);
            Breakfast("002", new Vector3(7.62f, side, -7.32f), 90f).SetParent(morning, true);
            Breakfast("005", new Vector3(7.62f, side, -6.62f), 90f).SetParent(morning, true);
            var cup = new GameObject("Tea").transform;
            cup.SetParent(morning, false);
            cup.position = new Vector3(7.68f, side, -8.1f);
            Round("Saucer", cup, new Vector3(0f, 0.005f, 0f), 0.15f, 0.008f, _enamel);
            Round("Cup", cup, new Vector3(0f, 0.05f, 0f), 0.085f, 0.08f, _enamel);
            var drink = Round("Drink", cup, new Vector3(0f, 0.0905f, 0f), 0.074f, 0.002f, SliceKit.Plain("TeaBrown", new Color(0.2f, 0.09f, 0.03f), 0.8f));
            Label(cup, "08", new Vector3(0.044f, 0.052f, 0f), Quaternion.Euler(0f, -90f, 0f), 0.0034f, new Color(0.55f, 0.04f, 0.03f));
            var tea = Use("tea", cup, cup.position + Vector3.up * 0.06f, new Vector3(0.2f, 0.18f, 0.2f), "（一只空杯，杯身上用红笔写着：08。）", "写着“08”的杯子");
            tea.Part = drink.transform;
            SliceKit.Prop("potted_plant_01", r, new Vector3(7.66f, 0f, -9.72f), 30f, 0.95f);
            Set("tea_set_01", r, 7.55f, side, -8.8f, 90f, 0.75f);

            // The "wine", by the crate.
            var lower = SliceKit.Prop("wooden_crate_02", r, new Vector3(13.45f, 0f, -9.72f), 4f, 0.95f);
            SliceKit.Prop("wooden_crate_02", r, new Vector3(13.5f, 0f, -9.02f), -7f, 0.95f);
            Set("wine_bottles_01", r, 13.45f, TopOf(lower), -9.72f, 8f);
            Use("look_wine", r, new Vector3(13.4f, 0.6f, -9.3f), new Vector3(1.3f, 0.9f, 1.5f), "（箱子上印着“红酒”。瓶塞是软木的，瓶口却结着一圈黑褐色的痂。）", "看看箱子");

            SliceKit.Prop("vintage_grandfather_clock_01", r, new Vector3(11.0f, 0f, -9.85f), 0f);
            SliceKit.Prop("GothicCabinet_01", r, new Vector3(9.62f, 0f, -2.1f), 180f);
            var radioTable = SliceKit.Prop("side_table_01", r, new Vector3(13.6f, 0f, -1.9f), 180f, 1.2f);
            Set("vintage_radio_transceiver", r, 13.6f, TopOf(radioTable), -1.9f, 205f);
            Hung("fancy_picture_frame_02", r, new Vector3(7.36f, 1.75f, -5.7f), Quaternion.Euler(0f, 90f, 0f));
            var chandelier = HangCeiling("Chandelier_01", r, 11f, -5.9f, 1f);
            // Its own light hangs among its arms and would print them, a metre wide, on the ceiling.
            foreach (var part in chandelier.GetComponentsInChildren<Renderer>()) part.shadowCastingMode = ShadowCastingMode.Off;
            When(chandelier, false, false, true);
            // The same one, burning.
            var lit = HangCeiling("Chandelier_01", r, 11f, -5.9f, 1f);
            lit.name = "Chandelier_Lit";
            When(lit, false, true, false);
            foreach (var part in lit.GetComponentsInChildren<Renderer>())
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                var mats = part.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].GetTexture("_BaseMap") != null) continue;
                    mats[i] = SliceKit.Emissive("ChandelierShade_On", new Color(0.9f, 0.78f, 0.6f), new Color(1f, 0.66f, 0.36f) * 1.9f);
                }
                part.sharedMaterials = mats;
            }
            foreach (float z in new[] { -8.5f, -5.8f, -3.1f }) Curtains(14.06f, z, -90f, 1.05f);
            foreach (float x in new[] { 9.6f, 12.4f }) Curtains(x, -10.06f, 0f, 1.05f);
            Wardrobe("Spot_DiningWardrobe", 8.05f, -1.8f, 180f, "餐柜");
        }

        /// <summary>A lamp hung so that the top of it meets the ceiling.</summary>
        private static GameObject HangCeiling(string id, Transform parent, float x, float z, float scale, float ceiling = H)
        {
            var go = SliceKit.Prop(id, parent, Vector3.zero, 0f, scale, false);
            float tall = SliceKit.WorldBounds(go).size.y;
            go.transform.position = new Vector3(x, ceiling - tall, z);
            return go;
        }

        // ------------------------------------------------------------------ treatment room

        private static void FurnishTreatment()
        {
            var r = new GameObject("Treatment").transform;
            r.SetParent(_props, false);
            // Two couches with straps, and a chair on wheels left facing the wall.
            foreach (float z in new[] { 1.1f, 3.4f })
            {
                var couch = SliceKit.Prop("old_bed_frame", r, new Vector3(13.0f, 0f, z), 90f);
                var pad = SliceKit.Piece("Pad", r, Vector3.zero, new Vector3(1.86f, 0.12f, 0.8f), _fabricWhite);
                pad.transform.position = new Vector3(13.0f, 0.52f, z);
                foreach (float x in new[] { 12.5f, 13.4f })
                    SliceKit.Piece("Strap", r, Vector3.zero, new Vector3(0.07f, 0.135f, 0.84f), SliceKit.Textured("StrapLeather", "leather_red_02", 0.4f, new Color(0.3f, 0.22f, 0.17f), 0.35f)).transform.position = new Vector3(x, 0.52f, z);
            }
            SliceKit.Prop("wheelchair_01", r, new Vector3(13.35f, 0f, -0.55f), 60f);
            var desk = SliceKit.Prop("metal_office_desk", r, new Vector3(10.3f, 0f, 4.62f), 180f);
            float top = TopOf(desk);
            SliceKit.Prop("metal_stool_01", r, new Vector3(9.35f, 0f, 3.72f), 10f);
            Set("vintage_microscope", r, 9.75f, top, 4.75f, 160f);
            Set("chemistry_set", r, 10.95f, top, 4.72f, 180f, 0.8f);
            SliceKit.Prop("drawer_cabinet", r, new Vector3(11.9f, 0f, 4.78f), 180f);
            var medTable = SliceKit.Prop("side_table_01", r, new Vector3(7.62f, 0f, 2.1f), 90f, 1.3f);
            float mt = TopOf(medTable);
            Wardrobe("Spot_TreatmentLocker", 7.62f, 4.55f, 90f, "药柜");

            // Eight staff cups in a row. One is upside down.
            for (int i = 0; i < 8; i++)
            {
                var cup = new GameObject("StaffCup").transform;
                cup.SetParent(r, false);
                cup.position = new Vector3(7.5f + (i / 4) * 0.2f, mt, 1.8f + (i % 4) * 0.19f);
                bool down = i == 6;
                Round("Cup", cup, new Vector3(0f, 0.04f, 0f), 0.08f, 0.08f, _enamel);
                if (!down) Round("Rim", cup, new Vector3(0f, 0.0805f, 0f), 0.068f, 0.002f, _cap);
                Label(cup, $"0{i + 1}", new Vector3(0.0415f, 0.042f, 0f), Quaternion.Euler(0f, -90f, down ? 180f : 0f), 0.0032f, new Color(0.55f, 0.04f, 0.03f));
            }
            Use("look_cups", r, new Vector3(7.62f, mt + 0.08f, 2.08f), new Vector3(0.5f, 0.2f, 0.85f), "（八只杯子，01 到 08。07 那只倒扣着。08 是湿的，刚洗过。）", "看看杯子");

            // The cold cabinet, its one shelf that still has anything on it.
            var fridge = new GameObject("ColdCabinet").transform;
            fridge.SetParent(r, false);
            fridge.SetPositionAndRotation(new Vector3(9.0f, 0f, -1.0f), Quaternion.identity);
            SliceKit.Piece("Back", fridge, new Vector3(0f, 0.85f, -0.24f), new Vector3(0.72f, 1.7f, 0.03f), _enamel);
            foreach (float s in new[] { -1f, 1f }) SliceKit.Piece("Side", fridge, new Vector3(s * 0.345f, 0.85f, 0f), new Vector3(0.03f, 1.7f, 0.5f), _enamel);
            foreach (float y in new[] { 0.06f, 0.62f, 1.06f, 1.685f }) SliceKit.Piece("Shelf", fridge, new Vector3(0f, y, 0f), new Vector3(0.66f, 0.03f, 0.48f), _enamel);
            SliceKit.Piece("Kick", fridge, new Vector3(0f, 0.02f, 0f), new Vector3(0.72f, 0.05f, 0.5f), _darkMetal);
            for (int i = 0; i < 7; i++)
                Round("Empty", fridge, new Vector3(-0.24f + i * 0.08f, 0.665f, -0.05f + (i % 2) * 0.07f), 0.028f, 0.06f, SliceKit.Transparent("VialEmpty", new Color(0.6f, 0.7f, 0.72f, 0.3f), 0.9f));
            var strip = SliceKit.Piece("Tube", fridge, new Vector3(0f, 1.64f, 0.1f), new Vector3(0.5f, 0.02f, 0.03f), SliceKit.Emissive("ColdTube", new Color(0.8f, 0.95f, 1f), new Color(1.6f, 2.6f, 3.2f)));
            strip.name = "Glow_Cold";
            SliceKit.Piece("Fascia", fridge, new Vector3(0f, 1.755f, 0.2f), new Vector3(0.72f, 0.13f, 0.03f), _enamel);
            Label(fridge, "药品冷柜", new Vector3(0f, 1.755f, 0.2165f), Quaternion.Euler(0f, 180f, 0f), 0.011f, new Color(0.55f, 0.04f, 0.03f));
            var cold = NewLight("ColdLight", fridge, Vector3.zero, LightType.Point, new Color(0.62f, 0.88f, 1f), 0.5f, 3.8f, false);
            cold.transform.localPosition = new Vector3(0f, 1.35f, 0.16f);
            var fb = fridge.gameObject.AddComponent<BoxCollider>();
            fb.center = new Vector3(0f, 0.85f, -0.06f);
            fb.size = new Vector3(0.72f, 1.7f, 0.36f);
            When(cold.gameObject, false, false, true);

            var vial = new GameObject("Pickup_Inhibitor").transform;
            vial.SetParent(_dyn, false);
            vial.position = new Vector3(9.04f, 1.076f, -0.82f);
            var glass = Child(vial, "Ampoule", Vector3.zero);
            Round("Glass", glass, new Vector3(0f, 0.04f, 0f), 0.03f, 0.08f, SliceKit.Transparent("Ampoule", new Color(0.95f, 0.55f, 0.12f, 0.8f), 0.95f));
            Round("Neck", glass, new Vector3(0f, 0.092f, 0f), 0.012f, 0.026f, _enamel);
            Round("Band", glass, new Vector3(0f, 0.05f, 0f), 0.0312f, 0.018f, _redPaint);
            var vb = vial.gameObject.AddComponent<BoxCollider>();
            vb.center = new Vector3(0f, 0.06f, 0.02f);
            vb.size = new Vector3(0.3f, 0.24f, 0.22f);
            var pick = vial.gameObject.AddComponent<PickupInteractable>();
            pick.Item = ItemId.Inhibitor;
            pick.Prompt = "[E] 最后一支抑制剂";
            pick.PersistId = "inhibitor";
            pick.Carried = glass;
            pick.GripSize = 0.05f;
            When(vial.gameObject, false, false, true);
            NavIgnore.Add(new UnityEngine.AI.NavMeshBuildMarkup { root = vial, ignoreFromBuild = true });

            const string title = "对照组剂量单　不得外传";
            const string body =
                "对象：留守员工。经夜班提神茶与员工餐给药，本人不知情。\n\n" +
                "01 至 06　已随前两批调离。\n\n" +
                "07　第三日 19:40 发作。转入 008 房，登记为“已退房”。\n\n" +
                "08　第四日入职顶班。第五日晨，茶一杯，已服。\n\n" +
                "备注：08 若在第六日 18:00 以前发作，请记下时刻，不必处置。\n\n" +
                "强效抑制剂余一支，留作撤离途中备用。\n\n" +
                "　　　　　　　　　　　　　　　　　疗程室";
            var size = new Vector2(0.21f, 0.2834f);
            var face = SliceFx.BakeNote("control_file", SliceFx.NoteStyle.Official, title, body, Report, out var back);
            var file = Paper("Note_ControlFile", new Vector3(10.32f, top, 4.42f), 172f, size, face, back).AddComponent<NoteInteractable>();
            file.NoteId = "control_file";
            file.Title = title;
            file.Body = body;
            file.Prompt = "[E] 拿起这张剂量单";
            file.Size = size;
            file.TakenAfterRead = true;
            file.PersistId = "control_file";
            When(file.gameObject, false, false, true);

            var med = SliceKit.Prop("medical_box", _dyn, new Vector3(11.9f, TopOf(r.Find("Prop_drawer_cabinet").gameObject), 4.7f), 170f);
            med.name = "Pickup_Medkit2";
            var kit = med.AddComponent<PickupInteractable>();
            kit.GripSize = SliceKit.WorldBounds(med).size.y;
            kit.Item = ItemId.Medkit;
            kit.Prompt = "[E] 拿走医疗包";
            kit.PersistId = "medkit_treatment";
            When(med, false, false, true);
            NavIgnore.Add(new UnityEngine.AI.NavMeshBuildMarkup { root = med.transform, ignoreFromBuild = true });

            // The lock: a steel box on the corridor side, a red lamp in it that means "shut".
            var lockBox = new GameObject("MagLock").transform;
            lockBox.SetParent(_dyn, false);
            lockBox.position = new Vector3(7.08f, 1.45f, 0.92f);
            SliceKit.Piece("Box", lockBox, Vector3.zero, new Vector3(0.04f, 0.16f, 0.1f), _darkMetal);
            var lamp = new GameObject("LockLamp").transform;
            lamp.SetParent(lockBox, false);
            var red = Round("Lens", lamp, new Vector3(-0.024f, 0.03f, 0f), 0.026f, 0.014f, SliceKit.Emissive("LockRed", new Color(0.5f, 0.03f, 0.02f), new Color(5f, 0.25f, 0.15f)));
            red.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var rl = NewLight("RedLight", lamp, Vector3.zero, LightType.Point, new Color(1f, 0.12f, 0.06f), 0.7f, 1.5f, false);
            rl.transform.localPosition = new Vector3(-0.12f, 0.03f, 0f);
        }

        // ------------------------------------------------------------------ the service floor

        private static void FurnishBelow()
        {
            var r = new GameObject("Below").transform;
            r.SetParent(_props, false);
            float y = Below;

            // ---- pipes along the corridor, and bulbs in cages
            void Pipe(float z, float py, float d, Material mat)
            {
                var p = Round("Pipe", r, Vector3.zero, d, 14.2f, mat);
                p.transform.position = new Vector3(0f, py, z);
                p.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            }
            Pipe(-3.3f, -0.68f, 0.14f, _iron);
            Pipe(-3.5f, -0.64f, 0.08f, SliceKit.Plain("PipeCopper", new Color(0.36f, 0.2f, 0.12f), 0.45f, 0.8f));
            Pipe(-4.95f, -0.7f, 0.2f, _greenPaint);
            for (int i = 0; i < 6; i++)
                SliceKit.Piece("Hanger", r, Vector3.zero, new Vector3(0.03f, 0.04f, 2.0f), _iron).transform.position = new Vector3(-6f + i * 2.4f, -0.53f, -4.1f);
            SliceKit.Prop("trashbag", r, new Vector3(-6.7f, y, -4.6f), 20f);
            SliceKit.Prop("metal_trash_can", r, new Vector3(-6.75f, y, -3.9f), 0f);
            SliceKit.Prop("hand_truck", r, new Vector3(6.75f, y, -4.75f), -90f);
            HideAt(HideCrate("Spot_BelowCrate", 3.4f, -4.75f, 0f));

            // ---- tools
            SliceKit.Prop("worn_metal_rack", r, new Vector3(-6.75f, y, -1.6f), 90f);
            SliceKit.Prop("worn_metal_rack", r, new Vector3(-6.75f, y, -0.5f), 90f);
            SliceKit.Prop("metal_tool_chest", r, new Vector3(-6.6f, y, 1.2f), 90f);
            HideAt(Wardrobe("Spot_ToolLocker", -5.9f, 2.58f, 180f, "工具柜"));
            var bench = SliceKit.Prop("metal_office_desk", r, new Vector3(-3.6f, y, 2.5f), 180f);
            float bt = TopOf(bench);
            SliceKit.Prop("tool_cart", r, new Vector3(-5.45f, y, -2.45f), 0f, 0.85f);
            Set("retro_multimeter", r, -4.2f, bt, 2.55f, 200f);
            Set("small_plastic_torch", r, -3.95f, bt, 2.35f, 70f);
            // The board over the bench, with a nail for each thing on the list.
            SliceKit.Piece("Board", r, Vector3.zero, new Vector3(1.9f, 0.95f, 0.03f), SliceKit.Textured("PegBoard", "wood_floor_worn", 1.4f, new Color(0.5f, 0.5f, 0.42f), 0.12f)).transform.position = new Vector3(-3.6f, y + 1.62f, 2.87f);
            Hung("pipe_wrench", r, new Vector3(-4.3f, y + 1.6f, 2.82f), Quaternion.Euler(0f, 0f, 4f));
            Hung("adjustable_wrench", r, new Vector3(-4.05f, y + 1.68f, 2.83f), Quaternion.Euler(0f, 0f, -3f));
            Hung("cross_pein_hammer", r, new Vector3(-3.78f, y + 1.64f, 2.82f), Quaternion.Euler(0f, 0f, 2f));
            Hung("screwdriver", r, new Vector3(-3.56f, y + 1.7f, 2.83f), Quaternion.Euler(0f, 0f, 0f));
            SliceKit.Piece("Nail", r, Vector3.zero, new Vector3(0.012f, 0.012f, 0.05f), _iron).transform.position = new Vector3(-3.0f, y + 1.9f, 2.84f);

            var bar = Hung("crowbar_01", _dyn, new Vector3(-3.0f, y + 1.62f, 2.81f), Quaternion.Euler(0f, 90f, 5f));
            bar.name = "Crowbar_OnNail";
            When(bar, true, true, true, "Tool:None");
            var take = Use("crowbar", _dyn, new Vector3(-3.0f, y + 1.62f, 2.76f), new Vector3(0.24f, 0.7f, 0.2f));
            take.Part = bar.transform;
            When(take.gameObject, false, false, true, "Tool:None");
            var fake = Round("Pipe_OnNail", _dyn, Vector3.zero, 0.03f, 0.52f, _iron);
            fake.transform.position = new Vector3(-3.0f, y + 1.64f, 2.82f);
            fake.transform.rotation = Quaternion.Euler(0f, 0f, 4f);
            When(fake, false, true, true, "Tool:Stashed");

            var list = Hung("clipboard", r, new Vector3(-2.35f, y + 1.45f, 2.86f), Quaternion.LookRotation(Vector3.up, Vector3.back));
            SliceKit.Piece("Sheet", r, Vector3.zero, new Vector3(0.19f, 0.24f, 0.002f), _paper).transform.position = new Vector3(-2.35f, y + 1.42f, 2.838f);
            var inv = Use("inventory", _dyn, new Vector3(-2.35f, y + 1.45f, 2.8f), new Vector3(0.34f, 0.44f, 0.2f), "（工具清点表。每一行后面都签着“07”，签到第三日为止。）", "清点表");
            When(inv.gameObject, false, true, true);

            // ---- the way up into the linen room: an iron ladder and a plate in the ceiling
            var ladder = new GameObject("Ladder").transform;
            ladder.SetParent(r, false);
            ladder.position = new Vector3(-1.2f, y, 1.5f);
            foreach (float s in new[] { -0.2f, 0.2f }) Round("Rail", ladder, new Vector3(0f, 1.38f, s), 0.035f, 2.75f, _iron);
            for (int i = 0; i < 9; i++)
            {
                var rung = Round("Rung", ladder, new Vector3(0f, 0.25f + i * 0.29f, 0f), 0.026f, 0.4f, _iron);
                rung.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            SliceKit.Piece("Plate", r, Vector3.zero, new Vector3(0.82f, 0.03f, 0.82f), _darkMetal).transform.position = new Vector3(-1.5f, -0.47f, 1.5f);
            var up = Use("hatch_up", _dyn, new Vector3(-1.25f, y + 1.35f, 1.5f), new Vector3(0.3f, 2.4f, 0.6f), "（梯子顶上有一块铁盖板，从这边挂着锁。上面应该是布草间。）", "梯子");
            up.Grip = Child(up.transform, "Grip", new Vector3(-0.05f, 0.45f, 0f));
            When(up.gameObject, false, true, true);
            Mark("Mark_HatchBottom", -1.95f, 1.5f, Below, 270f);

            // Its other side, in the linen room's floor.
            var hatch = new GameObject("Hatch").transform;
            hatch.SetParent(_props, false);
            hatch.position = new Vector3(-1.35f, 0f, 1.35f);
            SliceKit.Piece("Frame", hatch, new Vector3(0f, 0.006f, 0f), new Vector3(0.88f, 0.012f, 0.88f), _iron);
            SliceKit.Piece("Lid", hatch, new Vector3(0f, 0.014f, 0f), new Vector3(0.8f, 0.012f, 0.8f), _darkMetal);
            SliceKit.Piece("Ring", hatch, new Vector3(0.26f, 0.026f, 0f), new Vector3(0.03f, 0.014f, 0.12f), _brass);
            var down = Use("hatch_down", _dyn, new Vector3(-1.35f, 0.05f, 1.35f), new Vector3(0.8f, 0.12f, 0.8f), "（地上的铁盖板。从底下锁着。）", "地上的盖板");
            Mark("Mark_HatchTop", -2.2f, 1.35f, 0f, 300f);

            // ---- under the stairs: the grating, and for those who thought ahead, what is behind it
            var grate = new GameObject("Grate").transform;
            grate.SetParent(r, false);
            grate.position = new Vector3(-1.35f, y + 0.42f, StairTop + 0.012f);
            SliceKit.Piece("Hole", grate, Vector3.zero, new Vector3(0.7f, 0.5f, 0.01f), _cap);
            for (int i = 0; i < 8; i++)
            {
                var slat = SliceKit.Piece("Slat", grate, new Vector3(0f, -0.21f + i * 0.06f, 0.012f), new Vector3(0.68f, 0.036f, 0.006f), _iron);
                slat.transform.localRotation = Quaternion.Euler(28f, 0f, 0f);
            }
            var hidden = Hung("crowbar_01", _dyn, new Vector3(-1.2f, y + 0.36f, StairTop + 0.05f), Quaternion.Euler(0f, 90f, 74f));
            hidden.name = "Crowbar_Hidden";
            When(hidden, false, false, true, "Tool:Stashed");
            var stash = Use("stash", _dyn, new Vector3(-1.3f, y + 0.4f, StairTop + 0.1f), new Vector3(0.8f, 0.6f, 0.24f));
            stash.Part = hidden.transform;
            When(stash.gameObject, false, false, true, "Tool:Stashed");

            // ---- power: circuit two is the second from the left
            var panel = SliceKit.Prop("utility_box_02", r, new Vector3(1.2f, y + 0.75f, 2.72f), 180f, 0.95f, false);
            for (int i = 0; i < 6; i++)
            {
                SliceKit.Piece("Switch", r, Vector3.zero, new Vector3(0.05f, 0.1f, 0.05f), i == 1 ? _redPaint : _darkMetal).transform.position = new Vector3(0.85f + i * 0.14f, y + 1.38f, 2.49f);
                SliceKit.Piece("Tag", r, Vector3.zero, new Vector3(0.07f, 0.035f, 0.004f), _paper).transform.position = new Vector3(0.85f + i * 0.14f, y + 1.26f, 2.492f);
            }
            SliceKit.Prop("power_box_01", r, new Vector3(0.1f, y + 1.1f, 2.72f), 180f, 1f, false);
            SliceKit.Prop("utility_box_01", r, new Vector3(2.5f, y, 2.7f), 180f);
            SliceKit.Prop("portable_generator", r, new Vector3(2.75f, y, 0.7f), 250f);
            SliceKit.Prop("cardboard_box_01", r, new Vector3(-0.5f, y, 2.55f), 12f);
            foreach (float cx in new[] { 0.95f, 1.15f, 1.35f, 1.55f })
            {
                var cable = Round("Conduit", r, Vector3.zero, 0.035f, 1.0f, _iron);
                cable.transform.position = new Vector3(cx, y + 2.3f, 2.86f);
            }
            var brk = Use("breaker", _dyn, new Vector3(1.2f, y + 1.35f, 2.5f), new Vector3(0.95f, 0.6f, 0.2f), "（六个闸，标签都磨掉了。不知道哪一路管哪里，不敢乱动。）", "配电箱");
            brk.Grip = Child(brk.transform, "Grip", new Vector3(-0.21f, 0.03f, -0.05f));
            Mark("Mark_Breaker", 1.2f, 1.75f, Below, 0f);

            // ---- stores, and the goods lift
            var lift = new GameObject("GoodsLift").transform;
            lift.SetParent(r, false);
            lift.position = new Vector3(7.08f, y, 0.4f);
            SliceKit.Piece("Frame", lift, new Vector3(0f, 2.13f, 0f), new Vector3(0.14f, 0.16f, 2.36f), _iron);
            foreach (float s in new[] { -1f, 1f }) SliceKit.Piece("Frame", lift, new Vector3(0f, 1.03f, s * 1.11f), new Vector3(0.14f, 2.06f, 0.14f), _iron);
            var slatPaint = SliceKit.Textured("ShutterSlat", "concrete_wall_008", 0.9f, new Color(0.42f, 0.46f, 0.43f), 0.4f);
            for (int i = 0; i < 20; i++)
            {
                var slat = SliceKit.Piece("Slat", lift, new Vector3(0.02f, 0.06f + i * 0.1f, 0f), new Vector3(0.03f, 0.096f, 2.1f), slatPaint);
                slat.transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
            }
            SliceKit.Piece("Handle", lift, new Vector3(-0.04f, 0.42f, 0f), new Vector3(0.03f, 0.03f, 0.34f), _iron);
            SliceKit.Piece("Panel", lift, new Vector3(-0.01f, 1.3f, -1.42f), new Vector3(0.05f, 0.24f, 0.13f), _darkMetal);
            for (int i = 0; i < 2; i++) SliceKit.Piece("Button", lift, new Vector3(-0.04f, 1.35f - i * 0.09f, -1.42f), new Vector3(0.015f, 0.04f, 0.04f), i == 0 ? _greenPaint : _redPaint);
            var shaft = lift.gameObject.AddComponent<BoxCollider>();
            shaft.center = new Vector3(0f, 1.1f, -0.1f);
            shaft.size = new Vector3(0.14f, 2.2f, 2.9f);
            Inspect(lift.gameObject, "（货梯。闸门拉死了，井道里吹上来一股冷风。电机上缺了东西。）", "货梯");
            SliceKit.Prop("wooden_crate_01", r, new Vector3(4.1f, y, 2.4f), 8f);
            SliceKit.Prop("wooden_crate_02", r, new Vector3(5.0f, y, 2.5f), -6f);
            SliceKit.Prop("worn_metal_rack", r, new Vector3(6.2f, y, 2.62f), 180f);
            SliceKit.Prop("vintage_suitcase", r, new Vector3(4.0f, y, 1.1f), 60f, 0.42f);
            Inspect(r.GetChild(r.childCount - 1).gameObject, "（旅行箱，行李牌上写着：员工 07。收拾得很整齐，没来得及拿走。）", "行李箱");
            HideAt(HideCrate("Spot_StoresCrate", 6.4f, -2.4f, 0f));

            // ---- the kettle in the pantry
            var counter = GameObject.Find("Prop_WoodenTable_01");
            var kettle = Set("vintage_electric_kettle", _props, 5.35f, TopOf(counter), -7.45f, 210f);
            var ku = Use("kettle", _dyn, SliceKit.WorldBounds(kettle).center, new Vector3(0.36f, 0.34f, 0.32f), "（电水壶。插上也就是烧水。）", "电水壶");

            var held = Hung("crowbar_01", _dyn, new Vector3(0f, -8f, 0f), Quaternion.identity);
            // As the hand wants it: the bar along +Y from its own foot.
            var view = new GameObject("CrowbarInHand").transform;
            view.SetParent(_dyn, false);
            view.position = new Vector3(0f, -8f - SliceKit.WorldBounds(held).size.y * 0.5f, 0f);
            held.transform.SetParent(view, true);
            view.gameObject.SetActive(false);
            _crowbarView = view;
        }

        private static Transform _crowbarView;

        /// <summary>The box-built hiding places know nothing of floors; put this one on the service floor.</summary>
        private static void HideAt(HidingSpot spot)
        {
            spot.transform.position += Vector3.up * Below;
            foreach (string part in new[] { "_Doors", "_Lid" })
            {
                var t = _dyn.Find(spot.name + part);
                if (t != null) t.position += Vector3.up * Below;
            }
        }

        private static void Mark(string name, float x, float z, float y, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_marks, false);
            t.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
        }
    }
}
