using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Every bullet hole and cut bleeds from where it is, until there is nothing left in the body.
    public class Bleeding : MonoBehaviour
    {
        class Hole { public Transform bone; public Vector3 at, way; public float flow, next, age; }

        /// 1 = full, 0 = empty.
        public float Left { get; private set; }
        public int Holes => holes.Count;

        readonly List<Hole> holes = new List<Hole>();
        readonly List<GrowingPool> pools = new List<GrowingPool>();
        GuardAI guard;
        Vector3 lastDrop;
        float still, nextPool;

        public static Bleeding Of(GuardAI g)
        {
            if (g.TryGetComponent<Bleeding>(out var b)) return b;
            b = g.gameObject.AddComponent<Bleeding>();
            b.guard = g;
            b.Left = 1f;
            return b;
        }

        /// flow: 1 for a bullet in the body, 3 for a cut throat.
        public void Open(Transform bone, Vector3 point, Vector3 outward, float flow)
        {
            if (Left <= 0f || !bone) return;
            if (holes.Count > 14) { holes[Random.Range(0, holes.Count)].flow += flow * 0.5f; return; }
            holes.Add(new Hole { bone = bone, at = bone.InverseTransformPoint(point), way = bone.InverseTransformDirection(outward.normalized), flow = flow });
            enabled = true;
        }

        void Update()
        {
            if (holes.Count == 0) return;
            float dt = Time.deltaTime, all = 0f;
            bool down = guard.IsOut || guard.State == GuardState.Downed;
            still = down && (!guard.body.Limp || guard.body.bones[0].linearVelocity.sqrMagnitude < 0.05f) ? still + dt : 0f;
            var eye = PlayerController.Instance;
            bool close = eye && Vector3.Distance(eye.transform.position, guard.BodyPosition) < 30f;
            foreach (var h in holes)
            {
                h.age += dt;
                all += h.flow;
                if (!close || guard.body.InPieces) continue;
                // It pumps with the heart at first, then only runs. A steady stream of small drops, never separate puffs.
                float beat = h.age < 6f ? Mathf.Pow(0.5f + 0.5f * Mathf.Sin(h.age * 7.2f), 2.2f) * Mathf.SmoothStep(1f, 0f, h.age / 6f) : 0f;
                float rate = (Mathf.Lerp(16f, 5f, Mathf.Clamp01(h.age / 25f)) + 95f * beat) * Mathf.Clamp(h.flow, 0.4f, 2.2f);
                h.next += dt * rate;
                int drops = Mathf.Min(8, (int)h.next);
                if (drops == 0) continue;
                h.next -= drops;
                Vector3 p = h.bone.TransformPoint(h.at), w = h.bone.TransformDirection(h.way);
                Fx.Stream(p + w * 0.008f, (w + Vector3.down * Mathf.Lerp(0.9f, 0.25f, beat)).normalized, drops, 0.25f + beat * 1.9f, dt);
            }
            Left = Mathf.Max(0f, Left - Mathf.Min(all, 4f) * dt * (down ? 0.012f : 0.005f));

            if (!down)
            {
                // a trail to follow
                Vector3 at = guard.transform.position;
                if ((at - lastDrop).sqrMagnitude > 0.5f) { lastDrop = at; Fx.Stain(guard.BodyPosition + Random.insideUnitSphere * 0.12f, Vector3.down, 3f, Random.Range(0.07f, 0.17f)); }
            }
            else if (guard.State == GuardState.Downed && guard.body.Pull > 0.05f)
            {
                // he drags himself through his own blood
                Vector3 at = guard.BodyPosition;
                if ((at - lastDrop).sqrMagnitude > 0.030f) { lastDrop = at; Fx.Stain(at + Random.insideUnitSphere * 0.10f + Vector3.up * 0.25f, Vector3.down, 1.6f, Random.Range(0.16f, 0.34f)); }
            }
            else if (still > 0.35f && Time.time > nextPool)
            {
                nextPool = Time.time + 0.25f;
                foreach (var h in holes)
                {
                    Vector3 p = h.bone.TransformPoint(h.at);
                    GrowingPool best = null;
                    float near = pools.Count >= 5 ? 99f : 0.42f;
                    foreach (var o in pools)
                    {
                        float d = new Vector2(o.transform.position.x - p.x, o.transform.position.z - p.z).magnitude;
                        if (d < near) { near = d; best = o; }
                    }
                    if (!best) { best = GrowingPool.Begin(p); if (!best) continue; pools.Add(best); }
                    best.Feed(h.flow * 0.25f * 0.012f * Mathf.Min(1f, 4f / all));
                }
            }
            if (Left <= 0f) enabled = false;
        }
    }
}
