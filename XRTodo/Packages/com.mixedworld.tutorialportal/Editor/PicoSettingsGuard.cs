using System.IO;
using UnityEditor;
using UnityEngine;

namespace MixedWorld.TutorialPortal.Editor
{
    /// <summary>
    /// Keeps the project's PICO settings (Assets/Resources/PXR_ProjectSetting.asset) intact on the first import of a fresh
    /// clone. During that import PICO's PXR_ProjectSetting.GetProjectConfig() can run before the asset itself is imported;
    /// it then creates a default asset at the same path and overwrites the committed one (hand tracking off, Spatial mode
    /// off). The guard keeps a copy of the healthy file in ProjectSettings/TutorialPortal/ and puts it back when that
    /// happens. A healthy file has "portalInited: 1" (PICO sets it once its setup has run; a fresh default has 0).
    /// Every normal editor start refreshes the copy, so it follows the settings you change.
    /// </summary>
    [InitializeOnLoad]
    public static class PicoSettingsGuard
    {
        const string AssetPath = "Assets/Resources/PXR_ProjectSetting.asset";
        const string BackupPath = "ProjectSettings/TutorialPortal/PXR_ProjectSetting.asset.backup";
        const string HealthyMarker = "portalInited: 1";

        static PicoSettingsGuard() => EditorApplication.delayCall += Check;

        public static void Check()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Check; return; }
            if (!File.Exists(AssetPath)) return;
            string current = File.ReadAllText(AssetPath);
            string backup = File.Exists(BackupPath) ? File.ReadAllText(BackupPath) : null;
            bool healthy = current.Contains(HealthyMarker);
            if (!healthy && backup != null && backup.Contains(HealthyMarker))
            {
                File.WriteAllText(AssetPath, backup);
                AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
                Debug.Log("[Tutorial Portal] PICO settings were reset to defaults during the first import - restored the project's settings.");
                return;
            }
            if (healthy && current != backup)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(BackupPath));
                File.WriteAllText(BackupPath, current);
            }
        }
    }
}
