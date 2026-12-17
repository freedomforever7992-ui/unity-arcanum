using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Arcanum.Runtime
{
    /// <summary>
    /// Resolves original Arcanum data files by file name. Configured roots point directly
    /// to the directory containing arcanum1.dat ... arcanum4.dat.
    /// Android imports are stored under Application.persistentDataPath/GameData/Arcanum.
    /// </summary>
    public static class GameDataLocator
    {
        private const string ConfigResourceName = "GameDataConfig";

        private static GameDataConfig _config;
        private static bool _configLoaded;

        private static GameDataConfig Config
        {
            get
            {
                if (!_configLoaded)
                {
                    _config = Resources.Load<GameDataConfig>(ConfigResourceName);
                    _configLoaded = true;
                }

                return _config;
            }
        }

        /// <summary>Candidate directories searched in order; first hit wins.</summary>
        private static IEnumerable<string> CandidateRoots()
        {
            GameDataConfig config = Config;

            // Configured roots point directly to the directory containing the archives.
            if (config != null && config.Roots != null)
            {
                foreach (string root in config.Roots)
                {
                    if (!string.IsNullOrWhiteSpace(root))
                        yield return root;
                }
            }

            // Android: private, persistent storage populated by the SAF folder importer.
            if (Application.platform == RuntimePlatform.Android)
            {
                yield return Path.Combine(Application.persistentDataPath, "GameData", "Arcanum");
            }

            // Project-local drop folder for desktop/editor development.
            if (config == null || config.AlsoSearchCommonLocations)
            {
                yield return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "GameData"));
            }
        }

        /// <summary>Returns the full path to a file if found, otherwise null.</summary>
        public static string Find(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            foreach (string root in CandidateRoots())
            {
                if (string.IsNullOrEmpty(root))
                    continue;

                string candidate = Path.Combine(root, fileName);
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }
    }
}
