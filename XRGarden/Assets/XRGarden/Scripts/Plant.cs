using UnityEngine;

namespace XRGarden
{
    /// <summary>
    /// The visual of one plant: one instance per stage, only the current stage is visible.
    /// Stages switch by turning the renderer objects on and off – in PICO Spatial, SetActive on an object
    /// with a renderer reaches the device at runtime. Every change plays a short grow-in (scale).
    /// Added at runtime by <see cref="GardenManager"/>.
    /// </summary>
    public class Plant : MonoBehaviour
    {
        const float GrowInDuration = 0.4f;
        const float GrowInStartScale = 0.6f;

        public int Stage { get; private set; } = -1;

        GameObject[] m_Stages;
        float m_GrowIn = GrowInDuration;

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

        public void SetStage(int stage, bool animate)
        {
            if (stage == Stage) return;
            if (IsStage(Stage)) SetVisible(m_Stages[Stage], false);
            Stage = stage;
            if (IsStage(Stage)) SetVisible(m_Stages[Stage], true);

            m_GrowIn = animate ? 0f : GrowInDuration;
            transform.localScale = Vector3.one * (animate ? GrowInStartScale : 1f);
        }

        void Update()
        {
            if (m_GrowIn >= GrowInDuration) return;
            m_GrowIn += Time.deltaTime;
            float t = Mathf.Clamp01(m_GrowIn / GrowInDuration);
            // ease-out-back: overshoots a little and settles at full size
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float eased = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
            transform.localScale = Vector3.one * Mathf.LerpUnclamped(GrowInStartScale, 1f, eased);
        }

        bool IsStage(int stage) => m_Stages != null && stage >= 0 && stage < m_Stages.Length && m_Stages[stage] != null;

        static void SetVisible(GameObject stage, bool visible)
        {
            foreach (var r in stage.GetComponentsInChildren<Renderer>(true))
                r.gameObject.SetActive(visible);
        }
    }
}
