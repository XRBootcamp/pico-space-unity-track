using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MixedWorld.TutorialModels.Editor
{
    /// <summary>
    /// macOS: a repository downloaded as ZIP through a browser marks every file as quarantined, and
    /// Gatekeeper then refuses to load the connector's QuickJS plugins (ad-hoc signed). Clearing the
    /// flag before the first bake keeps "Import Tutorial Models" a one-click step. A git clone is not
    /// affected; on other platforms this does nothing.
    /// </summary>
    [InitializeOnLoad]
    static class PolyforkQuarantineFix
    {
        const string PluginFolder = "Packages/dev.polyfork.unity-connector/Editor/Puerts/Vendor/Plugins/macOS";
        const string DoneKey = "MixedWorld.TutorialModels.QuarantineChecked";

        static PolyforkQuarantineFix()
        {
            if (!SessionState.GetBool(DoneKey, false)) Apply();
        }

        public static void Apply()
        {
            SessionState.SetBool(DoneKey, true);
            if (Application.platform != RuntimePlatform.OSXEditor) return;
            var folder = Path.GetFullPath(PluginFolder);
            if (!Directory.Exists(folder)) return;
            try
            {
                using (var process = Process.Start(new ProcessStartInfo("/usr/bin/xattr", $"-dr com.apple.quarantine \"{folder}\"")
                       {
                           UseShellExecute = false,
                           CreateNoWindow = true,
                           RedirectStandardError = true
                       }))
                {
                    process?.WaitForExit(5000);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Tutorial Models] Could not clear the macOS quarantine flag of the Polyfork plugins: " + e.Message);
            }
        }
    }
}
