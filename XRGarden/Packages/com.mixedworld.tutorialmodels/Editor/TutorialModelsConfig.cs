using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MixedWorld.TutorialModels.Editor
{
    /// <summary>
    /// Contents of Assets/Tutorial/tutorial-models.json. Committed with the tutorial, so every
    /// participant imports exactly the same models. The generated meshes/materials are not
    /// committed (Polyfork licence: no redistribution of the files, original or modified).
    /// </summary>
    public sealed class TutorialModelsConfig
    {
        public const string DefaultPath = "Assets/Tutorial/tutorial-models.json";

        /// <summary>Generated meshes and materials (git-ignored).</summary>
        public string outputFolder = "Assets/TutorialModels";

        /// <summary>Prefabs that reference the generated assets (committed, created on the first import).</summary>
        public string prefabFolder = "Assets/Tutorial/Models";

        public List<TutorialModel> models = new List<TutorialModel>();

        public static TutorialModelsConfig Load(string path = DefaultPath)
        {
            if (!File.Exists(path)) return null;
            return JsonConvert.DeserializeObject<TutorialModelsConfig>(File.ReadAllText(path));
        }
    }

    public sealed class TutorialModel
    {
        /// <summary>Name of the prefab and generated assets. Asset GUIDs derive from it, so never rename.</summary>
        public string key;

        /// <summary>Polyfork asset id, e.g. "sunflower-80ce15" (free assets only).</summary>
        public string id;

        /// <summary>Schema revision the tutorial was authored against (0 = no check).</summary>
        public long rev;

        /// <summary>
        /// Knob values, e.g. {"stage": "bud", "growth": 0.4}. Geometry knobs are baked by the local
        /// module baker; "colorway" and colour-slot knobs (e.g. "petal": "#E68F26") only set material colours.
        /// </summary>
        public JObject knobs = new JObject();

        /// <summary>Uniform scale baked into the mesh (Polyfork models are in real-world meters).</summary>
        public float scale = 1f;

        /// <summary>Colour slots whose triangles are removed, e.g. ["foliage", "cup", "sleeve"].</summary>
        public List<string> remove = new List<string>();

        /// <summary>Material/submesh order. Must match the committed prefab; empty = schema order.</summary>
        public List<string> slots = new List<string>();

        /// <summary>Free text for authors, not used by the importer.</summary>
        public string note;
    }
}
