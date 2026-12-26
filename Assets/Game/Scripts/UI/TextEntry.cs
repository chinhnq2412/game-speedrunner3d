using System;

namespace SpeedRunner.UI
{
    /// <summary>One text of text.json. The field names are the names in the file.</summary>
    [Serializable]
    public sealed class TextEntry
    {
        /// <summary>Id, the English text and the Vietnamese text.</summary>
        public string id, en, vi;
    }

    /// <summary>The whole file text.json, schema speedrunner.text/1.</summary>
    [Serializable]
    public sealed class TextFile
    {
        /// <summary>Schema that this class reads.</summary>
        public const string Schema = "speedrunner.text/1";

        /// <summary>Schema of the file.</summary>
        public string schema;

        /// <summary>All texts.</summary>
        public TextEntry[] entries;
    }
}
