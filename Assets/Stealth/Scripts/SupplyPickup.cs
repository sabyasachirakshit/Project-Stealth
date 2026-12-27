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

        float readyAt, open;

        void Awake() { readyAt = open = 0f; }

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
            if (!lid) return;
            open = Mathf.MoveTowards(open, Time.time < readyAt ? 1f : 0f, Time.deltaTime * 2f);
            lid.localRotation = Quaternion.Euler(105f * Mathf.SmoothStep(0f, 1f, open), 0f, 0f);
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
