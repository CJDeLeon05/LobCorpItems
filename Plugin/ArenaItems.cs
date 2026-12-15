using System.Collections.Generic;
using HarmonyLib;

namespace LobCorpItems
{
    /// <summary>
    /// The arena after a team wipe deals weapons from lists built into its own prefab, which shop items added by mods
    /// aren't on. This puts ours on them before the host draws; the game does the rest (the draw, the spawning, and the
    /// weapons that drop in the middle later on).
    /// In the Name of Love and Hate stays out: its bolts heal players.
    /// </summary>
    [HarmonyPatch(typeof(Arena), "ArenaInitMultiplayer")]
    internal static class ArenaItems
    {
        static readonly string[] Melee = { Mimicry.PrefabName, SwordTears.PrefabName, ParadiseLost.PrefabName, GoldRush.PrefabName, Gaze.PrefabName, Diffraction.PrefabName, Smile.PrefabName };
        static readonly string[] Guns = { MagicBullet.PrefabName };

        [HarmonyPrefix]
        static void AddOurs(Arena __instance)
        {
            try
            {
                int n = Add(__instance.itemsMelee, Melee) + Add(__instance.itemsGuns, Guns);
                Plugin.Log.LogInfo($"Arena: {n} of our weapons are in the draw.");
            }
            catch (System.Exception e) { Plugin.Log.LogError("Arena: " + e); }
        }

        static int Add(List<Item> list, string[] names)
        {
            int n = 0;
            if (list == null || !StatsManager.instance) return n;
            foreach (var name in names)
            {
                // off in the config (or failed to build): not in the arena either
                if (!StatsManager.instance.itemDictionary.TryGetValue(name, out var item) || !item || item.disabled || item.maxAmountInShop <= 0 || list.Contains(item)) continue;
                list.Add(item);
                n++;
            }
            return n;
        }
    }
}
