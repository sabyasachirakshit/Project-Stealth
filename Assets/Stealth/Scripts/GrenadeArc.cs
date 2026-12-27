using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectStealth
{
    /// While you hold a live grenade: the way it will fly, the circle it will hurt, and everything inside that circle.
    public class GrenadeArc : MonoBehaviour
    {
        static GrenadeArc me;
        /// For the self-test.
        public static Vector3 Landing { get; private set; }
        public static bool Shown { get; private set; }
        public static int Marked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { me = null; Shown = false; Marked = 0; }

        LineRenderer way;
        Mesh ring;
        MeshRenderer ringSkin;
        Material path, circle, thing;
        readonly List<Vector3> points = new List<Vector3>(), v = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<Color> tint = new List<Color>();
        readonly List<int> tri = new List<int>();
        readonly List<Renderer> marked = new List<Renderer>();
        readonly Dictionary<Renderer, Material> men = new Dictionary<Renderer, Material>();
        float next;

        public static void Hide()
        {
            if (!me || !Shown) return;
            Shown = false; Marked = 0;
            me.way.enabled = me.ringSkin.enabled = false;
            me.Clear();
        }

        public static void Show(bool on, Vector3 from, Vector3 speed, float radius, Camera cam)
        {
            if (!on || !Fx.Lib || !Fx.Lib.highlight) { Hide(); return; }
            if (!me) { me = new GameObject("Grenade path").AddComponent<GrenadeArc>(); me.Make(); }
            Shown = true;
            me.Draw(from, speed, radius, cam);
        }

        void Make()
        {
            path = new Material(Fx.Lib.highlight); path.SetFloat("_Line", 1f); path.SetFloat("_Dash", 0.55f);
            circle = new Material(Fx.Lib.highlight); circle.SetFloat("_Line", 1f); circle.SetFloat("_Dash", 0f); circle.SetColor("_Color", new Color(3.2f, 0.55f, 0.12f, 1f));
            thing = new Material(Fx.Lib.highlight);
            way = new GameObject("Path").AddComponent<LineRenderer>();
            way.transform.SetParent(transform, false);
            way.sharedMaterial = path; way.textureMode = LineTextureMode.Tile; way.numCornerVertices = 2; way.shadowCastingMode = ShadowCastingMode.Off; way.receiveShadows = false;
            ring = new Mesh { name = "Blast circle" }; ring.MarkDynamic();
            var g = new GameObject("Circle"); g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = ring;
            ringSkin = g.AddComponent<MeshRenderer>(); ringSkin.sharedMaterial = circle; ringSkin.shadowCastingMode = ShadowCastingMode.Off; ringSkin.receiveShadows = false;
        }

        void OnDestroy() { Clear(); Destroy(path); Destroy(circle); Destroy(thing); Destroy(ring); }

        void Clear() { foreach (var m in men) if (m.Key) { m.Key.sharedMaterial = m.Value; m.Key.enabled = false; } men.Clear(); marked.Clear(); }

        void Draw(Vector3 from, Vector3 speed, float radius, Camera cam)
        {
            // the same flight as the real one: gravity, a thud, a short hop
            points.Clear(); points.Add(from);
            Vector3 p = from, s = speed, normal = Vector3.up; const float dt = 0.02f;
            int hits = 0; bool far = false;
            for (float t = 0f; t < PlayerWeapons.Fuse && !far; t += dt)
            {
                s += Physics.gravity * dt;
                if (hits > 0) s *= 1f - 0.8f * dt;
                Vector3 step = s * dt;
                if (Physics.SphereCast(p, 0.035f, step.normalized, out RaycastHit h, step.magnitude, Layers.Solid, QueryTriggerInteraction.Ignore))
                {
                    p += step.normalized * Mathf.Max(0f, h.distance - 0.005f); normal = h.normal;
                    points.Add(p);
                    hits++;
                    if (h.normal.y > 0.6f || hits > 3) far = true;
                    else { Vector3 off = Vector3.Reflect(s, h.normal); s = new Vector3(off.x * 0.30f, off.y * 0.45f, off.z * 0.30f); if (hits > 1) s *= 0.7f; }
                    continue;
                }
                p += step;
                if (((points[points.Count - 1] - p).sqrMagnitude > 0.05f)) points.Add(p);
            }
            Landing = p;
            way.enabled = true;
            way.positionCount = points.Count;
            for (int i = 0; i < points.Count; i++) way.SetPosition(i, points[i]);
            float d0 = Vector3.Distance(cam.transform.position, p);
            way.startWidth = 0.018f; way.endWidth = Mathf.Clamp(d0 * 0.006f, 0.04f, 0.16f);
            way.startColor = new Color(1f, 1f, 1f, 0.15f); way.endColor = new Color(1f, 1f, 1f, 0.95f);

            if (Time.unscaledTime < next && ringSkin.enabled) { Paint(); return; }
            next = Time.unscaledTime + 0.05f;
            Ring(p, radius, d0);
            Find(p, radius);
            Paint();
        }

        static float Ground(Vector3 at) => Physics.Raycast(at + Vector3.up * 2.2f, Vector3.down, out RaycastHit h, 6f, Layers.World, QueryTriggerInteraction.Ignore) ? h.point.y + 0.05f : at.y + 0.05f;

        /// Two circles that lie on whatever is there: where it hurts, and where nobody lives. The space between is tinted.
        void Ring(Vector3 at, float radius, float away)
        {
            const int N = 72;
            v.Clear(); uv.Clear(); tint.Clear(); tri.Clear();
            float line = Mathf.Clamp(away * 0.006f, 0.05f, 0.20f);
            void Band(float a, float b, float alpha, float edge)
            {
                int first = v.Count;
                for (int i = 0; i <= N; i++)
                {
                    float w = i * Mathf.PI * 2f / N; Vector3 d = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                    Vector3 q = at + d * a, r = at + d * b; q.y = Ground(q); r.y = b - a < 0.5f ? q.y : Ground(r);
                    v.Add(q); v.Add(r); uv.Add(new Vector2(w * a, 0.5f - edge)); uv.Add(new Vector2(w * a, 0.5f + edge)); tint.Add(new Color(1f, 1f, 1f, alpha)); tint.Add(new Color(1f, 1f, 1f, alpha));
                    if (i == 0) continue;
                    int k = first + i * 2; tri.Add(k - 2); tri.Add(k - 1); tri.Add(k); tri.Add(k); tri.Add(k - 1); tri.Add(k + 1);
                }
            }
            Band(radius - line, radius, 0.95f, 0.5f);
            Band(radius * 0.55f - line * 0.7f, radius * 0.55f, 0.55f, 0.5f);
            Band(radius * 0.55f, radius - line, 0.035f, 0.2f);
            Band(0.05f, radius * 0.55f, 0.075f, 0.2f);
            Band(0.10f, 0.10f + line * 1.6f, 0.9f, 0.5f);
            ring.Clear(); ring.SetVertices(v); ring.SetUVs(0, uv); ring.SetColors(tint); ring.SetTriangles(tri, 0);
            ringSkin.enabled = true;
        }

        void Find(Vector3 at, float radius)
        {
            Clear();
            Marked = 0;
            foreach (var b in Breakable.All)
            {
                if (b.Broken || (b.transform.position - at).sqrMagnitude > (radius + 5f) * (radius + 5f)) continue;
                if (Take(b.transform, at, radius)) Marked++;
            }
            foreach (var x in FindThings()) if (x && (x.transform.position - at).sqrMagnitude < (radius + 3f) * (radius + 3f) && Take(x.transform, at, radius)) Marked++;
            foreach (var g in GuardAI.All)
            {
                if (g.IsOut || Vector3.Distance(g.BodyPosition, at) > radius * 1.1f || !(g.body.heat is Renderer r) || r.enabled) continue;
                men[r] = r.sharedMaterial; r.sharedMaterial = thing; r.enabled = true; Marked++;
            }
        }

        // barrels, sentry guns and cameras do not come and go often
        MonoBehaviour[] things; float looked = -9f;
        MonoBehaviour[] FindThings()
        {
            if (things != null && Time.unscaledTime - looked < 4f) return things;
            looked = Time.unscaledTime;
            var all = new List<MonoBehaviour>();
            all.AddRange(FindObjectsByType<ExplosiveBarrel>()); all.AddRange(SentryGun.All.FindAll(s => !s.Broken)); all.AddRange(FindObjectsByType<SecurityCamera>());
            return things = all.ToArray();
        }

        bool Take(Transform t, Vector3 at, float radius)
        {
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || marked.Count > 160 || (r.bounds.ClosestPoint(at) - at).sqrMagnitude > radius * radius || r.bounds.size.magnitude > 16f) continue;
                marked.Add(r); any = true;
            }
            return any;
        }

        void Paint()
        {
            var rp = new RenderParams(thing) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = 0 };
            foreach (var r in marked)
            {
                if (!r || !r.isVisible || !r.TryGetComponent<MeshFilter>(out var f) || !f.sharedMesh) continue;
                if (r.isPartOfStaticBatch) continue;
                for (int i = 0; i < f.sharedMesh.subMeshCount; i++) Graphics.RenderMesh(rp, f.sharedMesh, i, r.localToWorldMatrix);
            }
        }
    }
}
