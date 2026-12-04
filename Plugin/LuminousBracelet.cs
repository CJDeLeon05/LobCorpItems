using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// O-09-95, Luminous Bracelet: an open cuff of black metal with a turquoise stone that glows. Bought in the shop,
    /// shelved with the health packs. Hold it and press [E] to put it on (not in the shop); it goes round the wearer's
    /// left wrist. Its Lob Corp rules (HealthBracelet in the game's code), with REPO's 100 HP:
    ///   worn:                 max health +15 (the game's Fortitude +15), and 2.4 health back every 3 s
    ///   taken off while hurt: the wearer dies
    ///   after 15 s worn, a full 60 s at full health: the wearer dies of too much regeneration
    /// The wearer takes it off by holding [E] with empty hands. Whoever wears it, their own game heals them and judges
    /// them; the host moves the bracelet with them and drops it where they die.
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
            item.description = "A bracelet that gives off a soft turquoise light. It heals every wound. It must only be worn by those in true need.";
            item.itemType = SemiFunc.itemType.healthPack;     // shelved with the health packs
            item.maxAmountInShop = 1;                         // one on the shelves at most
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
        ItemToggle toggle;
        Collider[] colliders;
        Renderer[] renderers;
        Light glow;
        Transform stone;
        PlayerAvatar wearer;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            toggle = GetComponent<ItemToggle>();
            var nv = GetComponent<NotValuableObject>();
            if (nv) nv.hasHealth = false;
            colliders = GetComponentsInChildren<Collider>(true);
            var model = transform.Find("Luminous Bracelet Model");
            renderers = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            glow = GetComponentInChildren<Light>(true);
            stone = model ? model.Find("Stone") : null;
        }

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();
        static string hint, offHint;
        static string Key => "<color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";
        static string Hint => hint ??= DisplayName + " - " + "Wear " + Key;
        static string OffHint => offHint ??= "Taking off the bracelet... " + Key;

        void Send(string rpc, params object[] args)
        {
            bool toHost = rpc == nameof(TakeOffAskRPC);
            if (GameManager.Multiplayer() && view) { view.RPC(rpc, toHost ? RpcTarget.MasterClient : RpcTarget.All, args); return; }
            switch (rpc)
            {
                case nameof(WearRPC): WearRPC((int)args[0]); break;
                case nameof(TakeOffAskRPC): TakeOffAskRPC(); break;
                case nameof(DiedRPC): DiedRPC(); break;
                default: TakeOffRPC(); break;
            }
        }

        void Update()
        {
            Tell.Tick();
            if (!grab) return;
            if (!wearer)
            {
                if (grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
                // [E] while holding it (the item's own use): the host puts it on whoever pressed
                if (IsHost && toggle && toggle.toggleState)
                {
                    var p = SemiFunc.PlayerAvatarGetFromPhotonID(toggle.playerTogglePhotonID);
                    toggle.ToggleItem(false);
                    if (p && !p.isDisabled && p.photonView && SemiFunc.RunIsLevel()) Send(nameof(WearRPC), p.photonView.ViewID);
                }
                return;
            }
            // Worn: nobody can grab it, nothing can break it.
            grab.OverrideGrabDisable(0.2f);
            grab.OverrideIndestructible(0.2f);
            if (grab.grabbedLocal && PhysGrabber.instance) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
            if (IsHost && (wearer.deadSet || wearer.isDisabled || !wearer.gameObject.activeInHierarchy)) TakeOff();
            if (wearer && wearer.isLocal) Wearing(wearer);
            Shine();
        }

        // ------------------------------------------------------------------ the wearer's own game

        float wornFor, healTimer, healOwed, fullFor, holdOff;
        int warned;

        void Wearing(PlayerAvatar me)
        {
            var hp = me.playerHealth;
            if (!hp || me.isDisabled || me.deadSet) return;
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
            float greed = Plugin.BraceletGreedSeconds.Value;
            if (warned < 1 && fullFor > greed * 0.6f) { warned = 1; Tell.Local("The bracelet is warm. There's nothing left for it to heal.", 4f); }
            if (warned < 2 && fullFor > greed * 0.85f) { warned = 2; Tell.Local("It keeps healing. Your skin is crawling.", 4f); }
            if (fullFor >= greed)
            {
                Tell.Local("It shall not forgive greed.", 5f);
                Kill(me);
                return;
            }

            // taking it off: hold [E], hands empty
            bool hands = PhysGrabber.instance && PhysGrabber.instance.grabbed;
            bool can = SemiFunc.RunIsLevel() && !hands && PlayerController.instance && PlayerController.instance.InputDisableTimer <= 0f;
            if (can && SemiFunc.InputHold(InputKey.Interact))
            {
                holdOff += dt;
                if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, OffHint);
                if (holdOff >= 1f) { holdOff = -999f; Remove(me); }
            }
            else if (!SemiFunc.InputHold(InputKey.Interact)) holdOff = 0f;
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

        void Remove(PlayerAvatar me)
        {
            var hp = me.playerHealth;
            bool whole = hp && hp.health >= hp.maxHealth;
            if (!whole)
            {
                Tell.Local("It was taken off before the healing was done.", 5f);
                Kill(me);
                return;
            }
            if (hp) Gift(hp, -Plugin.BraceletBonus.Value);
            gifted = false;
            Send(nameof(TakeOffAskRPC));
        }

        void Kill(PlayerAvatar me)
        {
            if (!me || me.deadSet) return;
            if (gifted && me.playerHealth) { Gift(me.playerHealth, -Plugin.BraceletBonus.Value); gifted = false; }
            Send(nameof(DiedRPC));
            me.PlayerDeath(-1);
        }

        bool gifted;

        // ------------------------------------------------------------------ host: on and off

        [PunRPC]
        public void TakeOffAskRPC(PhotonMessageInfo info = default)
        {
            if (!IsHost || !wearer) return;
            if (GameManager.Multiplayer() && (info.Sender == null || !wearer.photonView || wearer.photonView.Owner != info.Sender)) return;
            TakeOff();
        }

        void FixedUpdate()
        {
            // Host: the object itself rides along with the wearer, so it's there to drop when it comes off.
            if (!wearer || !IsHost || !grab || !grab.rb) return;
            if (wearer.deadSet || wearer.isDisabled) return;
            lastAt = wearer.transform.position;
            lastFacing = Flat(wearer.transform.forward);
            grab.OverrideKinematic(0.2f);
            grab.rb.MovePosition(wearer.transform.position + Vector3.up * 0.1f);
        }

        Vector3 lastAt, lastFacing = Vector3.forward;

        void TakeOff()
        {
            if (!wearer) return;
            Vector3 at = lastAt != Vector3.zero ? lastAt : wearer.transform.position;
            Send(nameof(TakeOffRPC));
            if (!grab || !grab.rb) return;
            grab.OverrideKinematic(0f);
            grab.rb.isKinematic = false;
            grab.Teleport(at + Vector3.up * 0.6f + lastFacing * 0.3f, Quaternion.LookRotation(lastFacing));
            grab.rb.linearVelocity = Vector3.up * 1f + lastFacing * 0.5f;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        // ------------------------------------------------------------------ everyone: on and off

        [PunRPC]
        public void WearRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || wearer) return;
            wearer = p; lastAt = Vector3.zero;
            foreach (var c in colliders) if (c) c.enabled = false;
            foreach (var r in renderers) if (r) r.enabled = false;
            if (glow) glow.enabled = false;
            Assets.Play(Assets.LoadSound(EquipSound), p.transform, 0.6f * Plugin.BraceletVolume.Value, 10f);
            if (p.isLocal)
            {
                if (PhysGrabber.instance && grab && grab.grabbedLocal) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
                wornFor = 0f; healTimer = Plugin.BraceletHealSeconds.Value; healOwed = 0f; fullFor = 0f; warned = 0; holdOff = 0f;
                if (p.playerHealth && !gifted) { Gift(p.playerHealth, Plugin.BraceletBonus.Value); gifted = true; }
                Tell.Local("It heals every wound. Hold " + Key + " with empty hands to take it off.", 5f);
            }
            PutOnWrist(p);
        }

        [PunRPC]
        public void TakeOffRPC(PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            if (!wearer) return;
            if (wearer.isLocal && gifted && wearer.playerHealth && !wearer.deadSet) { Gift(wearer.playerHealth, -Plugin.BraceletBonus.Value); gifted = false; }
            if (!wearer.deadSet) Assets.Play(Assets.LoadSound(EquipSound), wearer.transform, 0.5f * Plugin.BraceletVolume.Value, 10f);
            wearer = null;
            OffWrist();
            foreach (var c in colliders) if (c) c.enabled = true;
            foreach (var r in renderers) if (r) r.enabled = true;
            if (glow) glow.enabled = true;
            if (IsHost && grab) grab.OverrideKinematic(0f);
        }

        /// <summary>The wearer died of it: a flash of its light and Lob Corp's death.</summary>
        [PunRPC]
        public void DiedRPC(PhotonMessageInfo info = default)
        {
            if (!wearer) return;
            pulse = 4f;
            Assets.Play(Assets.LoadSound(DeathSound), wearer.transform, 0.8f * Plugin.BraceletVolume.Value, 20f);
            var flash = new GameObject("Luminous Bracelet Flash").AddComponent<Light>();
            flash.transform.position = wearer.transform.position + Vector3.up * 1f;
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
            if (wearer && wearer.isLocal && gifted && wearer.playerHealth && !wearer.deadSet) Gift(wearer.playerHealth, -Plugin.BraceletBonus.Value);
            OffWrist();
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

        void LateUpdate() { if (wearer) Show(); }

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
            float greed = wearer && wearer.isLocal ? Mathf.Clamp01(fullFor / Mathf.Max(1f, Plugin.BraceletGreedSeconds.Value)) : 0f;
            float k = 1f + pulse + greed * 2.5f + (greed > 0.6f ? 0.6f * Mathf.Sin(Time.time * (6f + greed * 10f)) : 0f);
            if (cuffGem) cuffGem.SetColor("_EmissionColor", Glow * 1.6f * k);
            if (cuffGlow) cuffGlow.intensity = 0.8f * k;
        }
    }
}
