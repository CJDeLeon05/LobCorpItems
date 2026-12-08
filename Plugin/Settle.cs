using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LobCorpItems
{
    /// <summary>
    /// For the big loot. The level drops loot into its spots without asking if it fits, and the big ones end up in walls,
    /// on stairs or under slopes. On the host, right after the level puts one in a spot: if that spot isn't flat floor
    /// with room for the whole of it (measured from its own boxes), it's moved to a big spot or open floor that is.
    /// Only for the level's own spots: one placed by hand stays where it was put.
    /// </summary>
    internal class Settle : MonoBehaviour
    {
        void Start()
        {
            if (SemiFunc.IsMasterClientOrSingleplayer() && SemiFunc.RunIsLevel()) StartCoroutine(Run());
        }

        Bounds shape;   // in its own space, its feet at y 0

        IEnumerator Run()
        {
            yield return null;
            Physics.SyncTransforms();
            if (!Measure()) yield break;
            var volumes = FindObjectsByType<ValuableVolume>(FindObjectsSortMode.None);
            ValuableVolume from = null;
            foreach (var v in volumes) if (v && (v.transform.position - transform.position).sqrMagnitude < 0.09f) { from = v; break; }
            if (!from || Fits(from.transform.position, transform.rotation)) yield break;

            var tries = new List<(Vector3 at, Quaternion rot)>();
            foreach (var v in volumes)
                if (v && v != from && v.VolumeType >= ValuableVolume.Type.Big && !Taken(v.transform.position))
                    for (int k = 0; k < 4; k++) tries.Add((v.transform.position, v.transform.rotation * Quaternion.Euler(0f, 90f * k, 0f)));
            var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
            if (points != null)
                foreach (var lp in points)
                    if (lp && !lp.inStartRoom && !lp.Truck && !(lp.Room && lp.Room.Truck)
                        && Physics.Raycast(lp.transform.position + Vector3.up, Vector3.down, out var fl, 3f, ~0, QueryTriggerInteraction.Ignore))
                        for (int k = 0; k < 4; k++) tries.Add((fl.point, Quaternion.Euler(0f, 90f * k + Random.Range(-10f, 10f), 0f)));
            for (int i = tries.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (tries[i], tries[j]) = (tries[j], tries[i]); }
            string name = gameObject.name.Replace("(Clone)", "").Replace("Valuable ", "").Trim();
            foreach (var (at, rot) in tries)
            {
                if (!Fits(at, rot)) continue;
                var grab = GetComponent<PhysGrabObject>();
                if (grab) grab.Teleport(at + Vector3.up * 0.03f, rot); else transform.SetPositionAndRotation(at + Vector3.up * 0.03f, rot);
                Plugin.Log.LogInfo($"{name}: its spot had no room for it, moved to one that does.");
                yield break;
            }
            Plugin.Log.LogInfo($"{name}: its spot is cramped, and there's no better one in this level.");
        }

        /// <summary>Its size, from its boxes (the loot's own colliders, all at its centre unturned).</summary>
        bool Measure()
        {
            bool any = false;
            foreach (var b in GetComponentsInChildren<BoxCollider>(true))
            {
                if (b.isTrigger) continue;
                var t = b.transform;
                var c = transform.InverseTransformPoint(t.TransformPoint(b.center));
                var s = Vector3.Scale(b.size, t.lossyScale); s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
                var bb = new Bounds(c, s);
                if (!any) { shape = bb; any = true; } else shape.Encapsulate(bb);
            }
            return any;
        }

        /// <summary>Flat floor under all of it, and nothing in the way of the rest.</summary>
        bool Fits(Vector3 at, Quaternion rot)
        {
            rot = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            Vector3 c = shape.center, e = shape.extents;
            float bottom = c.y - e.y;
            // the body, lifted a little off the floor
            var centre = at + rot * new Vector3(c.x, c.y + 0.06f, c.z);
            var half = new Vector3(e.x + 0.05f, e.y - 0.03f, e.z + 0.05f);
            foreach (var col in Physics.OverlapBox(centre, half, rot, ~0, QueryTriggerInteraction.Ignore))
                if (col && !col.transform.IsChildOf(transform)) return false;
            // the floor: under its corners, its sides' middles and its middle, level with where it stands
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var p = at + rot * new Vector3(c.x + x * (e.x - 0.1f), bottom, c.z + z * (e.z - 0.1f));
                    RaycastHit hit = default; float best = float.MaxValue;
                    foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.4f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore))
                        if (!h.transform.IsChildOf(transform) && h.distance < best) { best = h.distance; hit = h; }   // not itself
                    if (best == float.MaxValue || hit.normal.y < 0.95f || Mathf.Abs(hit.point.y - at.y) > 0.08f) return false;
                }
            return true;
        }

        static bool Taken(Vector3 at)
        {
            foreach (var c in Physics.OverlapSphere(at + Vector3.up * 0.4f, 0.4f, ~0, QueryTriggerInteraction.Ignore))
                if (c && c.GetComponentInParent<PhysGrabObject>()) return true;
            return false;
        }
    }
}
