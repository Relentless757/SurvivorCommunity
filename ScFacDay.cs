using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA3a (FACILITIES_PLAN.md section 5): the facilities' once-a-day actions - the day each was last used, by its id
    /// (Community.FacDays): "gym" for Sparring day; a later round's "practice" (the Range's Target practice) and "infirmary" use
    /// the same map. Saved as facday=id:D,id:D and sent to clients (the tab's "held today"). Compared == Today like feastday=, so a
    /// day set back only allows the action once more. Any id is kept, so a later round's entry survives this build; an older
    /// build ignores the key and drops it at its next save (the action can be used again that day).
    /// </summary>
    public static class ScFacDay
    {
        public const string Key = "facday";

        /// <summary>Was the action used today (the community in scope; a client reads its copy)?</summary>
        public static bool UsedToday(string id)
        {
            return ScRegistry.Ready && UsedOn(ScRegistry.Community, id, ScCommunity.Today);
        }

        /// <summary>Pure: was it used on that day?</summary>
        public static bool UsedOn(Community c, string id, int day)
        {
            int d;
            return c != null && id != null && c.FacDays.TryGetValue(id, out d) && d == day;
        }

        /// <summary>Server: the action was used today.</summary>
        public static void Mark(Community c, string id, int day)
        {
            if (c == null || !Clean(id)) return;
            c.FacDays[id] = day;
        }

        /// <summary>ScRegistry.ParseCommunity: facday=id:D,... (a bad entry is skipped; any id is kept).</summary>
        public static void Parse(Community c, string val)
        {
            c.FacDays.Clear();
            foreach (string raw in (val ?? "").Split(','))
            {
                string[] f = raw.Trim().Split(':');
                int d;
                if (f.Length != 2 || !Clean(f[0]) || !int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d)) continue;
                c.FacDays[f[0]] = d;
            }
        }

        /// <summary>ScRegistry's writer (clients too): facday= with the ids in order; nothing when the map is empty.</summary>
        public static void Write(Community c, StringBuilder sb)
        {
            string s = Text(c);
            if (s.Length > 0) sb.AppendLine(Key + "=" + s);
        }

        /// <summary>The value written: id:D joined by ',' in id order.</summary>
        public static string Text(Community c)
        {
            if (c == null || c.FacDays.Count == 0) return "";
            var ids = new List<string>(c.FacDays.Keys);
            ids.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (string id in ids)
            {
                if (!Clean(id)) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(id).Append(':').Append(c.FacDays[id].ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static bool Clean(string id)
        {
            return !string.IsNullOrEmpty(id) && id.Trim() == id && id.IndexOfAny(new[] { ':', ',', ';', '=', '|', '\n', '\r' }) < 0;
        }
    }
}
