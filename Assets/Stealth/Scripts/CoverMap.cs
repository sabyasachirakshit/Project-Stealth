#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    [System.Serializable]
    public struct CoverSpot
    {
        public Vector3 at;      // where the feet go
        public Vector3 toward;  // flat direction to the thing that protects you
        public bool high;       // hides a standing man; otherwise he has to crouch
        public bool left, right; // can lean out on this side (seen while facing the cover)
    }

    /// Every place in the base where a man can hide behind something. Worked out when the mission is built.
    /// Guards use it to fight, and to guess where you might be hiding.
    public class CoverMap : MonoBehaviour
    {
        public static CoverMap Instance { get; private set; }

        public CoverSpot[] spots = new CoverSpot[0];

        GuardAI[] takenBy;
        const float Low = 0.6f, Stand = 1.5f;

        struct Pick { public int index; public float cost; }
        readonly List<Pick> picks = new List<Pick>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        void Awake() { Instance = this; takenBy = new GuardAI[spots.Length]; }

        // ---------------------------------------------------------------- building

        /// Walks along every edge of the walkable area and keeps the places that have something solid beside them.
        public static CoverSpot[] Collect(Vector3 center, Vector3 size)
        {
            var found = new List<CoverSpot>();
            var near = new Dictionary<Vector2Int, List<int>>();
            for (float x = center.x - size.x / 2f; x < center.x + size.x / 2f; x += 1.1f)
                for (float z = center.z - size.z / 2f; z < center.z + size.z / 2f; z += 1.1f)
                {
                    if (!Physics.Raycast(new Vector3(x, 1.4f, z), Vector3.down, out RaycastHit floor, 3f, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                    if (!NavMesh.SamplePosition(floor.point, out NavMeshHit on, 0.5f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.FindClosestEdge(on.position, out NavMeshHit edge, NavMesh.AllAreas) || edge.distance > 1f) continue;
                    Vector3 at = edge.position;
                    var cell = new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
                    bool crowded = false;
                    for (int i = -1; i <= 1 && !crowded; i++)
                        for (int j = -1; j <= 1 && !crowded; j++)
                            if (near.TryGetValue(cell + new Vector2Int(i, j), out var others))
                                foreach (int o in others) if ((found[o].at - at).sqrMagnitude < 0.9f) { crowded = true; break; }
                    if (crowded) continue;

                    // The solid thing is on the far side of the edge. Try a fan of directions and take the closest hit.
                    Vector3 best = Vector3.zero;
                    float reach = 1.05f;
                    for (int a = 0; a < 16; a++)
                    {
                        Vector3 d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                        if (Physics.Raycast(at + Vector3.up * Low, d, out RaycastHit wall, reach, Layers.World, QueryTriggerInteraction.Ignore) && wall.normal.y < 0.5f)
                        {
                            reach = wall.distance;
                            best = -new Vector3(wall.normal.x, 0f, wall.normal.z).normalized;
                        }
                    }
                    if (best == Vector3.zero) continue;
                    var spot = new CoverSpot { at = at, toward = best };
                    spot.high = Physics.Raycast(at + Vector3.up * Stand, best, 1.3f, Layers.World, QueryTriggerInteraction.Ignore);
                    Vector3 side = Vector3.Cross(Vector3.up, best);
                    bool Open(float s) => NavMesh.SamplePosition(at + side * s, out _, 0.35f, NavMesh.AllAreas)
                        && !Physics.Raycast(at + side * s + Vector3.up * Stand, best, 4f, Layers.World, QueryTriggerInteraction.Ignore)
                        && !Physics.Linecast(at + Vector3.up * Stand, at + side * s + Vector3.up * Stand, Layers.World, QueryTriggerInteraction.Ignore);
                    spot.right = Open(0.95f);
                    spot.left = Open(-0.95f);
                    if (!near.TryGetValue(cell, out var list)) near[cell] = list = new List<int>();
                    list.Add(found.Count);
                    found.Add(spot);
                }
            return found.ToArray();
        }

        // ---------------------------------------------------------------- choosing

        public bool Free(int i, GuardAI who) => !takenBy[i] || takenBy[i] == who || !takenBy[i].Active;

        public void Take(int i, GuardAI who) { if (i >= 0) takenBy[i] = who; }

        public void Leave(int i, GuardAI who) { if (i >= 0 && i < takenBy.Length && takenBy[i] == who) takenBy[i] = null; }

        /// Does this place still protect against something over there?
        public bool Protects(int i, Vector3 threat)
        {
            CoverSpot s = spots[i];
            Vector3 to = threat - s.at;
            to.y = 0f;
            if (Vector3.Dot(to.normalized, s.toward) < 0.25f) return false;
            return Physics.Linecast(threat + Vector3.up * 1.5f, s.at + Vector3.up * (s.high ? 1.2f : 0.55f), Layers.World, QueryTriggerInteraction.Ignore);
        }

        /// Leaning out of here, is there a clear line to the threat?
        public bool CanShoot(int i, Vector3 threat)
        {
            CoverSpot s = spots[i];
            Vector3 eye = s.at + Vector3.up * 1.55f, to = threat + Vector3.up * 1.2f;
            if (!s.high) return !Physics.Linecast(eye, to, Layers.World, QueryTriggerInteraction.Ignore);
            Vector3 side = Vector3.Cross(Vector3.up, s.toward) * 0.95f;
            return s.right && !Physics.Linecast(eye + side, to, Layers.World, QueryTriggerInteraction.Ignore)
                || s.left && !Physics.Linecast(eye - side, to, Layers.World, QueryTriggerInteraction.Ignore);
        }

        /// The best place to fight from. near/far: how close to the threat it may be. ideal: the distance he likes.
        public int Find(GuardAI who, Vector3 from, Vector3 threat, float reach, float near, float far, float ideal)
        {
            picks.Clear();
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 at = spots[i].at;
                float walk = (at - from).sqrMagnitude;
                if (walk > reach * reach || Mathf.Abs(at.y - from.y) > 2.5f) continue;
                Vector3 to = threat - at;
                to.y = 0f;
                float d = to.magnitude;
                if (d < near || d > far) continue;
                float square = Vector3.Dot(to / d, spots[i].toward);
                if (square < 0.5f || !Free(i, who)) continue;
                bool canFight = !spots[i].high || spots[i].left || spots[i].right;
                float cost = Mathf.Sqrt(walk) + Mathf.Abs(d - ideal) * 0.55f - square * 3f + (canFight ? 0f : 7f) + Random.value * 2.5f;
                // Not on top of a friend.
                foreach (var g in GuardAI.All) if (g != who && g.Active && (g.transform.position - at).sqrMagnitude < 6f) { cost += 8f; break; }
                if (picks.Count == 7 && cost >= picks[6].cost) continue;
                int k = picks.Count;
                while (k > 0 && picks[k - 1].cost > cost) k--;
                picks.Insert(k, new Pick { index = i, cost = cost });
                if (picks.Count > 7) picks.RemoveAt(7);
            }
            int second = -1;
            foreach (var p in picks)
            {
                if (!Protects(p.index, threat)) continue;
                if (CanShoot(p.index, threat)) return p.index;
                if (second < 0) second = p.index;
            }
            return second;
        }

        /// A hiding place worth checking: near the centre, not looked at yet, and close to the man who asks.
        public int HidingPlace(Vector3 from, Vector3 centre, float radius, List<Vector3> done)
        {
            int best = -1;
            float cost = float.MaxValue;
            for (int i = 0; i < spots.Length; i++)
            {
                Vector3 at = spots[i].at;
                float c = (at - centre).magnitude;
                if (c > radius || Mathf.Abs(at.y - from.y) > 2.5f) continue;
                float k = (at - from).magnitude + c * 0.7f + Random.value * 4f;
                if (k >= cost) continue;
                bool seen = false;
                foreach (var d in done) if ((d - at).sqrMagnitude < 20f) { seen = true; break; }
                if (seen) continue;
                cost = k;
                best = i;
            }
            return best;
        }
    }
}
