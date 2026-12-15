using System;
using System.Collections.Generic;

namespace LobCorpItems
{
    /// <summary>
    /// A player's config file keeps every number it was first written with, so a changed default never reaches anyone who
    /// already has the mod. The file also records each setting's default at the time, right above its value: a value equal
    /// to that was never touched, so it's dropped before the settings are read and the new default takes its place. A value
    /// that differs is the player's own and stays.
    /// </summary>
    internal static class ConfigUpdate
    {
        const string DefaultMark = "# Default value: ", VersionMark = "## Settings file was created by plugin LobCorpItems v";

        // defaults changed before this existed: files saved since show the new default over the old number, so an old number
        // there is taken as untouched. Only for files last saved before this version, so it happens once
        static readonly System.Version Since = new System.Version(0, 15, 1);
        static readonly Dictionary<string, string> Past = new Dictionary<string, string>
        {
            { "Luminous Bracelet/PriceMin", "4000" }, { "Luminous Bracelet/PriceMax", "6000" },
            { "Heart of Aspiration and Crazed Researcher Notes/HeartPriceMin", "2500" }, { "Heart of Aspiration and Crazed Researcher Notes/HeartPriceMax", "4000" },
            { "Heart of Aspiration and Crazed Researcher Notes/NotesPriceMin", "2500" }, { "Heart of Aspiration and Crazed Researcher Notes/NotesPriceMax", "4000" },
            { "Giant Tree Sap/PriceMin", "2000" }, { "Giant Tree Sap/PriceMax", "3500" },
        };

        /// <summary>The file's lines without the values nobody changed.</summary>
        internal static List<string> WithoutUntouched(IEnumerable<string> lines)
        {
            var kept = new List<string>();
            string section = "", def = null;
            bool old = false;
            foreach (var line in lines)
            {
                var l = line.Trim();
                if (l.StartsWith(VersionMark)) old = System.Version.TryParse(l.Substring(VersionMark.Length), out var v) && v < Since;
                else if (l.StartsWith(DefaultMark.TrimEnd())) def = l.Substring(DefaultMark.TrimEnd().Length).Trim();
                else if (l.StartsWith("[") && l.EndsWith("]")) { section = l.Substring(1, l.Length - 2); def = null; }
                else if (l.Length > 0 && !l.StartsWith("#"))
                {
                    int eq = l.IndexOf('=');
                    if (eq > 0)
                    {
                        string key = l.Substring(0, eq).Trim(), value = l.Substring(eq + 1).Trim();
                        bool untouched = value == def || (old && Past.TryGetValue(section + "/" + key, out var past) && value == past);
                        def = null;
                        if (untouched) continue;
                    }
                }
                kept.Add(line);
            }
            return kept;
        }
    }
}
