#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Finds the real surface of things (not the simple boxes used for collisions) and lays marks on it.
    /// A mark is cut to the shape of whatever it lands on, so half of it can be on the desk and half on the computer.
    public static class Surface
    {
        class Shape { public Vector3[] v; public int[] t; }
        static readonly Dictionary<Mesh, Shape> shapes = new Dictionary<Mesh, Shape>();
        static readonly RaycastHit[] hits = new RaycastHit[24];
        static readonly Collider[] near = new Collider[24];
        static readonly List<Vector3> outV = new List<Vector3>(), outN = new List<Vector3>();
        static readonly List<Vector2> outU = new List<Vector2>();
        static readonly List<int> outT = new List<int>();
        static readonly List<MeshFilter> filters = new List<MeshFilter>();
        static Vector3[] a = new Vector3[16], b = new Vector3[16];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { shapes.Clear(); }

        static Shape Of(Mesh m)
        {
            if (shapes.TryGetValue(m, out var s)) return s;
            s = m.isReadable ? new Shape { v = m.vertices, t = m.triangles } : null;
            return shapes[m] = s;
        }

        /// A box around a detailed model: good enough to bump into, not to bleed on.
        static bool Coarse(Collider c) => c is BoxCollider && !c.TryGetComponent<MeshFilter>(out _) && c.GetComponentInChildren<MeshFilter>();

        public static bool Ray(Vector3 from, Vector3 dir, float reach, out Vector3 point, out Vector3 normal, out Collider col)
        {
            point = normal = default; col = null;
            dir.Normalize();
            float best = reach;
            int n = Physics.RaycastNonAlloc(from, dir, hits, reach, Layers.World, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Coarse(hits[i].collider)) { Fine(hits[i].collider, from, dir, ref best, ref point, ref normal, ref col); continue; }
                if (hits[i].distance >= best) continue;
                best = hits[i].distance; point = hits[i].point; normal = hits[i].normal; col = hits[i].collider;
            }
            // already inside one of the boxes?
            n = Physics.OverlapSphereNonAlloc(from, 0.02f, near, Layers.World, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Coarse(near[i])) Fine(near[i], from, dir, ref best, ref point, ref normal, ref col);
            return col;
        }

        static readonly RaycastHit[] shots = new RaycastHit[48];

        /// A bullet. Desks, racks and shelves have a simple box around them, and much of that box is air:
        /// the bullet only stops if it meets the real shape, and otherwise flies on, for example over a desk and out of the window.
        public static bool Shot(Vector3 from, Vector3 dir, float reach, int mask, out RaycastHit hit)
        {
            hit = default;
            int n = Physics.RaycastNonAlloc(from, dir, shots, reach, mask, QueryTriggerInteraction.Ignore);
            bool any = false;
            float best = reach;
            // boxes you already stand in count too
            for (int i = 0; i < n; i++)
            {
                var h = shots[i];
                if (h.collider.gameObject.layer == 0 && Coarse(h.collider) && !h.collider.TryGetComponent<StealthLight>(out _)) // a lamp may be hit anywhere
                {
                    float far = best; Vector3 at = default, normal = default; Collider col = null;
                    Fine(h.collider, from, dir, ref far, ref at, ref normal, ref col);
                    if (!col) continue;
                    best = far; hit = h; hit.point = at; hit.normal = normal; hit.distance = far; any = true;
                    continue;
                }
                if (h.distance >= best) continue;
                best = h.distance; hit = h; any = true;
            }
            return any;
        }

        static void Fine(Collider box, Vector3 from, Vector3 dir, ref float best, ref Vector3 point, ref Vector3 normal, ref Collider col)
        {
            box.GetComponentsInChildren(filters);
            foreach (var f in filters)
            {
                if (!f.sharedMesh || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || !r.bounds.IntersectRay(new Ray(from, dir), out float d) || d > best) continue;
                var s = Of(f.sharedMesh);
                if (s == null) continue;
                Vector3 o = f.transform.InverseTransformPoint(from), e = f.transform.InverseTransformPoint(from + dir) - o;
                for (int i = 0; i < s.t.Length; i += 3)
                {
                    Vector3 p0 = s.v[s.t[i]], e1 = s.v[s.t[i + 1]] - p0, e2 = s.v[s.t[i + 2]] - p0, p = Vector3.Cross(e, e2);
                    float det = Vector3.Dot(e1, p);
                    if (det < 1e-9f) continue; // from behind or along it
                    Vector3 q = o - p0;
                    float u = Vector3.Dot(q, p);
                    if (u < 0f || u > det) continue;
                    Vector3 w = Vector3.Cross(q, e1);
                    float v = Vector3.Dot(e, w);
                    if (v < 0f || u + v > det) continue;
                    float t = Vector3.Dot(e2, w) / det;
                    if (t < 0f || t >= best) continue;
                    best = t; point = from + dir * t; normal = f.transform.TransformDirection(Vector3.Cross(e1, e2)).normalized; col = box;
                }
            }
        }

        /// Lays a square picture on everything around the point. Returns the new object, or null if there was nothing to lay it on.
        public static GameObject Stamp(Material mat, Vector3 point, Vector3 normal, float size, Collider on = null, float lift = 0.004f)
        {
            outV.Clear(); outN.Clear(); outU.Clear(); outT.Clear();
            Vector3 x = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            x = Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * x;
            Vector3 y = Vector3.Cross(normal, x);
            var frame = new Matrix4x4(x, y, normal, new Vector4(point.x, point.y, point.z, 1f));
            float half = size * 0.5f, deep = Mathf.Clamp(half, 0.05f, 0.30f);
            lift += Random.Range(0f, 0.003f);

            Transform holder = null;
            if (on)
            {
                var door = on.GetComponentInParent<SlidingDoor>();
                if (on.attachedRigidbody) holder = on.transform; else if (door) holder = on.transform;
            }
            int n = holder ? 1 : Physics.OverlapSphereNonAlloc(point, half * 1.2f, near, Layers.World, QueryTriggerInteraction.Ignore);
            if (holder) near[0] = on;
            for (int i = 0; i < n && outV.Count < 6000; i++)
            {
                var c = near[i];
                if (!holder && (c.attachedRigidbody || c.TryGetComponent<NavIgnore>(out _))) continue; // moving things get their own marks
                if (c is TerrainCollider) { if (normal.y > 0.5f) Ground(c.GetComponent<Terrain>(), point, x, y, half); continue; }
                if (Coarse(c)) c.GetComponentsInChildren(filters);
                else { filters.Clear(); if (c.TryGetComponent<MeshFilter>(out var f)) filters.Add(f); }
                foreach (var f in filters) if (f.sharedMesh && f.TryGetComponent<MeshRenderer>(out var r) && r.enabled && f.gameObject.name != "Glass") Cut(f, frame, half, deep, lift);
            }
            if (outT.Count == 0) return null;

            var mesh = new Mesh { name = "Mark" };
            for (int i = 0; i < outV.Count; i++) outV[i] -= point;
            mesh.SetVertices(outV); mesh.SetNormals(outN); mesh.SetUVs(0, outU); mesh.SetTriangles(outT, 0);
            mesh.RecalculateTangents();
            var go = new GameObject("Mark");
            go.transform.position = point;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var skin = go.AddComponent<MeshRenderer>();
            skin.sharedMaterial = mat;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (holder) go.transform.SetParent(holder, true);
            return go;
        }

        static void Cut(MeshFilter f, Matrix4x4 frame, float half, float deep, float lift)
        {
            var s = Of(f.sharedMesh);
            if (s == null) return;
            Matrix4x4 to = frame.inverse * f.transform.localToWorldMatrix;
            // a quick test in the object's own space before the real work
            Vector3 mid = f.transform.InverseTransformPoint(frame.GetColumn(3)), scale = f.transform.lossyScale;
            float reach = half * 1.75f, rx = reach / Mathf.Max(0.001f, Mathf.Abs(scale.x)), ry = reach / Mathf.Max(0.001f, Mathf.Abs(scale.y)), rz = reach / Mathf.Max(0.001f, Mathf.Abs(scale.z));
            Vector3 lo = mid - new Vector3(rx, ry, rz), hi = mid + new Vector3(rx, ry, rz);
            for (int i = 0; i < s.t.Length; i += 3)
            {
                Vector3 p0 = s.v[s.t[i]], p1 = s.v[s.t[i + 1]], p2 = s.v[s.t[i + 2]];
                if (p0.x < lo.x && p1.x < lo.x && p2.x < lo.x || p0.x > hi.x && p1.x > hi.x && p2.x > hi.x) continue;
                if (p0.y < lo.y && p1.y < lo.y && p2.y < lo.y || p0.y > hi.y && p1.y > hi.y && p2.y > hi.y) continue;
                if (p0.z < lo.z && p1.z < lo.z && p2.z < lo.z || p0.z > hi.z && p1.z > hi.z && p2.z > hi.z) continue;
                a[0] = to.MultiplyPoint3x4(p0); a[1] = to.MultiplyPoint3x4(p1); a[2] = to.MultiplyPoint3x4(p2);
                Vector3 face = Vector3.Cross(a[1] - a[0], a[2] - a[0]).normalized;
                if (face.z < 0.12f) continue;
                int n = 3;
                for (int k = 0; k < 3 && n > 2; k++)
                {
                    float lim = k == 2 ? deep : half;
                    n = Trim(n, k, 1f, lim); if (n < 3) break;
                    n = Trim(n, k, -1f, lim);
                }
                if (n < 3) continue;
                int start = outV.Count;
                Vector3 world = frame.MultiplyVector(face);
                for (int k = 0; k < n; k++)
                {
                    outV.Add(frame.MultiplyPoint3x4(a[k]) + world * lift);
                    outN.Add(world);
                    outU.Add(new Vector2(a[k].x / (2f * half) + 0.5f, a[k].y / (2f * half) + 0.5f));
                }
                for (int k = 2; k < n; k++) { outT.Add(start); outT.Add(start + k - 1); outT.Add(start + k); }
            }
        }

        /// Cuts the polygon in "a" at one side of the box.
        static int Trim(int n, int axis, float sign, float lim)
        {
            int m = 0;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = a[i], q = a[(i + 1) % n];
                float d = lim - sign * p[axis], e = lim - sign * q[axis];
                if (d >= 0f) b[m++] = p;
                if (d >= 0f != e >= 0f) b[m++] = Vector3.Lerp(p, q, d / (d - e));
                if (m > 13) break;
            }
            (a, b) = (b, a);
            return m;
        }

        static void Ground(Terrain t, Vector3 point, Vector3 x, Vector3 y, float half)
        {
            int cells = Mathf.Clamp(Mathf.CeilToInt(half * 5f), 1, 8), start = outV.Count;
            for (int j = 0; j <= cells; j++)
                for (int i = 0; i <= cells; i++)
                {
                    float u = i / (float)cells, v = j / (float)cells;
                    Vector3 p = point + x * ((u - 0.5f) * 2f * half) + y * ((v - 0.5f) * 2f * half);
                    p.y = t.SampleHeight(p) + t.transform.position.y + 0.014f;
                    outV.Add(p); outN.Add(Vector3.up); outU.Add(new Vector2(u, v));
                }
            for (int j = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                {
                    int k = start + j * (cells + 1) + i;
                    foreach (int o in new[] { 0, 1, cells + 1, 1, cells + 2, cells + 1 }) outT.Add(k + o);
                }
            // upward, whichever way x and y happen to turn
            Vector3 c = Vector3.Cross(outV[start + 1] - outV[start], outV[start + cells + 1] - outV[start]);
            if (c.y < 0f) for (int i = outT.Count - cells * cells * 6; i < outT.Count; i += 3) (outT[i + 1], outT[i + 2]) = (outT[i + 2], outT[i + 1]);
        }
    }
}
