using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MixedWorld.TutorialModels.Editor
{
    /// <summary>Tutorial → Import Tutorial Models: one button that downloads and converts every listed model.</summary>
    public class TutorialModelsWindow : EditorWindow
    {
        TutorialModelsConfig m_Config;
        List<TutorialModelImporter.Result> m_Results;
        Vector2 m_Scroll;

        [MenuItem("Tutorial/Import Tutorial Models", false, 20)]
        public static void Open()
        {
            var window = GetWindow<TutorialModelsWindow>("Tutorial Models");
            window.minSize = new Vector2(520, 360);
            window.Show();
        }

        /// <summary>Same as the button, for other windows (e.g. the Tutorial Portal) and scripts.</summary>
        public static async void ImportAll()
        {
            var config = TutorialModelsConfig.Load();
            if (config == null)
            {
                Debug.LogError("[Tutorial Models] " + TutorialModelsConfig.DefaultPath + " not found.");
                return;
            }
            var results = await TutorialModelImporter.ImportAllAsync(config);
            foreach (var window in Resources.FindObjectsOfTypeAll<TutorialModelsWindow>())
            {
                window.m_Results = results;
                window.Repaint();
            }
        }

        void OnEnable()
        {
            m_Config = TutorialModelsConfig.Load();
            TutorialModelImporter.Finished += Repaint;
        }

        void OnDisable() => TutorialModelImporter.Finished -= Repaint;

        void OnFocus() => m_Config = TutorialModelsConfig.Load();

        void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Tutorial Models", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Downloads the free polyfork.dev models this tutorial uses and converts them for PICO Spatial. " +
                "The models are not part of the repository (licence) - every participant imports them once.",
                MessageType.Info);

            if (m_Config == null)
            {
                EditorGUILayout.HelpBox(TutorialModelsConfig.DefaultPath + " not found.", MessageType.Error);
                return;
            }

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            foreach (var model in m_Config.models)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool imported = TutorialModelImporter.IsImported(m_Config, model);
                    var previous = GUI.color;
                    GUI.color = imported ? new Color(0.45f, 0.85f, 0.45f) : new Color(0.95f, 0.65f, 0.2f);
                    GUILayout.Label(imported ? "●" : "○", GUILayout.Width(16));
                    GUI.color = previous;
                    GUILayout.Label(model.key, EditorStyles.boldLabel, GUILayout.Width(150));
                    GUILayout.Label(model.id, EditorStyles.miniLabel);
                }
            }

            if (m_Results != null && m_Results.Count > 0)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Last import", EditorStyles.boldLabel);
                foreach (var r in m_Results)
                {
                    var type = r.Status == TutorialModelImporter.Status.Error ? MessageType.Error
                        : r.Status == TutorialModelImporter.Status.Warning ? MessageType.Warning : MessageType.None;
                    EditorGUILayout.HelpBox(r.Key + ": " + string.Join("\n", r.Messages), type);
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);
            using (new EditorGUI.DisabledScope(TutorialModelImporter.IsRunning))
            {
                if (GUILayout.Button(TutorialModelImporter.IsRunning ? "Importing …" : "Import Tutorial Models", GUILayout.Height(32)))
                    ImportAll();
            }
            EditorGUILayout.Space(6);
        }
    }
}
