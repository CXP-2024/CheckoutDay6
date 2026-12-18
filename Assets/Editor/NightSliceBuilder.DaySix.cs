using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// The sixth day: its two lights (fog in the morning, red at half past five), who is still
    /// about, where the nurse walks when it is nearly over, and the last pictures.
    /// </summary>
    public static partial class NightSliceBuilder
    {
        private static VolumeProfile _fogGrade, _duskGrade, _alarmGrade, _stageGrade;

        // ------------------------------------------------------------------ light

        private static void BuildSixthLight()
        {
            // ---- morning: no sun at all. Grey from every window, and it stops a few steps in.
            var six = new GameObject("FogLight").transform;
            six.SetParent(_lights, false);
            When(six.gameObject, false, false, false, "", true, false);
            Color lead = new Color(0.74f, 0.83f, 0.92f);
            void Sky(float x, float y, float z, float yaw, float power, float angle)
            {
                var s = NewLight("FogThroughWindow", six, new Vector3(x, y, z), LightType.Spot, lead, power * 2.4f, 12f, true);
                s.transform.rotation = Quaternion.Euler(22f, yaw, 0f);
                s.spotAngle = angle;
                s.innerSpotAngle = angle * 0.4f;
            }
            Sky(-8.5f, 2.4f, -1.4f, 78f, 120f, 78f);
            Sky(-8.5f, 2.4f, 2.4f, 100f, 120f, 78f);
            Sky(-8.5f, 2.5f, -7.7f, 90f, 110f, 78f);
            Sky(-8.6f, 2.5f, 7.8f, 90f, 34f, 70f);
            Sky(-9.2f, Above + 2.7f, 6.8f, 90f, 260f, 96f);
            Sky(-9.0f, Above + 2.6f, 0.4f, 90f, 170f, 88f);
            Sky(-4.2f, Above + 2.7f, 12.2f, 180f, 80f, 92f);
            Sky(4.2f, Above + 2.6f, 11.95f, 180f, 30f, 92f);
            Sky(8.8f, Above + 2.4f, 0.6f, 270f, 130f, 80f);
            NewLight("FogFill_A", six, Vector3.up * 9f, LightType.Directional, lead, 0.26f, 0f, false).transform.rotation = Quaternion.Euler(52f, 35f, 0f);
            NewLight("FogFill_B", six, Vector3.up * 9f, LightType.Directional, lead, 0.2f, 0f, false).transform.rotation = Quaternion.Euler(52f, 215f, 0f);
            NewLight("FogFill_Up", six, Vector3.up * 9f, LightType.Directional, lead, 0.3f, 0f, false).transform.rotation = Quaternion.Euler(-90f, 0f, 0f);

            // ---- half past five: the sun has got under the fog, red and level, for as long as it lasts.
            void Dusk(string name, string flag, float power, Color red)
            {
                var d = new GameObject(name).transform;
                d.SetParent(_lights, false);
                When(d.gameObject, false, false, false, flag, false, true);
                var sun = NewLight("Sun", d, Vector3.up * 8f, LightType.Directional, red, power, 0f, true);
                sun.transform.rotation = Quaternion.Euler(9f, 83f, 0f);
                sun.shadowStrength = 1f;
                sun.shadowNearPlane = 32f;
            }
            Dusk("DuskSun", "!AlarmOn", 7f, new Color(1f, 0.24f, 0.1f));
            Dusk("DuskSunLow", "AlarmOn", 2.4f, new Color(1f, 0.12f, 0.06f));

            // ---- the stairs above the corridor, and the hall's own walls
            var up = new GameObject("UpperLamps").transform;
            up.SetParent(_lights, false);
            When(up.gameObject, false, false, false, "", true, true);
            var well = NewLight("StairLampUp", up, new Vector3(0.2f, Above + 0.95f, -9.7f), LightType.Point, new Color(0.85f, 1f, 0.8f), 5.5f, 6.5f, true);
            well.shadowNearPlane = 0.25f;
            var disc = Round("StairLampGlass", up, new Vector3(0.2f, Above + 1.0f, -10.05f), 0.2f, 0.06f, SliceKit.Emissive("StairGlass", new Color(0.8f, 0.9f, 0.75f), new Color(1.8f, 2.4f, 1.6f)));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            NoShadow(disc);
            int first = _lights.childCount;
            Sconce("SconceUp_Back_E", new Vector3(3.0f, Above + 1.85f, -5.1f), Vector3.forward, true, 8f, 0.3f);
            Sconce("SconceUp_Back_W", new Vector3(-3.2f, Above + 1.85f, -5.1f), Vector3.forward, true, 8f, 0f);
            Sconce("SconceUp_Hall", new Vector3(7.1f, Above + 1.85f, 5.5f), Vector3.left, true, 8f, 0f);
            while (_lights.childCount > first) _lights.GetChild(first).SetParent(up, true);
            // This one is on the same breaker as the door.
            var circuit = _dyn.Find("FrontCircuit").GetComponent<PowerCircuit>();
            var hall = up.Find("SconceUp_Hall");
            circuit.Lights = circuit.Lights.Append(hall.GetComponentInChildren<Light>()).ToArray();
            circuit.Glows = circuit.Glows.Append(hall.Find("Shade").GetComponent<Renderer>()).ToArray();

            // ---- batteries: what is left in the hall when the breaker is pulled
            var redGlass = SliceKit.Emissive("EmergencyGlass", new Color(0.4f, 0.03f, 0.02f), new Color(4.5f, 0.3f, 0.16f));
            var emergency = new GameObject("HallEmergency").transform;
            emergency.SetParent(_lights, false);
            When(emergency.gameObject, false, false, false, "", true, true);
            var burning = new GameObject("Burning").transform;
            burning.SetParent(emergency, false);
            foreach (var at in new[] { new Vector3(0f, Above + HallH, 8.9f), new Vector3(-5.1f, Above + HallH, 3.4f), new Vector3(1.4f, Above + HallH, 3.2f) })
            {
                SliceKit.Piece("Case", emergency, at + Vector3.down * 0.03f, new Vector3(0.24f, 0.06f, 0.12f), _darkMetal);
                NoShadow(SliceKit.Piece("Glass", burning, at + Vector3.down * 0.075f, new Vector3(0.18f, 0.03f, 0.07f), redGlass));
                NewLight("Red", burning, at + Vector3.down * 0.35f, LightType.Point, new Color(1f, 0.13f, 0.07f), 3.2f, 7f, false);
            }
            burning.gameObject.SetActive(false);
            circuit.Emergency = burning.gameObject;

            // ---- ten to six: the lamps that turn
            var beacons = new GameObject("Beacons").transform;
            beacons.SetParent(_lights, false);
            When(beacons.gameObject, false, false, false, "AlarmOn", false, true);
            foreach (var (at, yaw) in new[]
            {
                (new Vector3(7.0f, 2.45f, -4.1f), 270f), (new Vector3(-7.0f, 2.45f, 4.1f), 90f), (new Vector3(-6.9f, Above + 2.75f, -3.3f), 110f),
                (new Vector3(6.9f, Above + 2.75f, 8.4f), 245f), (new Vector3(-6.9f, Above + 2.75f, 3.6f), 80f), (new Vector3(7.0f, Below + 2.3f, -4.1f), 270f)
            })
            {
                var root = new GameObject("Beacon").transform;
                root.SetParent(beacons, false);
                root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                SliceKit.Piece("Base", root, new Vector3(0f, -0.05f, 0f), new Vector3(0.15f, 0.04f, 0.15f), _darkMetal);
                NoShadow(Round("Dome", root, new Vector3(0f, 0.02f, 0f), 0.11f, 0.1f, redGlass));
                var head = Child(root, "Head", Vector3.zero);
                var l = NewLight("Lamp", head, Vector3.zero, LightType.Spot, new Color(1f, 0.09f, 0.04f), 130f, 14f, true);
                l.transform.localPosition = new Vector3(0f, 0f, 0.12f);
                l.transform.localRotation = Quaternion.Euler(9f, 0f, 0f);
                l.spotAngle = 52f;
                l.innerSpotAngle = 12f;
                head.gameObject.AddComponent<Beacon>().Light = l;
            }

            DriveFog();

            _fogGrade = Grade("NightSlice_FogGrade", 1.15f, 8f, -46f, -14f, new Color(0.93f, 0.97f, 1f), 0.29f, 0.6f);
            _duskGrade = Grade("NightSlice_DuskGrade", 0.7f, 12f, -22f, 8f, new Color(1f, 0.95f, 0.92f), 0.4f, 0.7f);
            _alarmGrade = Grade("NightSlice_AlarmGrade", 0.65f, 15f, -18f, 6f, new Color(1f, 0.92f, 0.89f), 0.44f, 0.7f);
            _stageGrade = Grade("NightSlice_StageGrade", 0.55f, 10f, -22f, -4f, Color.white, 0.38f, 0.5f);
        }

        private static void AddSixthLooks(PhaseDirector d)
        {
            d.Looks = d.Looks.Concat(new[]
            {
                new PhaseLook { Ambient = new Color(0.56f, 0.61f, 0.65f), Fog = new Color(0.47f, 0.51f, 0.54f), FogDensity = 0.052f, Grade = _fogGrade, Sky = SkyOf("kloofendal_misty_morning_puresky", "Sky_Fog", new Color(0.50f, 0.53f, 0.55f), 0.62f, 40f), Outside = new Color(0.80f, 0.85f, 0.88f) },
                new PhaseLook { Ambient = new Color(0.35f, 0.26f, 0.27f), Fog = new Color(0.095f, 0.042f, 0.034f), FogDensity = 0.034f, Grade = _duskGrade, Sky = SkyOf("belfast_sunset_puresky", "Sky_Dusk", new Color(0.55f, 0.27f, 0.20f), 0.62f, 200f), Outside = new Color(0.78f, 0.17f, 0.07f) }
            }).ToArray();
            d.Alarm = new PhaseLook { Sky = SkyOf("belfast_sunset_puresky", "Sky_Last", new Color(0.5f, 0.16f, 0.12f), 0.28f, 200f), Ambient = new Color(0.27f, 0.18f, 0.185f), Fog = new Color(0.05f, 0.01f, 0.008f), FogDensity = 0.042f, Grade = _alarmGrade, Outside = new Color(0.34f, 0.04f, 0.022f) };
        }

        private static Material SkyOf(string hdr, string name, Color tint, float exposure, float turn)
        {
            string path = $"{SliceKit.ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Skybox/Panoramic"));
                AssetDatabase.CreateAsset(m, path);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/ThirdParty/PolyHavenSkies/{hdr}_2k.hdr");
            if (tex == null) Report.AppendLine("MISSING sky " + hdr);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_Tint", tint);
            m.SetFloat("_Exposure", exposure);
            m.SetFloat("_Rotation", turn);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Fog lying on the drive: sheet behind sheet of it, until there is no drive.</summary>
        private static void DriveFog()
        {
            foreach (var (name, flag, six, last, c) in new[]
            {
                ("Fog_Six", "", true, false, new Color(0.60f, 0.64f, 0.67f, 0.2f)), ("Fog_Dusk", "!AlarmOn", false, true, new Color(0.36f, 0.17f, 0.13f, 0.2f)), ("Fog_Last", "AlarmOn", false, true, new Color(0.13f, 0.045f, 0.036f, 0.2f))
            })
            {
                var r = new GameObject(name).transform;
                r.SetParent(_lights, false);
                When(r.gameObject, false, false, false, flag, six, last);
                var m = SliceKit.Unlit(name, c);
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                for (int i = 0; i < 13; i++)
                {
                    float z = 12.6f + i * 0.75f + i * i * 0.045f;
                    NoShadow(SliceKit.Piece("Sheet", r, new Vector3(0f, Above + 2.4f, z), new Vector3(60f, 7f, 0.004f), m));
                }
            }
        }

        // ------------------------------------------------------------------ people

        private static void BuildSixthPeople()
        {
            Person("butler6", "管家", "Business_Male_02", new Vector3(1.0f, Above, 0.45f), 218f, "m_idle_neutral_01", "m_gestic_talk_neutral_01", false, 0f, 1f, null, true);
            Person("nurse6", "夜班护士", PursuerModel, new Vector3(2.3f, Above, 8.3f), 214f, "f_idle_neutral_01", "f_gestic_talk_neutral_01", false, 0f, 0.8f, null, true);
            Person("zhou6", "周先生", "Male_Adult_03", new Vector3(-1.42f, 0f, 5.86f), 186f, "m_idle_nervous_01", "m_gestic_listen_neutral_01", false, 0f, 1f, null, true);

            // 002 in a chair out of the dining room, with her hands in her lap.
            Vector3 seat = new Vector3(-5.75f, 0f, 8.15f);
            const float turn = 158f;
            var chair = SliceKit.Prop("dining_chair_02", _props, seat, turn, 1f, false);
            When(chair, false, false, false, "", true, true);
            NavIgnore.Add(new NavMeshBuildMarkup { root = chair.transform, ignoreFromBuild = true });
            var lin = Person("lin6", "林女士", "Female_Adult_14", seat, turn, "f_sit_chair_idle_neutral_01", "f_sit_chair_idle_neutral_01", true, 2.0f, 0.75f, null, true);
            BandageHands(lin);

            // What was left for her, where she can see it.
            var gift = new GameObject("Ampoule_Left").transform;
            gift.SetParent(_dyn, false);
            gift.position = new Vector3(-4.78f, TopOf(_props.Find("Prop_painted_wooden_nightstand").gameObject), 9.66f);
            var lying = Child(gift, "Ampoule", new Vector3(0f, 0.008f, 0f));
            lying.localRotation = Quaternion.Euler(90f, 64f, 0f);
            Made("medicine", "AmpouleLiquid", lying, Vector3.zero, 0f, _amber);
            NoShadow(Made("medicine", "AmpouleGlass", lying, Vector3.zero, 0f, _clearGlass));
            Made("medicine", "AmpouleLabel", lying, Vector3.zero, 20f);
            When(gift.gameObject, false, false, false, "GaveInhibitorToMsLin", true, false);

            // ---- the last round. Shut in, she keeps to the hall; otherwise she has the whole house to count.
            void Route(string name, params Vector3[] at)
            {
                var r = new GameObject(name).transform;
                r.SetParent(_marks, false);
                for (int i = 0; i < at.Length; i++)
                {
                    var p = Child(r, "P" + i, at[i]);
                    p.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(at[(i + 1) % at.Length] - at[i], Vector3.up));
                }
            }
            Route("PatrolLobby", new Vector3(1.2f, Above, 8.6f), new Vector3(-3.6f, Above, 5.4f), new Vector3(-5.1f, Above, 2.4f), new Vector3(-5.1f, Above, -4.1f),
                new Vector3(2.8f, Above, -4.1f), new Vector3(-5.1f, Above, -4.1f), new Vector3(-3.6f, Above, 3.0f), new Vector3(5.0f, Above, 5.2f));
            Route("PatrolLastHour", new Vector3(1.2f, Above, 8.6f), new Vector3(-4.4f, Above, 4.4f), new Vector3(-5.1f, Above, -4.1f), new Vector3(-1.0f, Above, -5.8f),
                new Vector3(0.2f, 0f, -4.1f), new Vector3(6.1f, 0f, -4.1f), new Vector3(6.1f, 0f, 4.1f), new Vector3(-6.1f, 0f, 4.1f), new Vector3(-6.1f, 0f, -4.1f), new Vector3(0.2f, 0f, -4.1f),
                new Vector3(-1.0f, Above, -5.8f), new Vector3(2.8f, Above, -4.1f), new Vector3(5.0f, Above, 5.2f));
            Points("Haunt_Lobby", new Vector3(-4.6f, Above, 0.6f), new Vector3(-3.6f, Above, 8.2f), new Vector3(5.2f, Above, 6.6f), new Vector3(0.2f, Above, 2.6f));
            Mark("Mark_LinCalls", -5.4f, 4.3f, 0f, 0f);
            Mark("Mark_FrontDoor", 0f, 9.2f, Above, 0f);
        }

        /// <summary>
        /// Gauze wound over the hands the model already has: the skin between the wrist and the
        /// first knuckles, lifted a few millimetres, with the turns of the bandage running round
        /// it. And on the right cuff, what she is looking at.
        /// </summary>
        private static void BandageHands(Npc lin)
        {
            var smr = lin.GetComponentsInChildren<SkinnedMeshRenderer>(false).OrderByDescending(r => r.sharedMesh.vertexCount).First();
            Mesh src = smr.sharedMesh;
            Vector3[] v = src.vertices, n = src.normals;
            BoneWeight[] w = src.boneWeights;
            Matrix4x4[] bind = src.bindposes;
            Transform[] bones = smr.bones;
            int Bone(string suffix) => Array.FindIndex(bones, b => b != null && b.name.EndsWith(suffix));
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var scaleM = smr.transform.lossyScale.x;
            foreach (string side in new[] { "L", "R" })
            {
                int hand = Bone(side + " Hand"), fore = Bone(side + " Forearm");
                if (hand < 0 || fore < 0) { Report.AppendLine("MISSING hand bones for the bandage"); continue; }
                Vector3 at = bind[hand].inverse.GetColumn(3), from = bind[fore].inverse.GetColumn(3);
                Vector3 axis = (at - from).normalized;
                float unit = (at - from).magnitude / Vector3.Distance(bones[hand].position, bones[fore].position);   // mesh units to the metre
                Vector3 ex = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized, ey = Vector3.Cross(axis, ex);
                var fingers = new HashSet<int>(Enumerable.Range(0, bones.Length).Where(i => bones[i] != null && bones[i].name.Contains(side + " Finger")));
                var tips = new HashSet<int>(fingers.Where(i => { string b = bones[i].name; string digits = b.Substring(b.IndexOf("Finger", StringComparison.Ordinal) + 6); return digits.Length > 1; }));
                float On(BoneWeight b, Func<int, bool> is_) => (is_(b.boneIndex0) ? b.weight0 : 0f) + (is_(b.boneIndex1) ? b.weight1 : 0f) + (is_(b.boneIndex2) ? b.weight2 : 0f) + (is_(b.boneIndex3) ? b.weight3 : 0f);
                bool Keep(int i)
                {
                    float along = Vector3.Dot(v[i] - at, axis) / unit;
                    if (along < -0.035f || along > 0.088f) return false;
                    return On(w[i], b => b == hand || b == fore || fingers.Contains(b)) > 0.6f && On(w[i], tips.Contains) < 0.35f;
                }
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    int[] tri = src.GetTriangles(s);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        if (!Keep(tri[t]) || !Keep(tri[t + 1]) || !Keep(tri[t + 2])) continue;
                        float first = 0f;
                        for (int c = 0; c < 3; c++)
                        {
                            int i = tri[t + c];
                            Vector3 d = v[i] - at;
                            float along = Vector3.Dot(d, axis) / unit, round = Mathf.Atan2(Vector3.Dot(d, ey), Vector3.Dot(d, ex)) / (2f * Mathf.PI);
                            if (c == 0) first = round;
                            else if (round - first > 0.5f) round -= 1f;
                            else if (round - first < -0.5f) round += 1f;
                            float turns = along / 0.021f + round;
                            // Each turn lies on the edge of the one before.
                            float lift = 0.0026f + 0.0012f * Mathf.Repeat(turns, 1f);
                            verts.Add(v[i] + n[i] * lift * unit);
                            norms.Add(n[i]);
                            uvs.Add(new Vector2(round * 3f, turns));
                            weights.Add(w[i]);
                        }
                    }
                }
            }
            if (verts.Count == 0) { Report.AppendLine("MISSING bandage: no skin found"); return; }
            var mesh = new Mesh { name = "LinBandages", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bind;
            mesh.SetTriangles(Enumerable.Range(0, verts.Count).ToArray(), 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            SaveMesh(mesh, "LinBandages");
            var go = new GameObject("Bandages");
            go.transform.SetParent(smr.transform.parent, false);
            go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            go.transform.localScale = smr.transform.localScale;
            var wrap = go.AddComponent<SkinnedMeshRenderer>();
            wrap.sharedMesh = mesh;
            wrap.bones = bones;
            wrap.rootBone = smr.rootBone;
            wrap.localBounds = smr.localBounds;
            wrap.updateWhenOffscreen = true;
            wrap.sharedMaterial = SliceFx.LitMaterial("Bandage", Surface("bandage.png"), new Color(0.80f, 0.72f, 0.58f), 0.06f);
            Report.AppendLine($"bandages: {verts.Count / 3} triangles off {smr.name}, scale {scaleM}");

            // ---- the scrap, laid on the cuff as it is in the pose she sits in
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Vector3[] bv = baked.vertices.Select(p => smr.transform.TransformPoint(p)).ToArray();
            int[] bt = baked.triangles;
            Transform rh = lin.RightHand, rf = rh.parent;
            Vector3 down = (rh.position - rf.position).normalized;
            Vector3 eye = lin.Face.position;
            Vector3 up_ = Vector3.ProjectOnPlane(eye - rh.position, down).normalized, across = Vector3.Cross(down, up_);
            Vector3 middle = rh.position - down * 0.055f;
            bool Hit(Vector3 o, Vector3 dir, out Vector3 point, out Vector3 normal)
            {
                float best = 0.2f;
                point = normal = Vector3.zero;
                for (int t = 0; t < bt.Length; t += 3)
                {
                    Vector3 a = bv[bt[t]], e1 = bv[bt[t + 1]] - a, e2 = bv[bt[t + 2]] - a, p = Vector3.Cross(dir, e2);
                    float det = Vector3.Dot(e1, p);
                    if (Mathf.Abs(det) < 1e-10f) continue;
                    Vector3 s = (o - a) / det, q = Vector3.Cross(s, e1);
                    float u = Vector3.Dot(s, p), m = Vector3.Dot(dir, q), d = Vector3.Dot(e2, q);
                    if (u < 0f || m < 0f || u + m > 1f || d < 0f || d > best) continue;
                    best = d;
                    point = o + dir * d;
                    normal = Vector3.Cross(e1, e2).normalized;
                    if (Vector3.Dot(normal, dir) > 0f) normal = -normal;
                }
                return best < 0.199f;
            }
            const int nx = 10, ny = 8;
            const float halfArc = 78f, length = 0.088f;
            var sv = new Vector3[nx * ny];
            var su = new Vector2[nx * ny];
            float r0 = 0.045f;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float fx = i / (nx - 1f), fy = j / (ny - 1f);
                    Vector3 outward = Quaternion.AngleAxis(Mathf.Lerp(-halfArc, halfArc, fx), down) * up_;
                    Vector3 c = middle + down * ((fy - 0.5f) * length);
                    Vector3 surface = Hit(c + outward * 0.12f, -outward, out var hitAt, out _) ? hitAt : c + outward * r0;
                    r0 = Mathf.Lerp(r0, Vector3.Dot(surface - c, outward), 0.5f);
                    // It is caught by one corner; the far edge stands off the sleeve.
                    float loose = 0.004f + 0.018f * Mathf.Pow(Mathf.Max(0f, fx - 0.45f) / 0.55f, 2f) + 0.0016f * Mathf.Sin(fx * 9f + fy * 5f);
                    sv[j * nx + i] = rf.InverseTransformPoint(surface + outward * loose);
                    su[j * nx + i] = new Vector2(fx, fy);
                }
            var st = new List<int>();
            for (int j = 0; j + 1 < ny; j++)
                for (int i = 0; i + 1 < nx; i++)
                {
                    int a = j * nx + i;
                    st.AddRange(new[] { a, a + nx, a + 1, a + 1, a + nx, a + nx + 1 });
                }
            var scrap = new Mesh { name = "CuffScrap", vertices = sv, uv = su };
            scrap.SetTriangles(st, 0);
            scrap.RecalculateNormals();
            // Facing away from the arm, whichever way the bone's axes run.
            if (Vector3.Dot(rf.TransformDirection(scrap.normals[nx * ny / 2]), up_) < 0f)
            {
                st.Reverse();
                scrap.SetTriangles(st, 0);
                scrap.RecalculateNormals();
            }
            scrap.RecalculateTangents();
            scrap.RecalculateBounds();
            SaveMesh(scrap, "CuffScrap");
            var blue = SliceFx.LitMaterial("CuffScrap", Surface("scrap.png"), new Color(0.95f, 0.95f, 1f), 0.02f);
            blue.SetFloat("_AlphaClip", 1f);
            blue.SetFloat("_Cutoff", 0.45f);
            blue.SetFloat("_Cull", 0f);
            blue.EnableKeyword("_ALPHATEST_ON");
            blue.renderQueue = (int)RenderQueue.AlphaTest;
            var patch = new GameObject("CuffScrap");
            patch.transform.SetParent(rf, false);
            patch.AddComponent<MeshFilter>().sharedMesh = scrap;
            patch.AddComponent<MeshRenderer>().sharedMaterial = blue;
            var gaze = new GameObject("Gaze").transform;
            gaze.SetParent(rf, false);
            gaze.position = middle + up_ * 0.04f;
            lin.Gaze = gaze;
        }

        private static void SaveMesh(Mesh m, string name)
        {
            string path = $"{SliceKit.ArtDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
        }

        // ------------------------------------------------------------------ sound

        private static void BuildSixthAudio(GameAudio a)
        {
            a.LiftDoor = Story("lift_door.wav");
            a.LiftRide = Story("lift_ride.wav");
            a.LiftBell = Story("lift_bell.wav");
            a.DeskBell = Story("desk_bell.wav");
            a.LockBuzz = Story("lock_buzz.wav");
            a.Bolts = Story("bolts.wav");
            a.ReaderNo = Story("reader_no.wav");
            a.FrontDoor = Story("front_door.wav");
            a.Chain = Story("gate_chain.wav");
            a.ShutterSlam = Story("shutter_slam.wav");
            a.PhoneRing = Story("phone_ring.wav");
            a.Alarm = Story("alarm.wav");
            a.RunBreath = Story("run_breath.wav");
            a.Gravel = Stories("gravel_{0}.wav", 4);
            a.GlassBreaks = Stories("glass_break_{0}.ogg", 2);
            a.Crashes = new[] { Story("metal_slam_01.ogg"), Story("metal_falling_01.ogg"), Story("metal_sheet_02.ogg") };
            Loop("Loop_Outside", new Vector3(0f, Above + 1.2f, 12.5f), Story("wind_out.wav"), 0.3f, 3f, 13f);
            When(GameObject.Find("Loop_Outside"), false, false, false, "", true, true);
        }

        // ------------------------------------------------------------------ the last pictures

        private static EndingStage.Line Say(float at, float seconds, string text, string who = "") => new EndingStage.Line { At = at, For = seconds, Who = who, Text = text };

        private static Transform Aim(Transform parent, string name, Vector3 from, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = from;
            t.rotation = Quaternion.LookRotation(at - from);
            return t;
        }

        /// <summary>A spread of the valley's paper, face up.</summary>
        private static void Newspaper(Transform parent, string file, Vector3 at, float yaw)
        {
            var go = new GameObject("Newspaper");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = SliceKit.Register(SliceFx.Sheet(new Vector2(0.56f, 0.4032f), "Sheet_" + file));
            var face = SliceFx.LitMaterial("News_" + file, Surface(file + ".png"), new Color(0.86f, 0.86f, 0.84f), 0.05f);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { face, _paper };
            // The rest of it, underneath.
            SliceKit.Piece("Pages", go.transform, new Vector3(0.003f, -0.0035f, 0.002f), new Vector3(0.556f, 0.005f, 0.4f), _paper).transform.localRotation = Quaternion.Euler(0f, 0.7f, 0f);
        }

        private static void Sheet(Transform parent, string note, Vector3 at, float yaw)
        {
            var from = GameObject.Find(note);
            var go = new GameObject("Sheet");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = from.GetComponent<MeshFilter>().sharedMesh;
            // In the house a sheet is toned down until it is picked up; here it lies under a lamp.
            var mats = from.GetComponent<MeshRenderer>().sharedMaterials;
            var lit = new Material(mats[0]);
            lit.SetColor("_BaseColor", new Color(0.86f, 0.84f, 0.8f));
            string path = $"{SliceKit.ArtDir}/Materials/End_{note}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(lit, path);
            mats[0] = lit;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        private static void BuildEndings(FirstPersonController player)
        {
            var root = new GameObject("EndingStage");
            var stage = root.AddComponent<EndingStage>();
            var camGo = new GameObject("EndingCamera") { layer = 2 };
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 80f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowHDR = true;
            cam.depth = 2f;
            cam.enabled = false;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.renderShadows = true;
            stage.StageCamera = cam;
            stage.PlayerCamera = player.PlayerCamera;
            stage.Theme = Story("ending_theme.mp3");
            // The grade and the air outlive the lamps.
            _look.transform.SetParent(null, true);
            _atmosphere.transform.SetParent(null, true);
            stage.HouseLights = _lights.gameObject;

            var cuts = new List<EndingStage.Cut>();
            AudioClip wind = Story("wind_out.wav"), siren = Story("siren_far.wav"), slam = Story("shutter_slam.wav");
            var none = new EndingStage.Move[0];
            GameObject Set(string name, Vector3 at)
            {
                var s = new GameObject(name);
                s.transform.SetParent(root.transform, false);
                s.transform.position = at;
                return s;
            }
            PhaseLook Dim(Color ambient) => new PhaseLook { Ambient = ambient, Fog = Color.black, FogDensity = 0.001f, Grade = _stageGrade, Outside = new Color(0.01f, 0.01f, 0.012f) };

            // ---- 仓皇脱身: the house behind, the road, then a kitchen table in town a week on, and the same four lines at the bottom of the page
            cuts.Add(LookBack(root.transform, Ending.Fled, slam, wind, Say(1.6f, 3.6f, "你跑出了院门，两手空空。"), Say(6.2f, 4.2f, "身后，整栋楼的闸门，一排一排地往下落。")));
            cuts.Add(DownTheRoad(root.transform, Ending.Fled, wind, Say(1.4f, 3.2f, "下山的路只有这一条。"), Say(5.2f, 3.4f, "雾里，没有人追上来。")));
            {
                var at = new Vector3(200f, 0f, 0f);
                var s = Set("End_Paper", at);
                var table = SliceKit.Prop("WoodenTable_01", s.transform, at, 0f, 1f, false);
                float top = TopOf(table) + 0.0065f;
                Newspaper(s.transform, "news_fog", at + new Vector3(0f, top, 0f), 2f);
                var cup = new GameObject("Cup").transform;
                cup.SetParent(s.transform, false);
                cup.position = at + new Vector3(-0.37f, top - 0.006f, 0.13f);
                Made("tableware", "Mug", cup, Vector3.zero, 130f);
                Made("tableware", "MugDrink", cup, Vector3.zero, 0f, _tea);
                // "Set" here is the local one; the prop helper is spelled out.
                SliceKit.Prop("round_spectacles", s.transform, at + new Vector3(0.37f, top - 0.006f, 0.06f), 205f, 1f, false);
                SliceKit.Prop("pocket_watch", s.transform, at + new Vector3(0.40f, top - 0.006f, -0.14f), 30f, 1f, false);
                var window = NewLight("Window", s.transform, at + new Vector3(-1.5f, top + 1.35f, 1.3f), LightType.Spot, new Color(0.78f, 0.86f, 0.95f), 24f, 6f, true);
                window.transform.rotation = Quaternion.LookRotation(at + new Vector3(0.05f, top, -0.02f) - window.transform.position);
                window.spotAngle = 40f;
                window.innerSpotAngle = 26f;
                window.shadowNearPlane = 0.2f;
                // A cross of glazing bars between it and the table.
                var pane = new GameObject("Bars").transform;
                pane.SetParent(s.transform, false);
                pane.SetPositionAndRotation(Vector3.Lerp(window.transform.position, at + Vector3.up * top, 0.42f), window.transform.rotation);
                SliceKit.Piece("Bar", pane, new Vector3(0.06f, 0f, 0f), new Vector3(0.035f, 2f, 0.02f), _cap);
                SliceKit.Piece("Bar", pane, new Vector3(0f, 0.13f, 0f), new Vector3(2f, 0.035f, 0.02f), _cap);
                NewLight("Room", s.transform, at + new Vector3(1.1f, top + 0.9f, -0.5f), LightType.Point, new Color(1f, 0.74f, 0.5f), 0.5f, 3f, false);
                Vector3 advert = at + new Vector3(0.128f, top, -0.112f);
                cuts.Add(new EndingStage.Cut
                {
                    Ending = Ending.Fled, Set = s, Look = Dim(new Color(0.05f, 0.055f, 0.065f)),
                    From = Aim(s.transform, "From", at + new Vector3(-0.06f, top + 0.68f, -0.44f), at + new Vector3(-0.02f, top, 0.0f)),
                    To = Aim(s.transform, "To", advert + new Vector3(0.004f, 0.33f, -0.13f), advert + new Vector3(0f, 0f, -0.012f)),
                    Fov = 44f, FovTo = 38f, Seconds = 19f, Bed = wind, BedVolume = 0.16f, Moves = none,
                    Lines = new[] { Say(2f, 4f, "一周以后。"), Say(7f, 4.6f, "报纸上说，那座山里没有出事，只是雾大。"), Say(12.6f, 5f, "最后一版的角落里，他们又在招人了。") }
                });
            }

            // ---- 失控档案: the house behind, the papers under a lamp that is not the house's, and what came up the road for them
            cuts.Add(LookBack(root.transform, Ending.Exposed, slam, wind, Say(1.6f, 3.8f, "那两张纸贴在胸口，是温的。"), Say(6.2f, 4.2f, "身后，整栋楼的闸门，一排一排地往下落。")));
            GameObject news;
            EndingStage.Cut scandal;
            {
                var at = new Vector3(220f, 0f, 0f);
                var s = Set("End_File", at);
                var table = SliceKit.Prop("metal_office_desk", s.transform, at, 0f, 1f, false);
                float top = TopOf(table) + 0.001f;
                Sheet(s.transform, "Note_ControlFile", at + new Vector3(-0.15f, top + 0.001f, 0.02f), 3f);
                Sheet(s.transform, "Note_SealNotice", at + new Vector3(0.13f, top + 0.003f, -0.015f), -5f);
                var card = new GameObject("Card").transform;
                card.SetParent(s.transform, false);
                card.SetPositionAndRotation(at + new Vector3(0.31f, top, 0.12f), Quaternion.Euler(0f, 17f, 0f));
                SliceKit.Piece("Body", card, new Vector3(0f, 0.002f, 0f), new Vector3(0.086f, 0.0022f, 0.055f), AssetDatabase.LoadAssetAtPath<Material>(SliceKit.ArtDir + "/Materials/StaffCard.mat"));
                SliceKit.Prop("vintage_stapler", s.transform, at + new Vector3(-0.42f, top, 0.16f), 70f, 1f, false);
                var lamp = NewLight("Lamp", s.transform, at + new Vector3(-0.55f, top + 0.62f, 0.34f), LightType.Spot, new Color(1f, 0.8f, 0.55f), 2.1f, 3f, true);
                lamp.transform.rotation = Quaternion.LookRotation(at + new Vector3(0f, top, 0f) - lamp.transform.position);
                lamp.spotAngle = 84f;
                lamp.innerSpotAngle = 36f;
                lamp.shadowNearPlane = 0.06f;
                var beacon = new GameObject("Beacon").transform;
                beacon.SetParent(s.transform, false);
                beacon.SetPositionAndRotation(at + new Vector3(2.4f, top + 0.75f, 1.5f), Quaternion.LookRotation(new Vector3(-2.4f, -0.6f, -1.5f)));
                var head = Child(beacon, "Head", Vector3.zero);
                var sweep = NewLight("Red", head, Vector3.zero, LightType.Spot, new Color(1f, 0.08f, 0.05f), 17f, 7f, true);
                sweep.transform.localPosition = Vector3.zero;
                sweep.transform.localRotation = Quaternion.identity;
                sweep.spotAngle = 64f;
                sweep.innerSpotAngle = 20f;
                sweep.shadowNearPlane = 0.5f;
                head.gameObject.AddComponent<Beacon>().Light = sweep;
                cuts.Add(new EndingStage.Cut
                {
                    Ending = Ending.Exposed, Set = s, Look = Dim(new Color(0.018f, 0.02f, 0.026f)),
                    From = Aim(s.transform, "From", at + new Vector3(-0.30f, top + 0.42f, -0.40f), at + new Vector3(-0.14f, top, 0.03f)),
                    To = Aim(s.transform, "To", at + new Vector3(0.16f, top + 0.40f, -0.38f), at + new Vector3(0.08f, top, 0.02f)),
                    Fov = 42f, Seconds = 14f, Bed = siren, BedVolume = 0.5f, Moves = none,
                    Lines = new[] { Say(2f, 4.4f, "天亮以前，你把那两张纸，放到了一张亮着灯的桌上。"), Say(7.6f, 4.8f, "八个编号。有人一个一个地念，有人一个一个地记。") }
                });

                cuts.Add(CarsAtTheGate(Set("End_Gate", Vector3.zero), siren, Say(1.6f, 4.2f, "警笛头一回响进了这道山谷。"), Say(6.4f, 3.4f, "雾还没有散。")));

                news = Set("End_News", at + new Vector3(0f, 0f, 20f));
                at = news.transform.position;
                SliceKit.Prop("metal_office_desk", news.transform, at, 0f, 1f, false);
                Newspaper(news.transform, "news_scandal", at + new Vector3(0f, top + 0.0065f, 0f), -2f);
                var day = NewLight("Day", news.transform, at + new Vector3(1.2f, top + 1.2f, 1.1f), LightType.Spot, new Color(0.86f, 0.9f, 0.95f), 11f, 6f, true);
                day.transform.rotation = Quaternion.LookRotation(at + new Vector3(0f, top, 0f) - day.transform.position);
                day.spotAngle = 44f;
                day.innerSpotAngle = 22f;
                day.shadowNearPlane = 0.2f;
                var f = Aim(news.transform, "From", at + new Vector3(0.12f, top + 0.46f, -0.24f), at + new Vector3(0.02f, top, 0.07f));
                var t = Aim(news.transform, "To", at + new Vector3(-0.12f, top + 0.30f, -0.12f), at + new Vector3(-0.13f, top, 0.065f));
                scandal = new EndingStage.Cut
                {
                    Ending = Ending.Exposed, Set = news, Look = Dim(new Color(0.06f, 0.065f, 0.07f)), From = f, To = t, Fov = 42f, FovTo = 38f, Seconds = 12f, Bed = siren, BedVolume = 0.22f, Moves = none,
                    Lines = new[] { Say(1.8f, 4.2f, "报纸用了整整一版。"), Say(6.6f, 4.4f, "楼里找到的人，比登记簿上的少。") }
                };
                cuts.Add(scandal);
            }

            // ---- 最后一次清醒: the house behind, then the side of it that faces down the hill
            cuts.Add(LookBack(root.transform, Ending.Lucid, slam, wind, Say(1.6f, 3.6f, "你没有马上走。"), Say(6.2f, 4.2f, "身后，整栋楼的闸门，一排一排地往下落。")));
            cuts.Add(HouseFromTheRoad(Set("End_House", new Vector3(260f, 0f, 0f)), slam, wind));
            cuts.Add(new EndingStage.Cut
            {
                Ending = Ending.Lucid, Set = news, Look = scandal.Look, From = scandal.To, To = scandal.From, Fov = 38f, FovTo = 42f, Seconds = 10.5f, Bed = wind, BedVolume = 0.16f, Moves = none,
                Lines = new[] { Say(1.6f, 3.8f, "后来的事，报纸上都写了。"), Say(5.8f, 4f, "只有那只手，没有人写。") }
            });

            // ---- 第六日入住: the gate in the morning, then the corridor at seven, and somebody new
            cuts.Add(NextMorning(root.transform, Story("day_ambience.wav"), Say(1.6f, 3.2f, "第七日，清晨。"), Say(5.4f, 3f, "静养楼照常开门。")));
            {
                var s = Set("End_Corridor", Vector3.zero);
                var you = Figure("End_You", "Construction_Male_02", s.transform, new Vector3(1.92f, 0f, 6.62f), 184f, "m_idle_neutral_01", 0f);
                foreach (var r in you.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        var m = new Material(mats[i]);
                        // The coat a darker blue; the face what little of it the corridor reaches.
                        m.SetColor("_BaseColor", mats[i].name.Contains("body") ? new Color(0.24f, 0.2f, 0.25f) : new Color(0.3f, 0.3f, 0.31f));
                        string path = $"{SliceKit.ArtDir}/Materials/End_{mats[i].name}.mat";
                        AssetDatabase.DeleteAsset(path);
                        AssetDatabase.CreateAsset(m, path);
                        mats[i] = m;
                    }
                    r.sharedMaterials = mats;
                    Report.AppendLine("end figure " + r.name + ": " + string.Join(", ", mats.Select(m => m == null ? "none" : m.name)));
                }
                TakeOffHat(you);
                var anim = you.GetComponentInChildren<Animator>();
                var chest = anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine);
                PinCard(you, chest);
                var glow = NewLight("Slit", s.transform, new Vector3(2.3f, 2.15f, 5.42f), LightType.Spot, new Color(0.95f, 0.9f, 0.8f), 3.4f, 2.6f, false);
                glow.transform.rotation = Quaternion.LookRotation(new Vector3(1.88f, 1.25f, 6.6f) - glow.transform.position);
                glow.spotAngle = 34f;
                glow.innerSpotAngle = 8f;
                var door = GameObject.Find("Door_006").GetComponent<DoorInteractable>();
                cuts.Add(new EndingStage.Cut
                {
                    Ending = Ending.CheckedIn, Set = s, InHouse = true, Door = door, Plate = MadeMesh("doorplates", "Plate_" + Plates["009"]), Walking = true,
                    Look = Object.FindFirstObjectByType<PhaseDirector>().Looks[(int)StoryPhase.DayFive],
                    From = Aim(s.transform, "From", new Vector3(-3.4f, 1.62f, 4.15f), new Vector3(1.4f, 1.5f, 4.5f)),
                    To = Aim(s.transform, "To", new Vector3(1.8f, 1.62f, 3.95f), new Vector3(1.83f, 1.5f, 6f)),
                    Fov = 58f, FovTo = 46f, Seconds = 22f, MoveSeconds = 6f, Bed = Story("day_ambience.wav"), BedVolume = 0.35f,
                    Moves = new[]
                    {
                        new EndingStage.Move { At = 7f, Sound = Story("knock.wav"), Volume = 0.8f },
                        new EndingStage.Move { What = door.HingePivot, Turn = new Vector3(0f, -74f, 0f), At = 12.2f, Seconds = 2.6f, Sound = Clip("OpenGameArt_CC0/doors_and_props/door_creak_open.wav"), Volume = 0.7f }
                    },
                    Lines = new[]
                    {
                        Say(8f, 4f, "您好，客房服务。我是今天新来的。", "09 号"),
                        Say(15f, 3.4f, "……昨晚外面很吵吗？", "008？"), Say(18.6f, 2.6f, "没有。昨晚一切安好。", "09 号")
                    }
                });
                cuts[cuts.Count - 1].Lines[1].Who = "009";
            }
            foreach (var c in cuts) if (c.Set != null) c.Set.SetActive(false);
            stage.Cuts = cuts.ToArray();
        }

        /// <summary>Somebody who only has to stand there: one clip, held or slowed.</summary>
        private static GameObject Figure(string name, string avatar, Transform parent, Vector3 at, float yaw, string clipName, float speed)
        {
            var (body, model, anim) = Body(name, avatar, 0);
            var clip = Clip("static", clipName);
            var ctrl = NewController(name);
            var st = ctrl.layers[0].stateMachine.AddState("Rest");
            st.motion = clip;
            st.speed = speed > 0f ? speed : 1f;
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (clip != null) clip.SampleAnimation(model, 1f);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            body.transform.SetParent(parent, true);
            body.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            return body;
        }

        /// <summary>He came as a builder. Whatever sits above the brow and wider than the skull stays off.</summary>
        private static void TakeOffHat(GameObject who)
        {
            foreach (var r in who.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                var baked = new Mesh();
                r.BakeMesh(baked, true);
                Mesh src = r.sharedMesh;
                Vector3[] v = baked.vertices;
                for (int i = 0; i < v.Length; i++) v[i] = who.transform.InverseTransformPoint(r.transform.TransformPoint(v[i]));
                float top = v.Max(p => p.y);
                // Shells: everything joined to everything it touches.
                var parent = Enumerable.Range(0, v.Length).ToArray();
                int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
                var seen = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < v.Length; i++)
                {
                    var key = Vector3Int.RoundToInt(v[i] * 20000f);
                    if (seen.TryGetValue(key, out int j)) parent[Find(i)] = Find(j); else seen[key] = i;
                }
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    int[] t = src.GetTriangles(s);
                    for (int k = 0; k < t.Length; k += 3) { parent[Find(t[k])] = Find(t[k + 1]); parent[Find(t[k + 1])] = Find(t[k + 2]); }
                }
                var low = new Dictionary<int, float>();
                var high = new Dictionary<int, float>();
                for (int i = 0; i < v.Length; i++)
                {
                    int g = Find(i);
                    low[g] = Mathf.Min(low.TryGetValue(g, out float a) ? a : 99f, v[i].y);
                    high[g] = Mathf.Max(high.TryGetValue(g, out float b) ? b : -99f, v[i].y);
                }
                bool Hat(int i) { int g = Find(i); return high[g] > top - 0.09f && low[g] > top - 0.24f; }
                var bare = Object.Instantiate(src);
                int gone = 0;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var keep = new List<int>();
                    int[] t = src.GetTriangles(s);
                    for (int k = 0; k < t.Length; k += 3)
                        if (Hat(t[k])) gone++; else { keep.Add(t[k]); keep.Add(t[k + 1]); keep.Add(t[k + 2]); }
                    bare.SetTriangles(keep, s);
                }
                Report.AppendLine($"hat off {r.name}: {gone} triangles, top {top:F2}, shells {string.Join(" ", low.Keys.Select(g => $"{low[g]:F2}-{high[g]:F2}"))}");
                if (gone == 0) continue;
                SaveMesh(bare, "EndFigure");
                r.sharedMesh = bare;
            }
        }

        /// <summary>The old staff card, on the breast where it was the day they were taken on.</summary>
        private static void PinCard(GameObject who, Transform chest)
        {
            Transform t = who.transform;
            var baked = new List<Vector3>();
            foreach (var r in who.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                var m = new Mesh();
                r.BakeMesh(m, true);
                baked.AddRange(m.vertices.Select(p => t.InverseTransformPoint(r.transform.TransformPoint(p))));
            }
            // The furthest forward the shirt comes, at a hand's width left of the middle.
            float h = t.InverseTransformPoint(chest.position).y + 0.10f;
            var near = baked.Where(p => Mathf.Abs(p.x + 0.085f) < 0.05f && Mathf.Abs(p.y - h) < 0.045f && p.z > 0f).ToArray();
            float z = near.Length > 0 ? near.Max(p => p.z) : 0.13f;
            var card = new GameObject("Card").transform;
            card.SetParent(t, false);
            card.localPosition = new Vector3(-0.085f, h, z + 0.006f);
            // A card's face is its upper side; stand it up and turn it to the front.
            card.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward) * Quaternion.Euler(0f, 4f, 0f);
            SliceKit.Piece("Body", card, Vector3.zero, new Vector3(0.086f, 0.0022f, 0.055f), AssetDatabase.LoadAssetAtPath<Material>(SliceKit.ArtDir + "/Materials/StaffCard.mat"));
            card.SetParent(chest, true);
        }

        private static EndingStage.Cut HouseFromTheRoad(GameObject set, AudioClip slam, AudioClip wind)
        {
            Transform s = set.transform;
            Vector3 o = s.position;
            // The same wall, stone and iron as the front has; this side only stands a storey deeper in the hill.
            var render = _fOut;
            void Own()
            {
                _geo.GetChild(_geo.childCount - 1).SetParent(s, true);
            }
            float[] at = { 2f, 5f, 8f, 11f, 14f, 17f };
            const int hers = 2;
            const float storey = 3.2f;
            _h = storey;
            const float attic = 0.45f, top = storey * 3f + attic, face = -T * 0.5f;
            for (int row = 0; row < 3; row++)
            {
                _level = row * storey;
                _h = row == 2 ? storey + attic : storey;
                Wall(o.x - 10f, o.z, o.x + 10f, o.z, _fNone, render, false, false, at.Select(WindowAt).ToArray());
                Own();
            }
            _level = 0f;
            _h = H;
            Vector3 south = Vector3.back;
            var back = Quaternion.Euler(0f, 180f, 0f);
            Moulding("PlinthRun", new Vector3(-10.2f, 0f, face), new Vector3(10.2f, 0f, face), south, s);
            for (int row = 1; row < 3; row++) Moulding("BandRun", new Vector3(-10.2f, storey * row, face), new Vector3(10.2f, storey * row, face), south, s);
            Moulding("CorniceRun", new Vector3(-10.2f, top - 0.5f, face), new Vector3(10.2f, top - 0.5f, face), south, s);
            SliceKit.Piece("Soffit", s, new Vector3(0f, top + 0.045f, -0.3f), new Vector3(21.6f, 0.09f, 1.5f), _render);
            SliceKit.Piece("Fascia", s, new Vector3(0f, top + 0.055f, -1.05f), new Vector3(21.64f, 0.17f, 0.065f), _darkMetal);
            var tiles = SliceKit.Piece("Roof", s, new Vector3(0f, top + 0.09f + 1.16f, 0.96f), new Vector3(21.6f, 0.06f, 4.64f), _roofTiles);
            tiles.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
            foreach (float x in new[] { -10.06f, 10.06f }) SliceKit.Piece("Corner", s, new Vector3(x, top * 0.5f, 3f), new Vector3(0.2f, top, 6.2f), render.Wall);
            for (int row = 0; row < 3; row++)
                foreach (float w in at)
                    Made("facade", "WindowSurround", s, new Vector3(-10f + w, storey * row + SillH, face), back);
            foreach (float x in new[] { -3.5f, 5.5f })
                Made("facade", "Downpipe", s, new Vector3(x, 0.78f, face), back).transform.localScale = new Vector3(1f, 1.34f, 1f);
            var floor = SliceKit.Textured("Ground_Forest", "forrest_ground_01", 3.4f, new Color(0.50f, 0.50f, 0.45f), 0.05f, 1.2f);
            SliceKit.Piece("Ground", s, new Vector3(0f, -0.3f, -14f), new Vector3(70f, 0.6f, 30f), floor);
            // The wood comes close on this side.
            var grown = new System.Random(2);
            float Any(float a, float b) => Mathf.Lerp(a, b, (float)grown.NextDouble());
            for (int i = 0; i < 14; i++)
            {
                var fern = Plant("fern_02", s, o + new Vector3(Any(-9.5f, 9.5f), 0f, face - Any(0.3f, 2.6f)), Any(0f, 360f), Any(0.7f, 1.2f), "abcd"[grown.Next(4)].ToString());
                NoShadow(fern);
            }
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 7; i++)
                    TreeAt(s, o + new Vector3(side * Any(11.5f, 24f), -Any(0.2f, 1f), Any(-9f, 4f)), Any(10f, 16f), grown);

            // Dark behind every window but one.
            float wx = -10f + at[hers];
            SliceKit.Piece("Dark", s, new Vector3(0f, storey * 0.5f, 0.6f), new Vector3(20f, storey, 0.1f), _cap);
            SliceKit.Piece("Dark", s, new Vector3(0f, storey * 2.5f, 0.6f), new Vector3(20f, storey, 0.1f), _cap);
            float l = wx - 1.5f, r = wx + 1.5f;
            SliceKit.Piece("Dark", s, new Vector3((-10f + l) * 0.5f, storey * 1.5f, 0.6f), new Vector3(l + 10f, storey, 0.1f), _cap);
            SliceKit.Piece("Dark", s, new Vector3((10f + r) * 0.5f, storey * 1.5f, 0.6f), new Vector3(10f - r, storey, 0.1f), _cap);
            var paper = SliceKit.Textured("Wall_Guest", "beige_wall_001", 2.0f, new Color(0.92f, 0.84f, 0.7f), 0.12f);
            SliceKit.Piece("RoomBack", s, new Vector3(wx, storey * 1.5f, 3.1f), new Vector3(3.2f, storey, 0.1f), paper);
            foreach (float x in new[] { l, r }) SliceKit.Piece("RoomSide", s, new Vector3(x, storey * 1.5f, 1.6f), new Vector3(0.1f, storey, 3.1f), paper);
            SliceKit.Piece("RoomFloor", s, new Vector3(wx, storey - 0.05f, 1.6f), new Vector3(3.2f, 0.1f, 3.1f), _furnitureWood);
            SliceKit.Piece("RoomCeiling", s, new Vector3(wx, storey * 2f - 0.3f, 1.6f), new Vector3(3.2f, 0.1f, 3.1f), _paper);
            var drapes = Curtains(o.x + wx, o.z + 0.12f, 0f, 0.72f);
            drapes.transform.SetParent(s, true);
            drapes.transform.position += Vector3.up * storey;
            var lamp = NewLight("Lamp", s, o + new Vector3(wx + 0.75f, storey + 1.9f, 1.7f), LightType.Point, new Color(1f, 0.68f, 0.38f), 11f, 8f, true);
            lamp.shadowNearPlane = 0.15f;
            NewLight("OnHerFace", s, o + new Vector3(wx + 0.5f, storey + 1.65f, 0.15f), LightType.Point, new Color(1f, 0.78f, 0.55f), 0.8f, 2f, false);
            Figure("End_Lin", "Female_Adult_14", s, o + new Vector3(wx - 0.02f, storey, 0.62f), 184f, "f_knock_door", 0.34f);

            // Dusk on the wall, from low on the left.
            var sky = NewLight("Dusk", s, o + new Vector3(-16f, 9f, -18f), LightType.Spot, new Color(0.46f, 0.47f, 0.56f), 7200f, 60f, true);
            sky.transform.rotation = Quaternion.LookRotation(new Vector3(16f, -5f, 18f));
            sky.spotAngle = 62f;
            sky.innerSpotAngle = 30f;
            sky.shadowNearPlane = 2f;

            // Every window has a steel blind in the wall above it, and they come down by rows.
            var moves = new List<EndingStage.Move>();
            float[] rowAt = { 5.0f, 7.4f, 2.6f };
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < at.Length; i++)
                {
                    var blind = Child(s, "Blind", new Vector3(-10f + at[i], storey * row + SillH + WinH + 0.01f + BlindDrop, face + 0.022f));
                    Made("facade", "WindowBlind", blind, Vector3.zero, 180f);
                    bool last = row == 1 && i == hers;
                    moves.Add(new EndingStage.Move
                    {
                        What = blind, By = new Vector3(0f, -BlindDrop, 0f), Drops = true, Seconds = last ? 0.9f : 0.42f,
                        At = last ? 14.6f : rowAt[row] + i * 0.14f,
                        Sound = last || i == 0 ? slam : null, Volume = last ? 0.9f : row == 1 ? 0.7f : 0.5f
                    });
                }
            return new EndingStage.Cut
            {
                Ending = Ending.Lucid, Set = set,
                Look = new PhaseLook { Ambient = new Color(0.035f, 0.032f, 0.036f), Fog = new Color(0.105f, 0.1f, 0.115f), FogDensity = 0.047f, Grade = _stageGrade, Outside = new Color(0.14f, 0.13f, 0.145f) },
                From = Aim(s, "From", o + new Vector3(wx - 4.4f, 1.6f, -12.5f), o + new Vector3(wx + 0.4f, 4.9f, 0f)),
                To = Aim(s, "To", o + new Vector3(wx - 1.2f, 2.9f, -7.2f), o + new Vector3(wx + 0.02f, 4.78f, 0f)),
                Fov = 42f, FovTo = 21f, Seconds = 18f, MoveSeconds = 12f, Bed = wind, BedVolume = 0.4f, Moves = moves.ToArray(),
                Lines = new[] { Say(2f, 3.8f, "朝山谷的那一面，也在一排一排地黑下去。"), Say(7.4f, 3.4f, "002。窗帘是拉开的。"), Say(11.2f, 3.2f, "她抬起手，像在送一个出远门的人。") }
            };
        }

        // ------------------------------------------------------------------ views

        private static void BuildSixthViews()
        {
            float y = Above;
            View("D6_01_Stairs_Up", 1.4f, 0f, -5.6f, 178f, -14f);
            View("D6_02_Stairs_Mid", -1.2f, 1.6f, -9.6f, 8f, -8f);
            View("D6_03_Stairs_Top", -1.5f, y, -5.8f, 130f, 24f);
            View("D6_04_BackHall_W", 5.6f, y, -4.1f, 268f, 3f);
            View("D6_05_BackHall_E", -5.8f, y, -4.2f, 88f, 3f);
            View("D6_06_Desk", -1.4f, y, -2.4f, 22f, 8f);
            View("D6_07_Butler", -0.7f, y, -0.4f, 62f, 4f);
            View("D6_08_Hall_Door", -3.4f, y, 3.2f, 28f, 2f);
            View("D6_09_Hall_Desk", 2.6f, y, 8.9f, 205f, 5f);
            View("D6_10_Lounge", -5.4f, y, 3.6f, 178f, 6f);
            View("D6_11_Nurse", 1.1f, y, 6.5f, 32f, 2f);
            View("D6_12_Lin", -5.3f, 0f, 6.3f, 344f, 14f);
            View("D6_13_Office_Outside", 4.8f, y, 5.8f, 188f, 2f);
            View("D6_14_LiftBelow", -4.2f, Below, -4.1f, 268f, 4f);
            View("D6_15_LiftIn", -7.6f, Below, -4.1f, 90f, 4f);
            View("D6_16_Corridor_S", -6.2f, 0f, -4.1f, 90f, 2f);
            View("D6_17_Corridor_W", -6.1f, 0f, -4.4f, 0f, 2f);
            View("F6_01_Hall_Door", -3.4f, y, 3.2f, 28f, 2f);
            View("F6_02_Hall_Desk", 2.6f, y, 8.9f, 205f, 5f);
            View("F6_03_Office", 4.4f, y, 3.1f, 158f, 10f);
            View("F6_04_Office_Back", 5.9f, y, -2.3f, 340f, 8f);
            View("F6_05_BackHall", 5.6f, y, -4.1f, 268f, 3f);
            View("F6_06_Lounge", -5.4f, y, 3.6f, 178f, 6f);
            View("F6_07_Gate", -0.3f, 0f, -5.5f, 130f, -2f);
            View("F6_08_Corridor_W", -6.1f, 0f, -4.4f, 0f, 2f);
            View("F6_09_FrontDoor", 0.5f, y, 7.9f, 4f, -2f);
            View("F6_10_Porch", 0f, y, 10.9f, 0f, 2f);
            View("F6_11_Dorm", -3.4f, 0f, -6.2f, 235f, 6f);
            View("A6_01_Hall_Door", -3.4f, y, 3.2f, 28f, 2f);
            View("A6_02_BackHall", 5.6f, y, -4.1f, 268f, 3f);
            View("A6_03_Corridor_S", -6.2f, 0f, -4.1f, 90f, 2f);
            View("B6_01_Hall_Dark", -3.4f, y, 3.2f, 28f, 2f);
            View("B6_02_Hall_Dark_F", 2.6f, y, 8.9f, 205f, 5f);

            Close("PD6_01_Traces", new Vector3(-0.22f, y + 1.62f, 0.55f), new Vector3(-0.22f, y + 1.06f, 1.26f));
            Close("PD6_02_Register", new Vector3(-1.72f, y + 1.6f, 0.72f), new Vector3(-1.72f, y + 1.06f, 1.32f));
            Close("PD6_03_KeyBoard", new Vector3(0.35f, y + 1.65f, -1.75f), new Vector3(0.55f, y + 1.66f, -2.87f));
            Close("PD6_04_Clock", new Vector3(0.55f, y + 2.1f, -1.7f), new Vector3(0.55f, y + 2.45f, -2.87f));
            Close("PD6_05_LinHands", new Vector3(-5.5f, 1.25f, 7.35f), new Vector3(-5.68f, 0.72f, 7.85f));
            Close("PD6_06_LinFace", new Vector3(-5.25f, 1.35f, 7.15f), new Vector3(-5.72f, 1.12f, 8.1f));
            Close("PD6_07_FrontLock", new Vector3(0.35f, y + 1.75f, 9.25f), new Vector3(0.1f, y + 2.0f, 10.2f));
            Close("PD6_08_Reader", new Vector3(1.28f, y + 1.55f, 9.45f), new Vector3(1.42f, y + 1.36f, 10.05f));
            Close("PD6_09_Staff", new Vector3(1.5f, y + 1.7f, 3.0f), new Vector3(2.87f, y + 1.72f, 2.75f));
            Close("PD6_10_LiftPanel", new Vector3(-7.95f, Below + 1.55f, -4.1f), new Vector3(-7.72f, Below + 1.25f, -3.26f));
            Close("PD6_11_LiftDial", new Vector3(-5.9f, Below + 1.9f, -4.0f), new Vector3(-7.1f, Below + 2.2f, -4.1f));
            Close("PD6_16_LiftDialNear", new Vector3(-6.55f, 1.75f, -3.95f), new Vector3(-7.1f, 2.29f, -4.1f));
            Close("PD6_12_Fuse", new Vector3(-0.7f, Below + 1.3f, 1.8f), new Vector3(-0.5f, Below + 0.4f, 2.45f));
            Close("PD6_13_FuseBox", new Vector3(-5.7f, Below + 1.6f, -4.1f), new Vector3(-6.0f, Below + 1.3f, -5.0f));
            Close("PD6_14_Call", new Vector3(-6.5f, y + 1.45f, -3.6f), new Vector3(-7.08f, y + 1.2f, -3.25f));
            Close("PD6_15_Ampoule", new Vector3(-4.95f, 1.15f, 9.1f), new Vector3(-4.75f, 0.6f, 9.7f));
            Close("PF6_01_CashBox", new Vector3(4.45f, y + 1.45f, 0.75f), new Vector3(5.1f, y + 0.8f, 0.5f));
            Close("PF6_02_Card", new Vector3(4.82f, y + 1.15f, 0.42f), new Vector3(5.1f, y + 0.8f, 0.5f));
            Close("PF6_03_Chain", new Vector3(0.9f, 1.4f, -5.7f), new Vector3(1.23f, 1.2f, -6.45f));
            Close("PF6_04_Phone", new Vector3(4.3f, y + 1.6f, 1.0f), new Vector3(3.2f, y + 1.5f, 0.95f));
        }

        private static void RenderEndings(string outDir)
        {
            var stage = Object.FindFirstObjectByType<EndingStage>();
            var director = Object.FindFirstObjectByType<PhaseDirector>();
            if (stage == null || director == null) return;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            var cam = stage.StageCamera;
            cam.enabled = true;
            for (int n = 0; n < stage.Cuts.Length; n++)
            {
                var c = stage.Cuts[n];
                foreach (var o in stage.Cuts) if (o.Set != null) o.Set.SetActive(o.Set == c.Set);
                stage.HouseLights.SetActive(c.InHouse || c.Outside);
                if (c.Outside && !c.InHouse) director.Show(new StoryState { Phase = StoryPhase.LastHour, StainWiped = true, Reckoned = true, LiftRepaired = true, FinaleLockdown = true });
                if (c.Hide != null) foreach (var h in c.Hide) if (h != null) h.SetActive(false);
                if (c.InHouse)
                {
                    director.Show(new StoryState { Phase = StoryPhase.DayFive, StainWiped = true });
                    foreach (var p in Object.FindObjectsByType<Npc>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
                }
                director.ApplyLook(c.Look);
                PhaseDirector.Open(cam, c.Look);
                foreach (var (label, k, t) in new[] { ("a", 0f, 0f), ("b", 0.55f, c.Seconds * 0.5f), ("c", 1f, c.Seconds) })
                {
                    foreach (var m in c.Moves)
                        if (m.What != null && t >= m.At + m.Seconds && label != "a")
                        {
                            m.What.localPosition += m.By;
                            m.What.localRotation *= Quaternion.Euler(m.Turn);
                        }
                    cam.transform.SetPositionAndRotation(Vector3.Lerp(c.From.position, c.To.position, k), Quaternion.Slerp(c.From.rotation, c.To.rotation, k));
                    cam.fieldOfView = Mathf.Lerp(c.Fov, c.FovTo > 0f ? c.FovTo : c.Fov, k);
                    if (label == "a") Capture(cam, rt, Path.Combine(outDir, $"end_{n}_{label}.png"));
                    Capture(cam, rt, Path.Combine(outDir, $"end_{n}_{label}.png"));
                    foreach (var m in c.Moves)
                        if (m.What != null && t >= m.At + m.Seconds && label != "a")
                        {
                            m.What.localPosition -= m.By;
                            m.What.localRotation *= Quaternion.Inverse(Quaternion.Euler(m.Turn));
                        }
                }
            }
            cam.targetTexture = null;
            cam.enabled = false;
            rt.Release();
        }
    }
}
