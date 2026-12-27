#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// Slow motion. It starts by itself when you slide, and with Caps Lock at any other time. While it lasts you can shoot on the run.
    [DefaultExecutionOrder(-60)]
    public class PlayerFocus : MonoBehaviour
    {
        public static bool On { get; private set; }
        /// 0 = normal time, 1 = fully slowed.
        public static float Depth { get; private set; }
        public static float Charge { get; private set; }

        /// Slower still for a single moment: the knife at a throat. 0..1.
        public static float Moment;
        static float momentNow;

        const float Slowest = 0.34f, Lasts = 5f, Refill = 13f;
        PlayerController player;
        bool bySlide;
        float step;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { On = false; Depth = Moment = momentNow = 0f; Charge = 1f; }

        public static void Forget() { On = false; Depth = Moment = momentNow = 0f; Charge = 1f; }
        /// Your own hands and trigger finger keep their normal speed while the world is slow.
        public static float HandTime => Time.timeScale > 0.01f && Time.timeScale < 0.99f && Depth > 0.01f ? Time.unscaledDeltaTime : Time.deltaTime;

        PlayerWeapons guns;
        void Awake() { player = GetComponent<PlayerController>(); guns = GetComponent<PlayerWeapons>(); Moment = momentNow = 0f; On = bySlide = false; Depth = 0f; Charge = 1f; step = Time.fixedDeltaTime; }
        void OnDestroy() { Time.fixedDeltaTime = step > 0f ? step : 0.02f; }

        public void Slide() { if (Charge > 0.12f && !On) { bySlide = true; Begin(); } }

        void Begin() { On = true; Sfx.Play2D("SlowIn", 0.55f, 0f); }

        void Stop() { if (!On) return; On = bySlide = false; Sfx.Play2D("SlowOut", 0.45f, 0f); }

        void Update()
        {
            if (BulletCam.On) return; // it has its own clock
            if (!MissionManager.Playing)
            {
                if (player.Dead) { On = bySlide = false; Depth = Moment = momentNow = 0f; Time.fixedDeltaTime = step; }
                return; // paused: time belongs to the menu
            }
            var kb = Keyboard.current;
            bool busy = CctvComputer.Current || BombScreen.Open || player.controlsLocked && !player.Sliding;
            if (kb != null && kb.capsLockKey.wasPressedThisFrame && !busy) { if (On) Stop(); else if (Charge > 0.12f) { bySlide = false; Begin(); } }
            // While you look down the sights after a slide, time stays as slow as it was.
            bool aiming = Mouse.current != null && Mouse.current.rightButton.isPressed && !guns.lowered;
            if (busy || bySlide && !player.Sliding && !aiming || Charge <= 0f) Stop();
            float dt = Time.unscaledDeltaTime;
            Charge = Mathf.Clamp01(Charge + (On ? -dt / Lasts : dt / Refill));
            Depth = Mathf.MoveTowards(Depth, On ? 1f : 0f, dt * (On ? 6f : 3f));
            momentNow = Mathf.MoveTowards(momentNow, Moment, dt * 5f);
            Time.timeScale = Mathf.Lerp(1f, Slowest, Mathf.SmoothStep(0f, 1f, Depth)) * Mathf.Lerp(1f, 0.30f, Mathf.SmoothStep(0f, 1f, momentNow));
            Time.fixedDeltaTime = step * Time.timeScale;
        }
    }
}
