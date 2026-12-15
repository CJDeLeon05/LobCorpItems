using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;

namespace LobCorpItems
{
    /// <summary>
    /// Magic Bullet, Der Freischütz's E.G.O. weapon (Lobotomy Corporation). A shop item built on REPO's shotgun, so it
    /// is held and fired like one, but it has no charge: it reloads by itself and every shot costs $1K of the run's
    /// money. Each shot opens Der Freischütz's blue magic circle at the muzzle:
    ///   shots one to six pierce a whole corridor (about two rooms), 150 to every monster and player in the way;
    ///   every seventh opens the circle beside an ally instead, and the bullet shoots them (150). With no ally left,
    ///   it is the shooter.
    /// Model: Eljomarc's "Lobotomy Corp - E.G.O. Weapon Magic Bullet" (CC BY-NC 4.0), reshaped to Lob Corp's
    /// sprite; the circle and the shots are Library of Ruina's own.
    /// </summary>
    internal class MagicBullet : MonoBehaviour
    {
        internal const string PrefabName = "Item Magic Bullet";
        internal const string DisplayName = "Magic Bullet";
        const string Mesh = "magicbullet", ShotSound = "magicbullet_shot", FinalSound = "magicbullet_final";
        const int Cycle = 7;

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Gun Shotgun";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            // the shotgun's model goes; Magic Bullet's takes its place, the trigger where the shotgun's was
            var meshRoot = go.transform.Find("Mesh");
            Material baseMat = null;
            if (meshRoot)
            {
                var gunR = meshRoot.Find("Gun") ? meshRoot.Find("Gun").GetComponent<MeshRenderer>() : null;
                baseMat = gunR ? gunR.sharedMaterial : null;
                foreach (var r in meshRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            }
            // the shotgun's own material glows white once its glow texture goes; the sword's (Mimicry's base) doesn't
            var sword = Resources.Load<GameObject>("Items/Item Melee Sword");
            var swordMesh = sword ? sword.transform.Find("Mesh Healthy") : null;
            if (swordMesh && swordMesh.GetComponent<MeshRenderer>()) baseMat = swordMesh.GetComponent<MeshRenderer>().sharedMaterial;
            var mesh = Assets.LoadMesh(Mesh);
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.35f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            foreach (var p in new[] { "_EmissionTexture", "_EmissionMap" }) if (mat.HasProperty(p)) mat.SetTexture(p, Texture2D.blackTexture);
            var model = new GameObject("Magic Bullet Mesh");
            model.transform.SetParent(meshRoot ? meshRoot : go.transform, false);
            var origin = new Vector3(0f, -0.055f, 0f);
            model.transform.localPosition = origin;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = mat;

            // its body: a long thin box for the barrel, a deeper one for the stock and grip
            var b = mesh.bounds; b.center += origin;
            float barrelY = BarrelY(mesh) + origin.y;
            var cols = go.transform.Find("Colliders");
            if (cols)
            {
                var list = new List<Transform>();
                foreach (Transform c in cols) list.Add(c);
                list.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
                float stockEnd = b.min.z + 0.42f;
                Place(list.Count > 0 ? list[0] : null, new Vector3(0f, b.center.y, (b.min.z + stockEnd) / 2f), new Vector3(0.05f, b.size.y, stockEnd - b.min.z));
                Place(list.Count > 1 ? list[1] : null, new Vector3(0f, barrelY, (stockEnd + b.max.z) / 2f), new Vector3(0.035f, 0.04f, b.max.z - stockEnd));
                for (int i = 2; i < list.Count; i++) Object.DestroyImmediate(list[i].gameObject);
            }
            var muzzle = go.transform.Find("Gun Muzzle");
            if (muzzle) muzzle.localPosition = new Vector3(0f, barrelY, b.max.z + 0.02f);
            Loot.FrameIcon(go, b);

            // no charge to show: it reloads by itself and costs money instead
            var batteryUI = go.transform.Find("Item Battery");
            if (batteryUI) foreach (Transform t in batteryUI) t.gameObject.SetActive(false);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Der Freischütz. The weapon's bullets travel across the corridor, along the horizon.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.MagicBulletPrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.MagicBulletPrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<MagicBullet>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Plugin.MagicBulletDamage.Value} a shot, ${Plugin.MagicBulletCost.Value}K a shot, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the shotgun's x{Plugin.MagicBulletPrice.Value}).");
        }

        static void Place(Transform t, Vector3 at, Vector3 size)
        {
            if (!t) return;
            t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = size;
        }

        /// <summary>The barrel's height: the middle of the mesh near the muzzle.</summary>
        static float BarrelY(Mesh m)
        {
            var v = m.vertices; float zMax = m.bounds.max.z, lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in v) if (p.z > zMax - 0.15f) { lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); }
            return lo <= hi ? (lo + hi) / 2f : 0f;
        }

        // ------------------------------------------------------------------ firing

        ItemGun gun;
        PhysGrabObject grab;
        PhotonView view;
        ItemBattery battery;
        int fired;                 // the last bullet fired in this row of seven (0 = none yet), from the host's RPCs

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();
        int Next => fired % Cycle + 1;      // which bullet comes next, 1..7

        void Start()
        {
            gun = GetComponent<ItemGun>();
            if (gun) gun.gunRecoilForce = 0f;
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
        }

        void Update()
        {
            // never out of charge: the money is the ammunition
            if (battery && battery.batteryLife < 100f) battery.batteryLife = 100f;
            if (!grab || !grab.grabbedLocal) return;
            Ammo.Show(this);
        }

        /// <summary>What a shot costs: free in the arena, where the run's money is gone.</summary>
        static int Cost => SemiFunc.RunIsArena() ? 0 : Mathf.Max(0, Plugin.MagicBulletCost.Value);

        /// <summary>The host: in place of the shotgun's own shot (ItemGun.Shoot). False is a dry fire.</summary>
        internal bool HostShoot()
        {
            if (!SemiFunc.RunIsLevel() && !SemiFunc.RunIsShop() && !SemiFunc.RunIsArena()) return false;
            if (!grab || !grab.grabbed) return false;                // vanilla misfires a dropped gun: not this one
            int cost = Cost;
            int money = SemiFunc.StatGetRunCurrency();
            var shooter = grab ? grab.lastPlayerGrabbing : null;
            if (money < cost)
            {
                Plugin.Log.LogDebug($"{DisplayName}: no money left for a shot (${money}K).");
                return false;
            }
            SemiFunc.StatSetRunCurrency(money - cost);
            var muzzle = gun && gun.gunMuzzle ? gun.gunMuzzle : transform;
            int shot = Next;
            int shooterId = shooter && shooter.photonView ? shooter.photonView.ViewID : -1;
            Vector3 from, to; int target = -1;
            if (shot < Cycle)
            {
                from = muzzle.position;
                var dir = muzzle.forward;
                to = from + dir * Plugin.MagicBulletRange.Value;      // straight through walls, to its full reach
            }
            else
            {
                var victim = Victim(shooter);
                var chest = victim ? Chest(victim) : muzzle.position;
                from = CircleBeside(chest);
                to = chest;
                target = victim && victim.photonView ? victim.photonView.ViewID : -1;
            }
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(FireRPC), RpcTarget.All, shot, from, to, target, shooterId);
            else FireRPC(shot, from, to, target, shooterId);

            StartCoroutine(HostHits(shot, from, to, target, shooter, muzzle));
            Plugin.Log.LogDebug($"{DisplayName}: bullet {shot} of {Cycle}{(shot == Cycle ? $" at {(PlayerFrom(target) ? PlayerFrom(target).playerName : "nobody")}" : "")}; ${money - cost}K left.");
            if (SemiFunc.RunIsShop() && shooter) SemiFunc.PlayerShopKeeperShotGunHost(shooter);
            Traverse.Create(gun).Method("StateSet", ItemGun.State.Reloading).GetValue();
            return true;
        }

        /// <summary>The host, once the circle has stood open its second: the hits. No kick: the bullet comes from the circle.</summary>
        IEnumerator HostHits(int shot, Vector3 from, Vector3 to, int target, PlayerAvatar shooter, Transform muzzle)
        {
            yield return new WaitForSeconds(Circle.Hold);
            int dmg = Plugin.MagicBulletDamage.Value;
            if (shot < Cycle) Pierce(from, to, dmg, shooter);
            else
            {
                var p = PlayerFrom(target);
                if (p && !p.deadSet && !p.isDisabled && p.playerHealth) p.playerHealth.HurtOther(dmg, p.transform.position, false, -1);
            }
            if (EnemyDirector.instance) EnemyDirector.instance.SetInvestigate(transform.position, 15f);
        }

        static Vector3 Chest(PlayerAvatar p) => p.transform.position + Vector3.up * 1.1f;

        /// <summary>The seventh's mark: a random ally still standing, or the shooter when there is none.</summary>
        static PlayerAvatar Victim(PlayerAvatar shooter)
        {
            var allies = new List<PlayerAvatar>();
            foreach (var p in SemiFunc.PlayerGetList())
                if (p && p != shooter && !p.isDisabled && !p.deadSet) allies.Add(p);
            return allies.Count > 0 ? allies[Random.Range(0, allies.Count)] : shooter;
        }

        /// <summary>Where the circle opens for the seventh: a couple of metres from them, not inside a wall.</summary>
        static Vector3 CircleBeside(Vector3 chest)
        {
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < 8; i++)
            {
                var d = Quaternion.Euler(0f, start + i * 45f, 0f) * Vector3.forward;
                float room = WallDistance(chest, d, 3f);
                if (room >= 2.5f) return chest + d * 2.4f + Vector3.up * 0.3f;
            }
            var any = Quaternion.Euler(0f, start, 0f) * Vector3.forward;
            return chest + any * Mathf.Max(0.8f, WallDistance(chest, any, 3f) - 0.3f);
        }

        /// <summary>How far a shot goes before the level stops it (props, doors and items don't).</summary>
        static float WallDistance(Vector3 from, Vector3 dir, float range)
        {
            float best = range;
            foreach (var h in Physics.RaycastAll(from, dir, range, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                if (h.distance < best && !h.collider.GetComponentInParent<PhysGrabObject>()) best = h.distance;
            return best;
        }

        /// <summary>Every monster and player along the shot.</summary>
        static void Pierce(Vector3 from, Vector3 to, int dmg, PlayerAvatar shooter)
        {
            var dir = to - from; float len = dir.magnitude; if (len < 0.01f) return; dir /= len;
            bool Along(Vector3 p, float radius)
            {
                float t = Vector3.Dot(p - from, dir);
                return t > 0f && t < len + 0.5f && (p - (from + dir * t)).sqrMagnitude < radius * radius;
            }
            int monsters = 0, players = 0;
            if (EnemyDirector.instance)
                foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                {
                    var e = ep ? ep.Enemy : null;
                    if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                    var c = e.CenterTransform ? e.CenterTransform.position : e.transform.position;
                    if (Along(c, 1.1f)) { e.Health.Hurt(dmg, dir); monsters++; }
                }
            foreach (var p in SemiFunc.PlayerGetList())
            {
                if (!p || p == shooter || p.isDisabled || p.deadSet || !p.playerHealth) continue;
                if (Along(Chest(p), 0.7f) || Along(p.transform.position + Vector3.up * 0.4f, 0.6f)) { p.playerHealth.HurtOther(dmg, p.transform.position, false, -1); players++; }
            }
            if (monsters + players > 0) Plugin.Log.LogDebug($"{DisplayName}: pierced {monsters} monster(s) and {players} player(s).");
        }

        static PlayerAvatar PlayerFrom(int viewId)
        {
            var v = viewId >= 0 ? PhotonView.Find(viewId) : null;
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        /// <summary>Everyone: the circle, the shot's streak and its sound.</summary>
        [PunRPC]
        public void FireRPC(int shot, Vector3 from, Vector3 to, int target, int shooterId)
        {
            fired = shot;   // the host's count (1..7), so everyone's ammo row matches; after the seventh, a new row
            float vol = Plugin.MagicBulletVolume.Value;
            var dir = to - from; if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
            Circle.Open(from, dir.normalized, shot == Cycle ? 1.5f : 1.1f);
            StartCoroutine(Shot(shot, from, to, vol));
            if (Cost > 0) MoneyShown.Spent(Cost);
        }

        /// <summary>A second after the circle opens, the bullet leaves it.</summary>
        IEnumerator Shot(int shot, Vector3 from, Vector3 to, float vol)
        {
            yield return new WaitForSeconds(Circle.Hold);
            Streak.Fire(from, to);
            At(from, Assets.LoadSound(shot == Cycle ? FinalSound : ShotSound), vol, shot == Cycle ? 40f : 30f);
            if (shot == Cycle) At(to, Assets.LoadSound(FinalSound), vol * 0.6f, 25f);
            if (GameDirector.instance && GameDirector.instance.CameraImpact) GameDirector.instance.CameraImpact.ShakeDistance(3f, 2f, 12f, from, 0.2f);
        }

        static void At(Vector3 where, AudioClip clip, float vol, float range)
        {
            if (!clip) return;
            var g = new GameObject("Magic Bullet Sound"); g.transform.position = where;
            Assets.Play(clip, g.transform, vol, range);
            Object.Destroy(g, clip.length + 0.5f);
        }

        // ------------------------------------------------------------------ the magic circle (everyone)

        /// <summary>Der Freischütz's circle, facing along the shot: it snaps open, turns, and fades.</summary>
        class Circle : MonoBehaviour
        {
            static Mesh quad;
            static Texture2D circleTex;
            Material mat; float t, size; Vector3 dir;
            internal const float Hold = 1f;                       // it stands open this long before the bullet leaves
            const float OpenTime = 0.08f, Life = Hold + 0.7f, FadeFrom = Hold + 0.15f;

            internal static void Open(Vector3 at, Vector3 forward, float size)
            {
                if (!quad)
                {
                    quad = new Mesh { name = "Magic Circle" };
                    quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
                    quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                    quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                    quad.RecalculateBounds();
                }
                var go = new GameObject("Magic Circle");
                go.transform.position = at;
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var c = go.AddComponent<Circle>();
                // plain see-through sprite shading: the circle's clear parts stay clear (the effects' additive look washed it white)
                circleTex ??= Assets.LoadTexture("magicbullet_circle");
                c.mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = circleTex, color = Color.white };
                r.sharedMaterial = c.mat;
                c.size = size; c.dir = forward;
                c.Place();
            }

            void Update() { t += Time.deltaTime; if (t >= Life) { Destroy(gameObject); return; } Place(); }

            void Place()
            {
                float k = Mathf.Clamp01(t / OpenTime);
                float s = size * (t < OpenTime ? 1f - Mathf.Pow(1f - k, 3f) : 1f + 0.08f * (t - OpenTime));
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, t * 90f);
                transform.localScale = Vector3.one * s;
                float a = t < FadeFrom ? 1f : 1f - (t - FadeFrom) / (Life - FadeFrom);
                foreach (var col in new[] { "_BaseColor", "_Color", "_TintColor" })
                    if (mat.HasProperty(col)) { var c = mat.GetColor(col); c.a = a; mat.SetColor(col, c); }
            }

            void OnDestroy() { if (mat) Destroy(mat); }
        }

        /// <summary>The bullet's blue streak from the circle to where it stops.</summary>
        class Streak : MonoBehaviour
        {
            LineRenderer line; float t;
            const float Life = 0.35f;

            internal static void Fire(Vector3 from, Vector3 to)
            {
                var go = new GameObject("Magic Bullet Streak");
                var s = go.AddComponent<Streak>();
                s.line = go.AddComponent<LineRenderer>();
                s.line.positionCount = 2; s.line.SetPosition(0, from); s.line.SetPosition(1, to);
                s.line.useWorldSpace = true;
                s.line.material = new Material(Shader.Find("Sprites/Default"));
                s.line.numCapVertices = 4;
                s.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                s.Set(1f);
            }

            void Set(float a)
            {
                line.widthMultiplier = 0.09f * (0.4f + a);
                var core = new Color(0.75f, 0.9f, 1f, a); var edge = new Color(0.15f, 0.35f, 1f, a * 0.8f);
                line.startColor = core; line.endColor = edge;
            }

            void Update() { t += Time.deltaTime; if (t >= Life) { Destroy(gameObject); return; } Set(1f - t / Life); }

            void OnDestroy() { if (line && line.material) Destroy(line.material); }
        }

        // ------------------------------------------------------------------ the ammo row (the holder's screen)

        /// <summary>Seven bullets in a row at the bottom right while you hold it: spent ones dim, the seventh red.</summary>
        class Ammo : MonoBehaviour
        {
            static Ammo instance;
            readonly RawImage[] icons = new RawImage[Cycle];
            MagicBullet owner; float lastShown;
            static Texture2D icon;

            internal static void Show(MagicBullet who)
            {
                if (!instance)
                {
                    var g = new GameObject("LobCorpItems Magic Bullet Ammo");
                    Object.DontDestroyOnLoad(g);
                    var canvas = g.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
                    g.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    instance = g.AddComponent<Ammo>();
                    for (int i = 0; i < Cycle; i++)
                    {
                        var ig = new GameObject("Bullet " + (i + 1)); ig.transform.SetParent(g.transform, false);
                        var img = ig.AddComponent<RawImage>(); img.texture = Icon(); img.raycastTarget = false;
                        var rt = img.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(1f, 0f);
                        rt.sizeDelta = new Vector2(38f, 38f);
                        rt.anchoredPosition = new Vector2(-24f - (Cycle - 1 - i) * 32f, 24f);   // left to right, the seventh last
                        instance.icons[i] = img;
                    }
                }
                instance.owner = who; instance.lastShown = Time.unscaledTime;
                int spent = Mathf.Clamp(who.fired, 0, Cycle);
                for (int i = 0; i < Cycle; i++)
                {
                    bool used = i < spent;
                    var col = i == Cycle - 1 ? new Color(1f, 0.35f, 0.35f) : Color.white;
                    col.a = used ? 0.18f : 0.95f;
                    instance.icons[i].color = col; instance.icons[i].enabled = true;
                }
            }

            void Update()
            {
                // only while it is in hand
                if (Time.unscaledTime - lastShown > 0.15f) foreach (var i in icons) if (i) i.enabled = false;
            }

            static Texture2D Icon()
            {
                if (icon) return icon;
                icon = Assets.LoadTexture("magicbullet_ammo");   // the user's bullet icon
                icon.filterMode = FilterMode.Bilinear; icon.wrapMode = TextureWrapMode.Clamp;
                return icon;
            }

        }
    }

    /// <summary>The game's own money counter (top of the screen, "$12K"), brought up for a moment when a shot takes
    /// money, so it drops, shakes and flashes red as it does in the shop. In a level the game keeps it hidden; while
    /// this is up that's held off (see Patches.KeepMoneyShown).</summary>
    internal class MoneyShown : MonoBehaviour
    {
        internal static float Until;

        /// <summary>Everyone: the money (shared) just went down by this much, or is about to (the host's new total
        /// reaches the others first, Photon keeps one sender's messages in order).</summary>
        internal static void Spent(int cost)
        {
            var ui = CurrencyUI.instance;
            if (!ui || cost <= 0) return;
            if (!ui.GetComponent<MoneyShown>()) ui.gameObject.AddComponent<MoneyShown>();
            // what it showed before: the counter compares against it and flashes red when the money is lower
            if (Time.time >= Until) ui.prevHaulValue = SemiFunc.StatGetRunCurrency() + cost;
            Until = Time.time + 2.5f;
            ui.Show();
        }

        void Update()
        {
            if (Time.time < Until && CurrencyUI.instance) CurrencyUI.instance.Show();
        }
    }
}
