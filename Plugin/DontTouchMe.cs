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
    /// outcomes its count has reached.
    ///   1st press on:  the presser's screen cracks, for the rest of the level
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
        enum Outcome { Crack, Die, Explode, Blast, Crash }
        static readonly int[] Tier = { 1, 2, 2, 3, 4 };            // the press an outcome becomes possible on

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
            presses = 0;
            if (prefab == null || !SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            if (Random.value >= Plugin.DtmChance.Value) return;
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
        }

        // ------------------------------------------------------------------ pressing (host)

        static int presses;                  // this level's presses, on the host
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
        }

        void Update()
        {
            Tell.Tick();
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
            var what = open[Random.Range(0, open.Count)];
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
            var presser = SemiFunc.PlayerAvatarGetFromPhotonID(presserViewID);
            bool mine = presser && presser == PlayerAvatar.instance;
            switch ((Outcome)outcome)
            {
                case Outcome.Crack:
                    if (mine) { Overlay.Crack(); Assets.Play(Assets.LoadSound(CrackSound), CameraT, 1f, 5f); Tell.Local("Oh no, don't do that."); }
                    break;
                case Outcome.Die:
                    if (mine && presser.playerHealth) { Tell.Local("We told you not to touch it."); presser.playerHealth.Hurt(999, false); }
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

            RawImage crack, crash;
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
                var o = Instance;
                if (!o.crack) o.crack = o.Layer(CrackTex);
                o.crack.enabled = true;
                o.crack.uvRect = new Rect(Random.value < 0.5f ? 0f : 1f, 0f, Random.value < 0.5f ? 1f : -1f, 1f);   // a different break
                o.crackLevel = LevelName;
            }

            static string LevelName => RunManager.instance && RunManager.instance.levelCurrent ? RunManager.instance.levelCurrent.name + RunManager.instance.levelsCompleted : "";

            void Update()
            {
                // the crack lasts the level
                if (crack && crack.enabled && (!SemiFunc.RunIsLevel() || LevelName != crackLevel)) crack.enabled = false;
            }

            /// <summary>Everything stops; the picture tears and stutters; then the end.</summary>
            internal static IEnumerator Crash()
            {
                var o = Instance;
                Tell.Local("Oh, please, no.");
                Assets.Play(Assets.LoadSound(CrashSound), CameraT, 1f, 5f);
                float t0 = Time.time;
                while (Time.time - t0 < 2.7f)
                {
                    if (PlayerController.instance) PlayerController.instance.InputDisable(0.3f);
                    if (CameraGlitch.Instance && Random.value < 0.25f) CameraGlitch.Instance.PlayLong();
                    Time.timeScale = Random.value < 0.3f ? 0.05f : 1f;          // the picture catches, again and again
                    yield return new WaitForSecondsRealtime(0.06f);
                }
                Time.timeScale = 1f;
                AudioListener.pause = true;                                       // and then, nothing
                if (!o.crash) o.crash = o.Layer(CrashTex);
                o.crash.enabled = true;
                yield return new WaitForSecondsRealtime(3.5f);
                if (SemiFunc.IsMasterClientOrSingleplayer())
                {
                    Plugin.Log.LogInfo("Don't Touch Me: the host's game closes.");
                    Application.Quit();
                    yield break;
                }
                // everyone else: the host is gone, the game takes them back to the menu
                yield return new WaitForSecondsRealtime(4f);
                AudioListener.pause = false;
                o.crash.enabled = false;
            }
        }
    }
}
