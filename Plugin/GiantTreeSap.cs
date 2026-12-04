using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// T-09-80 Giant Tree Sap: a drop of red sap held in a gnarled branch. Bought in the shop, shelved with the health
    /// packs. Hold it and press [E] to drink: you're healed in full and keep healing for a minute. Its Lob Corp rules
    /// (BigTreeSap in the game's code): each drink from the same sap is likelier to be the one that takes root, 0%, 15%,
    /// 30%, 45%, then 60% at most, and back to 0% once it has; the one it takes swells 20 s later, panics for 2 s, and
    /// bursts, dying and hurting everyone near. The host keeps the count, rolls, and times the burst.
    /// </summary>
    internal class GiantTreeSap : MonoBehaviour
    {
        internal const string PrefabName = "Item GiantTreeSap";
        internal const string DisplayName = "Giant Tree Sap";
        const string Mesh = "sap", DrinkSound = "sap_drink", BurstSound = "sap_burst", Splat = "bald_glow";
        static readonly Color Green = new Color(0.45f, 0.85f, 0.25f);

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Health Pack Small";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            Material baseMat = null;
            var pack = go.GetComponent<ItemHealthPack>();
            if (pack)
            {
                if (pack.mesh) baseMat = pack.mesh.sharedMaterial;
                if (pack.propLight && pack.propLight.lightComponent) pack.propLight.lightComponent.enabled = false;
                Object.DestroyImmediate(pack);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial; r.enabled = false; }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var main = ps.main; main.playOnAwake = false; }

            var model = new GameObject(DisplayName + " Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadPalette(Mesh + "_albedo"), 0.75f);
            var bounds = Assets.LoadMesh(Mesh).bounds;
            var box = go.transform.Find("Semi Box Collider");
            if (box)
            {
                box.localPosition = bounds.center;
                box.localRotation = Quaternion.identity;
                box.localScale = Vector3.Max(bounds.size * 0.9f, Vector3.one * 0.05f);
            }
            Loot.FrameIcon(go, bounds);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "The sap of a nameless, gigantic tree on the edge of the world. Drink it and your wounds close. The tree simply reaps what it sows.";
            item.itemType = SemiFunc.itemType.healthPack;
            item.maxAmountInShop = 1;                         // one on the shelves at most
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + DisplayName;
            value.valueMin = Plugin.SapPriceMin.Value / 4f;
            value.valueMax = Mathf.Max(Plugin.SapPriceMin.Value, Plugin.SapPriceMax.Value) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<GiantTreeSap>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
        }

        PhysGrabObject grab;
        PhotonView view;
        ItemToggle toggle;
        int drinks = 1;          // Lob Corp's explodeLevel: the next drink's chance is (drinks - 1) * 15%

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            toggle = GetComponent<ItemToggle>();
            var nv = GetComponent<NotValuableObject>();
            if (nv) nv.hasHealth = false;
        }

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();
        static string hint;
        static string Hint => hint ??= DisplayName + " - " + "Drink <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Send(string rpc, params object[] args)
        {
            if (GameManager.Multiplayer() && view) { view.RPC(rpc, RpcTarget.All, args); return; }
            if (rpc == nameof(DrinkRPC)) DrinkRPC((int)args[0]); else BurstRPC((int)args[0], (Vector3)args[1]);
        }

        void Update()
        {
            Tell.Tick();
            if (!grab) return;
            if (grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!IsHost || !toggle || !toggle.toggleState) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(toggle.playerTogglePhotonID);
            toggle.ToggleItem(false);
            if (!p || p.isDisabled || p.deadSet || !p.photonView || !SemiFunc.RunIsLevel()) return;
            // the host rolls: is this the drink that takes root?
            int chance = Mathf.Min((drinks - 1) * Plugin.SapChanceStep.Value, Plugin.SapChanceMax.Value);
            bool takes = Random.Range(0, 100) < chance;
            Plugin.Log.LogInfo($"{DisplayName}: drink {drinks} by {p.name}, {chance}% chance; {(takes ? "it takes root" : "safe")}.");
            if (takes) { drinks = 0; Burster.Plant(p, this); }
            drinks++;
            Send(nameof(DrinkRPC), p.photonView.ViewID);
        }

        [PunRPC]
        public void DrinkRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p) return;
            Assets.Play(Assets.LoadSound(DrinkSound), p.transform, 0.8f * Plugin.SapVolume.Value, 10f);
            if (!p.isLocal || !p.playerHealth) return;
            var hp = p.playerHealth;
            hp.Heal(Mathf.Max(0, hp.maxHealth - hp.health), true);
            Regen.Start(Plugin.SapRegenSeconds.Value);
            Tell.Local("The sap is sweet. Your wounds close.", 4f);
        }

        /// <summary>Everyone: it burst in the player. Their own game kills them, the host hurts everyone near.</summary>
        [PunRPC]
        public void BurstRPC(int playerViewID, Vector3 at, PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            Effect(at);
            if (p && p.isLocal && !p.deadSet) { Regen.Stop(); p.PlayerDeath(-1); }
            if (!IsHost) return;
            foreach (var o in SemiFunc.PlayerGetList())
            {
                if (!o || o == p || o.deadSet || o.isDisabled || !o.playerHealth) continue;
                if (Vector3.Distance(o.transform.position, at) > Plugin.SapBurstRange.Value) continue;
                o.playerHealth.HurtOther(Plugin.SapBurstDamage.Value, Vector3.zero, false, -1);
            }
        }

        internal void Burst(PlayerAvatar p)
        {
            if (!p || !p.photonView) return;
            Send(nameof(BurstRPC), p.photonView.ViewID, p.transform.position + Vector3.up * 0.8f);
        }

        /// <summary>Green: a flash, a spray of sap, and its sound.</summary>
        static void Effect(Vector3 at)
        {
            var go = new GameObject("Giant Tree Sap Burst");
            go.transform.position = at;
            Assets.Play(Assets.LoadSound(BurstSound), go.transform, 1f * Plugin.SapVolume.Value, 30f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = Green; l.range = 9f; l.intensity = 7f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.3f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 7f); main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.75f, 0.2f, 1f), new Color(0.2f, 0.5f, 0.12f, 1f));
            main.gravityModifier = 1.2f; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 70) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = Fx.Mat(Splat);
            ps.Play();
            go.AddComponent<Fade>();
        }

        class Fade : MonoBehaviour
        {
            Light l; float t;
            void Start() => l = GetComponent<Light>();
            void Update() { t += Time.deltaTime; if (l) l.intensity = 7f * Mathf.Clamp01(1f - t / 1f); if (t > 3f) Destroy(gameObject); }
        }

        // ------------------------------------------------------------------ the drinker's own game: healing for a while

        class Regen : MonoBehaviour
        {
            static Regen instance;
            float left, tick, owed;

            internal static void Start(float seconds)
            {
                if (!instance)
                {
                    var go = new GameObject("LobCorpItems Sap Regen"); Object.DontDestroyOnLoad(go);
                    go.hideFlags = HideFlags.HideAndDontSave;
                    instance = go.AddComponent<Regen>();
                }
                instance.left = seconds; instance.tick = 1f;
            }

            internal static void Stop() { if (instance) instance.left = 0f; }

            void Update()
            {
                if (left <= 0f) return;
                var me = PlayerAvatar.instance;
                if (!me || me.deadSet || me.isDisabled || !me.playerHealth || !SemiFunc.RunIsLevel()) { left = 0f; return; }
                left -= Time.deltaTime;
                if ((tick -= Time.deltaTime) > 0f) return;
                tick = 1f;
                var hp = me.playerHealth;
                owed += Plugin.SapRegenPerSecond.Value;
                int n = Mathf.FloorToInt(owed);
                if (n > 0 && hp.health < hp.maxHealth) { owed -= n; hp.Heal(n, false); }
                else if (n > 0) owed -= n;
            }
        }

        // ------------------------------------------------------------------ the host: the sap that took root

        class Burster : MonoBehaviour
        {
            static Burster instance;
            class Seed { public PlayerAvatar p; public GiantTreeSap sap; public float at; public bool warned; }
            readonly List<Seed> seeds = new List<Seed>();

            internal static void Plant(PlayerAvatar p, GiantTreeSap sap)
            {
                if (!instance)
                {
                    var go = new GameObject("LobCorpItems Sap Burster"); Object.DontDestroyOnLoad(go);
                    go.hideFlags = HideFlags.HideAndDontSave;
                    instance = go.AddComponent<Burster>();
                }
                instance.seeds.Add(new Seed { p = p, sap = sap, at = Time.time + Plugin.SapBurstDelay.Value });
            }

            void Update()
            {
                for (int i = seeds.Count - 1; i >= 0; i--)
                {
                    var s = seeds[i];
                    // gone with the level, dead already, or the sap is gone (a new level): it doesn't happen
                    if (!s.p || s.p.deadSet || s.p.isDisabled || !s.sap || !SemiFunc.RunIsLevel()) { seeds.RemoveAt(i); continue; }
                    if (!s.warned && Time.time >= s.at - 2f) { s.warned = true; s.sap.Panic(s.p); }
                    if (Time.time < s.at) continue;
                    seeds.RemoveAt(i);
                    s.sap.Burst(s.p);
                }
            }
        }

        internal void Panic(PlayerAvatar p)
        {
            if (!p || !p.photonView) return;
            if (GameManager.Multiplayer() && view) view.RPC(nameof(PanicRPC), RpcTarget.All, p.photonView.ViewID);
            else PanicRPC(p.photonView.ViewID);
        }

        /// <summary>Two seconds before: the drinker swells and can't move.</summary>
        [PunRPC]
        public void PanicRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || !p.isLocal) return;
            if (PlayerController.instance) PlayerController.instance.InputDisable(2.5f);
            Tell.Local("Your skin swells. Something green pushes up from inside.", 3f);
        }
    }
}
