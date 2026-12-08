using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// O-03-03, One Sin and Hundreds of Good Deeds: a skull on a cross that floats, sings his hymn and glows with a golden halo.
    /// A big valuable on a clone of a vanilla one. The host keeps him afloat; each player's own game watches that player.
    /// </summary>
    internal class OneSin : MonoBehaviour
    {
        internal const string LootName = "Valuable OneBadManyGood";
        internal const string DisplayName = "One Sin and Hundreds of Good Deeds";
        const string Mesh = "onesin", Halo = "onesin_halo", Hymn = "onesin_hymn", Confess = "onesin_confess";
        const float Size = 1.2f;                               // the model, scaled up in game
        const float Height = 1.093f * Size, Centre = 0.43f * Size;   // base at y 0; the skull's middle

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Feel(go, "Medium", "Strong", null);

            var model = new GameObject("One Sin Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = Vector3.one * Size;
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, "One Sin", Assets.LoadPalette(Mesh + "_albedo"), 0f);
            var mr = model.GetComponent<MeshRenderer>().sharedMaterial;
            if (mr.HasProperty("_FresnelAmount")) mr.SetFloat("_FresnelAmount", 0f);   // old dry bone: no sheen

            // A cross and a skull: three boxes, so he isn't a solid block a metre wide.
            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.42f, 0f) * Size, new Vector3(0.56f, 0.62f, 0.6f) * Size));         // skull
            Loot.AddBox(box, new Bounds(new Vector3(0f, 0.52f, -0.03f) * Size, new Vector3(1.07f, 0.2f, 0.18f) * Size));     // arms
            Loot.AddBox(box, new Bounds(new Vector3(0f, Height / 2f, 0f), new Vector3(0.24f * Size, Height, 0.12f * Size)));  // post

            Loot.SetValue(go, ValuableVolume.Type.Big, Plugin.OneSinValueMin.Value, Plugin.OneSinValueMax.Value, DisplayName);

            go.AddComponent<Settle>();                 // a spot it really fits (big loot ends up in walls)
            go.AddComponent<OneSin>();
            Loot.Register(go, Plugin.OneSinSpawns.Value);
        }

        PhysGrabObject grab;
        Collider[] mine;
        float bobPhase;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            mine = GetComponentsInChildren<Collider>(true);
            bobPhase = Random.Range(0f, 10f);
            Assets.Loop(Assets.LoadSound(Hymn), transform, Plugin.OneSinHymnVolume.Value, 12f);
            MakeHalo();
        }

        // ------------------------------------------------------------------ halo

        /// <summary>Golden rings that swell out from his middle and fade, one a second (timings and colours from the game).</summary>
        void MakeHalo()
        {
            var h = new GameObject("One Sin Halo");
            h.transform.SetParent(transform, false);
            h.transform.localPosition = new Vector3(0f, Centre, 0f);
            var ps = h.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 6f;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = 2.6f * Size;                       // full size; the curve below grows it from nothing
            main.startRotation = 0f;
            main.maxParticles = 4;
            main.startColor = new Color(1f, 0.99f, 0.58f, 0.27f);   // 30% fainter than the game's 0.38: easier to see through
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.playOnAwake = true;

            var em = ps.emission; em.enabled = true; em.rateOverTime = 1f;
            var sh = ps.shape; sh.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.48f, 0.73f), new Keyframe(1f, 1f)));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.29f), new GradientAlphaKey(0.69f, 0.66f), new GradientAlphaKey(0f, 0.98f) });
            col.color = g;

            var r = h.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.alignment = ParticleSystemRenderSpace.View;
            r.sharedMaterial = Fx.Mat(Halo);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 5f;
            ps.Play();
        }

        // ------------------------------------------------------------------ floating (host)

        bool Held => grab && grab.playerGrabbing.Count > 0;
        bool InCart => grab && grab.impactDetector && grab.impactDetector.inCart;

        void FixedUpdate()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel() || !grab || !grab.rb) return;
            var rb = grab.rb;
            // Held, he stays weightless (he floats in your hands, rather than dropping like the lump he is);
            // let go, and he finds his height again.
            if (Held) { grab.OverrideZeroGravity(0.2f); return; }
            if (rb.isKinematic || InCart) return;

            float ground = Nearest(rb.position + Vector3.up * 0.3f, Vector3.down, 3.5f, out bool hasGround);
            if (!hasGround) return;   // over a drop: let him fall
            float ceiling = Nearest(rb.position + Vector3.up * Height * 0.5f, Vector3.up, 3f, out bool hasCeiling);
            float target = ground + Plugin.OneSinHover.Value;
            if (hasCeiling) target = Mathf.Min(target, ceiling - Height - 0.1f);
            target = Mathf.Max(target, ground + 0.05f) + Mathf.Sin((Time.time + bobPhase) * 1.1f) * 0.05f;

            float err = target - rb.position.y, vy = rb.linearVelocity.y;
            Vector3 lift = Vector3.up * (Mathf.Clamp(err, -0.8f, 0.8f) * 30f - vy * 7f);
            if (rb.useGravity) lift -= Physics.gravity;
            rb.AddForce(lift, ForceMode.Acceleration);

            // Drift to a stop, and right himself: upright, turning slowly back if knocked.
            Vector3 hv = rb.linearVelocity; hv.y = 0f;
            rb.AddForce(-hv * 2.5f, ForceMode.Acceleration);
            Vector3 tilt = Vector3.Cross(rb.rotation * Vector3.up, Vector3.up);
            rb.AddTorque(tilt * 25f - rb.angularVelocity * 4f, ForceMode.Acceleration);
        }

        /// <summary>Height of the nearest thing along a vertical ray that isn't him or a player.</summary>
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

        // ------------------------------------------------------------------ confession (each player's own game)

        float kneeling;
        bool confessed;      // already confessed once while kneeling this time

        void Update()
        {
            Tell.Tick();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, DisplayName);
            if (!SemiFunc.RunIsLevel()) return;

            var me = PlayerAvatar.instance;
            var pc = PlayerController.instance;
            var cam = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main;
            bool confessing = me && pc && cam && !me.isDisabled && !me.isTumbling && pc.Crouching
                              && cam.transform.forward.y < -0.6f                      // looking down, about 37 degrees or more
                              && Near(me.transform.position);
            if (!confessing) { kneeling = 0f; confessed = false; return; }

            // the first confession comes quickly; keep kneeling and the next ones take longer
            kneeling += Time.deltaTime;
            if (kneeling < (confessed ? Plugin.OneSinKneelSeconds.Value : Plugin.OneSinFirstSeconds.Value)) return;
            kneeling = 0f; confessed = true;

            var hp = me.playerHealth;
            if (hp && hp.health < hp.maxHealth) hp.Heal(Plugin.OneSinHeal.Value, true);   // our own player: no RPC needed
            else if (hp)
            {
                // full already: the game's heal does nothing then, not even its flash, so show the confession anyway
                if (CameraGlitch.Instance) CameraGlitch.Instance.PlayShortHeal();
                hp.SetMaterialGreen();
            }
            pc.EnergyCurrent = pc.EnergyStart;
            Assets.Play(Assets.LoadSound(Confess), transform, 0.8f, 12f);
            Tell.Local("Your sins are forgiven.");
        }

        bool Near(Vector3 player)
        {
            Vector3 d = player - (transform.position + transform.up * Centre);
            float r = Plugin.OneSinRange.Value;
            return new Vector2(d.x, d.z).sqrMagnitude < r * r && Mathf.Abs(d.y) < 2.5f;
        }
    }
}
