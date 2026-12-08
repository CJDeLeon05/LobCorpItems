using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// T-09-94, You Must Be Happy: a booth with a screen on top that says YES or NO. Loot. Step inside and it starts:
    /// the word flips, faster and faster. Press [E] (or step out) to stop it. The longer you stayed, the more it gives
    /// you one real upgrade on YES (health, stamina, strength or speed, the shop's own), or takes one on NO. Each use
    /// costs it a fifth of its value. Too happy: use it too often in one level (TooHappyAt, 3) and the next level
    /// takes you; the sixth time in a level, it bursts you (Lob Corp).
    /// The one inside times it on their own screen (so what they see is what they get); the host counts the uses and
    /// picks the upgrade; every game then applies it the way the shop's upgrades do.
    /// </summary>
    internal class YouMustBeHappy : MonoBehaviour
    {
        internal const string LootName = "Valuable You Must Be Happy";
        internal const string DisplayName = "You Must Be Happy";
        const string Mesh = "happy", Yes = "happy_yes", No = "happy_no";
        const string StartSound = "happy_start", ChangeSound = "happy_change", YesSound = "happy_yes", NoSound = "happy_no", BurstSound = "happy_burst";

        // the booth's floor, inside the rods (its own space), and the window in the frame on its dome, leaning back
        // with the dome (tools/blender_happy.py prints these)
        const float Inside = 0.4f, FloorTop = 0.16f, RoofBottom = 1.84f;
        const float SolidFloor = 0.05f;          // how much of the floor's height is solid
        static readonly Vector3 ScreenAt = new Vector3(-0.008f, 2.042f, -0.596f);
        const float ScreenW = 0.327f, ScreenH = 0.173f, ScreenTilt = 18f;
        const float MaxSeconds = 30f;           // Lob Corp counts no more than this

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Mass(go, 4f);
            var model = new GameObject("Happy Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Mesh + "_albedo"), 0.45f);

            var quad = new Mesh { name = "Happy Screen" };
            float w = ScreenW / 2f, h = ScreenH / 2f;
            // a face each way: from the front (-z) it reads as it should, and from inside the booth (the back) too
            quad.vertices = new[] { new Vector3(-w, -h), new Vector3(w, -h), new Vector3(w, h), new Vector3(-w, h),
                                    new Vector3(-w, -h), new Vector3(w, -h), new Vector3(w, h), new Vector3(-w, h) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1),
                              new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back,
                                   Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7 };
            quad.RecalculateBounds();
            var screen = new GameObject("Screen") { layer = go.layer };
            screen.transform.SetParent(model.transform, false);
            screen.transform.localRotation = Quaternion.Euler(ScreenTilt, 0f, 0f);
            screen.transform.localPosition = ScreenAt + screen.transform.localRotation * new Vector3(0f, 0f, -0.006f);   // just off the dome
            screen.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = screen.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            screenBase = baseMat;
            r.sharedMaterial = ScreenMat(Yes);
            r.enabled = false;
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(model.transform, false);
            l.transform.localPosition = ScreenAt + new Vector3(0f, 0f, -0.35f);
            l.type = LightType.Point; l.color = new Color(1f, 0.15f, 0.12f); l.range = 2.5f; l.intensity = 1.5f; l.shadows = LightShadows.None;
            l.enabled = false;

            // only the box it stands on and its dome are solid: the space between the rods is for standing in
            // its floor is solid only to a low lip: players can't step up (REPO has no step-up), so a box as tall
            // as the drawn floor had to be jumped onto
            Loot.FitBox(box, new Bounds(new Vector3(0f, SolidFloor / 2f, 0f), new Vector3(1.25f, SolidFloor, 1.1f)));  // the box
            Loot.AddBox(box, new Bounds(new Vector3(0f, 2.07f, 0f), new Vector3(1.2f, 0.46f, 1.2f)));              // the dome
            Loot.SetValue(go, ValuableVolume.Type.VeryTall, Plugin.HappyValueMin.Value, Plugin.HappyValueMax.Value, DisplayName);
            go.AddComponent<Settle>();                 // a spot it really fits (big loot ends up in walls)
            go.AddComponent<YouMustBeHappy>();
            Loot.Register(go, Plugin.HappySpawns.Value);
        }

        // the screen: solid and glowing, like a lit sign. (The game's glow material for sparks fades out wherever
        // something stands right behind it, as the dome does, so from outside the booth the word wasn't there.)
        static Material screenBase;
        static readonly Dictionary<string, Material> screenMats = new Dictionary<string, Material>();
        static Material ScreenMat(string tex)
        {
            if (screenMats.TryGetValue(tex, out var m) && m) return m;
            var t = Assets.LoadTexture(tex);
            m = Assets.MakeMaterial(screenBase, "You Must Be Happy " + tex, t, 0f);
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" })
                if (m.HasProperty(c)) m.SetColor(c, Color.black);         // all of its colour from the glow
            if (m.HasProperty("_EmissionTexture")) m.SetTexture("_EmissionTexture", t);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", t);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.white * 1.4f);
            if (m.HasProperty("_FresnelAmount")) m.SetFloat("_FresnelAmount", 0f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return screenMats[tex] = m;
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
            if (screen) { screen.sharedMaterial = ScreenMat(yes ? Yes : No); screen.enabled = true; }
            if (glow) { glow.color = yes ? new Color(0.2f, 0.45f, 1f) : new Color(1f, 0.15f, 0.12f); glow.enabled = true; }   // blue on YES, red on NO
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
            // which upgrade: any of the four on YES; on NO, one they actually have (none: nothing to take)
            string id = SemiFunc.PlayerGetSteamID(p);
            var s = StatsManager.instance;
            var pick = new List<int>();
            for (int i = 0; i < 4; i++)
                if (yes || (s && id != null && Owned(s, i, id) > 0)) pick.Add(i);
            int stat = t <= 0.05f || pick.Count == 0 ? -1 : pick[Random.Range(0, pick.Count)];
            // each use costs it a fifth of its value
            var valuable = GetComponent<ValuableObject>();
            if (valuable)
            {
                float v = valuable.dollarValueCurrent * 0.8f;
                valuable.dollarValueOriginal = v; valuable.dollarValueCurrent = v;
                if (SemiFunc.IsMultiplayer()) valuable.photonView.RPC("DollarValueSetRPC", RpcTarget.Others, v);
            }
            // too happy: used too often this level, the next one takes them
            bool doom = Plugin.HappyDoomUses.Value > 0 && id != null && uses.TryGetValue(id, out var used) && used >= Plugin.HappyDoomUses.Value;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(ResultRPC), RpcTarget.All, who, t, yes, stat, doom);
            else ResultRPC(who, t, yes, stat, doom);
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
        public void ResultRPC(int who, float t, bool yes, int stat, bool doom)
        {
            StopShowing();
            var p = WhoIs(who);
            Show(yes);
            StartCoroutine(Dim(2.5f));
            Assets.Play(Assets.LoadSound(yes ? YesSound : NoSound), transform, Plugin.HappyVolume.Value, 15f);
            if (!p) return;
            Plugin.Log.LogInfo($"{DisplayName}: {p.name} stopped it on {(yes ? "YES" : "NO")} after {t:0.0} s: {(stat < 0 ? "nothing" : (yes ? "+1 " : "-1 ") + StatName[stat])}.");
            // a real upgrade, as the shop's: every game applies it (the save keeps it)
            string id = SemiFunc.PlayerGetSteamID(p);
            var pm = PunManager.instance;
            if (stat >= 0 && pm && id != null)
            {
                int d = yes ? 1 : -1;
                switch (stat)
                {
                    case 0: pm.UpgradePlayerHealth(id, d); break;
                    case 1: pm.UpgradePlayerEnergy(id, d); break;
                    case 2: pm.UpgradePlayerGrabStrength(id, d); break;
                    case 3: pm.UpgradePlayerSprintSpeed(id, d); break;
                }
            }
            if (p.isLocal)
                Tell.Local(stat < 0 ? (yes ? "It made no difference." : "You are not happy, but you had no upgrades for it to take.")
                         : yes ? $"You are happy. {StatName[stat]} +1." : $"You are not happy. {StatName[stat]} -1.", 5f);
            if (p.isLocal && doom) { Doom.Mark(); Tell.Local("Too happy.", 5f); Plugin.Log.LogInfo($"{DisplayName}: too happy; the next level takes them."); }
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

        /// <summary>My own game: too happy, and a few seconds into the next level, gone.</summary>
        class Doom : MonoBehaviour
        {
            static Doom instance;
            static Object markedIn;
            static float at = -1f;

            internal static void Mark()
            {
                if (!instance)
                {
                    var go = new GameObject("LobCorpItems Too Happy"); Object.DontDestroyOnLoad(go);
                    go.hideFlags = HideFlags.HideAndDontSave;
                    instance = go.AddComponent<Doom>();
                }
                markedIn = LevelGenerator.Instance;
            }

            void Update()
            {
                var lg = LevelGenerator.Instance;
                if (markedIn != null && lg && lg != markedIn && lg.Generated && SemiFunc.RunIsLevel()) { markedIn = null; at = Time.time + 5f; }
                if (at > 0f && Time.time >= at)
                {
                    at = -1f;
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

        static readonly string[] StatName = { "Health", "Stamina", "Strength", "Speed" };

        static int Owned(StatsManager s, int stat, string id)
        {
            var d = stat == 0 ? s.playerUpgradeHealth : stat == 1 ? s.playerUpgradeStamina : stat == 2 ? s.playerUpgradeStrength : s.playerUpgradeSpeed;
            return d != null && d.TryGetValue(id, out var v) ? v : 0;
        }
    }
}
