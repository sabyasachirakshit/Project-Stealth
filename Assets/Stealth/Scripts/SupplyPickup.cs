using UnityEngine;

namespace ProjectStealth
{
    public class SupplyPickup : Interactable
    {
        public enum Kind { Injection, Ammo, Weapon, SupplyBox }

        public Kind kind;
        [Tooltip("Number of injections, rounds for ammo and weapons.")]
        public int amount = 30;
        [Tooltip("0 pistol, 1 sniper, 2 assault rifle, 3 shotgun, 4 machine gun")]
        public int weapon;
        public Transform lid;

        float readyAt, open, look, falling;
        const float Gap = 0.07f;

        void Awake() { readyAt = open = falling = 0f; look = Random.value * 0.3f; }

        public override bool Available
        {
            get
            {
                if (kind == Kind.Injection) { var i = PlayerController.Instance.GetComponent<PlayerInteractor>(); return i.Injections < i.maxInjections; }
                return Time.time >= readyAt;
            }
        }

        void Update()
        {
            if (!lid) { if (kind != Kind.SupplyBox) Rest(); return; }
            open = Mathf.MoveTowards(open, Time.time < readyAt ? 1f : 0f, Time.deltaTime * 2f);
            lid.localRotation = Quaternion.Euler(105f * Mathf.SmoothStep(0f, 1f, open), 0f, 0f);
        }

        /// The table it lay on is gone, or was pushed away: it falls down to whatever is below.
        void Rest()
        {
            if (falling <= 0f && Time.time < look) return;
            look = Time.time + 0.4f;
            var p = PlayerController.Instance;
            if (falling <= 0f && p && (p.transform.position - transform.position).sqrMagnitude > 35f * 35f) return;
            if (!Surface.Ray(transform.position + Vector3.up * 0.12f, Vector3.down, 30f, out Vector3 hit, out _, out _)) return;
            float drop = transform.position.y - hit.y;
            if (falling <= 0f && drop < Gap) return;
            falling += Time.deltaTime * 9.81f;
            float step = falling * Time.deltaTime;
            if (step < drop) { transform.position += Vector3.down * step; return; }
            transform.position = hit + Vector3.up * 0.005f;
            if (falling > 1f) { Sfx.Play("Casing", transform.position, 0.6f, 16f, 0.2f); Noise.Emit(transform.position, 4f); }
            falling = 0f;
        }

        public override void Use(PlayerController player)
        {
            var guns = player.GetComponent<PlayerWeapons>();
            Sfx.Play2D("Pickup", 0.55f);
            switch (kind)
            {
                case Kind.Injection:
                    int got = player.GetComponent<PlayerInteractor>().AddInjections(amount);
                    Hud.Message("+" + got + (got == 1 ? " injection" : " injections") + "  (Left Ctrl to use)");
                    break;
                case Kind.Ammo:
                    foreach (var w in guns.weapons) if (w.owned) w.reserve = Mathf.Min(w.maxReserve, w.reserve + w.magazineSize * 2);
                    Hud.Message("Ammo picked up");
                    break;
                case Kind.Weapon:
                    if (!guns.Give(weapon)) guns.AddAmmo(weapon, amount);
                    Hud.Message("Picked up: " + guns.weapons[weapon].name);
                    break;
                case Kind.SupplyBox:
                    guns.Resupply();
                    player.GetComponent<PlayerInteractor>().RefillThrowables();
                    readyAt = Time.time + 20f;
                    Hud.Message("All ammo, grenades and rocks refilled");
                    return; // stays, and can be used again
            }
            gameObject.SetActive(false);
        }
    }
}
