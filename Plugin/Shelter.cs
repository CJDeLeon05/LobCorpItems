using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// T-09-82, Shelter from the 27th of March: a steel bunker door, set into a wall somewhere in the level. Take hold of
    /// it and [E] to go in: a sealed concrete shelter, far from everything. Inside nothing can hurt you, health and
    /// stamina slowly come back, and whatever was after you loses you. The exit door takes you back out the same door.
    /// But it keeps itself the safest place on Earth by making the outside worse: once anyone has stayed in for 30
    /// seconds, every kind of monster breaks out across the level, and again every 30 seconds while anyone stays.
    /// It isn't loot: it never moves and takes no valuable's place.
    /// The host places the door, moves people in and out, and lets the monsters loose; each game builds the room and
    /// keeps its own player safe in it.
    /// </summary>
    internal class Shelter : MonoBehaviour
    {
        internal const string PrefabName = "Valuable Shelter";
        internal const string DisplayName = "Shelter from the 27th of March";
        const string DoorMesh = "shelter_door", RoomMesh = "shelter_room", RoomCols = "shelter_room.cols";
        const string Open = "shelter_open", Close = "shelter_close", Alarm = "shelter_alarm", Hum = "shelter_hum";
        const float DoorW = 1.5f, DoorH = 2.45f, DoorD = 0.2f;
        static readonly Vector3 Origin = new Vector3(0f, 1100f, 0f);       // far above any level
        static Vector3 Arrival => Origin + new Vector3(0f, 0.1f, -3.6f);
        const float PillarX = 1.6f;                                            // the pillars, either side of the middle (as in the portrait)
        static readonly Vector3 ExitDoorAt = new Vector3(0f, 0f, -5f);       // in the room, on its back wall, facing in

        static PrefabRef prefab;
        static Material doorMat, roomMat, concreteBase;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, PrefabName, out var baseMat, out var box);
            Loot.Feel(go, "Very Heavy", "Strong+", null);
            var v = go.GetComponent<ValuableObject>();
            var nv = go.AddComponent<NotValuableObject>();
            if (v) { nv.physAttributePreset = v.physAttributePreset; nv.audioPreset = v.audioPreset; nv.durabilityPreset = v.durabilityPreset; Object.DestroyImmediate(v); }
            nv.hasHealth = false;

            doorMat = Assets.MakeMaterial(baseMat, DisplayName + " Door", Assets.LoadPalette(DoorMesh + "_albedo"), 0.3f);
            roomMat = Assets.MakeMaterial(baseMat, DisplayName + " Room", Assets.LoadPalette(RoomMesh + "_albedo"), 0f);
            if (roomMat.HasProperty("_FresnelAmount")) roomMat.SetFloat("_FresnelAmount", 0f);
            concreteBase = baseMat;
            var model = new GameObject("Shelter Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(DoorMesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = doorMat;
            Logo(model.transform);

            Loot.FitBox(box, new Bounds(new Vector3(0f, DoorH / 2f, DoorD / 2f), new Vector3(DoorW, DoorH, DoorD)));
            go.AddComponent<Shelter>();
            prefab = Loot.Register(go, false);
        }

        /// <summary>Company P's mark, on the plate up on the door.</summary>
        static void Logo(Transform door) => Decal.Flat(door, Mark, new Vector3(0f, 1.53f, 0.1215f), Vector3.forward, 0.27f, 0f);
        const string Mark = "shelter_logo";

        // ------------------------------------------------------------------ turning up (host)

        /// <summary>When a level is ready, the host may set the door into a bare stretch of wall beside a path.</summary>
        internal static void LevelReady()
        {
            if (prefab == null || !SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsLevel()) return;
            if (Random.value >= Plugin.ShelterChance.Value) return;
            Physics.SyncTransforms();
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) return;
            for (int tries = 0; tries < 80; tries++)
            {
                var lp = points[Random.Range(0, points.Count)];
                if (!lp) continue;
                for (int d = 0; d < 6; d++)
                {
                    float a = Random.Range(0f, 360f);
                    if (!WallSpot(lp.transform.position, Quaternion.Euler(0f, a, 0f) * Vector3.forward, out var at, out var facing)) continue;
                    REPOLib.Modules.NetworkPrefabs.SpawnNetworkPrefab(prefab, at, facing);
                    Plugin.Log.LogInfo("Shelter from the 27th of March turned up.");
                    return;
                }
            }
            Plugin.Log.LogInfo("Shelter from the 27th of March: no bare wall found this level.");
        }

        static bool Solid(Collider c) => c && !c.isTrigger && !c.GetComponentInParent<PhysGrabObject>() && !c.GetComponentInParent<PlayerAvatar>()
                                         && !c.GetComponentInParent<EnemyParent>();

        /// <summary>A flat, bare wall within reach of a path point, with the floor at its foot and room in front.</summary>
        static bool WallSpot(Vector3 from, Vector3 dir, out Vector3 at, out Quaternion facing)
        {
            at = default; facing = default;
            Vector3 o = from + Vector3.up * 1.2f;
            if (!Physics.Raycast(o, dir, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore) || !Solid(hit.collider)) return false;
            Vector3 n = hit.normal; if (Mathf.Abs(n.y) > 0.08f) return false;
            n.y = 0f; n.Normalize();
            // the floor at its foot
            if (!Physics.Raycast(hit.point + n * 0.5f, Vector3.down, out var floor, 2.5f, ~0, QueryTriggerInteraction.Ignore) || !Solid(floor.collider)) return false;
            if (floor.normal.y < 0.9f) return false;
            // on the level's floor, not on a bench or a crate standing against the wall
            float ground = Physics.Raycast(from + Vector3.up * 0.5f, Vector3.down, out var under, 3f, ~0, QueryTriggerInteraction.Ignore) ? under.point.y : from.y;
            if (Mathf.Abs(floor.point.y - ground) > 0.2f) return false;
            Vector3 foot = new Vector3(hit.point.x, floor.point.y, hit.point.z);
            Vector3 right = Vector3.Cross(Vector3.up, n);
            // the wall is flat and whole where the door goes: every probe meets it at the same depth
            for (int i = -1; i <= 1; i++)
                for (int j = 0; j < 4; j++)
                {
                    Vector3 p = foot + right * (i * 0.72f) + Vector3.up * (0.15f + j * 0.75f) + n * 0.5f;
                    if (!Physics.Raycast(p, -n, out var h, 0.7f, ~0, QueryTriggerInteraction.Ignore) || !Solid(h.collider)) return false;
                    if (Mathf.Abs(h.distance - 0.5f) > 0.05f || Vector3.Dot(h.normal, n) < 0.97f) return false;
                }
            // nothing in front of it: room to stand and to come out
            var centre = foot + n * 0.8f + Vector3.up * 1.2f;
            foreach (var c in Physics.OverlapBox(centre, new Vector3(0.8f, 1.12f, 0.75f), Quaternion.LookRotation(n), ~0, QueryTriggerInteraction.Ignore))
                if (c) return false;
            at = foot + n * 0.005f;
            facing = Quaternion.LookRotation(n);
            return true;
        }

        // ------------------------------------------------------------------ the door (everyone)

        static Shelter current;              // this level's
        PhysGrabObject grab;
        PhotonView view;
        Vector3 anchor; Quaternion anchorRot;
        readonly HashSet<int> inside = new HashSet<int>();          // view ids of players in the shelter, as everyone sees it
        float lastAsk;

        /// <summary>Our own player is in the shelter: nothing may hurt them.</summary>
        internal static bool LocalInside => current && PlayerAvatar.instance && PlayerAvatar.instance.photonView
                                            && current.inside.Contains(PlayerAvatar.instance.photonView.ViewID);

        /// <summary>Anyone at all in the shelter, as this game sees it.</summary>
        internal static bool AnyoneInside => current && current.inside.Count > 0;
        /// <summary>Where a player counts as being: at the door, if they're in the shelter.</summary>
        internal static Vector3 Where(PlayerAvatar p)
            => current && p.photonView && current.inside.Contains(p.photonView.ViewID) ? current.OutsideSpot : p.transform.position;

        void Start()
        {
            current = this;
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            anchor = transform.position; anchorRot = transform.rotation;
            StartCoroutine(Props.Find());        // its furniture, ready for when someone goes in
        }

        // inside it is dark: the level's own ambient light is kept out while you're in
        static bool darkened; static Color ambientWas; static float ambientIntensityWas;
        void LateUpdate()
        {
            bool inNow = LocalInside;
            if (inNow && !darkened)
            {
                darkened = true; ambientWas = RenderSettings.ambientLight; ambientIntensityWas = RenderSettings.ambientIntensity;
            }
            if (inNow) { RenderSettings.ambientLight = new Color(0.03f, 0.035f, 0.045f); RenderSettings.ambientIntensity = 0.3f; }
            else if (darkened) { darkened = false; RenderSettings.ambientLight = ambientWas; RenderSettings.ambientIntensity = ambientIntensityWas; }
        }

        static string Prompt(string verb) => verb + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Update()
        {
            Tell.Tick();
            // it is set in the wall: it never moves
            if (SemiFunc.IsMasterClientOrSingleplayer() && grab)
            {
                grab.OverrideKinematic(0.2f); grab.OverrideIndestructible(0.2f);
                if (grab.rb && !grab.rb.isKinematic)
                {
                    grab.rb.linearVelocity = Vector3.zero; grab.rb.angularVelocity = Vector3.zero;   // (only while it can still move: a frozen body logs a warning for this, every frame)
                    grab.rb.isKinematic = true;
                }
                if ((transform.position - anchor).sqrMagnitude > 0.0001f || Quaternion.Angle(transform.rotation, anchorRot) > 0.1f)
                    transform.SetPositionAndRotation(anchor, anchorRot);
            }

            var me = PlayerAvatar.instance;
            bool alive = me && !me.isDisabled && !me.deadSet;
            int myId = me && me.photonView ? me.photonView.ViewID : -1;
            if (grab && grab.grabbedLocal && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Prompt("Enter"));
            if (alive && grab && grab.grabbedLocal && SemiFunc.InputDown(InputKey.Interact) && Time.time - lastAsk > 1f && !inside.Contains(myId))
            {
                lastAsk = Time.time;
                Ask(nameof(EnterRPC), myId);
            }

            if (LocalInside) InsideLocal(me, alive);
            if (SemiFunc.IsMasterClientOrSingleplayer()) HostTick();
        }

        void Ask(string rpc, int id)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(rpc, RpcTarget.MasterClient, id);
            else if (rpc == nameof(EnterRPC)) EnterRPC(id); else ExitRPC(id);
        }

        void Say(string rpc, int id, bool on)
        {
            if (SemiFunc.IsMultiplayer() && view) view.RPC(rpc, RpcTarget.All, id, on);
            else InsideRPC(id, on);
        }

        Vector3 OutsideSpot => anchor + anchorRot * new Vector3(0f, 0.1f, 1.0f);

        // ------------------------------------------------------------------ in and out (host)

        readonly Dictionary<int, float> since = new Dictionary<int, float>();      // host: when each went in
        float nextBreach = -1f;
        int let_out;

        [PunRPC]
        public void EnterRPC(int id)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || inside.Contains(id)) return;
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(id);
            if (!p || p.isDisabled || p.deadSet) return;
            since[id] = Time.time;
            Say(nameof(InsideRPC), id, true);
            Forget(p);
            p.Spawn(Arrival + new Vector3(Random.Range(-0.8f, 0.8f), 0f, 0f), Quaternion.identity);
        }

        [PunRPC]
        public void ExitRPC(int id)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() || !inside.Contains(id)) return;
            since.Remove(id);
            Say(nameof(InsideRPC), id, false);
            var p = SemiFunc.PlayerAvatarGetFromPhotonID(id);
            if (p && !p.isDisabled) p.Spawn(OutsideSpot, anchorRot);
        }

        void HostTick()
        {
            // anyone gone (left the game) is out
            List<int> gone = null;
            foreach (var id in since.Keys) if (!SemiFunc.PlayerAvatarGetFromPhotonID(id)) (gone ??= new List<int>()).Add(id);
            if (gone != null) foreach (var id in gone) { since.Remove(id); Say(nameof(InsideRPC), id, false); }

            float longest = 0f;
            foreach (var t in since.Values) longest = Mathf.Max(longest, Time.time - t);
            if (since.Count == 0) { nextBreach = -1f; return; }
            if (longest < Plugin.ShelterSafeSeconds.Value) return;
            if (nextBreach < 0f || Time.time >= nextBreach)
            {
                nextBreach = Time.time + Plugin.ShelterSafeSeconds.Value;
                Breach();
            }
        }

        /// <summary>Host: the dangerous ones break out, one of each tier 2 and tier 3 monster, somewhere away from the
        /// players outside. They come out a few at a time, not all in one frame.</summary>
        void Breach()
        {
            if (let_out >= Plugin.ShelterMaxMonsters.Value || !EnemyDirector.instance) return;
            // single monsters only (no packs of gnomes), each kind once, a handful of them, picked at random
            var kinds = new List<EnemySetup>(); var names = new HashSet<string>();
            foreach (var list in new[] { EnemyDirector.instance.enemiesDifficulty2, EnemyDirector.instance.enemiesDifficulty3 })
                if (list != null)
                    foreach (var e in list)
                    {
                        if (!e || e.spawnObjects == null || e.spawnObjects.Count != 1 || e.spawnObjects[0] == null) continue;
                        if (names.Add(e.spawnObjects[0].PrefabName ?? e.name)) kinds.Add(e);
                    }
            for (int i = kinds.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); }
            int room = Mathf.Min(Plugin.ShelterPerBreach.Value, Plugin.ShelterMaxMonsters.Value - let_out);
            if (kinds.Count > room) kinds.RemoveRange(room, kinds.Count - room);
            StartCoroutine(LetOut(kinds));
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(BreachRPC), RpcTarget.All);
            else BreachRPC();
        }

        System.Collections.IEnumerator LetOut(List<EnemySetup> kinds)
        {
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) yield break;
            int before = let_out;
            foreach (var setup in kinds)
            {
                if (let_out >= Plugin.ShelterMaxMonsters.Value) break;
                var outside = new List<Vector3>();
                foreach (var p in SemiFunc.PlayerGetList())
                    if (p && !p.isDisabled && p.photonView && !inside.Contains(p.photonView.ViewID)) outside.Add(p.transform.position);
                Vector3 at = default; bool found = false;
                for (int k = 0; k < 20 && !found; k++)
                {
                    var lp = points[Random.Range(0, points.Count)];
                    if (!lp) continue;
                    at = lp.transform.position; found = true;
                    foreach (var o in outside) if (Vector3.Distance(o, at) < 15f) { found = false; break; }
                }
                if (!found) { var lp = points[Random.Range(0, points.Count)]; if (lp) at = lp.transform.position; else continue; }
                try
                {
                    var made = REPOLib.Modules.Enemies.SpawnEnemy(setup, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), false);
                    let_out += made != null && made.Count > 0 ? made.Count : 1;
                    if (made != null && made.Count > 1) Plugin.Log.LogInfo($"Shelter: {setup.name} came out as {made.Count}.");
                }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Shelter: {setup.name} would not come out: {e.Message}"); let_out++; }
                yield return new WaitForSeconds(0.4f);
            }
            Plugin.Log.LogInfo($"Shelter from the 27th of March: the dangerous ones break out ({let_out - before} monsters, {let_out} in all).");
        }

        static void Forget(PlayerAvatar p)
        {
            var dir = EnemyDirector.instance;
            if (!dir || dir.enemiesSpawned == null || !p.photonView) return;
            int id = p.photonView.ViewID;
            foreach (var parent in dir.enemiesSpawned)
            {
                var e = parent ? parent.Enemy : null;
                if (!e) continue;
                if (e.HasVision && e.Vision && e.Vision.VisionTriggered != null && e.Vision.VisionTriggered.ContainsKey(id)) e.Vision.VisionTriggered[id] = false;
                if (e.TargetPlayerAvatar == p) e.DisableChase(1f);
            }
        }

        // ------------------------------------------------------------------ everyone

        [PunRPC]
        public void InsideRPC(int id, bool on)
        {
            var me = PlayerAvatar.instance;
            bool mine = me && me.photonView && me.photonView.ViewID == id;
            if (on)
            {
                inside.Add(id);
                Room.Make();
                if (mine)
                {
                    enteredAt = Time.time;
                    Assets.Play(Assets.LoadSound(Open), transform, 1f, 15f);
                    Room.Arrive();
                    StartCoroutine(Face(Quaternion.identity));                   // into the room
                    Tell.Local("The safest place on Earth.", 4f);
                }
                else Assets.Play(Assets.LoadSound(Open), transform, 0.8f, 15f);
            }
            else
            {
                inside.Remove(id);
                if (mine) StartCoroutine(Face(anchorRot));                       // your back to the door
                Assets.Play(Assets.LoadSound(Close), transform, mine ? 1f : 0.8f, 15f);
            }
        }

        /// <summary>Turn our own view (the camera's aim, which the body follows) to face this way, and again once the
        /// move has landed.</summary>
        System.Collections.IEnumerator Face(Quaternion facing)
        {
            var flat = Quaternion.Euler(0f, facing.eulerAngles.y, 0f);
            for (int i = 0; i < 3; i++)
            {
                if (CameraAim.Instance) CameraAim.Instance.SetPlayerAim(flat, true);
                yield return new WaitForSeconds(0.15f);
            }
        }

        [PunRPC]
        public void LockerRPC(int which, float angle)
        {
            if (which < 0 || which >= Swing.All.Count || !Swing.All[which]) return;
            Swing.All[which].Set(angle, false);
        }

        // a locker door being pulled round, as with the game's own: hold grab on it and move
        int dragging = -1; float dragDist, sentAngle, sentAt;

        [PunRPC]
        public void BreachRPC()
        {
            var cam = CameraT;
            if (cam) Assets.Play(Assets.LoadSound(Alarm), cam, LocalInside ? 0.35f : 0.9f, 10f);
            if (!LocalInside)
            {
                Tell.Local("Everything has broken out.", 4f);
                if (CameraGlitch.Instance) CameraGlitch.Instance.PlayLong();
            }
        }

        static Transform CameraT => CameraUtils.Instance && CameraUtils.Instance.MainCamera ? CameraUtils.Instance.MainCamera.transform
                                  : Camera.main ? Camera.main.transform : null;

        // ------------------------------------------------------------------ our own player, inside

        float enteredAt, healOwed;

        void InsideLocal(PlayerAvatar me, bool alive)
        {
            if (!alive) return;
            // slowly, it mends you
            healOwed += Plugin.ShelterHealPerSecond.Value * Time.deltaTime;
            if (healOwed >= 1f && me.playerHealth) { int n = Mathf.FloorToInt(healOwed); healOwed -= n; me.playerHealth.Heal(n, false); }
            var pc = PlayerController.instance;
            if (pc) pc.EnergyCurrent = Mathf.Min(pc.EnergyStart, pc.EnergyCurrent + 4f * Time.deltaTime);

            // the move up here didn't take, or you fell out: put yourself in the room
            if (Time.time - enteredAt > 1.5f && me.transform.position.y < Origin.y - 20f)
            {
                Room.Put(Arrival, Quaternion.identity);
                enteredAt = Time.time;
            }

            // a locker door: grab it and swing it, as with the game's own lockers
            var lc = CameraT;
            if (dragging >= 0 && (!lc || !SemiFunc.InputHold(InputKey.Grab) || dragging >= Swing.All.Count || !Swing.All[dragging])) dragging = -1;
            if (dragging < 0 && lc && SemiFunc.InputDown(InputKey.Grab)
                && Physics.Raycast(lc.position, lc.forward, out var lh, 2.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                dragging = Swing.All.FindIndex(sw => sw && System.Array.IndexOf(sw.Parts, lh.collider) >= 0);
                if (dragging >= 0) { dragDist = lh.distance; Swing.All[dragging].Grip(lh.point); }
            }
            if (dragging >= 0)
            {
                var sw = Swing.All[dragging];
                float a = sw.Pull(lc.position + lc.forward * dragDist);
                if (Mathf.Abs(a - sentAngle) > 2f && Time.time - sentAt > 0.08f && SemiFunc.IsMultiplayer() && view)
                {
                    sentAngle = a; sentAt = Time.time;
                    view.RPC(nameof(LockerRPC), RpcTarget.Others, dragging, a);
                }
                return;
            }

            // the exit: look at it and [E]
            var cam = CameraT;
            bool atExit = cam && Room.ExitCollider && Physics.Raycast(cam.position, cam.forward, out var hit, 2.6f, ~0, QueryTriggerInteraction.Ignore)
                          && hit.collider == Room.ExitCollider;
            if (atExit && ItemInfoUI.instance && Tell.ShowingNow == null) ItemInfoUI.instance.ItemInfoText(null, Prompt("Exit"));
            if (atExit && SemiFunc.InputDown(InputKey.Interact) && Time.time - lastAsk > 1f)
            {
                lastAsk = Time.time;
                Ask(nameof(ExitRPC), me.photonView ? me.photonView.ViewID : -1);
            }
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (darkened) { darkened = false; RenderSettings.ambientLight = ambientWas; RenderSettings.ambientIntensity = ambientIntensityWas; }
        }

        // ------------------------------------------------------------------ the room (each game builds its own)

        internal static class Room
        {
            static GameObject room;
            internal static Collider ExitCollider;

            internal static void Make()
            {
                if (room) return;
                room = new GameObject("Shelter from the 27th of March (inside)");   // in the level's scene: it goes with it
                room.transform.position = Origin;
                var shell = new GameObject("Room");
                shell.transform.SetParent(room.transform, false);
                shell.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(RoomMesh);
                shell.AddComponent<MeshRenderer>().sharedMaterial = roomMat;
                // the concrete shell, textured
                Concrete(shell.transform, "shelter_floor", "shelter_floor", 3f);
                Concrete(shell.transform, "shelter_ceiling", "shelter_ceiling", 3f);
                Concrete(shell.transform, "shelter_walls", "shelter_wall", 2.4f);
                Concrete(shell.transform, "shelter_pillars", "shelter_pillar", 1.75f, true);
                // its walls, floor, pillars and crates are solid
                var b = Assets.Bytes(RoomCols);
                int n = System.BitConverter.ToInt32(b, 0);
                for (int i = 0; i < n; i++)
                {
                    float F(int k) => System.BitConverter.ToSingle(b, 4 + (i * 6 + k) * 4);
                    var c = shell.AddComponent<BoxCollider>();
                    c.center = new Vector3(F(0), F(1), F(2)); c.size = new Vector3(F(3), F(4), F(5));
                }
                // the way out: the same door, on the back wall, facing in
                var exit = new GameObject("Exit");
                exit.transform.SetParent(room.transform, false);
                exit.transform.localPosition = ExitDoorAt;
                exit.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(DoorMesh);
                exit.AddComponent<MeshRenderer>().sharedMaterial = doorMat;
                var ec = exit.AddComponent<BoxCollider>();
                ec.center = new Vector3(0f, DoorH / 2f, DoorD / 2f); ec.size = new Vector3(DoorW, DoorH, DoorD);
                ExitCollider = ec;
                Logo(exit.transform);
                // dark: what light there is comes in through the two tall windows by the exit, and falls in panes on
                // the bare far wall
                foreach (float x in new[] { -2.5f, 2.5f })
                {
                    Window(new Vector3(x, 2.3f, -4.975f), new Vector2(1.5f, 2.4f));
                    var l = Lamp(new Vector3(x, 2.5f, -4.8f), new Color(0.82f, 0.88f, 1f), 3.2f, 16f);
                    l.type = LightType.Spot; l.spotAngle = 50f; l.innerSpotAngle = 20f;
                    l.cookie = PaneCookie();
                    l.transform.localRotation = Quaternion.LookRotation(new Vector3(-x * 0.06f, -0.12f, 1f));
                }
                Lamp(new Vector3(0f, 2.0f, -2.5f), new Color(0.7f, 0.75f, 0.85f), 0.25f, 9f).shadows = LightShadows.None;   // the faintest fill
                Blood(room.transform);
                Props.Furnish(room.transform);
                Assets.Loop(Assets.LoadSound(Hum), room.transform, 0.35f, 30f);
            }

            /// <summary>A pane of pale daylight: it glows.</summary>
            static void Window(Vector3 at, Vector2 size)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(g.GetComponent<Collider>());
                g.name = "Window";
                g.transform.SetParent(room.transform, false);
                g.transform.localPosition = at; g.transform.localScale = new Vector3(size.x, size.y, 1f);
                g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // a quad shows its face to -z: turn it to face into the room (+z)
                var m = new Material(Shader.Find("Standard")) { name = "Shelter Window" };
                m.color = new Color(0.85f, 0.9f, 0.95f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.85f, 0.9f, 1f) * 1.6f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                g.GetComponent<Renderer>().sharedMaterial = m;
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            /// <summary>A piece of the shell with a concrete picture laid on it: flat pieces are mapped straight onto
            /// each face (a tile every `tile` metres); the pillars are wrapped round, once.</summary>
            static void Concrete(Transform parent, string mesh, string tex, float tile, bool pillars = false)
            {
                var src = Assets.LoadMesh(mesh);
                var m = Object.Instantiate(src); m.name = mesh + " (mapped)";
                var v = m.vertices; var n = m.normals; var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var p = v[i]; var a = n.Length > i ? n[i] : Vector3.up;
                    if (pillars)
                    {
                        var c = new Vector3(p.x < 0f ? -PillarX : PillarX, 0f, 0.8f);
                        float ang = Mathf.Atan2(p.x - c.x, -(p.z - c.z));               // the seam round the back, out of sight
                        uv[i] = new Vector2(ang / (2f * Mathf.PI) + 0.5f, -p.y / tile);
                    }
                    else if (Mathf.Abs(a.y) >= Mathf.Abs(a.x) && Mathf.Abs(a.y) >= Mathf.Abs(a.z)) uv[i] = new Vector2(p.x, p.z) / tile;
                    else if (Mathf.Abs(a.x) >= Mathf.Abs(a.z)) uv[i] = new Vector2(p.z, -p.y) / tile;
                    else uv[i] = new Vector2(p.x, -p.y) / tile;
                }
                m.uv = uv;
                var t = Assets.LoadTexture(tex);
                t.wrapMode = TextureWrapMode.Repeat; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 8;
                var g = new GameObject(mesh);
                g.transform.SetParent(parent, false);
                g.AddComponent<MeshFilter>().sharedMesh = m;
                var mat = Assets.MakeMaterial(concreteBase, DisplayName + " " + tex, t, 0f);
                if (mat.HasProperty("_FresnelAmount")) mat.SetFloat("_FresnelAmount", 0f);
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }

            static Texture2D cookie;
            /// <summary>A window's shape for its light: four panes in a frame.</summary>
            static Texture2D PaneCookie()
            {
                if (cookie) return cookie;
                const int S = 128;
                cookie = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Shelter Window Light" };
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (S - 1f), v = y / (S - 1f);
                        bool frame = u < 0.2f || u > 0.8f || v < 0.12f || v > 0.88f;           // the window, taller than wide
                        bool bar = Mathf.Abs(u - 0.5f) < 0.022f || Mathf.Abs(v - 0.5f) < 0.022f;
                        byte a = (byte)(frame || bar ? 0 : 255);
                        px[y * S + x] = new Color32(255, 255, 255, a);
                    }
                cookie.SetPixels32(px); cookie.Apply();
                return cookie;
            }

            /// <summary>Old blood, Lobotomy Corporation's own splatters, on the floor, the walls, the pillars and a crate.</summary>
            static void Blood(Transform room)
            {
                // first, Company P's mark on each supply chest
                foreach (var c in new[] { new Vector3(0.4f, 0.38f, 3.694f), new Vector3(0.4f, 1.18f, 3.694f), new Vector3(-1.05f, 0.38f, 3.694f),
                                          new Vector3(2.05f, 0.38f, 3.694f), new Vector3(-3.0f, 0.38f, 1.994f) })
                    Decal.Flat(room, Mark, c, Vector3.back, 0.23f, 0f);
                // floor pools: (x, z, size, which)
                foreach (var b in new[] { new Vector4(0.4f, 2.0f, 1.3f, 0), new Vector4(-0.8f, 3.1f, 0.8f, 1), new Vector4(1.6f, -0.5f, 0.7f, 2),
                                          new Vector4(-2.0f, -2.2f, 0.6f, 3), new Vector4(0.9f, 3.6f, 1.0f, 4), new Vector4(-0.3f, -1.4f, 0.5f, 2) })
                    Decal.Flat(room, "shelter_pool" + (int)b.w, new Vector3(b.x, 0.004f, b.y), Vector3.up, b.z, Random.Range(0f, 360f));
                // walls
                Decal.Flat(room, "shelter_blood0", new Vector3(-3.996f, 1.4f, -1.6f), Vector3.right, 0.9f, 10f);
                Decal.Flat(room, "shelter_blood2", new Vector3(-3.0f, 1.0f, 4.996f), Vector3.back, 0.7f, -20f);
                Decal.Flat(room, "shelter_blood4", new Vector3(1.4f, 1.2f, -4.996f), Vector3.forward, 0.6f, 5f);
                Decal.Flat(room, "shelter_blood1", new Vector3(3.996f, 0.6f, 0.4f), Vector3.left, 0.8f, 0f);
                // a crate
                Decal.Flat(room, "shelter_blood3", new Vector3(0.15f, 1.15f, 3.696f), Vector3.back, 0.45f, 30f);
                // and more, of every size, scattered the same way on everyone's game
                var rnd = new System.Random(2703);
                float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
                for (int i = 0; i < 16; i++)
                {
                    float size = i < 5 ? R(0.15f, 0.35f) : i < 12 ? R(0.4f, 0.9f) : R(1.0f, 1.7f);
                    Decal.Flat(room, "shelter_pool" + rnd.Next(5), new Vector3(R(-3.6f, 3.6f), 0.0042f + i * 0.0003f, R(-4.2f, 4.4f)), Vector3.up, size, R(0f, 360f));
                }
                for (int i = 0; i < 10; i++)
                {
                    float size = i < 4 ? R(0.15f, 0.3f) : R(0.35f, 1.0f), y = R(0.3f, 2.6f), along = R(-3.4f, 3.4f);
                    string tex = "shelter_blood" + rnd.Next(5);
                    switch (rnd.Next(4))
                    {
                        case 0: Decal.Flat(room, tex, new Vector3(-3.995f, y, along), Vector3.right, size, R(0f, 360f)); break;
                        case 1: Decal.Flat(room, tex, new Vector3(3.995f, y, along), Vector3.left, size, R(0f, 360f)); break;
                        case 2: Decal.Flat(room, tex, new Vector3(along, y, 4.995f), Vector3.back, size, R(0f, 360f)); break;
                        default:
                            float x = Mathf.Abs(along) < 1.1f ? Mathf.Sign(along + 0.01f) * R(1.1f, 1.6f) : along;   // not over the exit
                            Decal.Flat(room, tex, new Vector3(x, Mathf.Min(y, 1.0f), -4.995f), Vector3.forward, size, R(0f, 360f)); break;
                    }
                }
                Decal.OnPillar(room, "shelter_blood2", new Vector3(-PillarX, 0f, 0.8f), 0.55f, 120f, 0.9f, 0.3f);
                Decal.OnPillar(room, "shelter_blood4", new Vector3(PillarX, 0f, 0.8f), 0.55f, -40f, 1.5f, 0.25f);
                // the pillars, bent round them
                Decal.OnPillar(room, "shelter_blood0", new Vector3(-PillarX, 0f, 0.8f), 0.55f, -150f, 1.7f, 0.55f);
                Decal.OnPillar(room, "shelter_blood3", new Vector3(PillarX, 0f, 0.8f), 0.55f, 160f, 2.4f, 0.7f);
                Decal.OnPillar(room, "shelter_blood1", new Vector3(PillarX, 0f, 0.8f), 0.55f, -120f, 0.45f, 0.5f);
            }

            static UnityEngine.Light Lamp(Vector3 at, Color c, float intensity, float range)
            {
                var l = new GameObject("Light").AddComponent<UnityEngine.Light>();
                l.transform.SetParent(room.transform, false); l.transform.localPosition = at;
                l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.Soft;
                return l;
            }

            internal static void Arrive() { }

            /// <summary>Move the local player (their controller drives their avatar).</summary>
            internal static void Put(Vector3 at, Quaternion rot)
            {
                var pc = PlayerController.instance;
                if (!pc) return;
                pc.transform.SetPositionAndRotation(at, rot);
                if (pc.rb) { pc.rb.position = at; pc.rb.linearVelocity = Vector3.zero; }
                var me = pc.playerAvatarScript;
                if (me && me.rb) { me.rb.position = at; me.transform.position = at; }
            }
        }
    }
}
