using System;
using System.Collections.Generic;
using System.Text;
using SpeedRunner.Contracts;

namespace SpeedRunner.UI
{
    /// <summary>All texts in two languages. Reading a text allocates nothing.</summary>
    public sealed class TextTable : ITextTable
    {
        /// <summary>Codes of the languages in the order of the language switch.</summary>
        public static readonly string[] Languages = { "en", "vi" };

        private readonly Dictionary<string, TextEntry> _entries = new Dictionary<string, TextEntry>(StringComparer.Ordinal);
        private bool _vietnamese;

        /// <summary>Creates the table.</summary>
        /// <param name="entries">The texts; of two entries with the same id the first one counts.</param>
        public TextTable(IReadOnlyList<TextEntry> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            foreach (TextEntry entry in entries)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.id) && !_entries.ContainsKey(entry.id))
                {
                    _entries.Add(entry.id, entry);
                }
            }
        }

        /// <inheritdoc/>
        public event Action Changed;

        /// <summary>"en" or "vi". Another code means English.</summary>
        public string Language
        {
            get => Languages[_vietnamese ? 1 : 0];
            set
            {
                bool vietnamese = value == Languages[1];
                if (vietnamese == _vietnamese)
                {
                    return;
                }

                _vietnamese = vietnamese;
                Changed?.Invoke();
            }
        }

        /// <summary>Number of texts.</summary>
        public int Count => _entries.Count;

        /// <inheritdoc/>
        public string Get(string id)
        {
            if (id == null || !_entries.TryGetValue(id, out TextEntry entry))
            {
                return id;
            }

            string text = _vietnamese ? entry.vi : entry.en;
            return string.IsNullOrEmpty(text) ? id : text;
        }

        /// <inheritdoc/>
        public string Format(string id, params object[] values)
        {
            string pattern = Get(id);
            if (string.IsNullOrEmpty(pattern) || values == null || values.Length == 0)
            {
                return pattern;
            }

            var text = new StringBuilder(pattern.Length + 16);
            for (int i = 0; i < pattern.Length; i++)
            {
                // A place is one digit in braces. Anything else is plain text, so a broken pattern never throws in the game.
                if (pattern[i] == '{' && i + 2 < pattern.Length && pattern[i + 2] == '}')
                {
                    int index = pattern[i + 1] - '0';
                    if (index >= 0 && index < values.Length)
                    {
                        text.Append(Write(values[index]));
                        i += 2;
                        continue;
                    }
                }

                text.Append(pattern[i]);
            }

            return text.ToString();
        }

        private string Write(object value)
        {
            switch (value)
            {
                case null:
                    return string.Empty;
                case int number:
                    return NumberText.Whole(number, _vietnamese);
                case long number:
                    return NumberText.Whole(number, _vietnamese);
                case float number:
                    return NumberText.Decimal(number, 2, _vietnamese);
                case double number:
                    return NumberText.Decimal(number, 2, _vietnamese);
                default:
                    return value.ToString();
            }
        }
    }
}
