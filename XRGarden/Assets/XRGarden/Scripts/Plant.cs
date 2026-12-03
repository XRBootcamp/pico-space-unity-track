using UnityEngine;

namespace XRGarden
{
    /// <summary>
    /// The visual of one plant: one instance per stage, only the current stage is visible.
    /// Stages switch by turning the renderer objects on and off – in PICO Spatial, SetActive on an object
    /// with a renderer reaches the device at runtime.
    /// Added at runtime by <see cref="GardenManager"/>.
    /// </summary>
    public class Plant : MonoBehaviour
    {
        public int Stage { get; private set; } = -1;

        GameObject[] m_Stages;

        /// <param name="stagePrefabs">Index = stage (0 = seed mound … 5 = seed head).</param>
        /// <param name="stageScales">Uniform scale per stage.</param>
        public void Init(GameObject[] stagePrefabs, float[] stageScales)
        {
            m_Stages = new GameObject[stagePrefabs.Length];
            for (int i = 0; i < stagePrefabs.Length; i++)
            {
                if (stagePrefabs[i] == null) continue;
                var go = Instantiate(stagePrefabs[i], transform);
                go.name = "Stage" + i;
                go.transform.localScale = Vector3.one * stageScales[i];
                SetVisible(go, false);
                m_Stages[i] = go;
            }
        }

        public void SetStage(int stage)
        {
            if (stage == Stage) return;
            if (IsStage(Stage)) SetVisible(m_Stages[Stage], false);
            Stage = stage;
            if (IsStage(Stage)) SetVisible(m_Stages[Stage], true);
        }

        bool IsStage(int stage) => m_Stages != null && stage >= 0 && stage < m_Stages.Length && m_Stages[stage] != null;

        static void SetVisible(GameObject stage, bool visible)
        {
            foreach (var r in stage.GetComponentsInChildren<Renderer>(true))
                r.gameObject.SetActive(visible);
        }
    }
}
