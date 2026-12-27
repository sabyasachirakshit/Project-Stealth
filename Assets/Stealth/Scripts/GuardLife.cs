using UnityEngine;

namespace ProjectStealth
{
    /// What guards do when nothing happens: a cigarette, a chat, a trip to the toilet, a stretch.
    /// One loud noise and it is over.
    public partial class GuardAI
    {
        public enum Pastime { None, Smoke, Chat, Toilet, Stretch, Pee }

        public Pastime Habit { get; private set; }
        /// 0 = on the way, 1 = doing it.
        public int HabitStage { get; private set; }

        float habitTime, nextHabit, habitLength, turnAt;
        int script, line;
        bool leads;
        GuardAI mate;
        Latrine toilet;
        Vector3 habitSpot, stepFrom;

        static readonly string[][] Chats =
        {
            new[] { "Did you see the launch schedule?", "I only see the kitchen schedule. Soup again.", "At least it is warm.", "You call that warm?" },
            new[] { "My feet are soaked.", "Two years I have been asking for new boots.", "And?", "They sent me a form." },
            new[] { "I thought I heard something by the fence.", "It's always a fox.", "And if it isn't?", "Then it's a big fox." },
            new[] { "Who is on the tower tonight?", "Ivan. So nobody.", "Ha! He sleeps standing up.", "It's a gift." },
            new[] { "Three more weeks and I'm home.", "You said that three weeks ago.", "This time I mean it.", "Bring me back some decent coffee." },
            new[] { "Those sentry guns make me nervous.", "They know who we are.", "Who told you that?", "The man who used to stand next to them." },
            new[] { "Cards after the shift?", "You still owe me from last time.", "Double or nothing.", "You are going to end up without trousers." },
            new[] { "The rain never stops here.", "It stops when the sun comes up.", "How do you know?", "I've been awake since yesterday." }
        };

        static readonly float[] Spots = { 0.5f, 0.35f, 0.65f, 0.2f, 0.8f, 0f };

        bool Free => State == GuardState.Patrol && Habit == Pastime.None && !paused && !Wary && !holdPosition && !seated && !asleep && waypoints != null && waypoints.Length > 0;

        void ResetHabits()
        {
            Habit = Pastime.None;
            HabitStage = 0;
            nextHabit = Time.time + Random.Range(5f, 45f);
            mate = null; toilet = null; leads = false;
        }

        /// Starts something right now. Also used by the self-test.
        public bool Begin(Pastime what)
        {
            if (!Free) return false;
            switch (what)
            {
                case Pastime.Chat:
                    GuardAI best = null;
                    float near = 32f;
                    foreach (var g in All)
                    {
                        if (g == this || !g.Free || Mathf.Abs(g.transform.position.y - transform.position.y) > 1f) continue;
                        float d = Vector3.Distance(g.transform.position, transform.position);
                        if (d < near) { near = d; best = g; }
                    }
                    if (!best) return false;
                    Vector3 mid = Vector3.Lerp(transform.position, best.transform.position, 0.5f), way = Vector3.ProjectOnPlane(best.transform.position - transform.position, Vector3.up).normalized;
                    // halfway if there is room for two, otherwise nearer to one of them
                    UnityEngine.AI.NavMeshHit hit = default, other = default;
                    bool room = false;
                    foreach (float t in Spots)
                    {
                        mid = Vector3.Lerp(transform.position, best.transform.position, t);
                        if (!UnityEngine.AI.NavMesh.SamplePosition(mid, out hit, 4f, UnityEngine.AI.NavMesh.AllAreas) || Mathf.Abs(hit.position.y - transform.position.y) > 1f) continue;
                        for (int a = 0; a < 6 && !room; a++)
                            room = UnityEngine.AI.NavMesh.SamplePosition(hit.position + Quaternion.Euler(0f, a * 60f, 0f) * way * 1.25f, out other, 0.25f, UnityEngine.AI.NavMesh.AllAreas)
                                && !UnityEngine.AI.NavMesh.Raycast(hit.position, other.position, out _, UnityEngine.AI.NavMesh.AllAreas);
                        if (room) break;
                    }
                    if (!room) return false;
                    script = Random.Range(0, Chats.Length);
                    line = 0;
                    leads = true;
                    mate = best;
                    best.mate = this;
                    best.leads = false;
                    best.Walk(Pastime.Chat, other.position);
                    Walk(Pastime.Chat, hit.position);
                    habitLength = best.habitLength = 60f;
                    return true;
                case Pastime.Toilet:
                    Latrine loo = null;
                    float far = 75f;
                    foreach (var l in Latrine.All)
                    {
                        float d = Vector3.Distance(l.transform.position, transform.position);
                        if (!l.user && !l.Open && d < far) { far = d; loo = l; }
                    }
                    if (!loo) return false;
                    toilet = loo;
                    loo.user = this;
                    Walk(Pastime.Toilet, loo.front.position);
                    habitLength = Random.Range(12f, 20f);
                    return true;
                case Pastime.Smoke: habitLength = Random.Range(24f, 36f); break;
                case Pastime.Stretch: habitLength = 8.5f; break;
                case Pastime.Pee:
                    if (!FindFence(out Vector3 stand, out fence)) return false;
                    Walk(Pastime.Pee, stand);
                    habitLength = Random.Range(12f, 17f);
                    return true;
            }
            habitSpot = transform.position;
            Habit = what;
            Arrive();
            return true;
        }

        void Walk(Pastime what, Vector3 to)
        {
            Habit = what;
            HabitStage = 0;
            habitTime = 0f;
            habitSpot = to;
            Go(to, patrolSpeed * 1.1f);
        }

        void Arrive()
        {
            HabitStage = 1;
            habitTime = 0f;
            turnAt = 0f;
            Stop();
            if (Habit == Pastime.Smoke || Habit == Pastime.Pee) body.sling = true;
            if (Habit == Pastime.Chat || Habit == Pastime.Stretch) body.sling = true;
            if (Habit == Pastime.Stretch) body.act = GuardBody.Stretch;
        }

        /// Back to work. Called for every change of state, too.
        public void StopHabit()
        {
            if (Habit == Pastime.None) return;
            var was = Habit;
            Habit = Pastime.None;
            nextHabit = Time.time + Random.Range(30f, 75f);
            body.sling = body.smoking = body.peeing = body.stream = false;
            body.act = -1;
            if (was == Pastime.Toilet && toilet)
            {
                if (HabitStage > 0 && Active)
                {
                    // out of there, trousers or not
                    toilet.Set(true);
                    body.sitting = false;
                    transform.position = toilet.front.position;
                    StartWalking();
                }
                toilet.user = null;
                toilet = null;
            }
            var m = mate;
            mate = null;
            if (m && m.mate == this) { m.mate = null; m.StopHabit(); if (m.State == GuardState.Patrol && m.Moving) m.Go(m.waypoints[m.waypoint], m.patrolSpeed); }
        }

        /// Returns true while he is busy with something.
        bool Habits()
        {
            if (Habit == Pastime.None)
            {
                if (Time.time < nextHabit || !Arrived || !Free || MissionManager.Testing && !HabitsInTests) return false;
                nextHabit = Time.time + Random.Range(12f, 30f);
                float dice = Random.value;
                return Begin(dice < 0.28f ? Pastime.Smoke : dice < 0.62f ? Pastime.Chat : dice < 0.76f ? Pastime.Toilet : dice < 0.88f ? Pastime.Pee : Pastime.Stretch);
            }
            if (Wary) { StopHabit(); Resume(); return false; }
            habitTime += Time.deltaTime;
            if (HabitStage == 0)
            {
                bool there = new Vector2(transform.position.x - habitSpot.x, transform.position.z - habitSpot.z).magnitude < 0.55f;
                if (there) Arrive();
                else if (habitTime > 50f) { StopHabit(); Resume(); return false; }
                else if (Arrived && habitTime > 1f) Go(habitSpot, patrolSpeed * 1.1f);
                return true;
            }
            switch (Habit)
            {
                case Pastime.Smoke:
                    if (!body.smoking && habitTime > 0.6f && body.HandsFree) { body.smoking = true; turnAt = habitTime + 1.85f; }
                    if (turnAt > 0f && habitTime > turnAt) { turnAt = -1f; Sfx.Play("Lighter", eye.position, 0.5f, 12f); }
                    if (habitTime > habitLength - 2.6f) body.smoking = false; // flicks it away, then takes his gun again
                    if (habitTime > 5f) LookSlowly();
                    break;
                case Pastime.Chat: Chat(); break;
                case Pastime.Pee: AtTheFence(); break;
                case Pastime.Toilet: if (Toilet()) return true; break;
            }
            if (habitTime < habitLength) return true;
            StopHabit();
            Resume();
            return false;
        }

        Vector3 fence;

        /// A fence, a wall or a tree close by, away from the lamps and the others.
        bool FindFence(out Vector3 stand, out Vector3 at)
        {
            stand = at = default;
            float best = 26f;
            for (int i = 0; i < 24; i++)
            {
                Vector3 from = transform.position + Vector3.up * 0.9f, way = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                if (!Physics.Raycast(from, way, out RaycastHit hit, best, Layers.Solid, QueryTriggerInteraction.Ignore)) continue;
                bool good = hit.collider.gameObject.layer == Layers.SeeThrough || hit.collider is CapsuleCollider;
                if (!good || Mathf.Abs(hit.normal.y) > 0.3f) continue;
                Vector3 spot = hit.point + Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized * 0.62f; spot.y = transform.position.y;
                if (!UnityEngine.AI.NavMesh.SamplePosition(spot, out var nav, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                best = hit.distance; stand = nav.position; at = hit.point;
            }
            return best < 26f;
        }

        /// Gun on the back, trousers open, a long sigh. You only see his back, and a few drops.
        void AtTheFence()
        {
            float left = habitLength - habitTime;
            Face(fence, 200f);
            body.peeing = body.HandsFree && left > 2.6f;
            bool on = body.peeing && habitTime > 4.2f && left > 4.4f;
            if (on && !body.stream) { turnAt = habitTime; if (Near(9f)) Hud.Message("Guard: \"Aaah. Much better.\""); }
            if (on && Time.time > dripAt) { dripAt = Time.time + 0.42f; Sfx.Play("Drip", transform.position + transform.forward * 0.5f, 0.45f, 11f, 0.12f); }
            body.stream = on;
        }
        float dripAt;
        bool Near(float metres) { var p = PlayerController.Instance; return p && Vector3.Distance(p.transform.position, transform.position) < metres; }

        /// Set by the self-test when it wants to watch them.
        public static bool HabitsInTests;

        void Resume() { waitLeft = 0f; if (Moving && State == GuardState.Patrol) Go(waypoints[waypoint], patrolSpeed); }

        /// Men at a table yawn now and then.
        void SeatedHabits()
        {
            if (Time.time < nextHabit) { if (body.act >= 0 && Time.time > nextHabit - habitLength) body.act = -1; return; }
            body.act = GuardBody.Yawn;
            habitLength = Random.Range(18f, 45f);
            nextHabit = Time.time + 6f + habitLength;
        }

        void LookSlowly() { transform.Rotate(0f, Mathf.Sin(Time.time * 0.55f) * 14f * Time.deltaTime, 0f); }

        void Chat()
        {
            if (!mate || mate.Habit != Pastime.Chat) { habitTime = habitLength; return; }
            Face(mate.transform.position, 160f);
            if (mate.HabitStage < 1) { body.act = GuardBody.Wait; turnAt = habitTime + 0.8f; if (habitTime > 40f) habitTime = habitLength; return; }
            if (!leads || habitTime < turnAt) return;
            // the leader keeps both on the same page
            if (line >= Chats[script].Length) { habitTime = habitLength; return; }
            var who = line % 2 == 0 ? this : mate;
            var hears = who == this ? mate : this;
            who.body.act = line % 3 == 2 ? GuardBody.Talk2 : GuardBody.Talk;
            hears.body.act = line == Chats[script].Length - 1 ? GuardBody.Laugh : GuardBody.Listen;
            var p = PlayerController.Instance;
            float d = p ? Vector3.Distance(p.transform.position, who.transform.position) : 99f;
            if (d < 22f) Hud.Message("Guard: \"" + Chats[script][line] + "\"");
            Sfx.Play("Radio", who.eye.position, 0.10f, 14f, 0.2f);
            line++;
            turnAt = habitTime + Random.Range(4.2f, 5.6f);
        }

        /// In, sit, think about life, out. The walking area ends at the door, so he is moved by hand.
        bool Toilet()
        {
            Transform seat = toilet.seat, front = toilet.front;
            const float In = 1.6f;
            float end = In + habitLength;
            if (habitTime < 0.5f) { Face(seat.position, 260f); toilet.Set(true); stepFrom = transform.position; return true; }
            if (agent.enabled) agent.enabled = false;
            if (habitTime < In)
            {
                float k = Mathf.SmoothStep(0f, 1f, (habitTime - 0.5f) / 1.0f);
                transform.position = Vector3.Lerp(stepFrom, seat.position, k);
                transform.rotation = Quaternion.Slerp(Quaternion.LookRotation(seat.position - front.position), seat.rotation, Mathf.SmoothStep(0f, 1f, (k - 0.45f) / 0.55f));
                body.sling = true;
                return true;
            }
            if (habitTime < end)
            {
                transform.SetPositionAndRotation(seat.position, seat.rotation);
                body.sitting = true;
                if (turnAt < 1f) { turnAt = 1f; toilet.Set(false); }
                if (turnAt < 2f && habitTime > In + habitLength * 0.45f)
                {
                    turnAt = 2f;
                    var p = PlayerController.Instance;
                    if (p && Vector3.Distance(p.transform.position, transform.position) < 9f) Hud.Message("Guard, behind the door: \"Finally. Peace and quiet.\"");
                }
                return true;
            }
            if (habitTime < end + 1.6f)
            {
                if (turnAt < 3f) { turnAt = 3f; Sfx.Play("Flush", seat.position, 0.6f, 16f); toilet.Set(true); body.sitting = false; }
                float k = Mathf.SmoothStep(0f, 1f, (habitTime - end - 0.6f) / 1.0f);
                transform.position = Vector3.Lerp(seat.position, front.position, k);
                transform.rotation = seat.rotation;
                return true;
            }
            toilet.Set(false);
            toilet.user = null;
            toilet = null;
            StartWalking();
            habitLength = 0f;
            return false;
        }
    }
}
