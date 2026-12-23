using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Gold Rush, King of Greed's E.G.O. weapon (Lobotomy Corporation; her charge in Library of Ruina). A shop item
    /// built on REPO's own sword, so it punches like the sword swings: a plain hit deals 100 and costs charge as the
    /// sword's does. [E] costs a third of a full charge (RushCost): a
    /// golden portal opens in front of the wielder, they wind up, charge into it, come out of another portal in a
    /// random corridor somewhere else on the level, and keep charging a short way. Every monster and player in the
    /// way of either charge takes the hit. The portal is Ruina's own (KingOfGreed_Portal's three rings), the sounds
    /// King of Greed's. It can't be let go of mid-rush. The model is our own, after Lob Corp's weapon sprite.
    /// </summary>
    internal class GoldRush : MonoBehaviour
    {
        internal const string PrefabName = "Item Gold Rush";
        internal const string DisplayName = "Gold Rush";
        const string Mesh = "goldrush";
        const float Size = 2.2f;                   // the model is a real hand's size; King of Greed's fist is bigger
        const float WristUp = 0.06f * Size;        // the wrist sits this far above the mesh's origin (the cuff's end)
        const int HitDamage = 100;                 // a plain hit on a monster
        const float RushCost = 33f;                // share of a full charge (%) a rush uses: three a charge
        const float Reach = 0.35f;                 // a punch lands this far past the knuckles
        const float EntryAhead = 2f, Speed = 18f, ExitSpeed = 16f, ExitDash = 5f, HitRadius = 1.3f, WindUp = 0.55f;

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
            var vs = mesh.vertices;
            for (int i = 0; i < vs.Length; i++) vs[i] *= Size;
            mesh.vertices = vs; mesh.RecalculateBounds();
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.3f);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            var dim = new Material(mat) { name = DisplayName + " (spent)" };
            foreach (var c in new[] { "_BaseColor", "_Color", "_AlbedoColor" }) if (dim.HasProperty(c)) dim.SetColor(c, new Color(0.45f, 0.45f, 0.45f));
            // the hand goes on the wrist, the fist above it
            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = (grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f)) - new Vector3(0f, WristUp, 0f);
            foreach (var (t, m) in new[] { (healthy, mat), (broken, dim) })
            {
                if (!t) continue;
                t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            var b = mesh.bounds; b.center += at;
            var blade = go.transform.Find("Semi Box Collider");
            if (blade) { blade.localPosition = b.center; blade.localScale = new Vector3(b.size.x * 0.9f, b.size.y, b.size.z * 0.9f); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(b.size.x * 0.6f, b.size.y, b.size.z * 0.6f); }
            // what a punch hits: from the cuff to a little past the knuckles, broader than the sword's blade. The Swing Point
            // stays where the sword's is: the game tells a swing by how far that point moves, and at the fist it never moves enough
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            var box = hurt ? hurt.GetComponent<BoxCollider>() : null;
            if (box)
            {
                Vector3 was = hurt.localScale, mid = hurt.localPosition + Vector3.Scale(box.center, was);
                float lo = b.min.y, hi = b.max.y + Reach;
                var now = new Vector3(was.x * 1.6f, (hi - lo) / box.size.y, was.z * 1.6f);
                mid.y = (lo + hi) / 2f - hurt.parent.localPosition.y;
                hurt.localScale = now;
                hurt.localPosition = mid - Vector3.Scale(box.center, now);
            }
            else Plugin.Log.LogWarning($"{DisplayName}: no hit box on the sword it's built on; plain hits keep the sword's.");
            Loot.FrameIcon(go, b);

            var battery = go.GetComponent<ItemBattery>();
            var melee = go.GetComponent<ItemMelee>();
            if (battery) battery.batteryBars = Loot.HitBars(melee);    // a bar a plain hit (up to 10 bars)
            foreach (var hc in go.GetComponentsInChildren<HurtCollider>(true)) hc.enemyDamage = HitDamage;

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from King of Greed. The weapon she used to brandish in her prime, before the greed solidified and became what it is now.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.GoldRushPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.GoldRushPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<GoldRush>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {HitDamage} a hit, {Plugin.GoldRushDamage.Value} a rush ({RushCost:0.#}% charge), ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.GoldRushPrice.Value}).");
        }

        PhysGrabObject grab;
        PhotonView view;
        ItemBattery battery;
        bool busy;
        bool rushingMine;                          // the wielder's own game, through a rush: the fist can't be let go

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();
        bool CanRush => battery && battery.batteryLife >= RushCost - 2f;   // a little slack: three at 0.33 even after rounding

        static string hint;
        static string Hint => hint ??= DisplayName + " - Rush <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
            // knocks on walls and props cost it nothing; hits on monsters and players cost as the sword's do
            var melee = GetComponent<ItemMelee>();
            if (melee) Traverse.Create(melee).Field("durabilityDrain").SetValue(0f);
        }

        void Update()
        {
            Tell.Tick();
            if (rushingMine && grab && PhysGrabber.instance) PhysGrabber.instance.OverrideGrab(grab, 0.2f);
            if (!grab || !grab.grabbedLocal) return;
            if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (busy || !SemiFunc.InputDown(InputKey.Interact) || !Loot.InPlay || !CanRush) return;
            var me = PlayerAvatar.instance; var cam = Camera.main;
            if (!me || !cam || !me.photonView) return;
            var fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = me.transform.forward;
            fwd.Normalize();
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AskRPC), RpcTarget.MasterClient, me.photonView.ViewID, me.transform.position, fwd);
            else AskRPC(me.photonView.ViewID, me.transform.position, fwd);
        }

        /// <summary>The host: picks where it comes out, and sends everyone off.</summary>
        [PunRPC]
        public void AskRPC(int user, Vector3 from, Vector3 fwd)
        {
            if (!IsHost || busy || !CanRush) return;
            if (!PickExit(from, out var exit, out var exitDir)) { Plugin.Log.LogDebug($"{DisplayName}: nowhere to come out."); return; }
            SemiFunc.PlayerShopKeeperShotGunHost(PlayerFrom(user));      // the shopkeeper minds it like a gunshot
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(GoRPC), RpcTarget.All, user, from, fwd, exit, exitDir);
            else GoRPC(user, from, fwd, exit, exitDir);
        }

        /// <summary>A random corridor away from here and from the truck, and the way along it to charge.</summary>
        static bool PickExit(Vector3 from, out Vector3 pos, out Vector3 dir)
        {
            pos = Vector3.zero; dir = Vector3.forward;
            if (!SemiFunc.RunIsLevel()) return PickNearby(from, out pos, out dir);
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) return false;
            int mask = LayerMask.GetMask("Default");
            for (int pass = 0; pass < 2; pass++)
                for (int tries = 0; tries < 80; tries++)
                {
                    var lp = points[Random.Range(0, points.Count)];
                    if (!lp || lp.inStartRoom || lp.Truck || (lp.Room && lp.Room.Truck)) continue;
                    var p = lp.transform.position;
                    if (pass == 0 && (p - from).sqrMagnitude < 15f * 15f) continue;
                    // along the corridor: toward one of its neighbours, with room ahead to charge
                    var ways = new List<Vector3>();
                    if (lp.ConnectedPoints != null)
                        foreach (var n in lp.ConnectedPoints)
                        {
                            if (!n) continue;
                            var d = Vector3.ProjectOnPlane(n.transform.position - p, Vector3.up);
                            if (d.sqrMagnitude > 1f) ways.Add(d.normalized);
                        }
                    if (ways.Count == 0) ways.Add(Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward);
                    foreach (var d in ways)
                        if (pass == 1 || !Physics.Raycast(p + Vector3.up * 1f, d, 2.5f, mask, QueryTriggerInteraction.Ignore))
                        { pos = p; dir = d; return true; }
                }
            return false;
        }

        /// <summary>The shop and the arena are one place, without a level's corridors: somewhere in sight of here with a
        /// floor under it (the arena's drop away), facing a way with room and floor to charge.</summary>
        static bool PickNearby(Vector3 from, out Vector3 pos, out Vector3 dir)
        {
            pos = from; dir = Vector3.forward;
            int mask = LayerMask.GetMask("Default");
            var eye = from + Vector3.up * 1f;
            for (int tries = 0; tries < 200; tries++)
            {
                float least = tries < 120 ? 5f : 2f;             // a cramped shop: nearer will do
                var way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                float far = Random.Range(least, 14f);
                if (Physics.Raycast(eye, way, far + 0.6f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (!Floor(from + way * far, out var p)) continue;
                if (Physics.CheckCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.5f, 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;
                for (int k = 0; k < 8; k++)
                {
                    var d = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                    if (Physics.Raycast(p + Vector3.up * 1f, d, 2.5f, mask, QueryTriggerInteraction.Ignore) || !Floor(p + d * 2f, out _)) continue;
                    pos = p; dir = d; return true;
                }
            }
            return false;
        }

        /// <summary>The floor at a spot, if there's one about level with it.</summary>
        static bool Floor(Vector3 at, out Vector3 floor)
        {
            bool hit = Physics.Raycast(at + Vector3.up * 1f, Vector3.down, out var h, 2f, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore);
            floor = hit ? h.point : at;
            return hit;
        }

        [PunRPC]
        public void GoRPC(int user, Vector3 from, Vector3 fwd, Vector3 exit, Vector3 exitDir)
        {
            busy = true;
            if (battery) { battery.batteryLife = Mathf.Max(0f, battery.batteryLife - RushCost); battery.TriggerSmallBatteryDeduction(); }
            StartCoroutine(Rush(user, from, fwd, exit, exitDir));
        }

        IEnumerator Rush(int user, Vector3 from, Vector3 fwd, Vector3 exit, Vector3 exitDir)
        {
            float vol = Plugin.GoldRushVolume.Value;
            var who = PlayerFrom(user);
            bool mine = who && who == PlayerAvatar.instance;
            var pc = mine ? PlayerController.instance : null;
            rushingMine = mine;
            var gate = from + fwd * EntryAhead + Vector3.up * 1.1f;
            // the way in opens; she winds up, standing still
            Portal.Open(gate, fwd, WindUp + 0.6f);
            Assets.PlayAt(Assets.LoadSound("goldrush_ready"), gate, vol, 20f);
            if (pc) pc.MoveForce(fwd, 0f, WindUp);
            yield return new WaitForSeconds(WindUp);
            // the charge, into it
            Assets.Play(Assets.LoadSound("goldrush_charge"), who ? who.transform : transform, vol, 25f);
            float inTime = EntryAhead / Speed + 0.06f;
            if (pc) pc.MoveForce(fwd, Speed, inTime);
            if (IsHost) HitAlong(user, from, from + fwd * (EntryAhead + 0.4f));
            yield return new WaitForSeconds(inTime);
            // and out of the other one, somewhere else
            var gate2 = exit + Vector3.up * 1.1f;
            Portal.Open(gate2, exitDir, 1.4f);
            Assets.PlayAt(Assets.LoadSound("goldrush_warp"), gate2, vol, 25f);
            Assets.PlayAt(Assets.LoadSound("goldrush_warp"), gate, vol * 0.6f, 15f);
            if (IsHost && who && !who.deadSet && !who.isDisabled && !(who.tumble && who.tumble.isTumbling))
            {
                who.Spawn(exit, Quaternion.LookRotation(exitDir));
                if (grab) grab.Teleport(exit + Vector3.up * 1.1f + exitDir * 0.6f, Quaternion.LookRotation(exitDir));
            }
            yield return new WaitForSeconds(0.12f);
            float dash = ExitDash;
            if (Physics.Raycast(exit + Vector3.up * 0.9f, exitDir, out var wall, ExitDash, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                dash = Mathf.Max(0.5f, wall.distance - 0.6f);
            // no charging off the arena's edges
            if (!SemiFunc.RunIsLevel())
                for (float d = 0.5f; d <= dash + 0.5f; d += 0.5f)
                    if (!Floor(exit + exitDir * d, out _)) { dash = Mathf.Max(0.5f, d - 1f); break; }
            if (pc)
            {
                pc.MoveForce(exitDir, ExitSpeed, dash / ExitSpeed);
                if (CameraAim.Instance) CameraAim.Instance.AimTargetSet(exit + exitDir * 10f + Vector3.up * 1.4f, 0.35f, 25f, gameObject, 90);
            }
            if (IsHost) HitAlong(user, exit, exit + exitDir * (dash + 0.4f));
            yield return new WaitForSeconds(dash / ExitSpeed + 0.3f);
            rushingMine = false;
            busy = false;
        }

        /// <summary>The host: everyone but the wielder within reach of the line from a to b takes the hit.</summary>
        void HitAlong(int user, Vector3 a, Vector3 b)
        {
            var players = new List<int>(); var enemies = new List<int>();
            float Dist(Vector3 p)
            {
                var ab = b - a; ab.y = 0f; var ap = p - a; ap.y = 0f;
                float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(ap, ab) / ab.sqrMagnitude) : 0f;
                var q = a + (b - a) * t;
                float flat = new Vector2(p.x - q.x, p.z - q.z).magnitude;
                float up = Mathf.Max(0f, Mathf.Abs(p.y - (q.y + 1f)) - 1.2f);     // about the height of a body
                return flat + up;
            }
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p.isDisabled || p.deadSet || !p.photonView || p.photonView.ViewID == user) continue;
                if (Dist(p.transform.position + Vector3.up * 0.9f) <= HitRadius) players.Add(p.photonView.ViewID);
            }
            if (EnemyDirector.instance)
                foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                {
                    var e = ep ? ep.Enemy : null;
                    if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                    var c = e.CenterTransform ? e.CenterTransform : e.transform;
                    var pv = e.PhotonView ? e.PhotonView : e.GetComponent<PhotonView>();
                    if (!pv) continue;
                    float reach = 0.4f;
                    foreach (var col in ep.GetComponentsInChildren<Collider>())
                        if (col.enabled && !col.isTrigger) reach = Mathf.Max(reach, Mathf.Min(1.5f, Vector3.Distance(col.bounds.center, c.position) + col.bounds.extents.magnitude * 0.6f));
                    if (Dist(c.position) <= HitRadius + reach) enemies.Add(pv.ViewID);
                }
            if (players.Count == 0 && enemies.Count == 0) return;
            var dir = (b - a).normalized;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(HitRPC), RpcTarget.All, dir, players.ToArray(), enemies.ToArray());
            else HitRPC(dir, players.ToArray(), enemies.ToArray());
        }

        /// <summary>Everyone: the hit's sound on each of them; the host deals it.</summary>
        [PunRPC]
        public void HitRPC(Vector3 dir, int[] players, int[] enemies)
        {
            float vol = Plugin.GoldRushVolume.Value;
            int dmg = Plugin.GoldRushDamage.Value;
            foreach (var id in enemies)
            {
                var pv = PhotonView.Find(id);
                var e = pv ? pv.GetComponent<Enemy>() : null;
                if (!e) continue;
                Assets.Play(Assets.LoadSound("goldrush_hit"), e.CenterTransform ? e.CenterTransform : e.transform, vol, 20f);
                if (IsHost && e.HasHealth && e.Health && !e.Health.dead) e.Health.Hurt(dmg, dir);
            }
            foreach (var id in players)
            {
                var p = PlayerFrom(id);
                if (!p) continue;
                Assets.Play(Assets.LoadSound("goldrush_hit"), p.transform, vol, 20f);
                if (IsHost && !p.deadSet && !p.isDisabled && p.playerHealth) p.playerHealth.HurtOther(dmg, p.transform.position, false, -1);
            }
            if (IsHost) Plugin.Log.LogDebug($"{DisplayName}: rushed through {enemies.Length} monster(s) and {players.Length} player(s).");
        }

        /// <summary>A plain hit on a monster or player (every game): the rush's own hit sound.</summary>
        internal static void PlainHit(ItemMelee melee)
        {
            Assets.Play(Assets.LoadSound("goldrush_hit"), melee.transform, Plugin.GoldRushVolume.Value, 15f);
        }

        static PlayerAvatar PlayerFrom(int viewId)
        {
            var v = viewId >= 0 ? PhotonView.Find(viewId) : null;
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        // ------------------------------------------------------------------ the portal (everyone)

        /// <summary>King of Greed's portal, as Ruina draws it: three rings (white-teal inside, gold outside) standing
        /// across the way through, each turning its own way, opening out and closing up.</summary>
        class Portal : MonoBehaviour
        {
            static Mesh quad;
            static Texture2D[] tex;
            // Ruina's sizes (6.5, 10, 15) and turns (rad/s: -0.26, 0.17, -0.79), inner to outer
            static readonly float[] Size = { 1.05f, 1.6f, 2.4f };
            static readonly float[] Turn = { -15f, 10f, -45f };
            readonly List<Transform> rings = new List<Transform>();
            Light glow;
            float t, life;
            const float OpenTime = 0.22f, CloseTime = 0.25f;

            internal static void Open(Vector3 at, Vector3 facing, float life)
            {
                if (!quad)
                {
                    quad = new Mesh { name = "Gold Rush Portal" };
                    quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
                    quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                    quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                    quad.RecalculateBounds();
                }
                if (tex == null)
                {
                    tex = new Texture2D[3];
                    for (int i = 0; i < 3; i++) { tex[i] = Assets.LoadTexture("goldrush_portal" + i); tex[i].filterMode = FilterMode.Trilinear; }
                }
                var go = new GameObject("Gold Rush Portal");
                go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing, Vector3.up));
                var po = go.AddComponent<Portal>(); po.life = life;
                for (int i = 2; i >= 0; i--)
                {
                    var r = new GameObject("Ring" + i);
                    r.transform.SetParent(go.transform, false);
                    r.transform.localPosition = new Vector3(0f, 0f, 0.01f * (2 - i));
                    r.AddComponent<MeshFilter>().sharedMesh = quad;
                    var mr = r.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex[i], color = Color.white };
                    po.rings.Add(r.transform);
                }
                po.rings.Reverse();                                   // index = inner (0) to outer (2)
                po.glow = go.AddComponent<Light>();
                po.glow.type = LightType.Point; po.glow.color = new Color(1f, 0.78f, 0.3f); po.glow.range = 6f; po.glow.intensity = 0f;
                po.Place();
            }

            void Update()
            {
                t += Time.deltaTime;
                if (t >= life) { Destroy(gameObject); return; }
                Place();
            }

            void Place()
            {
                float k = t < OpenTime ? 1f - Mathf.Pow(1f - t / OpenTime, 3f)
                        : t > life - CloseTime ? Mathf.Clamp01((life - t) / CloseTime) : 1f;
                for (int i = 0; i < rings.Count; i++)
                {
                    float s = Size[i] * k * (i == 0 ? 1f : 1f + 0.06f * Mathf.Sin(t * 6f + i));
                    rings[i].localScale = new Vector3(s, s, 1f);
                    rings[i].localRotation = Quaternion.Euler(0f, 0f, Turn[i] * t);
                }
                if (glow) glow.intensity = 3f * k;
            }

            void OnDestroy() { foreach (var r in rings) if (r) { var mr = r.GetComponent<MeshRenderer>(); if (mr && mr.sharedMaterial) Destroy(mr.sharedMaterial); } }
        }
    }
}
