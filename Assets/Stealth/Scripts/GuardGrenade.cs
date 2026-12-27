using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// "GRENADE!" He runs from it as fast as he can, and then comes back for you.
    public partial class GuardAI
    {
        float duckFrom, duckUntil, duckSeen;
        Vector3 duckAt;
        bool duckDown;

        void ResetGrenade() { duckFrom = duckUntil = duckSeen = 0f; duckDown = false; }

        /// Called when a live grenade lands.
        public static void Beware(Vector3 at, float fuse)
        {
            bool said = false;
            foreach (var g in All)
            {
                if (g.paused || !g.Active || g.Rising || g.asleep || g.seated || g.holdPosition || g.HandsUp || Time.time < g.duckUntil) continue;
                float d = Vector3.Distance(g.transform.position, at);
                if (d > 9.5f || Physics.Linecast(g.HeadPosition, at + Vector3.up * 0.25f, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                g.duckAt = at;
                g.duckFrom = Time.time + Random.Range(0.35f, 0.9f); // he has to see it first
                g.duckUntil = Time.time + fuse + Random.Range(0.6f, 1.4f);
                g.duckDown = false;
                g.duckSeen = 0f;
                if (!said && Squad.Instance) { said = true; Squad.Instance.Say(g, "GRENADE!"); Sfx.Play(Sfx.Any("GuardAlert", 3), g.HeadPosition, 0.9f, 40f); }
            }
        }

        bool Ducking()
        {
            if (Time.time >= duckUntil) { if (duckDown) { duckDown = false; if (agent.enabled) agent.updateRotation = true; Alert(duckAt); } return false; }
            if (Time.time < duckFrom || State == GuardState.Runner) return false;
            body.aiming = false;
            if (duckSeen == 0f)
            {
                duckSeen = Time.time;
                StopHabit();
                if (agent.enabled) agent.updateRotation = true;
                Vector3 away = Vector3.ProjectOnPlane(transform.position - duckAt, Vector3.up).normalized;
                if (away == Vector3.zero) away = -transform.forward;
                for (int i = 0; i < 6; i++)
                {
                    Vector3 to = transform.position + Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * i * 22f, 0f) * away * 7.5f;
                    if (NavMesh.SamplePosition(to, out var hit, 1.5f, NavMesh.AllAreas)) { Go(hit.position, runSpeed * 1.25f); break; }
                }
            }
            if (!duckDown && (Vector3.Distance(transform.position, duckAt) > 8.5f || Time.time - duckSeen > 0.3f && Arrived)) { duckDown = true; Stop(); }
            body.crouch = body.cower = 0f;
            if (duckDown) { Face(duckAt, 400f); body.aiming = true; body.aimPoint = duckAt + Vector3.up; if (agent.enabled) agent.updateRotation = false; }
            body.speed = Moving ? agent.velocity.magnitude : 0f;
            body.velocity = Moving ? agent.velocity : Vector3.zero;
            return true;
        }
    }
}
