using UnityEngine;

namespace ProjectStealth
{
    /// A thrown rock (makes a distracting noise) or grenade.
    [RequireComponent(typeof(Rigidbody))]
    public class Throwable : MonoBehaviour
    {
        public bool explosive;
        public float fuse = 3f;
        public float noiseRadius = 15f;
        public float blastRadius = 7.5f;
        public float damage = 260f;

        /// A guard threw it: nobody can blame you.
        [System.NonSerialized] public bool byGuard;
        int bounces;
        float age, nextSound;

        void Awake() { bounces = 0; age = nextSound = 0f; }

        bool ticking;
        /// Your own grenade: it ticks, and it has been ticking for a while already.
        public void Ticking(float since) { ticking = true; fuse = PlayerWeapons.Fuse; age = since; }

        void Update()
        {
            int was = (int)(age / PlayerWeapons.TickTime);
            age += Time.deltaTime;
            int now = (int)(age / PlayerWeapons.TickTime);
            if (ticking && now != was && now < PlayerWeapons.Ticks) Sfx.Play(now >= PlayerWeapons.Ticks - 2 ? "TickLast" : "Tick", transform.position, 0.9f, 22f, 0f);
            if (explosive && age >= fuse)
            {
                Explosion.At(transform.position + Vector3.up * 0.2f, blastRadius, damage, !byGuard);
                Destroy(gameObject);
            }
            else if (!explosive && age > 8f) { Litter.Keep(gameObject, 30f); Destroy(this); }
        }

        void OnCollisionEnter(Collision c)
        {
            // it lands with a thud and stays about where the circle was
            if ((ticking || byGuard) && TryGetComponent<Rigidbody>(out var b)) { float k = c.contactCount > 0 && c.GetContact(0).normal.y > 0.6f ? 0.16f : 0.30f; b.linearVelocity = new Vector3(b.linearVelocity.x * k, b.linearVelocity.y * 0.35f, b.linearVelocity.z * k); b.angularVelocity *= 0.3f; b.linearDamping = 1.2f; b.angularDamping = 4f; }
            if (c.relativeVelocity.magnitude < 1.2f || Time.time < nextSound) return;
            nextSound = Time.time + 0.12f;
            Sfx.Play(explosive ? "GrenadeBounce" : "RockLand", transform.position, Mathf.Clamp01(c.relativeVelocity.magnitude / 9f), 30f, 0.1f);
            if (bounces == 0 && explosive) GuardAI.Beware(transform.position, fuse - age);
            if (bounces++ == 0) Noise.Emit(transform.position, explosive ? 7f : noiseRadius);
        }
    }
}
