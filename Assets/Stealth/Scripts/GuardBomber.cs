#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;

namespace ProjectStealth
{
    /// Grenades. At a gun that has turned on them, and at you: above all when you sit still behind something.
    public partial class GuardAI
    {
        const float LobTime = 1.15f, LobAt = 0.56f;
        static float nextForHer;
        /// How many were thrown at you. For the self-test.
        public static int Bombs;
        public bool Throws => lobbing >= 0f;
        public bool Holds => bombInHand;
        public static void NoWait() { nextForHer = 0f; }

        Vector3 lobTo;
        float lobAir, lobFuse, thinkBomb;
        bool lobHer;

        void ResetBomber() { nextForHer = 0f; Bombs = 0; thinkBomb = 0f; lobHer = false; }

        void DropBomb() { lobbing = -1f; body.lob = -1f; if (bombInHand) Destroy(bombInHand); bombInHand = null; }

        /// He is hit with the live grenade in his hand. It falls at his feet.
        void Fumble()
        {
            if (lobbing < 0f) return;
            bool live = bombInHand && lobbing < LobAt;
            Vector3 at = live ? bombInHand.transform.position : Vector3.zero;
            DropBomb();
            if (live) Live(at, Vector3.up * 0.8f + Random.insideUnitSphere * 0.6f, 2.2f, true);
        }

        static float Air(float far) => Mathf.Clamp(far / 13f, 0.75f, 1.6f);
        Vector3 Hand(Vector3 to) => HeadPosition + (to - HeadPosition).normalized * 0.45f + Vector3.up * 0.15f;

        /// Nothing in the way of the throw: no container, no roof, no lamp post.
        bool FreeArc(Vector3 to, float air, SentryGun gun = null)
        {
            Vector3 from = Hand(to), v = (to - from) / air - 0.5f * air * Physics.gravity, last = from;
            for (int i = 1; i <= 11; i++)
            {
                float t = air * i / 12f;
                Vector3 p = from + v * t + 0.5f * t * t * Physics.gravity;
                if (Physics.SphereCast(last, 0.12f, (p - last).normalized, out var hit, (p - last).magnitude, Layers.World, QueryTriggerInteraction.Ignore) && !(gun && hit.collider.GetComponentInParent<SentryGun>() == gun)) return false;
                last = p;
            }
            return true;
        }

        /// They would never blow up what they are guarding, nor their own men.
        public static bool MayBomb(Vector3 at)
        {
            foreach (var g in All) if (g.Active && Vector3.Distance(g.transform.position, at) < 7.5f) return false;
            foreach (var c in FindObjectsByType<CctvComputer>()) if (c.desk && !c.Finished && Vector3.Distance(c.transform.position, at) < 10f) return false;
            foreach (var t in FindObjectsByType<BunkerTask>()) if (t.Available && Vector3.Distance(t.transform.position, at) < 10f) return false;
            return !ExtractionHeli.Instance || Vector3.Distance(ExtractionHeli.Instance.transform.position, at) > 16f;
        }

        /// True while he is throwing one at you.
        bool BombHer(PlayerController p, float dt)
        {
            if (lobbing >= 0f) return Throwing(dt);
            if (Blind || bombs <= 0 || holdPosition || type == GuardType.Signaller || type == GuardType.Sniper || reloading > 0f || Time.time < nextForHer || Time.time < thinkBomb) return false;
            thinkBomb = Time.time + Random.Range(0.35f, 0.6f);
            if (stateTime < 1.8f || sinceSeen > 9f || memory.Age > 9f) return false;
            // he only knows what he sees, or where you were last
            Vector3 at = seesPlayer ? p.transform.position + p.Velocity * 0.4f : memory.position;
            float far = Vector3.Distance(at, transform.position);
            if (far < 9.5f || far > 27f) return false;
            bool sits = sinceSeen > 0.7f || p.Crouched || p.Prone || p.PlanarSpeed < 0.8f;
            if (Random.value > (sits ? 0.55f : 0.12f) || !MayBomb(at)) return false;
            at += Blur(GameSettings.BombError) + Vector3.up * 0.2f;
            // flat, or higher and higher, until it gets over what you hide behind
            float air = 0f;
            foreach (float high in new[] { 1f, 1.35f, 1.75f }) { float a = Air(far) * high; if (a < 2.4f && FreeArc(at, a)) { air = a; break; } }
            if (air == 0f) return false;
            nextForHer = Time.time + GameSettings.BombPause * Random.Range(0.8f, 1.3f);
            if (step != Step.Hidden && step != Step.Peek) { LeaveCover(); To(Step.Open); }
            StartThrow(at, air, GameSettings.BombFuse, true);
            if (Squad.Instance) Squad.Instance.Say(this, Random.value < 0.5f ? "Grenade! Flush her out!" : "Grenade out! Get back!");
            return true;
        }

        void StartThrow(Vector3 to, float air, float fuse, bool atHer)
        {
            lobTo = to; lobAir = air; lobFuse = fuse; lobHer = atHer;
            bombs--; lobbing = 0f;
            Sfx.Play("Pin", HeadPosition, atHer ? 0.9f : 0.6f, atHer ? 30f : 18f);
        }

        void Live(Vector3 from, Vector3 speed, float fuse, bool atHer)
        {
            var go = Instantiate(Fx.Lib.grenadePrefab, from, Random.rotation);
            var b = go.GetComponent<Rigidbody>();
            b.linearDamping = 0f;
            b.linearVelocity = speed;
            b.angularVelocity = Random.insideUnitSphere * 10f;
            var t = go.GetComponent<Throwable>(); t.fuse = fuse; t.byGuard = true;
            if (!atHer) return;
            t.atPlayer = true; t.damage = GameSettings.BombPower;
            Throwable.AtYou.Add(t);
        }

        bool Throwing(float dt)
        {
            Stop();
            if (agent.enabled) agent.updateRotation = false;
            Face(lobTo, 420f);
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
                bombInHand = null;
                Vector3 from = Hand(lobTo);
                Live(from, (lobTo - from) / lobAir - 0.5f * lobAir * Physics.gravity, lobAir + lobFuse, lobHer);
                Sfx.Play("Throw", from, 0.7f, 22f, 0.1f);
                if (lobHer) Bombs++; else Lobbed++;
            }
            if (lobbing >= 1f) { lobbing = -1f; body.lob = -1f; foeShot = Time.time + 0.3f; nextShot = Mathf.Max(nextShot, Time.time + 0.4f); }
            return true;
        }
    }
}
