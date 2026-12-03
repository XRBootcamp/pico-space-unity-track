using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace XRGarden
{
    /// <summary>
    /// Shows the garden of <see cref="GardenCycle"/> in this scene. Every grid spot gets a place: inside the
    /// planter bed (Shared Space) or in a ring around the user (Full Space). The rules live in GardenCycle;
    /// this class only creates, updates and removes the plant visuals.
    /// Visuals are created in Start/Update, never Awake – instantiating in Awake crashes PICO Spatial.
    /// </summary>
    public class GardenManager : MonoBehaviour
    {
        public enum Layout { Bed, Ring }

        [Header("Plants")]
        public List<PlantDefinition> plants = new List<PlantDefinition>();
        [Tooltip("Stage 0 for every plant: the freshly sown seed mound.")]
        public GameObject seedPrefab;
        public float seedScale = 1f;

        [Header("Spots (same grid in both scenes)")]
        public int columns = 3;
        public int rows = 4;
        public Layout layout = Layout.Bed;
        [Tooltip("Bed: local XZ size of the planting area, centred on the plant parent.")]
        public Vector2 bedSize = new Vector2(0.45f, 0.45f);
        [Tooltip("Ring: min/max distance from the plant parent.")]
        public Vector2 ringRadius = new Vector2(1.5f, 4f);
        [Tooltip("Random offset of each spot, as a fraction of the spot spacing – the bed looks less like a grid.")]
        [Range(0f, 0.45f)] public float jitter = 0.2f;

        [Header("Container")]
        [Tooltip("Parent for the plants; its origin is the centre of the soil surface. Defaults to this transform.")]
        public Transform plantParent;

        readonly Dictionary<GardenCycle.Plant, Plant> m_Visuals = new Dictionary<GardenCycle.Plant, Plant>();
        GardenCycle m_Cycle;
        bool m_Dirty;

        void Start()
        {
            if (plantParent == null) plantParent = transform;
            m_Cycle = GardenCycle.GetOrCreate(columns, rows);
            m_Cycle.Changed += OnCycleChanged;
            Sync(false); // the garden coming from the other scene appears as it is
        }

        void OnDestroy()
        {
            if (m_Cycle != null) m_Cycle.Changed -= OnCycleChanged;
        }

        /// <summary>One finished task with difficulty 1–3 (called by <see cref="GardenBridge"/>).</summary>
        public void TaskDone(int difficulty) => m_Cycle?.TaskDone(difficulty);

        [ContextMenu("Test: easy task (★)")] void TestEasy() => TaskDone(1);
        [ContextMenu("Test: medium task (★★)")] void TestMedium() => TaskDone(2);
        [ContextMenu("Test: hard task (★★★)")] void TestHard() => TaskDone(3);
        [ContextMenu("Test: clear bed")] void TestClear() => m_Cycle?.Clear();
        [ContextMenu("Clear saved garden")] void ClearSaved() => GardenCycle.DeleteSave();

        void OnCycleChanged() => m_Dirty = true;

        void Update()
        {
            if (!m_Dirty) return;
            m_Dirty = false;
            Sync(true);
        }

        void Sync(bool animate)
        {
            foreach (var plant in m_Cycle.Plants)
            {
                if (!m_Visuals.TryGetValue(plant, out var visual))
                {
                    visual = CreateVisual(plant);
                    if (visual == null) continue;
                    m_Visuals[plant] = visual;
                }
                visual.SetStage(plant.stage, animate);
            }

            foreach (var gone in m_Visuals.Keys.Where(p => !m_Cycle.Plants.Contains(p)).ToList())
            {
                Destroy(m_Visuals[gone].gameObject);
                m_Visuals.Remove(gone);
            }
        }

        Plant CreateVisual(GardenCycle.Plant plant)
        {
            var def = plants.Find(d => d.kind == plant.kind);
            if (def == null)
            {
                Debug.LogWarning("[XRGarden] no models for " + plant.kind);
                return null;
            }

            var prefabs = new GameObject[GardenCycle.SeedHeadStage + 1];
            var scales = new float[prefabs.Length];
            prefabs[GardenCycle.SeedStage] = seedPrefab;
            scales[GardenCycle.SeedStage] = seedScale;
            for (int stage = 1; stage < prefabs.Length; stage++)
            {
                prefabs[stage] = stage - 1 < def.stages.Length ? def.stages[stage - 1] : null;
                scales[stage] = def.scale;
            }

            var go = new GameObject(plant.kind + "_" + plant.id);
            go.transform.SetParent(plantParent, false);
            go.transform.localPosition = SpotPosition(plant.spot);
            go.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var visual = go.AddComponent<Plant>();
            visual.Init(prefabs, scales);
            return visual;
        }

        Vector3 SpotPosition(int spot)
        {
            int col = spot % columns, row = spot / columns;
            var rng = new System.Random(spot * 7919 + 17); // same offset for a spot every time, in both scenes
            float jx = ((float)rng.NextDouble() - 0.5f) * 2f * jitter;
            float jz = ((float)rng.NextDouble() - 0.5f) * 2f * jitter;

            if (layout == Layout.Bed)
            {
                float cellX = bedSize.x / columns, cellZ = bedSize.y / rows;
                return new Vector3((col + 0.5f + jx) * cellX - bedSize.x * 0.5f, 0f,
                                   (row + 0.5f + jz) * cellZ - bedSize.y * 0.5f);
            }

            float angle = (spot + 0.5f + jx) / (columns * rows) * Mathf.PI * 2f;
            float radius = Mathf.Lerp(ringRadius.x, ringRadius.y, (row + 0.5f + jz) / rows);
            return new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }
    }
}
