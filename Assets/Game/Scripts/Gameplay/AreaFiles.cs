using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Reads the area and key files of Assets/Game/Data with JsonUtility, the reader of the player. JsonUtility reads a missing
    /// name as empty without an error, so the schema is checked here and a test compares the result with the strict test reader.
    /// </summary>
    public static class AreaFiles
    {
        /// <summary>Value of schema in every area file.</summary>
        public const string AreaSchema = "speedrunner.area/1";

        /// <summary>Value of schema in every key file.</summary>
        public const string KeySchema = "speedrunner.keys/1";

        /// <summary>Reads area files.</summary>
        /// <param name="files">The files, one for each area and one for the three plazas.</param>
        /// <returns>New objects each time.</returns>
        /// <exception cref="FormatException">A file is missing or has another schema.</exception>
        public static List<AreaData> ReadAreas(IReadOnlyList<TextAsset> files)
        {
            var areas = new List<AreaData>(files.Count);
            foreach (TextAsset file in files)
            {
                AreaData area = JsonUtility.FromJson<AreaData>(TextOf(file));
                Check(file, area.schema, AreaSchema);
                areas.Add(area);
            }

            return areas;
        }

        /// <summary>Reads key files.</summary>
        /// <param name="files">The files.</param>
        /// <returns>New objects each time.</returns>
        /// <exception cref="FormatException">A file is missing or has another schema.</exception>
        public static List<KeyData> ReadKeys(IReadOnlyList<TextAsset> files)
        {
            var keys = new List<KeyData>(files.Count);
            foreach (TextAsset file in files)
            {
                KeyData data = JsonUtility.FromJson<KeyData>(TextOf(file));
                Check(file, data.schema, KeySchema);
                keys.Add(data);
            }

            return keys;
        }

        private static string TextOf(TextAsset file)
        {
            if (file == null)
            {
                throw new FormatException("a data file of the road is missing in the scene");
            }

            return file.text;
        }

        private static void Check(TextAsset file, string found, string expected)
        {
            if (found != expected)
            {
                throw new FormatException(file.name + " has the schema " + found + " instead of " + expected);
            }
        }
    }
}
