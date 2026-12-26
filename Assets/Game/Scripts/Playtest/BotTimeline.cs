using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// What the automatic player saw: a row every half second, the events in order with the place and the cause, and the checks of the
    /// script. It is written as JSON beside the pictures (UNITY_PLAN.md section 9.3).
    /// </summary>
    [Serializable]
    public sealed class BotTimeline
    {
        /// <summary>Name and version of the format.</summary>
        public string schema = "speedrunner.playtest/1";

        /// <summary>Steps in a second, and seconds of play.</summary>
        public float stepsPerSecond, seconds;

        /// <summary>True when the script came to its end and every check held.</summary>
        public bool passed;

        /// <summary>Why the script stopped early; empty when it did not.</summary>
        public string fault = string.Empty;

        /// <summary>Knock-outs, falls and Medals won.</summary>
        public int knockOuts, falls, medalsWon;

        /// <summary>Checks of the script.</summary>
        public List<BotCheck> checks = new List<BotCheck>();

        /// <summary>Events in order.</summary>
        public List<BotEvent> events = new List<BotEvent>();

        /// <summary>Places twice a second.</summary>
        public List<BotRow> rows = new List<BotRow>();

        /// <summary>Notes a check.</summary>
        /// <param name="name">What was checked.</param>
        /// <param name="holds">Whether it held.</param>
        /// <param name="found">What was found.</param>
        public void Check(string name, bool holds, string found)
        {
            checks.Add(new BotCheck { name = name, holds = holds, found = found });
        }

        /// <summary>Writes the file.</summary>
        /// <param name="path">Where to; the folder is made when it is missing.</param>
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(this, true));
        }
    }

    /// <summary>One check of the script.</summary>
    [Serializable]
    public sealed class BotCheck
    {
        /// <summary>What was checked, and what was found.</summary>
        public string name, found;

        /// <summary>Whether it held.</summary>
        public bool holds;
    }

    /// <summary>One event.</summary>
    [Serializable]
    public sealed class BotEvent
    {
        /// <summary>Seconds of play, place, speed in m/s, and distance from the middle of the boot when it landed (-1 otherwise).</summary>
        public float t, m, u, speed, fromBoot = -1f;

        /// <summary>Name of the event, area, and what knocked Tavi out.</summary>
        public string name, area, cause;

        /// <summary>Level and Medals after it.</summary>
        public int level, medals;
    }

    /// <summary>Where everybody was.</summary>
    [Serializable]
    public sealed class BotRow
    {
        /// <summary>Seconds of play, place and speed of Tavi.</summary>
        public float t, m, u, speed;

        /// <summary>Area and mode of Tavi.</summary>
        public string area, mode;

        /// <summary>Speed level.</summary>
        public int level;

        /// <summary>The co-players that are in the world.</summary>
        public List<BotMate> crew = new List<BotMate>();
    }

    /// <summary>One co-player.</summary>
    [Serializable]
    public sealed class BotMate
    {
        /// <summary>Number in the roster.</summary>
        public int id;

        /// <summary>Area and mode.</summary>
        public string area, mode;

        /// <summary>Place and speed.</summary>
        public float m, u, speed;
    }
}
