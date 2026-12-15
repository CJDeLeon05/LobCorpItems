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

        /// <summary>Smile's meals live in the game's save dictionaries: registered as the game makes its own.</summary>
        [HarmonyPatch(typeof(StatsManager), "Start")]
        [HarmonyPostfix]
        static void SaveDictionaries() => Smile.EnsureSaved();

        /// <summary>The money counter stays up for a moment after a Magic Bullet shot, though the game hides it in levels.</summary>
        [HarmonyPatch(typeof(SemiUI), nameof(SemiUI.Hide))]
        [HarmonyPrefix]
        static bool KeepMoneyShown(SemiUI __instance) => !(__instance is CurrencyUI) || Time.time >= MoneyShown.Until;

        /// <summary>A level is ready: Don't Touch Me and the bird eggs may turn up.</summary>
        [HarmonyPatch(typeof(LevelGenerator), "GenerateDoneApply")]
        [HarmonyPostfix]
        static void LevelReady()
        {
            try { DontTouchMe.LevelReady(); }
            catch (System.Exception e) { Plugin.Log.LogError("Don't Touch Me: " + e); }
            try { BirdEgg.LevelReady(); }
            catch (System.Exception e) { Plugin.Log.LogError("Bird eggs: " + e); }
        }

        /// <summary>A valuable broke (on every game: the host sends this to all). One of the bird eggs?</summary>
        [HarmonyPatch(typeof(PhysGrabObjectImpactDetector), nameof(PhysGrabObjectImpactDetector.DestroyObjectRPC))]
        [HarmonyPostfix]
        static void Broke(PhysGrabObjectImpactDetector __instance)
        {
            try { var egg = __instance ? __instance.GetComponent<BirdEgg>() : null; if (egg) BirdEgg.Broke(egg); }
            catch (System.Exception e) { Plugin.Log.LogError("Bird eggs: " + e); }
        }

        /// <summary>No hands (Don't Touch Me took them): no "you can grab this" or "you can climb this" crosshair.</summary>
        [HarmonyPatch(typeof(Aim), nameof(Aim.SetState))]
        [HarmonyPrefix]
        static void NoGrabHintWithoutHands(ref Aim.State _state)
        {
            if ((_state == Aim.State.Grabbable || _state == Aim.State.Climbable || _state == Aim.State.Grab || _state == Aim.State.PushPull || _state == Aim.State.Rotate)
                && Limbs.LocalHandless)
                _state = Aim.State.Default;
        }

        /// <summary>Mimicry struck a monster or a player (every game).</summary>
        [HarmonyPatch(typeof(ItemMelee), nameof(ItemMelee.EnemyOrPVPSwingHitRPC))]
        [HarmonyPostfix]
        static void MimicryHit(ItemMelee __instance)
        {
            try { if (__instance && __instance.GetComponent<Mimicry>()) Mimicry.PlainHit(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("Mimicry: " + e); }
            try { if (__instance && __instance.GetComponent<GoldRush>()) GoldRush.PlainHit(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("Gold Rush: " + e); }
            try { if (__instance && __instance.GetComponent<SwordTears>()) SwordTears.PlainHit(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("Sword Sharpened with Tears: " + e); }
            try { if (__instance && __instance.GetComponent<Diffraction>()) Diffraction.PlainHit(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("Diffraction: " + e); }
            try { if (__instance && __instance.GetComponent<Smile>()) Smile.PlainHit(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("Smile: " + e); }
        }

        /// <summary>Magic Bullet and In the Name of Love and Hate fire their own way, in place of the gun's own shot (host):
        /// Magic Bullet spends money, not charge, and every seventh bullet finds an ally; the wand fires a bolt.</summary>
        [HarmonyPatch(typeof(ItemGun), nameof(ItemGun.Shoot))]
        [HarmonyPrefix]
        static bool MagicBulletShoot(ItemGun __instance, ref bool __result)
        {
            var lh = __instance ? __instance.GetComponent<LoveHate>() : null;
            if (lh)
            {
                try { __result = lh.HostShoot(); }
                catch (System.Exception e) { Plugin.Log.LogError("Love and Hate: " + e); __result = false; }
                return false;
            }
            var mb = __instance ? __instance.GetComponent<MagicBullet>() : null;
            if (!mb) return true;
            try { __result = mb.HostShoot(); }
            catch (System.Exception e) { Plugin.Log.LogError("Magic Bullet: " + e); __result = false; }
            return false;
        }

        /// <summary>No hands: no taking things out of the inventory and no holding up the map.</summary>
        static bool HandsKey(InputKey key)
        {
            if (key != InputKey.Map && key != InputKey.Inventory1 && key != InputKey.Inventory2 && key != InputKey.Inventory3) return false;
            if (!Limbs.LocalHandless) return false;
            // a map toggled open before the arms came off goes down too
            if (key == InputKey.Map && MapToolController.instance) Traverse.Create(MapToolController.instance).Field("mapToggled").SetValue(false);
            return true;
        }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.InputDown))]
        [HarmonyPrefix]
        static bool NoHandsDown(InputKey key, ref bool __result) { if (!HandsKey(key)) return true; __result = false; return false; }

        [HarmonyPatch(typeof(SemiFunc), nameof(SemiFunc.InputHold))]
        [HarmonyPrefix]
        static bool NoHandsHold(InputKey key, ref bool __result) { if (!HandsKey(key)) return true; __result = false; return false; }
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
