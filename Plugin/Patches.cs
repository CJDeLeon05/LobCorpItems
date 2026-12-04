using System.Collections.Generic;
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

        /// <summary>A level is ready: Don't Touch Me may turn up.</summary>
        [HarmonyPatch(typeof(LevelGenerator), "GenerateDoneApply")]
        [HarmonyPostfix]
        static void LevelReady()
        {
            try { DontTouchMe.LevelReady(); }
            catch (System.Exception e) { Plugin.Log.LogError("Don't Touch Me: " + e); }
            try { LuminousBracelet.LevelReady(); }
            catch (System.Exception e) { Plugin.Log.LogError(e); }
            try { Shelter.LevelReady(); }
            catch (System.Exception e) { Plugin.Log.LogError("Shelter: " + e); }
        }

        /// <summary>In the shelter, nothing can hurt you.</summary>
        [HarmonyPatch(typeof(PlayerHealth), nameof(PlayerHealth.Hurt))]
        [HarmonyPrefix]
        static bool ShelteredHurt(PlayerHealth __instance)
            => !(Shelter.LocalInside && __instance.playerAvatar == PlayerAvatar.instance);

        [HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.PlayerDeath))]
        [HarmonyPrefix]
        static bool ShelteredDeath(PlayerAvatar __instance)
            => !(Shelter.LocalInside && __instance == PlayerAvatar.instance);

        /// <summary>Monsters come back (and breach) at points near a player; someone in the shelter is a long way off
        /// from every one of them, so count them as standing at its door. Otherwise, with everyone inside, nothing can
        /// come back at all and every monster is stuck leaving and returning.</summary>
        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.LevelPointsGetPlayerDistance))]
        [HarmonyPrefix]
        static bool ShelteredDistance(float _minDistance, float _maxDistance, bool _startRoomOnly, ref List<LevelPoint> __result)
        {
            if (!Shelter.AnyoneInside || !LevelGenerator.Instance || !GameDirector.instance) return true;
            var list = new List<LevelPoint>();
            foreach (var lp in LevelGenerator.Instance.LevelPathPoints)
            {
                if (!lp || (_startRoomOnly && !lp.inStartRoom) || (lp.Room && lp.Room.Truck)) continue;
                float nearest = 999f; bool within = false;
                var at = lp.transform.position;
                foreach (var pl in GameDirector.instance.PlayerList)
                {
                    if (!pl || pl.isDisabled) continue;
                    float d = Vector3.Distance(at, Shelter.Where(pl));
                    if (d < nearest) nearest = d;
                    if (d < _maxDistance) within = true;
                }
                if (nearest > _minDistance && within) list.Add(lp);
            }
            __result = list;
            return false;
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
