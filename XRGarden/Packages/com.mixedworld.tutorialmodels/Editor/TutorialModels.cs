using System;

namespace MixedWorld.TutorialModels.Editor
{
    /// <summary>
    /// Small entry point for other editor tools (e.g. the Tutorial Portal, which finds this class by name so it
    /// does not depend on this package).
    /// </summary>
    public static class TutorialModels
    {
        /// <summary>Raised when an import has finished.</summary>
        public static event Action Changed
        {
            add => TutorialModelImporter.Finished += value;
            remove => TutorialModelImporter.Finished -= value;
        }

        public static bool IsRunning => TutorialModelImporter.IsRunning;

        /// <summary>Number of models listed in the config.</summary>
        public static int Total
        {
            get
            {
                var config = TutorialModelsConfig.Load();
                return config == null ? 0 : config.models.Count;
            }
        }

        /// <summary>Number of listed models that are already imported.</summary>
        public static int Imported
        {
            get
            {
                var config = TutorialModelsConfig.Load();
                if (config == null) return 0;
                int count = 0;
                foreach (var model in config.models)
                    if (TutorialModelImporter.IsImported(config, model)) count++;
                return count;
            }
        }

        public static void ImportAll() => TutorialModelsWindow.ImportAll();

        public static void OpenWindow() => TutorialModelsWindow.Open();
    }
}
