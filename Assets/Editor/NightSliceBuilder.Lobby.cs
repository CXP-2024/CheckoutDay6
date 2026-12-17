using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// The floor with the way out, and the two ways up to it.
    ///
    /// The house stands on a slope: the road comes in at the top of it, so the front hall lies
    /// over the guests' corridor. Plan (metres, +X east, +Z north, floor at +3.2):
    ///   stairs come up at      x -2.3 .. 2.3, z -6.5
    ///   back hall              x -7.2 .. 7.2, z -5.2 .. -3, the goods lift at its west end
    ///   lounge                 x -7.2 .. -3,  z -3 .. 1.6, open to the hall
    ///   front desk             x -3 .. 3,     z -3 .. 1.6, its counter along the hall
    ///   butler's office        x 3 .. 7.2,    z -3 .. 3.8, a door at either end
    ///   hall                   up to z 10.2, the front door in the middle of the north wall
    /// The lounge, the desk and the office are three ways between the back hall and the front.
    /// </summary>
    public static partial class NightSliceBuilder
    {
        private const float Above = 3.2f, HallH = 3.2f, LiftZ = -4.1f;
        private static Finish _fLobby, _fOffice;

        private static Opening ArchAt(float s, float w, float top) => new Opening { S = s, W = w, Top = top };

        /// <summary>Where the goods lift comes through the west wall, the same on every floor.</summary>
        private static Opening LiftAt(float s) => new Opening { S = s, W = 1.44f, Top = 2.15f };

        private static void BuildHallShell()
        {
            var wallpaper = SliceKit.Textured("Wall_Lobby", "beige_wall_001", 2.4f, new Color(0.62f, 0.66f, 0.53f), 0.14f);
            var panel = SliceKit.Textured("Wainscot_Lobby", "dark_paneled_wood", 1.5f, new Color(0.62f, 0.47f, 0.38f), 0.4f);
            var office = SliceKit.Textured("Wall_Office", "painted_plaster_wall", 2.4f, new Color(0.45f, 0.5f, 0.42f), 0.16f);
            _fLobby = new Finish { Wall = wallpaper, Wainscot = panel, WainscotH = 1.25f, Trim = _trimWood, Baseboard = true, Crown = true };
            _fOffice = new Finish { Wall = office, Wainscot = panel, WainscotH = 1.0f, Trim = _trimWood, Baseboard = true, Crown = true };
            Finish N = _fNone, L = _fLobby, O = _fOffice, R = _fStair;
            var marble = SliceKit.Textured("Floor_Marble", "marble_tiles", 2.4f, new Color(0.62f, 0.6f, 0.55f), 0.62f);
            var carpet = SliceKit.Textured("Floor_HallCarpet", "dirty_carpet", 2.0f, new Color(0.36f, 0.42f, 0.36f), 0.06f);
            var parquet = SliceKit.Textured("Floor_Office", "herringbone_parquet", 1.6f, new Color(0.55f, 0.42f, 0.33f), 0.45f);
            var ceiling = SliceKit.Textured("Ceiling", "ceiling_interior", 2.5f, new Color(0.85f, 0.85f, 0.8f), 0.06f);

            void Floor(string name, float x0, float x1, float z0, float z1, Material mat) =>
                Plain(name, x0, x1, z0, z1, Above - 0.14f, Above, mat).AddComponent<SoundBlocker>().Transmission = 0.18f;
            Floor("Floor_Corridor_BackHall", -7.2f, 7.2f, -5.2f, -3f, carpet);
            Floor("Floor_Corridor_Lounge", -7.2f, -3f, -3f, 1.6f, carpet);
            Floor("Floor_Desk", -3f, 3f, -3f, 1.6f, parquet);
            Floor("Floor_Office", 3f, 7.2f, -3f, 3.8f, parquet);
            Floor("Floor_Lobby_A", -7.2f, 3f, 1.6f, 10.2f, marble);
            Floor("Floor_Lobby_B", 3f, 7.2f, 3.8f, 10.2f, marble);

            _level = Above;
            _h = HallH;
            Wall(-7.2f, -5.2f, -7.2f, 10.2f, N, L, true, false, LiftAt(1.1f), WindowAt(4.0f), WindowAt(7.0f), WindowAt(10.6f), WindowAt(13.4f));
            Wall(-7.2f, 10.2f, 7.2f, 10.2f, N, L, true, true, WindowAt(1.8f), WindowAt(4.2f), ArchAt(7.2f, 2.0f, 2.36f), WindowAt(10.2f), WindowAt(12.6f));
            Wall(7.2f, -5.2f, 7.2f, -3f, L, N, true, false);
            Wall(7.2f, -3f, 7.2f, 3.8f, O, N, false, false, WindowAt(3.6f));
            Wall(7.2f, 3.8f, 7.2f, 10.2f, L, N, false, false);
            Wall(-7.2f, -5.2f, -2.4f, -5.2f, L, N, false, false);
            Wall(-2.4f, -5.2f, 2.4f, -5.2f, L, R, false, false, ArchAt(2.4f, 2.6f, 2.4f));
            Wall(2.4f, -5.2f, 7.2f, -5.2f, L, N, false, false);
            // The stairwell, up here.
            Wall(-2.4f, -10.2f, -2.4f, -5.2f, N, R, true, false);
            Wall(2.4f, -10.2f, 2.4f, -5.2f, R, N, true, false);
            Wall(-2.4f, -10.2f, 2.4f, -10.2f, R, N, false, false);
            // Inside.
            Wall(-7.2f, -3f, -3f, -3f, L, L, false, false, ArchAt(2.1f, 1.7f, 2.4f));
            Wall(-3f, -3f, 3f, -3f, L, L, false, false, DoorAt(1.4f));
            Wall(3f, -3f, 7.2f, -3f, O, L, false, false, DoorAt(2.6f));
            Wall(-3f, -3f, -3f, 1.6f, L, L, true, false);
            Wall(3f, -3f, 3f, 1.6f, L, O, true, false);
            Wall(3f, 1.6f, 3f, 3.8f, L, O, false, true);
            Wall(3f, 3.8f, 7.2f, 3.8f, L, O, false, false, DoorAt(1.3f));
            _level = 0f;
            _h = H;

            var roof = GameObject.Find("Ceiling").transform;
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 8; j++)
                {
                    // South of the back hall only the stairs go up this far.
                    if (j < 2 && i != 2 && i != 3) continue;
                    Slab($"CeilingHall_{i}_{j}", Mathf.Lerp(-7.4f, 7.4f, i / 6f), Mathf.Lerp(-7.4f, 7.4f, (i + 1) / 6f),
                        Mathf.Lerp(-10.4f, 10.4f, j / 8f), Mathf.Lerp(-10.4f, 10.4f, (j + 1) / 8f), Above + HallH, Above + HallH + 0.25f, ceiling, false, roof);
                }
            foreach (var (x, z, w) in new[] { (0f, -5.2f, 2.6f), (-5.1f, -3f, 1.7f) })
            {
                var a = new GameObject("Arch").transform;
                a.SetParent(_geo, false);
                a.position = new Vector3(x, Above, z);
                foreach (float s in new[] { -1f, 1f })
                    SliceKit.Piece("Jamb", a, new Vector3(s * (w * 0.5f + 0.02f), 1.2f, 0f), new Vector3(0.1f, 2.4f, T + 0.09f), _trimWood);
                SliceKit.Piece("Head", a, new Vector3(0f, 2.42f, 0f), new Vector3(w + 0.14f, 0.12f, T + 0.09f), _trimWood);
            }
            BuildPorch();
        }

        // ------------------------------------------------------------------ stairs

        /// <summary>The second half of the stair: round the spine, on up, and out into the back hall.</summary>
        private static void BuildUpperStairs(Material wallMat)
        {
            Slab("Stair_MidUp", -2.3f, 2.3f, -10.1f, StairMid, StairRise - 0.2f, StairRise, _stairStone);
            Flight("Stair_D", -StairX, -Spine, StairMid, StairRise, StairTop, Above);
            Slab("Stair_Top", -2.3f, 2.3f, StairTop, -5.2f, H, Above, _stairStone);
            // The spine stops at the height of a parapet, with a rail along the top of it.
            var spine = Plain("Stair_Spine", -Spine, Spine, StairMid, StairTop, Below, Above + 0.96f, wallMat);
            spine.AddComponent<SoundBlocker>().Transmission = 0.6f;
            Plain("Stair_SpineCap", -Spine - 0.03f, Spine + 0.03f, StairMid - 0.02f, StairTop + 0.02f, Above + 0.96f, Above + 1.02f, _furnitureWood);
            Plain("Band1_W", -2.5f, -2.3f, -10.3f, -5.1f, H - 0.02f, Above + 0.001f, wallMat);
            Plain("Band1_E", 2.3f, 2.5f, -10.3f, -5.1f, H - 0.02f, Above + 0.001f, wallMat);
            Plain("Band1_S", -2.3f, 2.3f, -10.3f, -10.1f, H - 0.02f, Above + 0.001f, wallMat);
            // Over the flight that comes up from below: a rail to look over, and not to fall past.
            var rail = new GameObject("Balustrade").transform;
            rail.SetParent(_geo, false);
            rail.position = new Vector3((Spine + StairX) * 0.5f, Above, StairTop - 0.03f);
            float w = StairX - Spine;
            SliceKit.Piece("Top", rail, new Vector3(0f, 0.98f, 0f), new Vector3(w, 0.06f, 0.07f), _furnitureWood);
            SliceKit.Piece("Foot", rail, new Vector3(0f, 0.1f, 0f), new Vector3(w, 0.03f, 0.03f), _iron);
            for (int i = 0; i < 16; i++) Round("Bar", rail, new Vector3(-w * 0.5f + (i + 0.5f) * w / 16f, 0.49f, 0f), 0.018f, 0.96f, _iron);
            var rb = rail.gameObject.AddComponent<BoxCollider>();
            rb.center = new Vector3(0f, 0.5f, 0f);
            rb.size = new Vector3(w, 1.0f, 0.06f);
        }

        /// <summary>
        /// The barred gate across the flight that goes up: half of it fixed, half of it a leaf on
        /// the east wall. A chain holds the two together on the nights it is shut.
        /// </summary>
        private static void BuildStairGate()
        {
            const float z = StairTop + 0.06f, leafW = 1.06f, tall = 2.36f;
            // Off the wall by a post's width, so that it opens square without meeting the handrail.
            const float post = 0.14f;
            float split = StairX - post - leafW - 0.02f, fixedW = split - Spine;
            var still = new GameObject("Gate_Fixed").transform;
            still.SetParent(_geo, false);
            still.position = new Vector3((Spine + split) * 0.5f, 0f, z);
            void Bars(Transform at, float middle, float width, int n)
            {
                foreach (float y in new[] { 0.12f, 1.1f, 2.32f }) SliceKit.Piece("Bar", at, new Vector3(middle, y, 0f), new Vector3(width, 0.045f, 0.04f), _iron);
                for (int i = 0; i < n; i++)
                    Round("Upright", at, new Vector3(middle - width * 0.5f + 0.015f + i * (width - 0.03f) / (n - 1f), tall * 0.5f, 0f), 0.03f, tall, _iron);
            }
            Bars(still, 0f, fixedW, 8);
            SliceKit.Piece("Post", still, new Vector3(StairX - post * 0.5f - still.position.x, tall * 0.5f, 0f), new Vector3(post - 0.02f, tall, 0.05f), _iron, true);
            var fb = still.gameObject.AddComponent<BoxCollider>();
            fb.center = new Vector3(0f, 1.2f, 0f);
            fb.size = new Vector3(fixedW, 2.4f, 0.08f);

            var root = new GameObject("Door_Gate").transform;
            root.SetParent(_doors, false);
            // Turned round, so that its hinge side is the east wall.
            root.SetPositionAndRotation(new Vector3(StairX - post - leafW * 0.5f, 0f, z), Quaternion.Euler(0f, 180f, 0f));
            var hinge = Child(root, "Hinge", new Vector3(-leafW * 0.5f, 0f, 0f));
            var leaf = Child(hinge, "Leaf", new Vector3(leafW * 0.5f, tall * 0.5f, 0f));
            leaf.gameObject.AddComponent<BoxCollider>().size = new Vector3(leafW, tall, 0.05f);
            Bars(hinge, leafW * 0.5f, leafW - 0.02f, 8);
            foreach (float y in new[] { 0.35f, 2.0f }) Round("Knuckle", hinge, new Vector3(0f, y, 0f), 0.05f, 0.14f, _iron);
            SliceKit.Piece("LockCase", hinge, new Vector3(leafW - 0.09f, 1.1f, 0f), new Vector3(0.13f, 0.2f, 0.055f), _iron);
            var near = Child(hinge, "Hand", new Vector3(leafW - 0.1f, 1.04f, 0.05f));
            var far = Child(hinge, "Hand", new Vector3(leafW - 0.1f, 1.04f, -0.05f));

            // The chain goes with the leaf when it goes. It hangs on the landing's side, which is -Z here.
            GameObject Chain(string name)
            {
                var c = Child(hinge, name, new Vector3(leafW - 0.01f, 1.32f, -0.015f));
                Made("brassware", "Padlock", c, new Vector3(0.01f, -0.16f, -0.045f), Quaternion.Euler(0f, 180f, 4f), null, "Lock");
                for (int i = 0; i < 9; i++)
                {
                    var at = new Vector3((i - 4) * 0.043f, -Mathf.Sin(i / 8f * Mathf.PI) * 0.085f, -0.035f);
                    Made("brassware", "ChainLink", c, at, Quaternion.Euler(0f, 0f, 90f + (i - 4) * 13f) * Quaternion.Euler(0f, i % 2 * 90f, 0f), null, "Link");
                }
                return c.gameObject;
            }
            When(Chain("ChainOld"), true, true, true, "", false, false);
            When(Chain("ChainNew"), false, false, false, "FinaleLockdown&!GateForced", false, true);

            var door = root.gameObject.AddComponent<DoorInteractable>();
            door.DoorName = "楼梯的铁门";
            door.HingePivot = hinge;
            door.Levers = new[] { near, far };
            door.Width = leafW;
            door.OpenAngle = 88f;
            door.SwingOnly = 1;
            door.EnemyHasKey = true;
            door.Sturdy = true;
            door.Lock = DoorLock.Sealed;
            door.SealedMessage = "（铁门上缠着链子。上面是门厅，再往外就是大门。隔着栏杆，能听见风。）";
            door.OpenNoise = 9f;
            NavIgnore.Add(new NavMeshBuildMarkup { root = root, ignoreFromBuild = true });
        }

        // ------------------------------------------------------------------ the goods lift

        private static void BuildLift()
        {
            var root = new GameObject("GoodsLift").transform;
            root.SetParent(_dyn, false);
            var lift = root.gameObject.AddComponent<GoodsLift>();
            lift.NeedleAngles = new[] { -60f, 0f, 60f };
            var floors = new List<GoodsLift.Landing>();
            foreach (var (n, y, name) in new[] { (0, Below, "地下勤务层"), (1, 0f, "客房层"), (2, Above, "一楼门厅") })
            {
                // Local +Z looks out onto the landing; the wall's inner face is local z 0.
                var at = new GameObject("Landing_" + n).transform;
                at.SetParent(root, false);
                at.SetPositionAndRotation(new Vector3(-7.1f, y, LiftZ), Quaternion.Euler(0f, 90f, 0f));
                Made("lift", "LiftFrame", at, Vector3.zero);
                var needle = Made("lift", "LiftNeedle", at, new Vector3(0f, 2.29f, 0f)).transform;
                Transform Leaf(string leafName, float x)
                {
                    var l = Child(at, leafName, new Vector3(x, 0f, -0.055f));
                    Made("lift", "LiftPanelDoor", l, Vector3.zero);
                    var c = l.gameObject.AddComponent<BoxCollider>();
                    c.center = new Vector3(0f, 1.075f, -0.015f);
                    c.size = new Vector3(0.72f, 2.15f, 0.05f);
                    l.gameObject.AddComponent<SoundBlocker>().Transmission = 0.5f;
                    return l;
                }
                Transform a = Leaf("LeafA", -0.357f), b = Leaf("LeafB", 0.357f);
                var button = new Vector3(-0.9f, 1.46f, 0.024f);
                SliceKit.Piece("CallPlate", at, button + Vector3.back * 0.004f, new Vector3(0.09f, 0.13f, 0.012f), _brass);
                Made("lift", "CabButton", at, button + Vector3.forward * 0.002f);
                var call = Use("lift_call_" + n, at, at.TransformPoint(button + Vector3.forward * 0.04f), new Vector3(0.32f, 0.34f, 0.2f), "（按下去，没有反应。货梯的保险丝烧断了。）", "货梯的按钮");
                call.Grip = Child(call.transform, "Grip", new Vector3(0f, 0f, -0.01f));

                // The cabin behind.
                var cab = Child(at, "Cabin", new Vector3(0f, 0f, -0.2f));
                Made("lift", "LiftCab", cab, Vector3.zero);
                void Solid(Vector3 centre, Vector3 size)
                {
                    var c = cab.gameObject.AddComponent<BoxCollider>();
                    c.center = centre;
                    c.size = size;
                }
                Solid(new Vector3(0f, -0.06f, -0.72f), new Vector3(1.8f, 0.12f, 1.95f));
                Solid(new Vector3(0.9f, 1.1f, -0.82f), new Vector3(0.1f, 2.3f, 1.64f));
                Solid(new Vector3(-0.9f, 1.1f, -0.82f), new Vector3(0.1f, 2.3f, 1.64f));
                Solid(new Vector3(0f, 1.1f, -1.66f), new Vector3(1.8f, 2.3f, 0.1f));
                Solid(new Vector3(0f, 2.28f, -0.82f), new Vector3(1.8f, 0.1f, 1.64f));
                foreach (float s in new[] { -1f, 1f }) Solid(new Vector3(s * 0.79f, 1.1f, -0.03f), new Vector3(0.18f, 2.3f, 0.06f));
                // On the wall of the cabin, at the height of a hand: the three floors.
                var plate = Child(cab, "Plate", new Vector3(-0.845f, 1.25f, -0.42f));
                plate.localRotation = Quaternion.Euler(0f, 90f, 0f);
                Made("lift", "CabPlate", plate, Vector3.zero);
                for (int k = 0; k < 3; k++)
                {
                    int floor = 2 - k;
                    var knob = new Vector3(-0.020f, 0.115f - 0.115f * k, 0.012f);
                    Made("lift", "CabButton", plate, knob);
                    Label(plate, floor == 0 ? "−1" : floor == 1 ? "0" : "1", new Vector3(0.032f, knob.y, 0.0215f), Quaternion.Euler(0f, 180f, 0f), 0.0048f, new Color(0.16f, 0.1f, 0.05f));
                    var go = Use("lift_go_" + floor, plate, plate.TransformPoint(knob + new Vector3(0f, 0f, 0.03f)), new Vector3(0.14f, 0.105f, 0.1f));
                    go.Grip = Child(go.transform, "Grip", new Vector3(0f, 0f, -0.01f));
                }
                var lit = new GameObject("CabLight").transform;
                lit.SetParent(cab, false);
                NoShadow(Made("lift", "LiftTube", lit, Vector3.zero, 0f, SliceKit.Emissive("LiftTube", new Color(0.9f, 0.9f, 0.8f), new Color(3.2f, 2.9f, 2.1f))));
                var lamp = NewLight("Light", lit, Vector3.zero, LightType.Point, new Color(1f, 0.92f, 0.74f), 2.6f, 4f, true);
                lamp.transform.localPosition = new Vector3(0f, 2.02f, -0.75f);
                lamp.shadowNearPlane = 0.2f;
                When(lit.gameObject, false, false, false, "LiftRepaired", true, true);

                floors.Add(new GoodsLift.Landing
                {
                    Name = name, LeafA = a, LeafB = b, Needle = needle,
                    Cabin = Child(cab, "Middle", new Vector3(0f, 0f, -0.82f)),
                    Outside = Child(at, "Outside", new Vector3(0f, 1f, 0.4f))
                });
            }
            lift.Floors = floors.ToArray();
            NavIgnore.Add(new NavMeshBuildMarkup { root = root, ignoreFromBuild = true });

            // The shaft stands against the outside of the house.
            var brick = SliceKit.Textured("ShaftBrick", "brick_wall_001", 2f, new Color(0.45f, 0.4f, 0.37f), 0.08f);
            var shaft = new GameObject("LiftShaft").transform;
            shaft.SetParent(_geo, false);
            Plain("Shaft_W", -9.25f, -9.07f, -5.15f, -3.05f, Below - 0.2f, 6.7f, brick, true, shaft);
            Plain("Shaft_S", -9.07f, -7.3f, -5.15f, -5.02f, Below - 0.2f, 6.7f, brick, true, shaft);
            Plain("Shaft_N", -9.07f, -7.3f, -3.18f, -3.05f, Below - 0.2f, 6.7f, brick, true, shaft);
            Plain("Shaft_Top", -9.25f, -7.3f, -5.15f, -3.05f, 6.6f, 6.8f, _cap, true, shaft);
            NavIgnore.Add(new NavMeshBuildMarkup { root = shaft, ignoreFromBuild = true });

            // Beside it on the bottom floor: the box its fuse goes in.
            var box = SliceKit.Prop("power_box_01", _props, new Vector3(-6.0f, Below + 1.1f, -4.885f), 0f, 1f, false);
            var front = SliceKit.WorldBounds(box);
            Report.AppendLine("lift fuse box " + front);
            var fuse = Use("lift_fuse", _dyn, front.center + Vector3.forward * 0.1f, front.size + new Vector3(0.12f, 0.12f, 0.24f), "（货梯的配电盒。卡座上是一截烧黑的保险丝。）", "货梯配电盒");
            fuse.Grip = Child(fuse.transform, "Grip", new Vector3(0f, 0f, front.extents.z - 0.06f));
            When(fuse.gameObject, true, true, true, "!LiftRepaired", true, true);

            // The spare, in the power room, on the box of old ones.
            var spare = new GameObject("Pickup_Fuse").transform;
            spare.SetParent(_dyn, false);
            var carton = _props.Find("Below/Prop_cardboard_box_01").gameObject;
            spare.position = new Vector3(-0.5f, TopOf(carton) + 0.004f, 2.42f);
            spare.rotation = Quaternion.Euler(0f, 35f, 0f);
            var body = Child(spare, "Body", Vector3.zero);
            Made("lobby", "Fuse", body, Vector3.zero);
            var sb = spare.gameObject.AddComponent<BoxCollider>();
            sb.center = new Vector3(0f, 0.05f, 0f);
            sb.size = new Vector3(0.26f, 0.16f, 0.26f);
            sb.isTrigger = true;
            var pick = spare.gameObject.AddComponent<PickupInteractable>();
            pick.Item = ItemId.Fuse;
            pick.Prompt = "[E] 拿上备用保险丝";
            pick.PersistId = "fuse";
            pick.Carried = body;
            pick.GripSize = 0.026f;
            When(spare.gameObject, false, false, false, "Reckoned&!LiftRepaired", true, false);
        }

        // ------------------------------------------------------------------ the front door

        private static void BuildFrontDoor()
        {
            var root = new GameObject("Door_Front").transform;
            root.SetParent(_doors, false);
            root.position = new Vector3(0f, Above, 10.2f);
            const float w = 0.925f, tall = 2.26f, fd = T + 0.06f;
            foreach (float s in new[] { -1f, 1f })
                SliceKit.Piece("Jamb", root, new Vector3(s * (w + 0.039f), 1.18f, 0f), new Vector3(0.07f, 2.36f, fd), _trimWood, true).AddComponent<SoundBlocker>().Transmission = 0.35f;
            SliceKit.Piece("Head", root, new Vector3(0f, tall + 0.055f, 0f), new Vector3(w * 2f + 0.15f, 0.09f, fd), _trimWood, true).AddComponent<SoundBlocker>().Transmission = 0.35f;
            SliceKit.Piece("Sill", root, new Vector3(0f, 0.003f, 0f), new Vector3(w * 2f, 0.008f, fd), _brass);

            var glass = SliceKit.Transparent("FrontDoorGlass", new Color(0.62f, 0.7f, 0.66f, 0.28f), 0.9f);
            var bars = new List<Transform>();
            Transform Side(string name, float s)
            {
                var hinge = Child(root, name, new Vector3(-s * w, 0f, 0f));
                hinge.localRotation = Quaternion.Euler(0f, s > 0f ? 0f : 180f, 0f);
                Made("frontdoor", "FrontLeaf", hinge, Vector3.zero);
                NoShadow(Made("frontdoor", "FrontGlass", hinge, Vector3.zero, 0f, glass));
                NoShadow(Made("frontdoor", "FrontWire", hinge, Vector3.zero));
                var leaf = Child(hinge, "Leaf", new Vector3(w * 0.5f, tall * 0.5f, 0f));
                leaf.gameObject.AddComponent<BoxCollider>().size = new Vector3(w + 0.004f, tall, 0.052f);
                leaf.gameObject.AddComponent<SoundBlocker>().Transmission = 0.6f;
                foreach (float f in new[] { 1f, -1f }) bars.Add(Child(hinge, "Bar", new Vector3(0.62f, 1.03f, f * 0.1f)));
                return hinge;
            }
            Transform a = Side("Hinge", 1f), b = Side("HingeB", -1f);

            // What holds it. Everything is on the inside, which is -Z.
            var deadRed = SliceKit.Plain("LockDead", new Color(0.12f, 0.015f, 0.012f), 0.85f);
            var litRed = SliceKit.Emissive("LockRed", new Color(0.5f, 0.03f, 0.02f), new Color(2.4f, 0.05f, 0.03f));
            var bar = Child(root, "MagBar", new Vector3(0f, 2.262f, -0.034f));
            bar.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Made("frontdoor", "MagBar", bar, Vector3.zero);
            var lens = new Vector3(0f, -0.0705f, 0.008f);
            Made("fittings", "LockLens", bar, lens, 0f, deadRed, "LensDead");
            var lamp = new GameObject("FrontLockLamp").transform;
            lamp.SetParent(bar, false);
            Made("fittings", "LockLens", lamp, lens + Vector3.forward * 0.0006f, 0f, litRed, "Lens");
            var red = NewLight("RedLight", lamp, Vector3.zero, LightType.Point, new Color(1f, 0.12f, 0.06f), 0.8f, 2.2f, false);
            red.transform.localPosition = new Vector3(0f, -0.12f, 0.2f);
            // One bolt up and one down, each with its case on its own leaf.
            var bolts = root.gameObject.AddComponent<DoorBolts>();
            var up = Child(a, "BoltUp", new Vector3(0.862f, 1.447f, -0.026f));
            up.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Made("frontdoor", "BoltBox", up, Vector3.zero);
            var rodUp = Made("frontdoor", "BoltRod", up, Vector3.zero).transform;
            var down = Child(b, "BoltDown", new Vector3(0.862f, 0.822f, 0.026f));
            Made("frontdoor", "BoltBox", down, Vector3.zero, Quaternion.Euler(0f, 0f, 180f));
            var rodDown = Made("frontdoor", "BoltRod", down, Vector3.zero, Quaternion.Euler(0f, 0f, 180f)).transform;
            bolts.Rods = new[] { rodUp, rodDown };
            bolts.Travel = new[] { new Vector3(0f, -0.11f, 0f), new Vector3(0f, 0.11f, 0f) };

            // The reader, on the wall at the right hand.
            var reader = new GameObject("Reader").transform;
            reader.SetParent(_dyn, false);
            reader.SetPositionAndRotation(new Vector3(1.42f, Above + 1.36f, 10.1f), Quaternion.Euler(0f, 180f, 0f));
            Made("frontdoor", "Reader", reader, Vector3.zero);
            Vector3 redAt = new Vector3(-0.034f, 0.052f, 0.0495f), greenAt = new Vector3(0.002f, 0.052f, 0.0495f);
            Made("frontdoor", "ReaderLens", reader, greenAt, 0f, SliceKit.Plain("ReaderGreenDead", new Color(0.02f, 0.08f, 0.03f), 0.85f), "GreenDead");
            Made("frontdoor", "ReaderLens", reader, redAt, 0f, deadRed, "RedDead");
            var no = new GameObject("ReaderRed").transform;
            no.SetParent(lamp, false);
            no.SetPositionAndRotation(reader.position, reader.rotation);
            Made("frontdoor", "ReaderLens", no, redAt + Vector3.forward * 0.0006f, 0f, litRed, "Glow");
            var yes = new GameObject("ReaderGreen").transform;
            yes.SetParent(reader, false);
            Made("frontdoor", "ReaderLens", yes, greenAt + Vector3.forward * 0.0006f, 0f, SliceKit.Emissive("ReaderGreen", new Color(0.05f, 0.4f, 0.12f), new Color(0.2f, 3.0f, 0.7f)), "Glow");
            NewLight("Green", yes, Vector3.zero, LightType.Point, new Color(0.3f, 1f, 0.45f), 0.1f, 1.2f, false).transform.localPosition = new Vector3(0f, 0.05f, 0.18f);
            yes.gameObject.SetActive(false);
            var use = Use("reader", reader, reader.position + Vector3.back * 0.06f, new Vector3(0.24f, 0.34f, 0.2f), "（读卡器。红灯亮着，要总门禁卡。）", "读卡器");
            use.Grip = Child(use.transform, "Grip", Vector3.zero);
            use.Grip.SetPositionAndRotation(reader.TransformPoint(new Vector3(0.038f, 0.02f, 0.045f)), reader.rotation);
            use.Part = yes;

            var door = root.gameObject.AddComponent<DoorInteractable>();
            door.DoorName = "正门";
            door.HingePivot = a;
            door.MirrorPivot = b;
            door.Levers = new[] { bars[0], bars[1] };
            door.Width = w * 2f;
            // Out, onto the step.
            door.SwingOnly = -1;
            door.OpenAngle = 100f;
            door.Sturdy = true;
            door.Lock = DoorLock.Sealed;
            door.OpenNoise = 16f;
            door.QuietOpenNoise = 10f;
            NavIgnore.Add(new NavMeshBuildMarkup { root = root, ignoreFromBuild = true });
            NavIgnore.Add(new NavMeshBuildMarkup { root = reader, ignoreFromBuild = true });

            // What hangs on the third breaker. The lamps are added as the hall is furnished.
            var circuit = new GameObject("FrontCircuit").AddComponent<PowerCircuit>();
            circuit.transform.SetParent(_dyn, false);
            circuit.LockLamp = lamp.gameObject;
            circuit.RepairSeconds = 24f;
        }

        /// <summary>As far as the light from the hall reaches: a step, a bit of drive, then fog.</summary>
        private static void BuildPorch()
        {
            var gravel = SliceKit.Textured("Ground_Gravel", "concrete_wall_008", 1.1f, new Color(0.34f, 0.32f, 0.29f), 0.04f, 1.6f);
            var outside = new GameObject("Outside").transform;
            outside.SetParent(_geo, false);
            Plain("Porch_Step", -2.2f, 2.2f, 10.3f, 11.9f, Above - 0.3f, Above - 0.005f, _stairStone, true, outside);
            Plain("Ground_Drive", -7.2f, 7.2f, 10.3f, 60f, Above - 0.6f, Above - 0.14f, gravel, true, outside);
            // A low wall either side: past it the hill drops away.
            foreach (float s in new[] { -1f, 1f })
            {
                Plain("DriveWall", s * 5.4f - 0.2f, s * 5.4f + 0.2f, 12.4f, 60f, Above - 0.2f, Above + 0.62f, _concrete, true, outside);
                Plain("DriveCoping", s * 5.4f - 0.26f, s * 5.4f + 0.26f, 12.35f, 60f, Above + 0.62f, Above + 0.7f, _stairStone, false, outside);
            }
            foreach (float s in new[] { -1f, 1f }) Round("PorchPost", outside, new Vector3(s * 1.9f, Above + 1.3f, 11.7f), 0.16f, 2.9f, _iron);
            Plain("PorchRoof", -2.3f, 2.3f, 10.3f, 12.1f, Above + 2.75f, Above + 2.9f, _cap, false, outside);
        }

        // ------------------------------------------------------------------ the hall, furnished

        private static void BankersLamp(string name, Transform parent, Vector3 at, float yaw, float power, List<Light> lamps, List<Renderer> glows)
        {
            var b = new GameObject(name).transform;
            b.SetParent(parent, false);
            b.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            NoShadow(Made("lobby", "BankerLamp", b, Vector3.zero));
            glows?.Add(NoShadow(Made("lobby", "BankerShade", b, Vector3.zero, 0f, SliceKit.Emissive("BankerShade", new Color(0.02f, 0.2f, 0.1f), new Color(0.05f, 0.42f, 0.2f)))).GetComponent<Renderer>());
            if (glows == null) NoShadow(Made("lobby", "BankerShade", b, Vector3.zero, 0f, SliceKit.Emissive("BankerShade", new Color(0.02f, 0.2f, 0.1f), new Color(0.05f, 0.42f, 0.2f))));
            var bulb = NoShadow(Made("lobby", "BankerBulb", b, Vector3.zero, 0f, SliceKit.Emissive("BankerBulb", new Color(1f, 0.85f, 0.6f), new Color(1.9f, 1.35f, 0.75f))));
            glows?.Add(bulb.GetComponent<Renderer>());
            var l = NewLight("Light", b, Vector3.zero, LightType.Point, new Color(1f, 0.8f, 0.52f), power, 4.6f, true);
            l.transform.localPosition = new Vector3(0f, 0.27f, 0.02f);
            l.shadowNearPlane = 0.12f;
            lamps?.Add(l);
        }

        private static void FurnishHall()
        {
            var r = new GameObject("Hall").transform;
            r.SetParent(_props, false);
            const float y = Above;
            var lamps = new List<Light>();
            var glows = new List<Renderer>();

            // ---- the desk: five bays, a top, and whoever is on duty behind it
            var desk = new GameObject("Counter").transform;
            desk.SetParent(r, false);
            for (int i = 0; i < 5; i++) Made("lobby", "CounterBay", desk, new Vector3(-2.46f + i * 0.88f, y, 1.50f));
            void Board(string name, float x0, float x1, float z0, float z1, float y0, float y1, Material m) =>
                SliceKit.Piece(name, desk, new Vector3((x0 + x1) * 0.5f, y + (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), m);
            Board("Top", -2.9f, 1.56f, 1.02f, 1.60f, 1.02f, 1.062f, _furnitureWood);
            Board("Nosing", -2.9f, 1.565f, 1.59f, 1.612f, 1.012f, 1.07f, _trimWood);
            Board("Shelf", -2.9f, 1.5f, 0.92f, 1.47f, 0.74f, 0.77f, _furnitureWood);
            Board("End", 1.49f, 1.53f, 0.92f, 1.50f, 0f, 1.02f, _furnitureWood);
            foreach (float x in new[] { -2.0f, -1.1f, -0.2f, 0.7f }) Board("Divider", x - 0.012f, x + 0.012f, 1.04f, 1.47f, 0f, 0.74f, _furnitureWood);
            var dc = desk.gameObject.AddComponent<BoxCollider>();
            dc.center = new Vector3(-0.67f, y + 0.53f, 1.27f);
            dc.size = new Vector3(4.5f, 1.06f, 0.68f);
            float top = y + 1.062f;

            var register = new GameObject("RegisterBook").transform;
            register.SetParent(r, false);
            // Open towards the side that writes in it.
            register.position = new Vector3(-1.72f, top, 1.32f);
            Made("lobby", "Register", register, Vector3.zero);
            foreach (var (page, x) in new[] { ("register_left", -0.118f), ("register_right", 0.118f) })
            {
                var ink = new GameObject(page);
                ink.transform.SetParent(register, false);
                ink.transform.localPosition = new Vector3(x, 0.0285f, -0.002f);
                ink.AddComponent<MeshFilter>().sharedMesh = SliceKit.Register(SliceFx.Sheet(new Vector2(0.205f, 0.3f), "Sheet_" + page));
                var written = SliceKit.Transparent("Ink_" + page, Color.white, 0.05f, Surface(page + ".png"));
                ink.AddComponent<MeshRenderer>().sharedMaterials = new[] { written, written };
                NoShadow(ink);
            }
            When(Use("register", _dyn, register.position + Vector3.up * 0.06f, new Vector3(0.52f, 0.16f, 0.4f), "（登记簿。退房那一栏，写的都是第六日 18:00。）", "登记簿").gameObject, false, false, false, "", true, true);
            Made("lobby", "DeskBell", r, new Vector3(-1.24f, top, 1.44f));
            BankersLamp("DeskBanker", r, new Vector3(-2.5f, top, 1.30f), 160f, 1.5f, lamps, glows);
            Set("stationery_supplies", r, 1.2f, top, 1.32f, 170f, 0.9f);
            Set("binder_notebook", r, 0.8f, top, 1.28f, 190f);

            // Behind it: a hook for every room, and the clock everybody has been looking at.
            var board = Made("lobby", "KeyBoard", r, new Vector3(0.55f, y + 1.62f, -2.872f)).transform;
            string[,] rooms = { { "102", "103", "105", "106", "108" }, { "002", "003", "005", "006", "008" }, { "档案", "布草", "备餐", "疗程", "货梯" } };
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 3; j++)
                {
                    var hook = new Vector3(0.348f - 0.174f * i, 0.205f - 0.195f * j, 0f);
                    Label(board, rooms[j, i], hook + new Vector3(0f, 0.040f, 0.0172f), Quaternion.Euler(0f, 180f, 0f), 0.0022f, new Color(0.12f, 0.08f, 0.05f));
                    // Those of 002 and 005 are still with their guests; the rest have come in.
                    if (j == 1 && (i == 0 || i == 2)) continue;
                    var key = Made("brassware", "Key", board, hook + new Vector3(0f, -0.048f, 0.03f), Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 90f));
                    key.transform.localScale = Vector3.one * 0.7f;
                }
            WallClockAt("Clock_Desk", new Vector3(0.55f, y + 2.5f, -2.9f), 0f);
            SliceKit.Prop("wooden_bookshelf_worn", r, new Vector3(2.62f, y, -1.7f), 270f, 0.95f);
            SliceKit.Prop("metal_stool_01", r, new Vector3(-2.3f, y, 0.2f), 20f);
            Made("lobby", "Speaker", r, new Vector3(-2.35f, y + 2.6f, -2.9f));
            Made("lobby", "Speaker", r, new Vector3(-1.7f, y + 2.72f, 10.1f), 180f);

            // ---- the hall itself
            var red = SliceKit.Textured("Floor_Runner", "dirty_carpet", 1.6f, new Color(0.62f, 0.14f, 0.11f), 0.05f);
            Plain("Floor_Corridor_Runner", -0.95f, 0.95f, 1.75f, 9.9f, y, y + 0.008f, red, true, r);
            var stone = SliceKit.Textured("ColumnMarble", "marble_01", 1.4f, new Color(0.5f, 0.52f, 0.5f), 0.4f);
            foreach (float x in new[] { -2.5f, 2.5f })
            {
                var c = new GameObject("Column").transform;
                c.SetParent(r, false);
                c.position = new Vector3(x, y, 5.9f);
                Round("Shaft", c, new Vector3(0f, 1.6f, 0f), 0.4f, 2.9f, stone);
                SliceKit.Piece("Foot", c, new Vector3(0f, 0.09f, 0f), new Vector3(0.56f, 0.18f, 0.56f), stone);
                Round("Ring", c, new Vector3(0f, 0.215f, 0f), 0.48f, 0.07f, _brass);
                Round("Ring", c, new Vector3(0f, 2.96f, 0f), 0.48f, 0.07f, _brass);
                SliceKit.Piece("Head", c, new Vector3(0f, 3.1f, 0f), new Vector3(0.56f, 0.2f, 0.56f), stone);
                var b = c.gameObject.AddComponent<BoxCollider>();
                b.center = new Vector3(0f, 1.6f, 0f);
                b.size = new Vector3(0.44f, 3.2f, 0.44f);
            }
            SliceKit.Prop("sofa_02", r, new Vector3(-5.9f, y, 6.9f), 90f);
            SliceKit.Prop("CoffeeTable_01", r, new Vector3(-4.6f, y, 6.9f), 90f, 0.9f);
            SliceKit.Prop("ArmChair_01", r, new Vector3(-4.7f, y, 8.75f), 200f);
            SliceKit.Prop("potted_plant_01", r, new Vector3(-1.75f, y, 9.6f), 60f);
            SliceKit.Prop("potted_plant_02", r, new Vector3(2.35f, y, 9.6f), 10f);
            var console = SliceKit.Prop("ClassicConsole_01", r, new Vector3(5.9f, y, 4.22f), 0f);
            Set("marble_bust_01", r, 5.9f, TopOf(console), 4.2f, 0f, 0.8f);
            SliceKit.Prop("wheelchair_01", r, new Vector3(6.3f, y, 9.3f), 230f);
            HideAt(Wardrobe("Spot_HallWardrobe", 6.78f, 6.9f, 270f, "大衣柜"), Above);
            HideAt(HideCrate("Spot_HallCrate", 4.2f, 9.5f, 180f), Above);
            void Drapes(float x, float z, float yaw, float gap)
            {
                var c = Curtains(x, z, yaw, gap);
                c.transform.position += Vector3.up * y;
                When(c, false, false, false, "", true, true);
            }
            foreach (float x in new[] { -5.4f, -3.0f, 3.0f, 5.4f }) Drapes(x, 10.06f, 180f, 0.72f);
            foreach (float z in new[] { 5.4f, 8.2f }) Drapes(-7.06f, z, 90f, 0.72f);
            foreach (float z in new[] { -1.2f, 1.8f }) Drapes(-7.06f, z, 90f, 1.05f);

            // Eight frames for eight of the staff. Somebody has taken the photographs out.
            var baize = SliceKit.Textured("NoticeBaize", "rough_linen", 0.4f, new Color(0.14f, 0.24f, 0.17f), 0.04f);
            var faded = SliceKit.Plain("FadedSquare", new Color(0.2f, 0.32f, 0.24f), 0.04f);
            var notice = new GameObject("StaffBoard").transform;
            notice.SetParent(r, false);
            notice.SetPositionAndRotation(new Vector3(2.872f, y + 1.82f, 2.75f), Quaternion.Euler(0f, 270f, 0f));
            SliceKit.Piece("Baize", notice, Vector3.zero, new Vector3(1.34f, 0.84f, 0.02f), baize);
            foreach (float s in new[] { -1f, 1f })
            {
                SliceKit.Piece("Edge", notice, new Vector3(0f, s * 0.43f, 0.004f), new Vector3(1.4f, 0.04f, 0.034f), _trimWood);
                SliceKit.Piece("Edge", notice, new Vector3(s * 0.68f, 0f, 0.004f), new Vector3(0.04f, 0.9f, 0.034f), _trimWood);
            }
            Label(notice, "在岗员工", new Vector3(0f, 0.34f, 0.012f), Quaternion.Euler(0f, 180f, 0f), 0.011f, new Color(0.72f, 0.62f, 0.4f));
            for (int i = 0; i < 8; i++)
            {
                var at = new Vector3(0.48f - (i % 4) * 0.32f, 0.12f - (i / 4) * 0.34f, 0.0115f);
                SliceKit.Piece("Blank", notice, at, new Vector3(0.15f, 0.2f, 0.003f), i == 7 ? _paper : faded);
                Label(notice, $"0{i + 1}", at + new Vector3(0f, -0.135f, 0.002f), Quaternion.Euler(0f, 180f, 0f), 0.0062f, new Color(0.78f, 0.7f, 0.52f));
            }
            Use("look_staff", r, notice.position + Vector3.left * 0.06f, new Vector3(0.16f, 0.9f, 1.4f), "（八个位置。七张照片被人揭走了，只剩下颜色浅一块的印子。08 的位置上贴着一张白纸，还没来得及换成照片。）", "在岗员工栏");

            // ---- the lounge
            SliceKit.Prop("Sofa_01", r, new Vector3(-3.62f, y, -1.75f), 270f);
            SliceKit.Prop("round_wooden_table_01", r, new Vector3(-5.5f, y, -0.1f), 0f, 0.8f);
            SliceKit.Prop("ArmChair_01", r, new Vector3(-6.4f, y, 0.35f), 100f);
            HideAt(Wardrobe("Spot_LoungeWardrobe", -3.42f, 0.55f, 270f, "衣帽柜"), Above);

            // ---- the back hall
            SliceKit.Prop("Sofa_01", r, new Vector3(0.6f, y, -3.5f), 180f);
            SliceKit.Prop("ClassicNightstand_01", r, new Vector3(2.2f, y, -3.36f), 180f);
            SliceKit.Prop("korean_fire_extinguisher_01", r, new Vector3(6.9f, y, -4.85f), -90f, 1f, false);
            HideAt(HideCrate("Spot_BackHallCrate", 4.0f, -4.7f, 0f), Above);

            // ---- the lamps of the hall, which hang on the same breaker as the door
            var chandelier = HangCeiling("Chandelier_02", r, 0f, 5.9f, 1f, y + HallH);
            foreach (var part in chandelier.GetComponentsInChildren<Renderer>())
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
                glows.Add(part);
            }
            Report.AppendLine($"hall chandelier {SliceKit.WorldBounds(chandelier)}: {string.Join(", ", chandelier.GetComponentsInChildren<Renderer>().SelectMany(p => p.sharedMaterials).Select(m => m == null ? "none" : m.name + (m.GetTexture("_BaseMap") == null ? " (plain)" : "")))}");
            var big = NewLight("HallLamp", r, new Vector3(0f, y + 2.0f, 5.9f), LightType.Point, new Color(1f, 0.76f, 0.48f), 9f, 9f, true);
            big.shadowNearPlane = 0.45f;
            lamps.Add(big);
            lamps.Add(NewLight("DeskLamp", r, new Vector3(0.55f, y + 2.2f, -1.2f), LightType.Point, new Color(1f, 0.78f, 0.5f), 5.5f, 6f, false));

            var circuit = _dyn.Find("FrontCircuit").GetComponent<PowerCircuit>();
            circuit.Lights = lamps.ToArray();
            circuit.Glows = glows.ToArray();
            When(r.gameObject, false, false, false, "", true, true);
        }

        private static void WallClockAt(string name, Vector3 at, float yaw)
        {
            var c = new GameObject(name).transform;
            c.SetParent(_dyn, false);
            c.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            Made("lobby", "ClockCase", c, Vector3.zero);
            var face = SliceKit.Plain("ClockFace", Color.white, 0.3f);
            face.SetTexture("_BaseMap", Surface("clock_face.png"));
            var disc = new GameObject("Dial");
            disc.transform.SetParent(c, false);
            disc.transform.localPosition = new Vector3(0f, 0f, 0.0272f);
            disc.AddComponent<MeshFilter>().sharedMesh = SliceKit.Register(Disc(0.158f, "ClockDial_" + name));
            disc.AddComponent<MeshRenderer>().sharedMaterial = face;
            var clock = c.gameObject.AddComponent<WallClock>();
            clock.Hour = Made("lobby", "HandHour", c, Vector3.zero).transform;
            clock.Minute = Made("lobby", "HandMinute", c, Vector3.zero).transform;
            clock.Second = Made("lobby", "HandSecond", c, Vector3.zero).transform;
            clock.Ticks = Stories("tick_{0}.wav", 4);
            NoShadow(Made("lobby", "ClockGlass", c, Vector3.zero, 0f, _clearGlass));
            clock.Show(5.6f * 3600f);
            When(c.gameObject, false, false, false, "", true, true);
        }

        /// <summary>A disc facing +Z, with a square picture over it as seen from there.</summary>
        private static Mesh Disc(float radius, string name)
        {
            const int n = 48;
            var v = new Vector3[n + 1];
            var uv = new Vector2[n + 1];
            var normals = new Vector3[n + 1];
            var t = new int[n * 3];
            uv[n] = Vector2.one * 0.5f;
            normals[n] = Vector3.forward;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                v[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                // From the front +X is on the left.
                uv[i] = new Vector2(0.5f - Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                normals[i] = Vector3.forward;
                t[i * 3] = n;
                t[i * 3 + 1] = i;
                t[i * 3 + 2] = (i + 1) % n;
            }
            var m = new Mesh { name = name, vertices = v, uv = uv, normals = normals, triangles = t };
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ the butler's office

        private static void FurnishOffice()
        {
            var r = new GameObject("Office").transform;
            r.SetParent(_props, false);
            const float y = Above;
            var desk = SliceKit.Prop("WoodenTable_01", r, new Vector3(5.15f, y, 0.55f), 90f, 1.4f);
            float top = TopOf(desk);
            Report.AppendLine("office desk " + SliceKit.WorldBounds(desk));
            SliceKit.Prop("WoodenChair_01", r, new Vector3(6.2f, y, 0.55f), 270f, 0.55f);
            SliceKit.Prop("GothicCabinet_01", r, new Vector3(5.95f, y, 3.36f), 180f);
            SliceKit.Prop("drawer_cabinet", r, new Vector3(3.42f, y, -0.35f), 90f);
            SliceKit.Prop("modern_wooden_cabinet", r, new Vector3(3.45f, y, -1.75f), 90f);
            HideAt(Wardrobe("Spot_OfficeWardrobe", 6.78f, -1.35f, 270f, "衣柜"), Above);
            // Packed for six. Nobody else in the house has been told to pack.
            foreach (var (x, z, yaw) in new[] { (6.72f, 2.5f, 92f), (6.72f, 2.2f, 88f), (6.7f, 1.9f, 95f), (6.32f, 2.45f, 84f), (6.3f, 2.1f, 93f), (6.71f, 1.6f, 90f) })
                SliceKit.Prop("vintage_suitcase", r, new Vector3(x, y, z), yaw, 0.42f);
            Use("look_cases", r, new Vector3(6.5f, y + 0.3f, 2.1f), new Vector3(0.8f, 0.7f, 1.3f), "（六只行李箱，锁扣都擦过了。行李牌上写着撤离的车次：第六日 17:00。箱子还在，人没有来。）", "行李箱");
            var drapes = Curtains(7.06f, 0.6f, 270f, 0.72f);
            drapes.transform.position += Vector3.up * y;
            When(drapes, false, false, false, "", true, true);
            Hung("fancy_picture_frame_01", r, new Vector3(3.13f, y + 1.7f, 2.5f), Quaternion.Euler(0f, 90f, 0f));
            WallClockAt("Clock_Office", new Vector3(5.2f, y + 2.6f, 3.7f), 180f);
            var phone = Hung("vintage_telephone_wall_clock", r, new Vector3(3.2f, y + 1.55f, 0.95f), Quaternion.Euler(0f, 90f, 0f));
            Report.AppendLine("office phone " + SliceKit.WorldBounds(phone));
            When(Use("phone", _dyn, new Vector3(3.3f, y + 1.45f, 0.95f), new Vector3(0.36f, 0.6f, 0.5f), "（听筒里没有人，只有自己的呼吸，慢了半拍。）", "电话").gameObject, false, false, false, "", true, true);
            BankersLamp("OfficeLamp", r, new Vector3(5.05f, top, 1.22f), 250f, 1.7f, null, null);
            NewLight("OfficeFill", r, new Vector3(4.9f, y + 1.7f, 0.9f), LightType.Point, new Color(1f, 0.76f, 0.5f), 1.5f, 5f, false);

            // The cash box, and in it the one thing he keeps locked up.
            var box = new GameObject("CashBox").transform;
            box.SetParent(_dyn, false);
            box.SetPositionAndRotation(new Vector3(5.1f, top, 0.5f), Quaternion.Euler(0f, 258f, 0f));
            Made("frontdoor", "CashBox", box, Vector3.zero);
            var lid = Child(box, "Lid", new Vector3(0f, 0.077f, -0.110f));
            Made("frontdoor", "CashLid", lid, Vector3.zero);
            var use = Use("cashbox", box, box.position + Vector3.up * 0.06f, new Vector3(0.42f, 0.24f, 0.36f), "（铁盒，空的。）", "铁盒");
            use.Part = lid;
            use.Grip = Child(use.transform, "Grip", new Vector3(0f, 0.03f, 0.10f));
            var pick = new GameObject("Pickup_MasterCard").transform;
            pick.SetParent(box, false);
            pick.localPosition = new Vector3(0f, 0.018f, 0.01f);
            pick.localRotation = Quaternion.Euler(0f, 12f, 0f);
            var body = Child(pick, "Body", Vector3.zero);
            MasterCard(body);
            var p = pick.gameObject.AddComponent<PickupInteractable>();
            p.Item = ItemId.MasterCard;
            p.PersistId = "mastercard";
            p.Carried = body;
            p.GripSize = 0.008f;
            When(box.gameObject, false, false, false, "", true, true);
            NavIgnore.Add(new NavMeshBuildMarkup { root = box, ignoreFromBuild = true });

            // Where the dosage sheet goes if it is handed in.
            var sheet = new GameObject("FileOnDesk");
            sheet.transform.SetParent(_dyn, false);
            sheet.transform.SetPositionAndRotation(new Vector3(4.95f, top + 0.002f, 0.02f), Quaternion.Euler(0f, 96f, 0f));
            var paper = GameObject.Find("Note_ControlFile");
            sheet.AddComponent<MeshFilter>().sharedMesh = paper.GetComponent<MeshFilter>().sharedMesh;
            sheet.AddComponent<MeshRenderer>().sharedMaterials = paper.GetComponent<MeshRenderer>().sharedMaterials;
            var fb = sheet.AddComponent<BoxCollider>();
            fb.size = new Vector3(0.3f, 0.08f, 0.36f);
            fb.isTrigger = true;
            Inspect(sheet, "（剂量单。管家把它压在灯下，又抄了一份。）", "剂量单", "file_back");
            When(sheet, false, false, false, "GaveUpFile&!HasControlGroupFile", false, true);
            When(r.gameObject, false, false, false, "", true, true);
        }

        /// <summary>The card itself, lying flat, long side along X.</summary>
        private static void MasterCard(Transform parent)
        {
            var face = SliceKit.Plain("MasterCard", Color.white, 0.62f);
            face.SetTexture("_BaseMap", Surface("master_card.png"));
            face.SetTextureScale("_BaseMap", new Vector2(1f / 0.0862f, 1f / 0.0552f));
            face.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0.5f));
            SliceKit.Piece("Card", parent, new Vector3(0f, 0.002f, 0f), new Vector3(0.086f, 0.0018f, 0.055f), face);
        }

        private static Transform _cardView;

        private static void BuildCardInHand()
        {
            var v = new GameObject("CardInHand").transform;
            v.SetParent(_dyn, false);
            v.position = new Vector3(0f, -8f, 0f);
            MasterCard(v);
            v.gameObject.SetActive(false);
            _cardView = v;
        }

        // ------------------------------------------------------------------ what was found this morning

        /// <summary>Laid out on the counter for the player to see, one for each trace left in the night.</summary>
        private static void LayTraces()
        {
            float top = Above + 1.063f;
            var baize = SliceKit.Textured("NoticeBaize", "rough_linen", 0.4f, new Color(0.14f, 0.24f, 0.17f), 0.04f);
            Color ink = new Color(0.12f, 0.1f, 0.1f), redInk = new Color(0.55f, 0.04f, 0.03f);
            Transform Trace(string id, float x, string flag, float yaw = 0f)
            {
                var t = new GameObject("Trace_" + id).transform;
                t.SetParent(_dyn, false);
                t.SetPositionAndRotation(new Vector3(x, top, 1.27f), Quaternion.Euler(0f, yaw, 0f));
                // A square of baize under each, as a jeweller would.
                SliceKit.Piece("Baize", t, new Vector3(0f, 0.001f, 0f), new Vector3(0.24f, 0.002f, 0.2f), baize);
                When(t.gameObject, false, false, false, flag, true, false);
                return t;
            }
            foreach (var (id, flag) in new[] { ("hook", "Tool:Loud"), ("nail", "TookBarAtNight&!Tool:Loud") })
            {
                var t = Trace(id, -0.86f, flag);
                var board = SliceKit.Prop("clipboard", t, Vector3.zero, 0f, 0.62f, false);
                board.transform.localPosition = new Vector3(0f, 0.003f, 0f);
                board.transform.localRotation = Quaternion.Euler(0f, 186f, 0f);
                Round("Nail", t, new Vector3(0.1f, 0.008f, 0.05f), 0.008f, 0.07f, _iron).transform.localRotation = Quaternion.Euler(90f, 40f, 0f);
            }
            var lockTrace = Trace("lock", -0.54f, "PriedTreatment", 8f);
            SliceKit.Piece("Strike", lockTrace, new Vector3(-0.02f, 0.008f, 0f), new Vector3(0.05f, 0.006f, 0.15f), _iron).transform.localRotation = Quaternion.Euler(4f, 0f, 9f);
            SliceKit.Piece("Strike", lockTrace, new Vector3(-0.015f, 0.022f, 0.092f), new Vector3(0.05f, 0.005f, 0.06f), _iron).transform.localRotation = Quaternion.Euler(-34f, 4f, 11f);
            for (int i = 0; i < 4; i++)
                Round("Screw", lockTrace, new Vector3(0.05f + i % 2 * 0.025f, 0.006f, -0.04f + i * 0.026f), 0.007f, 0.03f, _brass).transform.localRotation = Quaternion.Euler(90f, i * 47f, 0f);
            var hatch = Trace("hatch", -0.22f, "ShortcutOpened", -6f);
            Made("brassware", "Padlock", hatch, new Vector3(-0.03f, 0.021f, -0.01f), Quaternion.Euler(-90f, 20f, 0f));
            for (int i = 0; i < 4; i++) Made("brassware", "ChainLink", hatch, new Vector3(0.05f + i * 0.004f, 0.006f, -0.05f + i * 0.034f), Quaternion.Euler(90f, 12f * i, i % 2 * 50f));
            var blood = Trace("blood", 0.1f, "WroteBlood", 3f);
            SliceKit.Piece("Sheet", blood, new Vector3(0f, 0.004f, 0f), new Vector3(0.15f, 0.001f, 0.19f), _paper);
            Label(blood, "008 门外\n污渍一处\n性质：", new Vector3(0f, 0.0049f, 0.035f), Quaternion.Euler(90f, 0f, 0f), 0.0032f, ink);
            Label(blood, "血", new Vector3(-0.02f, 0.0049f, -0.04f), Quaternion.Euler(90f, -4f, 0f), 0.0072f, new Color(0.08f, 0.08f, 0.2f));
            SliceKit.Piece("Line", blood, new Vector3(-0.02f, 0.0052f, -0.04f), new Vector3(0.045f, 0.0004f, 0.002f), SliceKit.Plain("RedInk", redInk, 0.2f));
            Label(blood, "红酒", new Vector3(0.032f, 0.0049f, -0.062f), Quaternion.Euler(90f, 3f, 0f), 0.005f, redInk);
            var tea = Trace("tea", 0.42f, "RefusedTea");
            Made("tableware", "Saucer", tea, new Vector3(0f, 0.002f, 0f));
            var mug = Child(tea, "MugTurned", new Vector3(0f, 0.0072f, 0f));
            mug.localRotation = Quaternion.Euler(0f, 78f, 0f);
            Made("tableware", "Mug", mug, Vector3.zero);
            Label(mug, "08", new Vector3(0.0432f, 0.041f, 0f), Quaternion.Euler(0f, -90f, 0f), 0.0034f, redInk);
        }

        private static void BuildHallDoors()
        {
            _level = Above;
            Door("Door_Reception", -1.6f, -3f, Vector3.right, DoorW, DoorLock.None, "前台", -1).DoorName = "前台的门";
            Door("Door_OfficeBack", 5.6f, -3f, Vector3.right, DoorW, DoorLock.Sealed, "办公室", -1).DoorName = "管家办公室的后门";
            Door("Door_Office", 4.3f, 3.8f, Vector3.right, DoorW, DoorLock.Sealed, "管家办公室", 1).DoorName = "管家办公室";
            _level = 0f;
        }
    }
}
