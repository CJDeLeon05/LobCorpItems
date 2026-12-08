using System.Collections.Generic;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Two shop items that lend you something and won't be let go of lightly:
    ///   T-09-77 The Heart of Aspiration: more grip strength while it's in your inventory.
    ///   Notes from a Crazed Researcher:  more stamina while they're in your inventory.
    /// Each must be kept: let go of one (dropped, thrown, out of both hand and inventory) within 30 s of entering the
    /// level, or within 30 s of picking it up, and it kills you. Shelved with the tools.
    ///
    /// An item in the inventory is put away (it may stop updating), so one ticker checks them all: every game gives the
    /// strength boost to whoever has a heart in their inventory (the host's physics reads every player's grip), and each
    /// player's own game gives their stamina and judges their own letting go.
    /// </summary>
    internal class Aspiration : MonoBehaviour
    {
        internal enum Kind { Heart, Notes }

        internal const string HeartPrefab = "Item HeartOfAspiration", NotesPrefab = "Item CrazedResearcherNotes";
        internal const string HeartName = "The Heart of Aspiration", NotesName = "Notes from a Crazed Researcher";
        const string HeartMesh = "heart", ClumpMesh = "heart_clump", CoreMesh = "heart_core", NotesMesh = "notes";
        const string BeatSound = "heart_beat", PageSound = "notes_page", DeathSound = "bracelet_death";
        static readonly Color CoreGlow = new Color(1f, 0.16f, 0.14f);

        [SerializeField] internal Kind kind;     // serialized: each spawned copy must know if it is the heart or the notes

        // ------------------------------------------------------------------ building

        internal static void BuildAndRegister()
        {
            Build(Kind.Heart);
            Build(Kind.Notes);
            Ticker.Ensure();
        }

        static void Build(Kind kind)
        {
            bool heart = kind == Kind.Heart;
            string prefab = heart ? HeartPrefab : NotesPrefab, display = heart ? HeartName : NotesName;
            const string basePath = "Items/Item Health Pack Small";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(prefab).transform);
            go.name = prefab;
            if (!go.GetComponent<ItemEquippable>()) Plugin.Log.LogWarning($"{display}: its base has no inventory slot support; the boost needs it in the inventory.");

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
            var toggle = go.GetComponent<ItemToggle>();       // nothing to use: no [E] on its name
            if (toggle) Object.DestroyImmediate(toggle);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) { var main = ps.main; main.playOnAwake = false; }

            var model = new GameObject(display + " Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            Bounds bounds;
            if (heart)
            {
                // the core glows inside a dark clump, both seen through the heart's skin (the sprite): the core is solid,
                // then the clump is drawn over it, then the skin over both
                Part(model.transform, "Core", CoreMesh, CoreMaterial(display));
                Part(model.transform, "Clump", ClumpMesh, SeeThrough(display + " Clump", Assets.LoadPalette(ClumpMesh + "_albedo"), 0.8f, 3000, 0.1f));
                Part(model.transform, "Heart", HeartMesh, SeeThrough(display, Assets.LoadTexture(HeartMesh + "_albedo"), Plugin.HeartSkinOpacity.Value, 3001, 0.45f));
                var light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(model.transform, false);
                light.transform.localPosition = new Vector3(0f, -0.01f, -0.12f);     // in front of the wound (the model looks along -z)
                light.type = LightType.Point; light.color = CoreGlow; light.range = 1.2f; light.intensity = 0.6f; light.shadows = LightShadows.None;
                var m = Assets.LoadMesh(HeartMesh).bounds;
                bounds = m;
            }
            else
            {
                Part(model.transform, "Pad", NotesMesh, Assets.MakeMaterial(baseMat, display, Assets.LoadTexture(NotesMesh + "_albedo"), 0.1f));
                bounds = Assets.LoadMesh(NotesMesh).bounds;
            }

            var box = go.transform.Find("Semi Box Collider");
            if (box)
            {
                // the notes' flap stands up off the pad: the box is the pad alone
                var size = heart ? bounds.size : new Vector3(bounds.size.x, 0.025f, bounds.size.z);
                var centre = heart ? bounds.center : new Vector3(bounds.center.x, 0.0125f, bounds.center.z);
                box.localPosition = centre;
                box.localRotation = Quaternion.identity;
                box.localScale = Vector3.Max(size, Vector3.one * 0.05f);
            }
            Loot.FrameIcon(go, bounds, heart ? 0f : 40f);

            var item = Object.Instantiate(baseItem);
            item.name = prefab;
            item.itemName = display;
            item.itemNameLocalized = null;
            item.description = heart
                ? "A heart without an owner; it still beats. Keep it in your inventory and it lends you its strength. Never let it go too soon."
                : "Old notes in a mad researcher's hand. Keep them in your inventory and you'll never tire. Never put them down too soon.";
            // not a health pack: shelved with the tools (the type and size pick the shop's shelf; the health pack it's
            // built on only lends its grabbing, inventory slot and networking, as SCP-268 does)
            item.itemType = SemiFunc.itemType.tool;
            item.itemVolume = SemiFunc.itemVolume.small;
            var value = ScriptableObject.CreateInstance<Value>();
            value.name = "Value - " + display;
            int lo = heart ? Plugin.HeartPriceMin.Value : Plugin.NotesPriceMin.Value, hi = heart ? Plugin.HeartPriceMax.Value : Plugin.NotesPriceMax.Value;
            value.valueMin = lo / 4f;                          // the shop shows four times the stored value
            value.valueMax = Mathf.Max(lo, hi) / 4f;
            item.value = value;
            // one per run: once bought (the save keeps count) the shop never stocks it again
            item.maxAmountInShop = 1;
            item.maxAmount = Mathf.Max(item.maxAmount, 1);
            item.maxPurchase = true;
            item.maxPurchaseAmount = 1;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Aspiration>().kind = kind;
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
        }

        static void Part(Transform parent, string name, string mesh, Material mat)
        {
            var g = new GameObject(name) { layer = parent.gameObject.layer };
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Unity's Standard shader in Fade mode: lit, partly see-through.</summary>
        static Material SeeThrough(string name, Texture2D tex, float alpha, int queue, float smooth)
        {
            var m = new Material(Shader.Find("Standard")) { name = name, mainTexture = tex };
            m.color = new Color(1f, 1f, 1f, alpha);
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", 0f);
            m.renderQueue = queue;
            return m;
        }

        static Material CoreMaterial(string display)
        {
            var m = new Material(Shader.Find("Standard")) { name = display + " Core" };
            m.color = CoreGlow;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", CoreGlow * 3f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        // ------------------------------------------------------------------ the item (everyone)

        internal static readonly List<Aspiration> All = new List<Aspiration>();
        internal PhysGrabObject grab;
        internal ItemEquippable equip;
        Transform model, coreT;
        Material coreMat;
        Light glow;
        AudioSource beat;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            equip = GetComponent<ItemEquippable>();
            var nv = GetComponent<NotValuableObject>();
            if (nv) nv.hasHealth = false;
            model = transform.Find((kind == Kind.Heart ? HeartName : NotesName) + " Model");
            if (kind == Kind.Heart && model)
            {
                coreT = model.Find("Core");
                var r = coreT ? coreT.GetComponent<MeshRenderer>() : null;
                if (r) { coreMat = new Material(r.sharedMaterial); r.sharedMaterial = coreMat; }
                glow = model.GetComponentInChildren<Light>(true);
                beat = Assets.Loop(Assets.LoadSound(BeatSound), transform, 0.25f * Plugin.AspirationVolume.Value, 5f);
            }
            if (!All.Contains(this)) All.Add(this);
            Ticker.Ensure();
        }

        void OnDestroy()
        {
            All.Remove(this);
            Ticker.Forget(this);
            if (coreMat) Destroy(coreMat);
        }

        internal bool Equipped => equip && equip.isEquipped;
        internal PlayerAvatar Owner => Equipped ? equip.GetOwnerPlayerAvatar() : null;
        internal bool MineNow => (grab && grab.grabbedLocal) || (Equipped && Owner && Owner.isLocal);

        float phase;

        void Update()
        {
            Tell.Tick();
            if (kind != Kind.Heart || !model) return;
            // it beats; borrowed, twice as fast
            bool lent = (grab && grab.playerGrabbing.Count > 0) || Equipped;
            float rate = lent ? 2f : 1f;
            phase += Time.deltaTime * rate / 1.34f;
            float t = phase % 1f;
            float pump = Mathf.Exp(-Mathf.Pow((t - 0.05f) / 0.05f, 2f)) + 0.6f * Mathf.Exp(-Mathf.Pow((t - 0.22f) / 0.05f, 2f));
            model.localScale = Vector3.one * (1f + 0.05f * pump);
            if (coreMat) coreMat.SetColor("_EmissionColor", CoreGlow * (2.2f + 3f * pump));
            if (glow) glow.intensity = 0.4f + 0.7f * pump;
            if (beat) { beat.pitch = rate; beat.mute = Equipped; }
        }

        internal void Grabbed()
        {
            if (kind == Kind.Notes) Assets.Play(Assets.LoadSound(PageSound), transform, 0.7f * Plugin.AspirationVolume.Value, 8f);
        }

        internal static string Name(Kind k) => k == Kind.Heart ? HeartName : NotesName;

        internal static void Died(PlayerAvatar me, Kind k)
        {
            Assets.Play(Assets.LoadSound(DeathSound), me.transform, 0.8f * Plugin.AspirationVolume.Value, 20f);
        }

        // ------------------------------------------------------------------ the ticker: boosts and the 30 s rule

        internal class Ticker : MonoBehaviour
        {
            static Ticker instance;

            internal static void Ensure()
            {
                if (instance) return;
                var go = new GameObject("LobCorpItems Aspiration");
                Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                instance = go.AddComponent<Ticker>();
            }

            // grip given, per item, to whom
            static readonly Dictionary<Aspiration, PhysGrabber> strength = new Dictionary<Aspiration, PhysGrabber>();
            static float staminaGiven;
            // my own: since when I've had each one, and when I last had it
            static readonly Dictionary<Aspiration, float> mineSince = new Dictionary<Aspiration, float>();
            static readonly Dictionary<Aspiration, float> lastMine = new Dictionary<Aspiration, float>();
            static Object level;
            static float levelStart = -999f;

            internal static void Forget(Aspiration a)
            {
                if (strength.TryGetValue(a, out var g) && g) g.grabStrength -= Bonus;
                strength.Remove(a); mineSince.Remove(a); lastMine.Remove(a);
            }

            static float Bonus => 0.2f * Plugin.HeartStrength.Value;     // one strength upgrade = 0.2

            void Update()
            {
                // a new level: its clock starts when it's built
                var lg = LevelGenerator.Instance;
                if (lg != level && lg && lg.Generated) { level = lg; levelStart = Time.time; }

                All.RemoveAll(a => !a);
                float stamina = 0f;
                foreach (var a in All)
                {
                    var owner = a.Owner;
                    if (a.kind == Kind.Heart)
                    {
                        // every game: the heart's owner grips harder
                        var want = owner && !owner.deadSet ? owner.physGrabber : null;
                        strength.TryGetValue(a, out var had);
                        if (had != want)
                        {
                            if (had) had.grabStrength -= Bonus;
                            if (want) want.grabStrength += Bonus;
                            if (want) strength[a] = want; else strength.Remove(a);
                            if (want && owner.isLocal) Tell.Local("Its heartbeat runs into your arms.", 3f);
                        }
                    }
                    else if (owner && owner.isLocal && !owner.deadSet) stamina += Plugin.NotesStamina.Value;
                    Judge(a);
                }
                // my game: the notes keep me going
                var pc = PlayerController.instance;
                if (pc && !Mathf.Approximately(stamina, staminaGiven))
                {
                    pc.EnergyStart += stamina - staminaGiven;
                    if (stamina > staminaGiven) Tell.Local("Your thoughts race. You could run forever.", 3f);
                    pc.EnergyCurrent = Mathf.Min(pc.EnergyCurrent, pc.EnergyStart);
                    staminaGiven = stamina;
                }
                if (!pc) staminaGiven = 0f;    // a new level's controller starts without it
            }

            /// <summary>My own game: let one go too soon and it takes me.</summary>
            static void Judge(Aspiration a)
            {
                var me = PlayerAvatar.instance;
                if (!me || me.deadSet || me.isDisabled) { mineSince.Remove(a); lastMine.Remove(a); return; }
                bool mine = a.MineNow;
                float now = Time.time;
                if (mine)
                {
                    if (!mineSince.ContainsKey(a)) { mineSince[a] = now; if (a.grab && a.grab.grabbedLocal) a.Grabbed(); }
                    lastMine[a] = now;
                    if (a.grab && a.grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null && SemiFunc.RunIsLevel())
                    {
                        float limit_ = Plugin.AspirationSeconds.Value;
                        float left = Mathf.Max(limit_ - (now - mineSince[a]), limit_ - (now - levelStart));
                        if (left > 0f) ItemInfoUI.instance.ItemInfoText(null, $"{(a.kind == Kind.Heart ? HeartName : NotesName)} - Don't let go: {Mathf.CeilToInt(left)}");
                    }
                    return;
                }
                if (!lastMine.TryGetValue(a, out var last)) return;
                // a moment's gap (between hand and inventory) isn't letting go
                if (now - last < 0.75f) return;
                float since = mineSince.TryGetValue(a, out var s) ? s : last;
                mineSince.Remove(a); lastMine.Remove(a);
                if (!SemiFunc.RunIsLevel()) return;
                float limit = Plugin.AspirationSeconds.Value;
                bool early = last - since < limit || last - levelStart < limit;
                if (!early) return;
                Tell.Local(a.kind == Kind.Heart ? "Excessive aspiration brings about frenzy. Its beat stops yours." : "You put them down before your yearning for knowledge was fulfilled.", 5f);
                Died(me, a.kind);
                Plugin.Log.LogInfo($"{Name(a.kind)}: let go {last - since:0.0} s after taking it, {last - levelStart:0.0} s into the level; it kills.");
                me.PlayerDeath(-1);
            }
        }
    }
}
