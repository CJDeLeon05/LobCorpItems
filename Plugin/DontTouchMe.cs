using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

namespace LobCorpItems
{
    /// <summary>
    /// O-05-47, Don't Touch Me: a yellow box with a big red button. Worth nothing, and not loot: it turns up now and
    /// then on its own, outside the level's valuables. Grabbing it presses the button. Things that shouldn't happen,
    /// happen, and the more it's pressed in a level the worse they can get: each press picks at random among all the
    /// outcomes its count has reached, never the same as the press before.
    ///   1st press on:  the presser's screen cracks, for the rest of the level (again: it cracks further); or their
    ///                  arms come off (as SCP-330 takes them in SCP Items), till they die and are revived
    ///   2nd press on:  or the presser drops dead, or it explodes
    ///   3rd press on:  or a blast goes off everywhere at once: on every player, every monster and all round the level
    ///   4th press on:  or everything freezes, the screen tears, and the host's game closes
    /// The host counts the presses and picks; everyone's game shows it, and each hurts its own player.
    /// </summary>
    internal class DontTouchMe : MonoBehaviour
    {
        internal const string PrefabName = "Valuable DontTouchMe";
        internal const string DisplayName = "Don't Touch Me";
        const string Mesh = "dtm", ButtonMesh = "dtm_button", Albedo = "dtm_albedo";
        const string PressSound = "dtm_press", CrackSound = "dtm_crack", CrashSound = "dtm_crash", CrackTex = "dtm_crack", CrashTex = "dtm_crash";
        const float BoxW = 0.28f, BoxH = 0.29f, ButtonH = 0.05f;
        enum Outcome { Crack, Die, Explode, Blast, Crash, Limbs }
        static readonly int[] Tier = { 1, 2, 2, 3, 4, 1 };            // the press an outcome becomes possible on

        static PrefabRef prefab;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, PrefabName, out var baseMat, out var box);
            Loot.Feel(go, "Medium", "Strong+", null);
            // not a valuable: worth nothing, never counted, and nothing breaks it
            var v = go.GetComponent<ValuableObject>();
            var nv = go.AddComponent<NotValuableObject>();
            if (v) { nv.physAttributePreset = v.physAttributePreset; nv.audioPreset = v.audioPreset; nv.durabilityPreset = v.durabilityPreset; Object.DestroyImmediate(v); }
            nv.hasHealth = false;

            var tex = Assets.LoadTexture(Albedo);
            tex.filterMode = FilterMode.Trilinear; tex.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, tex, 0.35f);
            var model = new GameObject("Don't Touch Me Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            Part(model.transform, "Box", Mesh, mat, go.layer);
            Part(model.transform, "Button", ButtonMesh, mat, go.layer);

            Loot.FitBox(box, new Bounds(new Vector3(0f, BoxH / 2f, 0f), new Vector3(BoxW, BoxH, BoxW)));
            Loot.AddBox(box, new Bounds(new Vector3(0f, BoxH + ButtonH / 2f, 0f), new Vector3(0.17f, ButtonH, 0.17f)));
            go.AddComponent<DontTouchMe>();
            prefab = Loot.Register(go, false);
        }

        static void Part(Transform parent, string name, string mesh, Material mat, int layer)
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ turning up (host)

        /// <summary>When a level is ready, the host may put one somewhere a small valuable could go.</summary>
        internal static void LevelReady()
        {
            presses = 0; last = -1;
            if (prefab == null || !SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            float roll = Random.value;
            if (roll >= Plugin.DtmChance.Value) { Plugin.Log.LogInfo($"Don't Touch Me isn't in this level (rolled {roll:0.00}, needs under {Plugin.DtmChance.Value:0.00})."); return; }
            var spots = new List<ValuableVolume>(Object.FindObjectsByType<ValuableVolume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            spots.RemoveAll(s => s.VolumeType < ValuableVolume.Type.Small || s.VolumeType > ValuableVolume.Type.Big);
            for (int tries = 0; tries < 30 && spots.Count > 0; tries++)
            {
                var s = spots[Random.Range(0, spots.Count)];
                spots.Remove(s);
                Vector3 at = s.transform.position + Vector3.up * 0.05f;
                bool taken = false;                                                                  // a valuable's there
                foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.2f, 0.3f, ~0, QueryTriggerInteraction.Ignore))
                    if (c.GetComponentInParent<PhysGrabObject>()) { taken = true; break; }
                if (taken) continue;
                REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                Plugin.Log.LogInfo("Don't Touch Me turned up.");
                return;
            }
            // no free spot for a valuable: on the floor by a walkway, anywhere but the truck's room
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points != null && points.Count > 0)
                for (int tries = 0; tries < 60; tries++)
                {
                    var lp = points[Random.Range(0, points.Count)];
                    if (!lp || lp.inStartRoom || lp.Truck || (lp.Room && lp.Room.Truck)) continue;
                    if (!Floor(lp.transform.position + Random.insideUnitSphere * 1.2f, out var at)) continue;
                    REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(prefab, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                    Plugin.Log.LogInfo("Don't Touch Me turned up (by a walkway: no free valuable spot).");
                    return;
                }
            Plugin.Log.LogInfo("Don't Touch Me: nowhere to put it this level.");
        }

        /// <summary>Bare floor under a spot, with nothing standing there.</summary>
        static bool Floor(Vector3 near, out Vector3 at)
        {
            at = default;
            if (!Physics.Raycast(near + Vector3.up * 1f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.9f) return false;
            at = hit.point + Vector3.up * 0.05f;
            foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.3f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) if (c) return false;
            return true;
        }

        /// <summary>Testing (ModTestKit's MISC tab): one on the floor in front of you. Host only.</summary>
        internal static string SpawnForTest()
        {
            if (prefab == null) return "Don't Touch Me isn't registered";
            if (!SemiFunc.IsMasterClientOrSingleplayer()) return "Only the host can place Don't Touch Me";
            var me = PlayerAvatar.instance;
            if (!me) return "Join a level first";
            Physics.SyncTransforms();
            var cam = Camera.main ? Camera.main.transform : me.transform;
            Vector3 f = cam.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = me.transform.forward; f.Normalize();
            foreach (float d in new[] { 1.5f, 1f, 2.2f, 0.7f })
                foreach (float a in new[] { 0f, 25f, -25f, 50f, -50f })
                    if (Floor(me.transform.position + Quaternion.Euler(0f, a, 0f) * f * d, out var at))
                    {
                        REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(prefab, at, Quaternion.LookRotation(-f));
                        return $"Placed Don't Touch Me {Vector3.Distance(at, me.transform.position):0.0} m away";
                    }
            return "No clear floor in front of you for Don't Touch Me";
        }

        // ------------------------------------------------------------------ pressing (host)

        static int presses;                  // this level's presses, on the host
        static int last = -1;                // and what the last one did: never the same twice running
        PhysGrabObject grab;
        PhotonView view;
        Transform button;
        readonly HashSet<PlayerAvatar> holding = new HashSet<PlayerAvatar>();
        float nextPress, buttonDown;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            button = transform.Find("Don't Touch Me Model/Button");
            var model = transform.Find("Don't Touch Me Model");
            real = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        // ------------------------------------------------------------------ the disguise (each player's own game)
        // Once you've seen the real box, the next time it's off your screen it looks like a small valuable from the
        // level, standing where the box stands, until it's pressed. Only the looks change: it's still the box (and
        // still worth nothing, so it never shows a price). Everyone who's seen it sees the same thing.

        Renderer[] real;
        GameObject disguise;
        bool seen, disguised, triedDisguise, fooled;
        float seenTimer;

        /// <summary>Whether it fools this player: every other player, so with two or more of you someone always sees the
        /// real box (players in the same order in every game, by their network id, and which half by this box's id).
        /// Alone, it's a coin flip per box.</summary>
        bool Fooled(PlayerAvatar me)
        {
            var ids = new List<int>();
            foreach (var p in SemiFunc.PlayerGetList()) if (p && p.photonView) ids.Add(p.photonView.ViewID);
            ids.Sort();
            int rank = me.photonView ? Mathf.Max(0, ids.IndexOf(me.photonView.ViewID)) : 0;
            int box = view ? Mathf.Abs(view.ViewID) : 0;
            return (rank + box) % 2 == 0;
        }

        void Disguise()
        {
            var me = PlayerAvatar.instance;
            var cam = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main;
            if (!me || !cam || !grab) return;
            bool onScreen = OnScreen(cam, out float dist);
            if (!seen)
            {
                if ((seenTimer -= Time.deltaTime) > 0f) return;
                seenTimer = 0.25f;
                if (onScreen && dist < 12f && Clear(cam, me)) { seen = true; fooled = Fooled(me); }
                return;
            }
            if (!fooled || disguised || onScreen || grab.playerGrabbing.Count > 0) return;
            if (!disguise && !triedDisguise) { triedDisguise = true; disguise = MakeDisguise(); }
            if (!disguise) return;
            Show(true);
        }

        void Show(bool fake)
        {
            disguised = fake;
            foreach (var r in real) if (r) r.enabled = !fake;
            if (disguise) disguise.SetActive(fake);
        }

        bool OnScreen(Camera cam, out float dist)
        {
            Vector3 c = grab.centerPoint;
            dist = Vector3.Distance(cam.transform.position, c);
            Vector3 vp = cam.WorldToViewportPoint(c);
            return vp.z > 0f && vp.x > -0.1f && vp.x < 1.1f && vp.y > -0.1f && vp.y < 1.1f;
        }

        bool Clear(Camera cam, PlayerAvatar me)
        {
            Vector3 from = cam.transform.position, d = grab.centerPoint - from;
            foreach (var hit in Physics.RaycastAll(from, d, d.magnitude, SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(me.transform)) continue;
                return false;
            }
            return true;
        }

        /// <summary>A copy of the looks of a small valuable in this level, about the box's size, its bottom on the box's
        /// bottom. The same pick in every game: the candidates sorted by name, chosen by this box's network id.</summary>
        GameObject MakeDisguise()
        {
            var picks = new List<(string name, ValuableObject v, Bounds b)>();
            foreach (var v in Object.FindObjectsByType<ValuableObject>(FindObjectsSortMode.None))
            {
                if (!v || !v.gameObject.activeInHierarchy) continue;
                if (!Measure(v.transform, out var b)) continue;
                float wide = Mathf.Max(b.size.x, b.size.z), tall = b.size.y;
                // close to the box (0.28 wide, 0.34 tall with its button): never much bigger, not tiny
                if (wide > BoxW * 1.5f || tall > (BoxH + ButtonH) * 1.5f || Mathf.Max(wide, tall) < 0.18f) continue;
                string name = v.name.Replace("(Clone)", "").Trim();
                if (!picks.Exists(x => x.name == name)) picks.Add((name, v, b));
            }
            if (picks.Count == 0) { Plugin.Log.LogInfo("Don't Touch Me: no small valuable near its size in this level to look like."); return null; }
            picks.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
            int id = view ? Mathf.Abs(view.ViewID) : 0;
            var (pickName, src, bounds) = picks[id % picks.Count];

            var holder = new GameObject("Don't Touch Me Disguise") { layer = gameObject.layer };
            holder.transform.SetParent(transform, false);
            var inner = new GameObject(pickName) { layer = gameObject.layer };
            inner.transform.SetParent(holder.transform, false);
            inner.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            var root = src.transform;
            foreach (var r in src.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!r.enabled || !mf || !mf.sharedMesh) continue;
                var g = new GameObject(r.name) { layer = gameObject.layer };
                g.transform.SetParent(inner.transform, false);
                g.transform.localPosition = root.InverseTransformPoint(r.transform.position);
                g.transform.localRotation = Quaternion.Inverse(root.rotation) * r.transform.rotation;
                var rs = root.lossyScale;
                g.transform.localScale = new Vector3(r.transform.lossyScale.x / rs.x, r.transform.lossyScale.y / rs.y, r.transform.lossyScale.z / rs.z);
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var copy = g.AddComponent<MeshRenderer>();
                copy.sharedMaterials = r.sharedMaterials;
                copy.shadowCastingMode = r.shadowCastingMode;
            }
            holder.SetActive(false);
            Plugin.Log.LogInfo($"Don't Touch Me: for players who've seen it, it looks like {pickName} ({picks.Count} to pick from).");
            return holder;
        }

        /// <summary>Its looks' extent, in its own space (unrotated).</summary>
        static bool Measure(Transform root, out Bounds b)
        {
            b = default; bool any = false;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!r.enabled || !mf || !mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = r.transform.TransformPoint(new Vector3(i % 2 == 0 ? mb.min.x : mb.max.x, (i / 2) % 2 == 0 ? mb.min.y : mb.max.y, i / 4 == 0 ? mb.min.z : mb.max.z));
                    var l = root.InverseTransformPoint(c);
                    if (!any) { b = new Bounds(l, Vector3.zero); any = true; } else b.Encapsulate(l);
                }
            }
            return any;
        }

        void Update()
        {
            Tell.Tick();
            if (SemiFunc.RunIsLevel()) Disguise();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, DisplayName);
            if (button) button.localPosition = Vector3.down * (0.03f * Mathf.Clamp01(buttonDown - Time.time) / 0.4f);

            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel() || !grab) return;
            // whoever has just taken hold of it presses it
            PlayerAvatar presser = null;
            foreach (var p in grab.playerGrabbing)
                if (p && p.playerAvatar && !holding.Contains(p.playerAvatar)) presser = p.playerAvatar;
            holding.Clear();
            foreach (var p in grab.playerGrabbing) if (p && p.playerAvatar) holding.Add(p.playerAvatar);
            if (!presser || Time.time < nextPress) return;
            nextPress = Time.time + 1.5f;

            presses++;
            var open = new List<Outcome>();
            for (int i = 0; i < Tier.Length; i++) if (presses >= Tier[i]) open.Add((Outcome)i);
            if (open.Count > 1) open.Remove((Outcome)last);
            var what = open[Random.Range(0, open.Count)];
            last = (int)what;
            Vector3[] points = what == Outcome.Blast ? BlastPoints() : new Vector3[0];
            int id = presser.photonView ? presser.photonView.ViewID : -1;
            Plugin.Log.LogInfo($"Don't Touch Me pressed ({presses}): {what}.");
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(PressRPC), RpcTarget.All, (int)what, id, points);
            else PressRPC((int)what, id, points);
        }

        /// <summary>Everywhere at once: on every player, every monster, and spots all round the level.</summary>
        static Vector3[] BlastPoints()
        {
            var pts = new List<Vector3>();
            foreach (var p in SemiFunc.PlayerGetList()) if (p && !p.isDisabled) pts.Add(p.transform.position + Vector3.up * 0.6f);
            if (EnemyDirector.instance && EnemyDirector.instance.enemiesSpawned != null)
                foreach (var e in EnemyDirector.instance.enemiesSpawned)
                    if (e && e.Enemy && e.Enemy.gameObject.activeInHierarchy) pts.Add(e.Enemy.transform.position + Vector3.up * 0.5f);
            var level = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (level != null && level.Count > 0)
                for (int i = 0; i < Plugin.DtmBlastSpots.Value; i++)
                {
                    var lp = level[Random.Range(0, level.Count)];
                    if (lp) pts.Add(lp.transform.position + Vector3.up * 0.5f);
                }
            return pts.ToArray();
        }

        // ------------------------------------------------------------------ what happens (everyone)

        [PunRPC]
        public void PressRPC(int outcome, int presserViewID, Vector3[] points)
        {
            buttonDown = Time.time + 0.4f;
            Assets.Play(Assets.LoadSound(PressSound), transform, 1f, 15f);
            if (disguised) Show(false);      // pressed: it's the box again (till you look away once more)
            // this player pressed it: in single player there's no one else; otherwise, by our own avatar's view
            var me = PlayerAvatar.instance;
            bool mine = me && (!SemiFunc.IsMultiplayer() || (me.photonView && me.photonView.ViewID == presserViewID));
            var presser = mine ? me : SemiFunc.PlayerAvatarGetFromPhotonID(presserViewID);
            Plugin.Log.LogInfo($"Don't Touch Me: {(Outcome)outcome} (pressed by {(mine ? "this player" : presser ? presser.playerName : "someone unknown")}).");
            switch ((Outcome)outcome)
            {
                case Outcome.Crack:
                    if (mine) { Overlay.Crack(); Assets.Play(Assets.LoadSound(CrackSound), CameraT, 1f, 5f); Tell.Local("Oh no, don't do that."); }
                    break;
                case Outcome.Limbs:
                    if (presser) Limbs.Sever(presser);
                    if (mine) Tell.Local("Your arms come off.");
                    break;
                case Outcome.Die:
                    if (mine) { Tell.Local("We told you not to touch it."); presser.PlayerDeath(-1); }
                    break;
                case Outcome.Explode:
                    Boom(transform.position + Vector3.up * 0.2f, 1.2f);
                    break;
                case Outcome.Blast:
                    StartCoroutine(Blast(points));
                    break;
                case Outcome.Crash:
                    Overlay.Instance.StartCoroutine(Overlay.Crash());
                    break;
            }
        }

        static Transform CameraT { get { var c = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main; return c ? c.transform : null; } }

        IEnumerator Blast(Vector3[] points)
        {
            foreach (var p in points)
            {
                Boom(p, 1.2f);
                yield return new WaitForSeconds(0.04f);
            }
        }

        static ParticleScriptExplosion explosion;
        /// <summary>A grenade's blast, from the game's own grenade.</summary>
        static void Boom(Vector3 at, float size)
        {
            if (!explosion)
            {
                ExplosionPreset preset = null;
                var g = Resources.Load<GameObject>("Items/Item Grenade Explosive");
                var src = g ? g.GetComponentInChildren<ParticleScriptExplosion>(true) : null;
                if (src) preset = src.explosionPreset;
                if (!preset) { var all = Resources.FindObjectsOfTypeAll<ExplosionPreset>(); if (all.Length > 0) preset = all[0]; }
                if (!preset) { Plugin.Log.LogWarning("Don't Touch Me: no explosion to borrow."); return; }
                var holder = new GameObject("LobCorpItems Explosions");
                Object.DontDestroyOnLoad(holder);
                explosion = holder.AddComponent<ParticleScriptExplosion>();
                explosion.explosionPreset = preset;
            }
            explosion.playerHitFullRuckusOverride = true;
            explosion.Spawn(at, size, Plugin.DtmBlastDamage.Value, 160, 4f);
        }

        // ------------------------------------------------------------------ the screen (each player's own)

        /// <summary>A layer over this player's whole screen: the crack (kept till the level ends) and the very end.</summary>
        internal class Overlay : MonoBehaviour
        {
            static Overlay instance;
            internal static Overlay Instance
            {
                get
                {
                    if (instance) return instance;
                    var g = new GameObject("LobCorpItems Screen");
                    Object.DontDestroyOnLoad(g);
                    var canvas = g.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 30000;
                    return instance = g.AddComponent<Overlay>();
                }
            }

            readonly List<RawImage> cracks = new List<RawImage>();
            RawImage crash;
            string crackLevel;

            RawImage Layer(string tex)
            {
                var g = new GameObject(tex);
                g.transform.SetParent(transform, false);
                var img = g.AddComponent<RawImage>();
                img.texture = Assets.LoadTexture(tex);
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                return img;
            }

            internal static void Crack()
            {
                // each one breaks it further: another crack over the last, turned and placed differently
                var o = Instance;
                if (o.crackLevel != LevelName) { foreach (var c in o.cracks) if (c) Object.Destroy(c.gameObject); o.cracks.Clear(); }
                var img = o.Layer(CrackTex);
                int n = o.cracks.Count;
                bool fx = Random.value < 0.5f, fy = n > 0 && Random.value < 0.5f;
                img.uvRect = new Rect(fx ? 1f : 0f, fy ? 1f : 0f, fx ? -1f : 1f, fy ? -1f : 1f);
                if (n > 0)
                {
                    img.rectTransform.localScale = Vector3.one * (1f + 0.25f * n);
                    img.rectTransform.anchoredPosition = new Vector2(Random.Range(-300f, 300f), Random.Range(-160f, 160f));
                    img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f));
                }
                o.cracks.Add(img);
                o.crackLevel = LevelName;
            }

            static string LevelName => RunManager.instance && RunManager.instance.levelCurrent ? RunManager.instance.levelCurrent.name + RunManager.instance.levelsCompleted : "";

            void Update()
            {
                // the crack lasts the level
                if (cracks.Count > 0 && (!SemiFunc.RunIsLevel() || LevelName != crackLevel)) { foreach (var c in cracks) if (c) Object.Destroy(c.gameObject); cracks.Clear(); }
            }

            /// <summary>Everything stops: the picture freezes where it is, tears and stutters; then the end.</summary>
            internal static IEnumerator Crash()
            {
                var o = Instance;
                Assets.Play(Assets.LoadSound(CrashSound), CameraT, 1f, 5f);
                // the very picture on the screen, held: in strips, so it can tear
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                const int Strips = 14;
                var strips = new RawImage[Strips];
                for (int i = 0; i < Strips; i++)
                {
                    var g = new GameObject("Frozen " + i);
                    g.transform.SetParent(o.transform, false);
                    var img = strips[i] = g.AddComponent<RawImage>();
                    img.texture = shot; img.raycastTarget = false;
                    var rt = img.rectTransform;
                    rt.anchorMin = new Vector2(0f, i / (float)Strips); rt.anchorMax = new Vector2(1f, (i + 1) / (float)Strips);
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                    img.uvRect = new Rect(0f, i / (float)Strips, 1f, 1f / Strips);
                }
                foreach (var c in o.cracks) if (c) c.transform.SetAsLastSibling();    // the cracks stay over it
                Time.timeScale = 0f;
                if (PlayerController.instance) PlayerController.instance.InputDisable(10f);
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - t0 < 2.7f)
                {
                    // now and then the picture tears: bands slip sideways, and snap back
                    bool tear = Random.value < 0.35f;
                    for (int i = 0; i < Strips; i++)
                    {
                        float slip = tear && Random.value < 0.4f ? Random.Range(-0.08f, 0.08f) : 0f;
                        strips[i].uvRect = new Rect(slip, i / (float)Strips, 1f, 1f / Strips);
                    }
                    yield return new WaitForSecondsRealtime(Random.Range(0.04f, 0.16f));
                }
                AudioListener.pause = true;                                       // and then, nothing
                if (!o.crash) o.crash = o.Layer(CrashTex);
                o.crash.transform.SetAsLastSibling();
                o.crash.enabled = true;
                yield return new WaitForSecondsRealtime(3.5f);
                if (SemiFunc.IsMasterClientOrSingleplayer())
                {
                    Plugin.Log.LogInfo("Don't Touch Me: the host's game closes.");
                    Application.Quit();
                    yield break;
                }
                foreach (var st in strips) if (st) Object.Destroy(st.gameObject);
                Object.Destroy(shot);
                Time.timeScale = 1f;
                // everyone else: the host is gone, the game takes them back to the menu
                yield return new WaitForSecondsRealtime(4f);
                AudioListener.pause = false;
                o.crash.enabled = false;
            }
        }
    }
}
