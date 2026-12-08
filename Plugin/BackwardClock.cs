using System.Collections;
using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LobCorpItems
{
    /// <summary>
    /// D-09-104, Backward Clock: a wooden cabinet of four tubes and a crank. Hold it and press [E] to crank it; each
    /// turn lights a tube. On the fifth, with all four lit, it winds itself back: golden energy fills the room, and everyone goes back to
    /// the start of the level, a new layout, all alive again. Except whoever turned it the last time: they stay behind.
    /// In the restarted level they are dead, and their head is not there to bring back.
    /// The host counts the turns and restarts the level; each game shows the energy and kills its own player if that
    /// player was the one left behind.
    /// </summary>
    internal class BackwardClock : MonoBehaviour
    {
        internal const string LootName = "Valuable BackwardClock";
        internal const string DisplayName = "Backward Clock";
        const string Mesh = "clock", CrankMesh = "clock_crank", TubeMesh = "clock_tube";
        const string Tick = "clock_tick", Light = "clock_light", Start_ = "clock_start", Loop = "clock_loop", Rewind = "clock_rewind", Finish = "clock_finish";
        const string Streak = "clock_streak", FlashTex = "clock_flash";
        const int Cranks = 5;           // four light the tubes; the fifth winds it back
        static readonly float[] TubeX = { 0.24f, 0.08f, -0.08f, -0.24f };   // the viewer's left first
        const float TubeFoot = 0.469f;
        static readonly Vector3 Pivot = new Vector3(-0.434f, 0.27f, 0f);
        static readonly Color Amber = new Color(1f, 0.62f, 0.2f);
        const float Scale = 2.5f;           // as in the game: a bit taller than an employee (1.85 m)

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Mass(go, 5f);                  // big, but one person can still lift it

            var model = new GameObject("Backward Clock Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = Vector3.one * Scale;
            Part(model.transform, "Cabinet", Mesh, baseMat, go.layer, 0.35f, Vector3.zero);
            Part(model.transform, "Crank", CrankMesh, baseMat, go.layer, 0.5f, Pivot);
            var glass = Glass(DisplayName + " Glass", Assets.LoadPalette(TubeMesh + "_albedo"), 0.22f, Color.black);
            for (int i = 0; i < TubeX.Length; i++)
            {
                var t = Part(model.transform, "Tube " + i, TubeMesh, null, go.layer, 0f, new Vector3(TubeX[i], TubeFoot, 0f));
                t.GetComponent<MeshRenderer>().sharedMaterial = glass;
            }

            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.22f, 0f) * Scale, new Vector3(0.9f, 0.44f, 0.43f) * Scale));        // the cabinet
            Loot.AddBox(box, new Bounds(new Vector3(0f, 0.58f, 0f) * Scale, new Vector3(0.9f, 0.3f, 0.32f) * Scale));         // the tubes' housing
            Loot.SetValue(go, ValuableVolume.Type.Wide, Plugin.ClockValueMin.Value, Plugin.ClockValueMax.Value, DisplayName);
            go.AddComponent<Settle>();                 // a spot it really fits (big loot ends up in walls)
            go.AddComponent<BackwardClock>();
            Loot.Register(go, Plugin.ClockSpawns.Value);
        }

        static GameObject Part(Transform parent, string name, string mesh, Material baseMat, int layer, float smooth, Vector3 at)
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            var r = g.AddComponent<MeshRenderer>();
            if (baseMat) r.sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName + " " + name, Assets.LoadPalette(mesh + "_albedo"), smooth);
            return g;
        }

        PhysGrabObject grab;
        PhotonView view;
        Transform crank;
        MeshRenderer[] tubes = new MeshRenderer[4];
        MeshRenderer[] digits = new MeshRenderer[8];   // two to a tube: one on its front, one on its back
        UnityEngine.Light[] glows = new UnityEngine.Light[4];
        Material glassMat, litMat;
        AudioSource tick, hum;

        int turned;                 // tubes lit, as everyone sees it
        bool charging, spent;
        float crankSpin, lastCrank = -9f, chargeStart;
        int counter;                // winding back: the time it shows, running backwards from the time it caught
        readonly int[] caught = new int[4];   // each tube, lit: one digit of the clock's time then (HH:MM, as Lob Corp)
        float counterAt;
        ParticleSystem energy;
        UnityEngine.Light roomGlow;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            var model = transform.Find("Backward Clock Model");
            crank = model ? model.Find("Crank") : null;
            for (int i = 0; i < 4; i++)
            {
                var t = model ? model.Find("Tube " + i) : null;
                if (!t) continue;
                tubes[i] = t.GetComponent<MeshRenderer>();
                digits[i * 2] = DigitQuad(t, true); digits[i * 2 + 1] = DigitQuad(t, false);
                var lg = new GameObject("Glow").AddComponent<UnityEngine.Light>();
                lg.transform.SetParent(t, false); lg.transform.localPosition = new Vector3(0f, 0.09f, 0.08f);
                lg.type = LightType.Point; lg.color = Amber; lg.range = 0.7f * Scale; lg.intensity = 1.4f; lg.enabled = false;
                glows[i] = lg;
            }
            glassMat = tubes[0] ? tubes[0].sharedMaterial : null;
            if (glassMat)
            {
                var amber = new Texture2D(4, 4);
                var px = new Color[16]; for (int k = 0; k < 16; k++) px[k] = new Color(1f, 0.72f, 0.36f);
                amber.SetPixels(px); amber.Apply();
                litMat = Glass(DisplayName + " Lit Glass", amber, 0.38f, Amber * 0.5f);
            }
            tick = Assets.Loop(Assets.LoadSound(Tick), transform, Plugin.ClockVolume.Value * 0.6f, 8f);
            counterAt = Time.time;
            Show();
        }

        /// <summary>See-through glass: Unity's Standard shader in Fade mode, optionally glowing.</summary>
        static Material Glass(string name, Texture2D tex, float alpha, Color glow)
        {
            var m = new Material(Shader.Find("Standard")) { name = name, mainTexture = tex };
            m.color = new Color(1f, 1f, 1f, alpha);
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_Glossiness", 0.9f); m.SetFloat("_Metallic", 0f);
            if (glow.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            m.renderQueue = 3000;               // before the digits (3100): they show through it
            return m;
        }

        static Mesh quad;
        /// <summary>A digit inside a tube, seen through its glass: two back to back, so it reads the right way round
        /// from either side.</summary>
        MeshRenderer DigitQuad(Transform tube, bool front)
        {
            if (!quad)
            {
                quad = new Mesh { name = "Clock Digit" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
                quad.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };   // read from +z
                quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };                                       // both sides
                quad.RecalculateNormals(); quad.RecalculateBounds();
            }
            var mf = tube.GetComponent<MeshFilter>();
            var b = mf && mf.sharedMesh ? mf.sharedMesh.bounds : new Bounds(new Vector3(0f, 0.08f, 0f), new Vector3(0.1f, 0.2f, 0.1f));
            float w = b.size.x * 0.6f, h = w * 1.4f;
            const float midY = 0.072f;          // the middle of the tube's straight glass (tools/blender_backwardclock.py)
            var g = new GameObject("Digit") { layer = tube.gameObject.layer };
            g.transform.SetParent(tube, false);
            g.transform.localPosition = new Vector3(b.center.x, midY, front ? 0.002f : -0.002f);   // inside, back to back
            g.transform.localRotation = front ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            g.transform.localScale = new Vector3(w, h, 1f);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = Fx.Mat("clock_d0");
            r.enabled = false;
            return r;
        }

        // ------------------------------------------------------------------ every frame

        static string Hint(int n) => DisplayName + (n >= Cranks ? "" : $" - Crank ({n}/{Cranks}) <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>");

        void Update()
        {
            Tell.Tick();
            Loot.HoldUpright(grab, 6f);
            bool dead = spent || Fate.ThisLevel;
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null && !charging)
                ItemInfoUI.instance.ItemInfoText(null, dead ? DisplayName + " - It has stopped." : Hint(turned));

            if (!dead && !charging && SemiFunc.RunIsLevel() && grab && grab.grabbedLocal && SemiFunc.InputDown(InputKey.Interact)
                && PlayerAvatar.instance && !PlayerAvatar.instance.deadSet && Time.time - lastCrank > 1.2f)
            {
                lastCrank = Time.time;
                int me = PlayerAvatar.instance.photonView ? PlayerAvatar.instance.photonView.ViewID : -1;
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(CrankRPC), RpcTarget.MasterClient, me);
                else CrankRPC(me);
            }

            if (crank && crankSpin > 0f)
            {
                float step = Mathf.Min(crankSpin, 400f * Time.deltaTime);
                crank.Rotate(Vector3.right, -step, Space.Self);
                crankSpin -= step;
            }

            // winding back, its time runs backwards; faster and faster
            float every = Mathf.Lerp(0.25f, 0.02f, (Time.time - chargeStart) / Plugin.ClockChargeSeconds.Value);
            if (charging && Time.time - counterAt > every)
            {
                counterAt = Time.time;
                counter = counter <= 0 ? 9999 : counter - 1;
                Show();
            }
            if (charging) Charge();
        }

        void Show()
        {
            bool dead = spent || Fate.ThisLevel;
            for (int i = 0; i < 4; i++)
            {
                if (!tubes[i]) continue;
                bool lit = !dead && (i < turned || charging);
                tubes[i].sharedMaterial = lit && litMat ? litMat : glassMat;
                if (glows[i]) glows[i].enabled = lit;
                int d = charging ? counter / (int)Mathf.Pow(10, 3 - i) % 10 : caught[i];
                for (int k = 0; k < 2; k++)
                {
                    var r = digits[i * 2 + k];
                    if (!r) continue;
                    r.enabled = lit;
                    if (lit) r.sharedMaterial = Fx.Mat("clock_d" + d);
                }
            }
        }

        // ------------------------------------------------------------------ the host counts

        [PunRPC]
        public void CrankRPC(int who)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || spent || charging || Fate.ThisLevel || turned >= Cranks) return;
            int n = turned + 1;
            // the tube it lights catches a digit of the time now (the host's clock, so everyone sees the same)
            var now = System.DateTime.Now;
            int hhmm = now.Hour * 100 + now.Minute;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(TurnedRPC), RpcTarget.All, n, who, hhmm);
            else TurnedRPC(n, who, hhmm);
        }

        [PunRPC]
        public void TurnedRPC(int n, int who, int hhmm)
        {
            turned = n;
            // Lob Corp: tube 1 the hour's tens, 2 its ones, 3 the minute's tens, 4 its ones
            if (n >= 1 && n <= 4) caught[n - 1] = hhmm / (int)Mathf.Pow(10, 4 - n) % 10;
            if (n >= Cranks) counter = caught[0] * 1000 + caught[1] * 100 + caught[2] * 10 + caught[3];
            crankSpin += 360f;
            Assets.Play(Assets.LoadSound(Light), transform, Plugin.ClockVolume.Value, 14f);
            Show();
            if (n >= Cranks) StartCoroutine(Wind(who));
        }

        // ------------------------------------------------------------------ everyone: it winds back

        IEnumerator Wind(int who)
        {
            charging = true; chargeStart = Time.time;
            var cranker = WhoIs(who);
            bool me = cranker && cranker == PlayerAvatar.instance;
            if (me) Tell.Local("The hands begin to turn backwards.", 4f);
            Assets.Play(Assets.LoadSound(Start_), transform, Plugin.ClockVolume.Value, 30f);
            if (tick) tick.Stop();
            hum = Assets.Loop(Assets.LoadSound(Loop), transform, Plugin.ClockVolume.Value, 30f);
            yield return new WaitForSeconds(1.2f);
            Assets.Play(Assets.LoadSound(Rewind), transform, Plugin.ClockVolume.Value, 30f);
            Energy();
            float t = Plugin.ClockChargeSeconds.Value - 1.2f;
            yield return new WaitForSeconds(Mathf.Max(t - 2.9f, 0.5f));
            Assets.Play(Assets.LoadSound(Rewind), transform, Plugin.ClockVolume.Value, 30f);
            yield return new WaitForSeconds(Mathf.Min(2.9f, t));

            // everyone goes back; the one who turned it stays
            charging = false; spent = true;
            Fate.Begin(cranker, me);
            if (hum) hum.Stop();
            Assets.Play(Assets.LoadSound(Finish), CameraT, Plugin.ClockVolume.Value, 10f);
            Screen.Flash();
            if (energy) energy.Stop();
            yield return new WaitForSeconds(1.6f);
            if (SemiFunc.IsMasterClientOrSingleplayer() && RunManager.instance && SemiFunc.RunIsLevel())
            {
                Plugin.Log.LogInfo("Backward Clock: the level goes back to its start.");
                RunManager.instance.ChangeLevel(false, false);
            }
        }

        static Transform CameraT => CameraUtils.Instance && CameraUtils.Instance.MainCamera ? CameraUtils.Instance.MainCamera.transform
                                  : Camera.main ? Camera.main.transform : null;

        static PlayerAvatar WhoIs(int viewId)
        {
            if (viewId < 0) return null;
            var v = PhotonView.Find(viewId);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        /// <summary>The room fills: golden streaks swirl in around it, and it glows.</summary>
        void Energy()
        {
            var g = new GameObject("Backward Clock Energy");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, 0.6f * Scale, 0f);
            energy = g.AddComponent<ParticleSystem>();
            energy.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = energy.main;
            main.duration = 30f; main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.3f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSizeZ = 1f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.55f, 0.9f), new Color(1f, 0.95f, 0.85f, 0.6f));
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = energy.emission; em.rateOverTime = new ParticleSystem.MinMaxCurve(20f);
            var sh = energy.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 4f; sh.radiusThickness = 0.4f;
            var vel = energy.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f); vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            vel.radial = new ParticleSystem.MinMaxCurve(-1.2f, -0.4f);
            var rot = energy.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            var col = energy.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = Fx.Mat(Streak);
            energy.Play();

            roomGlow = new GameObject("Glow").AddComponent<UnityEngine.Light>();
            roomGlow.transform.SetParent(g.transform, false);
            roomGlow.type = LightType.Point; roomGlow.color = new Color(1f, 0.8f, 0.5f); roomGlow.range = 9f; roomGlow.intensity = 0f;
        }

        void Charge()
        {
            float k = Mathf.Clamp01((Time.time - chargeStart) / Plugin.ClockChargeSeconds.Value);
            if (energy) { var em = energy.emission; em.rateOverTime = new ParticleSystem.MinMaxCurve(Mathf.Lerp(20f, 260f, k * k)); }
            if (roomGlow) roomGlow.intensity = Mathf.Lerp(0.5f, 6f, k) * (0.85f + 0.15f * Mathf.Sin(Time.time * 23f));
            if (hum) hum.pitch = 1f + k * 0.4f;
            // the room's energy on the screens of those in it
            var cam = CameraT;
            float near = cam ? 1f - Mathf.Clamp01(Vector3.Distance(cam.position, transform.position) / 12f) : 0f;
            Screen.Energy(k * near * 0.55f);
            if (k > 0.6f && near > 0.3f && CameraGlitch.Instance && Random.value < 0.01f) CameraGlitch.Instance.PlayShort();
        }

        // ------------------------------------------------------------------ each player's screen

        /// <summary>The energy over the screen, then the flash as everyone goes back. Made in the level's scene, so it
        /// goes with it.</summary>
        internal class Screen : MonoBehaviour
        {
            static Screen instance;
            RawImage streaks, white;
            float energy, flashAt = -1f;

            static Screen Get()
            {
                if (instance) return instance;
                var g = new GameObject("LobCorpItems Clock Screen");
                var canvas = g.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 29000;
                instance = g.AddComponent<Screen>();
                instance.streaks = Layer(g.transform, Assets.LoadTexture(FlashTex));
                instance.white = Layer(g.transform, Texture2D.whiteTexture);
                instance.streaks.color = new Color(1f, 1f, 1f, 0f);
                instance.white.color = new Color(1f, 0.97f, 0.9f, 0f);
                return instance;
            }

            static RawImage Layer(Transform parent, Texture tex)
            {
                var g = new GameObject(tex.name);
                g.transform.SetParent(parent, false);
                var img = g.AddComponent<RawImage>();
                img.texture = tex; img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                return img;
            }

            internal static void Energy(float a) { Get().energy = a; }
            internal static void Flash() { var s = Get(); s.flashAt = Time.time; }

            void Update()
            {
                float a = energy, w = 0f;
                if (flashAt >= 0f)
                {
                    float t = Time.time - flashAt;
                    a = Mathf.Clamp01(0.55f + t * 1.5f);
                    w = Mathf.Clamp01((t - 0.3f) / 1.1f);
                    if (t < 2f && PlayerController.instance) PlayerController.instance.InputDisable(0.2f);   // only through the flash
                }
                streaks.color = new Color(1f, 1f, 1f, a);
                white.color = new Color(1f, 0.97f, 0.9f, w);
                // the streaks sweep sideways, backwards
                var r = streaks.uvRect; r.x -= Time.deltaTime * (0.15f + a * 0.6f); r.y += Time.deltaTime * 0.03f;
                streaks.uvRect = r;
            }
        }

        // ------------------------------------------------------------------ the one left behind

        /// <summary>Carries over to the restarted level: whoever turned it dies there, and their head is not there.</summary>
        internal class Fate : MonoBehaviour
        {
            static Fate instance;
            string steamId; bool isMe;
            int startScene; bool arrived; float arrivedAt; bool done;

            /// <summary>True in the level the clock sent everyone back to: clocks there have stopped.</summary>
            internal static bool ThisLevel => instance && instance.arrived;

            internal static void Begin(PlayerAvatar cranker, bool me)
            {
                if (instance) Destroy(instance.gameObject);
                var g = new GameObject("LobCorpItems Clock Fate");
                DontDestroyOnLoad(g);
                instance = g.AddComponent<Fate>();
                instance.steamId = cranker ? cranker.steamID : null;
                instance.isMe = me;
                instance.startScene = SceneManager.GetActiveScene().handle;
                Plugin.Log.LogInfo($"Backward Clock: {(cranker ? cranker.playerName : "nobody")} turned it last and stays behind{(me ? " (that's this player)" : "")}.");
            }

            int levelScene, tries; float nextTry;
            void Update()
            {
                int scene = SceneManager.GetActiveScene().handle;
                if (!arrived)
                {
                    if (scene == startScene || SceneManager.GetActiveScene().name == "Reload") return;   // not there yet (the game passes through a loading scene)
                    if (!LevelGenerator.Instance || !LevelGenerator.Instance.Generated) return;
                    if (!SemiFunc.RunIsLevel()) { Destroy(gameObject); return; }      // it went somewhere else (the arena, the lobby)
                    arrived = true; arrivedAt = Time.time; levelScene = scene;
                    Plugin.Log.LogInfo("Backward Clock: back at the start of the level.");
                    return;
                }
                if (scene != levelScene) { Destroy(gameObject); return; }               // the next level: done with it

                var me = PlayerAvatar.instance;
                // the one who stayed behind dies here: tried until it takes (the level may still be settling the first time)
                if (isMe && !done && me && me.spawned && Time.time - arrivedAt > 3f && Time.time >= nextTry)
                {
                    if (me.deadSet) { done = true; Plugin.Log.LogInfo("Backward Clock: you stayed behind, and died."); }
                    else if (tries >= 15) { done = true; Plugin.Log.LogWarning("Backward Clock: couldn't kill the one who stayed behind."); }
                    else
                    {
                        if (tries == 0) Tell.Local("You stayed behind.", 5f);
                        tries++; nextTry = Time.time + 1f;
                        Plugin.Log.LogInfo($"Backward Clock: killing the one who stayed behind (try {tries}).");
                        me.PlayerDeath(-1);
                    }
                }
                // their head stays in the time they were left in
                if (GameDirector.instance)
                    foreach (var p in GameDirector.instance.PlayerList)
                    {
                        if (!p || !p.deadSet || !p.playerDeathHead) continue;
                        bool them = isMe ? p == me : !string.IsNullOrEmpty(steamId) && p.steamID == steamId;
                        if (them && p.playerDeathHead.gameObject.activeSelf) p.playerDeathHead.gameObject.SetActive(false);
                    }
            }

            void OnDestroy() { if (instance == this) instance = null; }
        }
    }
}
