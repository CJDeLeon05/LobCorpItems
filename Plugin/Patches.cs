using HarmonyLib;
using UnityEngine;

namespace LobCorpItems
{
    [HarmonyPatch]
    internal static class Patches
    {
        /// <summary>While one of our messages is up, nothing else may replace it: a held item's name tag asks for the
        /// same text box every frame.</summary>
        [HarmonyPatch(typeof(ItemInfoUI), nameof(ItemInfoUI.ItemInfoText))]
        [HarmonyPrefix]
        static bool HoldToldText(string message)
        {
            var now = Tell.ShowingNow;
            return now == null || message == now;
        }

        /// <summary>Any item: a slot key pressed while holding something. If it doesn't go in, the log says why.</summary>
        [HarmonyPatch(typeof(InventorySpot), "HandleInput")]
        [HarmonyPrefix]
        static void WhyNoEquip(InventorySpot __instance)
        {
            try
            {
                var g = PhysGrabber.instance;
                var held = g && g.grabbed ? g.grabbedPhysGrabObject : null;
                var eq = held ? held.GetComponent<ItemEquippable>() : null;
                float wait = Time.time - __instance.lastEquipTime;
                Plugin.Log.LogInfo($"Inventory slot {__instance.inventorySpotIndex + 1}: holding {(held ? held.name : "nothing")}, "
                    + $"slot {__instance.currentState}, input locked {PlayerController.instance.InputDisableTimer:0.00} s, "
                    + $"since last {wait:0.00} s (cooldown {__instance.equipCooldown}), "
                    + (held ? (eq ? $"item {eq.currentState}" : "item has no ItemEquippable") : ""));
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Inventory log: " + e.Message); }
        }

        /// <summary>A level is ready: Don't Touch Me may turn up.</summary>
        [HarmonyPatch(typeof(LevelGenerator), "GenerateDoneApply")]
        [HarmonyPostfix]
        static void LevelReady()
        {
            try { DontTouchMe.LevelReady(); }
            catch (System.Exception e) { Plugin.Log.LogError("Don't Touch Me: " + e); }
        }
    }

    /// <summary>A short message on this player's screen, in the game's item text box, kept up for a few seconds.</summary>
    internal static class Tell
    {
        static string showing; static float until;
        internal static string ShowingNow => showing != null && Time.time < until ? showing : null;

        internal static void Local(string text, float seconds = 3f)
        {
            if (!ItemInfoUI.instance) return;
            showing = text; until = Time.time + seconds;
            ItemInfoUI.instance.ItemInfoText(null, text);
        }

        /// <summary>Every frame: the text box fades unless it's asked again.</summary>
        internal static void Tick()
        {
            var now = ShowingNow;
            if (now != null && ItemInfoUI.instance) ItemInfoUI.instance.ItemInfoText(null, now);
        }
    }
}
