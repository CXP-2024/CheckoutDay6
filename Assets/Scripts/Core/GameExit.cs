using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CheckoutDay6
{
    /// <summary>
    /// Leaves the game without letting the engine take its Direct3D 12 device apart.
    ///
    /// On the way out Unity 6000.5.7 writes its pipeline cache to disk from ~GfxDeviceD3D12
    /// (the call pattern of ID3D12PipelineLibrary::Serialize), and on the development PC that
    /// call faulted inside D3D12Core.dll on an address that was no longer mapped: five exits
    /// out of six, always after the window had closed. Nothing of ours is at stake by then,
    /// so once the game has finished its own goodbyes the process is ended directly and
    /// Windows reclaims the rest. The price is that the pipeline cache is not rewritten.
    /// </summary>
    public static class GameExit
    {
        private static int s_code;

        /// <summary>Quit, reporting <paramref name="code"/> as the process exit code.</summary>
        public static void Quit(int code = 0)
        {
            s_code = code;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            // Raised after every OnApplicationQuit, for the menu's Quit and for Alt+F4 alike.
            Application.quitting += EndNow;
        }

        private static void EndNow()
        {
            PlayerPrefs.Save();
            Debug.Log("[GameExit] leaving with code " + s_code);
            TerminateProcess(GetCurrentProcess(), (uint)s_code);
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);
#endif
    }
}
