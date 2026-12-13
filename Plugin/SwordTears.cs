using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// The Sword Sharpened with Tears, the Knight of Despair's E.G.O. weapon (Lobotomy Corporation). A shop item built
    /// on REPO's own sword: it swings like the sword, its charge lasts 1.5 times as long. [E] summons a copy of it beside
    /// the monster nearest your aim, at a random angle from level with its torso to 75 degrees down from above; the copy
    /// drives straight through it and stays stuck there. The model is our own, after Lob Corp's weapon sprite: a rapier
    /// whose knuckle guard is a constellation; the sounds are Lob Corp's.
    /// </summary>
    internal class SwordTears : MonoBehaviour
    {
        internal const string PrefabName = "Item Sword Sharpened with Tears";
        internal const string DisplayName = "The Sword Sharpened with Tears";
        const string Mesh = "swordtears";
        const float GripUp = 0.094f;               // the grip's middle sits this far above the mesh's origin (the pommel)
        const float UseFactor = 1.5f;              // its charge lasts this many times the sword's
        const float SpecialHits = 3f;              // [E] costs as much charge as this many hits
        const float Reach = 25f, AimCone = 30f, Stand = 2.0f, Hold = 0.35f, ThrustSpeed = 22f, PastCentre = 0.35f, StayMax = 30f;

        static Mesh mesh;
        static Material mat;

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Melee Sword";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            var healthy = go.transform.Find("Mesh Healthy");
            var broken = go.transform.Find("Mesh Broken");
            var baseMat = healthy ? healthy.GetComponent<MeshRenderer>().sharedMaterial : null;
            mesh = Assets.LoadMesh(Mesh);
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.45f);
            var glow = Assets.LoadTexture(Mesh + "_emission");
            if (mat.HasProperty("_EmissionTexture")) mat.SetTexture("_EmissionTexture", glow);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", glow);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.white);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            Object.DontDestroyOnLoad(mat);
            var dim = new Material(mat) { name = DisplayName + " (spent)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));
            if (dim.HasProperty("_EmissionColor")) dim.SetColor("_EmissionColor", Color.black);
            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = (grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f)) - new Vector3(0f, GripUp, 0f);
            foreach (var (t, m) in new[] { (healthy, mat), (broken, dim) })
            {
                if (!t) continue;
                t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            var b = mesh.bounds; b.center += at;
            var blade = go.transform.Find("Semi Box Collider");
            if (blade) { blade.localPosition = b.center; blade.localScale = new Vector3(Mathf.Max(0.04f, b.size.x), b.size.y, Mathf.Max(0.05f, b.size.z * 0.7f)); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(0.05f, b.size.y, 0.06f); }
            float stretch = b.max.y / 0.63f;              // the sword's blade ends about 0.63 up
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.localScale = Vector3.Scale(hurt.localScale, new Vector3(1f, stretch, 1f)); hurt.localPosition = Vector3.Scale(hurt.localPosition, new Vector3(1f, stretch, 1f)); }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, b.max.y * 0.85f, 0f);
            Loot.FrameIcon(go, b);

            // its hits: its damage; its charge lasts 1.5 times the sword's
            foreach (var hc in go.GetComponentsInChildren<HurtCollider>(true)) if (hc.enemyDamage > 0) hc.enemyDamage = Damage;
            var melee = go.GetComponent<ItemMelee>();
            if (melee) melee.durabilityDrainOnEnemiesAndPVP /= UseFactor;
            var battery = go.GetComponent<ItemBattery>();
            if (battery) battery.batteryBars = Loot.HitBars(melee);    // a bar a hit (up to 10 bars)

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Knight of Despair. A sword suitable for swift thrusts.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.SwordTearsPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.SwordTearsPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<SwordTears>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Damage} a hit and a copy, {(melee ? melee.durabilityDrainOnEnemiesAndPVP : 0f):0.#}% charge a hit, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.SwordTearsPrice.Value}).");
        }

        static int Damage => Mathf.Max(0, Plugin.SwordTearsDamage.Value);

        /// <summary>A hit on a monster or a player (every game): Despair Rodion's own hit sounds from Limbus Company.</summary>
        internal static void PlainHit(ItemMelee melee)
        {
            Assets.Play(Assets.LoadSound("tears_hit2"), melee.transform, 0.9f * Plugin.SwordTearsVolume.Value, 15f);
        }

        PhysGrabObject grab;
        PhotonView view;
        ItemBattery battery;
        ItemMelee melee;

        static string hint;
        static string Hint => hint ??= DisplayName + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        float SpecialCost => (melee ? melee.durabilityDrainOnEnemiesAndPVP : 5f / UseFactor) * SpecialHits;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
            melee = GetComponent<ItemMelee>();
            // knocks on walls and props: also 1.5 times as many as the sword's
            if (melee)
            {
                var f = Traverse.Create(melee).Field("durabilityDrain");
                f.SetValue(f.GetValue<float>() / UseFactor);
            }
        }

        void Update()
        {
            if (!grab || !grab.grabbedLocal) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!SemiFunc.InputDown(InputKey.Interact) || !SemiFunc.RunIsLevel()) return;
            var cam = Camera.main;
            if (!cam || !battery || battery.batteryLife < SpecialCost * 0.99f) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AskRPC), RpcTarget.MasterClient, cam.transform.position, cam.transform.forward);
            else AskRPC(cam.transform.position, cam.transform.forward);
        }

        /// <summary>The host: the monster nearest the wielder's aim that they can see; the copy's angle; off it goes.</summary>
        [PunRPC]
        public void AskRPC(Vector3 eye, Vector3 aim)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !EnemyDirector.instance) return;
            if (!battery || battery.batteryLife < SpecialCost * 0.99f) return;
            Enemy best = null; float bestAngle = AimCone;
            foreach (var ep in EnemyDirector.instance.enemiesSpawned)
            {
                var e = ep ? ep.Enemy : null;
                if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                var c = Centre(e);
                var to = c - eye; float d = to.magnitude;
                if (d > Reach || d < 0.1f) continue;
                float ang = Vector3.Angle(aim, to);
                if (ang >= bestAngle) continue;
                if (Physics.Raycast(eye, to / d, d - 0.6f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) continue;
                best = e; bestAngle = ang;
            }
            if (!best) return;
            var pv = best.GetComponent<PhotonView>();
            int id = pv ? pv.ViewID : -1;
            battery.batteryLife = Mathf.Max(0f, battery.batteryLife - SpecialCost);
            battery.TriggerSmallBatteryDeduction();
            // from level with the torso (0) to 75 degrees down from above, all round
            float elev = Random.Range(0f, 75f), around = Random.Range(0f, 360f);
            var dir = Quaternion.Euler(0f, around, 0f) * (Quaternion.Euler(elev, 0f, 0f) * Vector3.forward);   // the way the copy travels
            var centre = Centre(best);
            var from = centre - dir * Stand;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(CopyRPC), RpcTarget.All, id, from, dir);
            else CopyRPC(id, from, dir);
        }

        static Vector3 Centre(Enemy e) => e.CenterTransform ? e.CenterTransform.position : e.transform.position + Vector3.up;

        /// <summary>Everyone: the copy appears, drives through, and stays.</summary>
        [PunRPC]
        public void CopyRPC(int enemyId, Vector3 from, Vector3 dir)
        {
            var v = enemyId >= 0 ? PhotonView.Find(enemyId) : null;
            var e = v ? v.GetComponent<Enemy>() : null;
            var g = new GameObject("Sword Sharpened with Tears (copy)");
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            var c = g.AddComponent<Copy>();
            c.Begin(e, from, dir.normalized);
        }

        class Copy : MonoBehaviour
        {
            Enemy target; Vector3 dir, tipFrom; float t, travel; bool struck; Transform stuckTo; float stayed;
            float tipLen;
            Transform glow;
            static Mesh quad;
            static Texture2D glowTex;

            internal void Begin(Enemy e, Vector3 from, Vector3 d)
            {
                target = e; dir = d; tipFrom = from;
                tipLen = mesh ? mesh.bounds.max.y : 1.15f;
                transform.rotation = Quaternion.FromToRotation(Vector3.up, dir);
                Place(from);
                transform.localScale = Vector3.zero;
                Glow();
                var s = Assets.LoadSound("tears_summon"); if (s) Assets.PlayAt(s, from, 0.8f * Plugin.SwordTearsVolume.Value, 20f);
            }

            /// <summary>A faint blue glow: a soft halo along the whole sword, turned to face the camera, and a dim light.</summary>
            void Glow()
            {
                if (!quad)
                {
                    quad = new Mesh { name = "Tears Glow Quad" };
                    quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
                    quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                    quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                    quad.RecalculateBounds();
                }
                glowTex ??= Assets.LoadTexture("lovehate_glow");
                var g = new GameObject("Glow");
                g.transform.SetParent(transform, false);
                g.transform.localPosition = new Vector3(0f, tipLen * 0.5f, 0f);
                g.transform.localScale = new Vector3(0.3f, tipLen * 1.12f, 1f);
                g.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = glowTex, color = new Color(0.35f, 0.6f, 1f, 0.4f) };
                glow = g.transform;
                var lg = new GameObject("Light"); lg.transform.SetParent(transform, false); lg.transform.localPosition = new Vector3(0f, tipLen * 0.6f, 0f);
                var l = lg.AddComponent<Light>(); l.color = new Color(0.35f, 0.6f, 1f); l.range = 2.5f; l.intensity = 0.8f;
            }

            void LateUpdate()
            {
                var cam = Camera.main;
                if (!glow || !cam) return;
                var axis = transform.up;
                var to = Vector3.ProjectOnPlane(cam.transform.position - glow.position, axis);
                if (to.sqrMagnitude > 1e-6f) glow.rotation = Quaternion.LookRotation(to, axis);
            }

            void OnDestroy()
            {
                if (glow) Destroy(glow.GetComponent<MeshRenderer>().sharedMaterial);
            }

            /// <summary>The tip at this point.</summary>
            void Place(Vector3 tip) => transform.position = tip - dir * tipLen;

            void Update()
            {
                t += Time.deltaTime;
                if (!struck)
                {
                    transform.localScale = Vector3.one * Mathf.Clamp01(t / 0.15f);
                    if (t < Hold) return;
                    float goal = Stand + PastCentre;
                    travel = Mathf.Min(goal, travel + ThrustSpeed * Time.deltaTime);
                    Place(tipFrom + dir * travel);
                    if (travel >= goal) Strike();
                    return;
                }
                stayed += Time.deltaTime;
                bool gone = !stuckTo || !stuckTo.gameObject.activeInHierarchy || (target && target.Health && target.Health.dead);
                if (gone || stayed > StayMax)
                {
                    transform.localScale = Vector3.MoveTowards(transform.localScale, Vector3.zero, Time.deltaTime * 3f);
                    if (transform.localScale.x <= 0.001f) Destroy(gameObject);
                }
            }

            void Strike()
            {
                struck = true;
                var s = Assets.LoadSound("tears_pierce"); if (s) Assets.PlayAt(s, transform.position + dir * tipLen, 0.9f * Plugin.SwordTearsVolume.Value, 25f);
                if (target && target.Health && !target.Health.dead && SemiFunc.IsMasterClientOrSingleplayer())
                    target.Health.Hurt(Damage, dir);
                stuckTo = target ? (target.CenterTransform ? target.CenterTransform : target.transform) : null;
                if (stuckTo) transform.SetParent(stuckTo, true);
            }
        }
    }
}
