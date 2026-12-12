using System;
using System.IO;
using System.Linq;
using System.Text;

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Looks at the built scene from chosen spots, for chasing light leaks and things that
    /// stick through walls.
    ///   Unity -batchmode -executeMethod CheckoutDay6.Editor.ShellLab.RenderBatch -ckOut dir
    ///         [-ckLook "name,x,y,z,pitch,yaw;name,..."]
    /// Each spot is rendered as the game shows it, with one light group off at a time, and
    /// under flat bright light.
    /// </summary>
    public static class ShellLab
    {
        private const string DefaultLooks =
            "lamp,-4.1,1.5,-8.0,2,95;lampside,-3.3,1.6,-9.2,-8,20;lampnorth,-3.4,1.6,-6.6,6,150;spawn,-5.0,1.62,-7.5,6,95;archive,2.2,1.62,-1.3,2,140;archiveside,4.4,1.5,-2.2,4,262;windownear,-6.3,1.7,-7.2,40,255";

        public static void RenderBatch()
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-ckOut");
            string outDir = at >= 0 ? args[at + 1] : Path.Combine(Directory.GetCurrentDirectory(), "Temp", "ShellLab");
            at = Array.IndexOf(args, "-ckLook");
            string looks = at >= 0 ? args[at + 1] : DefaultLooks;
            Directory.CreateDirectory(outDir);
            var report = new StringBuilder();
            try
            {
                EditorSceneManager.OpenScene(NightSliceBuilder.ScenePath, OpenSceneMode.Single);
                var player = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
                var cam = player.PlayerCamera;
                player.Flashlight.enabled = false;
                report.AppendLine($"camera near {cam.nearClipPlane} far {cam.farClipPlane} fov {cam.fieldOfView}");

                foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Where(g => g.name.StartsWith("Prop_desk_lamp")))
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                        report.AppendLine($"{go.name}/{r.name} at {go.transform.position} bounds min {r.bounds.min:F3} max {r.bounds.max:F3}");

                var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                Light moon = lights.First(l => l.name == "Moon");
                Light[] fills = lights.Where(l => l.name.StartsWith("Fill_")).ToArray();
                bool first = true;
                foreach (string look in looks.Split(';'))
                {
                    string[] f = look.Split(',');
                    float V(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
                    cam.transform.SetPositionAndRotation(new Vector3(V(1), V(2), V(3)), Quaternion.Euler(V(4), V(5), 0f));
                    if (first) { Shot(cam, rt, null); first = false; }
                    Shot(cam, rt, Path.Combine(outDir, $"{f[0]}_game.png"));
                    moon.enabled = false;
                    Shot(cam, rt, Path.Combine(outDir, $"{f[0]}_nomoon.png"));
                    moon.enabled = true;
                    foreach (var l in fills) l.enabled = false;
                    Shot(cam, rt, Path.Combine(outDir, $"{f[0]}_nofill.png"));
                    foreach (var l in fills) l.enabled = true;
                }

                // Flat light: geometry only.
                var atmo = UnityEngine.Object.FindFirstObjectByType<SceneAtmosphere>();
                atmo.Ambient = new Color(0.5f, 0.5f, 0.5f);
                atmo.Apply();
                RenderSettings.fog = false;
                foreach (string look in looks.Split(';'))
                {
                    string[] f = look.Split(',');
                    float V(int i) => float.Parse(f[i], System.Globalization.CultureInfo.InvariantCulture);
                    cam.transform.SetPositionAndRotation(new Vector3(V(1), V(2), V(3)), Quaternion.Euler(V(4), V(5), 0f));
                    Shot(cam, rt, Path.Combine(outDir, $"{f[0]}_bright.png"));
                }
                cam.targetTexture = null;
                rt.Release();
            }
            catch (Exception e)
            {
                report.AppendLine("EXCEPTION " + e);
                Debug.LogException(e);
            }
            File.WriteAllText(Path.Combine(outDir, "build_report.txt"), report.ToString());
        }

        private static void Shot(Camera cam, RenderTexture rt, string file)
        {
            cam.targetTexture = rt;
            cam.Render();
            if (file == null) return;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
}
