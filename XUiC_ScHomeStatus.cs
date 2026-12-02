using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Scripting;

namespace SurvivorCommunity
{
    /// <summary>
    /// The Home Status panel (Config/XUi_InGame/windows.xml windowScHomeStatus, in the HUD's toolbelt group): at the top, right
    /// of the compass (left of the quest tracker), while the player is inside the home zone - morale (dot + word), six resources (luxuries only show in the window; red below what the next rollover
    /// wants, ScStockpile.NeedForRollover), the member count and the base's noise (ScNoise). Hidden while a modal window is
    /// open, and with HomeStatusHud=false. Round MP1: on a client too, from the server's copy of the registry (ScMirror: the
    /// needs and the noise are the server's figures). Every binding is non-null from the constructor: bindings are evaluated
    /// while the XML is parsed, before Init.
    /// Round IN4: one more cell on the last row, the player's own Influence (SC's Influence icon and the number: scinfluence,
    /// scinfluencevisible - shown while Influence is on and a balance is known; ScInfluenceView.MyBalance). AshfallUI dresses this panel
    /// itself and places its own cells (its handover note names these two bindings and the iconInfluence / influence elements).
    /// Round HM1: movable in the Move HUD panels mode (XUiC_ScHudMove, ScHudPanel; its drag frame scMove, {scmovevisible}). While the
    /// mode is open it shows whatever the setting, the zone or the open window: the community's values when there is a home, else
    /// sample ones (a dash in every cell, no noise or Influence).
    /// </summary>
    [Preserve]
    public class XUiC_ScHomeStatus : XUiController
    {
        private const float RefreshSeconds = 0.5f;
        private const string White = "255,255,255,255";
        private const string Red = "235,72,60,255";

        /// <summary>What the next rollover wants changes slowly and costs a little to work out (outposts' yields).</summary>
        private const float NeedSeconds = 5f;

        private float nextRefresh, nextNeed;
        private int[] need = new int[ScNames.ResourceCount];
        private bool visible;
        private string mood = "", moodColor = White, members = "0", noise = "", noiseColor = White;
        private bool noiseVisible;
        private string influence = "";
        private bool influenceVisible;
        private readonly string[] stock = { "0", "0", "0", "0", "0", "0", "0" };
        private readonly string[] stockColor = { White, White, White, White, White, White, White };
        private ScHudPanel move;                 // round HM1: its part in the Move HUD panels mode (null until Init)
        private bool moveVisible;

        public override void Init()
        {
            base.Init();
            try { move = new ScHudPanel(this, ScUiLayout.HomeStatus, "Home Status panel"); }
            catch (Exception e) { ScLog.Once("home-status-init", e); }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            if (move != null) move.OnOpen();
        }

        /// <summary>sc ui reset: back to the default place (and forgotten).</summary>
        internal void ResetPosition()
        {
            if (move != null) move.Reset();
            else ScUiLayout.Clear(ScUiLayout.HomeStatus);
        }

        /// <summary>For sc ui: where the panel sits.</summary>
        internal string Where() { return move != null ? move.Where() : "-"; }

        /// <summary>The panel on the local player's HUD (in vanilla's "toolbelt" group), or null (a dedicated server).</summary>
        internal static XUiC_ScHomeStatus OnHud()
        {
            if (GameManager.IsDedicatedServer) return null;
            LocalPlayerUI ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            XUiController g = ui != null && ui.xui != null ? ui.xui.FindWindowGroupByName("toolbelt") : null;
            return g != null ? g.GetChildByType<XUiC_ScHomeStatus>() : null;
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            if (move != null && move.ModeChanged()) nextRefresh = 0f;     // round HM1: the mode opened or closed - now
            float now = Time.unscaledTime;
            if (now < nextRefresh) return;
            nextRefresh = now + RefreshSeconds;
            try
            {
                bool changed = false;
                if (move != null)
                {
                    move.Refresh();
                    changed = move.Moving != moveVisible;
                    moveVisible = move.Moving;
                }
                if (Recompute() || changed) RefreshBindings();
            }
            catch (Exception e)
            {
                ScLog.Once("home-status", e);
            }
        }

        /// <summary>Fresh values; true when anything shown changed.</summary>
        private bool Recompute()
        {
            bool moving = move != null && move.Moving;                    // round HM1: shown while the mode is open
            bool show = moving || Wanted();
            bool changed = show != visible;
            visible = show;
            if (!show) return changed;
            if (!ScRegistry.Ready || !ScRegistry.Community.HasHome) return Sample() | changed;

            Community c = ScRegistry.Community;
            changed |= Set(ref mood, Capital(ScMorale.MoodWord(c.Morale)));
            changed |= Set(ref moodColor, MoodColor(c.Morale));
            float now = Time.unscaledTime;
            if (changed || now >= nextNeed)
            {
                nextNeed = now + NeedSeconds;
                // a failure here only costs the red/white colouring, never the rest of the panel
                try { need = ScStockpile.NeedForRollover(); }
                catch (Exception e) { need = new int[ScNames.ResourceCount]; ScLog.Once("home-status-need", e); }
            }
            for (int i = 0; i < ScNames.ResourceCount; i++)
            {
                int have = c.Get((Resource)i);
                changed |= Set(ref stock[i], have.ToString(CultureInfo.InvariantCulture));
                changed |= Set(ref stockColor[i], have < need[i] ? Red : White);
            }
            changed |= Set(ref members, ScRegistry.Members.Count.ToString(CultureInfo.InvariantCulture));

            // round IN4: the player's own Influence (none known: the cell hides - Influence off, or a client before its first block)
            int inf = ScInfluenceView.MyBalance(xui != null && xui.playerUI != null ? xui.playerUI.entityPlayer : null);
            changed |= (inf >= 0) != influenceVisible;
            influenceVisible = inf >= 0;
            if (inf >= 0) changed |= Set(ref influence, ScInfluenceView.Num(inf));

            bool nv = ScConfig.BaseNoise;
            changed |= nv != noiseVisible;
            noiseVisible = nv;
            if (nv)
            {
                float n = ScNoise.Current();
                ScNoise.Level level = ScNoise.LevelOf(n);
                string word = ScNoise.Word(level);
                int att = Mathf.FloorToInt(c.Attention);
                string text = att > 0 ? string.Format(Localization.Get("scNoiseHudAttention"), word, att) : string.Format(Localization.Get("scNoiseHud"), word);
                changed |= Set(ref noise, text);
                changed |= Set(ref noiseColor, NoiseColor(level));
            }
            return changed;
        }

        /// <summary>Round HM1: the mode open with no community home - a dash in every cell, no noise or Influence; true when anything changed.</summary>
        private bool Sample()
        {
            bool changed = Set(ref mood, "-") | Set(ref moodColor, White) | Set(ref members, "-");
            for (int i = 0; i < ScNames.ResourceCount; i++) changed |= Set(ref stock[i], "-") | Set(ref stockColor[i], White);
            changed |= noiseVisible || influenceVisible;
            noiseVisible = false;
            influenceVisible = false;
            return changed;
        }

        private bool Wanted()
        {
            // round MP1: Ready - the real registry, or a client's copy of the server's (it was host-only)
            if (!ScConfig.HomeStatusHud || !ScRegistry.Ready || !ScRegistry.Community.HasHome) return false;
            EntityPlayerLocal player = (xui != null && xui.playerUI != null) ? xui.playerUI.entityPlayer : null;
            if (player == null || player.IsDead()) return false;
            if (xui.playerUI.windowManager != null && xui.playerUI.windowManager.IsModalWindowOpen()) return false;
            return ScZone.Contains(player.GetBlockPosition());
        }

        /// <summary>The mood words are lower case for use inside sentences; the panel shows one on its own.</summary>
        private static string Capital(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return char.ToUpper(s[0], CultureInfo.CurrentCulture) + s.Substring(1);
        }

        private static bool Set(ref string field, string value)
        {
            if (field == value) return false;
            field = value;
            return true;
        }

        /// <summary>The mood bands of ScMorale.MoodWord: green while content or happy (content was light before round 32b),
        /// amber while uneasy, red while miserable - ScMorale.MoodColor, shared with the snapshot and the HUD buff.</summary>
        private static string MoodColor(int morale)
        {
            return ScMorale.MoodColor(morale);
        }

        private static string NoiseColor(ScNoise.Level level)
        {
            switch (level)
            {
                case ScNoise.Level.VeryLoud: return Red;
                case ScNoise.Level.Loud: return "232,170,60,255";
                case ScNoise.Level.Noticeable: return "225,215,150,255";
                default: return White;
            }
        }

        public override bool GetBindingValueInternal(ref string _value, string _bindingName)
        {
            switch (_bindingName)
            {
                case "scvisible": _value = visible ? "true" : "false"; return true;
                case "scmood": _value = mood; return true;
                case "scmoodcolor": _value = moodColor; return true;
                case "scfood": _value = stock[(int)Resource.Food]; return true;
                case "scfoodcolor": _value = stockColor[(int)Resource.Food]; return true;
                case "scmeds": _value = stock[(int)Resource.Meds]; return true;
                case "scmedscolor": _value = stockColor[(int)Resource.Meds]; return true;
                case "scammo": _value = stock[(int)Resource.Ammo]; return true;
                case "scammocolor": _value = stockColor[(int)Resource.Ammo]; return true;
                case "scmats": _value = stock[(int)Resource.Materials]; return true;
                case "scmatscolor": _value = stockColor[(int)Resource.Materials]; return true;
                case "scfuel": _value = stock[(int)Resource.Fuel]; return true;
                case "scfuelcolor": _value = stockColor[(int)Resource.Fuel]; return true;
                case "scwater": _value = stock[(int)Resource.Water]; return true;
                case "scwatercolor": _value = stockColor[(int)Resource.Water]; return true;
                case "scmembers": _value = members; return true;
                case "scnoise": _value = noise; return true;
                case "scnoisecolor": _value = noiseColor; return true;
                case "scnoisevisible": _value = noiseVisible ? "true" : "false"; return true;
                case "scinfluence": _value = influence; return true;                                  // round IN4
                case "scinfluencevisible": _value = influenceVisible ? "true" : "false"; return true;
                case "scmovevisible": _value = moveVisible ? "true" : "false"; return true;           // round HM1: the drag frame
                default: return base.GetBindingValueInternal(ref _value, _bindingName);
            }
        }
    }
}
