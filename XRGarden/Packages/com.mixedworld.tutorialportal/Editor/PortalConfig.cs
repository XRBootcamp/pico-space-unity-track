using System;
using System.IO;
using UnityEngine;

namespace MixedWorld.TutorialPortal.Editor
{
    [Serializable]
    public class PortalAsset
    {
        public string displayName;
        public string publisher;
        public string description;
        // Asset Store page (or search URL); opened by "Download" for Asset Store packages.
        public string storeUrl;
        // File name of the downloaded .unitypackage in the Asset Store cache, e.g. "Toon Fox.unitypackage".
        public string cacheFileName;
        // Folder or file that exists after import, e.g. "Assets/Fox". Used to show "Installed".
        public string installedPath;
        // Optional: install as UPM package instead (real one-click download), e.g. name "com.unity.xr.hands",
        // identifier "com.unity.xr.hands@1.9.0" or a git URL.
        public string upmPackageName;
        public string upmIdentifier;
        // Optional: a file the portal downloads directly into the project (e.g. a model file), saved at downloadPath.
        // sha256 (hex) and sizeBytes are checked after the download when they are set.
        public string downloadUrl;
        public string downloadPath;
        public string sha256;
        public long sizeBytes;
        // The portal opens on the Assets tab while a required asset is missing.
        public bool required;

        public bool IsUpm => !string.IsNullOrEmpty(upmPackageName) && !string.IsNullOrEmpty(upmIdentifier);
        public bool IsFile => !string.IsNullOrEmpty(downloadUrl) && !string.IsNullOrEmpty(downloadPath);
        public bool IsAssetStore => !IsUpm && !IsFile;
    }

    [Serializable]
    public class PortalConfig
    {
        public string windowTitle = "Tutorial Portal";
        public string startTitle = "Welcome";
        public string[] startParagraphs = new string[0];
        public string[] patchParagraphs = new string[0];
        public PortalAsset[] assets = new PortalAsset[0];

        // A project can override the package defaults without touching the package.
        public const string ProjectOverridePath = "Assets/TutorialPortal/portal.json";

        public static PortalConfig Load()
        {
            string path = File.Exists(ProjectOverridePath) ? ProjectOverridePath : PackagePaths.InPackage("Config/portal.json");
            try
            {
                if (path != null && File.Exists(path))
                {
                    var config = JsonUtility.FromJson<PortalConfig>(File.ReadAllText(path));
                    if (config != null)
                        return config;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Tutorial Portal] Could not read {path}: {e.Message}");
            }
            return new PortalConfig();
        }
    }

    internal static class PackagePaths
    {
        // Resolves a file inside this package, wherever it is installed (embedded, git, local).
        public static string InPackage(string relativePath)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PackagePaths).Assembly);
            return info == null ? null : Path.Combine(info.resolvedPath, relativePath);
        }
    }
}
