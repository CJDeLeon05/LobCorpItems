using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// T-09-94, You Must Be Happy: a booth with a screen on top that says YES or NO. Loot. Step inside and it starts:
    /// the word flips, faster and faster. Press [E] (or step out) to stop it. The longer you stayed, the more it gives
    /// you on YES, or takes from you on NO, of health, stamina, strength and speed, until the level ends. Lob Corp's
    /// rules: a new answer replaces the last; too much happiness and you don't come back from the next level; the sixth
    /// time in a level, it bursts you.
    /// The one inside times it on their own screen (so what they see is what they get); the host counts the uses;
    /// every game then changes the live values the shop's upgrades change.
    /// </summary>
    internal class YouMustBeHappy : MonoBehaviour
    {
        internal const string LootName = "Valuable You Must Be Happy";
        internal const string DisplayName = "You Must Be Happy";
        const string Mesh = "happy", Yes = "happy_yes", No = "happy_no";
        const string StartSound = "happy_start", ChangeSound = "happy_change", YesSound = "happy_yes", NoSound = "happy_no", BurstSound = "happy_burst";

        // the booth's floor, inside the rods (its own space), and the screen's glass on its box (tools/blender_happy.py)
        const float Inside = 0.4f, FloorTop = 0.13f, RoofBottom = 1.84f;
        static readonly Vector3 ScreenAt = new Vector3(0f, 2.181f, -0.516f);
        const float ScreenW = 0.496f, ScreenH = 0.30f;
        const float MaxSeconds = 30f;           // Lob Corp counts no more than this

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Mass(go, 5f);
            var model = new GameObject("Happy Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Mesh + "_albedo"), 0.45f);

            var quad = new Mesh { name = "Happy Screen" };
            float w = ScreenW / 2f, h = ScreenH / 2f;
            quad.vertices = new[] { new Vector3(-w, -h), new Vector3(w, -h), new Vector3(w, h), new Vector3(-w, h) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };   // read from the front (-z)
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            quad.RecalculateNormals(); quad.RecalculateBounds();
            var screen = new GameObject("Screen") { layer = go.layer };
            screen.transform.SetParent(model.transform, false);
            screen.transform.localPosition = ScreenAt;
            screen.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = screen.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = Fx.Mat(Yes);
            r.enabled = false;
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(model.transform, false);
            l.transform.localPosition = ScreenAt + new Vector3(0f, 0f, -0.35f);
            l.type = LightType.Point; l.color = new Color(1f, 0.15f, 0.12f); l.range = 2.5f; l.intensity = 1.5f; l.shadows = LightShadows.None;
            l.enabled = false;

            // only its floor, roof and box are solid: the space between the rods is for standing in
            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.06f, 0f), new Vector3(1.1f, 0.12f, 1.1f)));          // the floor
            Loot.AddBox(box, new Bounds(new Vector3(0f, 1.92f, 0f), new Vector3(1.1f, 0.15f, 1.1f)));          // the roof
            Loot.AddBox(box, new Bounds(new Vector3(0f, 2.2f, -0.36f), new Vector3(0.66f, 0.41f, 0.3f)));      // the screen's box
            Loot.SetValue(go, ValuableVolume.Type.VeryTall, Plugin.HappyValueMin.Value, Plugin.HappyValueMax.Value, DisplayName);
            go.AddComponent<YouMustBeHappy>();
            Loot.Register(go, Plugin.HappySpawns.Value);
        }

        PhysGrabObject grab;
        PhotonView view;
        MeshRenderer screen;
        Light glow;

        // the run, on every game: who's inside, since when (this game's clock), and the word it started on
        PlayerAvatar occupant;
        float runStart = -1f;
        bool startYes, shownYes;
        int flipsShown;
        // my own game: how long I've stood inside, and whether I've asked it to start
        float standing;
        bool asked;
        float lastStop = -9f;

        // the host: who has used it this level how often, by Steam id
        static readonly Dictionary<string, int> uses = new Dictionary<string, int>();
        static LevelGenerator usesIn;
        bool busy;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            screen = transform.Find("Happy Model/Screen")?.GetComponent<MeshRenderer>();
            glow = GetComponentInChildren<Light>(true);
            Buffs.Ensure();
        }

        bool Running => runStart >= 0f;
        float Elapsed => Running ? Mathf.Min(Time.time - runStart, MaxSeconds) : 0f;

        /// <summary>Lob Corp's flips: the first after a second, each one 0.04 s sooner than the last, never under 0.04 s.
        /// Returns how many have happened after t seconds.</summary>
        static int Flips(float t)
        {
            int n = 0; float at = 0f, gap = 1f;
            while (true)
            {
                at += gap;
                if (at > t) return n;
                n++; gap = Mathf.Max(0.04f, gap - 0.04f);
            }
        }

        static string hint;
        static string Hint => hint ??= DisplayName + " - " + "Stop <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        bool MeInside(PlayerAvatar me)
        {
            if (!me || me.deadSet || me.isDisabled) return false;
            if (transform.up.y < 0.85f) return false;                         // knocked over: no one stands in it
            var local = transform.InverseTransformPoint(me.transform.position);
            return new Vector2(local.x, local.z).magnitude < Inside && local.y > -0.2f && local.y < RoofBottom - 1f;
        }

        void Update()
        {
            Tell.Tick();
            var me = PlayerAvatar.instance;
            bool level = SemiFunc.RunIsLevel();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, DisplayName);

            if (Running)
            {
                // everyone: the word flips
                int n = Flips(Elapsed);
                if (n != flipsShown)
                {
                    flipsShown = n;
                    shownYes = startYes ^ (n % 2 == 1);
                    Show(shownYes);
                    Assets.Play(Assets.LoadSound(ChangeSound), transform, 0.5f * Plugin.HappyVolume.Value, 10f);
                }
                if (!occupant || occupant.deadSet) { if (SemiFunc.IsMasterClientOrSingleplayer()) busy = false; StopShowing(); return; }
                // the one inside: stop it with [E], or by stepping out
                if (occupant == me && level)
                {
                    if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
                    if (SemiFunc.InputDown(InputKey.Interact) || !MeInside(me)) Stop(me);
                }
                return;
            }

            // nobody's in it: I step in, stand a moment, and it starts
            if (!level || !me) return;
            if (MeInside(me) && Time.time - lastStop > 3f) standing += Time.deltaTime; else { standing = 0f; asked = false; }
            if (standing > 1f && !asked)
            {
                asked = true;
                int who = me.photonView ? me.photonView.ViewID : -1;
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StepInRPC), RpcTarget.MasterClient, who);
                else StepInRPC(who);
            }
        }

        void Stop(PlayerAvatar me)
        {
            float t = Elapsed;
            bool yes = shownYes;
            lastStop = Time.time;
            int who = me.photonView ? me.photonView.ViewID : -1;
            StopShowing();
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StopRPC), RpcTarget.MasterClient, who, t, yes);
            else StopRPC(who, t, yes);
        }

        void Show(bool yes)
        {
            if (screen) { screen.sharedMaterial = Fx.Mat(yes ? Yes : No); screen.enabled = true; }
            if (glow) glow.enabled = true;
        }

        void StopShowing()
        {
            runStart = -1f; occupant = null;
            if (screen) screen.enabled = false;
            if (glow) glow.enabled = false;
        }

        // ------------------------------------------------------------------ the host

        static void NewLevel()
        {
            if (usesIn == LevelGenerator.Instance) return;
            uses.Clear(); usesIn = LevelGenerator.Instance;
        }

        [PunRPC]
        public void StepInRPC(int who)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel() || busy) return;
            var p = WhoIs(who);
            if (!p || p.deadSet) return;
            string id = SemiFunc.PlayerGetSteamID(p) ?? who.ToString();
            NewLevel();
            int n = uses.TryGetValue(id, out var u) ? u + 1 : 1;
            uses[id] = n;
            if (n >= 6)
            {
                // Lob Corp: the sixth time in a day, it bursts you
                Plugin.Log.LogInfo($"{DisplayName}: {p.name}'s sixth use this level; it bursts them.");
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(BurstRPC), RpcTarget.All, who);
                else BurstRPC(who);
                return;
            }
            busy = true;
            bool yes = Random.value < 0.5f;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(RunRPC), RpcTarget.All, who, yes);
            else RunRPC(who, yes);
        }

        [PunRPC]
        public void StopRPC(int who, float t, bool yes)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return;
            busy = false;
            var p = WhoIs(who);
            if (!p || p.deadSet) return;
            t = Mathf.Clamp(t, 0f, MaxSeconds);
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(ResultRPC), RpcTarget.All, who, t, yes);
            else ResultRPC(who, t, yes);
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        public void RunRPC(int who, bool yes)
        {
            occupant = WhoIs(who);
            runStart = Time.time; startYes = yes; shownYes = yes; flipsShown = 0;
            Show(yes);
            Assets.Play(Assets.LoadSound(StartSound), transform, Plugin.HappyVolume.Value, 12f);
        }

        [PunRPC]
        public void ResultRPC(int who, float t, bool yes)
        {
            StopShowing();
            var p = WhoIs(who);
            Show(yes);
            StartCoroutine(Dim(2.5f));
            Assets.Play(Assets.LoadSound(yes ? YesSound : NoSound), transform, Plugin.HappyVolume.Value, 15f);
            if (!p) return;
            // Lob Corp: (t² / 6) stat points each, ten to an upgrade here
            // rounded up: any stop counts for something (1 upgrade under ~7.7 s, 2 at 10 s, 7 at 20 s, 15 at 30 s)
            int n = t <= 0.05f ? 0 : Mathf.CeilToInt(t * t / 60f * Plugin.HappyScale.Value);
            Plugin.Log.LogInfo($"{DisplayName}: {p.name} stopped it on {(yes ? "YES" : "NO")} after {t:0.0} s: {(yes ? "+" : "-")}{n} each.");
            Buffs.Set(p, yes ? n : -n, t);
        }

        IEnumerator Dim(float after)
        {
            yield return new WaitForSeconds(after);
            if (!Running) { if (screen) screen.enabled = false; if (glow) glow.enabled = false; }
        }

        [PunRPC]
        public void BurstRPC(int who)
        {
            var p = WhoIs(who);
            if (!p) return;
            var at = p.transform.position + Vector3.up * 0.9f;
            Blood(at);
            if (p.isLocal && !p.deadSet)
            {
                Tell.Local("You must be happy.", 4f);
                p.PlayerDeath(-1);
            }
        }

        /// <summary>Red: a flash, a spray, the sound of it.</summary>
        static void Blood(Vector3 at)
        {
            var go = new GameObject("You Must Be Happy Burst");
            go.transform.position = at;
            Assets.Play(Assets.LoadSound(BurstSound), go.transform, Plugin.HappyVolume.Value, 30f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.3f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f); main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.05f, 0.05f, 1f), new Color(0.45f, 0.02f, 0.03f, 1f));
            main.gravityModifier = 1.2f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 80) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.Mat("bald_glow");
            ps.Play();
            Object.Destroy(go, 4f);
        }

        static PlayerAvatar WhoIs(int viewId)
        {
            if (viewId < 0) return null;
            var v = PhotonView.Find(viewId);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        // ------------------------------------------------------------------ the buffs, kept until the level ends

        class Buffs : MonoBehaviour
        {
            static Buffs instance;
            class Given { public PlayerAvatar p; public int n; public int health, stamina, strength, speed; }
            static readonly Dictionary<PlayerAvatar, Given> given = new Dictionary<PlayerAvatar, Given>();
            static Object level;
            static bool doomed;             // my own game: too happy; the next level takes me
            static float doomAt = -1f;

            internal static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("LobCorpItems Happy"); Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                instance = go.AddComponent<Buffs>();
            }

            static int Has(Dictionary<string, int> d, string id) => d != null && id != null && d.TryGetValue(id, out var v) ? v : 0;

            /// <summary>Every game: a new answer replaces the old one. n upgrades' worth of each (less if it would take
            /// more than the player has of one).</summary>
            internal static void Set(PlayerAvatar p, int n, float seconds)
            {
                NewLevel();
                given.TryGetValue(p, out var old);
                old ??= new Given { p = p };
                var s = StatsManager.instance;
                string id = SemiFunc.PlayerGetSteamID(p);
                int Clamp(Dictionary<string, int> d) => n >= 0 ? n : -Mathf.Min(-n, Has(d, id));
                var now = new Given
                {
                    p = p, n = n,
                    health = s ? Clamp(s.playerUpgradeHealth) : 0,
                    stamina = s ? Clamp(s.playerUpgradeStamina) : 0,
                    strength = s ? Clamp(s.playerUpgradeStrength) : 0,
                    speed = s ? Clamp(s.playerUpgradeSpeed) : 0,
                };
                Apply(p, now.health - old.health, now.stamina - old.stamina, now.strength - old.strength, now.speed - old.speed);
                given[p] = now;

                if (!p.isLocal) return;
                int sum = now.health + now.stamina + now.strength + now.speed;
                string what = $"({seconds:0.0} s) " + (n == 0 ? "It made no difference."
                            : n > 0 ? $"You are happy. Health, stamina, strength and speed +{n} until the level ends."
                            : now.health == 0 && now.stamina == 0 && now.strength == 0 && now.speed == 0 ? "You are not happy, but you had no upgrades for it to take."
                            : $"You are not happy. Health {now.health}, stamina {now.stamina}, strength {now.strength}, speed {now.speed} until the level ends.");
                if (sum >= Plugin.HappyDoomAt.Value && Plugin.HappyDoomAt.Value > 0) { doomed = true; what += "\nToo happy."; }
                else doomed = false;
                Tell.Local(what, 6f);
            }

            static void Apply(PlayerAvatar p, int health, int stamina, int strength, int speed)
            {
                if (strength != 0 && p.physGrabber) p.physGrabber.grabStrength += 0.2f * strength;
                var hp = p.playerHealth;
                if (health != 0 && hp)
                {
                    hp.maxHealth += 20 * health;
                    if (p.isLocal)
                    {
                        if (health > 0) hp.Heal(20 * health, false);
                        else if (hp.health > hp.maxHealth) hp.Hurt(hp.health - hp.maxHealth, false);
                    }
                }
                if (!p.isLocal) return;
                var pc = PlayerController.instance;
                if (!pc) return;
                if (stamina != 0)
                {
                    pc.EnergyStart += 10f * stamina;
                    pc.EnergyCurrent = Mathf.Clamp(pc.EnergyCurrent + (stamina > 0 ? 10f * stamina : 0f), 0f, pc.EnergyStart);
                }
                if (speed != 0)
                {
                    pc.SprintSpeed += speed; pc.SprintSpeedUpgrades += speed; pc.playerOriginalSprintSpeed += speed;
                }
            }

            /// <summary>A new level: the game has set everything back from the save, so nothing is given any more.</summary>
            static void NewLevel()
            {
                var lg = LevelGenerator.Instance;
                if (lg == level) return;
                level = lg;
                given.Clear();
            }

            void Update()
            {
                var lg = LevelGenerator.Instance;
                if (lg != level && lg && lg.Generated)
                {
                    NewLevel();
                    // the doomed: a few seconds into the next real level, they're gone
                    if (doomed && SemiFunc.RunIsLevel()) { doomed = false; doomAt = Time.time + 5f; }
                }
                if (doomAt > 0f && Time.time >= doomAt)
                {
                    doomAt = -1f;
                    var me = PlayerAvatar.instance;
                    if (me && !me.deadSet && !me.isDisabled && SemiFunc.RunIsLevel())
                    {
                        Tell.Local("You were too happy.", 5f);
                        Plugin.Log.LogInfo($"{DisplayName}: too happy last level; it takes them now.");
                        me.PlayerDeath(-1);
                    }
                }
            }
        }
    }
}
