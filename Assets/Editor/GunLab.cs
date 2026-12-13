using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Looks at the library's pistol clips on the night nurse before the game is built on
    /// them: each clip is photographed at a few moments from the front quarter and from the
    /// side, and the report says where the gun hand is and which way the forearm points.
    ///
    /// Unity -batchmode -executeMethod CheckoutDay6.Editor.GunLab.RenderBatch -ckOut dir [-ckClips a,b]
    /// </summary>
    public static class GunLab
    {
        public const string Model = "Medical_Female_01";
        private static string _out;
        private static StringBuilder _report;

        public static void RenderBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ckOut");
            _out = at >= 0 && at + 1 < args.Length ? args[at + 1].Trim('"') : "Temp/GunLab";
            Directory.CreateDirectory(_out);
            at = Array.IndexOf(args, "-ckClips");
            string[] want = at >= 0 && at + 1 < args.Length
                ? args[at + 1].Trim('"').Split(',')
                : new[] { "pistol_idle", "pistol_walk", "pistol_idle_aim", "pistol_aim_up", "pistol_aim_neutral", "pistol_aim_down", "pistol_shoot", "pistol_fire", "pistol_reload", "pistol_reload_2", "weapon_draw", "idle_torch" };
            _report = new StringBuilder();
            try
            {
                Run(want);
            }
            catch (Exception e)
            {
                _report.AppendLine("EXCEPTION " + e);
                Debug.LogException(e);
            }
            File.WriteAllText(Path.Combine(_out, "build_report.txt"), _report.ToString());
        }

        /// <summary>
        /// The night nurse as the game has her, photographed in the poses that matter: on her
        /// round, raising the gun at someone standing, at someone crouched close by, off to
        /// one side, and in the middle of a shot. The Animator and the aim rig run exactly as
        /// they do in the game; only the place and the light are the lab's.
        ///
        /// Unity -batchmode -executeMethod CheckoutDay6.Editor.GunLab.RenderNurse -ckOut dir
        /// </summary>
        public static void RenderNurse()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ckOut");
            _out = at >= 0 && at + 1 < args.Length ? args[at + 1].Trim('"') : "Temp/GunLab";
            Directory.CreateDirectory(_out);
            _report = new StringBuilder();
            try
            {
                Nurse();
            }
            catch (Exception e)
            {
                _report.AppendLine("EXCEPTION " + e);
                Debug.LogException(e);
            }
            File.WriteAllText(Path.Combine(_out, "build_report.txt"), _report.ToString());
        }

        private static void Nurse()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/NightSlice.unity", OpenSceneMode.Single);
            var ai = UnityEngine.Object.FindFirstObjectByType<InspectorAI>();
            if (ai == null) { _report.AppendLine("no InspectorAI in the scene"); return; }
            Transform root = ai.transform;
            root.SetPositionAndRotation(new Vector3(300f, 0f, 300f), Quaternion.identity);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.36f, 0.36f, 0.4f);
            var sun = new GameObject("LabKey").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.transform.rotation = Quaternion.Euler(40f, 155f, 0f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = root.position;
            floor.transform.localScale = Vector3.one * 2f;

            Animator anim = ai.Anim;
            AimRig rig = ai.Rig;
            GunEffects fx = ai.Effects;
            rig.Bind();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            if (ai.Torch != null) ai.Torch.enabled = false;

            var camGo = new GameObject("LabCam");
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.21f, 0.24f);
            cam.enabled = false;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

            void Photograph(string tag, Vector3 target)
            {
                (string, Vector3, Vector3, float)[] views =
                {
                    ("front", new Vector3(1.5f, 1.45f, 3.0f), new Vector3(0f, 1.0f, 0.15f), 28f),
                    ("side", new Vector3(3.3f, 1.2f, 0.25f), new Vector3(0f, 1.0f, 0.25f), 28f),
                    ("hands", new Vector3(0.6f, 1.5f, 1.05f), new Vector3(0f, 1.3f, 0.42f), 30f),
                    ("victim", target + new Vector3(0f, 0.35f, 0f), new Vector3(0f, 1.25f, 0.3f), 42f),
                };
                foreach (var (view, from, look, fov) in views)
                {
                    cam.fieldOfView = fov;
                    cam.transform.position = root.TransformPoint(from);
                    cam.transform.rotation = Quaternion.LookRotation(root.TransformPoint(look) - cam.transform.position, Vector3.up);
                    Shot(cam, $"{tag}_{view}");
                }
            }

            void Pose(string tag, float speed, bool aim, Vector3 target, float seconds, float afterShot = -1f)
            {
                anim.Rebind();
                anim.SetFloat("Speed", speed);
                anim.SetBool("Aim", aim);
                for (float t = 0f; t < seconds; t += 1f / 30f) anim.Update(1f / 30f);
                if (afterShot >= 0f)
                {
                    // As in the game: the barrel was already on the target when the shot went off.
                    rig.Weight = 1f;
                    rig.TargetPosition = root.TransformPoint(target);
                    rig.Solve(1f);
                    anim.SetTrigger("Fire");
                    anim.Update(0.001f);
                    if (afterShot > 0f) anim.Update(afterShot);
                }
                anim.Update(0.0001f);
                rig.Weight = aim ? 1f : 0f;
                rig.TargetPosition = root.TransformPoint(target);
                if (ai.Torch != null)
                {
                    Vector3 to = rig.TargetPosition - ai.Torch.transform.position;
                    float pitch = aim ? -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg : 12f;
                    ai.Torch.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
                rig.Solve(1f);
                bool flame = afterShot >= 0f && afterShot < 0.05f;
                if (fx != null)
                {
                    foreach (var r in fx.FlashSides) r.enabled = flame;
                    fx.FlashFront.enabled = flame;
                }
                Transform gun = rig.GunPivot;
                Vector3 want = (rig.TargetPosition - gun.position).normalized;
                var state = anim.GetCurrentAnimatorStateInfo(0);
                _report.AppendLine($"{tag}: state {(state.IsName("Aim") ? "Aim" : state.IsName("Fire") ? "Fire" : state.IsName("Locomotion") ? "Locomotion" : "other")} t={state.normalizedTime:F2}; gun at {root.InverseTransformPoint(gun.position)}, barrel {Vector3.Angle(gun.forward, want):F1} degrees off the target; torch at {root.InverseTransformPoint(rig.TorchGrip.position)}, {(rig.TorchGrip.position - gun.position).magnitude * 100f:F0} cm from the gun");
                Photograph(tag, target);
            }

            var standing = new Vector3(0f, 1.15f, 6f);
            Pose("1_round_a", 1.3f, false, standing, 1.0f);
            Pose("1_round_b", 1.3f, false, standing, 1.5f);
            Pose("2_stand", 0f, false, standing, 1.0f);
            Pose("3_aim", 0f, true, standing, 1.2f);
            Pose("4_aim_crouched", 0f, true, new Vector3(0.2f, 0.6f, 2.6f), 1.2f);
            Pose("5_aim_aside", 0f, true, new Vector3(1.3f, 1.15f, 5f), 1.2f);
            Pose("6_shot_00", 0f, true, standing, 1.2f, 0.02f);
            Pose("6_shot_06", 0f, true, standing, 1.2f, 0.06f);
            Pose("6_shot_12", 0f, true, standing, 1.2f, 0.12f);
            Pose("6_shot_25", 0f, true, standing, 1.2f, 0.25f);
        }

        /// <summary>How the library rig was mapped onto a human body, and how the stance sits on its own rig and on the nurse.</summary>
        private static void Probe()
        {
            const string path = "Assets/ThirdParty/Mesh2Motion/pistol_idle.fbx";
            Avatar av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (av == null) { _report.AppendLine("no avatar in " + path); return; }
            _report.AppendLine("mapping: " + string.Join(", ", av.humanDescription.human.Select(h => h.humanName + "=" + h.boneName)));
            foreach (var s in av.humanDescription.skeleton.Take(8))
                _report.AppendLine($"   skeleton {s.name}: pos {s.position} rot {s.rotation.eulerAngles} scale {s.scale}");

            AnimationClip clip = ClipLab.LoadClip("pistol_idle");
            foreach (string model in new[] { path, AssetDatabase.FindAssets(Model + " t:Model").Select(AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith(Model + ".fbx")) })
            {
                var body = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
                var anim = body.GetComponent<Animator>();
                Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips), head = anim.GetBoneTransform(HumanBodyBones.Head);
                Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot), rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                string Line(string when)
                {
                    Vector3 d = head.position - hips.position;
                    return $"   {Path.GetFileName(model)} {when}: hips {hips.position} head {head.position} lean forward {Mathf.Atan2(d.z, d.y) * Mathf.Rad2Deg:F1} deg, feet L {lf.position} R {rf.position}, hips rot {hips.rotation.eulerAngles}";
                }
                _report.AppendLine(Line("as imported"));
                clip.SampleAnimation(body, 0f);
                _report.AppendLine(Line("in pistol_idle"));
                UnityEngine.Object.DestroyImmediate(body);
            }
        }

        private static void Run(string[] want)
        {
            ClipLab.ConfigureNew(_report);
            if (want.Length > 0 && want[0] == "probe") { Probe(); return; }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.45f);
            RenderSettings.fog = false;
            var sun = new GameObject("Key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.0f;
            sun.transform.rotation = Quaternion.Euler(38f, 150f, 0f);

            string avatarPath = AssetDatabase.FindAssets(Model + " t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith(Model + ".fbx"));
            var body = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(avatarPath));
            body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var anim = body.GetComponent<Animator>();
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand), rFore = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand), lFore = anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head), hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            _report.AppendLine($"model {Model}: head bone at {head.position.y:F2} m, right hand at {rHand.position}");

            // A stand-in for the gun, so the pictures show which way the hand would point it.
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stick.transform.localScale = new Vector3(0.025f, 0.025f, 0.2f);
            var red = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            red.SetColor("_BaseColor", new Color(0.9f, 0.15f, 0.1f));
            stick.GetComponent<Renderer>().sharedMaterial = red;

            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 28f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.21f, 0.24f);
            cam.enabled = false;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

            const int samples = 6;
            foreach (string name in want)
            {
                AnimationClip clip = ClipLab.LoadClip(name);
                if (clip == null) { _report.AppendLine($"{name}: NO CLIP"); continue; }
                _report.AppendLine($"{name}: {clip.length:F2}s loop={clip.isLooping} human={clip.isHumanMotion} average speed {clip.averageSpeed}");
                for (int i = 0; i < samples; i++)
                {
                    float t = clip.length * i / (samples - 1);
                    body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    clip.SampleAnimation(body, t);
                    Vector3 fore = (rHand.position - rFore.position).normalized;
                    stick.transform.SetPositionAndRotation(rHand.position + fore * 0.16f, Quaternion.LookRotation(fore));
                    Vector3 lf = (lHand.position - lFore.position).normalized;
                    float yaw = Mathf.Atan2(fore.x, fore.z) * Mathf.Rad2Deg, pitch = Mathf.Asin(Mathf.Clamp(fore.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float lyaw = Mathf.Atan2(lf.x, lf.z) * Mathf.Rad2Deg, lpitch = Mathf.Asin(Mathf.Clamp(lf.y, -1f, 1f)) * Mathf.Rad2Deg;
                    _report.AppendLine($"   {t:F2}s  R hand {rHand.position.x:F2},{rHand.position.y:F2},{rHand.position.z:F2} forearm yaw {yaw:F0} pitch {pitch:F0} | L hand {lHand.position.x:F2},{lHand.position.y:F2},{lHand.position.z:F2} forearm yaw {lyaw:F0} pitch {lpitch:F0} | hands apart {(lHand.position - rHand.position).magnitude * 100f:F0} cm | hips {hips.position.x:F2},{hips.position.y:F2},{hips.position.z:F2}");

                    Vector3 mid = new Vector3(hips.position.x, 1.0f, hips.position.z);
                    cam.transform.position = mid + new Vector3(1.6f, 0.35f, 3.4f);
                    cam.transform.rotation = Quaternion.LookRotation(mid - cam.transform.position, Vector3.up);
                    Shot(cam, $"{name}_{i:00}_a");
                    cam.transform.position = mid + new Vector3(3.8f, 0.2f, 0.2f);
                    cam.transform.rotation = Quaternion.LookRotation(mid - cam.transform.position, Vector3.up);
                    Shot(cam, $"{name}_{i:00}_b");
                }
            }
        }

        private static void Shot(Camera cam, string name)
        {
            var rt = new RenderTexture(420, 520, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(_out, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
