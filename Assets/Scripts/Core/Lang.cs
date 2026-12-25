using System.Collections.Generic;
using UnityEngine;

namespace Villages
{
    /// <summary>The language of the game. The code speaks English; Resources/de.txt holds the German for every line, separated by a tab.</summary>
    public static class Lang
    {
        public static readonly string[] Names = { "English", "Deutsch" };
        static Dictionary<string, string> table;
        /// <summary>Set by the options. False shows the English lines as they are.</summary>
        public static bool German { get; set; }

        /// <summary>The German lines by their English ones.</summary>
        public static Dictionary<string, string> Table
        {
            get
            {
                if (table != null) return table;
                table = new Dictionary<string, string>();
                foreach (string line in Resources.Load<TextAsset>("de").text.Split('\n'))
                {
                    int cut = line.IndexOf('\t');
                    if (cut > 0) table[line.Substring(0, cut)] = line.Substring(cut + 1).TrimEnd('\r');
                }
                return table;
            }
        }

        /// <summary>A number with the comma or point of the chosen language.</summary>
        public static string Number(float n, string form) => n.ToString(form, System.Globalization.CultureInfo.GetCultureInfo(German ? "de-DE" : "en-US"));
        /// <summary>A line in the chosen language.</summary>
        public static string T(string english) => German && Table.TryGetValue(english, out string german) ? german : english;
        /// <summary>A line with numbers and names filled in.</summary>
        public static string T(string english, params object[] values) => string.Format(T(english), values);
    }
}
