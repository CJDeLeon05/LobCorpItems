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
        static readonly Vector3 ExitDoorAt = new Vector3(0f, 0f, -5f);       // in the room, on its back wall, facing in

        static PrefabRef prefab;
        static Material doorMat, roomMat;

        internal static void BuildAndRegister()
        {
            var go = Loot.CloneValuable(Loot.Big, PrefabName, out var baseMat, out var box);
            Loot.Feel(go, "Very Heavy", "Strong+", null);
            var v = go.GetComponent<ValuableObject>();
            var nv = go.AddComponent<NotValuableObject>();
            if (v) { nv.physAttributePreset = v.physAttributePreset; nv.audioPreset = v.audioPreset; nv.durabilityPreset = v.durabilityPreset; Object.DestroyImmediate(v); }
            nv.hasHealth = false;

            doorMat = Assets.MakeMaterial(baseMat, DisplayName + " Door", Assets.LoadPalette(DoorMesh + "_albedo"), 0.3f);
            roomMat = Assets.MakeMaterial(baseMat, DisplayName + " Room", Assets.LoadPalette(RoomMesh + "_albedo"), 0.1f);
            var model = new GameObject("Shelter Model") { layer = go.layer };
            model.transform.SetParent(go.transform, false);
            model.AddComponent<MeshFilter>().sharedMesh = Assets.LoadMesh(DoorMesh);
            model.AddComponent<MeshRenderer>().sharedMaterial = doorMat;

            Loot.FitBox(box, new Bounds(new Vector3(0f, DoorH / 2f, DoorD / 2f), new Vector3(DoorW, DoorH, DoorD)));
            go.AddComponent<Shelter>();
            prefab = Loot.Register(go, false);
        }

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
            var centre = foot + n * 0.8f + Vector3.up * 1.3f;
            foreach (var c in Physics.OverlapBox(centre, new Vector3(0.8f, 1.1f, 0.6f), Quaternion.LookRotation(n), ~0, QueryTriggerInteraction.Ignore))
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

        void Start()
        {
            current = this;
            grab = GetComponent<PhysGrabObject>();
            view = GetComponent<PhotonView>();
            anchor = transform.position; anchorRot = transform.rotation;
        }

        static string Prompt(string verb) => verb + " <color=#FFFFFF>[" + SemiFunc.InputDisplayReplaceTags("[interact]") + "]</color>";

        void Update()
        {
            Tell.Tick();
            // it is set in the wall: it never moves
            if (SemiFunc.IsMasterClientOrSingleplayer() && grab)
            {
                grab.OverrideKinematic(0.2f); grab.OverrideIndestructible(0.2f);
                if (grab.rb) { grab.rb.isKinematic = true; grab.rb.linearVelocity = Vector3.zero; grab.rb.angularVelocity = Vector3.zero; }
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

        /// <summary>Host: every kind of monster there is breaks out, somewhere away from the players outside.</summary>
        void Breach()
        {
            int cap = Plugin.ShelterMaxMonsters.Value;
            if (let_out >= cap) return;
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points == null || points.Count == 0) return;
            var outside = new List<Vector3>();
            foreach (var p in SemiFunc.PlayerGetList())
                if (p && !p.isDisabled && p.photonView && !inside.Contains(p.photonView.ViewID)) outside.Add(p.transform.position);
            int before = let_out;
            foreach (var setup in REPOLib.Modules.Enemies.AllEnemies)
            {
                if (let_out >= cap) break;
                if (!setup) continue;
                Vector3 at = default; bool found = false;
                for (int k = 0; k < 20 && !found; k++)
                {
                    var lp = points[Random.Range(0, points.Count)];
                    if (!lp) continue;
                    at = lp.transform.position; found = true;
                    foreach (var o in outside) if (Vector3.Distance(o, at) < 15f) { found = false; break; }
                }
                if (!found) { var lp = points[Random.Range(0, points.Count)]; if (!lp) continue; at = lp.transform.position; }
                try
                {
                    var made = REPOLib.Modules.Enemies.SpawnEnemy(setup, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), false);
                    let_out += made != null && made.Count > 0 ? made.Count : 1;
                }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Shelter: {setup.name} would not come out: {e.Message}"); let_out++; }
            }
            Plugin.Log.LogInfo($"Shelter from the 27th of March: everything breaks out ({let_out - before} monsters, {let_out} in all).");
            if (SemiFunc.IsMultiplayer() && view) view.RPC(nameof(BreachRPC), RpcTarget.All);
            else BreachRPC();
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
                    Tell.Local("The safest place on Earth.", 4f);
                }
                else Assets.Play(Assets.LoadSound(Open), transform, 0.8f, 15f);
            }
            else
            {
                inside.Remove(id);
                Assets.Play(Assets.LoadSound(Close), transform, mine ? 1f : 0.8f, 15f);
            }
        }

        [PunRPC]
        public void BreachRPC()
        {
            var cam = CameraT;
            if (cam) Assets.Play(Assets.LoadSound(Alarm), cam, LocalInside ? 0.35f : 0.9f, 10f);
            if (LocalInside) Tell.Local("Outside, it is getting worse.", 4f);
            else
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

        void OnDestroy() { if (current == this) current = null; }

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
                // dim, cold light, and the pale windows
                foreach (var p in new[] { new Vector3(-2f, 3.7f, -2f), new Vector3(2f, 3.7f, -2f), new Vector3(-2f, 3.7f, 2.5f), new Vector3(2f, 3.7f, 2.5f) })
                    Lamp(p, new Color(0.9f, 0.93f, 1f), 1.1f, 8f);
                Lamp(new Vector3(0f, 2.4f, 4.2f), new Color(0.95f, 0.97f, 1f), 1.8f, 7f);
                Assets.Loop(Assets.LoadSound(Hum), room.transform, 0.35f, 30f);
            }

            static void Lamp(Vector3 at, Color c, float intensity, float range)
            {
                var l = new GameObject("Light").AddComponent<UnityEngine.Light>();
                l.transform.SetParent(room.transform, false); l.transform.localPosition = at;
                l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.Soft;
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
