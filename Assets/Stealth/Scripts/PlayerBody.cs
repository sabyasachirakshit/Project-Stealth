using UnityEngine;

namespace ProjectStealth
{
    /// Aanya herself. Look down and you see her; the sun, the lamps and the cameras see all of her.
    /// Head and arms are left out of your own picture, because the hands with the gun are drawn separately.
    [DefaultExecutionOrder(45)]
    public class PlayerBody : MonoBehaviour
    {
        public GuardBody body;
        [Tooltip("Legs and waist: what you see when you look down.")]
        public SkinnedMeshRenderer legs;
        public Renderer[] rest;
        public float back = 0.24f;
        [Tooltip("What she holds, in the order of the weapons. Seen by the lamps and the cameras, not by you.")]
        public GunModel[] held;
        float air, ready;
        PlayerWeapons guns;
        int shown = -1;

        /// Her shadow holds the gun that you hold, and raises it when you aim or shoot.
        void Weapon(PlayerController p, bool on, UnityEngine.Rendering.ShadowCastingMode mode)
        {
            if (held == null || held.Length == 0) return;
            if (!guns) guns = p.GetComponent<PlayerWeapons>();
            int want = on && !guns.lowered && !p.gravityOff && !PlayerBurnt ? guns.Index : -1;
            if (want != shown)
            {
                shown = want;
                for (int i = 0; i < held.Length; i++) if (held[i]) held[i].gameObject.SetActive(i == want);
                body.gun = want >= 0 && want < held.Length ? held[want] : null;
            }
            if (!body.gun) return;
            foreach (var r in body.gun.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = mode;
            var c = guns.Current;
            if (guns.Aiming || c.model.flash && c.model.flash.enabled || UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed) ready = Time.time + 1.4f;
            body.aiming = !p.Sprinting && (Time.time < ready || c.model.pistol);
            body.aimPoint = p.cam.transform.position + p.cam.transform.forward * 30f;
        }
        bool PlayerBurnt => PlayerBurn.Burning;

        void LateUpdate()
        {
            var p = PlayerController.Instance;
            var m = MissionManager.Instance;
            if (!p || !m) return;
            bool on = !p.Dead && m.State != MissionState.Cutscene && m.State != MissionState.Menu;
            bool watched = PlanarReflection.Viewer; // the cameras show her from outside
            body.skin.enabled = on;
            body.skin.shadowCastingMode = watched ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            foreach (var r in rest) if (r) { r.enabled = on; r.shadowCastingMode = body.skin.shadowCastingMode; }
            Weapon(p, on, body.skin.shadowCastingMode);
            legs.enabled = on && !watched && !p.gravityOff && !p.controlsLocked && !p.Prone;
            if (!on) return;
            Vector3 f = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized;
            air = Mathf.MoveTowards(air, p.Crouched ? 0.12f : 0f, Time.deltaTime);
            transform.SetPositionAndRotation(p.transform.position - f * (back + air), Quaternion.LookRotation(f));
            body.speed = p.PlanarSpeed;
            body.velocity = new Vector3(p.Velocity.x, 0f, p.Velocity.z);
            body.crouch = p.Crouched && !p.Prone ? 1f : 0f;
            body.belly = p.Prone ? 1f : 0f;
        }
    }
}
