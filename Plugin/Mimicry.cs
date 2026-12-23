using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

namespace LobCorpItems
{
    /// <summary>
    /// Mimicry, Nothing There's E.G.O. weapon (Lobotomy Corporation; the Red Mist's sword in Library of Ruina). A shop
    /// item built on REPO's own sword, so it swings like it, and its charge lasts as the sword's does:
    ///   a plain hit on a monster deals 150 (on a player, what the sword does: nothing outside the arena and shop),
    ///   with Great Split: Vertical's sound;
    ///   [E] costs a third of a full charge (GreatSplitCost): it says "Goodbye", Great Split: Horizontal's cut-in plays, and a
    ///   red arc tears out in front, 250 to every monster and player the wielder could see when they pressed it. The
    ///   wielder, and everyone caught in it, see the cut-in.
    /// It says "Hello?" when picked up or taken out. Model: ItaMunMoon's "Mimicry Sword" (CC BY-NC 4.0), after
    /// Project Moon's design; the cut-in, the arc and the sounds are Library of Ruina's own.
    /// </summary>
    internal class Mimicry : MonoBehaviour
    {
        internal const string PrefabName = "Item Mimicry";
        internal const string DisplayName = "Mimicry";
        const string Mesh = "mimicry";
        const string Hello = "mimicry_hello", Goodbye = "mimicry_goodbye", HitSound = "mimicry_hit", FinSound = "mimicry_fin";

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Melee Sword";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            // the sword's own model, healthy and broken, becomes Mimicry (the broken one dimmer)
            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            var baseMat = healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            var mesh = Assets.LoadMesh(Mesh);
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.35f);
            var glow = Assets.LoadTexture(Mesh + "_emission");
            if (mat.HasProperty("_EmissionTexture")) mat.SetTexture("_EmissionTexture", glow);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", glow);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white);
            mat.EnableKeyword("_EMISSION");
            var normal = Assets.LoadTexture(Mesh + "_normal", linear: true);
            foreach (var p in new[] { "_NormalTexture", "_BumpMap" })
                if (mat.HasProperty(p)) { mat.SetTexture(p, normal); mat.EnableKeyword("_NORMALMAP"); }
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            var dim = new Material(mat) { name = DisplayName + " (spent)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));
            if (dim.HasProperty("_EmissionColor")) dim.SetColor("_EmissionColor", Color.black);
            // the grip's middle (the mesh's origin) where the sword's hand goes
            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f);
            foreach (var (t, m) in new[] { (healthy, mat), (broken, dim) })
            {
                if (!t) continue;
                // turned a quarter round its length: the sharp edge is down at rest (see hittingSideAngle below)
                t.localPosition = at; t.localRotation = Quaternion.Euler(0f, 90f, 0f); t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            // its body: longer and broader than the sword's blade
            var b = mesh.bounds; b.extents = new Vector3(b.extents.z, b.extents.y, b.extents.x); b.center = new Vector3(b.center.z, b.center.y, -b.center.x) + at;
            var blade = go.transform.Find("Semi Box Collider");
            if (blade) { blade.localPosition = b.center; blade.localScale = new Vector3(Mathf.Max(0.05f, b.size.x * 0.6f), b.size.y, b.size.z * 0.8f); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(0.06f, b.size.y, b.size.z * 0.8f); }
            float stretch = b.max.y / 0.63f;              // the sword's blade ends about 0.63 up
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.localScale = Vector3.Scale(hurt.localScale, new Vector3(1.2f, stretch, 1.1f)); hurt.localPosition = Vector3.Scale(hurt.localPosition, new Vector3(1f, stretch, 1f)); }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, b.max.y * 0.85f, 0f);
            Loot.FrameIcon(go, b);

            // hits: its damage. A charge is nine plain hits; Great Split costs a share
            var melee = go.GetComponent<ItemMelee>();
            if (melee)
            {
                // the game turns a held weapon so its edge leads the swing, and takes the edge to be on the sword's side (+X).
                // Ours is in front (+Z) and there's only one: told so, it's edge-down when drawn or raised, not flat
                melee.symmetricalSides = false;
                melee.hittingSideAngle = -90f;
                melee.durabilityDrainOnEnemiesAndPVP = 100f / Hits + 0.01f;      // a touch over, so the last one empties it
            }
            var battery = go.GetComponent<ItemBattery>();
            if (battery) battery.batteryBars = Loot.HitBars(melee);    // a bar a plain hit (up to 10 bars)
            foreach (var h in go.GetComponentsInChildren<HurtCollider>(true)) h.enemyDamage = Plugin.MimicryDamage.Value;

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Nothing There. If pushed to the limit, one can wield it.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.MimicryPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.MimicryPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Mimicry>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Plugin.MimicryDamage.Value} a hit, {(melee ? melee.durabilityDrainOnEnemiesAndPVP : 0f):0.#}% charge a hit, Great Split {SplitCost:0.#}%, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.MimicryPrice.Value}).");
        }

        const int Hits = 9;                        // plain hits a full charge lasts

        PhysGrabObject grab;
        PhotonView view;
        ItemBattery battery;
        bool held;
        float lastHello = -9f;
        bool busy;

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();
        static float SplitCost => 100f * Mathf.Clamp(Plugin.MimicrySplitCost.Value, 0.05f, 1f);
        bool CanSplit => battery && battery.batteryLife >= SplitCost - 2f;   // a little slack: three at 0.33 even after rounding

        static string hint;
        static string Hint => hint ??= DisplayName + " - Great Split: Horizontal <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
            // only hits on something alive cost it charge, not knocks on walls and props
            var melee = GetComponent<ItemMelee>();
            if (melee) Traverse.Create(melee).Field("durabilityDrain").SetValue(0f);
        }

        void Update()
        {
            Tell.Tick();
            if (!grab) return;
            // "Hello?" when someone takes hold of it (out of an inventory too)
            bool now = grab.playerGrabbing != null && grab.playerGrabbing.Count > 0;
            if (now && !held && Time.time - lastHello > 2f && Loot.InPlay)
            {
                lastHello = Time.time;
                Assets.Play(Assets.LoadSound(Hello), transform, Plugin.MimicryVolume.Value * 0.8f, 12f);
            }
            held = now;

            if (!grab.grabbedLocal) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (busy || !SemiFunc.InputDown(InputKey.Interact) || !Loot.InPlay) return;
            if (!CanSplit) return;
            // who I can see, now: they're the ones it cuts (and the ones who see it coming)
            var me = PlayerAvatar.instance;
            if (!me || !me.photonView) return;
            var (players, enemies) = InSight(me);
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AskRPC), RpcTarget.MasterClient, me.photonView.ViewID, players, enemies);
            else AskRPC(me.photonView ? me.photonView.ViewID : -1, players, enemies);
        }

        /// <summary>Every player and monster in front of my camera, near enough and not behind a wall.</summary>
        static (int[] players, int[] enemies) InSight(PlayerAvatar me)
        {
            var cam = Camera.main;
            var players = new List<int>(); var enemies = new List<int>();
            if (!cam) return (players.ToArray(), enemies.ToArray());
            float range = Plugin.MimicrySplitRange.Value;
            bool Sees(Vector3 p, Transform self)
            {
                var vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f || vp.z > range || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) return false;
                var from = cam.transform.position; var d = p - from;
                foreach (var h in Physics.RaycastAll(from, d.normalized, d.magnitude, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                    if (!h.transform.IsChildOf(self) && !h.collider.GetComponentInParent<PhysGrabObject>()) return false;
                return true;
            }
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p == me || p.isDisabled || p.deadSet || !p.photonView) continue;
                if (Sees(p.transform.position + Vector3.up * 1f, p.transform)) players.Add(p.photonView.ViewID);
            }
            if (EnemyDirector.instance)
                foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                {
                    var e = ep ? ep.Enemy : null;
                    if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                    var c = e.CenterTransform ? e.CenterTransform : e.transform;
                    var pv = e.PhotonView ? e.PhotonView : e.GetComponent<PhotonView>();
                    if (pv && Sees(c.position, ep.transform)) enemies.Add(pv.ViewID);
                }
            return (players.ToArray(), enemies.ToArray());
        }

        [PunRPC]
        public void AskRPC(int user, int[] players, int[] enemies)
        {
            if (!IsHost || busy || !CanSplit) return;
            SemiFunc.PlayerShopKeeperShotGunHost(PlayerFrom(user));      // the shopkeeper minds it like a gunshot
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(SplitRPC), RpcTarget.All, user, players, enemies);
            else SplitRPC(user, players, enemies);
        }

        /// <summary>Everyone: "Goodbye", the cut-in for the wielder and those caught, then the arc and the cut.</summary>
        [PunRPC]
        public void SplitRPC(int user, int[] players, int[] enemies)
        {
            busy = true;
            if (battery) { battery.batteryLife = Mathf.Max(0f, battery.batteryLife - SplitCost); battery.TriggerSmallBatteryDeduction(); }
            StartCoroutine(Split(user, players, enemies));
        }

        IEnumerator Split(int user, int[] players, int[] enemies)
        {
            float vol = Plugin.MimicryVolume.Value;
            Assets.Play(Assets.LoadSound(Goodbye), transform, vol, 15f);
            yield return new WaitForSeconds(0.9f);
            var me = PlayerAvatar.instance;
            int mine = me && me.photonView ? me.photonView.ViewID : -1;
            bool shown = mine == user || System.Array.IndexOf(players, mine) >= 0;
            if (shown) CutIn.Play(vol);
            yield return new WaitForSecondsRealtime(CutIn.Hit);
            // the cut: a red arc out of the wielder, and everyone it was meant for takes it
            var who = PlayerFrom(user);
            Vector3 from = who ? who.transform.position + Vector3.up * 1.1f : transform.position;
            Vector3 fwd = who && who.localCamera ? who.localCamera.transform.forward : (who ? who.transform.forward : transform.forward);
            Arc.Fire(from, fwd);
            Assets.Play(Assets.LoadSound(FinSound), who ? who.transform : transform, vol, 30f);
            if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.ShakeDistance(6f, 3f, 15f, from, 0.4f);
            if (IsHost)
            {
                int dmg = Plugin.MimicrySplitDamage.Value;
                foreach (var id in enemies)
                {
                    var pv = PhotonView.Find(id);
                    var e = pv ? pv.GetComponent<Enemy>() : null;
                    if (e && e.HasHealth && e.Health && !e.Health.dead) e.Health.Hurt(dmg, (e.transform.position - from).normalized);
                }
                foreach (var id in players)
                {
                    var p = PlayerFrom(id);
                    if (p && !p.deadSet && !p.isDisabled && p.playerHealth) p.playerHealth.HurtOther(dmg, p.transform.position, false, -1);
                }
                Plugin.Log.LogDebug($"{DisplayName}: Great Split: Horizontal on {enemies.Length} monster(s) and {players.Length} player(s).");
            }
            yield return new WaitForSecondsRealtime(0.5f);
            busy = false;
        }

        static PlayerAvatar PlayerFrom(int viewId)
        {
            var v = viewId >= 0 ? PhotonView.Find(viewId) : null;
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        /// <summary>A plain hit on a monster or player (every game): Great Split: Vertical's sound.</summary>
        internal static void PlainHit(ItemMelee melee)
        {
            Assets.Play(Assets.LoadSound(HitSound), melee.transform, Plugin.MimicryVolume.Value, 15f);
        }

        // ------------------------------------------------------------------ the red arc (everyone)

        /// <summary>Ruina's red-eye arc as a band in the world: it sweeps around the wielder from right to left,
        /// eyed head first, then flies outward and fades. Everyone sees it.</summary>
        class Arc : MonoBehaviour
        {
            const float Sweep = 0.16f, Life = 0.75f, Span = 110f, Half = 0.5f, Flare = 0.4f;
            const int Seg = 48;
            Mesh mesh; Material mat; float t;
            readonly Vector3[] verts = new Vector3[(Seg + 1) * 2];

            internal static void Fire(Vector3 from, Vector3 forward)
            {
                var flat = Vector3.ProjectOnPlane(forward, Vector3.up);
                if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
                var go = new GameObject("Mimicry Arc");
                go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(flat.normalized, Vector3.up));
                var a = go.AddComponent<Arc>();
                a.mesh = new Mesh { name = "Mimicry Arc" };
                a.mesh.MarkDynamic();
                var uv = new Vector2[verts0];
                for (int i = 0; i <= Seg; i++) { float u = i / (float)Seg; uv[i * 2] = new Vector2(u, 0f); uv[i * 2 + 1] = new Vector2(u, 1f); }
                var tris = new int[Seg * 12];
                for (int i = 0, k = 0; i < Seg; i++)
                {
                    int b = i * 2;
                    // both faces, so it shows from inside and out
                    tris[k++] = b; tris[k++] = b + 1; tris[k++] = b + 2; tris[k++] = b + 2; tris[k++] = b + 1; tris[k++] = b + 3;
                    tris[k++] = b; tris[k++] = b + 2; tris[k++] = b + 1; tris[k++] = b + 2; tris[k++] = b + 3; tris[k++] = b + 1;
                }
                a.Build();
                a.mesh.uv = uv; a.mesh.triangles = tris;
                go.AddComponent<MeshFilter>().sharedMesh = a.mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                a.mat = new Material(Fx.Mat("mimicry_arc"));
                r.sharedMaterial = a.mat;
                a.Fade(1f);
            }

            const int verts0 = (Seg + 1) * 2;

            void Update()
            {
                t += Time.deltaTime;
                if (t >= Life) { Destroy(gameObject); return; }
                Build();
                Fade(t < Sweep ? 1f : 1f - (t - Sweep) / (Life - Sweep));
            }

            /// <summary>The band from its head (where the sweep has got to, u = 0) back to where it started (u = 1).</summary>
            void Build()
            {
                float s = Mathf.Clamp01(t / Sweep); s = 1f - (1f - s) * (1f - s);
                float head = Mathf.Lerp(Span, -Span, s);
                float k = Mathf.Clamp01(t / Life);
                float r = Mathf.Lerp(1.4f, 7f, 1f - Mathf.Pow(1f - k, 2f));
                for (int i = 0; i <= Seg; i++)
                {
                    float ang = Mathf.Lerp(head, Span, i / (float)Seg) * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    verts[i * 2] = d * r + Vector3.down * Half;
                    verts[i * 2 + 1] = d * (r + Flare) + Vector3.up * Half;
                }
                mesh.vertices = verts;
                mesh.RecalculateBounds();
            }

            void Fade(float a)
            {
                foreach (var c in new[] { "_BaseColor", "_Color", "_TintColor" })
                    if (mat.HasProperty(c)) { var col = mat.GetColor(c); col.a = Mathf.Clamp01(a); mat.SetColor(c, col); }
            }

            void OnDestroy() { if (mat) Destroy(mat); if (mesh) Destroy(mesh); }
        }

        // ------------------------------------------------------------------ the cut-in (the wielder and those caught)

        /// <summary>Library of Ruina's Great Split: Horizontal: the red streak, Mimicry sliding in as its eyes open
        /// one by one, the cut, a flash. Its own timings (Anim_RedMistBigSeveringHori).</summary>
        internal class CutIn : MonoBehaviour
        {
            internal const float Hit = 1.6f, End = 2.0f, Fade = 0.3f;
            static CutIn instance;
            RawImage back, streak, speed, sword, slash, flash;
            Texture2D[] eyes, cuts;
            Coroutine running;
            const float CutStart = 1.33f, CutFrame = 0.05f;

            static CutIn Instance
            {
                get
                {
                    if (instance) return instance;
                    var g = new GameObject("LobCorpItems Great Split");
                    Object.DontDestroyOnLoad(g);
                    var canvas = g.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 29985;
                    instance = g.AddComponent<CutIn>();
                    var i = instance;
                    i.back = Img(g.transform, "Back", Texture2D.whiteTexture, Vector2.zero, Vector2.one, 0f);
                    i.back.color = Color.clear;
                    i.streak = Img(g.transform, "Streak", Tex("mimicry_ci_streak"), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), 1024f / (309f * 1.9f));
                    i.speed = Img(g.transform, "Speed", Tex("mimicry_ci_speed"), new Vector2(-0.1f, 0.5f), new Vector2(1.1f, 0.5f), 1024f / (309f * 2.4f));
                    i.eyes = new Texture2D[5];
                    for (int n = 0; n < 5; n++) i.eyes[n] = Tex("mimicry_ci_eyes" + (n + 1));
                    i.sword = Img(g.transform, "Mimicry", i.eyes[0], new Vector2(0.12f, 0.5f), new Vector2(0.88f, 0.5f), 916f / 659f);
                    // the cut: ten upright frames that grow from their tip, turned on their side so it runs across the screen
                    i.cuts = new Texture2D[10];
                    for (int n = 0; n < 10; n++) i.cuts[n] = Tex("mimicry_ci_cut" + (n + 1));
                    i.slash = Img(g.transform, "Cut", i.cuts[0], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 0f);
                    i.slash.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    i.flash = Img(g.transform, "Flash", Texture2D.whiteTexture, Vector2.zero, Vector2.one, 0f);
                    i.Hide();
                    return instance;
                }
            }

            static Texture2D Tex(string n) { var t = Assets.LoadTexture(n); t.filterMode = FilterMode.Trilinear; return t; }

            static RawImage Img(Transform parent, string name, Texture tex, Vector2 min, Vector2 max, float aspect)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                var img = go.AddComponent<RawImage>();
                img.texture = tex; img.raycastTarget = false;
                var rt = img.rectTransform; rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
                if (aspect > 0f)
                {
                    var fit = go.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight; fit.aspectRatio = aspect;
                }
                return img;
            }

            void Hide() { foreach (var i in new[] { back, streak, speed, sword, slash, flash }) { i.color = Color.clear; i.enabled = false; } }
            static void A(RawImage i, float a, Color? tint = null) { var c = tint ?? Color.white; c.a = Mathf.Clamp01(a); i.color = c; i.enabled = c.a > 0.001f; }

            internal static void Play(float volume)
            {
                var c = Instance;
                if (c.running != null) c.StopCoroutine(c.running);
                c.running = c.StartCoroutine(c.Run(volume));
            }

            IEnumerator Run(float volume)
            {
                BirdEgg.Story.Play2D("mimicry_ci_start", volume);
                bool eyed = false, cut = false;
                int shown = -1;
                float W() => ((RectTransform)transform).rect.width;
                for (float t = 0f; t < End + Fade; t += Time.unscaledDeltaTime)
                {
                    if (!Loot.InPlay) break;
                    float fadeOut = t > End ? 1f - (t - End) / Fade : 1f;
                    float into = Mathf.Clamp01(t / 0.12f);
                    A(back, 0.88f * into * fadeOut, Color.black);
                    A(streak, into * fadeOut);
                    A(speed, 0.8f * into * fadeOut);
                    speed.rectTransform.anchoredPosition = new Vector2(Mathf.Repeat(t * 2600f, 240f) - 120f, 0f);
                    // Mimicry slides in from the right, then holds as its eyes open
                    float slide = Mathf.Clamp01((t - 0.08f) / 0.47f); slide = 1f - Mathf.Pow(1f - slide, 3f);
                    sword.rectTransform.anchoredPosition = new Vector2((1f - slide) * W() * 0.7f, 0f);
                    float swordA = t < 0.08f ? 0f : (t < 1.33f ? Mathf.Clamp01((t - 0.08f) / 0.2f) : 1f - (t - 1.33f) / 0.15f);
                    A(sword, swordA * fadeOut);
                    int stage = t < 0.77f ? 0 : Mathf.Min(4, 1 + (int)((t - 0.77f) / 0.08f));
                    if (stage != shown) { shown = stage; sword.texture = eyes[stage]; }
                    if (!eyed && t >= 0.77f) { eyed = true; BirdEgg.Story.Play2D("mimicry_ci_eyes", volume); }
                    // the cut, frame by frame
                    int f = t < CutStart ? -1 : (int)((t - CutStart) / CutFrame);
                    if (f >= 0 && f < cuts.Length)
                    {
                        float len = W() * 1.05f;
                        slash.rectTransform.sizeDelta = new Vector2(len * 576f / 1024f, len);
                        slash.texture = cuts[f];
                        A(slash, fadeOut);
                    }
                    else A(slash, 0f);
                    if (!cut && t >= Hit) { cut = true; BirdEgg.Story.Play2D("mimicry_ci_cut", volume); }
                    A(flash, t >= 1.58f ? 0.85f * (1f - (t - 1.58f) / 0.28f) : 0f);
                    yield return null;
                }
                Hide();
                running = null;
            }
        }
    }
}
