using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round LG1 (2026-12-02): the Facilities tab's Recreation row (ScFacilityTab.All, right after the Lounge). Its three activities
    /// (ScRecreation) are its three buttons - Game night, Pool tournament, Card night - and its four facts are the morale part and
    /// each activity's state, so the window keeps its layout (four facts, three buttons). Built from saved state and the server's
    /// derived figures (a client: its copy, recboost=, recday= and faclv=), like the Lounge's row. What each one needs, what the
    /// Lounge has of it, the entertainer and the cap are in the About text; a button that is not ready says why.
    /// Round FT2 (2026-12-04): a running activity shows its real minutes left (a client gets them in the derived recleft=
    /// every 2 s, as drinks= reaches it), and the About text says the real minutes of each activity.
    /// </summary>
    public static partial class ScFacilityTab
    {
        private static void AddRecreation(List<FacilityEntry> into, EntityPlayer viewer)
        {
            ScMorale.Parts parts = ScMorale.Compute();
            int morale = parts.Recreation;
            int[] f = ScRecreation.Facts();
            bool any = false;
            foreach (string id in ScRecreation.Activities) if (ScRecreation.WhyNot(id) == null) { any = true; break; }
            var e = new FacilityEntry
            {
                Key = Recreation,
                Name = L("scUiFacRecreation"),
                Icon = "ui_game_symbol_trophy",
                Status = morale > 0 ? Fmt("scUiFacRecRow", Signed(morale)) : L(any ? "scUiFacRecReady" : "scUiFacRecIdle"),
                StatusColor = morale > 0 ? Good : any ? Body : Off,
                Sub = L("scUiFacRecSub"),
            };
            e.Fact("scUiFacMorale", Signed(morale), morale > 0 ? Good : Body);
            e.Fact("scRecGame", RecStatus(ScRecreation.Game), RecStatusColor(ScRecreation.Game));
            e.Fact("scRecPool", RecStatus(ScRecreation.Pool), RecStatusColor(ScRecreation.Pool));
            e.Fact("scRecCards", RecStatus(ScRecreation.Cards), RecStatusColor(ScRecreation.Cards));

            Member host;
            float mult = ScLifeSkills.LoungeMoraleMult(out host);
            var about = new StringBuilder();
            about.Append(Fmt(ScConfig.RecreationMoraleCap > 0 ? "scUiFacRecAbout" : "scUiFacRecAboutNoCap", ScConfig.RecreationMoraleCap));
            if (host != null) about.Append(' ').Append(Fmt("scUiFacLoungeHost", host.Name, mult.ToString("0.#", CultureInfo.InvariantCulture)));
            else about.Append(' ').Append(Fmt("scUiFacLoungeNoHost", Mathf01(ScConfig.EntertainmentLoungePerStar)));
            about.Append('\n').Append(Fmt("scUiFacRecGameAbout", ScConfig.GameNightMorale, RecMinutes(ScConfig.GameNightMinutes), ScConfig.GameNightTvDistance,
                                          ScRecreation.Fact(f, ScRecreation.XConsoles), ScRecreation.Fact(f, ScRecreation.XConsolesReady)));
            about.Append('\n').Append(Fmt("scUiFacRecPoolAbout", ScConfig.PoolMorale, RecMinutes(ScConfig.PoolMinutes), ScRecreation.PoolNeed,
                                          ScRecreation.Fact(f, ScRecreation.XTables)));
            if (ScConfig.PoolWinnerMood > 0) about.Append(' ').Append(Fmt("scUiFacRecPoolWinner", ScConfig.PoolWinnerMood, RecMinutes(ScConfig.PoolMinutes)));
            int boxes = ScRecreation.Fact(f, ScRecreation.XCardBoxes, -1);
            about.Append('\n').Append(Fmt("scUiFacRecCardsAbout", ScConfig.CardNightMorale, RecMinutes(ScConfig.CardNightMinutes), ScConfig.CardNightFromHour,
                                          ScConfig.CardNightToHour, ScConfig.CardNightLoungeLevel, boxes < 0 ? L("scUiFacRecBoxesUnknown") : N(boxes)));
            if (ScConfig.RecreationMinResidents > 0) about.Append('\n').Append(Fmt("scUiFacRecResidents", ScConfig.RecreationMinResidents));
            e.About = about.ToString();

            AddRecAction(e, ScRecreation.Game, "scUiRecGameDo");
            AddRecAction(e, ScRecreation.Pool, "scUiRecPoolDo");
            AddRecAction(e, ScRecreation.Cards, "scUiRecCardsDo");
            into.Add(e);
        }

        private static void AddRecAction(FacilityEntry e, string id, string labelKey)
        {
            e.Actions.Add(new FacilityAction
            {
                Label = L(labelKey),
                Id = labelKey,
                Ready = ScRecreation.WhyNot(id) == null,
                WhyNot = () => ScRecreation.WhyNot(id),
                Run = (EntityPlayer p, out string msg) => ScRecreation.Start(id, p, out msg),
            });
        }

        /// <summary>
        /// An activity's fact: on with N real minutes left (round FT2), held today, ready, or not ready (the button says why).
        /// </summary>
        private static string RecStatus(string id)
        {
            RecBoost b;
            if (ScRecreation.Running(id, out b)) return Fmt("scUiRecOnUntil", Signed(b.Amount), ScRecreation.MinutesLeft(b));
            if (ScRecreation.DoneToday(id)) return L("scUiRecDoneToday");
            return L(ScRecreation.WhyNot(id) == null ? "scUiRecReadyNow" : "scUiRecNotReady");
        }

        private static string RecStatusColor(string id)
        {
            RecBoost b;
            if (ScRecreation.Running(id, out b)) return Good;
            if (ScRecreation.DoneToday(id)) return Dim;
            return ScRecreation.WhyNot(id) == null ? Body : Off;
        }

        /// <summary>Round FT2: an activity's real minutes, as its About text shows them (LG1 showed game hours).</summary>
        private static string RecMinutes(float m) { return ScActivities.FormatMinutes(m); }
    }
}
