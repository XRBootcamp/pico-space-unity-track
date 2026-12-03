using System;
using UnityEngine;

namespace XRGarden
{
    public enum PlantKind { Wildflower, Cornflower, Sunflower }

    /// <summary>
    /// The models of one plant kind in this scene. Stage 0, the freshly sown seed mound, is shared by all
    /// plants and set on <see cref="GardenManager.seedPrefab"/>.
    /// </summary>
    [Serializable]
    public class PlantDefinition
    {
        public PlantKind kind;

        [Tooltip("Models for stages 1–5; stage 5 is the seed head.")]
        public GameObject[] stages = new GameObject[GardenCycle.SeedHeadStage];

        [Tooltip("Uniform scale of the models in this scene (1 = as imported).")]
        public float scale = 1f;
    }
}
