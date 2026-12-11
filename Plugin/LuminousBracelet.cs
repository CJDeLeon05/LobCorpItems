using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

namespace LobCorpItems
{
    /// <summary>
    /// O-09-95, Luminous Bracelet: an open cuff of black metal with a turquoise stone that glows. Bought in the shop,
    /// shelved with the health packs. It's worn while it's in your inventory (in a level, not the shop), and shows round
    /// the wearer's left wrist. Its Lob Corp rules (HealthBracelet in the game's code), with REPO's 100 HP:
    ///   worn:                 max health +15 (the game's Fortitude +15), and 2.4 health back every 3 s
    ///   taken off while hurt: the wearer dies (out of the inventory, into your hand or anywhere else)
    ///   after 15 s worn, a full 60 s at full health: the wearer dies of too much regeneration; a turquoise glow
    ///   closes in from the edges of their screen as that minute runs out
    /// Each wearer's own game heals them and judges them; every game shows it on the wearer's wrist.
    /// </summary>
    internal class LuminousBracelet : MonoBehaviour
    {
        internal const string PrefabName = "Item LuminousBracelet";
        internal const string DisplayName = "Luminous Bracelet";
        const string Mesh = "bracelet", GemMesh = "bracelet_gem", EquipSound = "bracelet_equip", HealSound = "bracelet_heal", DeathSound = "bracelet_death";
        const float RingR = 0.055f, BandH = 0.016f, InnerR = 0.052f;
        static readonly Color Glow = new Color(0.3f, 1f, 0.82f);

        static Material bandMat, gemMat;

        /// <summary>A shop item, on the small health pack (hold it, press [E]): its pack is taken out and the bracelet put in.</summary>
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
            var heal = go.GetComponent<ItemHealthPack>();
            if (heal)
            {
                if (heal.mesh) baseMat = heal.mesh.sharedMaterial;
                if (heal.propLight && heal.propLight.lightComponent) heal.propLight.lightComponent.enabled = false;
                Object.DestroyImmediate(heal);
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (!baseMat && r is MeshRenderer) baseMat = r.sharedMaterial; r.enabled = false; }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var main = ps.main; main.playOnAwake = false; }
            var toggle = go.GetComponent<ItemToggle>();       // nothing to use: it works from the inventory
            if (toggle) Object.DestroyImmediate(toggle);
            if (!go.GetComponent<ItemEquippable>()) Plugin.Log.LogWarning($"{DisplayName}: its base has no inventory slot support; it needs to go in the inventory.");

            bandMat = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadPalette(Mesh + "_albedo"), 0.6f);
            gemMat = GemMaterial();
            var model = Model(go.transform, go.layer);
            model.name = "Luminous Bracelet Model";
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = new Vector3(-RingR - 0.04f, 0.03f, 0f);
            light.type = LightType.Point; light.color = Glow; light.range = 1.4f; light.intensity = 0.9f; light.shadows = LightShadows.None;

            var size = new Vector3(2f * RingR + 0.03f, BandH + 0.01f, 2f * RingR + 0.006f);
            var box = go.transform.Find("Semi Box Collider");
            if (box)
            {
                box.localPosition = new Vector3(-0.004f, size.y * 0.5f, 0f);
                box.localRotation = Quaternion.identity;
                box.localScale = Vector3.Max(size, Vector3.one * 0.05f);
            }
            Loot.FrameIcon(go, new Bounds(new Vector3(0f, size.y * 0.5f, 0f), size), 35f);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "A bracelet that gives off a soft turquoise light. Keep it in your inventory and it heals every wound. It must only be worn by those in true need.";
            item.itemType = SemiFunc.itemType.healthPack;     // shelved with the health packs
            // one per run: once bought (the save keeps count) the shop never stocks it again
            item.maxAmountInShop = 1;
            item.maxAmount = Mathf.Max(item.maxAmount, 1);
            item.maxPurchase = true;
            item.maxPurchaseAmount = 1;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + DisplayName;
            value.valueMin = Plugin.BraceletPriceMin.Value / 4f;   // the shop shows four times the stored value
            value.valueMax = Mathf.Max(Plugin.BraceletPriceMin.Value, Plugin.BraceletPriceMax.Value) / 4f;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<LuminousBracelet>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
        }

        static Material GemMaterial()
        {
            var m = new Material(Shader.Find("Standard")) { name = DisplayName + " Stone" };
            m.color = Glow;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.85f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Glow * 1.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        /// <summary>The cuff and its stone, under `parent` (origin: the ring's middle, its axis up, the stone at -x).</summary>
        static GameObject Model(Transform parent, int layer)
        {
            var model = new GameObject("Bracelet") { layer = layer };
            model.transform.SetParent(parent, false);
            foreach (var (name, mesh, mat) in new[] { ("Cuff", Mesh, bandMat), ("Stone", GemMesh, gemMat) })
            {
                var g = new GameObject(name) { layer = layer };
                g.transform.SetParent(model.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return model;
        }

        // ------------------------------------------------------------------ the bracelet (everyone)

        PhysGrabObject grab;
        PhotonView view;
        ItemEquippable equip;
        PlayerAvatar shownOn;      // whose wrist it's drawn on, in this game

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            equip = GetComponent<ItemEquippable>();
            var nv = GetComponent<NotValuableObject>();
            if (nv) nv.hasHealth = false;
        }

        PlayerAvatar Owner => equip && equip.isEquipped ? equip.GetOwnerPlayerAvatar() : null;

        void Update()
        {
            Tell.Tick();
            var owner = Owner;
            if (owner && owner.deadSet) owner = null;
            // every game: on the wearer's wrist while it's in their inventory
            if (owner != shownOn)
            {
                OffWrist();
                shownOn = owner;
                if (owner)
                {
                    PutOnWrist(owner);
                    Assets.Play(Assets.LoadSound(EquipSound), owner.transform, 0.5f * Plugin.BraceletVolume.Value, 10f);
                }
            }
            Local(owner && owner.isLocal);
            Shine();
        }

        // ------------------------------------------------------------------ the wearer's own game

        float wornFor, healTimer, healOwed, fullFor, offFor;
        int warned;
        bool worn, gifted, wasWhole;

        void Local(bool inMine)
        {
            var me = PlayerAvatar.instance;
            var hp = me ? me.playerHealth : null;
            bool alive = me && hp && !me.deadSet && !me.isDisabled;
            bool active = inMine && alive && SemiFunc.RunIsLevel();

            if (active)
            {
                offFor = 0f;
                if (!worn)
                {
                    worn = true;
                    wornFor = 0f; healTimer = Plugin.BraceletHealSeconds.Value; healOwed = 0f; fullFor = 0f; warned = 0;
                    if (!gifted) { Gift(hp, Plugin.BraceletBonus.Value); gifted = true; }
                    Tell.Local("It heals every wound. Don't take it out of your inventory while you're hurt.", 5f);
                }
                Wearing(me, hp);
                wasWhole = hp.health >= hp.maxHealth;
                return;
            }
            if (!worn) return;
            Edge.Set(0f);
            // a moment's gap (the game moving it between slots) isn't taking it off
            if (alive && SemiFunc.RunIsLevel() && (offFor += Time.deltaTime) < 0.3f) return;
            worn = false;
            if (gifted && hp) { Gift(hp, -Plugin.BraceletBonus.Value); gifted = false; }
            // taken off (out of the inventory) in a level, alive, and hurt: it takes you
            if (alive && SemiFunc.RunIsLevel() && !wasWhole)
            {
                Tell.Local("It was taken off before the healing was done.", 5f);
                Kill(me);
            }
        }

        void Wearing(PlayerAvatar me, PlayerHealth hp)
        {
            float dt = Time.deltaTime;
            wornFor += dt;

            // it heals what's hurt, a little at a time
            if ((healTimer -= dt) <= 0f)
            {
                healTimer = Plugin.BraceletHealSeconds.Value;
                if (hp.health < hp.maxHealth)
                {
                    healOwed += Plugin.BraceletHealAmount.Value;
                    int n = Mathf.FloorToInt(healOwed);
                    if (n > 0)
                    {
                        healOwed -= n;
                        hp.Heal(n, false);
                        pulse = 1f;
                        Assets.Play(Assets.LoadSound(HealSound), me.transform, 0.18f * Plugin.BraceletVolume.Value, 6f);
                    }
                }
            }

            // and there must be something to heal
            bool full = hp.health >= hp.maxHealth;
            if (wornFor >= Plugin.BraceletGraceSeconds.Value && full) fullFor += dt; else { fullFor = 0f; warned = 0; }
            float greed = Mathf.Max(1f, Plugin.BraceletGreedSeconds.Value);
            Edge.Set(fullFor / greed);
            if (warned < 1 && fullFor > greed * 0.6f) { warned = 1; Tell.Local("The bracelet is warm. There's nothing left for it to heal.", 4f); }
            if (warned < 2 && fullFor > greed * 0.85f) { warned = 2; Tell.Local("It keeps healing. Your skin is crawling.", 4f); }
            if (fullFor >= greed)
            {
                Tell.Local("It shall not forgive greed.", 5f);
                Kill(me);
            }
        }

        /// <summary>Its gift goes on: more health, in the same proportion as before.</summary>
        static void Gift(PlayerHealth hp, int by)
        {
            float frac = hp.maxHealth > 0 ? hp.health / (float)hp.maxHealth : 1f;
            hp.maxHealth = Mathf.Max(1, hp.maxHealth + by);
            hp.health = Mathf.Clamp(Mathf.RoundToInt(hp.maxHealth * frac), 1, hp.maxHealth);
            if (StatsManager.instance) StatsManager.instance.SetPlayerHealth(SemiFunc.PlayerGetSteamID(hp.playerAvatar), hp.health, false);
            if (GameManager.Multiplayer() && hp.photonView) hp.photonView.RPC("UpdateHealthRPC", RpcTarget.Others, hp.health, hp.maxHealth, false, false);
        }

        void Kill(PlayerAvatar me)
        {
            if (!me || me.deadSet) return;
            if (gifted && me.playerHealth) { Gift(me.playerHealth, -Plugin.BraceletBonus.Value); gifted = false; }
            worn = false; fullFor = 0f;
            Edge.Set(0f);
            if (me.photonView)
            {
                if (GameManager.Multiplayer() && view) view.RPC(nameof(DiedRPC), RpcTarget.All, me.photonView.ViewID);
                else DiedRPC(me.photonView.ViewID);
            }
            me.PlayerDeath(-1);
        }

        /// <summary>It killed its wearer: a flash of its light and Lob Corp's death.</summary>
        [PunRPC]
        public void DiedRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p) return;
            pulse = 4f;
            Assets.Play(Assets.LoadSound(DeathSound), p.transform, 0.8f * Plugin.BraceletVolume.Value, 20f);
            var flash = new GameObject("Luminous Bracelet Flash").AddComponent<Light>();
            flash.transform.position = p.transform.position + Vector3.up * 1f;
            flash.type = LightType.Point; flash.color = Glow; flash.range = 7f; flash.intensity = 6f;
            flash.gameObject.AddComponent<Fade>();
        }

        class Fade : MonoBehaviour
        {
            Light l; float t;
            void Start() => l = GetComponent<Light>();
            void Update() { t += Time.deltaTime; if (l) l.intensity = 6f * Mathf.Clamp01(1f - t / 1.2f); if (t > 1.2f) Destroy(gameObject); }
        }

        void OnDestroy()
        {
            // gone with the level (or the item): its gift goes with it, but nobody dies of that
            var me = PlayerAvatar.instance;
            if (gifted && me && me.playerHealth && !me.deadSet) Gift(me.playerHealth, -Plugin.BraceletBonus.Value);
            if (worn) Edge.Set(0f);
            OffWrist();
        }

        // ------------------------------------------------------------------ the warning: a glow from the screen's edges

        /// <summary>This player's screen: a turquoise glow at its edges while the bracelet has nothing left to heal,
        /// closing in and brightening as the minute runs out.</summary>
        internal class Edge : MonoBehaviour
        {
            static Edge instance;
            RawImage img;
            float want, shown;

            internal static void Set(float progress)
            {
                if (progress <= 0f && !instance) return;
                if (!instance)
                {
                    var g = new GameObject("LobCorpItems Bracelet Edge");
                    Object.DontDestroyOnLoad(g);
                    var canvas = g.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 29000;
                    instance = g.AddComponent<Edge>();
                    var ig = new GameObject("Glow");
                    ig.transform.SetParent(g.transform, false);
                    instance.img = ig.AddComponent<RawImage>();
                    instance.img.texture = Ring();
                    instance.img.raycastTarget = false;
                    var rt = instance.img.rectTransform;
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                }
                instance.want = Mathf.Clamp01(progress);
            }

            void Update()
            {
                if (!img) return;
                shown = Mathf.MoveTowards(shown, want, Time.deltaTime * (want > shown ? 0.5f : 3f));
                img.enabled = shown > 0.001f;
                if (!img.enabled) return;
                // from a thin rim at the start to a third of the way in at the end; faster, harder pulsing near the end
                img.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, shown);
                float beat = Mathf.Sin(Time.time * Mathf.Lerp(2f, 12f, shown)) * Mathf.Lerp(0.05f, 0.2f, shown);
                var c = Glow; c.a = Mathf.Clamp01(Mathf.Lerp(0.45f, 0.9f, shown) + beat);
                img.color = c;
            }

            /// <summary>Clear in the middle, solid at the edges (an ellipse stretched to the screen).</summary>
            static Texture2D Ring()
            {
                const int S = 256;
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Bracelet Edge" };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (S - 1f) * 2f - 1f, v = y / (S - 1f) * 2f - 1f;
                        float r = Mathf.Max(Mathf.Sqrt(u * u + v * v) / 1.25f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)));
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, r));
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                t.SetPixels32(px); t.Apply();
                return t;
            }
        }

        // ------------------------------------------------------------------ on the wrist (every player's game)

        GameObject cuff;
        Light cuffGlow;
        Renderer armRef;
        Material cuffGem;
        float pulse;

        /// <summary>Round the end of the left arm, sized to it, the stone looking out from the body.</summary>
        void PutOnWrist(PlayerAvatar p)
        {
            OffWrist();
            var cos = p.playerCosmetics;
            var slot = cos && cos.cosmeticParents != null ? cos.cosmeticParents.Find(x => x.cosmeticType == SemiFunc.CosmeticType.ArmLeft) : null;
            var meshSlot = cos && cos.cosmeticParents != null ? cos.cosmeticParents.Find(x => x.cosmeticType == SemiFunc.CosmeticType.ArmLeftMesh) : null;
            Transform anchor = slot != null && slot.parent ? slot.parent : meshSlot != null ? meshSlot.parent : null;
            if (!anchor) { Plugin.Log.LogWarning($"Luminous Bracelet: {p.name} has no left arm to wear it on."); return; }
            var meshes = new List<Renderer>();
            foreach (var cp in new[] { meshSlot, slot })
                if (cp?.baseMeshes != null && meshes.Count == 0)
                    foreach (var t in cp.baseMeshes) if (t) meshes.AddRange(t.GetComponentsInChildren<Renderer>(true));
            meshes.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer));

            // the arm's extent, in the anchor's own space
            Bounds b = new Bounds(Vector3.zero, Vector3.one * 0.08f); bool any = false;
            foreach (var r in meshes)
            {
                Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!m) continue;
                var mb = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = r.transform.TransformPoint(new Vector3(i % 2 == 0 ? mb.min.x : mb.max.x, (i / 2) % 2 == 0 ? mb.min.y : mb.max.y, i / 4 == 0 ? mb.min.z : mb.max.z));
                    var l = anchor.InverseTransformPoint(c);
                    if (!any) { b = new Bounds(l, Vector3.zero); any = true; } else b.Encapsulate(l);
                }
            }
            // its length runs along its longest side; the wrist is the end of it farther from the shoulder (the anchor)
            var s = b.size;
            int ax = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            Vector3 along = ax == 0 ? Vector3.right : ax == 1 ? Vector3.up : Vector3.forward;
            float lo = Vector3.Dot(b.min, along), hi = Vector3.Dot(b.max, along);
            if (Mathf.Abs(lo) > Mathf.Abs(hi)) { along = -along; (lo, hi) = (-hi, -lo); }
            float thick = 0f;
            for (int k = 0; k < 3; k++) if (k != ax) thick = Mathf.Max(thick, s[k]);
            Vector3 wrist = b.center - along * Vector3.Dot(b.center, along) + along * Mathf.Lerp(lo, hi, 0.78f);
            float scale = Mathf.Clamp(thick * 0.5f * 1.12f / InnerR, 0.25f, 4f);

            // the stone looks away from the body
            var body = p.playerAvatarVisuals ? p.playerAvatarVisuals.transform : p.transform;
            Vector3 outw = anchor.InverseTransformDirection(-body.right);
            outw = Vector3.ProjectOnPlane(outw, along);
            if (outw.sqrMagnitude < 1e-4f) outw = Vector3.ProjectOnPlane(Vector3.forward, along);
            outw.Normalize();

            cuff = new GameObject("Luminous Bracelet (worn)");
            cuff.transform.SetParent(anchor, false);
            var model = Model(cuff.transform, anchor.gameObject.layer);
            // model: axis up (+y), stone at -x
            model.transform.localPosition = new Vector3(0f, -BandH / 2f, 0f);
            cuff.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(-outw, along), along);     // +y along the arm, -x out
            cuff.transform.localPosition = wrist;
            cuff.transform.localScale = Vector3.one * scale;
            var gemR = model.transform.Find("Stone")?.GetComponent<MeshRenderer>();
            if (gemR) { cuffGem = new Material(gemMat); gemR.sharedMaterial = cuffGem; }
            armRef = meshes.Count > 0 ? meshes[0] : null;

            cuffGlow = new GameObject("Glow").AddComponent<Light>();
            cuffGlow.transform.SetParent(anchor, false);
            cuffGlow.transform.localPosition = wrist + outw * 0.08f;
            cuffGlow.type = LightType.Point; cuffGlow.color = Glow; cuffGlow.range = 1.5f; cuffGlow.intensity = 0.8f; cuffGlow.shadows = LightShadows.None;
            Plugin.Log.LogInfo($"Luminous Bracelet on {p.name}: anchor \"{anchor.name}\", arm [{string.Join(", ", meshes.ConvertAll(r => r.name))}] {s}, wrist {wrist}, scale {scale:F2}.");
            Show();
        }

        void OffWrist()
        {
            if (cuff) Destroy(cuff);
            if (cuffGlow) Destroy(cuffGlow.gameObject);
            if (cuffGem) Destroy(cuffGem);
            cuff = null; cuffGlow = null; cuffGem = null; armRef = null;
        }

        void LateUpdate() { if (shownOn) Show(); }

        /// <summary>Seen as the arm is: hidden when the game hides it, shadow-only when the arm is (your own, in first person).</summary>
        void Show()
        {
            if (!cuff) return;
            bool show = !armRef || (armRef.enabled && armRef.gameObject.activeInHierarchy);
            if (cuff.activeSelf != show) cuff.SetActive(show);
            if (!show || !armRef) return;
            foreach (var r in cuff.GetComponentsInChildren<MeshRenderer>())
            {
                r.gameObject.layer = armRef.gameObject.layer;
                if (r.shadowCastingMode != armRef.shadowCastingMode) r.shadowCastingMode = armRef.shadowCastingMode;
            }
        }

        /// <summary>It brightens as it heals, and the longer it has nothing to heal, the brighter it burns.</summary>
        void Shine()
        {
            pulse = Mathf.MoveTowards(pulse, 0f, Time.deltaTime * 1.5f);
            float greed = worn ? Mathf.Clamp01(fullFor / Mathf.Max(1f, Plugin.BraceletGreedSeconds.Value)) : 0f;
            float k = 1f + pulse + greed * 2.5f + (greed > 0.6f ? 0.6f * Mathf.Sin(Time.time * (6f + greed * 10f)) : 0f);
            if (cuffGem) cuffGem.SetColor("_EmissionColor", Glow * 1.6f * k);
            if (cuffGlow) cuffGlow.intensity = 0.8f * k;
        }
    }
}
