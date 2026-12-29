using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using SpeedRunner.Contracts;

namespace SpeedRunner.Tests.Shared
{
    /// <summary>
    /// Reads the data files of the game without the engine, for every wire class: public fields whose names are the names in the
    /// file. It is stricter than JsonUtility: an unknown name, a wrong type, null or an array in an array is an error.
    /// </summary>
    public static class AreaReader
    {
        // Files of the road that ends at plaza 3, the hall among them.
        private const int FirstCount = 5;

        private static readonly string[] AreaIds =
        {
            "hall", "zone1", "plaza", "zone2", "zone3", "zone4", "zone5", "zone6", "zone7", "zone8", "zone9", "crown"
        };

        /// <summary>Gets the ids of the area files in the order of the road.</summary>
        public static IReadOnlyList<string> Ids => AreaIds;

        /// <summary>Reads one area file.</summary>
        /// <param name="id">"hall", "plaza", "zone1" to "zone9" or "crown".</param>
        /// <returns>The data.</returns>
        public static AreaData Area(string id)
        {
            return ReadFile<AreaData>("Areas/" + id + ".json");
        }

        /// <summary>Reads all twelve area files.</summary>
        /// <returns>New objects each time, so a test may change them.</returns>
        public static List<AreaData> AllAreas()
        {
            return Read(AreaIds.Length);
        }

        /// <summary>Reads hall, zone1, plaza, zone2 and zone3: the road that ends at plaza 3, whose Go gate is shut, however far the game goes.</summary>
        /// <returns>New objects each time, so a test may change them.</returns>
        public static List<AreaData> FirstAreas()
        {
            List<AreaData> areas = Read(FirstCount);
            areas.Find(area => area.id == "plaza").go.shutFrom = 3;
            return areas;
        }

        /// <summary>Reads the keys of one area.</summary>
        /// <param name="id">Id of the area file.</param>
        /// <returns>The keys.</returns>
        public static KeyData Keys(string id)
        {
            return ReadFile<KeyData>("Keys/keys-" + id + ".json");
        }

        /// <summary>Reads a file below Assets/Game/Data into a wire class.</summary>
        /// <typeparam name="T">The wire class.</typeparam>
        /// <param name="path">Path below the folder Data.</param>
        /// <returns>The object.</returns>
        public static T ReadFile<T>(string path)
            where T : new()
        {
            string full = Path.Combine(DataFolder(), path);
            try
            {
                return Parse<T>(File.ReadAllText(full));
            }
            catch (FormatException broken)
            {
                throw new FormatException(full + ": " + broken.Message, broken);
            }
        }

        /// <summary>Reads a text into a wire class.</summary>
        /// <typeparam name="T">The wire class.</typeparam>
        /// <param name="json">The text.</param>
        /// <returns>The object.</returns>
        public static T Parse<T>(string json)
            where T : new()
        {
            var reader = new Reader(json);
            object value = reader.Value(typeof(T), false);
            reader.End();
            return (T)value;
        }

        /// <summary>Finds the folder Assets/Game/Data, in the Editor as well as in the small runner of DevTools.</summary>
        /// <param name="source">Filled by the compiler with the place of the caller.</param>
        /// <returns>Full path.</returns>
        public static string DataFolder([CallerFilePath] string source = "")
        {
            foreach (string start in new[] { Path.GetDirectoryName(source), Directory.GetCurrentDirectory() })
            {
                string folder = start;
                while (!string.IsNullOrEmpty(folder))
                {
                    foreach (string below in new[] { "Data", "Assets/Game/Data", "projects/SpeedRunner3D/Assets/Game/Data" })
                    {
                        string data = Path.Combine(folder, below);
                        if (File.Exists(Path.Combine(data, "Areas/hall.json")))
                        {
                            return Path.GetFullPath(data);
                        }
                    }

                    folder = Path.GetDirectoryName(folder);
                }
            }

            throw new DirectoryNotFoundException("Assets/Game/Data was not found from " + source + " or from the working folder");
        }

        private static List<AreaData> Read(int count)
        {
            var areas = new List<AreaData>();
            for (int i = 0; i < count; i++)
            {
                areas.Add(Area(AreaIds[i]));
            }

            return areas;
        }

        /// <summary>A small reader of JSON that fills public fields.</summary>
        private sealed class Reader
        {
            private readonly string _text;
            private int _at;

            public Reader(string text)
            {
                _text = text;
            }

            public void End()
            {
                Skip();
                if (_at != _text.Length)
                {
                    throw Broken("text behind the end");
                }
            }

            public object Value(Type type, bool insideArray)
            {
                Skip();
                if (type == typeof(string))
                {
                    return Text();
                }

                if (type == typeof(bool))
                {
                    return Word() == "true";
                }

                if (type.IsPrimitive)
                {
                    return Number(type);
                }

                if (type.IsArray)
                {
                    if (insideArray)
                    {
                        throw Broken("an array inside an array, which JsonUtility cannot read");
                    }

                    return Array(type.GetElementType());
                }

                return Object(type);
            }

            private object Object(Type type)
            {
                object target = Activator.CreateInstance(type);
                var seen = new HashSet<string>();
                Expect('{');
                while (!Next('}'))
                {
                    if (seen.Count > 0)
                    {
                        Expect(',');
                    }

                    Skip();
                    string name = Text();
                    FieldInfo field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
                    if (field == null || !seen.Add(name))
                    {
                        throw Broken("the name '" + name + "' is unknown or given twice in " + type.Name);
                    }

                    Expect(':');
                    field.SetValue(target, Value(field.FieldType, false));
                }

                return target;
            }

            private Array Array(Type element)
            {
                var items = new List<object>();
                Expect('[');
                while (!Next(']'))
                {
                    if (items.Count > 0)
                    {
                        Expect(',');
                    }

                    items.Add(Value(element, true));
                }

                Array array = System.Array.CreateInstance(element, items.Count);
                for (int i = 0; i < items.Count; i++)
                {
                    array.SetValue(items[i], i);
                }

                return array;
            }

            private object Number(Type type)
            {
                int from = _at;
                while (_at < _text.Length && "+-.0123456789eE".IndexOf(_text[_at]) >= 0)
                {
                    _at++;
                }

                string digits = _text.Substring(from, _at - from);
                try
                {
                    return Convert.ChangeType(digits, type, CultureInfo.InvariantCulture);
                }
                catch (Exception wrong) when (wrong is FormatException || wrong is OverflowException)
                {
                    throw Broken("'" + digits + "' is no " + type.Name);
                }
            }

            private string Word()
            {
                foreach (string word in new[] { "true", "false" })
                {
                    if (string.CompareOrdinal(_text, _at, word, 0, word.Length) == 0)
                    {
                        _at += word.Length;
                        return word;
                    }
                }

                throw Broken("neither true nor false");
            }

            private string Text()
            {
                Expect('"');
                var text = new StringBuilder();
                while (_at < _text.Length && _text[_at] != '"')
                {
                    char letter = _text[_at++];
                    if (letter == '\\' && _at < _text.Length)
                    {
                        letter = _text[_at++];
                        if (letter == 'u')
                        {
                            letter = (char)int.Parse(_text.Substring(_at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                            _at += 4;
                        }
                        else
                        {
                            letter = letter == 'n' ? '\n' : letter == 't' ? '\t' : letter;
                        }
                    }

                    text.Append(letter);
                }

                Expect('"');
                return text.ToString();
            }

            private bool Next(char mark)
            {
                Skip();
                if (_at >= _text.Length || _text[_at] != mark)
                {
                    return false;
                }

                _at++;
                return true;
            }

            private void Expect(char mark)
            {
                Skip();
                if (_at >= _text.Length || _text[_at] != mark)
                {
                    throw Broken("'" + mark + "' is missing");
                }

                _at++;
            }

            private void Skip()
            {
                while (_at < _text.Length && char.IsWhiteSpace(_text[_at]))
                {
                    _at++;
                }
            }

            private FormatException Broken(string what)
            {
                int line = 1;
                for (int i = 0; i < _at && i < _text.Length; i++)
                {
                    line += _text[i] == '\n' ? 1 : 0;
                }

                return new FormatException("line " + line.ToString(CultureInfo.InvariantCulture) + ": " + what);
            }
        }
    }
}
