using UnityEditor;
using UnityEngine;
using MixedWorld.SpatialAdapterPatch.Editor;

namespace MixedWorld.TutorialPortal.Editor
{
    public class TutorialPortalWindow : EditorWindow
    {
        static readonly string[] Tabs = { "Start", "Assets", "Patch for Unity 6.6" };
        const int AssetsTab = 1;
        const int PatchTab = 2;
        const string TabKey = "MixedWorld.TutorialPortal.Tab";
        const string ShowOnStartupKey = "MixedWorld.TutorialPortal.ShowOnStartup";
        const string OpenedThisSessionKey = "MixedWorld.TutorialPortal.OpenedThisSession";

        static readonly Color Green = new Color(0.33f, 0.80f, 0.38f);
        static readonly Color Orange = new Color(0.95f, 0.65f, 0.20f);
        static readonly Color Red = new Color(0.95f, 0.35f, 0.30f);

        int m_Tab;
        Vector2 m_Scroll;
        PortalConfig m_Config;
        GUIStyle m_Title, m_Body, m_Name, m_TabButton, m_Card;

        [MenuItem("Tutorial/Portal", false, 0)]
        public static void Open()
        {
            OpenOnTab(-1);
        }

        static void OpenOnTab(int tab)
        {
            var window = GetWindow<TutorialPortalWindow>();
            window.minSize = new Vector2(680, 440);
            if (tab >= 0)
                window.SetTab(tab);
            window.Show();
        }

        // Start screen: opens once per editor session (per project), directly on the patch tab when it is needed.
        [InitializeOnLoadMethod]
        static void OpenOnStartup()
        {
            if (Application.isBatchMode || SessionState.GetBool(OpenedThisSessionKey, false))
                return;
            SessionState.SetBool(OpenedThisSessionKey, true);
            if (!EditorPrefs.GetBool(ShowOnStartupKey + ProjectKey(), true))
                return;
            EditorApplication.delayCall += () =>
            {
                bool patchNeeded = SpatialAdapterUnity66Patch.RequiredForThisEditor &&
                                   SpatialAdapterUnity66Patch.GetStatus().AdapterInstalled &&
                                   !SpatialAdapterUnity66Patch.GetStatus().Complete;
                bool assetsMissing = TutorialModelsBridge.Missing || AssetCatalog.AnyRequiredMissing(PortalConfig.Load());
                OpenOnTab(patchNeeded ? PatchTab : assetsMissing ? AssetsTab : -1);
            };
        }

        static string ProjectKey()
        {
            return "." + Application.dataPath.GetHashCode();
        }

        void OnEnable()
        {
            m_Tab = Mathf.Clamp(EditorPrefs.GetInt(TabKey, 0), 0, Tabs.Length - 1);
            m_Config = PortalConfig.Load();
            titleContent = new GUIContent(string.IsNullOrEmpty(m_Config.windowTitle) ? "Tutorial Portal" : m_Config.windowTitle);
            SpatialAdapterUnity66Patch.StateChanged += Repaint;
            AssetCatalog.Changed += Repaint;
        }

        void OnDisable()
        {
            SpatialAdapterUnity66Patch.StateChanged -= Repaint;
            AssetCatalog.Changed -= Repaint;
        }

        void OnFocus()
        {
            // Pick up downloads/imports done outside the window.
            AssetCatalog.Invalidate();
            SpatialAdapterUnity66Patch.InvalidateStatus();
            TutorialModelsBridge.Refresh();
        }

        void OnInspectorUpdate()
        {
            if (AssetCatalog.Busy)
                Repaint(); // download progress
            if (!TutorialModelsBridge.Available) return;
            bool running = TutorialModelsBridge.IsRunning;
            if (running || m_ModelsWereRunning)
            {
                if (!running) TutorialModelsBridge.Refresh();
                Repaint();
            }
            m_ModelsWereRunning = running;
        }

        // The Assets tab is only shown when Config/portal.json lists assets or the project has tutorial models.
        bool HasListedAssets => m_Config.assets != null && m_Config.assets.Length > 0;
        bool HasAssetStoreAssets => HasListedAssets && System.Array.Exists(m_Config.assets, a => a.IsAssetStore);
        bool HasAssets => HasListedAssets || TutorialModelsBridge.Available;
        bool m_ModelsWereRunning;

        void SetTab(int tab)
        {
            m_Tab = tab;
            EditorPrefs.SetInt(TabKey, tab);
        }

        void InitStyles()
        {
            if (m_Title != null)
                return;
            m_Title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 18, margin = new RectOffset(0, 0, 4, 10) };
            m_Body = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true, fontSize = 12, margin = new RectOffset(0, 0, 2, 8) };
            m_Name = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13 };
            m_TabButton = new GUIStyle(EditorStyles.toolbarButton) { fixedHeight = 30, fontSize = 12 };
            m_Card = new GUIStyle("HelpBox") { padding = new RectOffset(10, 10, 8, 8), margin = new RectOffset(0, 0, 0, 8) };
        }

        void OnGUI()
        {
            InitStyles();

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar, GUILayout.Height(30)))
            {
                for (int i = 0; i < Tabs.Length; i++)
                {
                    if (i == AssetsTab && !HasAssets)
                        continue;
                    bool selected = GUILayout.Toggle(m_Tab == i, Tabs[i], m_TabButton, GUILayout.Height(30));
                    if (selected && m_Tab != i)
                        SetTab(i);
                }
            }

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(16, 16, 12, 12) }))
            {
                switch (m_Tab == AssetsTab && !HasAssets ? 0 : m_Tab)
                {
                    case 0: DrawStart(); break;
                    case 1: DrawAssets(); break;
                    default: DrawPatch(); break;
                }
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawStart()
        {
            GUILayout.Label(m_Config.startTitle, m_Title);
            foreach (string paragraph in m_Config.startParagraphs)
                GUILayout.Label(paragraph, m_Body);

            GUILayout.Space(12);
            GUILayout.Label("Project", m_Name);
            GUILayout.Label($"Unity {Application.unityVersion}", m_Body);
            bool android = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            ColoredLabel(android ? "Build target: Android" : $"Build target: {EditorUserBuildSettings.activeBuildTarget} (PICO needs Android)", android ? Green : Orange);

            GUILayout.Space(16);
            string key = ShowOnStartupKey + ProjectKey();
            bool show = EditorGUILayout.ToggleLeft("Show this window when the project opens", EditorPrefs.GetBool(key, true));
            EditorPrefs.SetBool(key, show);
        }

        void DrawAssets()
        {
            GUILayout.Label("Assets", m_Title);
            if (TutorialModelsBridge.Available)
                DrawTutorialModels();

            foreach (var asset in m_Config.assets)
            {
                using (new EditorGUILayout.HorizontalScope(m_Card))
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        GUILayout.Label(asset.displayName, m_Name);
                        if (!string.IsNullOrEmpty(asset.publisher))
                            GUILayout.Label(asset.publisher, EditorStyles.miniLabel);
                        if (!string.IsNullOrEmpty(asset.description))
                            GUILayout.Label(asset.description, m_Body);
                    }

                    using (new EditorGUILayout.VerticalScope(GUILayout.Width(150)))
                    {
                        switch (AssetCatalog.GetState(asset))
                        {
                            case AssetState.Installed:
                                ColoredLabel("Installed", Green);
                                break;
                            case AssetState.Installing:
                                GUILayout.Label(AssetCatalog.ProgressText(asset), m_Body);
                                break;
                            case AssetState.Downloaded:
                                ColoredLabel("Downloaded", Green);
                                if (GUILayout.Button("Import", GUILayout.Height(26)))
                                    AssetCatalog.Import(asset);
                                break;
                            default:
                                if (GUILayout.Button("Download", GUILayout.Height(26)))
                                    AssetCatalog.Download(asset);
                                break;
                        }
                    }
                }
            }

            if (!HasAssetStoreAssets)
                return;
            GUILayout.Space(8);
            GUILayout.Label("Asset Store packages: \"Download\" opens the store page. Add the asset to My Assets and download it in the Package Manager (My Assets) – the status here switches to \"Downloaded\" automatically.", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Open Package Manager", GUILayout.Width(180)))
                EditorApplication.ExecuteMenuItem("Window/Package Manager");
        }

        void DrawPatch()
        {
            GUILayout.Label("Patch for Unity 6.6", m_Title);
            var status = SpatialAdapterUnity66Patch.GetStatus();

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    foreach (string paragraph in m_Config.patchParagraphs)
                        GUILayout.Label(paragraph, m_Body);
                }

                GUILayout.Space(16);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(210)))
                {
                    DrawPatchActions(status);
                }
            }

            GUILayout.Space(12);
            GUILayout.Label("Status", m_Name);
            GUILayout.Label($"Unity {Application.unityVersion} – patch {(SpatialAdapterUnity66Patch.RequiredForThisEditor ? "required" : "not required (only for 6000.5+)")}", m_Body);
            if (!status.AdapterInstalled)
            {
                ColoredLabel($"{SpatialAdapterUnity66Patch.AdapterPackage} is not installed", Orange);
                return;
            }
            Check(status.Embedded, $"Spatial Adapter {status.AdapterVersion} embedded in Packages/");
            Check(status.SourcePatched, "3 Spatial Adapter files patched");
            Check(status.TestsRemoved, "Outdated ShaderGraph tests removed");
        }

        void DrawPatchActions(SpatialAdapterUnity66Patch.Status status)
        {
            if (SpatialAdapterUnity66Patch.IsRunning)
            {
                GUILayout.Label(SpatialAdapterUnity66Patch.Message, m_Body);
                Repaint();
                return;
            }

            if (status.Complete)
            {
                ColoredLabel(SpatialAdapterUnity66Patch.LastRunSucceeded ? "Patch applied successfully" : "Patched", Green);
                GUILayout.Space(8);
                if (GUILayout.Button("Revert patch", GUILayout.Height(22)) &&
                    EditorUtility.DisplayDialog("Revert patch",
                        "To use the official Spatial Adapter again: close Unity, delete the folder Packages/com.bytedance.pico.spatialadapter and reopen the project.\n\nOn Unity 6000.5+ the project will not compile afterwards.",
                        "Show folder", "Cancel"))
                    SpatialAdapterUnity66Patch.Revert();
                return;
            }

            using (new EditorGUI.DisabledScope(!status.AdapterInstalled))
            {
                string label = SpatialAdapterUnity66Patch.RequiredForThisEditor ? "Apply patch" : "Apply patch anyway";
                if (GUILayout.Button(label, GUILayout.Height(34)))
                    SpatialAdapterUnity66Patch.Apply();
            }
            if (SpatialAdapterUnity66Patch.LastRunFailed)
                ColoredLabel(SpatialAdapterUnity66Patch.Message, Red);
        }

        // Free Polyfork models of this project (com.mixedworld.tutorialmodels): not in the repository (licence),
        // every participant imports them once.
        void DrawTutorialModels()
        {
            using (new EditorGUILayout.HorizontalScope(m_Card))
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Label("Tutorial models", m_Name);
                    GUILayout.Label("polyfork.dev – free models", EditorStyles.miniLabel);
                    GUILayout.Label("The 3D models this project uses. They are not part of the repository (licence) – import them once. Everybody gets exactly the same models.", m_Body);
                    if (GUILayout.Button("Details", EditorStyles.miniButton, GUILayout.Width(70)))
                        TutorialModelsBridge.OpenWindow();
                }

                using (new EditorGUILayout.VerticalScope(GUILayout.Width(150)))
                {
                    int imported = TutorialModelsBridge.Imported, total = TutorialModelsBridge.Total;
                    if (TutorialModelsBridge.IsRunning)
                        GUILayout.Label("Importing…", m_Body);
                    else if (total > 0 && imported >= total)
                        ColoredLabel($"Imported ({total})", Green);
                    else
                    {
                        GUILayout.Label($"{imported} of {total} imported", m_Body);
                        if (GUILayout.Button("Import", GUILayout.Height(26)))
                            TutorialModelsBridge.ImportAll();
                    }
                }
            }
        }

        void Check(bool ok, string text)
        {
            ColoredLabel((ok ? "✓ " : "✗ ") + text, ok ? Green : Orange);
        }

        void ColoredLabel(string text, Color color)
        {
            var style = new GUIStyle(m_Body) { normal = { textColor = color }, fontStyle = FontStyle.Bold };
            GUILayout.Label(text, style);
        }
    }
}
