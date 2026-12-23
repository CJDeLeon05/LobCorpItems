using System.Collections.Generic;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// In the Name of Love and Hate, the Queen of Hatred's E.G.O. weapon (Lobotomy Corporation). A shop item built on
    /// REPO's handgun, held and fired like one, using its charge. Each shot is a magic bolt (a star) that flies far down
    /// the corridor: a monster it reaches is hurt and stops it; a player it passes is healed instead. Like Lob Corp's,
    /// each bolt rolls a colour: red, white or black (alike), or one time in ten pale, which also takes a share of
    /// the monster's own health and heals twice as much.
    /// The model is our own, after Lob Corp's weapon sprite; the star and the sound are Lob Corp's.
    /// </summary>
    internal class LoveHate : MonoBehaviour
    {
        internal const string PrefabName = "Item Love and Hate";
        internal const string DisplayName = "In the Name of Love and Hate";
        const string Mesh = "lovehate", ShotSound = "lovehate_shot";
        const float Speed = 30f, Reach = 45f, HitRadius = 0.9f, HealRadius = 0.8f;
        const float PaleShare = 0.15f;             // a pale bolt also takes this share of the monster's own health

        // Lob Corp's colours for the bolt's star (red, white, black, pale)
        static readonly Color[] Colours =
        {
            new Color(0.8f, 0.15f, 0.26f), new Color(0.94f, 0.93f, 0.75f), new Color(0.51f, 0.29f, 0.52f), new Color(0.25f, 0.8f, 0.75f),
        };

        internal static void BuildAndRegister()
        {
            const string basePath = "Items/Item Gun Handgun";
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (!basePrefab) throw new System.Exception($"Base item \"{basePath}\" not found. The game may have been updated.");
            Item baseItem = basePrefab.GetComponent<ItemAttributes>()?.item;
            if (!baseItem) throw new System.Exception($"\"{basePath}\" has no Item asset.");
            var go = Object.Instantiate(basePrefab, Loot.Holder(PrefabName).transform);
            go.name = PrefabName;

            // the handgun's model goes; the wand takes its place, held at the back of the rod
            var meshRoot = go.transform.Find("Mesh");
            if (meshRoot) foreach (var r in meshRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            else foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) if (r.transform != go.transform) r.enabled = false;
            var sword = Resources.Load<GameObject>("Items/Item Melee Sword");
            var swordMesh = sword ? sword.transform.Find("Mesh Healthy") : null;
            Material baseMat = swordMesh && swordMesh.GetComponent<MeshRenderer>() ? swordMesh.GetComponent<MeshRenderer>().sharedMaterial : null;
            var mesh = Assets.LoadMesh(Mesh);
            var albedo = Assets.LoadTexture(Mesh + "_albedo"); albedo.anisoLevel = 4;
            var mat = Assets.MakeMaterial(baseMat, DisplayName, albedo, 0.3f);
            if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
            var model = new GameObject("Love and Hate Mesh");
            model.transform.SetParent(meshRoot ? meshRoot : go.transform, false);
            var origin = new Vector3(0f, -0.02f, -0.06f);
            model.transform.localPosition = origin;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            model.AddComponent<MeshRenderer>().sharedMaterial = mat;

            // its body: a thin box for the rod, a flat one for the star and wings
            var b = mesh.bounds; b.center += origin;
            float starBack = b.max.z - 0.33f;
            var cols = go.transform.Find("Colliders");
            if (cols)
            {
                var list = new List<Transform>();
                foreach (Transform c in cols) list.Add(c);
                list.Sort((x, y) => string.CompareOrdinal(x.name, y.name));
                Place(list.Count > 0 ? list[0] : null, new Vector3(0f, origin.y, (b.min.z + starBack) / 2f), new Vector3(0.035f, 0.035f, starBack - b.min.z));
                Place(list.Count > 1 ? list[1] : null, new Vector3(0f, origin.y, (starBack + b.max.z) / 2f), new Vector3(0.08f, b.size.y * 0.8f, b.max.z - starBack));
                for (int i = 2; i < list.Count; i++) Object.DestroyImmediate(list[i].gameObject);
            }
            var muzzle = go.transform.Find("Gun Muzzle");
            if (!muzzle) { var gunC = go.GetComponent<ItemGun>(); muzzle = gunC ? gunC.gunMuzzle : null; }
            if (muzzle) muzzle.localPosition = new Vector3(0f, origin.y, b.max.z + 0.05f);
            Loot.FrameIcon(go, b);

            var item = Object.Instantiate(baseItem);
            item.name = PrefabName;
            item.itemName = DisplayName;
            item.itemNameLocalized = null;
            item.description = "E.G.O. extracted from Queen of Hatred. A magic wand surging with the lovely energy of a magical girl.";
            item.maxAmountInShop = 1;
            var value = Object.Instantiate(baseItem.value);
            value.name = "Value - " + DisplayName;
            value.valueMin = baseItem.value.valueMin * Plugin.LoveHatePrice.Value;
            value.valueMax = baseItem.value.valueMax * Plugin.LoveHatePrice.Value;
            item.value = value;
            Object.DontDestroyOnLoad(item); Object.DontDestroyOnLoad(value);
            go.GetComponent<ItemAttributes>().item = item;
            go.AddComponent<LoveHate>();
            if (REPOLib.Modules.Items.RegisterItem(go.GetComponent<ItemAttributes>()) == null)
                throw new System.Exception("REPOLib refused to register it (see REPOLib errors above).");
            Plugin.Log.LogInfo($"{DisplayName}: {Plugin.LoveHateDamage.Value} a bolt, heals {Plugin.LoveHateHeal.Value}, ${value.valueMin * 4f / 1000f:0.#}-{value.valueMax * 4f / 1000f:0.#}K in the shop (the handgun's x{Plugin.LoveHatePrice.Value}).");
        }

        static void Place(Transform t, Vector3 at, Vector3 size)
        {
            if (!t) return;
            t.localPosition = at; t.localRotation = Quaternion.identity; t.localScale = size;
        }

        // ------------------------------------------------------------------ firing

        ItemGun gun;
        PhysGrabObject grab;
        PhotonView view;
        ItemBattery battery;

        void Start()
        {
            gun = GetComponent<ItemGun>();
            if (gun) gun.gunRecoilForce = 0f;
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            battery = GetComponent<ItemBattery>();
        }

        /// <summary>The host: in place of the handgun's own shot (ItemGun.Shoot). False is a dry fire.</summary>
        internal bool HostShoot()
        {
            if (!Loot.InPlay) return false;
            if (!grab || !grab.grabbed) return false;                // vanilla misfires a dropped gun: not this one
            if (battery && battery.batteryLifeInt <= 0) return false;
            if (battery && gun)
            {
                if (gun.batteryDrainFullBar) battery.RemoveFullBar(gun.batteryDrainFullBars);
                else battery.batteryLife = Mathf.Max(0f, battery.batteryLife - gun.batteryDrain);
            }
            var muzzle = gun && gun.gunMuzzle ? gun.gunMuzzle : transform;
            float roll = Random.value;
            int colour = roll <= 0.3f ? 0 : roll <= 0.6f ? 1 : roll <= 0.9f ? 2 : 3;      // Lob Corp's odds
            var shooter = grab ? grab.lastPlayerGrabbing : null;
            int shooterId = shooter && shooter.photonView ? shooter.photonView.ViewID : -1;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(BoltRPC), RpcTarget.All, muzzle.position, muzzle.forward, colour, shooterId);
            else BoltRPC(muzzle.position, muzzle.forward, colour, shooterId);
            if (EnemyDirector.instance) EnemyDirector.instance.SetInvestigate(transform.position, 12f);
            if (SemiFunc.RunIsShop() && shooter) SemiFunc.PlayerShopKeeperShotGunHost(shooter);      // as any gun does
            Traverse.Create(gun).Method("StateSet", ItemGun.State.Reloading).GetValue();
            return true;
        }

        /// <summary>Everyone: the bolt flies; only the host's copy hurts and heals.</summary>
        [PunRPC]
        public void BoltRPC(Vector3 from, Vector3 dir, int colour, int shooterId)
        {
            var clip = Assets.LoadSound(ShotSound);
            if (clip) Assets.PlayAt(clip, from, 0.9f * Plugin.LoveHateVolume.Value, 25f);
            Bolt.Fire(from, dir.normalized, colour, shooterId);
        }

        // ------------------------------------------------------------------ the bolt (everyone)

        class Bolt : MonoBehaviour
        {
            static Mesh quad;
            static Texture2D starTex, glowTex;
            Vector3 dir; float travelled, spin; int colour; PlayerAvatar shooter;
            Transform star, glow; Material starMat, glowMat;
            readonly HashSet<PlayerAvatar> healed = new HashSet<PlayerAvatar>();
            bool done; float fade;
            readonly List<Spark> sparks = new List<Spark>();
            float sparkTimer;
            Light light;

            struct Spark { public Transform t; public Material m; public float age; public Vector3 drift; }

            internal static void Fire(Vector3 from, Vector3 dir, int colour, int shooterId)
            {
                var go = new GameObject("Love and Hate Bolt");
                go.transform.position = from;
                var b = go.AddComponent<Bolt>();
                b.dir = dir; b.colour = colour;
                var v = shooterId >= 0 ? PhotonView.Find(shooterId) : null;
                b.shooter = v ? v.GetComponent<PlayerAvatar>() : null;
                starTex ??= Assets.LoadTexture("lovehate_star");
                glowTex ??= Assets.LoadTexture("lovehate_glow");
                var c = Colours[colour];
                b.glow = b.Quad("Glow", glowTex, new Color(c.r, c.g, c.b, 0.55f), 0.7f, out b.glowMat);
                b.star = b.Quad("Star", starTex, Color.Lerp(c, Color.white, 0.25f), 0.42f, out b.starMat);
                var light = go.AddComponent<Light>(); light.color = c; light.range = 4f; light.intensity = 2.5f; b.light = light;
            }

            Transform Quad(string name, Texture2D tex, Color col, float size, out Material m)
            {
                if (!quad)
                {
                    quad = new Mesh { name = "Bolt Quad" };
                    quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
                    quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                    quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                    quad.RecalculateBounds();
                }
                var g = new GameObject(name); g.transform.SetParent(transform, false); g.transform.localScale = Vector3.one * size;
                g.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, color = col };
                r.sharedMaterial = m;
                return g.transform;
            }

            void Update()
            {
                var cam = Camera.main;
                float dt = Time.deltaTime;
                if (!done)
                {
                    float step = Mathf.Min(Speed * dt, Reach - travelled);
                    var from = transform.position;
                    // the level stops it (props and items don't)
                    float wall = step;
                    foreach (var h in Physics.RaycastAll(from, dir, step, LayerMask.GetMask("Default"), QueryTriggerInteraction.Ignore))
                        if (h.distance < wall && !h.collider.GetComponentInParent<PhysGrabObject>()) wall = h.distance;
                    if (Hits(from, wall, SemiFunc.IsMasterClientOrSingleplayer())) { done = true; }   // everyone stops at the monster; the host deals
                    transform.position = from + dir * wall;
                    travelled += wall;
                    if (wall < step - 1e-4f || travelled >= Reach - 1e-3f) done = true;
                }
                else
                {
                    fade += dt / 0.25f;
                    if (fade >= 1f && sparks.Count == 0) { Destroy(gameObject); return; }
                }

                spin += dt * 360f;
                float burst = done ? 1f + fade * 1.2f : 1f;
                float a = done ? Mathf.Clamp01(1f - fade) : 1f;
                if (cam)
                {
                    var look = Quaternion.LookRotation(transform.position - cam.transform.position);
                    star.rotation = look * Quaternion.Euler(0f, 0f, spin); glow.rotation = look;
                    star.localScale = Vector3.one * 0.42f * burst; glow.localScale = Vector3.one * 0.7f * burst;
                }
                var sc = starMat.color; sc.a = a; starMat.color = sc;
                var gc = glowMat.color; gc.a = 0.55f * a; glowMat.color = gc;
                if (light) light.intensity = 2.5f * a;
                Sparks(dt, cam);
            }

            /// <summary>Lob Corp's trail: little pink and cyan stars left behind, drifting and fading.</summary>
            void Sparks(float dt, Camera cam)
            {
                sparkTimer -= dt;
                if (!done && sparkTimer <= 0f)
                {
                    sparkTimer = 0.025f;
                    var col = Random.value < 0.5f ? new Color(1f, 0f, 0.93f) : new Color(0f, 0.83f, 1f);
                    var g = new GameObject("Spark"); g.transform.position = transform.position + Random.insideUnitSphere * 0.12f;
                    g.AddComponent<MeshFilter>().sharedMesh = quad;
                    var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = starTex, color = col };
                    r.sharedMaterial = m;
                    sparks.Add(new Spark { t = g.transform, m = m, age = 0f, drift = Random.insideUnitSphere * 0.4f });
                }
                for (int i = sparks.Count - 1; i >= 0; i--)
                {
                    var s = sparks[i]; s.age += dt / 0.6f;
                    if (s.age >= 1f || !s.t) { if (s.t) Destroy(s.t.gameObject); if (s.m) Destroy(s.m); sparks.RemoveAt(i); continue; }
                    s.t.position += s.drift * dt;
                    if (cam) s.t.rotation = Quaternion.LookRotation(s.t.position - cam.transform.position) * Quaternion.Euler(0f, 0f, s.age * 200f);
                    s.t.localScale = Vector3.one * 0.12f * (1f - s.age);
                    var c = s.m.color; c.a = 1f - s.age; s.m.color = c;
                    sparks[i] = s;
                }
            }

            /// <summary>The host, along this frame's stretch: players passed are healed; the first monster is hurt and
            /// stops the bolt (true).</summary>
            /// <summary>Whether a monster stops it here; with <paramref name="deal"/> (the host), also the heals and the damage.</summary>
            bool Hits(Vector3 from, float len, bool deal)
            {
                bool Near(Vector3 p, float radius, out float t)
                {
                    t = Vector3.Dot(p - from, dir);
                    return t > -radius && t < len + radius && (p - (from + dir * Mathf.Clamp(t, 0f, len))).sqrMagnitude < radius * radius;
                }
                bool pale = colour == 3;
                // outside a level it heals nobody: no free healing off the shop's shelf
                if (deal && SemiFunc.RunIsLevel()) foreach (var p in SemiFunc.PlayerGetList())
                {
                    if (!p || p == shooter || p.isDisabled || p.deadSet || !p.playerHealth || healed.Contains(p)) continue;
                    if (Near(p.transform.position + Vector3.up * 1.0f, HealRadius, out _) || Near(p.transform.position + Vector3.up * 0.4f, HealRadius, out _))
                    {
                        healed.Add(p);
                        p.playerHealth.HealOther(Mathf.Max(0, Plugin.LoveHateHeal.Value) * (pale ? 2 : 1), true);
                    }
                }
                if (!EnemyDirector.instance) return false;
                EnemyHealth best = null; float bestT = float.MaxValue;
                foreach (var ep in EnemyDirector.instance.enemiesSpawned)
                {
                    var e = ep ? ep.Enemy : null;
                    if (!e || !e.HasHealth || !e.Health || e.Health.dead || !ep.gameObject.activeInHierarchy) continue;
                    var c = e.CenterTransform ? e.CenterTransform.position : e.transform.position;
                    if (Near(c, HitRadius, out float t) && t < bestT) { best = e.Health; bestT = t; }
                }
                if (!best) return false;
                if (!deal) return true;
                int dmg = Mathf.Max(0, Plugin.LoveHateDamage.Value);
                if (pale) dmg += Mathf.RoundToInt(best.health * PaleShare);
                best.Hurt(dmg, dir);
                return true;
            }

            void OnDestroy()
            {
                if (starMat) Destroy(starMat); if (glowMat) Destroy(glowMat);
                foreach (var s in sparks) { if (s.t) Destroy(s.t.gameObject); if (s.m) Destroy(s.m); }
            }
        }
    }
}
