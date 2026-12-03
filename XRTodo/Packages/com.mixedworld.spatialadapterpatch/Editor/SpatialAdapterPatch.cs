using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace MixedWorld.SpatialAdapterPatch.Editor
{
    // Makes PICO Spatial Adapter 6.1.0 compile on Unity 6000.5+ (e.g. 6.6): embeds the adapter,
    // patches the 3 files with the 5 compile errors and deletes the outdated test folder.
    // Requires PICO's current USD/glTF forks (projects created from the current PICO templates have them).
    // Idempotent: every step checks the current state first, so it can be re-run or resumed after a domain reload.
    // All source changes are wrapped in #if UNITY_6000_5_OR_NEWER, so the patched adapter still works on 6000.3.
    // Contains no PICO code: it only edits the adapter that the Package Manager installed locally.
    public static class SpatialAdapterUnity66Patch
    {
        public const string AdapterPackage = "com.bytedance.pico.spatialadapter";
        const string TestsFolder = "Exporter/Editor/ShaderGraph/Tests";
        const string MenuRoot = "Tools/PICO Spatial Adapter/";
        const string LogPrefix = "[Spatial Adapter Patch] ";

        const string RunKey = "MixedWorld.SpatialAdapterPatch.Running";
        const string AttemptKey = "MixedWorld.SpatialAdapterPatch.Attempted";
        const string MessageKey = "MixedWorld.SpatialAdapterPatch.Message";
        const string ResultKey = "MixedWorld.SpatialAdapterPatch.Result"; // "", "ok", "error"
        const string EmbedRequestedKey = "MixedWorld.SpatialAdapterPatch.EmbedRequested";
        const string WaitSinceKey = "MixedWorld.SpatialAdapterPatch.WaitSince";
        const string VerifyAtKey = "MixedWorld.SpatialAdapterPatch.VerifyAt";

        class SourceEdit
        {
            public string File;
            public string[] Find;     // consecutive lines, compared trimmed
            public string[] Replace;  // relative indentation; lines starting with '#' are not indented
            public string Marker;     // present once the edit is applied
        }

        static readonly SourceEdit[] Edits =
        {
            new SourceEdit
            {
                File = "Exporter/Editor/Exporter/SpatialAdapterPrefabExporter.cs",
                Find = new[] { "idComponent.PrefabIdentifier = prefab.GetInstanceID();" },
                Replace = new[]
                {
                    "#if UNITY_6000_5_OR_NEWER",
                    "idComponent.PrefabIdentifier = unchecked((int)EntityId.ToULong(prefab.GetEntityId()));",
                    "#else",
                    "idComponent.PrefabIdentifier = prefab.GetInstanceID();",
                    "#endif"
                },
                Marker = "EntityId.ToULong(prefab.GetEntityId())"
            },
            new SourceEdit
            {
                File = "Exporter/Editor/Exporter/SpatialAdapterShaderGraphExporter.cs",
                Find = new[] { "int shaderId = shader.GetInstanceID();" },
                Replace = new[]
                {
                    "#if UNITY_6000_5_OR_NEWER",
                    "int shaderId = unchecked((int)EntityId.ToULong(shader.GetEntityId()));",
                    "#else",
                    "int shaderId = shader.GetInstanceID();",
                    "#endif"
                },
                Marker = "EntityId.ToULong(shader.GetEntityId())"
            },
            new SourceEdit
            {
                File = "Exporter/Editor/Settings/SpatialAdapterRuntimeSettings.cs",
                Find = new[] { "return property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0;" },
                Replace = new[]
                {
                    "#if UNITY_6000_5_OR_NEWER",
                    "return property.objectReferenceValue == null && !property.objectReferenceEntityIdValue.Equals(EntityId.None);",
                    "#else",
                    "return property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0;",
                    "#endif"
                },
                Marker = "return property.objectReferenceValue == null && !property.objectReferenceEntityIdValue.Equals(EntityId.None);"
            },
            new SourceEdit
            {
                File = "Exporter/Editor/Settings/SpatialAdapterRuntimeSettings.cs",
                Find = new[]
                {
                    "if (property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)",
                    "{",
                    "property.objectReferenceInstanceIDValue = 0;"
                },
                Replace = new[]
                {
                    "#if UNITY_6000_5_OR_NEWER",
                    "if (property.objectReferenceValue == null && !property.objectReferenceEntityIdValue.Equals(EntityId.None))",
                    "{",
                    "    property.objectReferenceEntityIdValue = EntityId.None;",
                    "#else",
                    "if (property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)",
                    "{",
                    "    property.objectReferenceInstanceIDValue = 0;",
                    "#endif"
                },
                Marker = "property.objectReferenceEntityIdValue = EntityId.None;"
            }
        };

        public class Status
        {
            public bool AdapterInstalled;
            public string AdapterVersion;
            public string AdapterPath;
            public bool Embedded;
            public bool SourcePatched;
            public bool TestsRemoved;

            public bool Complete => AdapterInstalled && Embedded && SourcePatched && TestsRemoved;
        }

        public static event Action StateChanged;

        static Status s_Status;
        static Request s_Request;
        static string s_RequestLabel;

#if UNITY_6000_5_OR_NEWER
        public static bool RequiredForThisEditor => true;
#else
        public static bool RequiredForThisEditor => false;
#endif

        public static bool IsRunning => SessionState.GetBool(RunKey, false);
        public static string Message => SessionState.GetString(MessageKey, "");
        public static bool LastRunSucceeded => SessionState.GetString(ResultKey, "") == "ok";
        public static bool LastRunFailed => SessionState.GetString(ResultKey, "") == "error";

        public static void InvalidateStatus()
        {
            s_Status = null;
        }

        public static Status GetStatus()
        {
            if (s_Status != null)
                return s_Status;

            var status = new Status();
            var adapter = UnityEditor.PackageManager.PackageInfo.FindForPackageName(AdapterPackage);
            if (adapter != null)
            {
                status.AdapterInstalled = true;
                status.AdapterVersion = adapter.version;
                status.AdapterPath = adapter.resolvedPath;
                status.Embedded = adapter.source == PackageSource.Embedded;
                status.SourcePatched = Edits.All(e => FileContains(Path.Combine(adapter.resolvedPath, e.File), e.Marker));
                status.TestsRemoved = !Directory.Exists(Path.Combine(adapter.resolvedPath, TestsFolder));
            }

            s_Status = status;
            return status;
        }

        [MenuItem(MenuRoot + "Apply Unity 6.6 Patch", false, 20)]
        static void ApplyFromMenu()
        {
            if (!RequiredForThisEditor && !Application.isBatchMode &&
                !EditorUtility.DisplayDialog("PICO Spatial Adapter Patch",
                    $"Unity {Application.unityVersion} does not need this patch (only 6000.5+).\n\n" +
                    "The patched adapter still works here, but it is embedded and no longer receives PICO updates. Apply anyway?",
                    "Apply", "Cancel"))
                return;
            Apply();
        }

        [MenuItem(MenuRoot + "Apply Unity 6.6 Patch", true)]
        static bool ApplyValidate()
        {
            return !IsRunning;
        }

        public static void Apply()
        {
            SessionState.SetBool(RunKey, true);
            SessionState.SetString(AttemptKey, "");
            SessionState.SetString(ResultKey, "");
            SessionState.EraseString(EmbedRequestedKey);
            SessionState.EraseFloat(VerifyAtKey);
            SessionState.EraseFloat(WaitSinceKey);
            SetMessage("Working…");
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        // Deleting the embedded package while the editor runs crashed Unity 6000.6.3f1 in a test
        // (ProjectBrowser refresh), so revert only shows the folder; delete it with Unity closed.
        [MenuItem(MenuRoot + "Revert Unity 6.6 Patch", false, 21)]
        static void RevertFromMenu()
        {
            string embedded = Path.Combine("Packages", AdapterPackage);
            if (!Directory.Exists(embedded))
            {
                Debug.Log(LogPrefix + "Nothing to revert: the Spatial Adapter is not embedded in Packages/.");
                return;
            }
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("PICO Spatial Adapter Patch",
                    $"To revert: close Unity, delete the folder\n\n{embedded}\n\nand reopen the project. " +
                    "The official adapter from the Package Manager is used again.\n\n" +
                    "The folder is not deleted automatically: deleting it while Unity runs crashed the editor in a test.",
                    "Show folder");
            Revert();
        }

        // Shows the embedded adapter folder without a dialog (callers explain the next steps themselves).
        public static void Revert()
        {
            string embedded = Path.Combine("Packages", AdapterPackage);
            if (Directory.Exists(embedded))
                EditorUtility.RevealInFinder(embedded);
        }

        [MenuItem(MenuRoot + "Log Patch Status", false, 40)]
        public static void LogStatus()
        {
            InvalidateStatus();
            var s = GetStatus();
            Debug.Log(LogPrefix + $"Unity {Application.unityVersion}, patch required: {RequiredForThisEditor}, adapter installed: {s.AdapterInstalled} {s.AdapterVersion}, " +
                      $"embedded: {s.Embedded}, source patched: {s.SourcePatched}, tests removed: {s.TestsRemoved}, complete: {s.Complete}");
        }

        [InitializeOnLoadMethod]
        static void ResumeAfterReload()
        {
            if (IsRunning)
                EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (s_Request != null)
            {
                if (!s_Request.IsCompleted)
                    return;
                if (s_Request.Status == StatusCode.Failure)
                {
                    Fail($"{s_RequestLabel} failed: {s_Request.Error?.message}");
                    return;
                }
                if (s_Request is EmbedRequest)
                    SessionState.SetString(EmbedRequestedKey, "1");
                s_Request = null;
                InvalidateStatus();
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            InvalidateStatus();
            var s = GetStatus();
            if (!s.AdapterInstalled)
            {
                Fail($"{AdapterPackage} is not installed in this project.");
                return;
            }

            if (!s.Embedded)
            {
                // The embed request completes before the Package Manager has registered the embedded package.
                // Files edited before that are overwritten by the following resolve, so wait for the registration.
                if (SessionState.GetString(EmbedRequestedKey, "") != "")
                {
                    if (Now() - SessionState.GetFloat(WaitSinceKey, Now()) > 180f)
                        Fail("The Package Manager did not finish embedding the Spatial Adapter.");
                    return;
                }
                if (!MarkAttempt("embed"))
                {
                    Fail("Embedding the Spatial Adapter did not work.");
                    return;
                }
                SessionState.SetFloat(WaitSinceKey, Now());
                Start(Client.Embed(AdapterPackage), "Embedding the Spatial Adapter");
                return;
            }

            // After editing, wait for a quiet period and check again that the Package Manager did not restore the files.
            float verifyAt = SessionState.GetFloat(VerifyAtKey, 0f);
            if (verifyAt > 0f)
            {
                if (Now() < verifyAt)
                    return;
                if (s.SourcePatched && s.TestsRemoved)
                {
                    Finish();
                    return;
                }
                if (!MarkAttempt("patch-retry"))
                {
                    Fail("The patched files were restored by the Package Manager. Please apply the patch again.");
                    return;
                }
            }

            string error = PatchSources(s.AdapterPath);
            if (error != null)
            {
                Fail(error);
                return;
            }

            string tests = Path.Combine(s.AdapterPath, TestsFolder);
            if (Directory.Exists(tests))
            {
                FileUtil.DeleteFileOrDirectory(tests);
                FileUtil.DeleteFileOrDirectory(tests + ".meta");
            }

            SetMessage("Checking the patched files…");
            SessionState.SetFloat(VerifyAtKey, Now() + 5f);
            AssetDatabase.Refresh();
        }

        static float Now()
        {
            return (float)EditorApplication.timeSinceStartup;
        }

        static void Start(Request request, string label)
        {
            s_Request = request;
            s_RequestLabel = label;
            SetMessage(label + "…");
        }

        static string PatchSources(string adapterPath)
        {
            foreach (var edit in Edits)
            {
                string path = Path.Combine(adapterPath, edit.File);
                if (!File.Exists(path))
                    return $"File not found: {edit.File}. The Spatial Adapter version differs from 6.1.0.";

                byte[] raw = File.ReadAllBytes(path);
                bool bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
                string text = new UTF8Encoding(false).GetString(raw, bom ? 3 : 0, raw.Length - (bom ? 3 : 0));
                if (text.Contains(edit.Marker))
                    continue;

                string newline = text.Contains("\r\n") ? "\r\n" : "\n";
                var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
                int index = FindSequence(lines, edit.Find);
                if (index < 0)
                    return $"Expected code not found in {edit.File}. The Spatial Adapter version differs from 6.1.0 (maybe PICO fixed it already).";

                string line = lines[index];
                string indent = line.Substring(0, line.Length - line.TrimStart().Length);
                var replacement = edit.Replace.Select(r => r.StartsWith("#") ? r : indent + r);
                lines.RemoveRange(index, edit.Find.Length);
                lines.InsertRange(index, replacement);

                byte[] body = new UTF8Encoding(false).GetBytes(string.Join(newline, lines));
                File.WriteAllBytes(path, bom ? new byte[] { 0xEF, 0xBB, 0xBF }.Concat(body).ToArray() : body);
            }
            return null;
        }

        static int FindSequence(System.Collections.Generic.List<string> lines, string[] find)
        {
            for (int i = 0; i + find.Length <= lines.Count; i++)
            {
                bool match = true;
                for (int j = 0; j < find.Length && match; j++)
                    match = lines[i + j].Trim() == find[j];
                if (match)
                    return i;
            }
            return -1;
        }

        static bool FileContains(string path, string text)
        {
            return File.Exists(path) && File.ReadAllText(path).Contains(text);
        }

        // Returns false if this step was already attempted in the current run (prevents endless loops).
        static bool MarkAttempt(string step)
        {
            string attempted = SessionState.GetString(AttemptKey, "");
            if (attempted.Split('|').Contains(step))
                return false;
            SessionState.SetString(AttemptKey, attempted + "|" + step);
            return true;
        }

        static void Finish()
        {
            SessionState.SetBool(RunKey, false);
            SessionState.SetString(ResultKey, "ok");
            SessionState.EraseFloat(VerifyAtKey);
            SetMessage("Patch applied. Unity recompiles now.");
            EditorApplication.update -= Tick;
            InvalidateStatus();
            Debug.Log(LogPrefix + "Unity 6.6 patch applied.");
            AssetDatabase.Refresh();
        }

        static void Fail(string message)
        {
            s_Request = null;
            SessionState.SetBool(RunKey, false);
            SessionState.SetString(ResultKey, "error");
            SetMessage(message);
            EditorApplication.update -= Tick;
            InvalidateStatus();
            Debug.LogError(LogPrefix + message);
        }

        static void SetMessage(string message)
        {
            SessionState.SetString(MessageKey, message);
            StateChanged?.Invoke();
        }
    }
}
