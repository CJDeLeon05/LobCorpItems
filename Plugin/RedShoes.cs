using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// O-04-08, The Red Shoes: a pair of red flats, small loot. The first player to grab them is wearing them: they jump
    /// onto that player's feet and won't come off. They are still loot: worn into the extraction point, they count.
    /// The host owns them: it decides who wears them and carries the (invisible, untouchable) valuable along with the
    /// wearer. Every player's game draws a shoe on each of the wearer's feet.
    /// </summary>
    internal class RedShoes : MonoBehaviour
    {
        internal const string LootName = "Valuable Red Shoes";
        internal const string DisplayName = "The Red Shoes";
        const string Mesh = "redshoe";
        const float ShoeLength = 0.24f, ShoeWidth = 0.107f;    // the model, in metres

        static Material material;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, LootName, out var baseMat, out var box);
            material = Assets.MakeMaterial(baseMat, "Red Shoes", Assets.LoadPalette(Mesh + "_albedo"), 0.65f);

            var pair = new GameObject("Red Shoes Model") { layer = go.layer };
            pair.transform.SetParent(go.transform, false);
            foreach (var side in new[] { 1f, -1f })
            {
                var s = Shoe(pair.transform, side);
                s.transform.localPosition = new Vector3(0.068f * side, 0f, 0f);
                s.layer = go.layer;
            }
            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.03f, 0f), new Vector3(0.25f, 0.06f, 0.25f)));
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.ShoesValueMin.Value, Plugin.ShoesValueMax.Value, DisplayName);
            go.AddComponent<RedShoes>();
            Loot.Register(go, Plugin.ShoesSpawn.Value);
        }

        /// <summary>One shoe: the right one, or the left (mirrored; Unity flips the faces back round for a negative scale).</summary>
        static GameObject Shoe(Transform parent, float side)
        {
            var s = new GameObject(side > 0 ? "Red Shoe R" : "Red Shoe L");
            s.transform.SetParent(parent, false);
            s.transform.localScale = new Vector3(side, 1f, 1f);
            s.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            s.AddComponent<MeshRenderer>().sharedMaterial = material;
            return s;
        }

        PhysGrabObject grab;
        PhotonView view;
        Collider[] colliders;
        Renderer[] pairRenderers;
        PlayerAvatar wearer;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            colliders = GetComponentsInChildren<Collider>(true);
            var model = transform.Find("Red Shoes Model");
            pairRenderers = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        }

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        void Send(string rpc, params object[] args)
        {
            if (GameManager.Multiplayer() && view) view.RPC(rpc, RpcTarget.All, args);
            else if (rpc == nameof(WearRPC)) WearRPC((int)args[0]);
            else TakeOffRPC();
        }

        void Update()
        {
            Tell.Tick();
            if (!grab) return;
            if (!wearer)
            {
                if (grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, DisplayName);
                // Host: whoever grabs them first is wearing them.
                if (IsHost && SemiFunc.RunIsLevel() && grab.playerGrabbing.Count > 0)
                {
                    var p = grab.playerGrabbing[0] ? grab.playerGrabbing[0].playerAvatar : null;
                    if (p && !p.isDisabled && p.photonView) Send(nameof(WearRPC), p.photonView.ViewID);
                }
                return;
            }
            // Worn: nobody can grab them, nothing can break them.
            grab.OverrideGrabDisable(0.2f);
            grab.OverrideIndestructible(0.2f);
            if (grab.grabbedLocal && PhysGrabber.instance) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
            if (IsHost && (wearer.isDisabled || !wearer.gameObject.activeInHierarchy)) Send(nameof(TakeOffRPC));
        }

        void FixedUpdate()
        {
            // Host: the valuable itself rides along with the wearer, so the extraction point (and the map) find it there.
            if (!wearer || !IsHost || !grab || !grab.rb) return;
            grab.OverrideKinematic(0.2f);
            grab.rb.MovePosition(wearer.transform.position + Vector3.up * 0.1f);
            grab.rb.MoveRotation(Quaternion.LookRotation(Flat(wearer.transform.forward)));
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        [PunRPC]
        public void WearRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || wearer) return;
            wearer = p;
            foreach (var c in colliders) if (c) c.enabled = false;
            foreach (var r in pairRenderers) if (r) r.enabled = false;
            if (p.isLocal)
            {
                if (PhysGrabber.instance && grab && grab.grabbedLocal) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
                Tell.Local("They won't come off.");
            }
            feet.Clear();
            Fit(p, SemiFunc.CosmeticType.FootRight, 1f);
            Fit(p, SemiFunc.CosmeticType.FootLeft, -1f);
        }

        [PunRPC]
        public void TakeOffRPC(PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            if (!wearer) return;
            wearer = null;
            ClearFeet();
            foreach (var c in colliders) if (c) c.enabled = true;
            foreach (var r in pairRenderers) if (r) r.enabled = true;
            if (IsHost && grab) grab.OverrideKinematic(0f);
        }

        void OnDestroy() => ClearFeet();

        // ------------------------------------------------------------------ the shoes on the feet (every player's game)

        class Foot
        {
            public GameObject shoe;
            public Transform anchor;           // the game's attachment point for foot cosmetics
            public Renderer reference;         // the foot's own model, if found: its layer and visibility are copied
            public Vector3 offset;             // from the anchor to the sole, in the wearer's frame (forward, up, right)
        }

        readonly List<Foot> feet = new List<Foot>();

        void ClearFeet()
        {
            foreach (var f in feet) if (f.shoe) Destroy(f.shoe);
            feet.Clear();
        }

        /// <summary>Find a foot, measure it, and make a shoe to fit it.</summary>
        void Fit(PlayerAvatar p, SemiFunc.CosmeticType type, float side)
        {
            Transform anchor = null;
            var cos = p.playerCosmetics;
            var parent = cos && cos.cosmeticParents != null ? cos.cosmeticParents.Find(x => x.cosmeticType == type) : null;
            if (parent != null) anchor = parent.parent;
            if (!anchor) { Plugin.Log.LogWarning($"Red Shoes: {p.name} has no {type} attachment point."); return; }

            // The foot's own model: the base meshes the game lists for it, else meshes under the anchor.
            var meshes = new List<Renderer>();
            if (parent.baseMeshes != null)
                foreach (var t in parent.baseMeshes) if (t) meshes.AddRange(t.GetComponentsInChildren<MeshRenderer>(true));
            if (meshes.Count == 0) meshes.AddRange(anchor.GetComponentsInChildren<MeshRenderer>(true));

            Vector3 fwd = Flat(p.transform.forward), right = Vector3.Cross(Vector3.up, fwd);
            float len = 0f, wid = 0f; Vector3 centre = anchor.position; float bottom = anchor.position.y;
            if (meshes.Count > 0)
            {
                float minF = float.MaxValue, maxF = float.MinValue, minR = float.MaxValue, maxR = float.MinValue, minY = float.MaxValue;
                Vector3 sum = Vector3.zero; int n = 0;
                foreach (var r in meshes)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (!mf || !mf.sharedMesh) continue;
                    var b = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = r.transform.TransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z));
                        float f = Vector3.Dot(c, fwd), rr = Vector3.Dot(c, right);
                        minF = Mathf.Min(minF, f); maxF = Mathf.Max(maxF, f); minR = Mathf.Min(minR, rr); maxR = Mathf.Max(maxR, rr);
                        minY = Mathf.Min(minY, c.y); sum += c; n++;
                    }
                }
                if (n > 0)
                {
                    len = maxF - minF; wid = maxR - minR; bottom = minY;
                    centre = fwd * ((minF + maxF) / 2f) + right * ((minR + maxR) / 2f) + Vector3.up * bottom;
                }
            }
            // A sensible size if the foot couldn't be measured (or measured silly).
            if (len < 0.04f || len > 0.6f) len = 0.16f;
            if (wid < 0.03f || wid > 0.4f) wid = len * 0.45f;

            var shoe = Shoe(null, side);
            shoe.name = "Red Shoe (worn) " + type;
            float k = Plugin.ShoesFit.Value;
            float sx = wid * k / ShoeWidth, sz = len * k / ShoeLength;
            shoe.transform.localScale = new Vector3(side * sx, Mathf.Min(sx, sz), sz);

            // Remember where the sole sits relative to the anchor, in the wearer's frame, so it follows the foot.
            Vector3 d = centre - anchor.position;
            var foot = new Foot
            {
                shoe = shoe, anchor = anchor, reference = meshes.Count > 0 ? meshes[0] : null,
                offset = new Vector3(Vector3.Dot(d, right), d.y, Vector3.Dot(d, fwd)),
            };
            feet.Add(foot);
            Plugin.Log.LogInfo($"Red Shoes on {p.name} {type}: anchor \"{anchor.name}\", {meshes.Count} foot meshes, foot {len:F3} x {wid:F3} m, shoe scale {shoe.transform.localScale}.");
            Place(foot);
        }

        void LateUpdate()
        {
            if (!wearer) return;
            foreach (var f in feet) Place(f);
        }

        void Place(Foot f)
        {
            if (!f.shoe) return;
            if (!f.anchor) { f.shoe.SetActive(false); return; }
            Vector3 fwd = Flat(wearer.transform.forward), right = Vector3.Cross(Vector3.up, fwd);
            f.shoe.transform.SetPositionAndRotation(
                f.anchor.position + right * f.offset.x + Vector3.up * f.offset.y + fwd * f.offset.z,
                Quaternion.LookRotation(fwd));
            // Seen as the foot is: hidden when the game hides it (your own feet in first person, a dead player).
            bool show = f.reference ? f.reference.enabled && f.reference.gameObject.activeInHierarchy : f.anchor.gameObject.activeInHierarchy;
            if (f.shoe.activeSelf != show) f.shoe.SetActive(show);
            if (f.reference) f.shoe.layer = f.reference.gameObject.layer;
        }
    }
}
