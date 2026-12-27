#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Things that lie around stay where they fell: shells, magazines, syringes, splinters, stones.
    /// Once a piece has come to rest it costs no physics any more, and far away it is simply not drawn.
    public class Litter : MonoBehaviour
    {
        class Piece { public GameObject go; public Rigidbody body; public Renderer[] skin; public float since, see; public bool rests, hidden; public string sound; }

        static Litter one;
        readonly List<Piece> pieces = new List<Piece>();
        readonly Queue<Piece> small = new Queue<Piece>();
        const int Most = 3000;
        int at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { one = null; }

        /// What is lying around. For the self-test.
        public static int Count => one ? one.pieces.Count : 0;

        public static void Keep(GameObject go, float see = 45f)
        {
            if (!go) return;
            if (!one) one = new GameObject("Litter").AddComponent<Litter>();
            var p = new Piece { go = go, body = go.GetComponentInChildren<Rigidbody>(), skin = go.GetComponentsInChildren<Renderer>(), since = Time.time, see = see };
            one.pieces.Add(p);
            one.small.Enqueue(p);
            if (one.pieces.Count > Most)
            {
                // Only after thousands of pieces does the very oldest one go.
                var old = one.small.Dequeue();
                one.pieces.Remove(old);
                if (old.go) Destroy(old.go);
            }
        }

        void Update()
        {
            var p = PlayerController.Instance;
            if (!p || pieces.Count == 0) return;
            Vector3 eye = p.cam ? p.cam.transform.position : p.transform.position;
            for (int n = Mathf.Min(90, pieces.Count); n > 0; n--)
            {
                at = (at + 1) % pieces.Count;
                var q = pieces[at];
                if (!q.go) { pieces.RemoveAt(at); if (pieces.Count == 0) return; continue; }
                if (!q.rests && Time.time - q.since > 3f && (!q.body || q.body.IsSleeping() || q.body.linearVelocity.sqrMagnitude < 0.004f || Time.time - q.since > 14f))
                {
                    q.rests = true;
                    foreach (var c in q.go.GetComponentsInChildren<Collider>()) Destroy(c);
                    if (q.body) { if (q.go.TryGetComponent<Throwable>(out var t)) Destroy(t); Destroy(q.body); }
                }
                float d = (q.go.transform.position - eye).sqrMagnitude;
                bool hide = d > q.see * q.see;
                if (hide == q.hidden) continue;
                q.hidden = hide;
                foreach (var r in q.skin) if (r) r.forceRenderingOff = hide;
            }
        }
    }
}
