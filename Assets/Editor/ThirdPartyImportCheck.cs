using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Batch-mode check for imported third-party characters: configures Humanoid rigs,
    /// writes a text report, and renders posed previews so the result can be inspected
    /// without opening the editor.
    ///   Unity.exe -batchmode -projectPath . -executeMethod CheckoutDay6.Editor.ThirdPartyImportCheck.Run -ckOut DIR -quit
    /// </summary>
    public static class ThirdPartyImportCheck
    {
        private const string AvatarRoot = RocketboxImportSettings.Root + "Avatars";
        private const string AnimRoot = RocketboxImportSettings.Root + "Animations";

        public static void Run()
        {
            string outDir = ArgValue("-ckOut") ?? Path.Combine(Directory.GetCurrentDirectory(), "Temp", "ImportCheck");
            Directory.CreateDirectory(outDir);
            var report = new StringBuilder();
            try
            {
                AssetDatabase.Refresh();
                ConfigureAll(report);
                RenderAll(outDir, report);
                CheckProps(outDir, report);
            }
            catch (Exception e)
            {
                report.AppendLine("EXCEPTION: " + e);
            }
            File.WriteAllText(Path.Combine(outDir, "report.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log("[ImportCheck] report written to " + outDir);
        }

        [MenuItem("CheckoutDay6/Configure Third-Party Characters")]
        public static void ConfigureMenu()
        {
            var sb = new StringBuilder();
            ConfigureAll(sb);
            Debug.Log(sb.ToString());
        }

        public static void ConfigureAll(StringBuilder report)
        {
            if (!AssetDatabase.IsValidFolder(AvatarRoot)) { report.AppendLine("no avatar folder"); return; }

            // 1. Characters: Humanoid rig built from the model itself.
            foreach (string path in FindModels(AvatarRoot))
            {
                if (path.EndsWith("_facial.fbx", StringComparison.OrdinalIgnoreCase)) continue;
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                bool dirty = false;
                if (mi.animationType != ModelImporterAnimationType.Human) { mi.animationType = ModelImporterAnimationType.Human; dirty = true; }
                if (mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription) { mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; dirty = true; }
                if (dirty) mi.SaveAndReimport();

                Avatar av = LoadAvatar(path);
                report.AppendLine($"MODEL {path}");
                report.AppendLine($"  avatar: {(av == null ? "NONE" : $"valid={av.isValid} human={av.isHuman}")}");
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    int tris = 0;
                    if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) tris = smr.sharedMesh.triangles.Length / 3;
                    report.AppendLine($"  mesh {r.name} active={r.gameObject.activeSelf} tris={tris}");
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) { report.AppendLine("    material: NULL"); continue; }
                        string baseTex = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "-";
                        string bump = m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null ? m.GetTexture("_BumpMap").name : "-";
                        report.AppendLine($"    material {m.name} shader={m.shader.name} base={baseTex} normal={bump}");
                    }
                }
            }

            // 2. Animations: Humanoid clips that borrow a character's avatar (same Biped skeleton).
            if (!AssetDatabase.IsValidFolder(AnimRoot)) return;
            Avatar male = FirstAvatar(n => !n.Contains("Female"));
            Avatar female = FirstAvatar(n => n.Contains("Female")) ?? male;
            foreach (string path in FindModels(AnimRoot))
            {
                string file = Path.GetFileNameWithoutExtension(path);
                Avatar src = file.StartsWith("f_") ? female : male;
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.animationType = ModelImporterAnimationType.Human;
                // Each clip file carries its own Biped skeleton, so let it define its own avatar:
                // copying a character's avatar fails on bone-length differences.
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.sourceAvatar = null;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = file;
                    c.loopTime = !(file.Contains("_start") || file.Contains("_stop") || file.Contains("_to_"));
                    c.lockRootRotation = true;
                    c.keepOriginalOrientation = true;
                    c.lockRootHeightY = true;
                    c.keepOriginalPositionY = true;
                    c.lockRootPositionXZ = false;
                }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();

                Avatar own = LoadAvatar(path);
                string rig = own == null ? "avatar=NONE" : $"avatar valid={own.isValid} human={own.isHuman}";
                if ((own == null || !own.isValid || !own.isHuman) && src != null)
                {
                    mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    mi.sourceAvatar = src;
                    mi.SaveAndReimport();
                    rig += " -> fell back to copied avatar";
                }
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                report.AppendLine($"ANIM {path}: {rig}; {(clip == null ? "NO CLIP" : $"clip={clip.name} len={clip.length:F2}s human={clip.isHumanMotion} loop={clip.isLooping}")}");
            }
        }

        private static void RenderAll(string outDir, StringBuilder report)
        {
            var clips = AssetDatabase.IsValidFolder(AnimRoot)
                ? FindModels(AnimRoot).Select(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"))).Where(c => c != null).ToList()
                : new System.Collections.Generic.List<AnimationClip>();

            foreach (string path in FindModels(AvatarRoot))
            {
                if (path.EndsWith("_facial.fbx", StringComparison.OrdinalIgnoreCase)) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.34f);

                var key = new GameObject("Key").AddComponent<Light>();
                key.type = LightType.Directional; key.intensity = 1.5f; key.color = new Color(1f, 0.95f, 0.88f);
                key.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
                var fill = new GameObject("Fill").AddComponent<Light>();
                fill.type = LightType.Directional; fill.intensity = 0.45f; fill.color = new Color(0.7f, 0.8f, 1f);
                fill.transform.rotation = Quaternion.Euler(20f, -140f, 0f);

                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.localScale = Vector3.one * 2f;

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                // No player loop runs in batch mode, so skinning must be recomputed at render time.
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.forceMatrixRecalculationPerRender = true;
                    smr.updateWhenOffscreen = true;
                }

                var camGo = new GameObject("Cam");
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
                cam.fieldOfView = 30f;

                Shoot(cam, new Vector3(1.6f, 1.15f, 4.2f), new Vector3(0f, 0.95f, 0f), null);
                Shoot(cam, new Vector3(1.6f, 1.15f, 4.2f), new Vector3(0f, 0.95f, 0f), Path.Combine(outDir, $"{name}_tpose.png"));
                Shoot(cam, new Vector3(0.28f, 1.66f, 0.95f), new Vector3(0f, 1.62f, 0f), Path.Combine(outDir, $"{name}_face.png"));

                string g = name.Contains("Female") ? "f_" : "m_";
                var chosen = new[] { g + "idle_neutral_01", g + "walk_neutral_01", g + "idle_nervous_01", g + "walk_drunk" }
                    .Select(n => clips.FirstOrDefault(c => c.name == n)).Where(c => c != null).ToList();
                foreach (var clip in chosen)
                {
                    try
                    {
                        float t = clip.length * 0.37f;
                        var animator = inst.GetComponent<Animator>();
                        animator.applyRootMotion = false;
                        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        var armBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                        var legBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                        Quaternion arm0 = armBone.localRotation, leg0 = legBone.localRotation;
                        var bindings = AnimationUtility.GetCurveBindings(clip);
                        int muscle = bindings.Count(b => b.type == typeof(Animator));
                        animator.Rebind();
                        var graph = UnityEngine.Playables.PlayableGraph.Create("check");
                        var output = UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "out", animator);
                        var playable = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip);
                        output.SetSourcePlayable(playable);
                        playable.SetTime(t);
                        graph.Evaluate(0f);
                        graph.Destroy();
                        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                        Vector3 focus = hips != null ? hips.position : new Vector3(0f, 0.95f, 0f);
                        Shoot(cam, focus + new Vector3(1.9f, 0.25f, 3.8f), focus, Path.Combine(outDir, $"{name}__{clip.name}.png"));
                        report.AppendLine($"RENDER {name} + {clip.name}: hips at {focus} curves={bindings.Length} animatorCurves={muscle} " +
                                          $"armDelta={Quaternion.Angle(arm0, armBone.localRotation):F1} legDelta={Quaternion.Angle(leg0, legBone.localRotation):F1} " +
                                          $"sample=[{string.Join(", ", bindings.Take(4).Select(b => b.path + ":" + b.propertyName))}]");
                    }
                    catch (Exception e)
                    {
                        report.AppendLine($"RENDER {name} + {clip.name}: FAILED {e.Message}");
                    }
                }
            }
        }

        /// <summary>Reports size and material bindings of every prop model and renders them in rows.</summary>
        private static void CheckProps(string outDir, StringBuilder report)
        {
            const string propRoot = "Assets/ThirdParty/PolyHaven";
            if (!AssetDatabase.IsValidFolder(propRoot)) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.38f, 0.40f);
            var key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.6f;
            key.transform.rotation = Quaternion.Euler(40f, 160f, 0f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 6f;
            floor.transform.position = new Vector3(8f, 0f, 4f);

            string[] paths = FindModels(propRoot);
            const int perRow = 8;
            for (int i = 0; i < paths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var rends = inst.GetComponentsInChildren<Renderer>();
                var b = rends.Length > 0 ? rends[0].bounds : new Bounds();
                foreach (var r in rends) b.Encapsulate(r.bounds);
                int withBase = 0, withNormal = 0, mats = 0;
                foreach (var r in rends)
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        mats++;
                        if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) withBase++;
                        if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null) withNormal++;
                    }
                report.AppendLine($"PROP {Path.GetFileNameWithoutExtension(paths[i])}: size={b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2}m mats={mats} base={withBase} normal={withNormal}");
                Vector3 slot = new Vector3((i % perRow) * 2.4f, 0f, (i / perRow) * 2.6f);
                inst.transform.position += slot - new Vector3(b.center.x, b.min.y, b.center.z);
            }

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            cam.fieldOfView = 34f;
            int rows = (paths.Length + perRow - 1) / perRow;
            for (int r = 0; r < rows; r++)
            {
                var look = new Vector3((perRow - 1) * 1.2f, 0.7f, r * 2.6f);
                Shoot(cam, look + new Vector3(0f, 4.2f, -11.5f), look, r == 0 ? null : null, 1800, 700);
                Shoot(cam, look + new Vector3(0f, 4.2f, -11.5f), look, Path.Combine(outDir, $"props_row{r + 1}.png"), 1800, 700);
            }
        }

        private static void Shoot(Camera cam, Vector3 pos, Vector3 lookAt, string file, int w = 900, int h = 1100)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            if (file != null) File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
        }

        private static string[] FindModels(string folder) =>
            AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();

        private static Avatar LoadAvatar(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();

        private static Avatar FirstAvatar(Func<string, bool> nameFilter)
        {
            foreach (string p in FindModels(AvatarRoot))
            {
                if (p.EndsWith("_facial.fbx", StringComparison.OrdinalIgnoreCase)) continue;
                if (!nameFilter(Path.GetFileNameWithoutExtension(p))) continue;
                var av = LoadAvatar(p);
                if (av != null && av.isValid && av.isHuman) return av;
            }
            return null;
        }

        private static string ArgValue(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, flag);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
