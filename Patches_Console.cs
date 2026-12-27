using System;
using HarmonyLib;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round CN1: "AssetBundle '' was already unloaded." does not reach the F1 console. Unity's loading thread writes it, up to dozens of
    /// times an hour, while an asset is loaded in the background from another mod's bundle that has no name of its own (EFTX's guns,
    /// some clothing packs); ScDress and ScWeaponWarm load those in the background so that the game doesn't stop for a survivor. The asset
    /// comes in all the same. Loading one at a time did not stop it, nor did giving the bundle a name.
    ///
    /// Only the console: the log file is Unity's, and every other listener (Log.LogCallbacksExtendedData, Application's own) still gets
    /// the line. Only this one: with a bundle's name in it the line may mean something, and is shown.
    /// </summary>
    public static class Patches_Console
    {
        private const string Noise = "AssetBundle '' was already unloaded.";

        /// <summary>Any thread; the game puts the time and "ERR" before the words.</summary>
        internal static bool IsNoise(string line) { return line != null && line.EndsWith(Noise, StringComparison.Ordinal); }

        [HarmonyPatch(typeof(GUIWindowConsole), nameof(GUIWindowConsole.LogCallback))]
        public static class Patch_LogCallback
        {
            [HarmonyPrefix]
            public static bool Prefix(string _msg) { return !IsNoise(_msg); }
        }
    }
}
