using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round FA2a (FACILITIES_PLAN.md section 5): the once-a-day facility actions' days, facday=id:D,id:D (the Infirmary's Treat
    /// everyone now; the gym's and the range's later). Each id holds the world day it was last used, compared == Today as feastday=
    /// is, so a world day set back only allows the action once more that day (no OnWorldDayBack). The community's key: it goes to
    /// clients too (a client's button is lit from it); an older build ignores it and drops it at its next save (one action again
    /// that day). Unknown ids are kept.
    /// </summary>
    public static class ScFacDays
    {
        public const string Key = "facday";

        /// <summary>Was this action used today (the community in scope)? Any machine (a client reads its copy).</summary>
        public static bool UsedToday(string id)
        {
            if (!ScRegistry.Ready || string.IsNullOrEmpty(id)) return false;
            int d;
            return ScRegistry.Community.FacDays.TryGetValue(id, out d) && d == ScCommunity.Today;
        }

        /// <summary>Server: the action was used today.</summary>
        public static void MarkToday(string id)
        {
            if (!ScRegistry.Loaded || string.IsNullOrEmpty(id)) return;
            ScRegistry.Community.FacDays[id] = ScCommunity.Today;
        }

        /// <summary>ScRegistry.ParseCommunity: facday=id:D,... (an entry it cannot read is skipped).</summary>
        public static void Parse(Community c, string val)
        {
            c.FacDays.Clear();
            foreach (string part in (val ?? "").Split(','))
            {
                string[] f = part.Trim().Split(':');
                int d;
                if (f.Length != 2 || f[0].Trim().Length == 0) continue;
                if (!int.TryParse(f[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d)) continue;
                c.FacDays[f[0].Trim()] = d;
            }
        }

        /// <summary>ScRegistry's writer: facday= while any day is kept (clients get it too).</summary>
        public static void Write(Community c, StringBuilder sb)
        {
            if (c.FacDays.Count == 0) return;
            var keys = new List<string>(c.FacDays.Keys);
            keys.Sort(StringComparer.Ordinal);
            var o = new StringBuilder();
            foreach (string k in keys)
            {
                if (o.Length > 0) o.Append(',');
                o.Append(k).Append(':').Append(c.FacDays[k].ToString(CultureInfo.InvariantCulture));
            }
            sb.AppendLine(Key + "=" + o);
        }
    }
}
