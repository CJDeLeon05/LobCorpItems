using System.Collections.Generic;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// "You're Bald..." (ZAYIN): a floating orb with a face. It wants everyone bald. Stay near it with hair on your head
    /// (a hat, or anything on the top of your head) and after a few seconds it is gone, for good: it really comes off
    /// your saved cosmetics, with a twinkle on your head. When nobody has any left, the whole place shines.
    /// It shows the state of things: half black while someone still has hair, its hair coming away while it works on
    /// someone, plain and bald when everyone is.
    /// Each player's game takes its own player's hair; every game watches everyone's cosmetics for the rest.
    /// </summary>
    internal class Bald : MonoBehaviour
    {
        internal const string LootName = "Valuable Bald";
        internal const string DisplayName = "You're Bald...";
        const string Mesh = "bald", Sound = "bald_special", Sparkle = "bald_sparkle", Glow = "bald_glow";
        static readonly string[] Faces = { "bald_bald", "bald_balding", "bald_notbald" };   // the order of Form
        enum Form { Bald, Balding, NotBald }
        const float Radius = 0.17f, Height = 2 * Radius;

        /// <summary>What counts as hair: whatever sits on the top of the head.</summary>
        static readonly SemiFunc.CosmeticType[] HairTypes = { SemiFunc.CosmeticType.Hat, SemiFunc.CosmeticType.HeadTopMesh, SemiFunc.CosmeticType.HeadTopOverlay };
        static bool IsHair(SemiFunc.CosmeticType t) => System.Array.IndexOf(HairTypes, t) >= 0;

        static Material[] faceMats;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, LootName, out var baseMat, out var box);
            Loot.LookLike(go, Loot.SolidSmall, ref baseMat);
            Loot.Feel(go, "Light", "Strong", null);

            faceMats = new Material[Faces.Length];
            for (int i = 0; i < Faces.Length; i++)
            {
                var flat = Assets.LoadTexture(Faces[i]);
                flat.filterMode = FilterMode.Trilinear; flat.anisoLevel = 4;
                faceMats[i] = Assets.MakeMaterial(baseMat, "You're Bald " + Faces[i], flat, 0.75f);   // a polished dome
            }

            var model = new GameObject("Bald Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = faceMats[(int)Form.NotBald];

            Loot.FitBox(box, new Bounds(new Vector3(0f, Radius, 0f), Vector3.one * Height * 0.9f));
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.BaldValueMin.Value, Plugin.BaldValueMax.Value, DisplayName);
            go.AddComponent<Bald>();
            Loot.Register(go, Plugin.BaldSpawns.Value);
        }

        PhysGrabObject grab;
        Collider[] mine;
        Transform model;
        MeshRenderer face;
        float bobPhase, working, spin;
        bool started;
        bool wasAllBald;
        bool shavedSomeone;         // it has its own hair until it has taken someone's
        readonly Dictionary<PlayerAvatar, bool> hadHair = new Dictionary<PlayerAvatar, bool>();

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            mine = GetComponentsInChildren<Collider>(true);
            model = transform.Find("Bald Model");
            face = model ? model.GetComponent<MeshRenderer>() : null;
            bobPhase = Random.Range(0f, 10f);
        }

        // ------------------------------------------------------------------ hair

        /// <summary>Whether a player has anything on the top of their head, as everyone's game sees it.</summary>
        static bool HasHair(PlayerAvatar p)
        {
            if (p.isLocal && MetaManager.instance) return MyHair().Count > 0;
            var pc = p.playerCosmetics;
            if (!pc || pc.cosmeticEquipped == null) return false;
            foreach (var c in pc.cosmeticEquipped) if (c && IsHair(c.type)) return true;
            return false;
        }

        /// <summary>This player's own hair, from their saved cosmetics.</summary>
        static List<CosmeticAsset> MyHair()
        {
            var list = new List<CosmeticAsset>();
            var mm = MetaManager.instance;
            if (!mm) return list;
            foreach (int i in mm.cosmeticEquipped)
            {
                if (i < 0 || i >= mm.cosmeticAssets.Count) continue;
                var a = mm.cosmeticAssets[i];
                if (a && IsHair(a.type)) list.Add(a);
            }
            return list;
        }

        /// <summary>Take this player's hair: off their saved cosmetics, saved, and shown to everyone.</summary>
        static void ShaveMe()
        {
            var mm = MetaManager.instance;
            if (!mm) return;
            foreach (var a in MyHair()) mm.CosmeticUnequip(a, false);
            mm.Save();
            mm.CosmeticPlayerUpdateLocal(true, true);
            Tell.Local("You're bald!");
        }

        /// <summary>Close enough to touch: measured to the nearest part of the player, feet to the top of the head.</summary>
        bool Near(PlayerAvatar p)
        {
            if (!p) return false;
            Vector3 feet = p.transform.position, m = Middle;
            Vector3 body = new Vector3(feet.x, Mathf.Clamp(m.y, feet.y, feet.y + 1.7f), feet.z);
            float r = Plugin.BaldRange.Value + Radius;
            return (body - m).sqrMagnitude < r * r;
        }

        Vector3 Middle => model ? model.position + Vector3.up * Radius : transform.position;

        static bool Alive(PlayerAvatar p) => p && !p.isDisabled && !p.deadSet;

        static string hint;
        /// <summary>"Bald is awesome! [E]": the game's own label for a thing you can use, with the player's own key.</summary>
        static string Hint => hint ??= DisplayName + " - " + "Bald is awesome! <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        float calledUntil, nextCall;

        void Update()
        {
            Tell.Tick();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (!SemiFunc.RunIsLevel()) return;

            // held, it can call for it: everyone, everywhere, bald
            if (grab && grab.grabbedLocal && Time.time >= nextCall && PlayerController.instance && PlayerController.instance.InputDisableTimer <= 0f
                && SemiFunc.InputDown(InputKey.Interact))
            {
                nextCall = Time.time + 3f;
                var view = GetComponent<Photon.Pun.PhotonView>();
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(EveryoneBaldRPC), Photon.Pun.RpcTarget.All);
                else EveryoneBaldRPC();
            }
            var players = SemiFunc.PlayerGetList();
            if (players == null) return;

            // our own player: near it with hair, the clippers start; long enough, and it's gone
            var me = PlayerAvatar.instance;
            bool beingDone = Alive(me) && Near(me) && HasHair(me);
            working = beingDone ? working + Time.deltaTime : Mathf.Max(0f, working - Time.deltaTime);
            if (beingDone && working >= Plugin.BaldSeconds.Value) { working = 0f; ShaveMe(); }

            // everyone: who has hair, who is near, who just lost it
            bool anyHair = false, anyNearHair = false;
            PlayerAvatar target = null; float best = float.MaxValue;
            foreach (var p in players)
            {
                if (!p) continue;
                bool hair = HasHair(p);
                if (started && hadHair.TryGetValue(p, out bool before) && before && !hair && (Near(p) || Time.time < calledUntil))
                {
                    HeadShine(p, 1f);
                    shavedSomeone = true;
                    Assets.Play(Assets.LoadSound(Sound), transform, Plugin.BaldVolume.Value, 15f);
                }
                hadHair[p] = hair;
                if (!hair) continue;
                anyHair = true;                          // the dead keep their hair too, till they're back
                if (!Alive(p)) continue;
                float d = (p.transform.position - Middle).sqrMagnitude;
                if (Near(p)) anyNearHair = true;
                if (d < best) { best = d; target = p; }
            }
            bool allBald = !anyHair && players.Count > 0;
            if (started && allBald && !wasAllBald) Radiance(players);
            wasAllBald = allBald;
            started = true;

            var form = anyNearHair ? Form.Balding : anyHair || !shavedSomeone ? Form.NotBald : Form.Bald;
            if (face && faceMats != null && face.sharedMaterial != faceMats[(int)form]) face.sharedMaterial = faceMats[(int)form];

            // it turns its face to the nearest head of hair; with none left, it drifts round, content
            if (model)
            {
                Quaternion want;
                if (target)
                {
                    Vector3 to = target.transform.position - model.position; to.y = 0f;
                    want = to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to.normalized, Vector3.up) : model.rotation;
                    want = Quaternion.Inverse(transform.rotation) * want;
                    want = Quaternion.Euler(0f, want.eulerAngles.y, 0f);
                }
                else { spin += 20f * Time.deltaTime; want = Quaternion.Euler(0f, spin, 0f); }
                model.localRotation = Quaternion.Slerp(model.localRotation, want, 1f - Mathf.Exp(-3f * Time.deltaTime));
            }
        }

        /// <summary>Everyone's game: the call went out. Our own hair goes, wherever we are; every head that loses its hair
        /// in the next few seconds shines, near it or not.</summary>
        [Photon.Pun.PunRPC]
        public void EveryoneBaldRPC()
        {
            calledUntil = Time.time + 5f;
            shavedSomeone = true;
            Burst(transform, Vector3.up * Radius, 0.5f, 10, 1.6f, 4f, 6f);
            if (MyHair().Count > 0) ShaveMe();
        }

        // ------------------------------------------------------------------ shine

        static Transform Head(PlayerAvatar p)
        {
            var v = p ? p.playerAvatarVisuals : null;
            return v && v.attachPointTopHeadMiddle ? v.attachPointTopHeadMiddle : p ? p.transform : null;
        }

        /// <summary>A twinkle on a freshly bald head: a soft glow, a few four-pointed stars and a flash of light.</summary>
        static void HeadShine(PlayerAvatar p, float strength)
        {
            var head = Head(p);
            if (!head) return;
            var at = head == p.transform ? Vector3.up * 1.6f : Vector3.up * 0.05f;
            Burst(head, at, 0.35f * strength, 7, 0.9f * strength, 2.5f * strength, 2.5f);
        }

        /// <summary>Everyone is bald: every head shines, and so does it, brightly.</summary>
        void Radiance(List<PlayerAvatar> players)
        {
            foreach (var p in players) if (p) HeadShine(p, 1.4f);
            Burst(transform, Vector3.up * Radius, 1.6f, 26, 5f, 8f, 12f);
            // and everyone sees it, wherever they are: a golden flash over the view, a light round them
            var cam = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main;
            if (cam)
            {
                var g = new GameObject("You're Bald Radiance");
                g.transform.SetParent(cam.transform, false);
                g.transform.localPosition = Vector3.forward * 0.4f;
                Particles(g, Glow, 1, 0f, 2.6f, 2.2f);
                Particles(g, Sparkle, 14, 0.35f, 0.12f, 1.8f);
                var l = g.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, 0.95f, 0.75f); l.range = 14f; l.intensity = 4f;
                g.AddComponent<Fade>().light = l;
                Destroy(g, 3f);
            }
            Assets.Play(Assets.LoadSound(Sound), transform, Plugin.BaldVolume.Value, 30f);
            Tell.Local("Everyone is bald!");
        }

        static void Burst(Transform parent, Vector3 local, float spread, int stars, float glowSize, float light, float lightRange)
        {
            var g = new GameObject("You're Bald Shine");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = local;
            Particles(g, Glow, 1, 0f, glowSize, 1.1f);
            Particles(g, Sparkle, stars, spread, 0.18f + spread * 0.12f, 1.4f);
            var l = g.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.95f, 0.75f); l.range = lightRange; l.intensity = light;
            g.AddComponent<Fade>().light = l;
            Destroy(g, 2.5f);
        }

        static void Particles(GameObject g, string tex, int count, float spread, float size, float life)
        {
            var h = new GameObject(tex);
            h.transform.SetParent(g.transform, false);
            var ps = h.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.duration = 0.3f; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = spread > 0 ? new ParticleSystem.MinMaxCurve(0.02f, 0.15f) : new ParticleSystem.MinMaxCurve(0f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startRotation = 0f;
            main.startColor = Color.white;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
            em.SetBursts(spread > 0
                ? new[] { new ParticleSystem.Burst(0f, (short)(count / 2)), new ParticleSystem.Burst(0.25f, (short)(count - count / 2)) }
                : new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape; sh.enabled = spread > 0; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Max(spread, 0.01f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
            var r = h.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = Fx.Mat(tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 5f;
            ps.Play();
        }

        class Fade : MonoBehaviour
        {
            internal Light light;
            float start, t0;
            void Start() { t0 = Time.time; start = light ? light.intensity : 0f; }
            void Update() { if (light) light.intensity = start * Mathf.Clamp01(1f - (Time.time - t0) / 2f); }
        }

        // ------------------------------------------------------------------ floating (host)

        bool Held => grab && grab.playerGrabbing.Count > 0;
        bool InCart => grab && grab.impactDetector && grab.impactDetector.inCart;

        void FixedUpdate()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel() || !grab || !grab.rb) return;
            var rb = grab.rb;
            if (Held) { grab.OverrideZeroGravity(0.2f); return; }
            if (rb.isKinematic || InCart) return;

            float ground = Nearest(rb.position + Vector3.up * 0.2f, Vector3.down, 3.5f, out bool hasGround);
            if (!hasGround) return;
            float ceiling = Nearest(rb.position + Vector3.up * Height, Vector3.up, 3f, out bool hasCeiling);
            float target = ground + Plugin.BaldHover.Value;
            if (hasCeiling) target = Mathf.Min(target, ceiling - Height - 0.1f);
            target = Mathf.Max(target, ground + 0.05f) + Mathf.Sin((Time.time + bobPhase) * 1.3f) * 0.06f;

            float err = target - rb.position.y, vy = rb.linearVelocity.y;
            Vector3 lift = Vector3.up * (Mathf.Clamp(err, -0.8f, 0.8f) * 30f - vy * 7f);
            if (rb.useGravity) lift -= Physics.gravity;
            rb.AddForce(lift, ForceMode.Acceleration);
            Vector3 hv = rb.linearVelocity; hv.y = 0f;
            rb.AddForce(-hv * 2.5f, ForceMode.Acceleration);
            Vector3 tilt = Vector3.Cross(rb.rotation * Vector3.up, Vector3.up);
            rb.AddTorque(tilt * 25f - rb.angularVelocity * 4f, ForceMode.Acceleration);
        }

        float Nearest(Vector3 from, Vector3 dir, float range, out bool found)
        {
            float y = 0f, best = range; found = false;
            foreach (var hit in Physics.RaycastAll(from, dir, range, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || System.Array.IndexOf(mine, hit.collider) >= 0) continue;
                if (hit.collider.GetComponentInParent<PlayerAvatar>() || hit.collider.GetComponentInParent<PlayerController>()) continue;
                best = hit.distance; y = hit.point.y; found = true;
            }
            return y;
        }
    }
}
