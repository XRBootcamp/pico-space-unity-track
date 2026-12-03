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
    /// One static instance holds the garden. Nothing is saved – every app start begins with three starter plants
    /// (see <see cref="SowStarters"/>).
    /// </summary>
    public class GardenCycle
    {
        /// <summary>Stage 0 is the freshly sown seed mound, stages 1–5 are the plant's models.</summary>
        public const int SeedStage = 0;
        /// <summary>The last stage: the plant has gone to seed.</summary>
        public const int SeedHeadStage = 5;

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

        /// <summary>Returns the shared garden, creating it with starter plants on first use (or when the grid changes).</summary>
        public static GardenCycle GetOrCreate(int columns, int rows)
        {
            if (Current == null || Current.Columns != columns || Current.Rows != rows)
            {
                Current = new GardenCycle(columns, rows);
                Current.SowStarters();
            }
            return Current;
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

        /// <summary>
        /// One plant per <see cref="StarterStages"/> entry on a random free spot, each of a different kind
        /// (kinds shuffled on every app start).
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
            Changed?.Invoke();
        }

        Plant Sow(PlantKind kind, int spot)
        {
            var plant = new Plant { id = m_NextId++, kind = kind, stage = SeedStage, spot = spot };
            m_Plants.Add(plant);
            return plant;
        }

        bool IsFree(int spot) => !m_Plants.Any(p => p.spot == spot);

        List<int> FreeSpots() => Enumerable.Range(0, SpotCount).Where(IsFree).ToList();
    }
}
