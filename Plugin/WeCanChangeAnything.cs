using System.Collections;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// "We Can Change Anything": a semibot-shaped iron maiden, a little taller than a player. Loot. Hold it and press
    /// [E] and it takes you: its doors swing open, you're inside, they shut. You can't get out. Its screws turn faster
    /// and faster, each turn hurting the same (every 2 - 0.1n s; the hurt doesn't grow, the turns just come faster), and each turn it's worth 2%
    /// more. When you die it opens and spits your head out, and its inside is red from then on.
    /// The host counts the turns and the money; the one inside takes the hurt in their own game, so their own health
    /// and death work as usual.
    /// </summary>
    internal class WeCanChangeAnything : MonoBehaviour
    {
        internal const string LootName = "Valuable We Can Change Anything";
        internal const string DisplayName = "We Can Change Anything";
        const string Left = "maiden_left", Right = "maiden_right", Albedo = "maiden_albedo", Bloody = "maiden_bloody";
        const string StartSound = "maiden_start", TickSound = "maiden_tick", GasSound = "maiden_gas", EndSound = "maiden_end";
        const float HingeZ = 0.55f;           // the hinge, behind its head (the meshes' origin)
        const float OpenAngle = 100f;
        static readonly Vector3 Inside = new Vector3(0f, 0.06f, 0f);     // where the one inside stands

        static Material clean, bloody;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Mass(go, 5f);
            clean = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadPalette(Albedo), 0.35f);
            bloody = Assets.MakeMaterial(baseMat, DisplayName + " Bloody", Assets.LoadPalette(Bloody), 0.45f);

            var model = new GameObject("Maiden Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            Door(model.transform, "Left Door", Left, go.layer);
            Door(model.transform, "Right Door", Right, go.layer);

            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.45f, 0f), new Vector3(0.78f, 0.9f, 0.78f)));          // its body
            Loot.AddBox(box, new Bounds(new Vector3(0f, 1.31f, 0f), new Vector3(1.0f, 0.95f, 1.0f)));           // its head
            Loot.SetValue(go, ValuableVolume.Type.VeryTall, Plugin.MaidenValueMin.Value, Plugin.MaidenValueMax.Value, DisplayName);
            go.AddComponent<Settle>();                 // a spot it really fits (big loot ends up in walls)
            go.AddComponent<WeCanChangeAnything>();
            Loot.Register(go, Plugin.MaidenSpawns.Value);
        }

        static void Door(Transform parent, string name, string mesh, int layer)
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(0f, 0f, HingeZ);
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            g.AddComponent<MeshRenderer>().sharedMaterial = clean;
        }

        PhysGrabObject grab;
        PhotonView view;
        ValuableObject valuable;
        Transform leftDoor, rightDoor;
        MeshRenderer[] doors;
        Collider[] mine;

        PlayerAvatar inside;            // who it has, as everyone sees it
        int ticks;
        float nextTick, open, openTarget, shutAt;
        bool spitting, isBloody;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            valuable = GetComponent<ValuableObject>();
            var model = transform.Find("Maiden Model");
            leftDoor = model ? model.Find("Left Door") : null;
            rightDoor = model ? model.Find("Right Door") : null;
            doors = model ? model.GetComponentsInChildren<MeshRenderer>(true) : new MeshRenderer[0];
            mine = GetComponentsInChildren<Collider>(true);
        }

        static string hint;
        static string Hint => hint ??= DisplayName + " - " + "Step inside <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        void Update()
        {
            Tell.Tick();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null && !inside)
                ItemInfoUI.instance.ItemInfoText(null, Hint);

            // held, [E]: it takes you
            if (!inside && SemiFunc.RunIsLevel() && grab && grab.grabbedLocal && SemiFunc.InputDown(InputKey.Interact)
                && PlayerAvatar.instance && !PlayerAvatar.instance.deadSet)
            {
                int me = PlayerAvatar.instance.photonView ? PlayerAvatar.instance.photonView.ViewID : -1;
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(StepInRPC), RpcTarget.MasterClient, me);
                else StepInRPC(me);
            }

            // the doors
            open = Mathf.MoveTowards(open, openTarget, Time.deltaTime * OpenAngle * 5f);
            if (openTarget > 0f && Time.time >= shutAt) openTarget = 0f;
            if (leftDoor) leftDoor.localRotation = Quaternion.Euler(0f, open, 0f);
            if (rightDoor) rightDoor.localRotation = Quaternion.Euler(0f, -open, 0f);

            if (!inside) return;
            if (!inside.gameObject || !inside.isActiveAndEnabled && !inside.deadSet) { Let(); return; }

            if (inside.isLocal && !inside.deadSet) Hold();
            if (IsHost) Turn();
        }

        void FixedUpdate() { if (inside && inside.isLocal && !inside.deadSet) Hold(); }

        // ------------------------------------------------------------------ the host

        [PunRPC]
        public void StepInRPC(int who)
        {
            if (!IsHost || inside || spitting || !SemiFunc.RunIsLevel()) return;
            var p = WhoIs(who);
            if (!p || p.deadSet || p.isDisabled) return;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(TakeRPC), RpcTarget.All, who);
            else TakeRPC(who);
        }

        /// <summary>Host, every frame while it has someone: the screws turn, faster each time.</summary>
        void Turn()
        {
            if (spitting) return;
            if (inside.deadSet) { StartCoroutine(Spit(inside)); return; }
            if (Time.time < nextTick) return;
            int n = ticks + 1;
            nextTick = Time.time + Mathf.Max(0.1f, 2f - 0.1f * n);
            // a player's first 100 health is what counts: at the defaults that's 20 turns, twice the value
            if (valuable && (n - 1) * Mathf.Max(1, Plugin.MaidenDamage.Value) < 100)
            {
                float v = valuable.dollarValueCurrent * (1f + Plugin.MaidenValuePerTick.Value / 100f);
                valuable.dollarValueOriginal = v; valuable.dollarValueCurrent = v;
                if (SemiFunc.IsMultiplayer()) valuable.photonView.RPC("DollarValueSetRPC", RpcTarget.Others, v);
            }
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(TickRPC), RpcTarget.All, n);
            else TickRPC(n);
        }

        /// <summary>Host: they're dead. It opens and spits their head out, and is red inside from now on.</summary>
        IEnumerator Spit(PlayerAvatar p)
        {
            spitting = true;
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(DoneRPC), RpcTarget.All);
            else DoneRPC();
            // the game puts the head where they died; once it lets go of it, out it comes
            float until = Time.time + 3f;
            var head = p ? p.playerDeathHead : null;
            while (Time.time < until && (!head || !head.triggered || head.triggeredTimer > 0f)) { yield return null; head = p ? p.playerDeathHead : null; }
            yield return new WaitForSeconds(0.35f);
            if (head && head.physGrabObject && head.physGrabObject.rb)
            {
                var pgo = head.physGrabObject;
                Vector3 front = -transform.forward;
                pgo.Teleport(transform.position + Vector3.up * 1.1f + front * 0.75f, Quaternion.LookRotation(front));
                yield return new WaitForFixedUpdate();
                pgo.rb.AddForce((front + Vector3.up * 0.5f) * 4f, ForceMode.Impulse);
                pgo.rb.AddTorque(Random.onUnitSphere * 0.5f, ForceMode.Impulse);
            }
            yield return new WaitForSeconds(1.5f);
            spitting = false;
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        public void TakeRPC(int who)
        {
            var p = WhoIs(who);
            if (!p) return;
            inside = p; ticks = 0; nextTick = Time.time + 2f;
            Swing(0.6f);
            Assets.Play(Assets.LoadSound(StartSound), transform, Plugin.MaidenVolume.Value, 20f);
            Ignore(p, true);
            if (p.isLocal)
            {
                // let go of it first: we're going in
                if (PhysGrabber.instance && PhysGrabber.instance.grabbed && grab && PhysGrabber.instance.grabbedPhysGrabObject == grab)
                    PhysGrabber.instance.ReleaseObject(grab.photonView ? grab.photonView.ViewID : -1, 0.5f);
                Tell.Local("It won't open.", 4f);
            }
        }

        [PunRPC]
        public void TickRPC(int n)
        {
            ticks = n;
            Assets.Play(Assets.LoadSound(TickSound), transform, Plugin.MaidenVolume.Value, 15f);
            if (inside && inside.isLocal && !inside.deadSet && inside.playerHealth)
            {
                int dmg = Mathf.Max(1, Plugin.MaidenDamage.Value);     // the same every turn; only the turns quicken
                inside.playerHealth.Hurt(dmg, false);
            }
        }

        [PunRPC]
        public void DoneRPC()
        {
            Swing(2.2f);
            Assets.Play(Assets.LoadSound(GasSound), transform, Plugin.MaidenVolume.Value, 20f);
            Assets.Play(Assets.LoadSound(EndSound), transform, Plugin.MaidenVolume.Value, 20f);
            if (!isBloody) { isBloody = true; foreach (var r in doors) if (r) r.sharedMaterial = bloody; }
            Mist();
            Let();
        }

        void Let()
        {
            if (inside) Ignore(inside, false);
            inside = null; ticks = 0;
        }

        void Swing(float seconds) { openTarget = OpenAngle; shutAt = Time.time + seconds; }

        /// <summary>The one inside and the maiden pass through each other (they're in it, not pushing it about).</summary>
        void Ignore(PlayerAvatar p, bool on)
        {
            if (mine == null) mine = GetComponentsInChildren<Collider>(true);
            var theirs = new System.Collections.Generic.List<Collider>(p.GetComponentsInChildren<Collider>(true));
            if (p.isLocal && PlayerController.instance) theirs.AddRange(PlayerController.instance.GetComponentsInChildren<Collider>(true));
            foreach (var a in mine)
                foreach (var b in theirs)
                    if (a && b) Physics.IgnoreCollision(a, b, on);
        }

        /// <summary>Our own player, inside: kept there, whoever carries it wherever. There's no getting out.</summary>
        void Hold()
        {
            var pc = PlayerController.instance;
            if (!pc) return;
            pc.InputDisable(0.2f);
            Vector3 at = transform.TransformPoint(Inside);
            pc.transform.position = at;
            if (pc.rb) { pc.rb.position = at; pc.rb.linearVelocity = Vector3.zero; }
            var me = pc.playerAvatarScript;
            if (me && me.rb) { me.rb.position = at; me.transform.position = at; }
        }

        /// <summary>A red mist out of it as it opens.</summary>
        void Mist()
        {
            var g = new GameObject("We Can Change Anything Mist");
            g.transform.position = transform.position + Vector3.up * 0.9f - transform.forward * 0.4f;
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.03f, 0.04f, 0.55f), new Color(0.45f, 0.02f, 0.03f, 0.4f));
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.35f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Fx.Mat("bald_glow");
            ps.Play();
            Destroy(g, 4f);
        }

        static PlayerAvatar WhoIs(int viewId)
        {
            if (viewId < 0) return null;
            var v = PhotonView.Find(viewId);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }

        void OnDestroy() { if (inside) Ignore(inside, false); }
    }
}
