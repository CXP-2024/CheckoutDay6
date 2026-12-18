using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// What changes from one phase to the next: the light, the people, and the things that only
    /// mean something on one of the days. One scene holds all of it; PhaseDirector shows the
    /// part that belongs to the phase being played.
    /// </summary>
    public static partial class NightSliceBuilder
    {
        private const string StoryAudioDir = "Assets/Art/Audio/Story/";
        private static Volume _look;
        private static SceneAtmosphere _atmosphere;

        // ------------------------------------------------------------------ light

        private static VolumeProfile Grade(string name, float exposure, float contrast, float saturation, float temperature, Color filter, float vignette, float bloom)
        {
            var p = NewProfile(name);
            AddTo<Tonemapping>(p).mode.Override(TonemappingMode.ACES);
            var b = AddTo<Bloom>(p);
            b.intensity.Override(bloom);
            b.threshold.Override(0.95f);
            b.scatter.Override(0.68f);
            var v = AddTo<Vignette>(p);
            v.intensity.Override(vignette);
            v.smoothness.Override(0.45f);
            var g = AddTo<FilmGrain>(p);
            g.type.Override(FilmGrainLookup.Thin1);
            g.intensity.Override(GameHUD.FilmGrainAtRest);
            g.response.Override(0.8f);
            var c = AddTo<ColorAdjustments>(p);
            c.postExposure.Override(exposure);
            c.contrast.Override(contrast);
            c.saturation.Override(saturation);
            c.colorFilter.Override(filter);
            AddTo<WhiteBalance>(p).temperature.Override(temperature);
            AddTo<ChromaticAberration>(p).intensity.Override(0.07f);
            EditorUtility.SetDirty(p);
            return p;
        }

        private static void BuildPhaseLight()
        {
            When(GameObject.Find("Moon"), true, false, true, "", false, false);
            foreach (string off in new[] { "Sconce_N_East", "Sconce_W" }) When(GameObject.Find(off), true, false, true);
            // In the south corridor the lamp by the dormitory has died and the one past the stairs
            // is the one that flickers: whoever stands under the exit sign on night five stands
            // between the player and the light.
            When(GameObject.Find("Sconce_S_East"), true, false, false);
            When(GameObject.Find("Sconce_S_West"), true, true, false);
            Sconce("SconceLate_S_West", new Vector3(-2.5f, 1.85f, -5.1f), Vector3.forward, false, 0f, 0f);
            Sconce("SconceLate_S_East", new Vector3(2.5f, 1.85f, -5.1f), Vector3.forward, true, 11f, 0.5f);
            When(GameObject.Find("SconceLate_S_West"), false, false, true);
            When(GameObject.Find("SconceLate_S_East"), false, false, true);

            // ---- day five: a low white sun that the fog has nearly eaten, and every lamp on
            var day = new GameObject("DayLight").transform;
            day.SetParent(_lights, false);
            When(day.gameObject, false, true, false, "", false);
            var sun = NewLight("Sun", day, Vector3.up * 8f, LightType.Directional, new Color(1f, 0.9f, 0.76f), 6.5f, 0f, true);
            sun.transform.rotation = Quaternion.Euler(19f, -112f, 0f);
            sun.shadowStrength = 1f;
            sun.shadowNearPlane = 32f;
            foreach (var (x, z, yaw) in new[] { (-8.5f, -2f, 90f), (-8.5f, 2f, 90f), (-8.5f, -7.7f, 90f) })
            {
                var sky = NewLight("SkyThroughWindow", day, new Vector3(x, 2.5f, z), LightType.Spot, new Color(0.78f, 0.88f, 0.95f), 230f, 11f, true);
                sky.transform.rotation = Quaternion.Euler(24f, yaw, 0f);
                sky.spotAngle = 78f;
                sky.innerSpotAngle = 30f;
            }
            Color flat = new Color(0.86f, 0.92f, 0.9f);
            NewLight("DayFill_A", day, Vector3.up * 9f, LightType.Directional, flat, 0.42f, 0f, false).transform.rotation = Quaternion.Euler(52f, 35f, 0f);
            NewLight("DayFill_B", day, Vector3.up * 9f, LightType.Directional, flat, 0.42f, 0f, false).transform.rotation = Quaternion.Euler(52f, 215f, 0f);
            NewLight("DayFill_Up", day, Vector3.up * 9f, LightType.Directional, flat, 0.3f, 0f, false).transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            // The lamps that burn by day burn on the sixth as well, for all the good they do.
            var burn = new GameObject("DayLamps").transform;
            burn.SetParent(_lights, false);
            When(burn.gameObject, false, true, false);
            int first = _lights.childCount;
            Sconce("SconceDay_N_East", new Vector3(3.6f, 1.85f, 5.1f), Vector3.back, true, 8f, 0f);
            Sconce("SconceDay_S_East", new Vector3(2.5f, 1.85f, -5.1f), Vector3.forward, true, 8f, 0f);
            Sconce("SconceDay_W", new Vector3(-5.1f, 1.85f, 1.5f), Vector3.left, true, 7f, 0f);
            while (_lights.childCount > first)
            {
                var s = _lights.GetChild(first);
                s.SetParent(burn, true);
                s.GetComponentInChildren<Light>().shadows = LightShadows.None;
            }
            // In the corner by 008 the window is round two walls: the light there has been everywhere.
            NewLight("DayPool_008", day, new Vector3(5.7f, 2.3f, 4.0f), LightType.Point, new Color(0.95f, 0.93f, 0.85f), 3.2f, 4.5f, false);
            var chandelier = NewLight("Chandelier", day, new Vector3(11f, 1.95f, -5.9f), LightType.Point, new Color(1f, 0.78f, 0.52f), 9f, 7.5f, true);
            chandelier.shadowNearPlane = 0.3f;

            // ---- night five: the dining room has one lamp left on; the treatment room is cold and clean
            var late = new GameObject("NightFiveLight").transform;
            late.SetParent(_lights, false);
            When(late.gameObject, false, false, true, "", false);
            var oil = SliceKit.Prop("vintage_oil_lamp", late, new Vector3(11.0f, TopOf(_props.Find("Dining/Prop_dining_table").gameObject), -5.9f), 0f, 0.5f, false);
            var flame = NewLight("OilLamp", late, new Vector3(11f, SliceKit.WorldBounds(oil).center.y + 0.06f, -5.9f), LightType.Point, new Color(1f, 0.5f, 0.2f), 5f, 6f, true);
            flame.shadowNearPlane = 0.16f;
            var wick = oil.AddComponent<FlickerLight>();
            wick.Target = flame;
            wick.BaseIntensity = 5f;
            wick.Instability = 0.35f;
            // Battery lamps over the corridors, dead until the circuit is.
            var alarm = new GameObject("EmergencyLamps").transform;
            alarm.SetParent(_lights, false);
            When(alarm.gameObject, false, false, true);
            var burning = new GameObject("Burning").transform;
            burning.SetParent(alarm, false);
            var redGlass = SliceKit.Emissive("EmergencyGlass", new Color(0.4f, 0.03f, 0.02f), new Color(4.5f, 0.3f, 0.16f));
            foreach (var at in new[] { new Vector3(6.1f, H, -1.2f), new Vector3(-0.9f, H, -4.1f), new Vector3(-6.1f, H, 0.2f), new Vector3(0.5f, H, 4.1f) })
            {
                SliceKit.Piece("Case", alarm, at + Vector3.down * 0.03f, new Vector3(0.24f, 0.06f, 0.12f), _darkMetal);
                SliceKit.Piece("Glass", burning, at + Vector3.down * 0.075f, new Vector3(0.18f, 0.03f, 0.07f), redGlass).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                NewLight("Red", burning, at + Vector3.down * 0.35f, LightType.Point, new Color(1f, 0.13f, 0.07f), 2.6f, 6f, false);
            }
            burning.gameObject.SetActive(false);

            // Two tubes in the treatment room, one of them on its way out.
            var tube = SliceKit.Emissive("ClinicTube", new Color(0.85f, 0.95f, 0.9f), new Color(2.6f, 3.4f, 3.1f));
            foreach (var (n, x, z, power, sick) in new[] { ("ClinicLamp", 9.6f, 2.3f, 5.5f, 0f), ("ClinicLamp2", 12.6f, 2.3f, 5f, 0.6f) })
            {
                var fitting = new GameObject(n).transform;
                fitting.SetParent(_lights, false);
                fitting.position = new Vector3(x, H, z);
                SliceKit.Piece("Case", fitting, new Vector3(0f, -0.03f, 0f), new Vector3(0.22f, 0.06f, 1.25f), _enamel);
                var glass = SliceKit.Piece("Glass", fitting, new Vector3(0f, -0.075f, 0f), new Vector3(0.1f, 0.03f, 1.18f), tube).GetComponent<MeshRenderer>();
                glass.shadowCastingMode = ShadowCastingMode.Off;
                var l = NewLight("Light", fitting, Vector3.zero, LightType.Point, new Color(0.8f, 0.98f, 0.92f), power, 7f, true);
                l.transform.localPosition = new Vector3(0f, -0.28f, 0f);
                When(fitting.gameObject, false, true, true, "", false, false);
                if (sick <= 0f) continue;
                var f = fitting.gameObject.AddComponent<FlickerLight>();
                f.Target = l;
                f.Shade = glass;
                f.EmissionColor = new Color(2.6f, 3.4f, 3.1f);
                f.BaseIntensity = power;
                f.Instability = sick;
            }

            // ---- the service floor, the same at any hour
            void Cage(string cageName, float x, float z, float intensity, float instability)
            {
                var body = HangCeiling("pull_chain_light_socket", _lights, x, z, 1.4f, -0.45f);
                body.name = cageName;
                float y = SliceKit.WorldBounds(body).min.y;
                var bulb = Round("Bulb", body.transform, Vector3.zero, 0.055f, 0.075f, SliceKit.Emissive("CageBulb", new Color(1f, 0.85f, 0.6f), new Color(5f, 3.4f, 1.7f)));
                bulb.transform.position = new Vector3(x, y - 0.03f, z);
                var shade = bulb.GetComponent<MeshRenderer>();
                shade.shadowCastingMode = ShadowCastingMode.Off;
                var l = NewLight("Light", body.transform, Vector3.zero, LightType.Point, new Color(1f, 0.74f, 0.44f), intensity, 6.5f, true);
                l.transform.position = new Vector3(x, y - 0.12f, z);
                if (instability <= 0f) return;
                var f = body.AddComponent<FlickerLight>();
                f.Target = l;
                f.Shade = shade;
                f.EmissionColor = new Color(5f, 3.4f, 1.7f);
                f.BaseIntensity = intensity;
                f.Instability = instability;
            }
            Cage("Cage_Corridor_W", -5.2f, -4.1f, 7f, 0.7f);
            Cage("Cage_Corridor_E", 2.2f, -4.1f, 8f, 0f);
            Cage("Cage_Tools", -3.6f, 0.9f, 10f, 0f);
            Cage("Cage_Power", 1.2f, 0.4f, 7f, 0.35f);
            Cage("Cage_Stores", 5.4f, 0.2f, 5f, 0f);
            Cage("Cage_StairFoot", 1.2f, -5.75f, 3.5f, 0.5f);
            // The stairwell: one bulb on the landing half-way down.
            var well = NewLight("StairLamp", _lights, new Vector3(0f, 0.55f, -9.6f), LightType.Point, new Color(0.85f, 1f, 0.8f), 7f, 7f, true);
            var disc = Round("StairLampGlass", _lights, new Vector3(0f, 0.62f, -10.05f), 0.2f, 0.06f, SliceKit.Emissive("StairGlass", new Color(0.8f, 0.9f, 0.75f), new Color(1.8f, 2.4f, 1.6f)));
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            well.shadowNearPlane = 0.25f;

            _dayGrade = Grade("NightSlice_DayGrade", 0.95f, 6f, -30f, -4f, new Color(0.97f, 1f, 0.95f), 0.3f, 0.75f);
            _lateGrade = Grade("NightSlice_NightFiveGrade", 0.5f, 13f, -20f, -10f, new Color(0.96f, 1f, 0.98f), 0.38f, 0.55f);
        }

        private static VolumeProfile _dayGrade, _lateGrade;

        private static void BuildDirector(GameObject systems, FirstPersonController player)
        {
            systems.AddComponent<Talk>();
            var d = systems.AddComponent<PhaseDirector>();
            d.Atmosphere = _atmosphere;
            d.Grade = _look;
            d.PlayerCamera = player.PlayerCamera;
            Color night = new Color(0.012f, 0.018f, 0.034f);
            d.Looks = new[]
            {
                new PhaseLook { Ambient = _atmosphere.Ambient, Fog = RenderSettings.fogColor, FogDensity = RenderSettings.fogDensity, Grade = _look.sharedProfile, Outside = night },
                new PhaseLook { Ambient = new Color(0.46f, 0.5f, 0.48f), Fog = new Color(0.46f, 0.5f, 0.48f), FogDensity = 0.026f, Grade = _dayGrade, Outside = new Color(0.93f, 0.95f, 0.91f) },
                new PhaseLook { Ambient = new Color(0.011f, 0.014f, 0.018f), Fog = new Color(0.012f, 0.017f, 0.022f), FogDensity = 0.046f, Grade = _lateGrade, Outside = night }
            };

            AddSixthLooks(d);

            var grid = systems.AddComponent<PowerGrid>();
            var lamps = new List<Light>();
            var glows = new List<Renderer>();
            foreach (string sconce in new[] { "Sconce_N_West", "SconceLate_S_East", "Sconce_E" })
            {
                var root = _lights.Find(sconce);
                lamps.Add(root.GetComponentInChildren<Light>());
                glows.Add(root.Find("Shade").GetComponent<Renderer>());
            }
            foreach (string clinic in new[] { "ClinicLamp", "ClinicLamp2" })
            {
                lamps.Add(_lights.Find(clinic).GetComponentInChildren<Light>());
                glows.Add(_lights.Find(clinic + "/Glass").GetComponent<Renderer>());
            }
            foreach (string lamp in new[] { "DormLamp", "DormFill", "ArchiveLamp", "PantryGlow" }) lamps.Add(_lights.Find(lamp).GetComponent<Light>());
            // The bulbs of the two desk lamps: the model's own material glows by itself.
            foreach (Transform p in _props)
                if (p.name == "Prop_desk_lamp_arm_01")
                    foreach (var r in p.GetComponentsInChildren<Renderer>())
                        foreach (var m in r.sharedMaterials)
                            if (m != null && m.name.EndsWith("_light")) glows.Add(r);
            // The cold cabinet is not on it: medicine has a battery of its own. In a dark
            // treatment room it is the one thing that can be seen from the door.
            grid.Lights = lamps.ToArray();
            grid.Glows = glows.ToArray();
            grid.Emergency = _lights.Find("EmergencyLamps/Burning").gameObject;
            grid.LockLamp = _dyn.Find("MagLock/Live/LockLamp").gameObject;
            grid.RepairPoint = _marks.Find("Mark_Breaker");
            grid.Box = _dyn.Find("Use_breaker");
        }

        // ------------------------------------------------------------------ people

        private static Transform _people;

        private static (GameObject root, GameObject model, Animator anim) Body(string name, string avatar, int layer)
        {
            var root = new GameObject(name) { layer = layer };
            root.transform.SetParent(_people, false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{AvatarDir}/{avatar}/Export/{avatar}.fbx");
            if (prefab == null) Report.AppendLine("MISSING AVATAR " + avatar);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            SliceKit.SetLayerRecursive(model, layer);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.applyRootMotion = false;
            return (root, model, anim);
        }

        private static AnimatorController NewController(string name)
        {
            string path = SliceKit.ArtDir + "/" + name + ".controller";
            AssetDatabase.DeleteAsset(path);
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static Npc Person(string id, string displayName, string avatar, Vector3 at, float yaw, string rest, string talk, bool seated = false, float tremor = 0f, float attention = 0.8f, string fidget = null, bool sixth = false)
        {
            var (root, model, anim) = Body("Npc_" + id, avatar, 0);
            AnimationClip restClip = Clip("static", rest), talkClip = Clip("static", talk);
            var ctrl = NewController("Npc_" + id);
            var sm = ctrl.layers[0].stateMachine;
            var a = sm.AddState("Rest");
            a.motion = restClip;
            sm.AddState("Talk").motion = talkClip;
            AnimationClip fidgetClip = fidget != null ? Clip("static", fidget) : null;
            if (fidgetClip != null) sm.AddState("Fidget").motion = fidgetClip;
            sm.defaultState = a;
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var npc = root.AddComponent<Npc>();
            npc.Id = id;
            npc.DisplayName = displayName;
            npc.Anim = anim;
            npc.Head = head;
            npc.Jaw = FindDeep(model.transform, "Jaw");
            if (npc.Jaw != null) npc.JawShut = npc.Jaw.localRotation;
            if (npc.Jaw == null) Report.AppendLine("WARNING no jaw bone in " + avatar);
            npc.Attention = attention;
            npc.Tremor = tremor;
            // In the rest pose the face looks where the body does: hang the point to look at there.
            var face = Child(head, "Face", Vector3.zero);
            face.SetPositionAndRotation(head.position + new Vector3(0f, 0.075f, 0.1f), Quaternion.identity);
            npc.Face = face;
            npc.RightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            npc.LeftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            if (fidgetClip != null) { npc.Fidget = "Fidget"; npc.FidgetSeconds = fidgetClip.length; }
            if (restClip != null) restClip.SampleAnimation(model, 1f);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var body = root.AddComponent<CapsuleCollider>();
            body.radius = seated ? 0.3f : 0.27f;
            body.height = seated ? 1.35f : 1.75f;
            body.center = new Vector3(0f, body.height * 0.5f, 0f);
            NavIgnore.Add(new NavMeshBuildMarkup { root = root.transform, ignoreFromBuild = true });
            if (seated) Report.AppendLine($"seated {id}: hips {anim.GetBoneTransform(HumanBodyBones.Hips).position.y:F2}, hands {anim.GetBoneTransform(HumanBodyBones.LeftHand).position.ToString("F2")} {anim.GetBoneTransform(HumanBodyBones.RightHand).position.ToString("F2")}");
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            When(root, false, !sixth, false, "", sixth, false);
            return npc;
        }

        private static void BuildPeople()
        {
            _people = Group("People");
            Person("butler", "管家", "Business_Male_02", new Vector3(8.95f, 0f, -3.05f), 238f, "m_idle_neutral_01", "m_gestic_talk_neutral_01", false, 0f, 1f);
            Person("nurse", "夜班护士", PursuerModel, new Vector3(6.78f, 0f, -0.85f), 285f, "f_idle_neutral_01", "f_gestic_talk_neutral_01");
            Person("lin", "林女士", "Female_Adult_14", new Vector3(-5.15f, 0f, 8.35f), 190f, "f_idle_nervous_01", "f_gestic_talk_sad_01", false, 2.4f, 0.8f, "f_idle_touch_face_01");
            Person("zhou", "周先生", "Male_Adult_03", new Vector3(-1.42f, 0f, 5.86f), 186f, "m_idle_nervous_01", "m_gestic_listen_neutral_01", false, 0f, 1f);
            Person("guest_a", "女住客", "Female_Adult_09", new Vector3(9.98f, 0f, -5.35f), 90f, "f_sit_table_idle_neutral_01", "f_sit_table_idle_touch_face", true);
            Person("guest_b", "埋头吃饭的住客", "Male_Adult_13", new Vector3(12.02f, 0f, -6.55f), 270f, "m_sit_table_idle_nervous_01", "m_sit_table_idle_nervous_01", true, 0f, 0f);
            Person("guest_c", "男住客", "Male_Adult_14", new Vector3(12.02f, 0f, -5.35f), 270f, "m_sit_table_idle_neutral_01", "m_sit_table_idle_neutral_01", true);

            var lin = Infected("lin", "林女士", "Female_Adult_14", "lin_infected_head.png", new Vector3(-4.6f, 0f, 7.4f), 160f, "f_idle_drunk_01", "f_walk_drunk", "sit_ground_crying", 1f);
            lin.Weeps = true;
            lin.Haunts = Points("Haunt_Lin", new Vector3(-5.6f, 0f, 7f), new Vector3(-6.1f, 0f, 3.9f), new Vector3(-1.5f, 0f, 4.1f), new Vector3(2.4f, 0f, 4.1f), new Vector3(-6.1f, 0f, -1.2f), new Vector3(0.6f, 0f, -4.1f));
            var man = Infected("guest_b", "那个住客", "Male_Adult_13", "guest_b_infected_head.png", new Vector3(12.6f, 0f, -8.1f), 200f, "zombie_idle_2", "zombie_walk", "death_b", 1.1f);
            man.SightRange = 7.5f;
            man.Damage = 40f;
            man.RunSpeed = 3.8f;
            man.Haunts = Points("Haunt_GuestB", new Vector3(12.9f, 0f, -7.9f), new Vector3(8.7f, 0f, -8.3f), new Vector3(8.8f, 0f, -3.3f), new Vector3(12.8f, 0f, -3.2f));

            // Night five's round. The points below are only walked when the tool room has been robbed.
            var route = new GameObject("PatrolNightFive").transform;
            route.SetParent(_marks, false);
            foreach (var (n, p) in new[]
            {
                ("P0", new Vector3(6.1f, 0f, 4.1f)), ("P1", new Vector3(-6.1f, 0f, 4.1f)), ("P2", new Vector3(-6.1f, 0f, -4.1f)), ("P3", new Vector3(0.2f, 0f, -4.1f)),
                ("Below0", new Vector3(0f, Below, -4.1f)), ("Below1", new Vector3(1.0f, Below, 0.6f)), ("Below2", new Vector3(-2.6f, Below, 0.8f)), ("Below3", new Vector3(-5.6f, Below, -4.1f)),
                ("P4", new Vector3(5.9f, 0f, -4.1f)), ("P5", new Vector3(8.7f, 0f, -3.6f)), ("P6", new Vector3(6.1f, 0f, -0.6f))
            }) Child(route, n, p);
            Mark("Mark_MeetLin", 0.8f, -4.1f, 0f, 90f);
            Mark("Mark_MeetNurse", 6.1f, 1.8f, 0f, 180f);
        }

        private static Transform[] Points(string name, params Vector3[] at)
        {
            var root = new GameObject(name).transform;
            root.SetParent(_marks, false);
            return at.Select((p, i) => Child(root, "H" + i, p)).ToArray();
        }

        /// <summary>
        /// How fast a walk goes over the ground, measured off the clip: the foot that is down
        /// travels backwards under the hips at the speed the body goes forwards.
        /// </summary>
        private static float Stride(GameObject model, Animator anim, AnimationClip clip)
        {
            Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips), l = anim.GetBoneTransform(HumanBodyBones.LeftFoot), r = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            const int n = 60;
            float sum = 0f, dt = clip.length / n, z0 = 0f;
            int count = 0;
            float pl = 0f, pr = 0f;
            for (int i = 0; i <= n; i++)
            {
                clip.SampleAnimation(model, i * dt);
                float a = l.position.z - hips.position.z, b = r.position.z - hips.position.z;
                if (i == 0) z0 = hips.position.z;
                else
                {
                    float v = l.position.y < r.position.y ? (pl - a) / dt : (pr - b) / dt;
                    if (v > 0f) { sum += v; count++; }
                }
                pl = a;
                pr = b;
            }
            float speed = count == 0 ? 1f : sum / count, drift = hips.position.z - z0;
            Report.AppendLine($"stride {clip.name}: {speed:F2} m/s, hips drift {drift:F2} m per loop");
            return Mathf.Max(0.2f, speed);
        }

        private static InfectedAI Infected(string id, string displayName, string avatar, string face, Vector3 at, float yaw, string idleName, string walkName, string downName, float downSpeed)
        {
            var (root, model, anim) = Body("Infected_" + id, avatar, 2);
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            string facePath = "Assets/Art/Characters/" + face;
            var skin = AssetDatabase.LoadAssetAtPath<Texture2D>(facePath);
            if (skin == null) Report.AppendLine("MISSING " + facePath + " (run Tools/CharacterArt/make_infected_heads.py)");
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    bool isHead = mats[i].name.EndsWith("_head");
                    var m = new Material(mats[i]);
                    if (isHead && skin != null) m.SetTexture("_BaseMap", skin);
                    m.SetColor("_BaseColor", isHead ? new Color(0.86f, 0.86f, 0.84f) : new Color(0.44f, 0.41f, 0.38f));
                    m.SetFloat("_SpecularHighlights", 0f);
                    m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    string path = $"{SliceKit.ArtDir}/Materials/Infected_{mats[i].name}.mat";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(m, path);
                    mats[i] = m;
                }
                smr.sharedMaterials = mats;
            }

            AnimationClip Get(string clip)
            {
                var c = ClipLab.LoadClip(clip) ?? Clip("xy", clip);
                if (c == null) Report.AppendLine("MISSING CLIP " + clip);
                return c;
            }
            AnimationClip idle = Get(idleName), walk = Get(walkName), run = Get("zombie_run"), down = Get(downName);
            var ai = root.AddComponent<InfectedAI>();
            ai.Id = id;
            ai.DisplayName = displayName;

            var ctrl = NewController("Infected_" + id);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var move = ctrl.CreateBlendTreeInController("Move", out BlendTree tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, ai.WalkSpeed);
            tree.AddChild(walk, ai.StalkSpeed + 0.2f);
            tree.AddChild(run, ai.RunSpeed);
            float vWalk = Stride(model, anim, walk), vRun = Stride(model, anim, run);
            var kids = tree.children;
            kids[1].timeScale = Mathf.Clamp(ai.WalkSpeed / vWalk, 0.5f, 2.5f);
            kids[2].timeScale = Mathf.Clamp((ai.StalkSpeed + 0.2f) / vWalk, 0.6f, 3f);
            kids[3].timeScale = Mathf.Clamp(ai.RunSpeed / vRun, 0.6f, 2f);
            tree.children = kids;
            var sm = ctrl.layers[0].stateMachine;
            sm.defaultState = move;
            foreach (var (state, clip, speed) in new[]
            {
                ("Scream", Get("zombie_yell"), 2.6f), ("Attack", Get("zombie_scratch"), 1.7f), ("Cower", Get("reject"), 1.5f), ("Down", down, downSpeed), ("Rise", Get("zombie_rise"), 1.45f)
            })
            {
                var st = sm.AddState(state);
                st.motion = clip;
                st.speed = speed;
                if (state == "Down") continue;
                // Whatever it was, it ends in them moving again; the script usually gets there first.
                var back = st.AddTransition(move);
                back.hasExitTime = true;
                back.exitTime = 0.97f;
                back.duration = 0.2f;
            }
            anim.runtimeAnimatorController = ctrl;
            if (idle != null) idle.SampleAnimation(model, 0f);
            // Sampling moves the model as well as bending it.
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.3f;
            agent.height = 1.75f;
            agent.angularSpeed = 260f;
            agent.acceleration = 10f;
            agent.stoppingDistance = 0.2f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
            agent.enabled = false;
            var body = root.AddComponent<CapsuleCollider>();
            body.radius = 0.26f;
            body.height = 1.7f;
            body.center = new Vector3(0f, 0.85f, 0f);
            ai.Agent = agent;
            ai.Anim = anim;
            ai.Eye = Child(root.transform, "Eye", new Vector3(0f, 1.52f, 0.12f));
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            // Who was given the last ampoule does not walk on the last night.
            When(root, false, false, true, id == "lin" ? "!GaveInhibitorToMsLin" : "");
            return ai;
        }

        // ------------------------------------------------------------------ sound

        private static AudioClip Story(string file)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(StoryAudioDir + file);
            if (clip == null) Report.AppendLine("MISSING AUDIO " + file + " (run Tools/StoryAudio/make_story_audio.py)");
            return clip;
        }

        private static AudioClip[] Stories(string pattern, int count) => Enumerable.Range(0, count).Select(i => Story(string.Format(pattern, i))).Where(c => c != null).ToArray();

        private static void BuildStoryAudio(GameAudio a)
        {
            a.InfectedIdle = Stories("moan_{0}.wav", 5);
            a.InfectedHunt = Stories("hunt_{0}.wav", 6);
            a.Screams = Stories("scream_{0}.wav", 2);
            a.BareSteps = Stories("bare_step_{0}.wav", 5);
            a.Weeping = Story("weeping.ogg");
            a.BodyFall = Story("body_fall.wav");
            a.KnockWood = Story("knock.wav");
            a.TraySounds = Stories("tray_{0}.wav", 2);
            a.CupDown = Story("cup.ogg");
            a.Bulb = Story("bulb.wav");
            a.Cloth = Story("cloth.wav");
            a.MetalHits = new[] { Story("metal_hit_01.ogg"), Story("metal_hit_02.ogg"), Story("metal_hit_04.ogg") };
            a.WoodCracks = new[] { Story("wood_breaking_01.ogg"), Story("wood_breaking_02.ogg") };
            a.Ladder = Story("ladder.wav");
            a.PowerOff = Story("power_off.ogg");
            a.BreakerClack = Story("breaker.wav");
            a.Kettle = Story("kettle.wav");
            a.DayAmbience = Story("day_ambience.wav");

            When(GameObject.Find("Loop_008_Presence"), true, false, true);
            When(GameObject.Find("Loop_008_Drip"), true, true, true, "!StainWiped");
            Loop("Loop_Gramophone", new Vector3(13.6f, 0.9f, -1.9f), Story("gramophone.ogg"), 0.34f, 1.2f, 15f);
            When(GameObject.Find("Loop_Gramophone"), false, true, false, "", false);
            Loop("Loop_Cutlery", new Vector3(11f, 0.9f, -5.9f), Story("cutlery.wav"), 0.3f, 1f, 8f);
            When(GameObject.Find("Loop_Cutlery"), false, true, false, "", false);
        }

        // ------------------------------------------------------------------ views

        private static void View(string name, float x, float y, float z, float yaw, float pitch)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_views, false);
            t.position = new Vector3(x, y + 1.62f, z);
            t.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        /// <summary>Views whose name starts with D5 or N5 are rendered with the building dressed for that phase.</summary>
        private static void BuildPhaseViews()
        {
            View("D5_01_Dining", 7.9f, 0f, -3.7f, 128f, 6f);
            View("D5_02_Dining_Back", 13.3f, 0f, -9.4f, 320f, 6f);
            View("D5_03_Butler", 7.75f, 0f, -3.65f, 62f, 2f);
            View("D5_04_Trays", 8.7f, 0f, -7.4f, 268f, 26f);
            View("D5_05_Lin", -5.4f, 0f, 5.8f, 4f, 4f);
            View("D5_06_Room002", -4.1f, 0f, 9.4f, 222f, 10f);
            View("D5_07_Corridor_South", -6.2f, 0f, -4.1f, 90f, 2f);
            View("D5_08_Corridor_East", 6.1f, 0f, -4.4f, 0f, 2f);
            View("D5_09_Stain", 4.6f, 0f, 3.7f, 45f, 34f);
            View("D5_10_Stairs_Top", 0f, 0f, -5.6f, 200f, 22f);
            View("D5_11_Stairs_Gate", -0.2f, 0f, -5.5f, 140f, -4f);
            View("D5_12_Stairs_Mid", 1.5f, -1.6f, -9.6f, 330f, 18f);
            View("D5_13_Stairs_Foot", 0.3f, Below, -5.5f, 215f, 14f);
            View("D5_14_Below_Corridor", 6.6f, Below, -4.1f, 270f, 2f);
            View("D5_15_Tools", -4.1f, Below, -2.4f, 8f, 6f);
            View("D5_16_Tools_Bench", -3.3f, Below, 1.2f, 4f, 2f);
            View("D5_17_Power", 1.2f, Below, 0.6f, 0f, 4f);
            View("D5_18_Stores", 4.2f, Below, -2.2f, 35f, 6f);
            View("D5_19_Dorm", -3.4f, 0f, -6.2f, 235f, 6f);
            View("D5_20_Nurse", 5.5f, 0f, -1.9f, 48f, 3f);
            View("D5_21_Zhou", -1.9f, 0f, 4.2f, 20f, 0f);
            View("N5_01_Meet", -4.4f, 0f, -4.4f, 88f, 2f);
            View("N5_02_Dining_F", 7.9f, 0f, -3.7f, 132f, 6f);
            View("N5_03_Treatment", 7.8f, 0f, 0.2f, 62f, 8f);
            View("N5_04_Treatment_Cold", 9.4f, 0f, 1.6f, 188f, 12f);
            View("N5_05_Treatment_Cups", 9.0f, 0f, 2.1f, 270f, 24f);
            View("N5_06_Room002_F", -5.4f, 0f, 5.8f, 4f, 8f);
            View("N5_07_LockLamp", 5.7f, 0f, -1.6f, 40f, 2f);
            View("N5_08_Grate_F", -1.2f, Below, -5.5f, 182f, 30f);
            View("N5_09_Ladder_F", -2.7f, Below, 1.3f, 80f, -6f);
            View("N5_10_Hatch_F", -2.5f, 0f, 1.2f, 85f, 40f);
            View("N5_11_Desk", 10.4f, 0f, 3.2f, 0f, 26f);
            View("N5_12_LinFace_F", -4.05f, 0f, 5.9f, 340f, 2f);
            View("N5_13_GuestB_F", 11.9f, 0f, -9.3f, 32f, 2f);
            View("N5_14_Couch", 11.2f, 0f, 2.2f, 100f, 18f);
            View("D5_22_Lift", -4.2f, Below, -4.1f, 268f, 4f);
            View("D5_23_Guests", 10.9f, 0f, -3.6f, 178f, 14f);
            View("D5_24_Badge", 5.3f, 0f, 4.2f, 0f, 62f);
            BuildCloseViews();
        }

        /// <summary>A close look at one thing: for judging how it is made, not for playing from.</summary>
        private static void Close(string name, Vector3 from, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_views, false);
            t.position = from;
            t.rotation = Quaternion.LookRotation(at - from);
        }

        /// <summary>Everything made here rather than scanned, from as near as a player gets.</summary>
        private static void BuildCloseViews()
        {
            Close("PN5_01_Cabinet", new Vector3(8.35f, 1.5f, 0.75f), new Vector3(9.05f, 1.0f, -1.0f));
            Close("PN5_02_Vial", new Vector3(9.0f, 1.32f, -0.2f), new Vector3(9.04f, 1.12f, -0.85f));
            Close("PN5_03_Cups", new Vector3(8.35f, 1.35f, 2.0f), new Vector3(7.62f, 0.8f, 2.08f));
            Close("PN5_04_Couch", new Vector3(11.5f, 1.45f, 2.1f), new Vector3(13.0f, 0.5f, 1.2f));
            Close("PD5_01_Tray", new Vector3(8.35f, 1.5f, -7.25f), new Vector3(7.62f, 0.97f, -7.3f));
            Close("PD5_02_Tea", new Vector3(8.25f, 1.35f, -8.15f), new Vector3(7.64f, 0.98f, -8.3f));
            Close("PD5_03_Setting", new Vector3(10.15f, 1.35f, -5.75f), new Vector3(10.75f, 0.75f, -6.5f));
            Close("PD5_04_Curtain", new Vector3(12.1f, 1.6f, -4.7f), new Vector3(14.0f, 1.35f, -5.8f));
            Close("PD5_05_Bedside", new Vector3(-5.1f, 1.4f, 8.8f), new Vector3(-4.55f, 0.75f, 9.8f));
            Close("PD5_06_WallLamp", new Vector3(-4.75f, 1.65f, 7.3f), new Vector3(-3.8f, 1.6f, 7.9f));
            Close("PD5_07_StandLamp", new Vector3(-5.5f, 1.5f, 8.3f), new Vector3(-6.75f, 1.0f, 7.2f));
            Close("PD5_08_Badge", new Vector3(5.3f, 0.5f, 4.45f), new Vector3(5.32f, 0f, 4.86f));
            Close("PD5_09_Breaker", new Vector3(0.75f, Below + 1.55f, 1.55f), new Vector3(1.2f, Below + 1.35f, 2.6f));
            Close("PD5_10_Lift", new Vector3(-5.5f, Below + 1.6f, -3.7f), new Vector3(-7.1f, Below + 1.3f, -4.1f));
            Close("PD5_11_Ladder", new Vector3(-2.75f, Below + 1.6f, 0.7f), new Vector3(-1.25f, Below + 1.7f, 1.5f));
            Close("P_01_Sconce", new Vector3(-3.05f, 1.75f, 4.25f), new Vector3(-3.6f, 1.82f, 5.0f));
            Close("P_01b_SconceDead_F", new Vector3(4.1f, 1.75f, 4.3f), new Vector3(3.6f, 1.82f, 5.0f));
            Close("P_08_Lever_F", new Vector3(5.65f, 1.35f, 4.4f), new Vector3(5.75f, 1.04f, 5.15f));
            Close("P_09_Key_F", new Vector3(-3.95f, 1.40f, -2.3f), new Vector3(-4.48f, 1.17f, -2.43f));
            Close("PD5_12_Padlock", new Vector3(1.45f, 1.3f, -5.75f), new Vector3(1.23f, 1.03f, -6.4f));
            Close("PN5_05_Lock", new Vector3(6.3f, 1.55f, 0.45f), new Vector3(7.08f, 1.45f, 0.92f));
            Close("P_02_StaffBed_F", new Vector3(-4.4f, 1.55f, -8.1f), new Vector3(-5.9f, 0.45f, -9.5f));
            Close("P_03_Linen_F", new Vector3(-3.4f, 1.5f, -0.2f), new Vector3(-4.6f, 0.95f, 0.5f));
            Close("P_04_Wardrobe_F", new Vector3(-4.1f, 1.55f, -8.2f), new Vector3(-3.3f, 1.0f, -9.6f));
            Close("P_05_Crate_F", new Vector3(-2.2f, 1.5f, 0.6f), new Vector3(-3.5f, 0.45f, 1.7f));
            Close("P_06_Hatch_F", new Vector3(-2.2f, 1.4f, 0.8f), new Vector3(-1.35f, 0f, 1.35f));
            Close("P_07_Door_F", new Vector3(4.6f, 1.6f, 4.0f), new Vector3(5.5f, 1.15f, 5.2f));
            // The plates on the doors, by day and by torchlight, close to and from where one stands to open them.
            Close("PD5_20_Plate005", new Vector3(-1.9f, 1.65f, 4.93f), new Vector3(-1.8f, 1.62f, 5.18f));
            Close("PD5_21_Plate005_Far", new Vector3(-2.5f, 1.62f, 3.9f), new Vector3(-1.8f, 1.5f, 5.18f));
            Close("PD5_22_PlateDorm", new Vector3(-4.68f, 1.65f, -4.88f), new Vector3(-4.8f, 1.62f, -5.18f));
            Close("P_20_Plate008_F", new Vector3(5.25f, 1.66f, 4.6f), new Vector3(5.4f, 1.62f, 5.18f));
            Close("P_21_PlateStairs_F", new Vector3(0.3f, 1.62f, -4.0f), new Vector3(0f, 1.5f, -5.18f));
            Close("P_22_PlatePower_F", new Vector3(1.35f, Below + 1.66f, -3.5f), new Vector3(1.2f, Below + 1.62f, -3.02f));
            Close("PD6_20_PlateOffice", new Vector3(4.1f, Above + 1.64f, 4.5f), new Vector3(4.3f, Above + 1.62f, 3.82f));
        }

        private static string _viewPhase;

        private static void DressForView(string name)
        {
            name = name.TrimStart('P');
            // D and N by day and by night, F the last hour, A with the alarm, B with the breaker pulled.
            string key = name.Length > 2 && "DNFAB".IndexOf(name[0]) >= 0 && char.IsDigit(name[1]) ? name.Substring(0, 2) : "N4";
            var phase = key == "D5" ? StoryPhase.DayFive : key == "N5" ? StoryPhase.NightFive : key == "D6" ? StoryPhase.DaySix : key[1] == '6' ? StoryPhase.LastHour : StoryPhase.NightFour;
            var d = Object.FindFirstObjectByType<PhaseDirector>();
            if (d == null || key == _viewPhase) return;
            _viewPhase = key;
            var s = new StoryState { Phase = phase };
            if (phase == StoryPhase.NightFive) { s.StainWiped = true; s.Tool = ToolAction.Stashed; }
            if (phase == StoryPhase.DaySix)
            {
                s.StainWiped = s.Reckoned = s.PriedTreatment = s.ShortcutOpened = s.WroteBlood = s.RefusedTea = s.HasCrowbar = s.GaveInhibitorToMsLin = true;
                s.Tool = ToolAction.Loud;
            }
            if (phase == StoryPhase.LastHour)
            {
                s.StainWiped = s.Reckoned = s.LiftRepaired = s.FinaleLockdown = s.GaveUpFile = true;
                s.AlarmOn = key == "A6";
            }
            foreach (var clock in Object.FindObjectsByType<Beacon>(FindObjectsInactive.Include, FindObjectsSortMode.None)) clock.enabled = true;
            d.Show(s);
            if (key == "A6") d.ApplyLook(d.Alarm); else d.ApplyLook(phase);
            var front = Object.FindFirstObjectByType<PowerCircuit>(FindObjectsInactive.Include);
            foreach (var l in front.Lights) l.enabled = key != "B6";
            front.Emergency.SetActive(key == "B6");
            front.LockLamp.SetActive(key != "B6");
            var dark = new MaterialPropertyBlock();
            dark.SetColor("_EmissionColor", Color.black);
            foreach (var g in front.Glows) g.SetPropertyBlock(key == "B6" ? dark : null);
            foreach (var clock in Object.FindObjectsByType<WallClock>(FindObjectsInactive.Include, FindObjectsSortMode.None)) clock.Show(phase == StoryPhase.LastHour ? 17.55f * 3600f : 7.8f * 3600f);
            foreach (string door in new[] { "Door_Dining", "Door_002" })
                GameObject.Find(door).transform.Find("Hinge").localRotation = Quaternion.Euler(0f, phase == StoryPhase.NightFour ? 0f : door == "Door_002" ? -100f : 100f, 0f);
        }
    }
}
