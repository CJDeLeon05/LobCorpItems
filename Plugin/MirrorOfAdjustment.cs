using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// O-09-81, Mirror of Adjustment: a tall mirror that shows nothing but a swirl. Loot. Hold it and press [E] to face
    /// it: after a moment you're someone else. Your upgrades are shuffled, as Lob Corp shuffles an agent's stats: the
    /// same number in all, dealt out again at random among every kind. Face it again in the same level and you come
    /// out with fewer ("The satisfaction is only temporary though.").
    /// The host deals; every game then applies the change with REPO's own upgrade calls, as a bought upgrade is.
    /// </summary>
    internal class MirrorOfAdjustment : MonoBehaviour
    {
        internal const string LootName = "Valuable Mirror of Adjustment";
        internal const string DisplayName = "Mirror of Adjustment";
        const string Mesh = "mirror", FaceSound = "mirror_face", ChangeSound = "mirror_change";

        /// <summary>Each kind of upgrade: its name for the player, its count in the save, and the game's call that adds
        /// (or, given a negative, takes away) some, at once.</summary>
        struct Kind
        {
            public string name; public System.Func<StatsManager, Dictionary<string, int>> count;
            public System.Func<PunManager, string, int, int> apply; public int cap;
        }
        static readonly Kind[] Kinds =
        {
            new Kind { name = "Health",        count = s => s.playerUpgradeHealth,           apply = (p, id, n) => p.UpgradePlayerHealth(id, n) },
            new Kind { name = "Stamina",       count = s => s.playerUpgradeStamina,          apply = (p, id, n) => p.UpgradePlayerEnergy(id, n) },
            new Kind { name = "Extra Jump",    count = s => s.playerUpgradeExtraJump,        apply = (p, id, n) => p.UpgradePlayerExtraJump(id, n) },
            new Kind { name = "Tumble Launch", count = s => s.playerUpgradeLaunch,           apply = (p, id, n) => p.UpgradePlayerTumbleLaunch(id, n) },
            new Kind { name = "Tumble Climb",  count = s => s.playerUpgradeTumbleClimb,      apply = (p, id, n) => p.UpgradePlayerTumbleClimb(id, n) },
            new Kind { name = "Tumble Wings",  count = s => s.playerUpgradeTumbleWings,      apply = (p, id, n) => p.UpgradePlayerTumbleWings(id, n) },
            new Kind { name = "Map Player Count", count = s => s.playerUpgradeMapPlayerCount, apply = (p, id, n) => p.UpgradeMapPlayerCount(id, n), cap = 1 },
            new Kind { name = "Range",         count = s => s.playerUpgradeRange,            apply = (p, id, n) => p.UpgradePlayerGrabRange(id, n) },
            new Kind { name = "Sprint Speed",  count = s => s.playerUpgradeSpeed,            apply = (p, id, n) => p.UpgradePlayerSprintSpeed(id, n) },
            new Kind { name = "Strength",      count = s => s.playerUpgradeStrength,         apply = (p, id, n) => p.UpgradePlayerGrabStrength(id, n) },
            new Kind { name = "Throw",         count = s => s.playerUpgradeThrow,            apply = (p, id, n) => p.UpgradePlayerThrowStrength(id, n) },
            new Kind { name = "Crouch Rest",   count = s => s.playerUpgradeCrouchRest,       apply = (p, id, n) => p.UpgradePlayerCrouchRest(id, n) },
            new Kind { name = "Death Head Battery", count = s => s.playerUpgradeDeathHeadBattery, apply = (p, id, n) => p.UpgradeDeathHeadBattery(id, n) },
        };

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, LootName, out var baseMat, out var box);
            Loot.Mass(go, 3f);
            var model = new GameObject("Mirror Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = Assets.MakeMaterial(baseMat, DisplayName, Assets.LoadTexture(Mesh + "_albedo"), 0.6f);

            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.85f, -0.22f), new Vector3(0.96f, 1.69f, 0.45f)));   // the mirror, leaning back
            Loot.AddBox(box, new Bounds(new Vector3(0f, 0.42f, 0.2f), new Vector3(0.6f, 0.84f, 0.45f)));       // its leg
            Loot.SetValue(go, ValuableVolume.Type.Tall, Plugin.MirrorValueMin.Value, Plugin.MirrorValueMax.Value, DisplayName);
            go.AddComponent<Settle>();                 // a spot it really fits (big loot ends up in walls)
            go.AddComponent<MirrorOfAdjustment>();
            Loot.Register(go, Plugin.MirrorSpawns.Value);
        }

        PhysGrabObject grab;
        PhotonView view;
        float lastUse = -9f;

        // who has faced it this level (Lob Corp: this day), by Steam id
        static readonly HashSet<string> faced = new HashSet<string>();
        static LevelGenerator facedIn;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
        }

        static string hint;
        static string Hint => hint ??= DisplayName + " - " + "Face yourself <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Update()
        {
            Tell.Tick();
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Hint);
            if (SemiFunc.RunIsLevel() && grab && grab.grabbedLocal && SemiFunc.InputDown(InputKey.Interact)
                && PlayerAvatar.instance && !PlayerAvatar.instance.deadSet && Time.time - lastUse > 4f)
            {
                lastUse = Time.time;
                int me = PlayerAvatar.instance.photonView ? PlayerAvatar.instance.photonView.ViewID : -1;
                if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(FaceRPC), RpcTarget.MasterClient, me);
                else FaceRPC(me);
            }
        }

        // ------------------------------------------------------------------ the host deals

        [PunRPC]
        public void FaceRPC(int who)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            var p = WhoIs(who);
            var stats = StatsManager.instance;
            if (!p || p.deadSet || !stats) return;
            string id = SemiFunc.PlayerGetSteamID(p);
            if (string.IsNullOrEmpty(id)) return;
            if (facedIn != LevelGenerator.Instance) { faced.Clear(); facedIn = LevelGenerator.Instance; }
            bool again = !faced.Add(id);

            var before = new int[Kinds.Length];
            int total = 0;
            for (int i = 0; i < Kinds.Length; i++) { before[i] = Kinds[i].count(stats).GetValueOrDefault(id, 0); total += before[i]; }
            if (again) total = Mathf.Max(0, total - Plugin.MirrorRepeatLoss.Value);

            // Lob Corp's deal: a random kind, a random handful (up to a quarter of the whole), until it's all given out
            var after = new int[Kinds.Length];
            var open = new List<int>();
            for (int i = 0; i < Kinds.Length; i++) open.Add(i);
            int left = total, handful = Mathf.Max(1, Mathf.CeilToInt(total / 4f));
            while (left > 0 && open.Count > 0)
            {
                int k = open[Random.Range(0, open.Count)];
                int n = Random.Range(1, Mathf.Min(handful, left) + 1);
                if (Kinds[k].cap > 0) n = Mathf.Min(n, Kinds[k].cap - after[k]);
                after[k] += n; left -= n;
                if (Kinds[k].cap > 0 && after[k] >= Kinds[k].cap) open.Remove(k);
            }
            var delta = new int[Kinds.Length];
            for (int i = 0; i < Kinds.Length; i++) delta[i] = after[i] - before[i];

            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(AdjustRPC), RpcTarget.All, who, id, delta, before, again);
            else AdjustRPC(who, id, delta, before, again);
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        public void AdjustRPC(int who, string id, int[] delta, int[] before, bool again)
        {
            var p = WhoIs(who);
            Assets.Play(Assets.LoadSound(FaceSound), transform, Plugin.MirrorVolume.Value, 12f);
            if (p && p.isLocal && PlayerController.instance) PlayerController.instance.InputDisable(2f);   // Lob Corp: the work stops for 2 s
            StartCoroutine(Change(p, id, delta, before, again));
        }

        IEnumerator Change(PlayerAvatar p, string id, int[] delta, int[] before, bool again)
        {
            yield return new WaitForSeconds(2f);
            var pun = PunManager.instance;
            if (!pun) yield break;
            bool mine = p && p.isLocal;
            for (int i = 0; i < Kinds.Length && i < delta.Length; i++)
            {
                if (delta[i] == 0) continue;
                // the game takes a lost health upgrade's 20 out of what you have; give it first, so the mirror
                // changes who you are, not how hurt you are
                if (mine && i == 0 && delta[i] < 0 && p.playerHealth) p.playerHealth.Heal(-20 * delta[i], false);
                Kinds[i].apply(pun, id, delta[i]);
            }
            Assets.Play(Assets.LoadSound(ChangeSound), p ? p.transform : transform, Plugin.MirrorVolume.Value, 15f);
            if (p) Shimmer(p.transform.position + Vector3.up * 0.9f);
            if (!mine) yield break;

            var lines = new List<string>();
            int sumBefore = 0, sumAfter = 0;
            for (int i = 0; i < Kinds.Length && i < delta.Length; i++)
            {
                int a = before[i], b = before[i] + delta[i];
                sumBefore += a; sumAfter += b;
                if (a != b) lines.Add($"{Kinds[i].name} {a}→{b}");
            }
            string head = sumBefore == 0 && sumAfter == 0 ? "Nothing in you to change."
                        : lines.Count == 0 ? "You look the same."
                        : "You are someone else.";
            if (again && sumAfter < sumBefore) head += " Less of you came back.";
            Tell.Local(head + (lines.Count > 0 ? "\n" + string.Join(", ", lines) : ""), 7f);
        }

        /// <summary>A shimmer round the one changed, the swirl's grey.</summary>
        static void Shimmer(Vector3 at)
        {
            var g = new GameObject("Mirror of Adjustment Shimmer");
            g.transform.position = at;
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.5f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.78f, 0.85f, 0.7f), new Color(0.45f, 0.4f, 0.5f, 0.5f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.45f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.orbitalY = new ParticleSystem.MinMaxCurve(2f, 3.5f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            g.GetComponent<ParticleSystemRenderer>().sharedMaterial = Fx.Mat("bald_glow");
            ps.Play();
            Object.Destroy(g, 3f);
        }

        static PlayerAvatar WhoIs(int viewId)
        {
            if (viewId < 0) return null;
            var v = PhotonView.Find(viewId);
            return v ? v.GetComponent<PlayerAvatar>() : null;
        }
    }
}
