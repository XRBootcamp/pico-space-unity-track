using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.Networking;

namespace MixedWorld.TutorialPortal.Editor
{
    public enum AssetState
    {
        NotDownloaded,
        Installing,
        Downloaded,
        Installed
    }

    // Detects download/import state of the configured assets and starts downloads/imports.
    // Asset Store .unitypackages cannot be downloaded through a public Unity API, so "Download"
    // opens the store page; the state switches to "Downloaded" once the file is in the local cache.
    // UPM packages and plain files (downloadUrl) are downloaded directly.
    public static class AssetCatalog
    {
        static Dictionary<string, string> s_CacheFiles;
        static readonly Dictionary<string, AddRequest> s_Running = new Dictionary<string, AddRequest>();
        static readonly Dictionary<string, FileDownload> s_Files = new Dictionary<string, FileDownload>();

        class FileDownload
        {
            public PortalAsset asset;
            public UnityWebRequest request;
            public string tempPath;
        }

        public static event Action Changed;

        public static bool Busy => s_Running.Count > 0 || s_Files.Count > 0;

        public static void Invalidate()
        {
            s_CacheFiles = null;
        }

        public static string CacheRoot()
        {
            // A custom location (ASSETSTORE_CACHE_PATH, or the one set in Unity's preferences) holds the
            // "Asset Store-5.x" folder.
            string custom = Environment.GetEnvironmentVariable("ASSETSTORE_CACHE_PATH");
            if (string.IsNullOrEmpty(custom))
                custom = ConfiguredCacheRoot();
            if (!string.IsNullOrEmpty(custom))
            {
                string versioned = Path.Combine(custom, "Asset Store-5.x");
                return Directory.Exists(versioned) ? versioned : custom;
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            switch (Application.platform)
            {
                case RuntimePlatform.OSXEditor:
                    return Path.Combine(home, "Library/Unity/Asset Store-5.x");
                case RuntimePlatform.WindowsEditor:
                    return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Unity", "Asset Store-5.x");
                default:
                    return Path.Combine(home, ".local/share/unity3d/Asset Store-5.x");
            }
        }

        // The cache location chosen in Unity's preferences (Package Manager, My Assets). Unity has no public API for it,
        // so it is read by reflection; null when that is not available.
        static string ConfiguredCacheRoot()
        {
            try
            {
                var manager = Type.GetType("UnityEditorInternal.AssetStoreCachePathManager, UnityEditor.CoreModule");
                var getConfig = manager?.GetMethod("GetConfig", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (getConfig == null)
                    return null;
                var config = getConfig.Invoke(getConfig.IsStatic ? null : Activator.CreateInstance(manager, true), null);
                if (config == null)
                    return null;
                return config.GetType().GetProperty("path", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(config) as string;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string FindInCache(PortalAsset asset)
        {
            if (s_CacheFiles == null)
            {
                s_CacheFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string root = CacheRoot();
                if (Directory.Exists(root))
                {
                    foreach (string file in Directory.GetFiles(root, "*.unitypackage", SearchOption.AllDirectories))
                        s_CacheFiles[Path.GetFileName(file)] = file;
                }
            }

            if (!string.IsNullOrEmpty(asset.cacheFileName))
                return s_CacheFiles.TryGetValue(asset.cacheFileName, out string exact) ? exact : null;

            // Without a configured file name, match the display name ignoring case and punctuation.
            string wanted = Normalize(asset.displayName);
            foreach (var pair in s_CacheFiles)
            {
                if (Normalize(Path.GetFileNameWithoutExtension(pair.Key)) == wanted)
                    return pair.Value;
            }
            return null;
        }

        static string Normalize(string text)
        {
            var chars = (text ?? "").Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray();
            return new string(chars);
        }

        // Imports done through Unity are remembered per project (UserSettings is not in git),
        // so "Installed" works without knowing the target folder of the package.
        const string ImportedListPath = "UserSettings/TutorialPortalImported.txt";

        [InitializeOnLoadMethod]
        static void TrackImports()
        {
            AssetDatabase.importPackageCompleted += name =>
            {
                Directory.CreateDirectory("UserSettings");
                File.AppendAllText(ImportedListPath, Normalize(name) + "\n");
                Changed?.Invoke();
            };
        }

        static bool WasImported(PortalAsset asset)
        {
            if (!File.Exists(ImportedListPath))
                return false;
            string cacheFile = FindInCache(asset);
            string name = Normalize(cacheFile != null ? Path.GetFileNameWithoutExtension(cacheFile) : asset.displayName);
            return File.ReadAllLines(ImportedListPath).Contains(name);
        }

        public static AssetState GetState(PortalAsset asset)
        {
            if (asset.IsUpm)
            {
                if (s_Running.ContainsKey(asset.upmPackageName))
                    return AssetState.Installing;
                return UnityEditor.PackageManager.PackageInfo.FindForPackageName(asset.upmPackageName) != null
                    ? AssetState.Installed
                    : AssetState.NotDownloaded;
            }

            if (asset.IsFile)
            {
                if (s_Files.ContainsKey(asset.downloadPath))
                    return AssetState.Installing;
                return FileComplete(asset) ? AssetState.Installed : AssetState.NotDownloaded;
            }

            if (!string.IsNullOrEmpty(asset.installedPath) &&
                (AssetDatabase.IsValidFolder(asset.installedPath) || File.Exists(asset.installedPath)))
                return AssetState.Installed;
            if (WasImported(asset))
                return AssetState.Installed;

            return FindInCache(asset) != null ? AssetState.Downloaded : AssetState.NotDownloaded;
        }

        public static bool AnyRequiredMissing(PortalConfig config)
        {
            return config.assets != null && config.assets.Any(a => a.required && GetState(a) != AssetState.Installed);
        }

        // Shown while a file download runs, e.g. "Downloading… 42 %".
        public static string ProgressText(PortalAsset asset)
        {
            if (asset.IsFile && s_Files.TryGetValue(asset.downloadPath, out var download))
                return $"Downloading… {Mathf.RoundToInt(download.request.downloadProgress * 100f)} %";
            return "Installing…";
        }

        public static void Download(PortalAsset asset)
        {
            if (asset.IsUpm)
            {
                s_Running[asset.upmPackageName] = Client.Add(asset.upmIdentifier);
                StartPolling();
            }
            else if (asset.IsFile)
            {
                StartFileDownload(asset);
            }
            else if (!string.IsNullOrEmpty(asset.storeUrl))
            {
                Application.OpenURL(asset.storeUrl);
            }
            Changed?.Invoke();
        }

        public static void Import(PortalAsset asset)
        {
            string path = FindInCache(asset);
            if (path == null)
                return;
#if UNITY_6000_6_OR_NEWER
            UnityEditor.AssetPackage.Package.Import(path, true);
#else
            AssetDatabase.ImportPackage(path, true);
#endif
        }

        static bool FileComplete(PortalAsset asset)
        {
            if (!File.Exists(asset.downloadPath))
                return false;
            return asset.sizeBytes <= 0 || new FileInfo(asset.downloadPath).Length == asset.sizeBytes;
        }

        // Downloads into the project's Temp folder (not imported by Unity) and moves the file into place once it is
        // complete and verified.
        static void StartFileDownload(PortalAsset asset)
        {
            if (s_Files.ContainsKey(asset.downloadPath))
                return;
            string tempPath = Path.Combine("Temp", "TutorialPortal", Path.GetFileName(asset.downloadPath) + ".part");
            Directory.CreateDirectory(Path.GetDirectoryName(tempPath));
            var request = new UnityWebRequest(asset.downloadUrl, UnityWebRequest.kHttpVerbGET)
            {
                downloadHandler = new DownloadHandlerFile(tempPath) { removeFileOnAbort = true }
            };
            request.SendWebRequest();
            s_Files[asset.downloadPath] = new FileDownload { asset = asset, request = request, tempPath = tempPath };
            StartPolling();
        }

        static void FinishFileDownload(FileDownload download)
        {
            var asset = download.asset;
            try
            {
                if (download.request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[Tutorial Portal] Downloading {asset.displayName} failed: {download.request.error}");
                    return;
                }
                string problem = Verify(download.tempPath, asset);
                if (problem != null)
                {
                    Debug.LogError($"[Tutorial Portal] {asset.displayName}: {problem}. The file was not saved, try again.");
                    return;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(asset.downloadPath));
                if (File.Exists(asset.downloadPath))
                    File.Delete(asset.downloadPath);
                File.Move(download.tempPath, asset.downloadPath);
                AssetDatabase.Refresh();
                Debug.Log($"[Tutorial Portal] {asset.displayName} saved to {asset.downloadPath}.");
            }
            finally
            {
                if (File.Exists(download.tempPath))
                    File.Delete(download.tempPath);
                download.request.Dispose();
            }
        }

        // Null when the file matches the configured size and SHA-256, otherwise what is wrong.
        static string Verify(string path, PortalAsset asset)
        {
            long length = new FileInfo(path).Length;
            if (asset.sizeBytes > 0 && length != asset.sizeBytes)
                return $"expected {asset.sizeBytes} bytes, got {length}";
            if (string.IsNullOrEmpty(asset.sha256))
                return null;
            using (var stream = File.OpenRead(path))
            using (var sha = SHA256.Create())
            {
                string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                return hash == asset.sha256.ToLowerInvariant() ? null : "the checksum does not match";
            }
        }

        static void StartPolling()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            var done = new List<string>();
            foreach (var pair in s_Running)
            {
                if (!pair.Value.IsCompleted)
                    continue;
                if (pair.Value.Status == StatusCode.Failure)
                    Debug.LogError($"[Tutorial Portal] Installing {pair.Key} failed: {pair.Value.Error.message}");
                done.Add(pair.Key);
            }
            foreach (string key in done)
                s_Running.Remove(key);

            var finished = s_Files.Where(pair => pair.Value.request.isDone).Select(pair => pair.Key).ToList();
            foreach (string key in finished)
            {
                FinishFileDownload(s_Files[key]);
                s_Files.Remove(key);
            }

            if (!Busy)
                EditorApplication.update -= Poll;
            if (done.Count > 0 || finished.Count > 0)
                Changed?.Invoke();
        }
    }
}
