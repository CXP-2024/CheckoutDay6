using System;
using System.Collections.Generic;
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
    /// Looks at library animation clips before anything is built on them. Each clip is played
    /// on the character the player's arms come from and photographed twice per moment: from
    /// outside, and from the character's own eyes (which is all a first-person game shows).
    /// The report says how long each clip is, whether its fingers move at all, and where the
    /// hands are relative to the eyes.
    ///
    /// Unity -batchmode -executeMethod CheckoutDay6.Editor.ClipLab.RenderBatch -ckOut dir [-ckClips a,b]
    /// </summary>
    public static class ClipLab
    {
        private const string AnimDir = RocketboxImportSettings.Root + "Animations";
        /// <summary>Mesh2Motion clips (CC0), converted from GLB by Tools/ThirdPartyAssets/glb_to_fbx.py.</summary>
        private const string M2MDir = "Assets/ThirdParty/Mesh2Motion";
        private static string _out;
        private static StringBuilder _report;

        public static void RenderBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ckOut");
            _out = at >= 0 && at + 1 < args.Length ? args[at + 1].Trim('"') : "Temp/ClipLab";
            Directory.CreateDirectory(_out);
            at = Array.IndexOf(args, "-ckClips");
            string[] want = at >= 0 && at + 1 < args.Length ? args[at + 1].Trim('"').Split(',') : new[] { "documents", "documentfile", "newspaper", "try_door" };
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

        /// <summary>A clip file that has just been downloaded has no import settings yet: make it a Humanoid clip like the others.</summary>
        public static void ConfigureNew(StringBuilder report)
        {
            var folders = new[] { AnimDir, M2MDir }.Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) return;
            ConfigureWholeBody(report);
            foreach (string path in AssetDatabase.FindAssets("t:Model", folders).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null || mi.animationType == ModelImporterAnimationType.Human) continue;
                string file = Path.GetFileNameWithoutExtension(path);
                if (file == "t_pose") continue;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.sourceAvatar = null;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = file;
                    c.loopTime = file.Contains("_idle") || file.StartsWith("idle_") || file.StartsWith("walk_");
                    c.lockRootRotation = true;
                    c.keepOriginalOrientation = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalPositionY = true;
                    c.lockRootPositionXZ = false;
                }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
                Avatar av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                report?.AppendLine($"configured {path}: avatar {(av == null ? "NONE" : $"valid={av.isValid} human={av.isHuman}")}");
            }
        }

        /// <summary>
        /// Clips played on a whole body. A clip file has no mesh, so the pose Unity finds in it
        /// is its first frame, and an avatar made from that calls a crouched, leaning stance
        /// "standing straight". These take their avatar from t_pose.fbx instead: the same rig
        /// in its rest pose (Tools/ThirdPartyAssets/glb_to_fbx.py writes it).
        /// </summary>
        public static bool IsWholeBody(string file) => file != "t_pose" && !HandOnly.Contains(file);

        /// <summary>
        /// The first clips taken from this library, used only for the path a hand travels
        /// (BakeReach). They keep the avatars they were measured with; every clip added since
        /// is played on a whole body.
        /// </summary>
        private static readonly HashSet<string> HandOnly = new HashSet<string>
        {
            "chest_open", "consume", "crouch_idle", "hit_chest", "hit_head", "hit_knockback", "idle_lantern",
            "interact", "kneel", "knock", "laytoidle", "open_door", "pick_up", "pickup_table", "push",
            "rest_pose", "sitting_writing", "sleeping", "texting_walk", "walk_cautious", "weapon_draw",
        };

        /// <summary>Clips that go round and round: standing, sitting, moving along, shaking.</summary>
        private static bool Loops(string file)
        {
            foreach (string word in new[] { "idle", "walk", "run", "crawl", "shiver", "crying", "hunched", "hammering", "climb", "kneeling" })
                if (file.Contains(word)) return true;
            return false;
        }

        private static void ConfigureWholeBody(StringBuilder report)
        {
            const string tPosePath = M2MDir + "/t_pose.fbx";
            var tmi = AssetImporter.GetAtPath(tPosePath) as ModelImporter;
            if (tmi == null) { report?.AppendLine("WARNING no " + tPosePath + ": whole-body clips keep their own avatars"); return; }
            if (tmi.animationType != ModelImporterAnimationType.Human)
            {
                tmi.animationType = ModelImporterAnimationType.Human;
                tmi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                tmi.importAnimation = false;
                tmi.materialImportMode = ModelImporterMaterialImportMode.None;
                tmi.SaveAndReimport();
            }
            Avatar tPose = AssetDatabase.LoadAllAssetsAtPath(tPosePath).OfType<Avatar>().FirstOrDefault();
            if (tPose == null || !tPose.isValid || !tPose.isHuman) { report?.AppendLine("WARNING t_pose.fbx gave no human avatar"); return; }
            foreach (string path in AssetDatabase.FindAssets("t:Model", new[] { M2MDir }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p))
            {
                string file = Path.GetFileNameWithoutExtension(path);
                if (!IsWholeBody(file)) continue;
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null || (mi.animationType == ModelImporterAnimationType.Human && mi.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && mi.sourceAvatar == tPose)) continue;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = tPose;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = file;
                    c.loopTime = Loops(file);
                    c.lockRootRotation = true;
                    c.keepOriginalOrientation = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalPositionY = true;
                    c.lockRootPositionXZ = true;
                    c.keepOriginalPositionXZ = true;
                }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                report?.AppendLine($"whole-body clip {file}: avatar from t_pose.fbx, {(clip == null ? "NO CLIP" : $"{clip.length:F2}s human={clip.isHumanMotion}")}");
            }
        }

        public static AnimationClip LoadClip(string name)
        {
            foreach (string path in new[] { $"{AnimDir}/static/{name}.fbx", $"{M2MDir}/{name}.fbx" })
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip != null) return clip;
            }
            return null;
        }

        /// <summary>
        /// Lift a reach out of a clip: the hand's path between two moments, as seen from the
        /// head, turned into a <see cref="ReachProfile"/>. A right-hand reach serves a left
        /// hand too: sideways is stored as "outward from the body".
        /// </summary>
        public static ReachProfile BakeReach(AnimationClip clip, bool left, float t0, float t1, StringBuilder report, int count = 25)
        {
            if (clip == null) { report?.AppendLine("WARNING reach profile: clip missing"); return null; }
            string avatarPath = AssetDatabase.FindAssets("Business_Male_02 t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith("Business_Male_02.fbx"));
            var body = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(avatarPath));
            body.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var anim = body.GetComponent<Animator>();
                Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                Transform hand = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                string side = left ? "LeftHand" : "RightHand";
                var curl = new List<AnimationCurve>();
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                    if (b.propertyName.StartsWith(side + ".") && !b.propertyName.Contains("Thumb") && (b.propertyName.EndsWith("1 Stretched") || b.propertyName.EndsWith("2 Stretched")))
                        curl.Add(AnimationUtility.GetEditorCurve(clip, b));
                float Curl(float t) => curl.Count == 0 ? 0f : -curl.Average(c => c.Evaluate(t));

                var pos = new Vector3[count];
                var rot = new Quaternion[count];
                var shut = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = Mathf.Lerp(t0, t1, i / (count - 1f));
                    body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    clip.SampleAnimation(body, t);
                    pos[i] = hand.position - head.position;
                    rot[i] = hand.rotation;
                    shut[i] = Curl(t);
                }
                Vector3 line = pos[count - 1] - pos[0];
                float len = line.magnitude;
                if (len < 0.05f) { report?.AppendLine($"WARNING reach profile {clip.name}: the hand moves {len * 100f:F0} cm between {t0:F2}s and {t1:F2}s; not used"); return null; }
                Vector3 dir = line / len;
                Vector3 upAxis = Vector3.ProjectOnPlane(Vector3.up, dir).normalized;
                Vector3 outAxis = Vector3.Cross(upAxis, dir) * (left ? -1f : 1f);
                float turn = Quaternion.Angle(rot[0], rot[count - 1]);
                // How much wider than its final shape the hand opens on the way.
                float widest = shut.Min(), spread = shut[count - 1] - widest;
                var p = new ReachProfile
                {
                    Source = $"{clip.name} {(left ? "left" : "right")} hand {t0:F2}-{t1:F2}s",
                    Seconds = t1 - t0,
                    Along = new float[count], Up = new float[count], Out = new float[count], Turn = new float[count],
                    Open = spread > 0.15f ? new float[count] : null,
                };
                for (int i = 0; i < count; i++)
                {
                    Vector3 d = pos[i] - pos[0];
                    p.Along[i] = Vector3.Dot(d, dir) / len;
                    // A bow off the line is kept; a swing wider than a fifth of the reach is the
                    // clip's own staging (and would carry a first-person arm through whatever
                    // stands beside the target), so it is capped.
                    p.Up[i] = Mathf.Clamp(Vector3.Dot(d, upAxis) / len, -0.22f, 0.22f);
                    // Sideways the cap is tighter: seen from the eyes, a hand that swings in from
                    // far out puts the whole sleeve across the view.
                    p.Out[i] = Mathf.Clamp(Vector3.Dot(d, outAxis) / len, -0.12f, 0.12f);
                    // How far round the wrist is: its distance from the start against its
                    // distance from the end, so a wrist that swings wide on the way still
                    // counts from 0 to 1.
                    float gone = Quaternion.Angle(rot[0], rot[i]), left2go = Quaternion.Angle(rot[i], rot[count - 1]);
                    // A wrist that barely turns overall gives no usable measure: it then turns in
                    // step with the distance covered.
                    p.Turn[i] = turn > 45f && gone + left2go > 1f ? gone / (gone + left2go) : Mathf.Clamp01(p.Along[i]);
                    if (p.Open != null) p.Open[i] = Mathf.Clamp01((shut[count - 1] - shut[i]) / spread);
                }
                p.Turn[count - 1] = 1f;
                if (report != null)
                {
                    string Row(float[] v) => v == null ? "(the clip's fingers do not move here)" : string.Join(" ", Enumerable.Range(0, 9).Select(j => v[j * (count - 1) / 8].ToString("F2")));
                    report.AppendLine($"reach profile from {p.Source}: {len * 100f:F0} cm, wrist turns {turn:F0} degrees, fingers open {spread:F2} wider than they end");
                    report.AppendLine($"   along {Row(p.Along)}");
                    report.AppendLine($"   up    {Row(p.Up)}");
                    report.AppendLine($"   out   {Row(p.Out)}");
                    report.AppendLine($"   turn  {Row(p.Turn)}");
                    report.AppendLine($"   open  {Row(p.Open)}");
                }
                return p;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(body);
            }
        }

        /// <summary>Print where a hand is, frame by frame, to choose which stretch of a clip is the reach.</summary>
        private static void Trace(string name, bool left)
        {
            AnimationClip clip = LoadClip(name);
            if (clip == null) { _report.AppendLine($"{name}: NO CLIP"); return; }
            string avatarPath = AssetDatabase.FindAssets("Business_Male_02 t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith("Business_Male_02.fbx"));
            var body = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(avatarPath));
            var anim = body.GetComponent<Animator>();
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform hand = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            string side = left ? "LeftHand" : "RightHand";
            var curl = AnimationUtility.GetCurveBindings(clip).Where(b => b.propertyName.StartsWith(side + ".") && !b.propertyName.Contains("Thumb") && b.propertyName.EndsWith("Stretched") && !b.propertyName.EndsWith("3 Stretched"))
                .Select(b => AnimationUtility.GetEditorCurve(clip, b)).ToList();
            _report.AppendLine($"trace {name} {side} ({clip.length:F2}s): time x y z from the head | speed m/s | finger curl");
            Vector3 last = Vector3.zero;
            const float step = 1f / 12f;
            for (float t = 0f; t <= clip.length + 1e-3f; t += step)
            {
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clip.SampleAnimation(body, t);
                Vector3 p = hand.position - head.position;
                float c = curl.Count == 0 ? 0f : -curl.Average(k => k.Evaluate(t));
                _report.AppendLine($"   {t:F2}  {p.x:F2} {p.y:F2} {p.z:F2} | {(t > 0f ? (p - last).magnitude / step : 0f):F2} | {c:F2}");
                last = p;
            }
            UnityEngine.Object.DestroyImmediate(body);
        }

        private static void Run(string[] want)
        {
            ConfigureNew(_report);
            if (want.Length > 0 && want[0] == "trace")
            {
                for (int i = 1; i + 1 < want.Length; i += 2) Trace(want[i], want[i + 1] == "L");
                return;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.4f, 0.4f, 0.43f);
            RenderSettings.fog = false;
            var sun = new GameObject("Key").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(38f, 150f, 0f);

            string avatarPath = AssetDatabase.FindAssets("Business_Male_02 t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => p.EndsWith("Business_Male_02.fbx"));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(avatarPath);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var anim = body.GetComponent<Animator>();
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }

            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand), rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            Transform lEye = anim.GetBoneTransform(HumanBodyBones.LeftEye), rEye = anim.GetBoneTransform(HumanBodyBones.RightEye);
            // What "straight ahead" and "up" are for the head bone, taken from the pose the model stands in.
            Quaternion headToFace = Quaternion.Inverse(head.rotation) * body.transform.rotation;
            Vector3 eyeLocal = lEye != null && rEye != null
                ? head.InverseTransformPoint((lEye.position + rEye.position) * 0.5f)
                : head.InverseTransformPoint(head.position + body.transform.up * 0.09f + body.transform.forward * 0.09f);
            var fingers = new List<Transform>();
            foreach (HumanBodyBones b in new[]
                     {
                         HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftLittleProximal,
                         HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightLittleProximal
                     })
            {
                Transform t = anim.GetBoneTransform(b);
                if (t != null) fingers.Add(t);
            }

            Camera Cam(string name, float fov, float near)
            {
                var go = new GameObject(name);
                var cam = go.AddComponent<Camera>();
                cam.fieldOfView = fov;
                cam.nearClipPlane = near;
                cam.farClipPlane = 40f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.2f, 0.21f, 0.24f);
                cam.enabled = false;
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                return cam;
            }
            Camera outside = Cam("Outside", 30f, 0.1f), eyes = Cam("Eyes", 68f, 0.14f), down = Cam("LookingAtHands", 46f, 0.14f);

            var files = AssetDatabase.FindAssets("t:Model", new[] { AnimDir + "/static", M2MDir }.Where(AssetDatabase.IsValidFolder).ToArray()).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.StartsWith(M2MDir) ? want.Any(w => w == "m2m" || Path.GetFileNameWithoutExtension(p) == w)
                    : Path.GetFileName(p).StartsWith("m_") && want.Any(w => Path.GetFileName(p).Contains(w)))
                .Select(Path.GetFileNameWithoutExtension).OrderBy(n => n).ToList();
            const int samples = 10;
            foreach (string name in files)
            {
                AnimationClip clip = LoadClip(name);
                if (clip == null) { _report.AppendLine($"{name}: NO CLIP"); continue; }
                var first = new Quaternion[fingers.Count];
                var swing = new float[fingers.Count];
                var line = new StringBuilder();
                for (int i = 0; i < samples; i++)
                {
                    float t = clip.length * i / (samples - 1);
                    body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    clip.SampleAnimation(body, t);
                    for (int f = 0; f < fingers.Count; f++)
                    {
                        if (i == 0) first[f] = fingers[f].localRotation;
                        else swing[f] = Mathf.Max(swing[f], Quaternion.Angle(first[f], fingers[f].localRotation));
                    }
                    Vector3 eye = head.TransformPoint(eyeLocal);
                    Quaternion face = head.rotation * headToFace;
                    Vector3 l = Quaternion.Inverse(face) * (lHand.position - eye), r = Quaternion.Inverse(face) * (rHand.position - eye);
                    line.Append($" [{t:F1}s L {l.x:F2},{l.y:F2},{l.z:F2} R {r.x:F2},{r.y:F2},{r.z:F2}]");

                    Vector3 mid = anim.GetBoneTransform(HumanBodyBones.Chest).position;
                    outside.transform.position = mid + new Vector3(-1.0f, 0.3f, 1.5f);
                    outside.transform.rotation = Quaternion.LookRotation(mid - Vector3.up * 0.12f - outside.transform.position, Vector3.up);
                    Shot(outside, $"{name}_{i:00}_out");
                    // What the character would see if it looked at its own hands.
                    Vector3 between = (lHand.position + rHand.position) * 0.5f;
                    down.transform.position = eye;
                    down.transform.rotation = Quaternion.LookRotation(between - eye, face * Vector3.up + face * Vector3.forward);
                    Shot(down, $"{name}_{i:00}_eyes");
                    // And each hand close up, from in front of the palm side of the body.
                    foreach (bool left in new[] { true, false })
                    {
                        Transform hand = left ? lHand : rHand;
                        outside.transform.position = hand.position + (eye - hand.position).normalized * 0.32f + body.transform.right * (left ? 0.12f : -0.12f);
                        outside.transform.rotation = Quaternion.LookRotation(hand.position - outside.transform.position, Vector3.up);
                        Shot(outside, $"{name}_{i:00}_{(left ? "lh" : "rh")}");
                    }
                }
                _report.AppendLine($"{name}: {clip.length:F2}s human={clip.isHumanMotion}; finger swing L thumb {swing[0]:F0}/{swing[1]:F0} index {swing[2]:F0}/{swing[3]:F0} middle {swing[4]:F0} little {swing[5]:F0}; R thumb {swing[6]:F0}/{swing[7]:F0} index {swing[8]:F0}/{swing[9]:F0} middle {swing[10]:F0} little {swing[11]:F0}");
                _report.AppendLine($"   hands from the eyes:{line}");
            }
        }

        private static void Shot(Camera cam, string name)
        {
            var rt = new RenderTexture(800, 450, 24, RenderTextureFormat.ARGB32);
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
