using UnityEngine;

namespace ProjectStealth
{
    /// A sentry gun has started shooting at his friends. He works out what that means, and shoots back at it.
    public partial class GuardAI
    {
        /// How much you have made them suffer: bodies and explosions. Angry men make sure you are dead.
        public static int Anger;
        public float Life => health;

        SentryGun foe;
        float foeKnown, foeShot, foeWalk, foeUntil, foeCall, lobbing;
        int foeLeft, bombs;
        static float nextBomb;
        GameObject bombInHand;
        /// For the self-test.
        public static int Lobbed;
        public bool FightsGun => foe && Time.time > foeKnown;

        void ResetSentry() { foe = null; foeKnown = foeShot = foeWalk = foeUntil = foeCall = nextBomb = 0f; lobbing = -1f; foeLeft = 0; bombs = 2; bombInHand = null; ResetBomber(); }

        /// One of the guns is not on their side any more.
        public void Betrayed(SentryGun gun)
        {
            if (paused || !Active || rising >= 0f || State == GuardState.Runner || State == GuardState.Surrender) return;
            if (foe == gun) { foeUntil = Mathf.Max(foeUntil, Time.time + 40f); return; }
            // the one that somebody steers matters more than any other
            bool change = foe && !foe.Broken;
            if (change && !gun.byHand) return;
            if (State == GuardState.Sleep) { WakeUp(gun.transform.position, true); }
            foe = gun;
            foeKnown = Time.time + (change ? Random.Range(0.3f, 0.9f) : gun.byHand ? Random.Range(0.6f, 1.5f) : Random.Range(0.9f, 2.4f));
            foeUntil = foeKnown + 70f;
            foeLeft = 0;
            StayWary(120f);
            if (Squad.Instance && Random.value < 0.35f) Squad.Instance.Say(this, Random.value < 0.5f ? "The sentry gun is shooting at us! Somebody hacked it!" : "That gun has gone mad! Take it out!");
        }

        /// True while he is busy with the gun.
        bool FightGun(float dt)
        {
            if (!foe) return false;
            if (foe.Broken || !SentryGun.Yours || Time.time > foeUntil)
            {
                bool done = foe.Broken;
                foe = null;
                DropBomb();
                if (agent.enabled) agent.updateRotation = true;
                if (done && Squad.Instance) Squad.Instance.Say(this, "Got it! The gun is down!");
                if (State == GuardState.Combat) return false;
                if (State == GuardState.Patrol) Resume(); else BackToPatrol();
                return false;
            }
            if (Time.time < foeKnown) return false;
            // somebody runs for the alarm, the others go for the gun
            if (Time.time > foeCall && AlarmSystem.Instance)
            {
                foeCall = Time.time + 7f;
                AlarmSystem.Instance.CallForAlarm(this, foe.transform.position);
                if (State == GuardState.Runner) { DropBomb(); return false; }
            }
            if (State == GuardState.Combat) LeaveCover();
            Vector3 at = foe.tilt.position;
            float far = Vector3.Distance(at, transform.position);
            bool clear = far < 48f && foe.Clear(HeadPosition);
            if (Lob(at, far, clear, dt)) return true;
            Reload(dt);
            if (!clear)
            {
                body.aiming = false;
                if (agent.enabled) agent.updateRotation = true;
                if (Time.time > foeWalk) { foeWalk = Time.time + 2.5f; if (!holdPosition) Go(at + (transform.position - at).normalized * 14f, runSpeed * 0.75f); }
                body.crouch = 0f;
                return true;
            }
            Stop();
            if (agent.enabled) agent.updateRotation = false;
            Face(at, 420f);
            body.crouch = 0f;
            body.aiming = reloading <= 0f;
            body.aimPoint = at;
            if (reloading > 0f || Time.time < foeShot || Vector3.Angle(transform.forward, Vector3.ProjectOnPlane(at - transform.position, Vector3.up)) > 14f) return true;
            if (foeLeft <= 0) { foeLeft = Random.Range(burstMin, burstMax + 1); foeShot = Time.time + burstPause * Random.Range(0.5f, 0.9f); return true; }
            foeLeft--;
            foeShot = Time.time + shotInterval;
            Vector3 from = body.gun ? body.gun.muzzle.position : eye.position;
            bool hit = Random.value < 0.62f;
            Vector3 to = hit ? at + Random.insideUnitSphere * 0.12f : at + Random.onUnitSphere * Random.Range(0.4f, 1f);
            Fx.Tracer(from, to, new Color(1f, 0.85f, 0.5f, 0.9f));
            if (body.gun) Fx.MuzzleFlash(body.gun.muzzle, 0.3f);
            Sfx.Play(shotSound, from, 0.9f, 130f, 0.05f);
            body.Fired();
            rounds--;
            if (hit) foe.Hurt(Mathf.Clamp(shotDamage * pellets / 7f, 1f, 7f) * 0.7f, to);
            return true;
        }

        // ---------------------------------------------------------------- a grenade for the gun

        /// True while he is throwing.
        bool Lob(Vector3 at, float far, bool clear, float dt)
        {
            if (lobbing >= 0f) return Throwing(dt);
            if (bombs <= 0 || !clear || far < 8.5f || far > 26f || holdPosition || type == GuardType.Signaller || Time.time < nextBomb || reloading > 0f) return false;
            foreach (var g in All) if (g != this && g.Active && Vector3.Distance(g.transform.position, at) < 6.5f) return false; // not on his own men
            Vector3 to = foe.transform.position + Vector3.up * 0.35f;
            if (!FreeArc(to, Air(far), foe)) return false;
            nextBomb = Time.time + Random.Range(2.6f, 4.2f);
            StartThrow(to + Random.insideUnitSphere * 0.4f, Air(far), 0.55f, false);
            if (Squad.Instance) Squad.Instance.Say(this, "Grenade! Blow that gun up!");
            return true;
        }
    }
}
