using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// T-09-79, Flesh Idol: a wooden cross grown over with flesh and scrap metal. Hold it and hold [E] to pray: you
    /// kneel over it, head bowed, and it hurts you for as long as you pray. Meanwhile, everyone else is blessed.
    /// Its Lob Corp experiments, by how long the prayer lasts:
    ///   stopped by 20 s:   the worshipper dies
    ///   past 20 s:         everyone else heals, while the prayer goes on
    ///   past 45 s:         and their stamina comes back too
    ///   past 90 s:         the worshipper dies, and every monster in the level comes for the idol
    /// The praying player's game times the prayer and tells everyone when it starts and ends; each game heals its own
    /// player; the host sends the monsters.
    /// </summary>
    internal class FleshIdol : MonoBehaviour
    {
        internal const string LootName = "Valuable FleshIdol";
        internal const string DisplayName = "Flesh Idol";
        const string Mesh = "fleshidol", FleshMesh = "fleshidol_flesh", Heart = "fleshidol_heart", Squelch = "fleshidol_squelch";
        const float Height = 1.515f, Centre = 1.02f;
        const float Dies = 20f, Blesses = 20f, Restores = 45f, Ends = 90f;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Feel(go, "Medium", null, null);

            var model = new GameObject("Flesh Idol Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            Part(model.transform, "Cross", Mesh, baseMat, go.layer, 0.5f, Vector3.zero);
            // the flesh heaves about the crossing: hang it on a pivot there
            var pivot = new GameObject("Flesh") { layer = go.layer };
            pivot.transform.SetParent(model.transform, false);
            pivot.transform.localPosition = Vector3.up * Centre;
            Part(pivot.transform, "Flesh Mesh", FleshMesh, baseMat, go.layer, 0.6f, Vector3.down * Centre);

            Loot.FitBox(box, new Bounds(new Vector3(0f, Height / 2f, 0f), new Vector3(0.1f, Height, 0.1f)));            // post
            Loot.AddBox(box, new Bounds(new Vector3(0f, Centre, 0f), new Vector3(0.7f, 0.12f, 0.1f)));                   // arms
            Loot.AddBox(box, new Bounds(new Vector3(0f, Centre - 0.08f, 0.02f), new Vector3(0.4f, 0.45f, 0.3f)));        // the mass
            Loot.SetValue(go, ValuableVolume.Type.Tall, Plugin.IdolValueMin.Value, Plugin.IdolValueMax.Value, DisplayName);
            go.AddComponent<Settle>();                 // a spot it really fits (big loot ends up in walls)
            go.AddComponent<FleshIdol>();
            Loot.Register(go, Plugin.IdolSpawns.Value);
        }

        static void Part(Transform parent, string name, string mesh, Material baseMat, int layer, float smooth, Vector3 at)
        {
            var g = new GameObject(name) { layer = layer };
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(mesh);
            var m = Assets.MakeMaterial(baseMat, DisplayName + " " + name, Assets.LoadPalette(mesh + "_albedo"), smooth);
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        PhysGrabObject grab;
        PhotonView view;
        Transform flesh;
        AudioSource heart;

        // our own prayer
        bool praying;
        float prayed, owed;
        // anyone's prayer, as everyone sees it
        int prayerId = -1;
        float prayerStart, healOwed;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            flesh = transform.Find("Flesh Idol Model/Flesh");
            heart = Assets.Loop(Assets.LoadSound(Heart), flesh ? flesh : transform, Plugin.IdolVolume.Value, 14f);
            heart.Pause();
        }

        static string hint;
        static string Hint => hint ??= DisplayName + " - " + "Pray <color=#FFFFFF>Hold [" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Send(string rpc, params object[] args)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(rpc, rpc == nameof(SummonRPC) ? RpcTarget.MasterClient : RpcTarget.All, args);
            else if (rpc == nameof(PrayRPC)) PrayRPC((bool)args[0], (int)args[1]);
            else SummonRPC();
        }

        void Update()
        {
            Tell.Tick();
            if (grab && grab.grabbedLocal && !praying && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            Heave();
            Loot.HoldUpright(grab, 8f, 1.5f);
            HoldUp();
            if (!SemiFunc.RunIsLevel()) { if (praying) EndPrayer(false); return; }

            var me = PlayerAvatar.instance;
            bool alive = me && !me.isDisabled && !me.deadSet;
            bool wants = alive && grab && grab.grabbedLocal && SemiFunc.InputHold(InputKey.Interact)
                         && PlayerController.instance && PlayerController.instance.InputDisableTimer <= 0f;
            if (wants && !praying) BeginPrayer();
            else if (praying && !wants) EndPrayer(alive);
            if (praying) Pray(me);

            Bless(me, alive);
        }

        // ------------------------------------------------------------------ the one praying (their own game)

        void BeginPrayer()
        {
            praying = true; prayed = 0f; owed = 0f;
            Send(nameof(PrayRPC), true, PlayerAvatar.instance.photonView ? PlayerAvatar.instance.photonView.ViewID : -1);
        }

        void Pray(PlayerAvatar me)
        {
            prayed += Time.deltaTime;
            // knelt, head bowed over it, holding it up: no walking, no looking round
            var pc = PlayerController.instance;
            pc.CrouchOverride(0.2f);
            pc.OverrideSpeed(0f, 0.2f);
            var cam = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main;
            if (cam && CameraAim.Instance)
            {
                Vector3 f = cam.transform.forward; f.y = 0f;
                if (f.sqrMagnitude < 0.01f) f = me.transform.forward;
                CameraAim.Instance.AimTargetSet(cam.transform.position + f.normalized * 0.5f + Vector3.down * 1.2f, 0.2f, 3f, gameObject, 10);
            }
            // its ordeals: real hurt
            owed += Plugin.IdolPrayDamage.Value * Time.deltaTime;
            if (owed >= 1f && me.playerHealth) { int n = Mathf.FloorToInt(owed); owed -= n; me.playerHealth.Hurt(n, false); }
            if (me.deadSet || me.isDisabled) { EndPrayer(false); return; }

            if (prayed > Ends)                       // too long: it takes them, and calls everything to it
            {
                Send(nameof(SummonRPC));
                EndPrayer(false);
                Die(me);
            }
        }

        void EndPrayer(bool judge)
        {
            if (!praying) return;
            praying = false;
            Send(nameof(PrayRPC), false, -1);
            if (judge && prayed <= Dies) Die(PlayerAvatar.instance);     // too short a prayer: it takes them
        }

        void Die(PlayerAvatar me)
        {
            if (!me || me.deadSet) return;
            Assets.Play(Assets.LoadSound(Squelch), transform, 1f, 15f);
            Tell.Local("And the prayer shall end with the despair of its worshipper.", 5f);
            me.PlayerDeath(-1);
        }

        // ------------------------------------------------------------------ everyone else (each their own game)

        void Bless(PlayerAvatar me, bool alive)
        {
            if (prayerId < 0 || !alive || (me.photonView && me.photonView.ViewID == prayerId)) { healOwed = 0f; return; }
            float t = Time.time - prayerStart;
            if (t <= Blesses || t > Ends) return;
            healOwed += Plugin.IdolHealPerSecond.Value * Time.deltaTime;
            if (healOwed >= 1f && me.playerHealth) { int n = Mathf.FloorToInt(healOwed); healOwed -= n; me.playerHealth.Heal(n, false); }
            if (t > Restores && PlayerController.instance) PlayerController.instance.EnergyCurrent = PlayerController.instance.EnergyStart;
        }

        [PunRPC]
        public void PrayRPC(bool on, int who)
        {
            prayerId = on ? who : -1;
            prayerStart = Time.time;
            healOwed = 0f;
            if (!heart) return;
            if (on) { heart.pitch = 1f; heart.UnPause(); } else heart.Pause();
        }

        /// <summary>Host: past ninety seconds, every monster in the level comes for the idol.</summary>
        [PunRPC]
        public void SummonRPC()
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !EnemyDirector.instance) return;
            EnemyDirector.instance.SetInvestigate(transform.position, 999f);
            Invoke(nameof(SummonAgain), 6f);
        }
        void SummonAgain() { if (this && EnemyDirector.instance) EnemyDirector.instance.SetInvestigate(transform.position, 999f); }

        // ------------------------------------------------------------------ the flesh

        float heavePhase;
        void Heave()
        {
            if (!flesh) return;
            float t = prayerId >= 0 ? Time.time - prayerStart : 0f;
            // it breathes slowly; prayed to, it heaves, faster the longer the prayer goes on
            float rate = prayerId >= 0 ? 2.2f + t / 20f : 0.6f;
            float depth = prayerId >= 0 ? 0.05f + Mathf.Min(t / 90f, 1f) * 0.05f : 0.015f;
            heavePhase += Time.deltaTime * rate * Mathf.PI * 2f / 1.6f;
            float s = Mathf.Sin(heavePhase);
            flesh.localScale = new Vector3(1f + depth * s, 1f + depth * 0.6f * s, 1f + depth * s);
            if (heart && prayerId >= 0) heart.pitch = 1f + Mathf.Min(t / 90f, 1f) * 0.8f;
        }

        /// <summary>A held thing goes where its holder looks; praying, they look at the floor, and it would be dragged
        /// into it. Keep the grip up: at the chest while praying, never below the waist otherwise.</summary>
        void HoldUp()
        {
            if (!grab || !grab.grabbed) return;
            foreach (var g in grab.playerGrabbing)
            {
                if (!g || !g.playerAvatar || !g.playerAvatar.localCamera) continue;
                var cam = g.playerAvatar.localCamera.GetOverrideTransform();
                if (!cam || cam.up.y < 0.2f) continue;
                bool kneeling = g.playerAvatar.photonView && g.playerAvatar.photonView.ViewID == prayerId;
                float lowest = cam.position.y - (kneeling ? 0.3f : 0.7f);
                float y = g.physGrabPointPullerPosition.y;
                if (y < lowest) grab.OverrideGrabVerticalPosition(Mathf.Min((lowest - y) / cam.up.y, 2f));
                break;
            }
        }

        void OnDisable() { if (praying) EndPrayer(false); }
    }
}
