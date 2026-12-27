#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Sweeping camera. Sends nearby guards if it watches the player too long.
    /// Shoot it, sneak under it, or switch CCTV off at a computer.
    public class SecurityCamera : MonoBehaviour, IShootable
    {
        public Transform lens;
        public Light beam;
        public Sweep sweep;
        public float range = 17f;
        public float halfAngle = 26f;

        public static readonly List<SecurityCamera> All = new List<SecurityCamera>();

        public float Awareness { get; private set; }
        public bool Broken => broken;

        bool broken;
        static float quietUntil; // one message, not one per camera

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); quietUntil = 0f; }
        public static void Forget() { quietUntil = 0f; }

        /// Seconds you may stay in its picture after it has spotted you.
        public static float Patience => GameSettings.CameraPatience;
        /// Time left until the alarm, or -1 while it has not spotted you.
        public float Countdown { get; private set; } = -1f;
        float outOfView, nextBeep;

        void Awake() { broken = false; Awareness = 0f; Countdown = -1f; outOfView = nextBeep = 0f; }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// Points the real camera on the wall, and says where its lens is.
        public void Aim(float pan, float tilt, out Vector3 at, out Quaternion turn)
        {
            if (!broken)
            {
                sweep.enabled = false;
                sweep.transform.localRotation = Quaternion.Euler(0f, pan, 0f);
                lens.parent.localRotation = Quaternion.Euler(24f + tilt, 0f, 0f);
            }
            at = lens.position + lens.forward * 0.02f;
            turn = Quaternion.LookRotation(lens.forward, Vector3.up);
        }

        /// Back to sweeping on its own.
        public void Release()
        {
            if (broken) return;
            lens.parent.localRotation = Quaternion.Euler(24f, 0f, 0f);
            sweep.enabled = true;
        }

        void Update()
        {
            if (broken || !MissionManager.Running) return;
            if (AlarmSystem.Instance.CamerasOff) { TurnOff(); return; }

            if (AlarmSystem.Instance.CamerasHacked)
            {
                // It still moves, but it works for you now.
                Awareness = 0f;
                Countdown = -1f;
                beam.color = new Color(0.25f, 0.55f, 1f);
                return;
            }

            bool sees = Sees();
            Awareness = Mathf.Clamp01(Awareness + (sees ? 0.95f * GameSettings.CameraEyes * Mathf.Clamp(PlayerController.Instance.Visibility, PlayerController.Instance.Prone ? 0.14f : 0.35f, 1.2f) : -0.45f) * Time.deltaTime);
            sweep.enabled = !sees;
            beam.color = Color.Lerp(new Color(0.35f, 1f, 0.45f), new Color(1f, 0.15f, 0.1f), Awareness * 1.3f);
            if (Countdown < 0f)
            {
                if (Awareness < 1f) return;
                Countdown = Patience;
                outOfView = 0f;
                MissionManager.Instance.Spotted();
                Sfx.Play2D("Detected", 0.5f);
                if (Time.time > quietUntil || quietUntil > Time.time + 20f) Hud.Message("CCTV has spotted you. Get out of its picture!");
                quietUntil = Time.time + 6f;
                return;
            }
            // Out of the picture for a moment and the man at the screen thinks he was wrong.
            outOfView = sees ? 0f : outOfView + Time.deltaTime;
            if (outOfView > 1.1f) { Countdown = -1f; Awareness = 0.7f; return; }
            if (sees) Countdown -= Time.deltaTime;
            Awareness = 1f;
            if (Time.time > nextBeep) { nextBeep = Time.time + Mathf.Lerp(0.16f, 0.6f, Countdown / Patience); Sfx.Play("Beep", lens.position, 0.8f, 40f, 0f); }
            if (Countdown > 0f) return;
            Countdown = -1f;
            Awareness = 0.6f;
            Vector3 at = PlayerController.Instance.transform.position;
            if (AlarmSystem.Instance.Offline) Hud.Message("CCTV reported you, but the alarm is dead. Nearby guards are coming");
            else Hud.Message("CCTV has reported you!");
            foreach (var g in GuardAI.All) if (Vector3.Distance(g.transform.position, at) < 40f) g.Alert(at);
            AlarmSystem.Instance.Raise(at);
        }

        bool Sees()
        {
            var p = PlayerController.Instance;
            if (!p || p.Dead) return false;
            Vector3 to = p.ChestPosition - lens.position;
            if (to.magnitude > range || Vector3.Angle(lens.forward, to) > halfAngle) return false;
            return !Physics.Linecast(lens.position, p.ChestPosition, Layers.World, QueryTriggerInteraction.Ignore);
        }

        public void OnShot(Vector3 point)
        {
            if (broken) return;
            Fx.Burst(point, Vector3.down, new Color(1f, 0.8f, 0.3f), 25, 5f, 0.04f, 0.7f, 1f, null, 50f, 1f, true);
            Sfx.Play("Glass", transform.position, 0.6f, 25f);
            TurnOff();
        }

        void TurnOff()
        {
            broken = true;
            Awareness = 0f;
            Countdown = -1f;
            beam.enabled = false;
            sweep.enabled = false;
            sweep.transform.localRotation *= Quaternion.Euler(35f, 0f, 0f);
        }
    }
}
