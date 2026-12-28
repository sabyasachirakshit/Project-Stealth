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

        void ResetSentry() { foe = null; foeKnown = foeShot = foeWalk = foeUntil = foeCall = nextBomb = 0f; lobbing = -1f; foeLeft = 0; bombs = 2; bombInHand = null; }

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

        const float LobTime = 1.15f, LobAt = 0.56f;

        void DropBomb() { lobbing = -1f; body.lob = -1f; if (bombInHand) Destroy(bombInHand); }

        static float Air(float far) => Mathf.Clamp(far / 13f, 0.75f, 1.6f);

        /// Nothing in the way of the throw: no container, no roof, no lamp post.
        bool FreeArc(Vector3 at, float far)
        {
            Vector3 from = HeadPosition + (at - HeadPosition).normalized * 0.45f + Vector3.up * 0.15f, to = foe.transform.position + Vector3.up * 0.35f;
            float air = Air(far);
            Vector3 v = (to - from) / air - 0.5f * air * Physics.gravity, last = from;
            for (int i = 1; i <= 9; i++)
            {
                float t = air * i / 10f;
                Vector3 p = from + v * t + 0.5f * t * t * Physics.gravity;
                if (Physics.SphereCast(last, 0.12f, (p - last).normalized, out var hit, (p - last).magnitude, Layers.World, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<SentryGun>() != foe) return false;
                last = p;
            }
            return true;
        }

        /// True while he is throwing.
        bool Lob(Vector3 at, float far, bool clear, float dt)
        {
            if (lobbing < 0f)
            {
                if (bombs <= 0 || !clear || far < 8.5f || far > 26f || holdPosition || type == GuardType.Signaller || Time.time < nextBomb || reloading > 0f) return false;
                foreach (var g in All) if (g != this && g.Active && Vector3.Distance(g.transform.position, at) < 6.5f) return false; // not on his own men
                if (!FreeArc(at, far)) return false;
                nextBomb = Time.time + Random.Range(2.6f, 4.2f);
                bombs--; lobbing = 0f;
                if (Squad.Instance) Squad.Instance.Say(this, "Grenade! Blow that gun up!");
                Sfx.Play("Pin", HeadPosition, 0.6f, 18f);
            }
            Stop();
            if (agent.enabled) agent.updateRotation = false;
            Face(at, 420f);
            body.aiming = false;
            body.crouch = 0f;
            float was = lobbing;
            lobbing += dt / LobTime;
            body.lob = lobbing;
            if (!bombInHand && lobbing > 0.12f && lobbing < LobAt)
            {
                bombInHand = Instantiate(Fx.Lib.grenadePrefab, body.LeftHand.position, body.LeftHand.rotation, body.LeftHand);
                Destroy(bombInHand.GetComponent<Throwable>());
                bombInHand.GetComponent<Rigidbody>().isKinematic = true;
                foreach (var c in bombInHand.GetComponentsInChildren<Collider>()) c.enabled = false;
                bombInHand.transform.position = body.LeftHand.position + (body.LeftHand.position - body.LeftElbow.position).normalized * 0.09f;
            }
            if (was < LobAt && lobbing >= LobAt)
            {
                if (bombInHand) Destroy(bombInHand);
                Vector3 from = HeadPosition + transform.forward * 0.45f + Vector3.up * 0.15f, to = foe.transform.position + Vector3.up * 0.35f + Random.insideUnitSphere * 0.4f;
                float air = Air(far);
                var go = Instantiate(Fx.Lib.grenadePrefab, from, Random.rotation);
                var b = go.GetComponent<Rigidbody>();
                b.linearDamping = 0f;
                b.linearVelocity = (to - from) / air - 0.5f * air * Physics.gravity;
                b.angularVelocity = Random.insideUnitSphere * 10f;
                var t = go.GetComponent<Throwable>(); t.fuse = air + 0.55f; t.byGuard = true;
                Sfx.Play("Throw", from, 0.7f, 22f, 0.1f);
                Lobbed++;
            }
            if (lobbing >= 1f) { lobbing = -1f; body.lob = -1f; foeShot = Time.time + 0.3f; }
            return true;
        }
    }
}
