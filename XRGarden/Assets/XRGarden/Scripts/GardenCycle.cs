using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace XRGarden
{
    /// <summary>
    /// The garden's rules, independent of any scene: which plant grows on which spot, and in which stage.
    /// Spots form a grid of <see cref="Columns"/> × <see cref="Rows"/>; each scene decides where a spot is.
    /// One static instance is shared by the Shared Space and the Full Space scene, so the garden survives
    /// the switch. It is saved after every change and restored on the next app start; the very first start
    /// begins with three starter plants (see <see cref="SowStarters"/>).
    /// </summary>
    public class GardenCycle
    {
        /// <summary>Stage 0 is the freshly sown seed mound, stages 1–5 are the plant's models.</summary>
        public const int SeedStage = 0;
        /// <summary>The last stage: the plant has gone to seed and waits for a hard task to scatter its seeds.</summary>
        public const int SeedHeadStage = 5;

        [Serializable]
        public class Plant
        {
            public int id;
            public PlantKind kind;
            public int stage;
            public int spot;
        }

        public static GardenCycle Current { get; private set; }

        /// <summary>Stages of the starter plants: a fresh seed, one in bloom, one gone to seed.</summary>
        public static readonly int[] StarterStages = { SeedStage, 3, SeedHeadStage };

        const string SaveKey = "XRGarden.Garden";

        [Serializable] class SaveData { public int columns; public int rows; public int nextId; public List<Plant> plants; }

        /// <summary>Returns the shared garden: the saved one, or a new one with starter plants (first start, or the grid changed).</summary>
        public static GardenCycle GetOrCreate(int columns, int rows)
        {
            if (Current == null || Current.Columns != columns || Current.Rows != rows)
            {
                Current = Load(columns, rows);
                if (Current == null)
                {
                    Current = new GardenCycle(columns, rows);
                    Current.SowStarters();
                }
            }
            return Current;
        }

        /// <summary>The next app start begins with starter plants again (for recordings; on the headset: clear the app data).</summary>
        public static void DeleteSave()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }

        /// <summary>Raised after every change.</summary>
        public event Action Changed;

        public int Columns { get; }
        public int Rows { get; }
        public int SpotCount => Columns * Rows;
        public IReadOnlyList<Plant> Plants => m_Plants;

        readonly List<Plant> m_Plants = new List<Plant>();
        int m_NextId;

        public GardenCycle(int columns, int rows)
        {
            Columns = Mathf.Max(1, columns);
            Rows = Mathf.Max(1, rows);
        }

        /// <summary>★ easy → wildflower, ★★ medium → cornflower, ★★★ hard → sunflower.</summary>
        public static PlantKind KindFor(int difficulty)
        {
            if (difficulty <= 1) return PlantKind.Wildflower;
            if (difficulty == 2) return PlantKind.Cornflower;
            return PlantKind.Sunflower;
        }

        /// <summary>
        /// One finished task:
        /// 1. a hard task (★★★) makes every plant in the seed-head stage scatter its seeds: the plant is removed and
        ///    two seeds of it are sown on its own spot and a free neighbouring spot (only one seed, on its own spot,
        ///    when all neighbours are taken),
        /// 2. every other plant grows one stage (seed heads stay until the next hard task),
        /// 3. one seed of the task's plant is sown on a random free spot – when the bed is full, nothing is sown.
        /// Seeds sown in this step do not grow in it.
        /// </summary>
        public void TaskDone(int difficulty)
        {
            var sown = new HashSet<Plant>();

            if (difficulty >= 3)
            {
                foreach (var head in m_Plants.Where(p => p.stage == SeedHeadStage).ToList()) // oldest first
                {
                    m_Plants.Remove(head);
                    foreach (int spot in ScatterSpots(head.spot))
                        sown.Add(Sow(head.kind, spot));
                }
            }

            foreach (var plant in m_Plants)
                if (!sown.Contains(plant) && plant.stage < SeedHeadStage)
                    plant.stage++;

            var free = FreeSpots();
            if (free.Count > 0)
                Sow(KindFor(difficulty), free[Random.Range(0, free.Count)]);

            OnChanged();
        }

        /// <summary>
        /// One plant per <see cref="StarterStages"/> entry on a random free spot, each of a different kind
        /// (kinds shuffled). The seed-head plant shows the scatter rule with the first ★★★ task.
        /// </summary>
        public void SowStarters()
        {
            var kinds = ((PlantKind[])Enum.GetValues(typeof(PlantKind))).OrderBy(_ => Random.value).ToList();
            for (int i = 0; i < StarterStages.Length; i++)
            {
                var free = FreeSpots();
                if (free.Count == 0) break;
                Sow(kinds[i % kinds.Count], free[Random.Range(0, free.Count)]).stage = StarterStages[i];
            }
            OnChanged();
        }

        /// <summary>Empties the bed.</summary>
        public void Clear()
        {
            m_Plants.Clear();
            OnChanged();
        }

        // Saved after every change, not on quit: PICO can close the app at any time,
        // e.g. when another app enters Full Space.
        void OnChanged()
        {
            Save();
            Changed?.Invoke();
        }

        void Save()
        {
            var data = new SaveData { columns = Columns, rows = Rows, nextId = m_NextId, plants = m_Plants };
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        static GardenCycle Load(int columns, int rows)
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (json.Length == 0) return null;
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data.columns != columns || data.rows != rows) return null; // saved with another grid: start over
            var cycle = new GardenCycle(columns, rows) { m_NextId = data.nextId };
            cycle.m_Plants.AddRange(data.plants);
            Debug.Log("[XRGarden] restored " + data.plants.Count + " plants");
            return cycle;
        }

        Plant Sow(PlantKind kind, int spot)
        {
            var plant = new Plant { id = m_NextId++, kind = kind, stage = SeedStage, spot = spot };
            m_Plants.Add(plant);
            return plant;
        }

        List<int> ScatterSpots(int spot)
        {
            var spots = new List<int> { spot };
            var freeNeighbours = Neighbours(spot).Where(IsFree).ToList();
            if (freeNeighbours.Count > 0)
                spots.Add(freeNeighbours[Random.Range(0, freeNeighbours.Count)]);
            return spots;
        }

        IEnumerable<int> Neighbours(int spot)
        {
            int col = spot % Columns, row = spot / Columns;
            for (int dr = -1; dr <= 1; dr++)
            for (int dc = -1; dc <= 1; dc++)
            {
                if (dr == 0 && dc == 0) continue;
                int c = col + dc, r = row + dr;
                if (c >= 0 && c < Columns && r >= 0 && r < Rows) yield return r * Columns + c;
            }
        }

        bool IsFree(int spot) => !m_Plants.Any(p => p.spot == spot);

        List<int> FreeSpots() => Enumerable.Range(0, SpotCount).Where(IsFree).ToList();
    }
}
