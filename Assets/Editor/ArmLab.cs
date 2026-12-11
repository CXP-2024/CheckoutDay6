using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Pose lab: draws the player's hands and arms from the player's own camera, in plain
    /// light, without building or running the game. Every finger pose is shown from both
    /// sides, and every scripted hand position is staged with stand-in props, so a pose can
    /// be judged by eye (and by its joint angles in the report) before anyone plays it.
    ///
    /// Unity -batchmode -executeMethod CheckoutDay6.Editor.ArmLab.RenderBatch -ckOut dir
    /// </summary>
    public static class ArmLab
    {
        private const bool L = true, R = false;

        private static Camera _cam;
        private static ViewArms _arms;
        private static string _out;
        private static StringBuilder _report;
        private static readonly List<GameObject> Props = new List<GameObject>();
        private static Material _wood, _wall, _metal, _paper;

        public static void RenderBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ckOut");
            _out = at >= 0 && at + 1 < args.Length ? args[at + 1].Trim('"') : "Temp/ArmLab";
            Directory.CreateDirectory(_out);
            _report = new StringBuilder();
            try
            {
                Run();
            }
            catch (Exception e)
            {
                _report.AppendLine("EXCEPTION " + e);
                Debug.LogException(e);
            }
            File.WriteAllText(Path.Combine(_out, "build_report.txt"), _report.ToString());
        }

        private static Material Mat(Color c, float smooth = 0.2f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        private static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.34f, 0.37f);
            RenderSettings.fog = false;

            var sun = new GameObject("Key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(38f, -28f, 0f);
            sun.shadows = LightShadows.Soft;

            var camGo = new GameObject("PlayerCamera");
            _cam = camGo.AddComponent<Camera>();
            _cam.fieldOfView = 68f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 40f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.2f, 0.21f, 0.24f);
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var torch = new GameObject("Flashlight").AddComponent<Light>();
            torch.transform.SetParent(camGo.transform, false);
            torch.type = LightType.Spot;
            torch.enabled = false;

            // More finger poses after the real ones, to compare: a fist, a tight hold, a flat hand.
            HandPoseBaker.Digit D(float a1, float sp, float a2, float a3) => new HandPoseBaker.Digit(a1, sp, a2, a3);
            var probes = new List<HandPoseBaker.Def>
            {
                new HandPoseBaker.Def(D(-1f, -0.481f, -1f, -1f), D(-1f, -1f, -1f, -1f), D(-1f, -1f, -1f, -1f), D(-1f, -1f, -1f, -1f), D(-1f, -1f, -1f, -1f)),
                new HandPoseBaker.Def(D(-1f, -1f, -1f, -0.529f), D(-0.451f, -1f, -0.684f, -0.405f), D(-0.684f, -1f, -0.577f, -0.292f), D(-0.684f, -0.913f, -0.525f, 0.012f), D(-0.684f, -0.924f, -0.531f, 0.008f)),
                new HandPoseBaker.Def(D(0f, 0f, 0f, 0f), D(0f, 0f, 0f, 0f), D(0f, 0f, 0f, 0f), D(0f, 0f, 0f, 0f), D(0f, 0f, 0f, 0f))
            };

            _arms = NightSliceBuilder.LabArms(camGo.transform, _cam, torch, _report, probes);
            // Rendering by hand, several times a frame: the skin has to be redone each time.
            foreach (var smr in _arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.forceMatrixRecalculationPerRender = true;
                smr.updateWhenOffscreen = true;
            }
            _arms.EditorSetup();
            _report.AppendLine($"left arm: bind elbow bend {_arms.Left.BindBend:F1} deg, measured bend plane is {_arms.Left.BindPlaneOff:F0} deg from elbow-back; upper {_arms.Left.L1:F3} m, forearm {_arms.Left.L2:F3} m");
            _report.AppendLine($"right arm: bind elbow bend {_arms.Right.BindBend:F1} deg, measured bend plane is {_arms.Right.BindPlaneOff:F0} deg from elbow-back");

            _wood = Mat(new Color(0.42f, 0.27f, 0.17f));
            _wall = Mat(new Color(0.5f, 0.48f, 0.43f), 0.05f);
            _metal = Mat(new Color(0.75f, 0.62f, 0.3f), 0.6f);
            _paper = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/NightSlice/Materials/Note_warning.mat");
            if (_paper == null) _paper = Mat(new Color(0.8f, 0.78f, 0.7f));

            bool only(string what) => Array.IndexOf(Environment.GetCommandLineArgs(), "-ckOnly") < 0 || Array.IndexOf(Environment.GetCommandLineArgs(), what) >= 0;

            if (only("torch")) TorchViews();
            if (only("scan")) TorchScan();
            if (only("hands")) HandSheets(probes.Count);
            if (only("arms")) ArmScenes();
        }

        // ------------------------------------------------------------------ helpers

        private static void Eye(Vector3 pos, float pitch, float yaw = 0f)
        {
            _cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, 0f));
        }

        private static GameObject Box(string name, Vector3 centre, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = centre;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Props.Add(go);
            return go;
        }

        private static GameObject Sheet(Vector2 size)
        {
            var go = new GameObject("Sheet");
            go.AddComponent<MeshFilter>().sharedMesh = SliceFx.Sheet(size, "LabSheet");
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { _paper, _paper };
            Props.Add(go);
            return go;
        }

        private static void Clear()
        {
            foreach (var p in Props) UnityEngine.Object.DestroyImmediate(p);
            Props.Clear();
        }

        private static Vector3 ToCam(Vector3 world) => _cam.transform.InverseTransformPoint(world);
        private static Quaternion ToCam(Quaternion world) => Quaternion.Inverse(_cam.transform.rotation) * world;

        /// <summary>The same moment seen from outside: a second camera looking at a hand from a given side.</summary>
        private static void Spy(string name, bool left, Vector3 fromCam, float fov = 30f)
        {
            if (_spy == null)
            {
                var go = new GameObject("Spy");
                _spy = go.AddComponent<Camera>();
                _spy.nearClipPlane = 0.02f;
                _spy.farClipPlane = 20f;
                _spy.clearFlags = CameraClearFlags.SolidColor;
                _spy.backgroundColor = new Color(0.2f, 0.21f, 0.24f);
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                _spy.enabled = false;
            }
            Vector3 look = _arms.ToolWorld(left, HandTool.Palm);
            _spy.fieldOfView = fov;
            _spy.transform.position = look + _cam.transform.rotation * fromCam;
            _spy.transform.rotation = Quaternion.LookRotation(look - _spy.transform.position, _cam.transform.up);
            Shot(name, _spy);
        }

        private static Camera _spy;

        private static void Shot(string name) => Shot(name, _cam);

        private static void Shot(string name, Camera cam)
        {
            Camera _cam = cam;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            _cam.targetTexture = rt;
            _cam.Render();
            _cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(_out, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            _cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            _report.AppendLine($"{name}: left twist {_arms.TwistDeg(L):F0} elbow {_arms.ElbowDeg(L):F0} wrist {_arms.WristDeg(L):F0}; right twist {_arms.TwistDeg(R):F0} elbow {_arms.ElbowDeg(R):F0} wrist {_arms.WristDeg(R):F0}");
        }

        /// <summary>The torch model on its own: from its left side, from above and from the front, +Z marked by a yellow stick.</summary>
        private static void TorchViews()
        {
            if (_arms.Torch == null) return;
            Eye(new Vector3(0f, 1.62f, 0f), 0f);
            _arms.Body.gameObject.SetActive(false);
            Transform t = _arms.Torch;
            var stick = Box("PlusZ", Vector3.zero, new Vector3(0.004f, 0.004f, 0.12f), _metal);
            Vector3 at = _cam.transform.TransformPoint(new Vector3(0f, 0f, 0.5f));
            void Place(Quaternion rot, string name)
            {
                t.SetPositionAndRotation(at, rot);
                stick.transform.SetPositionAndRotation(at + rot * new Vector3(0f, 0.09f, 0.2f), rot);
                Shot(name);
            }
            Place(Quaternion.LookRotation(Vector3.right, Vector3.up), "torch_side_z_right");
            Place(Quaternion.LookRotation(Vector3.right, Vector3.back), "torch_top_z_right");
            Place(Quaternion.LookRotation(Vector3.back, Vector3.up), "torch_front_z_at_camera");
            Place(Quaternion.LookRotation(Vector3.forward, Vector3.up), "torch_back_z_away");
            _arms.Body.gameObject.SetActive(true);
            Clear();
        }

        /// <summary>
        /// The torch stays put (pointing ahead, strap down); the hand may hold it from any side
        /// and at any slant across the palm. Tries them all and lists how far each one bends
        /// the wrist and rolls the forearm, then draws the easiest few.
        /// </summary>
        private static void TorchScan()
        {
            Eye(new Vector3(0f, 1.62f, 0f), 0f);
            Box("Wall", new Vector3(0f, 1.5f, 2.2f), new Vector3(5f, 3f, 0.1f), _wall);
            _arms.EditorDefault(L, false);
            var rows = new List<(float cost, Vector3 pos, float lean, float top, Vector3 pole, string note)>();
            var poles = new[] { new Vector3(0.15f, -1f, -0.2f), new Vector3(0.5f, -0.85f, -0.3f), new Vector3(0.8f, -0.6f, -0.2f), new Vector3(1f, -0.25f, -0.1f) };
            float lean0 = _arms.GripLean;
            foreach (float y in new[] { -0.25f, -0.28f, -0.31f })
                foreach (float z in new[] { 0.4f, 0.44f, 0.48f })
                    foreach (Vector3 pole in poles)
                        foreach (float lean in new[] { lean0 - 6f, lean0, lean0 + 6f })
                            foreach (float top in new[] { 50f, 65f, 80f, 95f, 110f, 125f })
                            {
                                _arms.CarryPos = new Vector3(0.17f, y, z);
                                _arms.CarryPole = pole;
                                _arms.GripLean = lean;
                                _arms.GripTop = top;
                                _arms.EditorDefault(R, true);
                                float dev = _arms.WristDev(R), flex = _arms.WristFlex(R), twist = _arms.TwistDeg(R), elbow = _arms.ElbowDeg(R);
                                // What a wrist and a forearm do without strain.
                                float cost = Mathf.Max(0f, dev - 24f) * 3f + Mathf.Max(0f, -10f - dev) * 3f + Mathf.Max(0f, Mathf.Abs(flex) - 22f) * 2f
                                             + Mathf.Max(0f, Mathf.Abs(twist) - 60f) * 3f + Mathf.Max(0f, 40f - elbow) * 0.8f
                                             + Mathf.Abs(dev) * 0.2f + Mathf.Abs(flex) * 0.3f + Mathf.Abs(twist) * 0.1f
                                             - (y + 0.31f) * 250f;
                                rows.Add((cost, _arms.CarryPos, lean, top, pole, $"sideways {dev:F0} forward {flex:F0} twist {twist:F0} elbow {elbow:F0}"));
                            }
            rows.Sort((x, y) => x.cost.CompareTo(y.cost));
            foreach (var r in rows.GetRange(0, Mathf.Min(14, rows.Count)))
                _report.AppendLine($"scan cost {r.cost:F0}: pos {r.pos.y:F2},{r.pos.z:F2} lean {r.lean:F0} top {r.top:F0} pole {r.pole.x:F2},{r.pole.y:F2}: {r.note}");
            var seen = new HashSet<string>();
            int drawn = 0;
            foreach (var r in rows)
            {
                if (!seen.Add(r.pos.y + "/" + r.lean) || drawn >= 3) continue;
                _arms.CarryPos = r.pos;
                _arms.CarryPole = r.pole;
                _arms.GripLean = r.lean;
                _arms.GripTop = r.top;
                _arms.EditorDefault(R, true);
                string tag = $"scan{drawn}";
                _report.AppendLine($"drawn {tag}: cost {r.cost:F0} pos {r.pos.y:F2},{r.pos.z:F2} lean {r.lean:F0} top {r.top:F0} pole {r.pole.x:F2},{r.pole.y:F2},{r.pole.z:F2}: {r.note}");
                Shot(tag + "_fp");
                Spy(tag + "_left", R, new Vector3(-0.32f, 0.06f, 0.05f));
                Spy(tag + "_below", R, new Vector3(-0.1f, -0.32f, 0.12f));
                drawn++;
            }
            Clear();
        }

        // ------------------------------------------------------------------ finger poses

        private static void HandSheets(int probeCount)
        {
            Eye(new Vector3(0f, 1.62f, 0f), 0f);
            if (_arms.Torch != null) _arms.Torch.gameObject.SetActive(false);
            int real = Enum.GetValues(typeof(HandPose)).Length;
            for (int p = 0; p < real + probeCount; p++)
            {
                string name = p < real ? ((HandPose)p).ToString() : "probe" + (p - real);
                var pose = (HandPose)p;
                // Left palm and right back of the hand toward the eyes...
                _arms.EditorPose(L, new Vector3(-0.12f, -0.13f, 0.33f), HandFrames.Frame(Vector3.up, Vector3.forward), HandTool.Wrist, pose);
                _arms.EditorPose(R, new Vector3(0.12f, -0.13f, 0.33f), HandFrames.Frame(Vector3.up, Vector3.back), HandTool.Wrist, pose);
                Shot($"hand_{p:00}_{name}_a");
                // ...then both seen from the thumb side.
                _arms.EditorPose(L, new Vector3(-0.12f, -0.13f, 0.33f), HandFrames.Frame(Vector3.up, Vector3.left), HandTool.Wrist, pose);
                _arms.EditorPose(R, new Vector3(0.12f, -0.13f, 0.33f), HandFrames.Frame(Vector3.up, Vector3.right), HandTool.Wrist, pose);
                Shot($"hand_{p:00}_{name}_b");
            }
            if (_arms.Torch != null) _arms.Torch.gameObject.SetActive(true);
        }

        // ------------------------------------------------------------------ staged moves

        private static void ArmScenes()
        {
            Vector3 stand = new Vector3(0f, 1.62f, 0f);

            // Walking with the torch.
            Eye(stand, 0f);
            Box("Wall", new Vector3(0f, 1.5f, 2.2f), new Vector3(5f, 3f, 0.1f), _wall);
            Box("Floor", new Vector3(0f, -0.05f, 1f), new Vector3(5f, 0.1f, 5f), _wood);
            _arms.EditorDefault(L, false);
            _arms.EditorDefault(R, true);
            Shot("arm_torch");
            Spy("spy_torch_from_left", R, new Vector3(-0.45f, 0.05f, 0f));
            Spy("spy_torch_from_above", R, new Vector3(0f, 0.45f, -0.05f));
            Spy("spy_torch_from_right", R, new Vector3(0.45f, 0.05f, 0.05f));
            Spy("spy_torch_from_front", R, new Vector3(0.05f, 0.08f, 0.45f));

            // Looking down while carrying it.
            Eye(stand, 55f);
            _arms.EditorDefault(L, false);
            _arms.EditorDefault(R, true);
            Shot("arm_torch_look_down");
            Clear();

            // Reading: both sizes of paper.
            foreach (var size in new[] { new Vector2(0.17f, 0.24f), new Vector2(0.21f, 0.297f) })
            {
                Eye(stand, 4f);
                Box("Wall", new Vector3(0f, 1.5f, 1.6f), new Vector3(5f, 3f, 0.1f), _wall);
                var sheet = Sheet(size);
                Vector3 grip = HandFrames.PaperGrip(size);
                Quaternion handCam = HandFrames.PaperCam * HandFrames.HandOnPaper;
                _arms.EditorPose(L, HandFrames.PaperCentreCam(size) + HandFrames.PaperCam * grip, handCam, HandTool.Paper, HandPose.Paper, new Vector3(-0.45f, -0.85f, -0.3f));
                _arms.EditorHeld(L, sheet.transform, _arms.ToolLocal(L, HandTool.Paper) - HandFrames.PaperInHand * grip, HandFrames.PaperInHand);
                _arms.EditorDefault(R, true);
                Shot(size.x < 0.2f ? "arm_read_note" : "arm_read_notice");
                if (size.x < 0.2f)
                {
                    Spy("spy_read_from_left", L, new Vector3(-0.3f, 0.03f, 0.02f));
                    Spy("spy_read_from_eyes", L, new Vector3(0.03f, 0.08f, -0.26f));
                    Spy("spy_read_from_behind", L, new Vector3(0.06f, 0.02f, 0.3f));
                    Spy("spy_read_from_below", L, new Vector3(-0.04f, -0.3f, -0.05f));
                }
                Clear();
            }

            // Pinching a note up off a desk.
            {
                Eye(new Vector3(0f, 1.42f, 0.24f), 48f);
                Box("Desk", new Vector3(0f, 0.74f, 0.75f), new Vector3(1.4f, 0.08f, 0.7f), _wood);
                Box("Floor", new Vector3(0f, -0.05f, 1f), new Vector3(5f, 0.1f, 5f), _wall);
                var size = new Vector2(0.17f, 0.24f);
                var sheet = Sheet(size);
                sheet.transform.SetPositionAndRotation(new Vector3(-0.02f, 0.781f, 0.62f), Quaternion.Euler(0f, 12f, 0f));
                Vector3 grab = sheet.transform.TransformPoint(HandFrames.PaperGrip(size));
                Quaternion under = sheet.transform.rotation * HandFrames.HandOnPaper * HandFrames.SlideUnder;
                _arms.EditorPose(L, ToCam(grab + under * Vector3.back * 0.07f + Vector3.up * 0.02f), ToCam(under), HandTool.Paper, HandPose.Reach);
                _arms.EditorDefault(R, true);
                Shot("arm_desk_reach");
                _arms.EditorPose(L, ToCam(grab), ToCam(under), HandTool.Paper, HandPose.Paper);
                Shot("arm_desk_take");
                Spy("spy_desk_take", L, new Vector3(-0.3f, 0.12f, -0.25f));
                Clear();
            }

            // A key shown on the open palm.
            {
                Eye(stand, 8f);
                Box("Wall", new Vector3(0f, 1.5f, 1.6f), new Vector3(5f, 3f, 0.1f), _wall);
                var key = Box("Key", Vector3.zero, new Vector3(0.022f, 0.004f, 0.062f), _metal);
                _arms.EditorPose(L, HandFrames.PalmShowPos, HandFrames.PalmShow, HandTool.Palm, HandPose.Cup);
                Quaternion lie = Quaternion.LookRotation(new Vector3(_arms.ThumbSide(L) * 0.5f, 0f, 0.86f), Vector3.down);
                _arms.EditorHeld(L, key.transform, _arms.ToolLocal(L, HandTool.Palm) + Vector3.down * 0.006f, lie);
                _arms.EditorDefault(R, true);
                Shot("arm_palm_show");
                Clear();
            }

            // A hand on a door lever.
            {
                Eye(new Vector3(0f, 1.62f, 0.2f), 30f);
                Box("Door", new Vector3(0f, 1.05f, 0.66f), new Vector3(0.9f, 2.1f, 0.04f), _wood);
                var lever = Box("Lever", new Vector3(-0.12f, 1.02f, 0.6f), new Vector3(0.13f, 0.018f, 0.018f), _metal);
                Vector3 grip = lever.transform.position;
                Vector3 flat = Vector3.ProjectOnPlane(grip - _arms.Shoulder(L), Vector3.up).normalized;
                _arms.EditorPose(L, ToCam(grip + Vector3.up * 0.025f), ToCam(HandFrames.OnLever(flat)), HandTool.Palm, HandPose.Lever);
                _arms.EditorDefault(R, true);
                Shot("arm_door_lever");
                Clear();
            }

            // Both hands on a wardrobe's knobs.
            {
                Eye(new Vector3(0f, 1.62f, 0.22f), 28f);
                Box("Wardrobe", new Vector3(0f, 1.0f, 0.66f), new Vector3(1.1f, 2.0f, 0.04f), _wood);
                foreach (bool left in new[] { L, R })
                {
                    var knob = Box("Knob", new Vector3(left ? -0.045f : 0.045f, 1.06f, 0.62f), Vector3.one * 0.03f, _metal);
                    Vector3 toward = (knob.transform.position - _arms.Shoulder(left)).normalized;
                    _arms.EditorPose(left, ToCam(knob.transform.position), ToCam(HandFrames.OnKnob(toward, left ? Vector3.left : Vector3.right)), HandTool.Palm, HandPose.Knob);
                }
                Shot("arm_wardrobe_knobs");
                Clear();
            }

            // Lifting a crate's lid by its front edge.
            {
                Eye(new Vector3(0f, 1.62f, 0.16f), 46f);
                Box("Crate", new Vector3(0f, 0.42f, 0.9f), new Vector3(1.2f, 0.84f, 0.82f), _wood);
                Box("Floor", new Vector3(0f, -0.05f, 1f), new Vector3(5f, 0.1f, 5f), _wall);
                Vector3 edge = new Vector3(-0.16f, 0.845f, 0.5f);
                Vector3 toLid = (edge - _arms.Shoulder(L)).normalized;
                _arms.EditorPose(L, ToCam(edge), ToCam(HandFrames.Frame(toLid + Vector3.down * 0.2f, Vector3.down + toLid * 0.3f)), HandTool.Palm, HandPose.Hook);
                _arms.EditorDefault(R, true);
                Shot("arm_crate_lid");
                Clear();
            }
        }
    }
}
