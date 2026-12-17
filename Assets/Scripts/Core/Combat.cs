using System.Collections.Generic;
using UnityEngine;

public static class Combat
{
    public const int ActorLayer = 8, ViewmodelLayer = 9;
    public static int WorldMask => 1 << 0;
    public static int ShotMask => (1 << 0) | (1 << ActorLayer);
    static readonly RaycastHit[] hits = new RaycastHit[32];
    static readonly Comparer<RaycastHit> cmp = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

    public struct ShotResult { public bool hit; public Vector3 point, normal; public Actor victim; public bool head; public bool friendly; public Collider col; }

    public static ShotResult Trace(Vector3 origin, Vector3 dir, float range, Actor shooter)
    {
        var res = new ShotResult { point = origin + dir * range };
        int n = Physics.RaycastNonAlloc(origin, dir, hits, range, ShotMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, 0, n, cmp);
        for (int i = 0; i < n; i++)
        {
            var h = hits[i];
            var hz = h.collider.GetComponent<HitZone>();
            if (hz != null)
            {
                if (hz.owner == shooter || !hz.owner.alive) continue;
                res.hit = true; res.point = h.point; res.normal = h.normal; res.col = h.collider;
                if (hz.owner.team == shooter.team) { res.friendly = true; return res; }
                res.victim = hz.owner; res.head = hz.head;
                // prefer head zone if both zones are hit at nearly the same distance
                for (int j = i + 1; j < n && hits[j].distance < h.distance + 0.25f; j++)
                {
                    var hz2 = hits[j].collider.GetComponent<HitZone>();
                    if (hz2 != null && hz2.owner == hz.owner && hz2.head) { res.head = true; res.point = hits[j].point; }
                }
                return res;
            }
            if (h.collider.isTrigger) continue;
            res.hit = true; res.point = h.point; res.normal = h.normal; res.col = h.collider;
            return res;
        }
        return res;
    }

    public static Vector3 Spread(Vector3 dir, float deg)
    {
        if (deg <= 0.001f) return dir;
        Vector2 r = Random.insideUnitCircle * Mathf.Tan(deg * Mathf.Deg2Rad);
        var q = Quaternion.LookRotation(dir);
        return (q * new Vector3(r.x, r.y, 1f)).normalized;
    }

    public static bool LineOfSight(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, WorldMask, QueryTriggerInteraction.Ignore);

    public static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
    }

    public static Bounds LocalBounds(Transform root, Transform space)
    {
        bool init = false; var b = new Bounds();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = space.InverseTransformPoint(mf.transform.TransformPoint(c));
                if (!init) { b = new Bounds(p, Vector3.zero); init = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }
}
