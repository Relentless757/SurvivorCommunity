using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SurvivorCommunity
{
    /// <summary>
    /// Round MD1: makes SC's own block models - the Land Claim's command desk, the Packing Station's packing bench and (round MIL6b) the
    /// downed pilot's helicopter - light like the game's blocks. (Before it, the claim was baked from four of the game's own models and
    /// this file borrowed their materials.)
    ///
    /// The models ship in SC's bundles on Unity's Standard, the only shader a mod project has. The game draws its blocks with
    /// "Game/Entity Tint Mask" and lights them by pushing a number into it: UpdateLight reads the sun level of the chunk the block stands
    /// in and sets _MacroAO on its renderers, through the UpdateLightOnAllMaterials component every one of its block prefabs carries.
    /// Standard has no _MacroAO, so on it a block keeps one brightness while everything beside it darkens indoors. Both halves are needed:
    /// the shader, and the component that drives it.
    ///
    /// So when the prefab is loaded (once per block that uses it, before any stands in the world) its one material takes the shader AND
    /// every value of one of the game's own plain desks, then its own maps. Taking all the values matters: the shader's _Tint defaults to
    /// 1, which draws the model plain white, and the game's materials don't agree with each other on the rest. It is the bundle's own
    /// material that changes, no copy: Utils.CleanupMaterials destroys materials made while the game runs, and would take a copy with it.
    ///
    /// The bundle's Standard slots carry the maps in: _MainTex color, _BumpMap normal, _EmissionMap what glows, and _MetallicGlossMap the
    /// game's packed _RMOM (red roughness, green metal, blue ambient occlusion), which Standard would misread as metal.
    ///
    /// The helicopter's panes have a material of their own (its name ends in _Glass): see-through, on Standard, left as it is. It also
    /// gets its smoke here (ScPilotSmoke).
    /// </summary>
    public static class Patches_BlockModels
    {
        /// <summary>The prefabs in SC's bundles, by the name blocks.xml's Model gives them.</summary>
        private static readonly HashSet<string> Ours = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SC_LandClaim", "SC_PackingStation", Helicopter };

        /// <summary>Round MIL6b: the downed pilot's helicopter (the block scPilotWreck).</summary>
        private const string Helicopter = "SC_ScoutWreck";

        /// <summary>The game's block whose material's values they take: an office desk, painted wood without a tint.</summary>
        private const string Donor = "@:Entities/Furniture/deskOfficePrefab.prefab";

        [HarmonyPatch(typeof(BlockShapeModelEntity), "PoolLoadCallback")]
        public static class Patch_PoolLoadCallback
        {
            [HarmonyPostfix]
            public static void Postfix(BlockShapeModelEntity __instance, Transform __result)
            {
                try
                {
                    if (__result == null || __instance == null || __instance.modelName == null || !Ours.Contains(__instance.modelName)) return;
                    if (GameManager.IsDedicatedServer) return;      // nothing is drawn there
                    Apply(__result, __instance.modelName);
#if SC_V34
                    if (string.Equals(__instance.modelName, Helicopter, StringComparison.OrdinalIgnoreCase)) ScPilotSmoke.AddTo(__result);
#endif
                }
                catch (Exception e)
                {
                    ScLog.Once("block model shader", e);
                }
            }
        }

        private static void Apply(Transform prefab, string name)
        {
            GameObject desk = DataLoader.LoadAsset<GameObject>(Donor);
            Renderer dr = desk != null ? desk.GetComponentInChildren<Renderer>(true) : null;
            Material donor = dr != null ? dr.sharedMaterial : null;
            if (donor == null) ScLog.Warn("block model " + name + ": the game's " + Donor + " has no material to go by - it stays on Unity's own shader and does not darken indoors.");
            var done = new HashSet<Material>();
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true))      // the inactive ones too: the Land Claim's second damage state
            {
                Material m = r != null ? r.sharedMaterial : null;
                if (m == null || !done.Add(m) || m.name.IndexOf("_Glass", StringComparison.Ordinal) >= 0) continue;
                if (donor != null && m.shader == donor.shader) continue;                // another block with this model came first
                Texture color = m.GetTexture("_MainTex"), normal = m.GetTexture("_BumpMap"), rmom = m.GetTexture("_MetallicGlossMap"), glow = m.GetTexture("_EmissionMap");
                if (donor == null)
                {
                    m.SetTexture("_MetallicGlossMap", null);                            // the game's packing, not Standard's
                    m.DisableKeyword("_METALLICGLOSSMAP");
                    m.SetFloat("_Metallic", 0f);
                    m.SetFloat("_Glossiness", 0.2f);
                    continue;
                }
                m.shader = donor.shader;
                m.CopyPropertiesFromMaterial(donor);
                m.SetTexture("_MainTex", color);
                m.SetTexture("_Normal", normal);
                m.SetTexture("_RMOM", rmom);
                m.SetTexture("_Emissive", glow);
                if (glow != null) m.SetColor("_EmissionColor", Color.white);            // black on the desk: it has nothing that glows
                m.mainTextureScale = Vector2.one;
                m.mainTextureOffset = Vector2.zero;
            }
            if (prefab.GetComponent<UpdateLightOnAllMaterials>() == null) prefab.gameObject.AddComponent<UpdateLightOnAllMaterials>();
            if (donor != null) ScLog.Out("block model " + name + ": on the game's block shader (" + donor.shader.name + "), lights with the world.");
        }
    }
}
