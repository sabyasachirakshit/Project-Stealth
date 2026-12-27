#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    public enum Duty { Hold, Assault, Suppress, Flank }

    /// What guards do together: who keeps you pinned, who goes round, who searches where, and who is missing.
    /// It only passes on what one of them has seen or heard.
    public class Squad : MonoBehaviour
    {
        public static Squad Instance { get; private set; }

        [Tooltip("Seconds until the others notice that a guard no longer answers his radio.")]
        public float radioCheck = 75f;

        readonly List<GuardAI> fighters = new List<GuardAI>();
        readonly Dictionary<GuardAI, float> shooting = new Dictionary<GuardAI, float>();
        readonly List<Vector3> searched = new List<Vector3>();
        readonly List<GuardAI> gone = new List<GuardAI>();
        float nextDuties, nextCheck, nextFlank, nextLine, forget;
        public GuardAI Flanker { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        void Awake() { Instance = this; shooting.Clear(); searched.Clear(); nextDuties = nextFlank = nextLine = 0f; nextCheck = Time.time + 10f; forget = 0f; Flanker = null; }

        void Update()
        {
            if (!MissionManager.Running) return;
            GuardAI.KeepApart();
            if (Time.time > nextDuties) { nextDuties = Time.time + 0.5f; Duties(); }
            if (Time.time > nextCheck) { nextCheck = Time.time + 4f; RadioCheck(); }
            if (searched.Count > 0 && Time.time > forget) { searched.RemoveAt(0); forget = Time.time + 5f; }
        }

        // ---------------------------------------------------------------- fighting

        void Duties()
        {
            fighters.Clear();
            foreach (var g in GuardAI.All) if (g.State == GuardState.Combat && !g.holdPosition && !g.paused) fighters.Add(g);
            if (Flanker && Flanker.State != GuardState.Combat) Flanker = null;
            if (fighters.Count == 0) return;

            // Whoever sees you shouts it to the men around him.
            foreach (var g in fighters)
            {
                if (!g.Sees) continue;
                foreach (var o in fighters) if (o != g && !o.Sees && Vector3.Distance(o.transform.position, g.transform.position) < 32f) o.Told(g.memory.position);
            }
            GuardAI pin = null, round = null;
            float bestPin = -99f, bestRound = -99f;
            foreach (var g in fighters)
            {
                g.duty = g.mind.temper == Temper.Bold ? Duty.Assault : Duty.Hold;
                float a = (g.type == GuardType.Heavy ? 4f : 0f) + (g.Sees ? 2f : 0f) + g.mind.skill;
                if (a > bestPin) { bestPin = a; pin = g; }
            }
            if (fighters.Count > 1)
            {
                pin.duty = Duty.Suppress;
                foreach (var g in fighters)
                {
                    if (g == pin || g.type == GuardType.Heavy || g.type == GuardType.Sniper || g.mind.temper == Temper.Rookie || g.FallenBack) continue;
                    float b = (g.mind.temper == Temper.Bold ? 2f : 0f) + g.mind.skill * 2f - Vector3.Distance(g.transform.position, g.memory.position) * 0.04f;
                    if (b > bestRound) { bestRound = b; round = g; }
                }
                if (!Flanker && round && Time.time > nextFlank && Route(round, out Vector3 way))
                {
                    Flanker = round;
                    nextFlank = Time.time + 16f;
                    round.GoRound(way);
                    Say(round, "Keep her busy, I'm going around!");
                }
                if (Flanker) Flanker.duty = Duty.Flank;
            }
        }

        public void FlankDone(GuardAI g) { if (Flanker == g) Flanker = null; }

        /// A point to the side of where you were last seen, on the flanker's own side.
        bool Route(GuardAI g, out Vector3 way)
        {
            Vector3 threat = g.memory.position, middle = Vector3.zero;
            foreach (var f in fighters) middle += f.transform.position;
            Vector3 front = middle / fighters.Count - threat;
            front.y = 0f;
            if (front.sqrMagnitude < 9f) { way = default; return false; }
            front.Normalize();
            float hand = Vector3.Dot(Vector3.Cross(front, g.transform.position - threat), Vector3.up) > 0f ? 1f : -1f;
            var path = new NavMeshPath();
            foreach (float s in new[] { hand, -hand })
                foreach (float angle in new[] { 95f, 75f, 120f })
                {
                    Vector3 p = threat + Quaternion.Euler(0f, angle * s, 0f) * front * Random.Range(11f, 15f);
                    if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.CalculatePath(g.transform.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float length = 0f, closest = 99f;
                    for (int i = 1; i < path.corners.Length; i++) { length += Vector3.Distance(path.corners[i - 1], path.corners[i]); closest = Mathf.Min(closest, Vector3.Distance(path.corners[i], threat)); }
                    if (length > 55f || closest < 6f) continue; // too far, or straight past you
                    way = hit.position;
                    return true;
                }
            way = default;
            return false;
        }

        /// Only a few men shoot at the same moment, so a fight stays readable.
        public bool MayShoot(GuardAI g)
        {
            if (g.type == GuardType.Sniper) return true;
            gone.Clear();
            foreach (var s in shooting) if (!s.Key || s.Value < Time.time) gone.Add(s.Key);
            foreach (var s in gone) shooting.Remove(s);
            if (!shooting.ContainsKey(g) && shooting.Count >= GameSettings.GuardShooters) return false;
            shooting[g] = Time.time + 1.6f;
            return true;
        }

        // ---------------------------------------------------------------- searching

        static bool Indoors(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.4f, Vector3.up, 7f, Layers.World, QueryTriggerInteraction.Ignore);

        /// Sends each man to a different hiding place around the last known position.
        public Vector3 SearchNext(GuardAI g)
        {
            Vector3 centre = g.memory.Likely;
            float radius = g.memory.Spread;
            // Last seen indoors: that building first, corner by corner, before anyone looks outside.
            if (g.memory.Age < 60f && Indoors(centre))
            {
                float best = float.MaxValue;
                Vector3 pick = default;
                for (int n = 0; n < 16; n++)
                {
                    Vector2 r = Random.insideUnitCircle * 10f;
                    if (!NavMesh.SamplePosition(g.memory.position + new Vector3(r.x, 0f, r.y), out NavMeshHit hit, 1f, NavMesh.AllAreas) || !Indoors(hit.position)) continue;
                    bool done = false;
                    foreach (var s in searched) if ((s - hit.position).sqrMagnitude < 6.5f) { done = true; break; }
                    float cost = Vector3.Distance(hit.position, g.memory.position) + Vector3.Distance(hit.position, g.transform.position) * 0.4f;
                    if (done || cost >= best) continue;
                    best = cost; pick = hit.position;
                }
                if (best < float.MaxValue) { searched.Add(pick); forget = Time.time + 16f; return pick; }
            }
            int i = CoverMap.Instance ? CoverMap.Instance.HidingPlace(g.transform.position, centre, radius, searched) : -1;
            Vector3 p;
            if (i >= 0) p = CoverMap.Instance.spots[i].at;
            else { Vector2 r = Random.insideUnitCircle * radius; p = centre + new Vector3(r.x, 0f, r.y); }
            searched.Add(p);
            if (searched.Count > 24) searched.RemoveAt(0);
            forget = Time.time + 20f;
            return p;
        }

        // ---------------------------------------------------------------- radio

        /// Somebody stopped answering: the nearest free guard walks over to that man's post, not to his body.
        void RadioCheck()
        {
            foreach (var g in GuardAI.All)
            {
                if (!g.IsOut || g.discovered || g.missed || Time.time - g.outAt < radioCheck * (GameSettings.Tough ? 0.5f : 1f)) continue;
                GuardAI go = null;
                float near = 70f;
                Vector3 post = g.waypoints != null && g.waypoints.Length > 0 ? g.waypoints[Random.Range(0, g.waypoints.Length)] : g.transform.position;
                foreach (var o in GuardAI.All)
                {
                    if (o.State != GuardState.Patrol || o.holdPosition || o.seated || o.paused) continue;
                    float d = Vector3.Distance(o.transform.position, post);
                    if (d < near) { near = d; go = o; }
                }
                if (!go) continue;
                g.missed = true;
                go.CheckOn(post);
                foreach (var o in GuardAI.All) if (Vector3.Distance(o.transform.position, post) < 45f) o.StayWary(90f);
                Sfx.Play("Radio", go.eye.position, 0.4f, 24f);
                Hud.Message("Radio: \"" + Name(g) + ", report. ... No answer. Somebody check on him.\"");
                return;
            }
        }

        /// The lights went out: two men look at the switch, everyone looks harder.
        public void PowerCut(Vector3 at)
        {
            var near = new List<GuardAI>();
            foreach (var g in GuardAI.All)
            {
                g.StayWary(120f);
                if (g.State == GuardState.Patrol && !g.holdPosition && !g.seated && !g.paused) near.Add(g);
            }
            near.Sort((a, b) => Vector3.Distance(a.transform.position, at).CompareTo(Vector3.Distance(b.transform.position, at)));
            for (int i = 0; i < near.Count && i < 2; i++) near[i].CheckOn(at);
            if (near.Count > 0) Say(near[0], "Power's out. I'll check the switch.", "Radio");
        }

        static string Name(GuardAI g)
        {
            int cut = g.name.IndexOf(" - ");
            return cut < 0 ? "Patrol" : char.ToUpper(g.name[cut + 3]) + g.name.Substring(cut + 4);
        }

        /// A shout. You hear it if you are close, and can read it.
        public void Say(GuardAI who, string line, string sound = null)
        {
            Sfx.Play(sound ?? Sfx.Any("GuardAlert", 3), who.eye.position, sound == null ? 0.8f : 0.4f, sound == null ? 42f : 22f);
            var p = PlayerController.Instance;
            if (!p || Time.time < nextLine || Vector3.Distance(p.transform.position, who.transform.position) > 38f) return;
            nextLine = Time.time + 2.2f;
            Hud.Message("Guard: \"" + line + "\"");
        }
    }
}
