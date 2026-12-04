using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// Arms that come off (Don't Touch Me), the same way SCP Items' SCP-330 takes them: hidden on the player's model on
    /// every game, two grabbable arms flung away from them (worth a little), and no hands till they die and are revived.
    /// </summary>
    internal class Limbs : MonoBehaviour
    {
        internal const string ArmPrefabName = "Valuable Lob Corp Severed Arm";
        static readonly string[] ArmRoots = { "Player Spring Impulse - Arm Left", "Player Spring Impulse - Arm Right" };
        static PrefabRef armPrefab;
        static Limbs instance;
        static LevelGenerator level;
        static readonly HashSet<PlayerAvatar> handless = new HashSet<PlayerAvatar>();                    // everyone
        static readonly HashSet<PlayerAvatar> dead = new HashSet<PlayerAvatar>();                        // died without arms
        static readonly Dictionary<PlayerAvatar, List<Renderer>> arms = new Dictionary<PlayerAvatar, List<Renderer>>();

        internal static void BuildAndRegister()
        {
            var arm = Loot.CloneValuable(Loot.Small, ArmPrefabName, out _, out var box);
            Loot.Feel(arm, "Light++", "Strong", "Flesh Small");          // somebody's arm (and sounds like their head: see Dress)
            var model = new GameObject("Arm Model") { layer = arm.layer };   // mesh and colour come from the player
            model.transform.SetParent(arm.transform, false);
            model.AddComponent<MeshFilter>();
            model.AddComponent<MeshRenderer>();
            Loot.SetValue(arm, ValuableVolume.Type.Small, 100, 300, "Severed Arm");
            arm.AddComponent<SeveredArm>().box = box;
            armPrefab = Loot.Register(arm, false);
        }

        static Limbs Get()
        {
            if (!instance)
            {
                var go = new GameObject("LobCorpItems Limbs");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Limbs>();
            }
            return instance;
        }

        static void NewLevelCheck()
        {
            if (level == LevelGenerator.Instance) return;
            level = LevelGenerator.Instance;
            foreach (var p in handless) if (p && p.flashlightController) p.flashlightController.hideFlashlight = false;
            foreach (var kv in arms) foreach (var r in kv.Value) if (r) r.enabled = true;   // a new level, new arms
            arms.Clear(); handless.Clear(); dead.Clear();
        }

        internal static bool LocalHandless
        {
            get
            {
                if (handless.Count == 0) return false;
                NewLevelCheck();
                var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
                return me && handless.Contains(me);
            }
        }

        /// <summary>Every game: this player's arms come off.</summary>
        internal static void Sever(PlayerAvatar p)
        {
            if (!p) return;
            Get(); NewLevelCheck();
            handless.Add(p);
            if (p.isLocal && p.physGrabber && p.physGrabber.grabbedPhysGrabObject)
                p.physGrabber.ReleaseObject(p.physGrabber.grabbedPhysGrabObject.photonView.ViewID, 1f);
            if (!p.playerAvatarVisuals || arms.ContainsKey(p)) return;
            var hidden = new List<Renderer>();
            foreach (var t in p.playerAvatarVisuals.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(ArmRoots, t.name) >= 0) hidden.AddRange(t.GetComponentsInChildren<Renderer>(true));
            if (SemiFunc.IsMasterClientOrSingleplayer() && armPrefab != null)
                for (int side = 0; side < 2; side++)
                {
                    var src = ArmRenderer(p, side);
                    Vector3 at = src ? src.bounds.center : p.transform.position + Vector3.up;
                    Quaternion rot = src ? src.transform.rotation : p.transform.rotation;
                    var go = REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(armPrefab, at, rot, 0, new object[] { p.photonView.ViewID, side });
                    if (!go) continue;
                    var a = go.GetComponent<SeveredArm>();
                    if (a) a.Dress(p.photonView.ViewID, side);       // single player has no instantiation data
                    var rb = go.GetComponent<Rigidbody>();
                    if (rb)
                    {
                        rb.linearVelocity = p.transform.right * (side == 0 ? -1f : 1f) * Random.Range(2.5f, 4f) + Vector3.up * Random.Range(2.5f, 4f);
                        rb.angularVelocity = Random.insideUnitSphere * 12f;
                    }
                }
            arms[p] = hidden;
            foreach (var r in hidden) if (r) r.enabled = false;
        }

        /// <summary>The visible arm mesh on a player's model (side 0 = left, 1 = right), or null.</summary>
        internal static MeshRenderer ArmRenderer(PlayerAvatar p, int side)
        {
            if (!p || !p.playerAvatarVisuals) return null;
            foreach (var t in p.playerAvatarVisuals.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != ArmRoots[side]) continue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("mesh_arm")) return r;
            }
            return null;
        }

        void Update()
        {
            NewLevelCheck();
            // revived: the arms come back
            if (dead.Count > 0)
            {
                dead.RemoveWhere(p => !p);
                List<PlayerAvatar> back = null;
                foreach (var p in dead) if (!p.deadSet && !p.isDisabled) (back ??= new List<PlayerAvatar>()).Add(p);
                if (back != null)
                    foreach (var p in back)
                    {
                        dead.Remove(p);
                        if (arms.TryGetValue(p, out var hidden)) foreach (var r in hidden) if (r) r.enabled = true;
                        arms.Remove(p);
                    }
            }
            if (handless.Count == 0) return;
            handless.RemoveWhere(p => !p);
            // dying ends it: the arms come back once they're revived
            List<PlayerAvatar> died = null;
            foreach (var p in handless) if (p.deadSet || p.isDisabled) (died ??= new List<PlayerAvatar>()).Add(p);
            if (died != null)
                foreach (var p in died)
                {
                    handless.Remove(p); dead.Add(p);
                    if (p.flashlightController) p.flashlightController.hideFlashlight = false;
                }
            var me = PlayerController.instance ? PlayerController.instance.playerAvatarScript : null;
            foreach (var p in handless)
            {
                if (arms.TryGetValue(p, out var hidden)) foreach (var r in hidden) if (r && r.enabled) r.enabled = false;   // keep them gone
                if (p.flashlightController) p.flashlightController.hideFlashlight = true;
                if (p == me && p.physGrabber) p.physGrabber.OverrideGrabDisable(0.5f);
            }
        }
    }

    /// <summary>A player's arm, come off: a grabbable bit of loot that looks like that player's arm. Spawned by the host
    /// with (player view ID, side), so every game dresses it in the right mesh and colour.</summary>
    internal class SeveredArm : MonoBehaviour
    {
        public BoxCollider box;
        bool dressed;
        Material[] ownMats;
        static readonly int HurtAmount = Shader.PropertyToID("_ColorOverlayAmount");

        void Start()
        {
            var data = GetComponent<PhotonView>()?.InstantiationData;
            if (data != null && data.Length >= 2) Dress((int)data[0], (int)data[1]);
        }

        internal void Dress(int playerViewID, int side)
        {
            if (dressed) return;
            var player = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            var src = Limbs.ArmRenderer(player, side);
            if (!src) return;
            dressed = true;
            // it knocks about like the player's own head does when they've died
            var head = player.playerDeathHead;
            var headHit = head ? head.GetComponent<PhysGrabObjectImpactDetector>() : null;
            var headNv = head ? head.GetComponent<NotValuableObject>() : null;
            PhysAudio sound = headHit && headHit.impactAudio ? headHit.impactAudio : headNv ? headNv.audioPreset : null;
            if (sound)
            {
                float pitch = headNv ? headNv.audioPresetPitch : 1f;
                var v = GetComponent<ValuableObject>();
                if (v) { v.audioPreset = sound; v.audioPresetPitch = pitch; }
                var hit = GetComponent<PhysGrabObjectImpactDetector>();
                if (hit) { hit.impactAudio = sound; hit.impactAudioPitch = pitch; hit.audioActive = true; }
            }
            var model = transform.Find("Arm Model");
            var mf = src.GetComponent<MeshFilter>();
            model.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            // its own copies: the player's materials are the ones the game flashes red when they're hurt
            var mats = src.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i]) continue;
                mats[i] = new Material(mats[i]);
                if (mats[i].HasProperty(HurtAmount)) mats[i].SetFloat(HurtAmount, 0f);
            }
            model.GetComponent<MeshRenderer>().sharedMaterials = ownMats = mats;
            model.localScale = src.transform.lossyScale;
            if (box)
            {
                var b = mf.sharedMesh.bounds;
                var scaled = new Bounds(Vector3.Scale(b.center, model.localScale), Vector3.Scale(b.size, model.localScale));
                scaled.size = Vector3.Max(scaled.size * 1.2f, Vector3.one * 0.08f);
                Loot.FitBox(box, scaled);
            }
        }

        void OnDestroy() { if (ownMats != null) foreach (var m in ownMats) if (m) Destroy(m); }
    }
}
