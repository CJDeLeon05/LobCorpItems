using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Paradise Lost, WhiteNight's E.G.O. weapon (Lobotomy Corporation). A shop item built on REPO's own sword: it
    /// swings like it, and every swing also strikes from afar: everyone along the wielder's line of sight (monsters and
    /// players, out to the first wall) takes the sword's damage, and Lob Corp's own hit effect bursts up out of the
    /// floor under each of them, with its attack sounds (not on an upswing). A swing that strikes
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
            var gauge = go.GetComponent<ItemBattery>();
            if (gauge) gauge.batteryBars = Loot.HitBars(go.GetComponent<ItemMelee>());    // a bar a strike (up to 10 bars)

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
            // an upswing (the blade's tip rising) doesn't strike: only level swings and downswings do
            if ((melee.swingDirection * Vector3.forward).y > 0.42f) { lastDir = melee.swingDirection; return; }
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
            float vol = Plugin.ParadiseLostVolume.Value * 0.8f;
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

        /// <summary>Lob Corp's DeathAngel hit effect, in 3D and painted with the game's own sprite: one of its three
        /// pictures (red halos, 666 pennants or spearheads on a bundle of spears) taken apart and stood up out of the
        /// floor under whoever is struck. Seen from the camera it lines up with the sprite; walking round it, the spears
        /// fan out in depth, the halos lie level and the pennants and heads turn on their spears. Every piece keeps the
        /// sprite's paint (its UVs are where it sits in the picture). It stands a moment and sinks away.</summary>
        class Burst : MonoBehaviour
        {
            const float Px = 2.1f / 330f;                     // metres per sprite pixel: the sprites stand ~2.1 m tall
            const float Rise = 0.12f, Stand = 0.5f, Sink = 0.3f, Stagger = 0.03f;

            /// <summary>One picture, in its own pixels (x right, y down): its spears from the foot to each tip, the
            /// crossbars and flat pieces each riding a spear, the halos, and the box of thorns at the foot.</summary>
            class Kind
            {
                internal string name; internal float w, h, fx, fy;
                internal (float x, float y, float wid)[] spears;
                internal (float ax, float ay, float bx, float by, float wid, int spear)[] bars;
                internal (Vector2[] pts, int spear)[] cards;
                internal (float x0, float y0, float x1, float y1, float tip, int spear)[] heads;     // spearheads: a diamond from base to tip
                internal (float cx, float cy, float rx, float ry, float rot, int spear)[] halos;
                internal (float x0, float y0, float x1, float y1) crown;
                internal Vector2[][] leaves;                                                       // flat pieces that grow with the thorns
            }
            static Vector2[] V(params float[] a) { var r = new Vector2[a.Length / 2]; for (int i = 0; i < r.Length; i++) r[i] = new Vector2(a[2 * i], a[2 * i + 1]); return r; }

            static readonly Kind[] Kinds =
            {
                new Kind {
                    name = "paradiselost_fx1", w = 243, h = 325, fx = 115.7f, fy = 323,
                    spears = new[] { (116f, 0f, 6f), (60f, 40f, 5f), (195f, 28f, 5f), (80f, 175f, 4f), (178f, 165f, 4f) },
                    bars = new[] { (40f, 92f, 183f, 87f, 12f, 0), (100f, 97f, 241f, 126f, 12f, 0), (0f, 143f, 142f, 112f, 12f, 0) },
                    cards = new (Vector2[], int)[0],
                    heads = new (float, float, float, float, float, int)[0],
                    halos = new[] { (113f, 61f, 49f, 10f, 0f, 0), (67f, 100f, 48f, 11f, -10f, 1), (181.5f, 85f, 49f, 10f, 14f, 2) },
                    crown = (25f, 222f, 222f, 325f),
                    leaves = new[] { V(77, 188, 88, 212, 101, 245, 88, 250, 79, 232), V(98, 243, 104, 226, 141, 208, 143, 222, 116, 234) },
                },
                new Kind {
                    name = "paradiselost_fx2", w = 297, h = 302, fx = 234.5f, fy = 300,
                    spears = new[] { (100f, 8f, 6f), (185f, 5f, 5f), (85f, 95f, 5f) },
                    bars = new[] { (104f, 39f, 147f, 24f, 6f, 0), (68f, 81f, 103f, 83f, 6f, 2) },
                    cards = new[] { (V(115, 36, 18, 93, 60, 83, 100, 78, 141, 96, 128, 60), 0),
                                    (V(121, 48, 192, 32, 200, 70, 206, 102, 160, 72), 1),
                                    (V(85, 96, 0, 171, 60, 146, 126, 153, 106, 120), 2) },
                    heads = new (float, float, float, float, float, int)[0],
                    halos = new (float, float, float, float, float, int)[0],
                    crown = (110f, 178f, 297f, 302f),
                    leaves = new[] { V(256, 186, 266, 182, 297, 222, 292, 232, 262, 212) },
                },
                new Kind {
                    name = "paradiselost_fx3", w = 206, h = 310, fx = 46f, fy = 309,
                    spears = new[] { (200f, 5f, 6f), (117f, 55f, 5f), (182f, 125f, 5f), (165f, 232f, 4f) },
                    bars = new[] { (80f, 115f, 170f, 160f, 12f, 0), (40f, 172f, 110f, 195f, 12f, 1), (70f, 210f, 130f, 250f, 12f, 2) },
                    cards = new (Vector2[], int)[0],
                    heads = new[] { (128f, 138f, 200f, 6f, 13f, 0), (85f, 185f, 117f, 55f, 10f, 1), (105f, 222f, 182f, 125f, 13f, 2) },
                    halos = new (float, float, float, float, float, int)[0],
                    crown = (0f, 183f, 135f, 310f),
                    leaves = new Vector2[0][],
                },
            };

            static Material[] mats;
            readonly List<(Transform t, float delay, Vector3 up)> parts = new List<(Transform, float, Vector3)>();
            readonly List<Mesh> meshes = new List<Mesh>();
            Transform crown;
            float t;

            /// <summary>Builds one mesh in the picture's frame (x right, y up from the foot, z away from the camera),
            /// with UVs from the sprite.</summary>
            class Builder
            {
                readonly Kind k; readonly List<Vector3> v = new List<Vector3>(); readonly List<Vector2> uv = new List<Vector2>(); readonly List<int> tr = new List<int>();
                internal Builder(Kind kind) { k = kind; }
                internal Vector3 Pos(Vector2 px) => new Vector3((px.x - k.fx) * Px, (k.fy - px.y) * Px, 0f);
                internal Vector2 Uv(Vector2 px) => new Vector2(Mathf.Clamp01(px.x / k.w), Mathf.Clamp01(1f - px.y / k.h));
                internal void Add(Vector3 p, Vector2 pxUv) { v.Add(p); uv.Add(Uv(pxUv)); }
                internal void Quad(int s) { tr.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); }
                /// <summary>A painted strip along a..b (px), as two cards crossed on its line: one in the picture, one
                /// across it, so it reads as a rod from the side too. place: moves a point of the picture into 3D.</summary>
                internal void Rod(Vector2 a, Vector2 b, float wid, System.Func<Vector3, Vector3> place)
                {
                    var d = (b - a).normalized; var n = new Vector2(-d.y, d.x) * (wid / 2f);
                    var ax = Pos(b) - Pos(a); var axn = ax.normalized;
                    foreach (var turn in new[] { 0f, 90f })
                    {
                        var q = Quaternion.AngleAxis(turn, axn);
                        int s = v.Count;
                        foreach (var px in new[] { a - n, b - n, b + n, a + n })
                        {
                            var onLine = Pos(a) + axn * Vector3.Dot(Pos(px) - Pos(a), axn);
                            Add(place(onLine + q * (Pos(px) - onLine)), px);
                        }
                        Quad(s);
                    }
                }
                /// <summary>A flat painted piece (a fan from its first point), placed into 3D.</summary>
                internal void Card(Vector2[] pts, System.Func<Vector3, Vector3> place)
                {
                    int s = v.Count;
                    foreach (var px in pts) Add(place(Pos(px)), px);
                    for (int i = 1; i < pts.Length - 1; i++) tr.AddRange(new[] { s, s + i, s + i + 1 });
                }
                /// <summary>A halo: a ring round centre (3D), a short band as tall as the sprite paints it, tipped toward
                /// the camera just enough that from there it is the sprite's oval; painted from that oval.</summary>
                internal void Halo(Vector3 centre, (float cx, float cy, float rx, float ry, float rot, int spear) h, float eye)
                {
                    const int N = 40; const float Band = 2.6f;
                    // eye: how far (degrees) the camera looks down on it; a level ring already shows that much of itself
                    var tilt = Quaternion.AngleAxis(-h.rot, Vector3.forward) * Quaternion.AngleAxis(-(Mathf.Asin(Mathf.Clamp01(h.ry / h.rx)) * Mathf.Rad2Deg - eye), Vector3.right);
                    float cr = Mathf.Cos(h.rot * Mathf.Deg2Rad), sr = Mathf.Sin(h.rot * Mathf.Deg2Rad);
                    int s0 = v.Count;
                    for (int i = 0; i <= N; i++)
                    {
                        float th = i * Mathf.PI * 2f / N, c = Mathf.Cos(th), sn = Mathf.Sin(th);
                        foreach (var dl in new[] { Band, -Band })
                        {
                            var p = centre + tilt * new Vector3(h.rx * Px * c, dl * Px, h.rx * Px * sn);
                            // the near side (−z, toward the camera) is the oval's lower half; up the band is up the picture
                            float ex = h.rx * c, ey = -h.ry * sn - dl;
                            Add(p, new Vector2(h.cx + ex * cr - ey * sr, h.cy + ex * sr + ey * cr));
                        }
                    }
                    for (int i = 0; i < N; i++) { int a = s0 + i * 2; tr.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 }); }
                }
                internal Mesh Done(string name) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateBounds(); return m; }
            }

            internal static void At(Vector3 floor, Vector3 viewer, int index)
            {
                if (mats == null)
                {
                    mats = new Material[Kinds.Length];
                    for (int i = 0; i < Kinds.Length; i++)
                        mats[i] = new Material(Shader.Find("Sprites/Default")) { name = "Paradise Lost " + Kinds[i].name, mainTexture = Assets.LoadTexture(Kinds[i].name), color = Color.white };
                }
                int ki = Random.Range(0, Kinds.Length); var k = Kinds[ki];
                var cam = Camera.main ? Camera.main.transform.position : viewer;
                var look = floor - cam; look.y = 0f;
                if (look.sqrMagnitude < 1e-4f) look = Vector3.forward;
                var go = new GameObject("Paradise Lost Burst");
                go.transform.position = floor;
                go.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);   // the picture's plane faces the camera
                var bst = go.AddComponent<Burst>();

                for (int si = 0; si < k.spears.Length; si++)
                {
                    var bld = new Builder(k);
                    var (sx, sy, sw) = k.spears[si];
                    var foot = new Vector2(k.fx, k.fy); var tip = new Vector2(sx, sy);
                    var axis = bld.Pos(tip).normalized;
                    // the spear leans into or out of the picture round its foot; seen from the camera it keeps its line
                    var lean = Quaternion.AngleAxis(Random.Range(-22f, 22f), Vector3.Cross(axis, Vector3.forward).normalized);
                    System.Func<Vector3, Vector3> onSpear = p => lean * p;
                    bld.Rod(foot, tip, sw, onSpear);
                    foreach (var bar in k.bars) if (bar.spear == si)
                    {
                        var turn = Quaternion.AngleAxis(Random.Range(-50f, 50f), axis);
                        bld.Rod(new Vector2(bar.ax, bar.ay), new Vector2(bar.bx, bar.by), bar.wid, p => lean * Turn(p, axis, turn));
                    }
                    foreach (var (pts, sp) in k.cards) if (sp == si)
                    {
                        var turn = Quaternion.AngleAxis(Random.Range(25f, 40f) * (Random.value < 0.5f ? -1f : 1f), axis);
                        bld.Card(pts, p => lean * Turn(p, axis, turn));
                    }
                    foreach (var hd in k.heads) if (hd.spear == si)
                    {
                        var b0 = new Vector2(hd.x0, hd.y0); var b1 = new Vector2(hd.x1, hd.y1);
                        bld.Rod(b0, b1, hd.tip * 2f, onSpear);       // a narrow diamond's box, crossed: painted from the sprite, its edges are the sprite's own
                    }
                    foreach (var hl in k.halos) if (hl.spear == si)
                    {
                        var c = lean * bld.Pos(new Vector2(hl.cx, hl.cy));
                        var wc = go.transform.TransformPoint(c); var flat = wc - cam; float down = flat.y; flat.y = 0f;
                        bld.Halo(c, hl, Mathf.Clamp(Mathf.Atan2(-down, Mathf.Max(0.3f, flat.magnitude)) * Mathf.Rad2Deg, -40f, 40f));
                    }
                    var m = bld.Done("Paradise Lost Spear");
                    var g = new GameObject("Spear");
                    g.transform.SetParent(go.transform, false);
                    bst.Add(g, m, ki);
                    bst.parts.Add((g.transform, si * Stagger + index * 0.03f, lean * bld.Pos(tip)));
                }
                // the thorns at the foot: the picture's bottom, stood up three ways round the foot like a bush
                {
                    var bld = new Builder(k);
                    var (x0, y0, x1, y1) = k.crown;
                    var box = new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
                    foreach (var turn in new[] { 0f, 58f, -58f })
                    {
                        var q = Quaternion.AngleAxis(turn, Vector3.up);
                        bld.Card(box, p => q * p);
                    }
                    foreach (var lf in k.leaves) { var q = Quaternion.AngleAxis(Random.Range(-35f, 35f), Vector3.up); bld.Card(lf, p => q * p); }
                    var g = new GameObject("Thorns");
                    g.transform.SetParent(go.transform, false);
                    bst.Add(g, bld.Done("Paradise Lost Thorns"), ki);
                    bst.crown = g.transform;
                }
                bst.Place();
            }

            /// <summary>Turns a point of the picture round the spear's line (through the foot).</summary>
            static Vector3 Turn(Vector3 p, Vector3 axis, Quaternion q) { var on = axis * Vector3.Dot(p, axis); return on + q * (p - on); }

            void Add(GameObject g, Mesh m, int kind)
            {
                meshes.Add(m);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                var r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = mats[kind]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }

            void Update()
            {
                t += Time.deltaTime;
                if (t >= Rise + Stand + Sink + 6 * Stagger + 0.3f) { Destroy(gameObject); return; }
                Place();
            }

            void OnDestroy() { foreach (var m in meshes) if (m) Destroy(m); }

            static float K(float lt)
            {
                if (lt <= 0f) return 0f;
                if (lt < Rise) { float q = lt / Rise; return (1f - Mathf.Pow(1f - q, 3f)) * 1.06f; }
                if (lt < Rise + 0.08f) return Mathf.Lerp(1.06f, 1f, (lt - Rise) / 0.08f);
                if (lt < Rise + Stand) return 1f;
                float s = Mathf.Clamp01((lt - Rise - Stand) / Sink); return 1f - s * s;
            }

            /// <summary>Each spear slides along its own length out of the floor, a touch past, back, then down; the
            /// thorns grow up out of the floor and shrink back. The floor hides what is still under it.</summary>
            void Place()
            {
                foreach (var (tr, delay, up) in parts)
                {
                    float k = K(t - delay);
                    tr.localPosition = -up * (1f - k);
                    tr.gameObject.SetActive(k > 0.001f);
                }
                if (crown) { float k = Mathf.Clamp01(K(t)); crown.localScale = new Vector3(1f, Mathf.Max(0.001f, k), 1f); crown.gameObject.SetActive(k > 0.001f); }
            }
        }
    }
}
