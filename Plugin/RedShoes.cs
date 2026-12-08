using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// O-04-08, The Red Shoes: a pair of red flats, small loot. Every player who sets eyes on them is remembered; some
    /// while after the first look, they jump onto the feet of one of those players, at random, and won't come off.
    /// They are still loot: worn into the extraction point, they count.
    /// Each player's game reports to the host when its player sees them. The host owns them: it keeps the list, picks
    /// the wearer and carries the (invisible, untouchable) valuable along with the wearer. Every player's game draws a
    /// shoe on each of the wearer's feet.
    /// </summary>
    internal class RedShoes : MonoBehaviour
    {
        internal const string LootName = "Valuable Red Shoes";
        internal const string DisplayName = "Red Shoes";
        const string Mesh = "redshoe";
        const float ShoeLength = 0.24f, ShoeWidth = 0.102f;    // the model, in metres
        const float Size = 1.5f;                                // how much bigger than the model they are, on the floor and on the feet
        const float HeelToLeg = 0.06f * Size;      // from the heel's opening to the shoe's middle (its model's origin)

        static Material material;

        // Lobotomy Corporation, AgentLyrics: Red Shoes, "start".
        static readonly string[] Charmed =
        {
            "This is mine, I won't let anyone have it.",
            "An axe, where's an axe?",
            "These shoes are the most beautiful pair I've seen.",
        };

        // Said now and then while wearing them: Lob Corp's charmed employee walking about (AgentLyrics, Red Shoes,
        // "walk"), and the girl in the shoes' story.
        static readonly string[] Wearing =
        {
            "Where is everyone?",
            "Guys, look at me. I've got such nice shoes on.",
            "You all need to see how lovely my shoes are.",
            "Mister, please cut off my feet...",
        };
        float mutterIn;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Small, LootName, out var baseMat, out var box);
            var palette = Assets.LoadPalette(Mesh + "_albedo");
            material = Assets.MakeMaterial(baseMat, "Red Shoes", palette, 0.65f);
            // The game's shader adds a rim light (fresnel) that lit the inside of the shoes up white from above.
            if (material.HasProperty("_FresnelAmount")) material.SetFloat("_FresnelAmount", 0f);
            LogShader(material);
            // Only the red outside is glossy: the dark lining, footbed and sole are matte (under a flashlight the flat
            // footbed shone like a mirror). REPO's shader multiplies the smoothness by this mask.
            if (material.HasProperty("_SmoothnessTexture"))
            {
                var px = palette.GetPixels32();
                for (int i = 0; i < px.Length; i++) { byte v = px[i].r > 150 ? (byte)255 : (byte)25; px[i] = new Color32(v, v, v, 255); }
                var mask = new Texture2D(palette.width, palette.height, TextureFormat.RGBA32, false)
                    { name = Mesh + "_smoothness", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
                mask.SetPixels32(px); mask.Apply();
                material.SetTexture("_SmoothnessTexture", mask);
            }

            var pair = new GameObject("Red Shoes Model") { layer = go.layer };
            pair.transform.SetParent(go.transform, false);
            foreach (var side in new[] { 1f, -1f })
            {
                var s = Shoe(pair.transform, side);
                s.transform.localPosition = new Vector3(0.068f * Size * side, 0f, 0f);
                s.layer = go.layer;
            }
            Loot.FitBox(box, new Bounds(new Vector3(0f, 0.03f * Size, 0f), new Vector3(0.25f, 0.06f, 0.25f) * Size));
            Loot.SetValue(go, ValuableVolume.Type.Small, Plugin.ShoesValueMin.Value, Plugin.ShoesValueMax.Value, DisplayName);
            go.AddComponent<RedShoes>();
            Loot.Register(go, Plugin.ShoesSpawn.Value);
        }

        /// <summary>What the base material's shader offers, for tuning the look.</summary>
        static void LogShader(Material m)
        {
            var sh = m.shader;
            var props = new List<string>();
            for (int i = 0; i < sh.GetPropertyCount(); i++)
            {
                string n = sh.GetPropertyName(i);
                switch (sh.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Float:
                    case UnityEngine.Rendering.ShaderPropertyType.Range: props.Add($"{n}={m.GetFloat(n):0.##}"); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Color: props.Add($"{n}={m.GetColor(n)}"); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Texture: props.Add($"{n}={(m.GetTexture(n) ? m.GetTexture(n).name : "none")}"); break;
                }
            }
            Plugin.Log.LogInfo($"Red Shoes material: shader \"{sh.name}\": {string.Join(", ", props)}");
        }

        /// <summary>One shoe: the right one, or the left (mirrored; Unity flips the faces back round for a negative scale).</summary>
        static GameObject Shoe(Transform parent, float side)
        {
            var s = new GameObject(side > 0 ? "Red Shoe R" : "Red Shoe L");
            s.transform.SetParent(parent, false);
            s.transform.localScale = new Vector3(side * Size, Size, Size);
            s.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(Mesh);
            s.AddComponent<MeshRenderer>().sharedMaterial = material;
            return s;
        }

        PhysGrabObject grab;
        PhotonView view;
        Collider[] colliders;
        Renderer[] pairRenderers;
        PlayerAvatar wearer;

        // Who has seen them (host), and when they choose (host: seconds left, counting from the first look).
        readonly HashSet<int> seenBy = new HashSet<int>();
        float chooseIn = -1f;
        // This game: has its own player been reported as having seen them, and when to look next.
        bool reportedSeen;
        float lookTimer;

        void Start()
        {
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            colliders = GetComponentsInChildren<Collider>(true);
            var model = transform.Find("Red Shoes Model");
            pairRenderers = model ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            if (!All.Contains(this)) All.Add(this);
        }

        static bool IsHost => SemiFunc.IsMasterClientOrSingleplayer();

        /// <summary>Every pair in the level: one pair to a player, never two.</summary>
        static readonly List<RedShoes> All = new List<RedShoes>();
        static bool Shod(PlayerAvatar p) { All.RemoveAll(s => !s); return p && All.Exists(s => s.wearer == p); }

        void Send(string rpc, params object[] args)
        {
            bool toHost = rpc == nameof(SeenRPC) || rpc == nameof(PutOnRPC);
            if (GameManager.Multiplayer() && view) view.RPC(rpc, toHost ? RpcTarget.MasterClient : RpcTarget.All, args);
            else if (rpc == nameof(WearRPC)) WearRPC((int)args[0]);
            else if (rpc == nameof(PutOnRPC)) PutOnRPC((int)args[0]);
            else if (rpc == nameof(SeenRPC)) SeenRPC((int)args[0]);
            else TakeOffRPC();
        }

        void Update()
        {
            Tell.Tick();
            if (!grab) return;
            if (!wearer)
            {
                bool shod = Shod(PlayerAvatar.instance);
                if (grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, shod ? DisplayName : Hint);
                // Holding them, you can just put them on (unless you're wearing a pair already).
                if (!shod && grab.grabbedLocal && SemiFunc.RunIsLevel() && PlayerAvatar.instance && PlayerAvatar.instance.photonView
                    && PlayerController.instance && PlayerController.instance.InputDisableTimer <= 0f && SemiFunc.InputDown(InputKey.Interact))
                    Send(nameof(PutOnRPC), PlayerAvatar.instance.photonView.ViewID);
                if (!SemiFunc.RunIsLevel()) return;
                if (IsHost) HeldTooLong();
                if (Secured) return;                              // in a cart or the extraction point: they stay put
                Look();
                if (IsHost) Choose();
                return;
            }
            // Worn: nobody can grab them, nothing can break them.
            grab.OverrideGrabDisable(0.2f);
            grab.OverrideIndestructible(0.2f);
            if (grab.grabbedLocal && PhysGrabber.instance) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
            // Dead (or gone): they come off where the wearer fell, as SCPItems' cap does.
            if (IsHost && (wearer.deadSet || wearer.isDisabled || !wearer.gameObject.activeInHierarchy)) TakeOff();
            // The wearer's own game: say something now and then.
            if (wearer.isLocal && !wearer.isDisabled && (mutterIn -= Time.deltaTime) <= 0f)
            {
                mutterIn = NextMutter();
                wearer.ChatMessageSend(Wearing[Random.Range(0, Wearing.Length)], "en-US");
            }
        }

        bool Secured => grab.impactDetector && grab.impactDetector.inCart
            || grab.roomVolumeCheck && (grab.roomVolumeCheck.inExtractionPoint || grab.roomVolumeCheck.inTruck);

        /// <summary>Host: hold them long enough without letting go and they go on your feet.</summary>
        void HeldTooLong()
        {
            var holder = grab.playerGrabbing.Count > 0 && grab.playerGrabbing[0] ? grab.playerGrabbing[0].playerAvatar : null;
            if (!holder || holder != heldBy || Shod(holder)) { heldBy = holder; heldFor = 0f; return; }
            float limit = Plugin.ShoesHoldSeconds.Value;
            if (limit <= 0f || (heldFor += Time.deltaTime) < limit) return;
            heldBy = null; heldFor = 0f;
            if (!holder.isDisabled && holder.photonView) Send(nameof(WearRPC), holder.photonView.ViewID);
        }
        PlayerAvatar heldBy;
        float heldFor;

        static float NextMutter() => Random.Range(Plugin.ShoesMutterMin.Value, Mathf.Max(Plugin.ShoesMutterMin.Value, Plugin.ShoesMutterMax.Value));

        /// <summary>This game: does its player see the shoes (on screen, near enough, nothing in the way)? Tell the host, once.</summary>
        void Look()
        {
            if (reportedSeen || (lookTimer -= Time.deltaTime) > 0f) return;
            lookTimer = 0.25f;
            var me = PlayerAvatar.instance;
            var cam = CameraUtils.Instance ? CameraUtils.Instance.MainCamera : Camera.main;
            if (!me || me.isDisabled || !me.photonView || !cam) return;
            Vector3 target = grab.centerPoint, from = cam.transform.position, d = target - from;
            if (d.magnitude > Plugin.ShoesSightRange.Value) return;
            // In front of the camera and inside the picture (the game's OnScreen also passes things behind you).
            Vector3 vp = cam.WorldToViewportPoint(target);
            if (vp.z <= 0f || vp.x < 0.05f || vp.x > 0.95f || vp.y < 0.05f || vp.y > 0.95f) return;
            foreach (var hit in Physics.RaycastAll(from, d, d.magnitude, SemiFunc.LayerMaskGetVisionObstruct(), QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform)) continue;                       // the shoes themselves
                if (hit.transform.IsChildOf(me.transform)) continue;                    // your own body
                if (grab.playerGrabbing.Count > 0 && hit.rigidbody && hit.rigidbody == grab.rb) continue;
                return;                                                                // something in the way
            }
            reportedSeen = true;
            Send(nameof(SeenRPC), me.photonView.ViewID);
        }

        /// <summary>Host: some while after the first look, they choose one of the players who saw them.</summary>
        void Choose()
        {
            if (chooseIn < 0f) return;
            if ((chooseIn -= Time.deltaTime) > 0f) return;
            var pick = new List<PlayerAvatar>();
            foreach (var id in seenBy)
            {
                var p = SemiFunc.PlayerAvatarGetFromPhotonID(id);
                if (p && !p.isDisabled && p.gameObject.activeInHierarchy && p.photonView && !Shod(p)) pick.Add(p);
            }
            if (pick.Count == 0) { chooseIn = 2f; return; }                        // all of them dead or shod already: wait for someone
            Send(nameof(WearRPC), pick[Random.Range(0, pick.Count)].photonView.ViewID);
        }

        static string hint;
        /// <summary>"Red Shoes [E]": the game's own label for a thing you can use (as in SCPItems), with the player's own key.</summary>
        static string Hint => hint ??= DisplayName + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        /// <summary>Host: a player holding them asked to put them on.</summary>
        [PunRPC]
        public void PutOnRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!IsHost || wearer) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (p && !p.isDisabled && p.photonView && !Shod(p)) Send(nameof(WearRPC), playerViewID);
        }

        [PunRPC]
        public void SeenRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (!IsHost || wearer) return;
            if (seenBy.Add(playerViewID) && chooseIn < 0f)
                chooseIn = Random.Range(Plugin.ShoesDelayMin.Value, Mathf.Max(Plugin.ShoesDelayMin.Value, Plugin.ShoesDelayMax.Value));
        }

        void FixedUpdate()
        {
            // Host: the valuable itself rides along with the wearer, so the extraction point (and the map) find it there.
            if (!wearer || !IsHost || !grab || !grab.rb) return;
            if (wearer.deadSet || wearer.isDisabled) return;     // Update takes them off: don't follow the body away
            lastFeet = wearer.transform.position;
            lastFacing = Flat(wearer.transform.forward);
            grab.OverrideKinematic(0.2f);
            grab.rb.MovePosition(wearer.transform.position + Vector3.up * 0.1f);
            grab.rb.MoveRotation(Quaternion.LookRotation(Flat(wearer.transform.forward)));
        }

        Vector3 lastFeet, lastFacing = Vector3.forward;     // host: where the wearer last stood alive

        /// <summary>Host: off the wearer, and dropped (with a little hop) where they last stood.</summary>
        void TakeOff()
        {
            if (!wearer) return;
            Vector3 at = lastFeet != Vector3.zero ? lastFeet : wearer.transform.position;
            Send(nameof(TakeOffRPC));
            if (!grab || !grab.rb) return;
            grab.OverrideKinematic(0f);
            grab.rb.isKinematic = false;
            grab.Teleport(at + Vector3.up * 0.5f + lastFacing * 0.3f, Quaternion.LookRotation(lastFacing));
            grab.rb.linearVelocity = Vector3.up * 1.5f + lastFacing;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        [PunRPC]
        public void WearRPC(int playerViewID, PhotonMessageInfo info = default)
        {
            if (GameManager.Multiplayer() && !SemiFunc.MasterOnlyRPC(info)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(playerViewID);
            if (!p || wearer || Shod(p)) return;
            wearer = p; lastFeet = Vector3.zero;
            foreach (var c in colliders) if (c) c.enabled = false;
            foreach (var r in pairRenderers) if (r) r.enabled = false;
            if (p.isLocal)
            {
                if (PhysGrabber.instance && grab && grab.grabbedLocal) PhysGrabber.instance.ReleaseObject(view ? view.ViewID : -1);
                Tell.Local("They won't come off.");
                // The wearer says what Lob Corp's charmed employees say when the shoes take them (their own words,
                // from the game's AgentLyrics), out loud through the game's text-to-speech, so everyone hears it.
                p.ChatMessageSend(Charmed[Random.Range(0, Charmed.Length)], "en-US");
                mutterIn = NextMutter();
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
            seenBy.Clear(); chooseIn = -1f; reportedSeen = false;
            foreach (var c in colliders) if (c) c.enabled = true;
            foreach (var r in pairRenderers) if (r) r.enabled = true;
            if (IsHost && grab) grab.OverrideKinematic(0f);
        }

        void OnDestroy() { All.Remove(this); ClearFeet(); }

        // ------------------------------------------------------------------ the shoes on the feet (every player's game)

        class Foot
        {
            public GameObject shoe;
            public Transform anchor;           // the game's attachment point for foot cosmetics
            public Renderer reference;         // the foot's own model, if found: its layer and visibility are copied
            public Vector3 local;              // where it hangs on the anchor, as fitted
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

            // The foot's own model. The foot slot hangs from the leg, and has no model of its own: the leg is the
            // "...Mesh" slot. Look there (any renderer, skinned too), then under the leg slots, then by name.
            bool rightSide = type == SemiFunc.CosmeticType.FootRight;
            var slots = rightSide
                ? new[] { SemiFunc.CosmeticType.FootRight, SemiFunc.CosmeticType.LegRightMesh, SemiFunc.CosmeticType.LegRight }
                : new[] { SemiFunc.CosmeticType.FootLeft, SemiFunc.CosmeticType.LegLeftMesh, SemiFunc.CosmeticType.LegLeft };
            var meshes = new List<Renderer>();
            foreach (var slot in slots)
            {
                if (meshes.Count > 0) break;
                var cp = cos.cosmeticParents.Find(x => x.cosmeticType == slot);
                if (cp?.baseMeshes != null) foreach (var t in cp.baseMeshes) if (t) meshes.AddRange(t.GetComponentsInChildren<Renderer>(true));
            }
            if (meshes.Count == 0 && p.playerAvatarVisuals)
                foreach (var r in p.playerAvatarVisuals.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("leg") && (rightSide ? n.Contains("right") || n.EndsWith(" r") || n.EndsWith("_r") || n.EndsWith(".r")
                                                       : n.Contains("left") || n.EndsWith(" l") || n.EndsWith("_l") || n.EndsWith(".l"))) meshes.Add(r);
                }
            meshes.RemoveAll(r => !(r is MeshRenderer || r is SkinnedMeshRenderer));

            // Measure in the frame of the body you see (it turns on its own, a little behind the player's root).
            var body = p.playerAvatarVisuals ? p.playerAvatarVisuals.transform : p.transform;
            Vector3 fwd = Flat(body.forward), right = Vector3.Cross(Vector3.up, fwd);
            float len = 0f, wid = 0f; Vector3 centre = anchor.position; float bottom = anchor.position.y;
            if (meshes.Count > 0)
            {
                float minF = float.MaxValue, maxF = float.MinValue, minR = float.MaxValue, maxR = float.MinValue, minY = float.MaxValue;
                Vector3 sum = Vector3.zero; int n = 0;
                foreach (var r in meshes)
                {
                    Mesh m = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (!m) continue;
                    var b = m.bounds;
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
            // Sanity: a foot stands on the floor (the player's root), a hand's width out from the middle. If the
            // measurement put it somewhere silly (or found nothing), stand it there.
            Vector3 rel = centre - p.transform.position;
            float relR = Vector3.Dot(rel, right), relF = Vector3.Dot(rel, fwd);
            if (meshes.Count == 0 || Mathf.Abs(relR) > 0.2f || Mathf.Abs(relF) > 0.2f) { relR = 0.07f * (rightSide ? 1f : -1f); relF = 0f; }
            if (meshes.Count == 0 || Mathf.Abs(rel.y) > 0.15f) rel.y = 0f;
            // front to back: the leg goes in at the heel. The leg's model reaches back from the foot, so its middle sat
            // the shoe too far back (the leg stepped in at the toe): line the heel's opening up with where the leg hangs
            // from instead, and let the toe stick out in front.
            relF = Vector3.Dot(anchor.position - p.transform.position, fwd) + HeelToLeg;
            if (Mathf.Abs(relF) > 0.3f) relF = HeelToLeg;
            centre = p.transform.position + right * relR + fwd * relF + Vector3.up * rel.y;
            // A sensible size if the foot couldn't be measured (or measured silly).
            if (len < 0.04f || len > 0.6f) len = 0.16f;
            if (wid < 0.03f || wid > 0.4f) wid = len * 0.45f;

            var shoe = Shoe(null, side);
            shoe.name = "Red Shoe (worn) " + type;
            // the same shoe at the same size as on the floor (stretched to the semibot's round foot, it was a flat red blob)

            // Put it on the foot, then hang it on the foot's attachment point, so it moves (and casts its shadow) with
            // the foot itself, exactly as the game's own foot cosmetics do.
            shoe.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(fwd));
            shoe.transform.SetParent(anchor, true);
            var foot = new Foot { shoe = shoe, anchor = anchor, reference = meshes.Count > 0 ? meshes[0] : null, local = shoe.transform.localPosition };
            feet.Add(foot);
            Plugin.Log.LogInfo($"Red Shoes on {p.name} {type}: anchor \"{anchor.name}\", foot meshes [{string.Join(", ", meshes.ConvertAll(r => r.name))}], at {centre - p.transform.position} from the player, foot {len:F3} x {wid:F3} m, shoe scale {shoe.transform.localScale}.");
            Show(foot);
        }

        void LateUpdate()
        {
            if (!wearer) return;
            foreach (var f in feet) { Ground(f); Show(f); }
        }

        /// <summary>It hangs on the leg, which swings as they walk: never let it sink below what they stand on (fitted
        /// mid-step, it hung low and went into the floor each time that foot came down).</summary>
        void Ground(Foot f)
        {
            if (!f.shoe) return;
            var t = f.shoe.transform;
            t.localPosition = f.local;
            float floor = wearer.transform.position.y;
            if (t.position.y < floor) t.position += Vector3.up * (floor - t.position.y);
        }

        /// <summary>Seen as the foot is: hidden when the game hides it, shadow-only when the foot is (your own feet in
        /// first person), on the foot's layer.</summary>
        void Show(Foot f)
        {
            if (!f.shoe) return;
            bool show = f.anchor && (f.reference ? f.reference.enabled && f.reference.gameObject.activeInHierarchy : f.anchor.gameObject.activeInHierarchy);
            if (f.shoe.activeSelf != show) f.shoe.SetActive(show);
            if (!show || !f.reference) return;
            f.shoe.layer = f.reference.gameObject.layer;
            var r = f.shoe.GetComponent<MeshRenderer>();
            if (r && r.shadowCastingMode != f.reference.shadowCastingMode) r.shadowCastingMode = f.reference.shadowCastingMode;
        }
    }
}
