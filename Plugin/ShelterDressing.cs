using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>Flat pictures laid on surfaces: Lobotomy Corporation's blood, soaked into the shelter.</summary>
    internal static class Decal
    {
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static Material Mat(string tex)
        {
            if (mats.TryGetValue(tex, out var m) && m) return m;
            m = new Material(Shader.Find("Standard")) { name = "Decal " + tex, mainTexture = Assets.LoadTexture(tex) };
            // see-through where the picture is: Standard's "Fade"
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.EnableKeyword("_ALPHABLEND_ON"); m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            if (tex == "shelter_logo")
            {
                // paint, not blood: it should still read in the dark, as the game's own materials do
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", m.mainTexture);
                m.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return mats[tex] = m;
        }

        static GameObject Holder(Transform parent, string name, Mesh mesh, string tex)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static Mesh quad;
        /// <summary>On a flat surface whose outward face is `normal`, at `at` (just off it), turned `spin` degrees.</summary>
        internal static void Flat(Transform parent, string tex, Vector3 at, Vector3 normal, float size, float spin)
        {
            if (!quad)
            {
                quad = new Mesh { name = "Decal Quad" };
                quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
                quad.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };
                quad.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
                quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };            // seen from +z
                quad.RecalculateBounds();
            }
            var g = Holder(parent, "Blood", quad, tex);
            g.transform.localPosition = at;
            g.transform.localRotation = Quaternion.LookRotation(normal) * Quaternion.Euler(0f, 0f, spin);
            g.transform.localScale = Vector3.one * size;
        }

        /// <summary>Bent round a pillar of radius r standing at `foot`: centred `angle` degrees round from the side
        /// facing -z, `height` up it.</summary>
        internal static void OnPillar(Transform parent, string tex, Vector3 foot, float r, float angle, float height, float size)
        {
            const int N = 10;
            float R = r + 0.004f, span = size / R, a0 = angle * Mathf.Deg2Rad;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, a = a0 + (u - 0.5f) * span;
                var out_ = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                foreach (float k in new[] { 0f, 1f })
                {
                    v.Add(foot + out_ * R + Vector3.up * (height + (k - 0.5f) * size));
                    n.Add(out_); uv.Add(new Vector2(1f - u, k));
                }
            }
            for (int i = 0; i < N; i++)
            {
                int a = i * 2, b = a + 2;
                t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });        // seen from outside
            }
            var mesh = new Mesh { name = "Pillar Decal" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            Holder(parent, "Blood", mesh, tex);
        }
    }

    /// <summary>
    /// The shelter's furniture, borrowed from REPO's own levels (shelves, lockers, barrels, a bed, a pallet of boxes),
    /// stripped to their looks and their solid parts and turned the industrial grey of the place.
    /// </summary>
    internal static class Props
    {
        /// <summary>Which vanilla piece (first one found of each list) goes where: against which wall (L, R, the
        /// Far wall, the Back wall with the exit and the windows) and where along it, at most how wide and deep, and
        /// whether it stands snug against the piece already on that wall nearest the back (a locker by its shelf).</summary>
        static readonly (string[] names, char wall, float along, float maxW, float maxD, bool snug)[] Plan =
        {
            (new[] { "Metal Storage Shelf", "Arctic Shelf", "Wall Shelf" }, 'L', -2.4f, 9f, 9f, false),
            (new[] { "Metal Storage Shelf", "Arctic Shelf", "Wall Shelf" }, 'L', 0.9f, 9f, 9f, false),
            (new[] { "Metal Storage Shelf", "Arctic Shelf", "Wall Shelf" }, 'R', -2.4f, 9f, 9f, false),
            (new[] { "Gym Locker", "Cabinet" }, 'L', -9f, 9f, 9f, true),       // beside the shelves, clear of the windows
            (new[] { "Gym Locker", "Cabinet" }, 'R', -9f, 9f, 9f, true),
            (new[] { "Barrel Big", "Barrel" }, 'F', 3.4f, 9f, 9f, false),
            (new[] { "Wooden Pallet Boxes", "Wooden Pallet" }, 'F', -3.2f, 2.0f, 2.0f, false),
            (new[] { "Bed", "Manor Bed New 1" }, 'R', 2.3f, 9f, 9f, false),
        };
        const float HalfW = 4f, HalfD = 5f;

        static readonly Dictionary<string, GameObject> found = new Dictionary<string, GameObject>();
        static bool searched, searching;
        static Transform waiting;

        /// <summary>Look through the levels' rooms for the pieces, a room at a time (a door is in this level: the
        /// shelter may be wanted soon).</summary>
        internal static IEnumerator Find()
        {
            if (searched || searching) yield break;
            searching = true;
            var want = new HashSet<string>();
            foreach (var p in Plan) foreach (var n in p.names) want.Add(n);
            var levels = RunManager.instance ? RunManager.instance.levels : null;
            if (levels != null)
                foreach (var level in levels)
                {
                    if (!level) continue;
                    foreach (var list in new[] { level.ModulesNormal1, level.ModulesNormal2, level.ModulesNormal3, level.ModulesPassage1, level.ModulesPassage2,
                                                 level.ModulesPassage3, level.ModulesDeadEnd1, level.ModulesDeadEnd2, level.ModulesDeadEnd3, level.StartRooms })
                    {
                        if (list == null) continue;
                        foreach (var r in list)
                        {
                            if (found.Count >= want.Count) break;
                            // loaded in the background (a whole level room at once would stall the game)
                            GameObject module = null;
                            AsyncOperation op = null;
                            try
                            {
                                if (r != null && r.IsValid() && !string.IsNullOrEmpty(r.ResourcePath))
                                    op = r.Bundle ? (AsyncOperation)r.Bundle.LoadAssetAsync<GameObject>(r.ResourcePath) : Resources.LoadAsync<GameObject>(r.ResourcePath);
                            }
                            catch { }
                            if (op == null) continue;
                            while (!op.isDone) yield return null;
                            module = op is ResourceRequest rr ? rr.asset as GameObject : op is AssetBundleRequest br ? br.asset as GameObject : null;
                            if (module)
                                foreach (var t in module.GetComponentsInChildren<Transform>(true))
                                    if (want.Contains(t.name) && !found.ContainsKey(t.name) && t.GetComponentInChildren<MeshRenderer>(true)) found[t.name] = t.gameObject;
                            yield return null;
                        }
                    }
                }
            searched = true; searching = false;
            Plugin.Log.LogInfo($"Shelter: furniture found: {string.Join(", ", found.Keys)}.");
            if (waiting) { var room = waiting; waiting = null; Furnish(room); }
        }

        internal static void Furnish(Transform room)
        {
            if (!searched) { waiting = room; return; }
            var holder = new GameObject("Props (being made)"); holder.SetActive(false);
            var placed = new List<(char wall, Bounds b)>();
            foreach (var (names, wall, along, maxW, maxD, snug) in Plan)
            {
                GameObject src = null;
                foreach (var n in names) if (found.TryGetValue(n, out src) && src) break; else src = null;
                if (!src) continue;
                try
                {
                    var g = Object.Instantiate(src, holder.transform);
                    var hinges = Hinges(g);                      // read before they're stripped: a locker's door still opens
                    placed.Add((wall, Place(Strip(g), room, wall, along, maxW, maxD, snug, placed)));
                    foreach (var h in hinges) Swing.Make(h.door, g.transform.TransformPoint(h.pivot), g.transform.TransformDirection(h.axis), h.angle);
                }
                catch (System.Exception e) { Plugin.Log.LogWarning($"Shelter: couldn't place {src.name}: {e.Message}"); }
            }
            Object.Destroy(holder);
        }

        /// <summary>Only its looks and its solid parts: none of what makes it work in its own level.</summary>
        static GameObject Strip(GameObject g)
        {
            g.name = g.name.Replace("(Clone)", "").Trim();
            foreach (var j in g.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(j);   // first: the bodies they hang on can't go while they're there
            for (int pass = 0; pass < 4; pass++)
                foreach (var c in g.GetComponentsInChildren<Component>(true))
                {
                    if (!c || c is Transform || c is MeshFilter || c is MeshRenderer || c is LODGroup) continue;
                    if (c is Collider col && !col.isTrigger) continue;
                    try { Object.DestroyImmediate(c); } catch { }
                }
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = Grey(ms[i]);
                r.sharedMaterials = ms;
            }
            return g;
        }

        /// <summary>Its doors: where each one's hinge is and which way and how far it swings (in its own space).</summary>
        static List<(Transform door, Vector3 pivot, Vector3 axis, float angle)> Hinges(GameObject g)
        {
            var list = new List<(Transform, Vector3, Vector3, float)>();
            foreach (var j in g.GetComponentsInChildren<HingeJoint>(true))
            {
                if (!j || !j.GetComponentInChildren<MeshRenderer>(true)) continue;
                float a = j.useLimits ? (Mathf.Abs(j.limits.max) >= Mathf.Abs(j.limits.min) ? j.limits.max : j.limits.min) : 100f;
                if (Mathf.Abs(a) < 20f) a = 100f * Mathf.Sign(a == 0f ? 1f : a);
                list.Add((j.transform, g.transform.InverseTransformPoint(j.transform.TransformPoint(j.anchor)),
                          g.transform.InverseTransformDirection(j.transform.TransformDirection(j.axis)), a));
            }
            return list;
        }

        static Bounds Place(GameObject g, Transform room, char wall, float along, float maxW, float maxD, bool snug, List<(char wall, Bounds b)> placed)
        {
            var t = g.transform;
            t.SetParent(room, false);
            t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity;
            var b = Bounds(g, room);
            if (b.size.y > 3.6f || Mathf.Max(b.size.x, b.size.z) > 3f)
            {
                float s = Mathf.Min(3.6f / b.size.y, 3f / Mathf.Max(b.size.x, b.size.z));
                t.localScale *= s; b = Bounds(g, room);
            }
            // its long side along the wall
            bool wallRunsZ = wall == 'L' || wall == 'R';
            if (snug && wallRunsZ) { t.localRotation = Quaternion.Euler(0f, wall == 'L' ? 90f : -90f, 0f); b = Bounds(g, room); }   // its front to the room
            else if ((b.size.x > b.size.z) == wallRunsZ) { t.localRotation = Quaternion.Euler(0f, 90f, 0f); b = Bounds(g, room); }
            // no wider or deeper than its spot allows (the pallet sits between the crates)
            float w = wallRunsZ ? b.size.z : b.size.x, d = wallRunsZ ? b.size.x : b.size.z;
            float fit = Mathf.Min(1f, maxW / w, maxD / d);
            if (fit < 1f) { t.localScale *= fit; b = Bounds(g, room); }
            Vector3 want;
            switch (wall)
            {
                case 'L': want = new Vector3(-HalfW + b.extents.x + 0.03f, 0f, Mathf.Clamp(along, -HalfD + b.extents.z + 0.03f, HalfD - b.extents.z - 0.03f)); break;
                case 'R': want = new Vector3(HalfW - b.extents.x - 0.03f, 0f, Mathf.Clamp(along, -HalfD + b.extents.z + 0.03f, HalfD - b.extents.z - 0.03f)); break;
                case 'F': want = new Vector3(Mathf.Clamp(along, -HalfW + b.extents.x + 0.03f, HalfW - b.extents.x - 0.03f), 0f, HalfD - b.extents.z - 0.03f); break;
                default: want = new Vector3(Mathf.Clamp(along, -HalfW + b.extents.x + 0.03f, HalfW - b.extents.x - 0.03f), 0f, -HalfD + b.extents.z + 0.03f); break;
            }
            if (snug && wallRunsZ)
            {
                // right up against the back end of what's already on this wall
                float edge = float.MaxValue;
                foreach (var (w2, pb) in placed) if (w2 == wall) edge = Mathf.Min(edge, pb.min.z);
                if (edge < float.MaxValue) want.z = Mathf.Max(edge - b.extents.z - 0.02f, -HalfD + b.extents.z + 0.03f);
            }
            t.localPosition += new Vector3(want.x - b.center.x, -b.min.y + 0.002f, want.z - b.center.z);
            return Bounds(g, room);
        }

        /// <summary>Its bounds in the room's space.</summary>
        static Bounds Bounds(GameObject g, Transform room)
        {
            bool any = false; var b = new Bounds();
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = room.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        // ------------------------------------------------------------------ industrial grey

        static readonly string[] TexProps = { "_MainTex", "_BaseMap", "_BaseTexture", "_AlbedoTexture" };
        static readonly Dictionary<Material, Material> greyMats = new Dictionary<Material, Material>();
        static readonly Dictionary<Texture, Texture2D> greyTex = new Dictionary<Texture, Texture2D>();

        static Material Grey(Material m)
        {
            if (!m) return m;
            if (greyMats.TryGetValue(m, out var g) && g) return g;
            g = new Material(m) { name = m.name + " (shelter grey)" };
            foreach (var p in TexProps)
                if (g.HasProperty(p) && g.GetTexture(p) is Texture tx && tx) g.SetTexture(p, GreyTexture(tx));
            foreach (var p in new[] { "_Color", "_BaseColor", "_AlbedoColor" })
                if (g.HasProperty(p)) { var c = g.GetColor(p); float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; g.SetColor(p, new Color(l * 0.92f, l * 0.95f, l, c.a)); }
            if (g.HasProperty("_EmissionColor")) g.SetColor("_EmissionColor", Color.black);
            g.DisableKeyword("_EMISSION");
            return greyMats[m] = g;
        }

        /// <summary>The same picture with its colour drained out, a little cold.</summary>
        static Texture2D GreyTexture(Texture src)
        {
            if (greyTex.TryGetValue(src, out var t) && t) return t;
            int w = Mathf.Min(src.width, 1024), h = Mathf.Min(src.height, 1024);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var was = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = src.name + " (grey)", wrapMode = src.wrapMode, filterMode = FilterMode.Trilinear };
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                int l = (c.r * 77 + c.g * 151 + c.b * 28) >> 8;
                px[i] = new Color32((byte)(l * 92 / 100), (byte)(l * 95 / 100), (byte)l, c.a);
            }
            t.SetPixels32(px); t.Apply(true);
            return greyTex[src] = t;
        }
    }

    /// <summary>A locker door that swings on its hinge: look at it and [E]. Everyone in the shelter sees it.</summary>
    internal class Swing : MonoBehaviour
    {
        internal static readonly List<Swing> All = new List<Swing>();
        Vector3 axis; float angle, now, want; Quaternion shut;
        Vector3 grip;                         // where it was taken hold of, in the shut hinge's space
        internal Collider[] Parts;

        internal static void Make(Transform door, Vector3 pivotWorld, Vector3 axisWorld, float angle)
        {
            if (!door) return;
            var pivot = new GameObject("Hinge").transform;
            pivot.SetParent(door.parent, false);
            pivot.position = pivotWorld; pivot.rotation = door.parent ? door.parent.rotation : Quaternion.identity;
            door.SetParent(pivot, true);
            var s = pivot.gameObject.AddComponent<Swing>();
            s.axis = pivot.InverseTransformDirection(axisWorld).normalized; s.angle = angle; s.shut = pivot.localRotation;
            s.Parts = door.GetComponentsInChildren<Collider>(true);
            All.RemoveAll(x => !x);
            All.Add(s);
        }

        Quaternion Frame => transform.parent ? transform.parent.rotation * shut : shut;

        /// <summary>Taken hold of at this point (world): remembered as it would be on the shut door.</summary>
        internal void Grip(Vector3 world)
        {
            var local = Quaternion.Inverse(Frame) * (world - transform.position);
            grip = Quaternion.AngleAxis(-now, axis) * Vector3.ProjectOnPlane(local, axis);
        }

        /// <summary>Pulled toward this point (world): the door turns to follow it, within its hinge's reach.</summary>
        internal float Pull(Vector3 world)
        {
            var to = Vector3.ProjectOnPlane(Quaternion.Inverse(Frame) * (world - transform.position), axis);
            if (to.sqrMagnitude < 0.0004f || grip.sqrMagnitude < 0.0004f) return want;
            Set(Vector3.SignedAngle(grip, to, axis), true);
            return want;
        }

        internal void Set(float a, bool now_)
        {
            float lo = Mathf.Min(0f, angle), hi = Mathf.Max(0f, angle);
            want = Mathf.Clamp(a, lo, hi);
            if (now_) Turn(want);
        }

        void Turn(float a)
        {
            float was = now;
            now = a;
            transform.localRotation = shut * Quaternion.AngleAxis(now, axis);
            // the latch: a clunk as it comes off it and as it goes home
            bool wasShut = Mathf.Abs(was) < 4f, isShut = Mathf.Abs(now) < 4f;
            if (wasShut != isShut) Assets.Play(Assets.LoadSound(isShut ? "shelter_close" : "shelter_open"), transform, 0.25f, 8f);
        }

        void Update()
        {
            if (Mathf.Abs(now - want) > 0.01f) Turn(Mathf.MoveTowards(now, want, 300f * Time.deltaTime));
        }

        void OnDestroy() => All.Remove(this);
    }
}
