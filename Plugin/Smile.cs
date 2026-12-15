using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Smile, the Mountain of Smiling Bodies' E.G.O. weapon (Lobotomy Corporation). A shop item built on REPO's own
    /// sledgehammer: a lump of fused black bodies with pale faces and a giant mouth. When its mouth touches a monster's
    /// orb or a dead player's head, the mouth opens and eats it: the orb is gone (and its money with it), the head is gone
    /// (so that player can't be revived this level). Every meal heals whoever holds it 20 and gives them a real strength upgrade, as the
    /// shop's, and the hammer +20 damage for the rest of the run. The model is built from Lob Corp's weapon sprite
    /// (MouthHammer, shut, with the mouth's half-open and open poses it eases between); the sounds are Lob Corp's: the weapon's hit (Weapons/hammer) and the Mountain growing (Danggo_LevelUp with Voice1 or Voice2, at random, as Lob Corp plays it).
    /// </summary>
    internal class Smile : MonoBehaviour
    {
        internal const string PrefabName = "Item Smile";
        internal const string DisplayName = "Smile";
        const float Scale = 1.1f;                      // the model is 1.5 m; this makes it about 1.65
        const int HealPerMeal = 20;                    // health each meal gives whoever holds it
        const float OpenFor = 0.6f;                    // the mouth stays open this long after a meal
        const float Smell = 0.9f;                      // an orb or a dead head this close to the mouth opens it
        const float Bite = 0.35f;                      // and this close (past the head's own size) it's eaten

        static Mesh shut;
        // the mouth's poses: the points that move, and where each sits half open and open (the shut ones are shut's)
        static int[] moving;
        static Vector3[] halfPos, halfNrm, openPos, openNrm;
        static Bounds headLocal;                       // the head, in the item's space
        // meals each hammer has had this run, by its instance name: one of the game's own save dictionaries, so the save
        // keeps it and a new run (StatsManager.ResetAllStats) empties it, like the strength upgrades the meals gave
        const string MealsKey = "lobcorpSmileMeals";
        internal static void EnsureSaved()
        {
            var s = StatsManager.instance;
            if (s && !s.dictionaryOfDictionaries.ContainsKey(MealsKey)) s.dictionaryOfDictionaries.Add(MealsKey, new Dictionary<string, int>());
        }
        static Dictionary<string, int> meals
        {
            get
            {
                var s = StatsManager.instance;
                if (!s) return new Dictionary<string, int>();
                EnsureSaved();
                return s.dictionaryOfDictionaries[MealsKey];
            }
        }

        internal static void BuildAndRegister()
        {
            string basePath = "Items/Item Melee Sledge Hammer";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) { basePath = "Items/Item Melee Sledgehammer"; basePrefab = Resources.Load<GameObject>(basePath); }
            if (!basePrefab) throw new System.Exception("REPO's sledgehammer not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            var baseMat = healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            shut = Assets.LoadMesh("smile");
            LoadPoses();
            var albedo = Assets.LoadTexture("smile_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.3f);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            Object.DontDestroyOnLoad(mat);
            Vector3 butt = healthy ? healthy.localPosition : new Vector3(0f, -0.556f, 0f);
            foreach (var t in new[] { healthy, broken })
            {
                if (!t) continue;
                t.localPosition = butt; t.localRotation = Quaternion.identity; t.localScale = Vector3.one * Scale;
                t.GetComponent<MeshFilter>().sharedMesh = shut;
                t.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            // the head: every vertex out past the pole's thickness
            var hb = new Bounds(); bool any = false;
            foreach (var v in shut.vertices)
            {
                if (Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)) < 0.07f) continue;
                var p = butt + v * Scale;
                if (!any) { hb = new Bounds(p, Vector3.zero); any = true; } else hb.Encapsulate(p);
            }
            headLocal = hb;
            var all = shut.bounds; all = new Bounds(butt + all.center * Scale, all.size * Scale);

            var box = go.transform.Find("Semi Box Collider (1)");
            if (box) { box.localPosition = hb.center; box.localRotation = Quaternion.identity; box.localScale = hb.size * 0.8f; }
            var cap = go.transform.Find("Semi Capsule Collider");
            if (cap) { float len = hb.min.y - butt.y; cap.localPosition = new Vector3(0f, butt.y + len / 2f, 0f); cap.localScale = new Vector3(0.07f, len / 2f, 0.07f); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = all.center; cube.localScale = new Vector3(Mathf.Max(0.1f, all.size.x * 0.6f), all.size.y, Mathf.Max(0.1f, all.size.z * 0.4f)); }
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.position = go.transform.TransformPoint(hb.center); hurt.localScale = Vector3.one * Mathf.Max(hb.size.x, hb.size.y, hb.size.z) * 1.05f; }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, hb.center.y, 0f);
            foreach (var n in new[] { "Particles", "Particle Swing" }) { var t = go.transform.Find(n); if (t) t.localPosition = new Vector3(0f, hb.center.y, 0f); }
            Loot.FrameIcon(go, all);

            foreach (var hc in go.GetComponentsInChildren<HurtCollider>(true)) if (hc.enemyDamage > 0) hc.enemyDamage = Mathf.Max(0, Plugin.SmileDamage.Value);
            var melee = go.GetComponent<ItemMelee>();
            var battery = go.GetComponent<ItemBattery>();
            if (battery) battery.batteryBars = Loot.HitBars(melee);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Mountain of Smiling Bodies. Upon striking with the weapon, the monstrous mouth opens wide to devour the target, its hunger insatiable.";
            item.maxAmountInShop = 1;
            // priced against the sword, like Mimicry (the sledgehammer's own price is only a base for its model)
            var sword = Resources.Load<GameObject>("Items/Item Melee Sword")?.GetComponent<ItemAttributes>()?.item;
            var priceBase = sword && sword.value ? sword.value : baseItem.value;
            var value = Object.Instantiate(priceBase);
            value.name = "Value - " + DisplayName;
            value.valueMin = priceBase.valueMin * Plugin.SmilePrice.Value;
            value.valueMax = priceBase.valueMax * Plugin.SmilePrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Smile>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Plugin.SmileDamage.Value} a hit, +{Plugin.SmileDamagePerMeal.Value} a meal, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.SmilePrice.Value}).");
        }

        static void LoadPoses()
        {
            var b = Assets.Bytes("smile_poses.bin");
            if (Assets.Packed(b, "LCP1"))
            {
                int pm = System.BitConverter.ToInt32(b, 4);
                var u = Assets.Inflate(b); int q = 0;
                moving = new int[pm];
                for (int i = 0; i < pm; i++, q += 4) moving[i] = System.BitConverter.ToInt32(u, q);
                Vector3[] Pose(out Vector3[] nrm) { var lo = Assets.V3(u, q); var hi = Assets.V3(u, q + 12); q += 24; var pos = Assets.Unq(u, ref q, pm, lo, hi); nrm = Assets.Unn(u, ref q, pm); return pos; }
                halfPos = Pose(out halfNrm); openPos = Pose(out openNrm);
                return;
            }
            int m = System.BitConverter.ToInt32(b, 0), o = 8;
            moving = new int[m];
            for (int i = 0; i < m; i++, o += 4) moving[i] = System.BitConverter.ToInt32(b, o);
            Vector3[] Read() { var a = new Vector3[m]; for (int i = 0; i < m; i++, o += 12) a[i] = new Vector3(System.BitConverter.ToSingle(b, o), System.BitConverter.ToSingle(b, o + 4), System.BitConverter.ToSingle(b, o + 8)); return a; }
            halfPos = Read(); halfNrm = Read(); openPos = Read(); openNrm = Read();
        }

        /// <summary>A hit on a monster or a player (every game): Smile's own hit sound from Lob Corp.</summary>
        internal static void PlainHit(ItemMelee melee)
        {
            Assets.Play(Assets.LoadSound("smile_hit"), melee.transform, 0.9f * Plugin.SmileVolume.Value, 15f);
        }

        PhysGrabObject grab;
        PhotonView view;
        ItemAttributes attrs;
        MeshFilter face;
        HurtCollider[] hurts;
        float look, openUntil, smell, gape, shown = -1f;
        Mesh live;                                     // this hammer's own copy of the model, its mouth posed
        Vector3[] baseV, baseN, liveV, liveN;
        readonly List<EnemyValuable> orbs = new List<EnemyValuable>();
        float orbsAge = 99f;

        string Key => attrs && !string.IsNullOrEmpty(attrs.instanceName) ? attrs.instanceName : name;
        int Meals { get { meals.TryGetValue(Key, out int n); return n; } }

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            attrs = GetComponent<ItemAttributes>();
            var h = transform.Find("Mesh Healthy");
            face = h ? h.GetComponent<MeshFilter>() : null;
            if (face && moving != null)
            {
                live = Instantiate(shut); live.name = "Smile (mouth)"; live.MarkDynamic();
                baseV = shut.vertices; baseN = shut.normals; liveV = (Vector3[])baseV.Clone(); liveN = (Vector3[])baseN.Clone();
                face.sharedMesh = live;
            }
            // the colliders that hurt monsters (remembered now: with the damage set to 0 they'd no longer show it)
            var hs = new List<HurtCollider>();
            foreach (var hc in GetComponentsInChildren<HurtCollider>(true)) if (hc.enemyDamage > 0 || Plugin.SmileDamage.Value <= 0) hs.Add(hc);
            hurts = hs.ToArray();
            Damage();
        }

        void Damage()
        {
            int d = Mathf.Max(0, Plugin.SmileDamage.Value) + Meals * Mathf.Max(0, Plugin.SmileDamagePerMeal.Value);
            if (hurts != null) foreach (var hc in hurts) if (hc) hc.enemyDamage = d;
        }

        void Update()
        {
            // the mouth eases open (all the way for a meal, partway as food comes near) and shut again
            float want = Time.time < openUntil ? 1f : smell;
            gape = Mathf.MoveTowards(gape, want, Time.deltaTime * (want > gape ? 6f : 3f));
            Pose(gape * gape * (3f - 2f * gape));
            if (!SemiFunc.RunIsLevel()) return;
            look -= Time.deltaTime;
            if (look > 0f) return;
            look = 0.1f;
            var mouth = transform.TransformPoint(headLocal.center);
            float reach = headLocal.extents.magnitude * 0.75f;

            // monsters' orbs (the list is looked up once a second)
            orbsAge += 0.1f;
            if (orbsAge >= 1f) { orbsAge = 0f; orbs.Clear(); orbs.AddRange(Object.FindObjectsOfType<EnemyValuable>()); }
            // every game: the mouth opens when something to eat is near
            float near = 99f; smell = 0f;
            foreach (var orb in orbs) if (orb && !Dead(orb)) near = Mathf.Min(near, Vector3.Distance(orb.transform.position, mouth));
            foreach (var p in SemiFunc.PlayerGetList())
            {
                var head = p ? p.playerDeathHead : null;
                if (head && p.isDisabled && head.gameObject.activeInHierarchy) near = Mathf.Min(near, Vector3.Distance(head.transform.position, mouth));
            }
            smell = Mathf.Clamp01((reach + Smell - near) / Smell);  // from shut at the edge of smell to open at the lips

            // the host: whatever is at the mouth while it's held is eaten
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !grab || grab.playerGrabbing.Count == 0) return;
            foreach (var orb in orbs)
            {
                if (!orb || Vector3.Distance(orb.transform.position, mouth) > reach + Bite) continue;
                var hit = orb.GetComponent<PhysGrabObjectImpactDetector>();
                var body = orb.GetComponent<PhysGrabObject>();
                if (!hit || !body || body.dead) continue;      // already eaten: a held orb stays until it's let go
                hit.DestroyObject(false, true);
                if (!body.dead) continue;                      // only the call that killed it is a meal
                Ate(-1);
                return;
            }
            // dead players' heads
            foreach (var p in SemiFunc.PlayerGetList())
            {
                var head = p ? p.playerDeathHead : null;
                if (!head || !p.isDisabled || !head.gameObject.activeInHierarchy || !p.photonView) continue;
                if (Vector3.Distance(head.transform.position, mouth) > reach + Bite) continue;
                Ate(p.photonView.ViewID);
                return;
            }
        }

        static bool Dead(EnemyValuable orb) { var b = orb.GetComponent<PhysGrabObject>(); return b && b.dead; }

        /// <summary>The host: a meal. Tell everyone who held it and whose head it was (-1: an orb).</summary>
        void Ate(int headOf)
        {
            PlayerAvatar wielder = null;
            foreach (var g in grab.playerGrabbing) if (g && g.playerAvatar) { wielder = g.playerAvatar; break; }
            int who = wielder && wielder.photonView ? wielder.photonView.ViewID : -1;
            int total = Meals + 1;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AteRPC), RpcTarget.All, who, headOf, total);
            else AteRPC(who, headOf, total);
        }

        [PunRPC]
        public void AteRPC(int who, int headOf, int total)
        {
            meals[Key] = total;
            Damage();
            openUntil = Time.time + OpenFor;
            Assets.Play(Assets.LoadSound(Random.value < 0.5f ? "smile_eat1" : "smile_eat2"), transform, Plugin.SmileVolume.Value, 20f);   // as the Mountain grows: level-up and one of its two growls
            var victim = WhoIs(headOf);
            if (victim && victim.playerDeathHead)
            {
                // whoever is carrying the head lets go first (each game releases its own grab), then it's gone
                var held = victim.playerDeathHead.GetComponent<PhysGrabObject>();
                if (held && held.photonView)
                    foreach (var g in held.playerGrabbing.ToArray())
                        if (g && (!SemiFunc.IsMultiplayer() || g.photonView.IsMine)) g.ReleaseObject(held.photonView.ViewID);
                victim.playerDeathHead.gameObject.SetActive(false);
            }
            // a real strength upgrade, as the shop's: every game applies it (the save keeps it)
            var p = WhoIs(who);
            string id = p ? SemiFunc.PlayerGetSteamID(p) : null;
            if (id != null && PunManager.instance) PunManager.instance.UpgradePlayerGrabStrength(id, 1);
            // and a meal heals them (their own game heals its own player)
            if (p && p.playerHealth && (!SemiFunc.IsMultiplayer() || p.photonView.IsMine)) p.playerHealth.Heal(HealPerMeal, true);
        }

        /// <summary>Puts the mouth at t (0 shut, 1 open), between the half-open and open poses.</summary>
        void Pose(float t)
        {
            if (!live || Mathf.Abs(t - shown) < 0.004f) return;
            shown = t;
            for (int i = 0; i < moving.Length; i++)
            {
                int v = moving[i];
                if (t <= 0.5f) { float k = t * 2f; liveV[v] = Vector3.LerpUnclamped(baseV[v], halfPos[i], k); liveN[v] = Vector3.LerpUnclamped(baseN[v], halfNrm[i], k); }
                else { float k = t * 2f - 1f; liveV[v] = Vector3.LerpUnclamped(halfPos[i], openPos[i], k); liveN[v] = Vector3.LerpUnclamped(halfNrm[i], openNrm[i], k); }
            }
            live.vertices = liveV; live.normals = liveN;
            live.RecalculateBounds();
        }

        void OnDestroy() { if (live) Destroy(live); }

        static PlayerAvatar WhoIs(int viewId)
        {
            if (viewId < 0) return null;
            var v = PhotonView.Find(viewId);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }
    }
}
