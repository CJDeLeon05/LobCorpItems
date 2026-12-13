using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Gaze, Schadenfreude's E.G.O. weapon (Lobotomy Corporation). A shop item built on REPO's own sword: a staff with a
    /// round saw on its end. [E] spins the saw for 5 seconds, for a fifth of its charge; anything the spinning saw
    /// touches (monsters, and players other than whoever holds it) takes damage every moment it stays in the teeth:
    /// 50 a second by default. It still swings like the sword. The model is built
    /// from Lob Corp's weapon sprite; the grinding sound is the weapon's own (Weapons/DontWatch_loop).
    /// </summary>
    internal class Gaze : MonoBehaviour
    {
        internal const string PrefabName = "Item Gaze";
        internal const string DisplayName = "Gaze";
        const string Mesh = "gaze", SawMesh = "gaze_saw";
        const float GripUp = 0.53f;                     // the staff's grip (its thick band) sits this far above the butt
        static readonly Vector3 SawAt = new Vector3(0f, 1.0689f, 0f);   // the saw's centre from the butt
        const float SawRadius = 0.21f;                  // to the teeth's tips
        const float Tick = 0.2f;                        // damage lands in steps this far apart
        const float SpinSpeed = 1400f;                  // degrees a second at full speed
        const float SpinTime = 5f;                      // [E] spins it this long
        const int Spins = 5;                            // spins a full charge holds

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
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.4f);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            Object.DontDestroyOnLoad(mat);
            var grip = go.transform.Find("Force Grab Point");
            Vector3 at = (grip ? grip.localPosition : new Vector3(0f, -0.41f, 0f)) - new Vector3(0f, GripUp, 0f);
            foreach (var t in new[] { healthy, broken })
            {
                if (!t) continue;
                t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
                t.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            // the saw: its own piece, so it can spin about its face (local z)
            var sawMesh = Assets.LoadMesh(SawMesh);
            var sawTex = Assets.LoadTexture(SawMesh + "_albedo"); sawTex.anisoLevel = 4;
            var sawMat = Assets.MakeMaterial(baseMat, DisplayName + " Saw", sawTex, 0.45f);
            if (sawMat.HasProperty("_FresnelAmount")) sawMat.SetFloat("_FresnelAmount", 0f);
            Object.DontDestroyOnLoad(sawMat);
            var saw = new GameObject("Gaze Saw") { layer = healthy ? healthy.gameObject.layer : go.layer };
            saw.transform.SetParent(go.transform, false);
            saw.transform.localPosition = at + SawAt;
            saw.AddComponent<MeshFilter>().sharedMesh = sawMesh;
            saw.AddComponent<MeshRenderer>().sharedMaterial = sawMat;

            var b = new Bounds(at + new Vector3(0f, (SawAt.y + SawRadius) / 2f, 0f), new Vector3(SawRadius * 2f, SawAt.y + SawRadius, 0.08f));
            var box = go.transform.Find("Semi Box Collider");
            if (box) { box.localPosition = b.center; box.localScale = new Vector3(0.06f, b.size.y, 0.06f); }
            var cube = go.transform.Find("ItemEquipCube");
            if (cube) { cube.localPosition = b.center; cube.localScale = new Vector3(0.05f, b.size.y, 0.06f); }
            float stretch = b.max.y / 0.63f;              // the sword's blade ends about 0.63 up
            var hurt = go.transform.Find("Hurt Collider Rotation/Hurt Collider");
            if (hurt) { hurt.localScale = Vector3.Scale(hurt.localScale, new Vector3(1.4f, stretch, 1.4f)); hurt.localPosition = Vector3.Scale(hurt.localPosition, new Vector3(1f, stretch, 1f)); }
            var swing = go.transform.Find("Swing Point");
            if (swing) swing.localPosition = new Vector3(0f, b.max.y * 0.85f, 0f);
            Loot.FrameIcon(go, b);

            var melee = go.GetComponent<ItemMelee>();
            var battery = go.GetComponent<ItemBattery>();
            if (battery) battery.batteryBars = Spins;                  // one bar a spin

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Schadenfreude. The gaze from the keyhole is fixed on its target without ever stopping.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.GazePrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.GazePrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<Gaze>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Plugin.GazeDps.Value} damage a second in the saw, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the sword's x{Plugin.GazePrice.Value}).");
        }

        PhysGrabObject grab;
        PhotonView view;
        float spinUntil;
        ItemBattery battery;
        ItemMelee melee;
        Transform saw;
        AudioSource loop;
        float spin, tick, loudness;
        bool grinding;                                 // the teeth were in something at the last step
        static readonly float[] Heights = { 0.4f, 1.0f, 1.5f };   // where a player is checked, up from their feet
        // each monster's solid colliders, looked up once
        static readonly Dictionary<EnemyParent, Collider[]> bodies = new Dictionary<EnemyParent, Collider[]>();
        readonly Dictionary<int, float> owed = new Dictionary<int, float>();

        static bool IsHost => !SemiFunc.IsMultiplayer() || SemiFunc.IsMasterClient();

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
            melee = GetComponent<ItemMelee>();
            saw = transform.Find("Gaze Saw");
        }

        const float Cost = 100f / Spins;
        static string hint;
        static string Hint => hint ??= DisplayName + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        /// <summary>The host: if it isn't spinning yet and has the charge, take a spin's worth and start it for everyone.</summary>
        [PunRPC]
        public void AskRPC()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || Time.time < spinUntil) return;
            if (battery && battery.batteryLife < Cost * 0.99f) return;
            if (battery) { battery.batteryLife = Mathf.Max(0f, battery.batteryLife - Cost); battery.TriggerSmallBatteryDeduction(); }
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(SpinRPC), RpcTarget.All);
            else SpinRPC();
        }

        [PunRPC]
        public void SpinRPC() { spinUntil = Time.time + SpinTime; }

        void Update()
        {
            if (!saw) return;
            if (grab && grab.grabbedLocal)
            {
                if (ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
                if (SemiFunc.InputDown(InputKey.Interact) && Time.time >= spinUntil)
                {
                    if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AskRPC), RpcTarget.MasterClient);
                    else AskRPC();
                }
            }
            bool held = Time.time < spinUntil;
            spin = Mathf.MoveTowards(spin, held ? 1f : 0f, Time.deltaTime * (held ? 2.5f : 0.8f));
            if (spin > 0f) saw.Rotate(0f, 0f, -SpinSpeed * spin * Time.deltaTime, Space.Self);

            // what the teeth are in, each step (everyone works this out, for the sound; the host deals the damage)
            var centre = saw.position;
            tick = Mathf.Min(tick + Time.deltaTime, Tick * 2f);
            if (tick >= Tick)
            {
                tick -= Tick;
                grinding = false;
                if (held && spin > 0.6f)
                {
                    if (bodies.Count > 64) bodies.Clear();     // monsters from past levels
                    if (EnemyDirector.instance)
                        foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                        {
                            var e = ep ? ep.Enemy : null;
                            if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                            if (!bodies.TryGetValue(ep, out var cols) || cols == null) bodies[ep] = cols = ep.GetComponentsInChildren<Collider>();
                            if (!Touches(cols, centre)) continue;
                            grinding = true;
                            if (IsHost) Owe(e.GetInstanceID(), n => e.Health.Hurt(n, (e.transform.position - centre).normalized));
                        }
                    foreach (var p in SemiFunc.PlayerGetList())
                    {
                        if (!p || p.isDisabled || p.deadSet || !p.playerHealth || Holds(p)) continue;
                        var feet = p.transform.position;
                        bool hit = false;
                        foreach (var h in Heights)
                            if (Vector3.Distance(feet + Vector3.up * h, centre) < SawRadius + 0.32f) { hit = true; break; }
                        if (!hit) continue;
                        grinding = true;
                        if (IsHost) Owe(p.GetInstanceID(), n => p.playerHealth.HurtOther(n, feet, false, -1));
                    }
                }
            }

            // the weapon's own saw sound: whenever it spins, louder while it cuts
            float want = grinding ? 1f : 0.5f * spin;
            loudness = Mathf.MoveTowards(loudness, want, Time.deltaTime * (want > loudness ? 8f : 3f));
            if (loudness > 0f && !loop) loop = Assets.Loop(Assets.LoadSound("gaze_saw"), saw, 0f, 18f);
            if (loop) { loop.volume = loudness * 0.8f * Plugin.GazeVolume.Value; loop.pitch = 0.85f + 0.15f * spin; }
        }

        /// <summary>Damage owed since the last step: a second's worth at the set rate, landed in whole points.</summary>
        void Owe(int who, System.Action<int> hurt)
        {
            owed.TryGetValue(who, out float o);
            o += Mathf.Max(0, Plugin.GazeDps.Value) * Tick;
            int n = Mathf.FloorToInt(o);
            owed[who] = o - n;
            if (n > 0) hurt(n);
        }

        bool Holds(PlayerAvatar p) { if (grab) foreach (var g in grab.playerGrabbing) if (g && g.playerAvatar == p) return true; return false; }

        /// <summary>Whether any of these colliders reaches into the saw's teeth.</summary>
        static bool Touches(Collider[] cols, Vector3 centre)
        {
            foreach (var c in cols)
            {
                if (!c || !c.enabled || c.isTrigger) continue;
                if (!c.bounds.Intersects(new Bounds(centre, Vector3.one * SawRadius * 2f))) continue;
                Vector3 q = (c is MeshCollider mc && !mc.convex) ? c.bounds.ClosestPoint(centre) : c.ClosestPoint(centre);
                if ((q - centre).sqrMagnitude < (SawRadius + 0.03f) * (SawRadius + 0.03f)) return true;
            }
            return false;
        }

        void OnDestroy() { if (loop) Destroy(loop.gameObject); }
    }
}
