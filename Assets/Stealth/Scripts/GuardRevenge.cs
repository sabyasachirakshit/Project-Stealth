using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// After you fall, the world goes on. Most men just look. An angry one makes sure.
    public partial class GuardAI
    {
        /// Bodies and explosions count. At this much they want you dead twice.
        public const int Furious = 6;
        static GuardAI avenger;
        public static GuardAI Avenger => avenger;
        int revenge = -1; // -1 = not him
        float revengeTime;
        bool looksOn;
        Vector3 standAt;
        float lookAgain, closest = 99f, stuckFor;

        bool Clear(Vector3 head) => !Physics.Linecast(eye.position, head + Vector3.up * 0.1f, Layers.World, QueryTriggerInteraction.Ignore);

        static NavMeshPath visit;
        /// A place beside your body where he can stand, that he can walk to, with no wall between his boot and you.
        Vector3 PlaceBeside(PlayerController p, Vector3 head, Vector3 feet)
        {
            if (visit == null) visit = new NavMeshPath();
            Vector3 face = Vector3.ProjectOnPlane(p.head.forward, Vector3.up).normalized; if (face == Vector3.zero) face = Vector3.forward;
            Vector3 low = new Vector3(head.x, feet.y + 0.3f, head.z), best = Vector3.zero; float score = float.MaxValue;
            foreach (float r in new[] { 0.95f, 0.75f, 1.25f, 1.6f })
            {
                for (int k = 0; k < 12; k++)
                {
                    Vector3 q = low + Quaternion.Euler(0f, k * 30f, 0f) * face * r;
                    if (!NavMesh.SamplePosition(q, out NavMeshHit h, 0.45f, NavMesh.AllAreas)) continue;
                    float off = Vector2.Distance(new Vector2(h.position.x, h.position.z), new Vector2(head.x, head.z));
                    if (off < 0.5f || Physics.Linecast(h.position + Vector3.up * 0.35f, low, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                    float s = Mathf.Min(k, 12 - k) * 0.12f + Mathf.Abs(r - 0.95f) + Mathf.Abs(off - 1f) * 0.8f;
                    if (s >= score) continue;
                    if (!agent.enabled || !agent.isOnNavMesh || !agent.CalculatePath(h.position, visit) || visit.status != NavMeshPathStatus.PathComplete) continue;
                    score = s; best = h.position;
                }
                if (best != Vector3.zero) break;
            }
            if (best == Vector3.zero) best = NavMesh.SamplePosition(feet, out NavMeshHit f, 3f, NavMesh.AllAreas) ? f.position : feet;
            return best;
        }

        void ResetRevenge() { standAt = Vector3.zero; closest = 99f; stuckFor = lookAgain = 0f; revenge = -1; revengeTime = 0f; looksOn = false; if (avenger == this) avenger = null; }

        /// Called once, a moment after you die. Returns true if somebody is coming for you.
        public static bool SendAvenger(Vector3 body)
        {
            avenger = null;
            float near = 75f;
            var path = new NavMeshPath();
            foreach (var g in All)
            {
                if (!g.Active || g.paused || g.holdPosition || g.Unarmed || g.asleep || g.State == GuardState.Runner || !g.body.gun || !g.SameLevel(body)) continue;
                float d = Vector3.Distance(g.transform.position, body);
                if (d > near) continue;
                if (!NavMesh.SamplePosition(body, out NavMeshHit hit, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(g.transform.position, out NavMeshHit from, 2f, NavMesh.AllAreas) || !NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                near = d;
                avenger = g;
            }
            bool angry = Anger >= Furious && avenger;
            int others = 0;
            foreach (var g in All)
            {
                if (!g.Active || g.paused || g.holdPosition || g.asleep || g.seated && g != avenger || g.State == GuardState.Runner) continue;
                if (g == avenger && angry) { g.Enter(GuardState.Search); g.revenge = 0; g.revengeTime = 0f; g.standAt = Vector3.zero; g.closest = 99f; g.stuckFor = 0f; g.body.aiming = false; continue; }
                if (others < 2 && Vector3.Distance(g.transform.position, body) < 40f) { others++; g.looksOn = true; }
            }
            if (!angry) avenger = null;
            return angry;
        }

        /// True while he is busy with your body.
        bool AtYourBody(float dt)
        {
            var p = PlayerController.Instance;
            if (!p.Dead) return false;
            Vector3 head = p.head.position, feet = p.transform.position;
            if (revenge < 0)
            {
                if (!looksOn) return false;
                // the others walk over, look, and stand around
                body.aiming = false;
                Vector3 side = Quaternion.Euler(0f, avoidSide(), 0f) * Vector3.forward * 2.4f;
                if (agent.enabled) agent.updateRotation = true;
                if (Vector3.Distance(transform.position, feet + side) > 1.2f && revengeTime < 25f) { revengeTime += dt; if (Arrived || revengeTime < dt * 2f) Go(feet + side, patrolSpeed * 1.5f); }
                else { Stop(); Face(head, 140f); }
                body.speed = Moving ? agent.velocity.magnitude : 0f;
                body.velocity = Moving ? agent.velocity : Vector3.zero;
                return true;
            }

            revengeTime += dt;
            // He stands on the side your face is turned to, so you see him come. If you lie in a corner, he takes the free side.
            if (revenge == 0 && (standAt == Vector3.zero || Time.time > lookAgain)) { lookAgain = Time.time + 1.5f; standAt = PlaceBeside(p, head, feet); }
            Vector3 spot = standAt == Vector3.zero ? feet : standAt;
            Vector3 look = Vector3.ProjectOnPlane(transform.position - head, Vector3.up).normalized;
            if (look == Vector3.zero) look = Vector3.forward;
            switch (revenge)
            {
                case 0: // walks up, gun ready
                {
                    float away = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(spot.x, spot.z));
                    if (agent.enabled) agent.updateRotation = true;
                    // no progress for a moment: near enough is near enough, and from farther away he only shoots
                    if (away < closest - 0.08f) { closest = away; stuckFor = 0f; } else stuckFor += dt;
                    float toHead = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(head.x, head.z));
                    if (stuckFor > 1.6f && toHead > 1.7f && Clear(head)) { revenge = 2; revengeTime = 0f; Stop(); if (agent.enabled) agent.updateRotation = false; break; }
                    if (stuckFor > 4f && toHead > 1.7f) { stuckFor = 0f; closest = 99f; if (agent.enabled) agent.Warp(spot); }
                    if (away > 0.35f && revengeTime < 40f && !(stuckFor > 0.7f && toHead < 1.7f)) { if (Arrived || revengeTime < 0.1f || agent.remainingDistance < 0.4f) Go(spot, away > 9f ? runSpeed * 0.9f : patrolSpeed * 1.25f); else agent.speed = away > 9f ? runSpeed * 0.9f : patrolSpeed * 1.25f; }
                    else { revenge = 1; revengeTime = 0f; Stop(); if (agent.enabled) agent.updateRotation = false; if (Squad.Instance) Squad.Instance.Say(this, "Is she dead?"); }
                    body.aiming = away < 9f;
                    body.aimPoint = head;
                    break;
                }
                case 1: // pushes you with his boot, twice
                {
                    Face(head, 200f);
                    body.aiming = false;
                    float a = Bump(revengeTime, 0.9f), b = Bump(revengeTime, 2.2f);
                    body.nudge = Mathf.Max(a, b);
                    body.nudgeAt = head + Vector3.up * 0.02f - look * 0.06f;
                    if (revengeTime - dt < 1.12f && revengeTime >= 1.12f || revengeTime - dt < 2.42f && revengeTime >= 2.42f)
                    {
                        Sfx.Play("ImpactFlesh", head, 0.35f, 10f, 0.2f);
                        Sfx.Play2D("BodyFall", 0.25f);
                        p.Nudged = 1f;
                    }
                    if (revengeTime > 3.6f)
                    {
                        body.nudge = 0f;
                        revenge = 2;
                        revengeTime = 0f;
                        if (Squad.Instance) Squad.Instance.Say(this, Random.value < 0.5f ? "This is for my friends." : "Let's make sure.");
                    }
                    break;
                }
                case 2: // and then the gun
                    Face(head, 200f);
                    body.aiming = true;
                    body.aimPoint = head;
                    if (revengeTime < 1.9f) break;
                    revenge = 3;
                    body.Fired();
                    Sfx.Play2D(shotSound, 1f, 0f);
                    MissionManager.Instance.Executed();
                    break;
                default:
                    body.aiming = false;
                    break;
            }
            body.speed = Moving ? agent.velocity.magnitude : 0f;
            body.velocity = Moving ? agent.velocity : Vector3.zero;
            return true;

            float avoidSide() => Mathf.Repeat(transform.name.Length * 51f + agent.avoidancePriority * 37f, 360f);
        }

        static float Bump(float t, float at) => Mathf.SmoothStep(0f, 1f, (t - at) / 0.22f) * (1f - Mathf.SmoothStep(0f, 1f, (t - at - 0.26f) / 0.35f));
    }
}
