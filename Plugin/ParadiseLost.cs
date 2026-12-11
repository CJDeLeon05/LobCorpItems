using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Paradise Lost, WhiteNight's E.G.O. weapon (Lobotomy Corporation). A shop item built on REPO's own sword: it
    /// swings like it, and every swing also strikes from afar: everyone along the wielder's line of sight (monsters and
    /// players, out to the first wall) takes the sword's damage, and a ring of 3D scythes bursts up out of the
    /// floor around each of them, with its attack sounds. A swing that strikes
    /// costs charge the way a sword hit does.
    /// Held by the middle of the staff. The model is built from Lob Corp's weapon sprite; the snake head is "Python"
    /// by CGJAY1111 (Sketchfab, CC BY 4.0).
    /// </summary>
    internal class ParadiseLost : MonoBehaviour
    {
        internal const string PrefabName = "Item Paradise Lost";
        internal const string DisplayName = "Paradise Lost";
        const string Mesh = "paradiselost";
        const float GripUp = 0.044f;               // the middle of the shaft sits this far above the mesh's origin
        static int damage => Mathf.Max(0, Plugin.ParadiseLostDamage.Value);
        static float bladeReach = 1.3f;

        /// <summary>Close enough that the blade itself is what hits it (and deals its damage and costs its charge).</summary>
        bool InBladeReach(Vector3 p) => (p - transform.position).magnitude < bladeReach + 0.6f;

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
            var mesh = Assets.LoadMesh(Mesh);
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.1f);
            // the black outline is a shell turned inside out: only its back shows, so the front faces must be culled
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            if (mat.HasProperty("_CullMode")) mat.SetFloat("_CullMode", 2f);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            var dim = new Material(mat) { name = DisplayName + " (spent)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));
            // the hand goes on the middle of the shaft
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
            bladeReach = b.size.y;
            var blade = go.transform.Find("Semi Box Collider");
            if (blade) { blade.localPosition = b.center; blade.localScale = new Vector3(Mathf.Max(0.05f, b.size.x * 0.5f), b.size.y, Mathf.Max(0.05f, b.size.z * 0.6f)); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(0.06f, b.size.y, 0.06f); }
            float stretch = b.max.y / 0.63f;
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.localScale = Vector3.Scale(hurt.localScale, new Vector3(1.2f, stretch, 1.1f)); hurt.localPosition = Vector3.Scale(hurt.localPosition, new Vector3(1f, stretch, 1f)); }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, b.max.y * 0.85f, 0f);
            Loot.FrameIcon(go, b);

            // the blade itself hits up close for the same as the strikes from afar
            foreach (var hc in go.GetComponentsInChildren<HurtCollider>(true)) if (hc.enemyDamage > 0) hc.enemyDamage = damage;

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from WhiteNight. Behold: you stood at the door and knocked, and it was opened to you.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.ParadiseLostPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.ParadiseLostPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<ParadiseLost>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {damage} a strike, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.ParadiseLostPrice.Value}).");
        }

        PhysGrabObject grab;
        PhotonView view;
        ItemBattery battery;
        ItemMelee melee;
        bool wasSwinging;
        float lastStrike = -9f;

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
            melee = GetComponent<ItemMelee>();
        }

        Quaternion lastDir = Quaternion.identity;
        // where the wielder's eyes pointed over the last moments: a swing is made by turning the view, so by the time
        // it counts as a swing the view has already moved off what they aimed at. The strike sweeps all of it.
        readonly List<(float t, Vector3 from, Vector3 dir)> aims = new List<(float, Vector3, Vector3)>();
        const float AimMemory = 0.35f;

        void Update()
        {
            if (!melee || !grab) return;
            var eye = Camera.main;
            if (eye && grab.grabbedLocal)
            {
                aims.Add((Time.time, eye.transform.position, eye.transform.forward));
                while (aims.Count > 0 && Time.time - aims[0].t > AimMemory) aims.RemoveAt(0);
            }
            else aims.Clear();
            bool swinging = melee.IsSwinging();
            bool started = swinging && !wasSwinging;
            wasSwinging = swinging;
            if (!swinging || !grab.grabbedLocal || !SemiFunc.RunIsLevel() && !SemiFunc.RunIsArena() && !SemiFunc.RunIsShop()) return;
            // every swing strikes: the first, and each new one after it while the sword is still swinging (the
            // sword stays "swinging" through a run of swings; a new swing turns its direction round)
            bool turned = Quaternion.Angle(melee.swingDirection, lastDir) > 50f;
            if (!started && !(turned && Time.time - lastStrike >= 0.3f)) return;
            if (Time.time - lastStrike < 0.2f) return;
            lastStrike = Time.time; lastDir = melee.swingDirection;
            var me = PlayerAvatar.instance;
            var cam = Camera.main;
            if (!me || !cam) return;
            // the wielder's own game picks who's in the line (it's their eyes), the host strikes
            Vector3 from = cam.transform.position, dir = cam.transform.forward;
            var (players, enemies) = InLine(me, aims.Count > 0 ? aims : new List<(float, Vector3, Vector3)> { (0f, from, dir) });
            Plugin.Log.LogDebug($"{DisplayName}: swing, {enemies.Length} monster(s) and {players.Length} player(s) in line.");
            if (players.Length == 0 && enemies.Length == 0) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AskRPC), RpcTarget.MasterClient, from, dir, players, enemies);
            else AskRPC(from, dir, players, enemies);
        }

        /// <summary>Every player and monster along the lines from my eyes over the swing, each out to its first wall.</summary>
        static (int[] players, int[] enemies) InLine(PlayerAvatar me, List<(float t, Vector3 from, Vector3 dir)> lines)
        {
            var players = new List<int>(); var enemies = new List<int>();
            float width = Plugin.ParadiseLostWidth.Value;
            var walls = new float[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                // the first wall (props, monsters and players don't stop it)
                float wall = 5000f;
                foreach (var h in Physics.RaycastAll(lines[i].from, lines[i].dir, wall, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<PhysGrabObject>() || h.collider.GetComponentInParent<EnemyParent>() || h.collider.GetComponentInParent<PlayerAvatar>()) continue;
                    if (h.distance < wall) wall = h.distance;
                }
                walls[i] = wall;
            }
            bool OnLine(Vector3 p, float reach)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    var (_, from, dir) = lines[i];
                    float t = Vector3.Dot(p - from, dir);
                    if (t <= 0f || t > walls[i] + reach) continue;
                    if ((from + dir * t - p).magnitude <= width + reach) return true;
                }
                return false;
            }
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p == me || p.isDisabled || p.deadSet || !p.photonView) continue;
                var feet = p.transform.position;
                if (OnLine(feet + Vector3.up * 0.4f, 0.2f) || OnLine(feet + Vector3.up * 1.1f, 0.2f) || OnLine(feet + Vector3.up * 1.6f, 0.2f))
                    players.Add(p.photonView.ViewID);
            }
            if (EnemyDirector.instance)
                foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                {
                    var e = ep ? ep.Enemy : null;
                    if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                    var c = e.CenterTransform ? e.CenterTransform : e.transform;
                    var pv = e.PhotonView ? e.PhotonView : e.GetComponent<PhotonView>();
                    if (!pv) continue;
                    // its whole body counts, not just its middle: how far it reaches from its centre
                    float reach = 0.4f;
                    foreach (var col in ep.GetComponentsInChildren<Collider>())
                        if (col.enabled && !col.isTrigger) reach = Mathf.Max(reach, Mathf.Min(1.5f, Vector3.Distance(col.bounds.center, c.position) + col.bounds.extents.magnitude * 0.6f));
                    if (OnLine(c.position, reach)) enemies.Add(pv.ViewID);
                }
            return (players.ToArray(), enemies.ToArray());
        }

        [PunRPC]
        public void AskRPC(Vector3 from, Vector3 dir, int[] players, int[] enemies)
        {
            if (!IsHost || !melee || melee.currentState == ItemMelee.State.Broken) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StrikeRPC), RpcTarget.All, from, dir, players, enemies);
            else StrikeRPC(from, dir, players, enemies);
        }

        /// <summary>Everyone: the thorns burst up under each of them and the sound; the host deals the damage. It costs
        /// charge as a sword hit does (players only cost it in the arena and the shop, as with the sword).</summary>
        [PunRPC]
        public void StrikeRPC(Vector3 from, Vector3 dir, int[] players, int[] enemies)
        {
            float vol = Plugin.ParadiseLostVolume.Value;
            int n = 0, far = 0;
            foreach (var id in enemies)
            {
                var pv = PhotonView.Find(id);
                var e = pv ? pv.GetComponent<Enemy>() : null;
                if (!e) continue;
                var c = e.CenterTransform ? e.CenterTransform : e.transform;
                Burst.At(Ground(c.position), from, n++);
                Assets.Play(Assets.LoadSound(Random.value < 0.5f ? "paradiselost_hit1" : "paradiselost_hit2"), c, vol, 20f);
                if (InBladeReach(c.position)) continue;                     // the blade's own hit covers this one
                far++;
                if (IsHost && e.HasHealth && e.Health && !e.Health.dead) e.Health.Hurt(damage, dir);
            }
            foreach (var id in players)
            {
                var v = PhotonView.Find(id);
                var p = v ? v.GetComponent<PlayerAvatar>() : null;
                if (!p) continue;
                Burst.At(p.transform.position, from, n++);
                Assets.Play(Assets.LoadSound(Random.value < 0.5f ? "paradiselost_hit1" : "paradiselost_hit2"), p.transform, vol, 20f);
                if (IsHost && !p.deadSet && !p.isDisabled && p.playerHealth) p.playerHealth.HurtOther(damage, p.transform.position, false, -1);
            }
            if (battery && melee && (far > 0 || (players.Length > 0 && (SemiFunc.RunIsArena() || SemiFunc.RunIsShop()))))
            {
                battery.batteryLife -= melee.durabilityDrainOnEnemiesAndPVP;
                battery.TriggerSmallBatteryDeduction();
            }
            if (IsHost) Plugin.Log.LogDebug($"{DisplayName}: struck {enemies.Length} monster(s) and {players.Length} player(s).");
        }

        /// <summary>The floor under a point (or the point itself if there's none close below).</summary>
        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 0.2f, Vector3.down, out var h, 4f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore)) return h.point;
            return p;
        }

        // ------------------------------------------------------------------ the hit effect (everyone)

        /// <summary>Scythes, in 3D: a ring of them shoots up out of the floor around whoever is struck, leaning out,
        /// blades turned in, stands a moment and sinks away. Black shafts, red blades whitening to the edge.</summary>
        class Burst : MonoBehaviour
        {
            static Mesh scythe;
            static Material mat;
            const int Count = 6;
            const float Rise = 0.12f, Stand = 0.5f, Sink = 0.3f, Stagger = 0.035f, Height = 1.85f;
            readonly List<(Transform t, float delay, Vector3 up, Vector3 foot)> parts = new List<(Transform, float, Vector3, Vector3)>();
            float t;

            internal static void At(Vector3 floor, Vector3 viewer, int index)
            {
                if (!scythe) scythe = MakeScythe();
                if (!mat) mat = new Material(Shader.Find("Sprites/Default")) { name = "Paradise Lost Scythe", color = Color.white };
                var go = new GameObject("Paradise Lost Burst");
                go.transform.position = floor;
                var bst = go.AddComponent<Burst>();
                float turn = Random.value * 360f;
                for (int i = 0; i < Count; i++)
                {
                    float ang = turn + i * 360f / Count + Random.Range(-14f, 14f);
                    var outward = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                    var p = new GameObject("Scythe");
                    p.transform.SetParent(go.transform, false);
                    p.transform.localPosition = outward * Random.Range(0.55f, 1.0f);
                    // lean out, the blade's hook turned in toward the middle
                    p.transform.localRotation = Quaternion.AngleAxis(Random.Range(10f, 24f), Vector3.Cross(Vector3.up, outward))
                                               * Quaternion.LookRotation(Vector3.Cross(outward, Vector3.up), Vector3.up)
                                               * Quaternion.Euler(0f, 180f, 0f);
                    float sc = Random.Range(0.85f, 1.1f);
                    p.transform.localScale = Vector3.one * sc;
                    p.AddComponent<MeshFilter>().sharedMesh = scythe;
                    var r = p.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    bst.parts.Add((p.transform, i * Stagger + index * 0.03f, p.transform.localRotation * Vector3.up * Height * sc, new Vector3(p.transform.localPosition.x, 0f, p.transform.localPosition.z)));
                }
                bst.Place();
            }

            void Update()
            {
                t += Time.deltaTime;
                if (t >= Rise + Stand + Sink + Count * Stagger + 0.3f) { Destroy(gameObject); return; }
                Place();
            }

            /// <summary>Each scythe slides along its own length: from under the floor up, a touch past, back, then down.</summary>
            void Place()
            {
                foreach (var (tr, delay, up, foot) in parts)
                {
                    float lt = t - delay, k;
                    if (lt <= 0f) k = 0f;
                    else if (lt < Rise) { float q = lt / Rise; k = (1f - Mathf.Pow(1f - q, 3f)) * 1.06f; }
                    else if (lt < Rise + 0.08f) k = Mathf.Lerp(1.06f, 1f, (lt - Rise) / 0.08f);
                    else if (lt < Rise + Stand) k = 1f;
                    else { float q = Mathf.Clamp01((lt - Rise - Stand) / Sink); k = 1f - q * q; }
                    // the foot sits under the floor until it rises
                    tr.localPosition = foot - up * (1f - k);
                    tr.gameObject.SetActive(k > 0.001f);
                }
            }

            /// <summary>A scythe, 1 = its full height (1.85 m): an 8-sided shaft and a crescent blade off its top,
            /// with lighting baked into the vertex colours (the material is unlit).</summary>
            static Mesh MakeScythe()
            {
                var v = new List<Vector3>(); var col = new List<Color>(); var tri = new List<int>();
                var L = new Vector3(0.4f, 0.8f, -0.45f).normalized;
                Color Lit(Color c, Vector3 n) { float k = 0.55f + 0.45f * Mathf.Max(0f, Vector3.Dot(n.normalized, L)); return new Color(c.r * k, c.g * k, c.b * k, 1f); }
                float H = Height;
                // shaft
                var shaft = new Color(0.09f, 0.05f, 0.05f);
                const int N = 8; const float R = 0.024f;
                for (int i = 0; i < N; i++)
                {
                    float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    int s = v.Count;
                    v.Add(d0 * R); v.Add(d1 * R); v.Add(d1 * R + Vector3.up * H); v.Add(d0 * R + Vector3.up * H);
                    var n = d0 + d1; for (int j = 0; j < 4; j++) col.Add(Lit(shaft, n));
                    tri.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
                // blade: an arc round a centre beside the shaft's top; the spine outside, the edge inside
                var spineC = new Color(0.5f, 0.02f, 0.05f); var edgeC = new Color(1f, 0.88f, 0.88f);
                var C = new Vector3(0.06f, H - 0.58f, 0f); const float Rb = 0.6f; const int M = 18;
                float th = 0.014f;
                int prevTop = -1;
                for (int i = 0; i <= M; i++)
                {
                    float u = i / (float)M;
                    float ang = Mathf.Lerp(100f, -28f, u) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                    float w = 0.2f * Mathf.Pow(1f - u, 0.7f) + 0.004f;
                    var spine = C + dir * Rb; var edge = C + dir * (Rb - w);
                    int s = v.Count;
                    v.Add(spine + Vector3.forward * th); v.Add(spine - Vector3.forward * th); v.Add(edge);
                    v.Add(spine + Vector3.forward * th); v.Add(spine - Vector3.forward * th); v.Add(edge);
                    col.Add(Lit(spineC, Vector3.forward - dir * 0.3f)); col.Add(Lit(spineC, -Vector3.forward - dir * 0.3f)); col.Add(Lit(edgeC, -dir));
                    col.Add(Lit(spineC, dir)); col.Add(Lit(spineC, dir)); col.Add(Lit(edgeC, Vector3.forward));
                    if (prevTop >= 0)
                    {
                        int a = prevTop, b = s;
                        tri.AddRange(new[] { a, b, a + 2, b, b + 2, a + 2 });             // front face
                        tri.AddRange(new[] { a + 1, a + 2, b + 1, b + 1, a + 2, b + 2 }); // back face
                        tri.AddRange(new[] { a + 3, a + 4, b + 3, b + 3, a + 4, b + 4 }); // the spine
                    }
                    prevTop = s;
                }
                var m = new Mesh { name = "Paradise Lost Scythe" };
                m.SetVertices(v); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateBounds();
                return m;
            }
        }
    }
}
