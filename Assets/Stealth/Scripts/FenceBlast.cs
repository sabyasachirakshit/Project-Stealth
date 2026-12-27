using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// A grenade beside a wire fence tears a hole in it that you can walk through.
    public static class FenceBlast
    {
        const float Wide = 2.3f, Reach = 2.6f;

        public static void At(Vector3 p)
        {
            foreach (var c in Physics.OverlapSphere(p, Reach, 1 << Layers.SeeThrough, QueryTriggerInteraction.Ignore))
                if (c is BoxCollider box && c.TryGetComponent<ClimbFence>(out var fence) && c.TryGetComponent<MeshFilter>(out _)) Tear(box, fence, p);
        }

        static void Tear(BoxCollider box, ClimbFence fence, Vector3 p)
        {
            Transform t = box.transform;
            Vector3 size = Vector3.Scale(box.size, t.lossyScale);
            bool alongX = size.x > size.z;
            Vector3 along = alongX ? t.right : t.forward;
            float len = alongX ? size.x : size.z, at = Mathf.Clamp(Vector3.Dot(p - t.position, along), -len * 0.5f, len * 0.5f);
            float a = at - Wide * 0.5f, b = at + Wide * 0.5f;
            var source = t.GetComponent<MeshFilter>().sharedMesh;
            var skin = t.GetComponent<MeshRenderer>();
            // what is left on both sides
            foreach (var (from, to) in new[] { (-len * 0.5f, a), (b, len * 0.5f) })
            {
                if (to - from < 0.12f) continue;
                var go = Object.Instantiate(t.gameObject, t.parent);
                go.name = t.name;
                go.transform.position = t.position + along * ((from + to) * 0.5f);
                var m = Cut(source, alongX, len, from, to, t.lossyScale);
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var c = go.GetComponent<BoxCollider>();
                c.size = m.bounds.size; c.center = m.bounds.center;
            }
            // the torn piece hangs in shreds
            float high = size.y;
            for (int i = 0; i < 9; i++)
            {
                float x = a + Wide * ((i % 3) + 0.5f) / 3f, y = -high * 0.5f + high * ((i / 3) + 0.5f) / 3f;
                var piece = new GameObject("Torn wire") { layer = Layers.Ragdoll };
                piece.transform.SetPositionAndRotation(t.position + along * x + Vector3.up * y, t.rotation);
                piece.AddComponent<MeshFilter>().sharedMesh = Shred(alongX, Wide / 3f, high / 3f);
                piece.AddComponent<MeshRenderer>().sharedMaterial = skin.sharedMaterial;
                var c = piece.AddComponent<BoxCollider>();
                c.size = piece.GetComponent<MeshFilter>().sharedMesh.bounds.size * 0.8f + Vector3.one * 0.03f;
                var body = piece.AddComponent<Rigidbody>();
                body.mass = 1.2f; body.linearDamping = 0.7f; body.angularDamping = 1.5f;
                Vector3 way = (piece.transform.position - p).normalized;
                body.linearVelocity = way * Random.Range(1.5f, 4.5f) + Vector3.up * Random.Range(0f, 2f);
                body.angularVelocity = Random.insideUnitSphere * 5f;
                Litter.Keep(piece, 70f);
            }
            Sfx.Play("MetalBreak", p, 0.9f, 60f, 0.1f);
            Object.Destroy(t.gameObject);
        }

        static Mesh Cut(Mesh source, bool alongX, float len, float from, float to, Vector3 scale)
        {
            var v = source.vertices; var u = source.uv; var n = source.normals;
            float s = alongX ? scale.x : scale.z, mid = (from + to) * 0.5f;
            var m = Object.Instantiate(source);
            for (int i = 0; i < v.Length; i++)
            {
                float here = (alongX ? v[i].x : v[i].z) * s, want = here < 0f ? from : to;
                if (Mathf.Abs(alongX ? n[i].x : n[i].z) < 0.5f)
                {
                    // the pattern stays where it was: find the partner at the other end and walk along the picture
                    for (int k = 0; k < v.Length; k++)
                    {
                        if (k == i || n[k] != n[i]) continue;
                        float there = (alongX ? v[k].x : v[k].z) * s;
                        if (Mathf.Abs(there - here) < len * 0.5f || Mathf.Abs(v[k].y - v[i].y) > 0.001f || Mathf.Abs(alongX ? v[k].z - v[i].z : v[k].x - v[i].x) > 0.001f) continue;
                        u[i] = Vector2.LerpUnclamped(source.uv[i], source.uv[k], (want - here) / (there - here));
                        break;
                    }
                }
                if (alongX) v[i].x = (want - mid) / s; else v[i].z = (want - mid) / s;
            }
            m.vertices = v; m.uv = u;
            m.RecalculateBounds();
            return m;
        }

        static readonly Dictionary<int, Mesh> shreds = new Dictionary<int, Mesh>();

        static Mesh Shred(bool alongX, float w, float h)
        {
            int key = (alongX ? 1 : 0) + Mathf.RoundToInt(h * 100f) * 2 + Random.Range(0, 3) * 100000;
            if (shreds.TryGetValue(key, out var have) && have) return have;
            const int N = 4;
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            float bend = Random.Range(0.10f, 0.28f), twist = Random.Range(-0.2f, 0.2f);
            for (int j = 0; j <= N; j++) for (int i = 0; i <= N; i++)
            {
                float x = (i / (float)N - 0.5f) * w * Random.Range(0.92f, 1.05f), y = (j / (float)N - 0.5f) * h * Random.Range(0.94f, 1.03f), z = bend * Mathf.Sin(j * 0.9f) * 0.6f + twist * x;
                v.Add(alongX ? new Vector3(x, y, z) : new Vector3(z, y, x)); u.Add(new Vector2(x, y));
            }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                int p = j * (N + 1) + i;
                t.AddRange(new[] { p, p + N + 1, p + 1, p + 1, p + N + 1, p + N + 2, p, p + 1, p + N + 1, p + 1, p + N + 2, p + N + 1 });
            }
            var m = new Mesh { name = "Torn wire" };
            m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return shreds[key] = m;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { shreds.Clear(); }
    }
}
