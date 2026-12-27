using UnityEngine;

namespace ProjectStealth
{
    /// Three men with a job of their own: the sniper in the tower, the man with the radio, and whoever runs for the alarm.
    public partial class GuardAI
    {
        // ---------------------------------------------------------------- the radio man

        /// Seconds from the moment he sees you until the whole base knows.
        public const float RadioTime = 5f;
        /// Time left before his alarm goes off, 0 = he is not calling.
        public float Calling { get; private set; }
        bool called;

        void ResetSpecial()
        {
            Calling = 0f;
            called = false;
            glance = 0f;
            glanceAt = homeForward;
            aimFor = nextGlint = blockedFor = 0f;
        }

        /// True while he is busy with his radio. Kill him or grab him and it stops.
        bool CallIn(PlayerController p, float dt)
        {
            if (type != GuardType.Signaller || called) return false;
            if (Calling <= 0f)
            {
                if (!seesPlayer) return false;
                Calling = RadioTime;
                Sfx.Play("Radio", eye.position, 0.9f, 45f, 0f);
                if (Squad.Instance) Squad.Instance.Say(this, "Command! Command, come in!");
                Hud.Message("RADIO MAN! Kill him within 5 seconds or he calls the whole base");
            }
            float before = Calling;
            Calling -= dt;
            Stop();
            if (agent.enabled) agent.updateRotation = false;
            Face(p.transform.position, 300f);
            body.aiming = false;
            body.radio = 1f;
            body.pressing = Calling < 0.7f;
            body.crouch = 0f;
            if ((int)(before * 2f) != (int)(Calling * 2f)) Sfx.Play("Beep", eye.position, 0.7f, 40f, 0f);
            if (Calling > 0f) return true;
            Calling = 0f;
            called = true;
            body.radio = 0f;
            body.pressing = false;
            Sfx.Play("Switch", eye.position, 0.8f, 30f);
            if (AlarmSystem.Instance.Offline) Hud.Message("He pressed his alarm button, but the alarm is dead. He told everybody by radio");
            else Hud.Message("He pressed his alarm button. The whole base knows");
            AlarmSystem.Instance.Raise(memory.position);
            foreach (var g in All) if (g != this) g.Alert(memory.position);
            return true;
        }

        void StopCalling() { Calling = 0f; if (body) { body.radio = 0f; body.pressing = false; } }

        // ---------------------------------------------------------------- the sniper

        float glance, aimFor, nextGlint;
        Vector3 glanceAt;
        /// 0..1 while he holds his breath before the shot.
        public float Steady => type == GuardType.Sniper && State == GuardState.Combat ? Mathf.Clamp01(aimFor / AimTime) : 0f;
        static float AimTime => GameSettings.SniperAim;

        /// Never two looks in the same direction: he watches the whole circle, and longer where he has a reason to.
        void Watch()
        {
            glance -= Time.deltaTime;
            if (seesPlayer)
            {
                // something moved there: he keeps his glass on it until he is sure
                Vector3 there = PlayerController.Instance.transform.position - transform.position; there.y = 0f;
                if (there.sqrMagnitude > 1f) glanceAt = there.normalized;
                glance = Mathf.Max(glance, 1.4f);
            }
            else if (Awareness > 0.02f)
            {
                // gone, but he does not believe it: not one look away until he has calmed down
                Vector3 there = lastSeenAt - transform.position; there.y = 0f;
                if (there.sqrMagnitude > 1f) glanceAt = there.normalized;
                glance = Mathf.Max(glance, 0.8f);
            }
            if (glance <= 0f)
            {
                glance = Random.Range(1.6f, 3.4f);
                var p = PlayerController.Instance;
                float now = Mathf.Atan2(glanceAt.x, glanceAt.z) * Mathf.Rad2Deg;
                glanceAt = Quaternion.Euler(0f, now + Random.Range(50f, 150f) * (Random.value < 0.72f ? 1f : -1f), 0f) * Vector3.forward;
                if (Wary && p && Random.value < 0.5f) { Vector3 to = memory.position - transform.position; to.y = 0f; if (to.sqrMagnitude > 1f) glanceAt = to.normalized; }
            }
            Face(transform.position + glanceAt, 75f);
            body.aiming = true; // looks through his scope
            body.aimPoint = eye.position + transform.forward * 60f - Vector3.up * 9f;
        }

        /// Where he points his rifle when something is at that place. A noise right beside him, or one that has no
        /// clear direction, must never send the barrel straight up into the roof or down between his feet.
        Vector3 Scope(Vector3 what)
        {
            what += Vector3.up * 1.1f;
            Vector3 to = what - eye.position; float flat = new Vector2(to.x, to.z).magnitude;
            Vector3 ahead = transform.forward;
            if (flat < 5f || Vector3.Dot(to / Mathf.Max(0.01f, to.magnitude), ahead) < 0.2f) return eye.position + ahead * 60f - Vector3.up * 9f;
            to.y = Mathf.Clamp(to.y, -flat * 0.9f, flat * 0.35f);
            return eye.position + to;
        }

        /// One bullet, one kill, if you let him finish. Break the line of sight or keep moving.
        void SnipeAt(PlayerController p, float dist, float dt)
        {
            if (!seesPlayer) { aimFor = Mathf.Max(0f, aimFor - dt * 1.4f); body.aimPoint = Scope(memory.position); return; }
            if (reloading > 0f || Time.time < nextShot) { aimFor = 0f; return; }
            aimFor += dt * (p.Sprinting || p.Sliding ? 0.75f : 1f) / Mathf.Max(0.62f, GameSettings.GuardReaction);
            body.aimPoint = p.HeadPosition;
            if (Time.time > nextGlint)
            {
                // the sun, the moon or a lamp in his glass: your only warning
                nextGlint = Time.time + 0.12f;
                Vector3 lens = body.gun && body.gun.sight ? body.gun.sight.position : eye.position + transform.forward * 0.4f;
                Fx.Burst(lens, (p.HeadPosition - lens).normalized, new Color(1f, 0.97f, 0.85f, 0.95f), 1, 0.01f, 0.5f + dist * 0.016f, 0.16f, 0f, Fx.Lib.flash, 1f, 1f);
            }
            if (aimFor < AimTime) return;
            aimFor = 0f;
            float miss = p.Sliding ? 0.85f : p.PlanarSpeed > 4.5f ? 0.60f : p.PlanarSpeed > 1f ? 0.22f : 0.04f;
            if (p.Peek > 0f) miss = Mathf.Max(miss, 0.45f);
            miss = Mathf.Clamp01(miss * GameSettings.GuardError);
            Vector3 from = body.gun ? body.gun.muzzle.position : eye.position, to = p.HeadPosition;
            bool hit = Random.value >= miss && !Physics.Linecast(eye.position, p.HeadPosition, Layers.World, QueryTriggerInteraction.Ignore);
            if (!hit) to += Random.onUnitSphere * Random.Range(0.45f, 1.1f);
            Vector3 dir = (to - from).normalized;
            Vector3 end = to + dir * 40f;
            if (hit)
            {
                float harm = 140f * GameSettings.GuardDamage; // in the head
                void Struck() { Fx.Blood(p.HeadPosition, dir, 1.4f); p.TakeDamage(harm, transform.position); }
                // Now and then you see your own end coming. Rarely, or it would only make you angry.
                if (Fatal(p, harm, dist)) BulletCam.Follow(from, () => p.HeadPosition, Struck, true); else Struck();
                end = to;
            }
            else if (Physics.Raycast(from, dir, out RaycastHit h, 260f, Layers.World, QueryTriggerInteraction.Ignore)) { end = h.point; Fx.Impact(h, dir); if (!p.Dead) { Sfx.Play("ImpactDirt", p.HeadPosition + dir, 0.9f, 20f); p.Shake(0.4f); } }
            if (body.gun) Fx.Tracer(from, end, new Color(1f, 0.85f, 0.55f, 0.9f));
            Sfx.Play(shotSound, from, 1f, 260f);
            body.Fired();
            rounds--;
            nextShot = Time.time + 1.9f;
        }

        /// For the self-test: 0..1, how often. Never twice in a row.
        public static float FateChance = 0.16f;
        static bool fateLast;
        static bool Fatal(PlayerController p, float harm, float dist)
        {
            if (p.Health > harm || dist < 22f || BulletCam.On || p.Dead) return false;
            fateLast = !fateLast && Random.value < FateChance;
            return fateLast;
        }

        // ---------------------------------------------------------------- the runner

        float blockedFor;

        /// You stand in his way: he stops and shoots. Behind his back he only thinks of the switch.
        bool Blocked(float dt)
        {
            var p = PlayerController.Instance;
            Vector3 to = p.transform.position - transform.position;
            float dist = to.magnitude;
            to.y = 0f;
            bool front = dist < 13f && Vector3.Angle(blockedFor > 0f ? transform.forward : agent.enabled && agent.desiredVelocity.sqrMagnitude > 0.2f ? agent.desiredVelocity : transform.forward, to) < (blockedFor > 0f ? 80f : 48f);
            bool clear = front && !p.Dead && !Physics.Linecast(eye.position, p.ChestPosition, Layers.World, QueryTriggerInteraction.Ignore);
            if (clear)
            {
                if (blockedFor <= 0f)
                {
                    reaction = 0.35f;
                    burst = 0;
                    Stop();
                    if (Squad.Instance) Squad.Instance.Say(this, "Out of my way!");
                }
                blockedFor = 1.1f;
                memory.Saw(p.transform.position, p.Velocity);
            }
            else if (blockedFor > 0f)
            {
                blockedFor -= dt;
                if (blockedFor <= 0f) { if (agent.enabled) agent.updateRotation = true; Go(button.stand.position, runSpeed * 1.08f); return false; }
            }
            if (blockedFor <= 0f) return false;
            if (agent.enabled) agent.updateRotation = false;
            Stop();
            Face(p.transform.position, 480f);
            body.aiming = true;
            body.aimPoint = p.ChestPosition;
            tracking = Mathf.Min(tracking + dt, 3f);
            Reload(dt);
            if (clear && reloading <= 0f) Fire(p, dist);
            return true;
        }
    }
}
