#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// The commander's safe. She kneels down, one hand flat on the door to feel the wheels, the other one on the dial.
    /// Then the handle, then the door swings open, and then you take the launch key.
    public class SafeBox : Interactable
    {
        public Transform door, dial, key;
        public Light glow;
        bool open, taken, mine;

        /// She is at it: hands and eyes belong to the safe.
        public static bool Busy { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Busy = false; }

        void Awake() { open = taken = mine = false; if (glow) glow.enabled = false; prompt = "Crack the safe"; holdTime = 0f; }
        protected override void OnDisable() { base.OnDisable(); if (mine) Busy = mine = false; }
        public override bool Available => !mine && !taken;
        public bool Open => open;

        public override void Use(PlayerController player)
        {
            if (!open) { StartCoroutine(Crack(player)); return; }
            taken = true;
            Sfx.Play2D("Pickup", 0.7f);
            if (key) key.gameObject.SetActive(false);
            if (glow) glow.enabled = false;
            Hud.Message("You have the launch key. Without it they cannot fire by hand");
            MissionManager.Instance.Complete(ObjectiveId.Key);
        }

        // ---------------------------------------------------------------- the number

        /// seconds, how far the hand turns, and whether the dial goes with it (or she takes a new grip)
        static readonly (float time, float turn, bool grip)[] Moves =
        {
            (0.52f, -72f, true), (0.24f, 72f, false), (0.52f, -72f, true), (0.42f, 0f, true),
            (0.48f, 66f, true), (0.24f, -66f, false), (0.52f, 66f, true), (0.46f, 0f, true),
            (0.70f, -44f, true), (0.38f, 0f, true)
        };
        const float Kneel = 0.95f, ToHandle = 0.36f, TurnHandle = 0.42f, Pull = 1.15f, Wide = 118f;

        float roll, loose, right, left, onHandle, handleTurn;
        Transform handle;
        /// Where the hand on the dial is turned to. For the self-test.
        public float Roll => roll;

        static float S(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

        IEnumerator Crack(PlayerController p)
        {
            var guns = p.GetComponent<PlayerWeapons>();
            handle = door.Find("Handle");
            Quaternion handleRest = handle.localRotation;
            Busy = mine = true;
            float health = p.Health, dialAt = dial.localEulerAngles.z, tick = 0f;
            float yaw = p.transform.eulerAngles.y, pitch = Mathf.DeltaAngle(0f, p.cam.transform.eulerAngles.x);
            roll = 36f; loose = 1f; right = left = onHandle = handleTurn = 0f;
            Quaternion shut = door.rotation; // the safe's own directions, whatever the door does
            Vector3 middle = dial.position;
            Vector3 Eye(float side, float up, float back) => middle + shut * new Vector3(side, up, -back);

            // Everything that has to go on every frame. False: somebody spoiled it.
            bool Hold(Vector3 eye, Vector3 at)
            {
                if (p.Dead || p.Health < health - 1f || !MissionManager.Running) return false;
                guns.Work(dial, Hands);
                p.EyeAt(eye + Vector3.up * (Mathf.Sin(Time.time * 1.5f) * 0.0025f));
                Vector3 to = at - p.cam.transform.position;
                float k = 1f - Mathf.Exp(-6.5f * Time.deltaTime);
                Vector3 want = Quaternion.LookRotation(to).eulerAngles;
                yaw = Mathf.LerpAngle(yaw, want.y, k); pitch = Mathf.LerpAngle(pitch, Mathf.Clamp(Mathf.DeltaAngle(0f, want.x), -40f, 62f), k);
                p.Face(yaw, pitch);
                return true;
            }
            void Over(bool spoiled)
            {
                Busy = mine = false;
                p.EyeHome();
                if (!spoiled) return;
                handle.localRotation = handleRest;
                if (!p.Dead) Hud.Message("Interrupted. Try the safe again");
            }

            // down on one knee, one hand on the door, one on the dial
            for (float t = 0f; t < Kneel; t += Time.deltaTime)
            {
                left = S((t - 0.22f) / 0.42f); right = S((t - 0.38f) / 0.44f); loose = 1f - S((t - 0.72f) / 0.2f);
                if (!Hold(Eye(0.03f, 0.17f, 0.45f), middle)) { Over(true); yield break; }
                yield return null;
            }

            // to the right, to the left, and slowly to the right again. She stops to feel whether a wheel fell into place.
            foreach (var m in Moves)
            {
                float from = roll, dialFrom = dialAt;
                if (m.turn == 0f) Sfx.Play("Switch", dial.position, 0.20f, 5f, 0.05f); // that was a wheel
                for (float t = 0f; t < m.time;)
                {
                    t += Time.deltaTime;
                    float k = S(t / m.time);
                    roll = from + m.turn * k;
                    loose = m.grip ? 0f : Mathf.Sin(Mathf.Clamp01(t / m.time) * Mathf.PI);
                    if (m.grip && m.turn != 0f)
                    {
                        dialAt = dialFrom + m.turn * k;
                        dial.localRotation = Quaternion.Euler(0f, 0f, dialAt);
                        if (Mathf.Abs(dialAt - tick) > 12f) { tick = dialAt; Sfx.Play("Casing", dial.position, 0.13f, 4f, 0.12f); }
                    }
                    if (!Hold(Eye(m.turn == 0f ? 0.045f : 0.03f, m.turn == 0f ? 0.135f : 0.17f, m.turn == 0f ? 0.41f : 0.45f), middle)) { Over(true); yield break; }
                    yield return null;
                }
            }
            Sfx.Play("Switch", dial.position, 0.5f, 8f);

            // over to the handle, and round with it
            for (float t = 0f; t < ToHandle; t += Time.deltaTime)
            {
                onHandle = S(t / ToHandle); loose = Mathf.Sin(onHandle * Mathf.PI); left = 1f - S((t - 0.08f) / 0.3f);
                if (!Hold(Eye(0.03f, 0.08f, 0.46f), handle.position)) { Over(true); yield break; }
                yield return null;
            }
            onHandle = 1f; loose = left = 0f;
            Sfx.Play("Shutter", transform.position, 0.18f, 8f, 0.1f);
            for (float t = 0f; t < TurnHandle; t += Time.deltaTime)
            {
                handleTurn = -60f * S(t / TurnHandle);
                handle.localRotation = Quaternion.Euler(0f, 0f, handleTurn) * handleRest;
                if (!Hold(Eye(0.03f, 0.08f, 0.46f), handle.position)) { Over(true); yield break; }
                yield return null;
            }
            Sfx.Play("Switch", transform.position, 0.8f, 10f);

            // She pulls, makes room for it, and lets it swing.
            open = true;
            if (glow) glow.enabled = true;
            Sfx.Play("Shutter", transform.position, 0.25f, 12f, 0.1f);
            bool with = true;
            for (float t = 0f; t < Pull; t += Time.deltaTime)
            {
                float angle = S(t / Pull) * Wide, k = S(angle / 52f);
                door.localRotation = Quaternion.Euler(0f, angle, 0f);
                right = 1f - S((angle - 34f) / 26f); loose = 1f - right;
                Vector3 inside = key ? key.position : middle;
                if (with && !Hold(Eye(Mathf.Lerp(0.03f, 0.27f, k), Mathf.Lerp(0.08f, 0.22f, k), Mathf.Lerp(0.46f, 0.84f, k)), Vector3.Lerp(handle.position, inside, S(angle / 45f)))) { with = false; Over(false); }
                yield return null;
            }
            door.localRotation = Quaternion.Euler(0f, Wide, 0f);
            prompt = "Take the launch key";
            if (!with) yield break;
            Over(false);
            // up again, with her eyes on the key
            if (key) p.LookAt(key.position);
            yield return new WaitForSeconds(0.45f);
            p.ReleaseLook();
        }

        /// Both hands, held by what they touch and not by the camera, so nothing swims.
        void Hands(PlayerArms arms, ref HandPose r, ref HandPose l)
        {
            Vector3 x = door.right, y = door.up, z = door.forward;

            // the left one lies flat on the door and feels
            var flat = new HandPose { curl = 0.07f, index = 0.05f, thumb = 0.12f };
            flat.forward = (y * 0.93f + x * 0.30f + z * 0.05f).normalized;
            flat.palm = Vector3.ProjectOnPlane(z, flat.forward).normalized;
            flat.wrist = dial.position - x * 0.185f + y * 0.02f - z * 0.022f - flat.forward * 0.09f;
            l = HandPose.Lerp(arms.Away(false), flat, left);

            // the right one has the knob between thumb and fingers and turns with it
            var pinch = new HandPose { curl = Mathf.Lerp(0.46f, 0.30f, loose), index = Mathf.Lerp(0.42f, 0.24f, loose), thumb = Mathf.Lerp(0.62f, 0.34f, loose) };
            pinch.forward = (z * 0.90f - x * 0.24f + y * 0.24f).normalized;
            pinch.palm = Vector3.ProjectOnPlane(Quaternion.AngleAxis(roll, z) * (-x * 0.80f - y * 0.60f), pinch.forward).normalized;
            pinch.wrist = dial.position - z * (0.045f + 0.014f * loose) - pinch.forward * 0.130f - pinch.palm * 0.042f;

            // or it holds one arm of the handle, fingers over the top
            Vector3 arm = Quaternion.AngleAxis(60f + handleTurn, z) * x, over = Quaternion.AngleAxis(90f, z) * arm;
            var grip = new HandPose { curl = Mathf.Lerp(0.80f, 0.25f, loose), index = Mathf.Lerp(0.76f, 0.20f, loose), thumb = Mathf.Lerp(0.62f, 0.15f, loose) };
            grip.forward = (over * 0.80f + z * 0.60f).normalized;
            grip.palm = Vector3.ProjectOnPlane(z * 0.80f - over * 0.60f, grip.forward).normalized;
            grip.wrist = handle.position + arm * 0.085f - z * 0.012f - grip.forward * 0.085f - grip.palm * 0.032f;

            r = HandPose.Lerp(arms.Away(true), HandPose.Lerp(pinch, grip, onHandle), right);
        }
    }
}
