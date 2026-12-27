using UnityEngine;

namespace ProjectStealth
{
    /// Named parts and grip points of a weapon model. Filled in by MissionBuilder.
    public class GunModel : MonoBehaviour
    {
        public Transform slide, magazine, trigger, cover, belt;
        public Transform muzzle, eject, sight, rightGrip, leftGrip;
        public bool pistol;
        public Transform laser, laserLens;
        public Light flash;
        [Tooltip("The silencer, and where the muzzle is without and with it.")]
        public Transform silencer;
        public Vector3 bare, capped;

        /// Screws the silencer on or off. The bullet leaves where the barrel ends.
        public void Fit(bool on)
        {
            if (!silencer) return;
            silencer.gameObject.SetActive(on);
            silencer.localPosition = SilencerHome; silencer.localRotation = Quaternion.identity;
            muzzle.localPosition = on ? capped : bare;
        }
        Vector3 silencerHome; bool homeKnown;
        public Vector3 SilencerHome { get { if (!homeKnown) { homeKnown = true; silencerHome = silencer.localPosition; } return silencerHome; } }

        /// Left hand round the silencer, turned about the barrel.
        public void LeftHandOnSilencer(Vector3 at, float twist, out Vector3 wrist, out Vector3 forward, out Vector3 palm)
        {
            Quaternion q = Quaternion.AngleAxis(twist, Vector3.forward);
            Grip(at, q * new Vector3(0.70f, 0.30f, 0.62f), q * new Vector3(-0.25f, 0.93f, -0.17f), 0.092f, 0.028f, out wrist, out forward, out palm);
        }

        /// The other hand under the fore-end while the first one works at the muzzle.
        public void RightHandOnFore(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(-0.58f, 0.22f, 0.78f), new Vector3(0.28f, 0.95f, -0.05f), 0.082f, 0.034f, out wrist, out forward, out palm);

        // Direction wrist-to-knuckles and palm facing, in gun space.
        static readonly Vector3 RightForward = new Vector3(-0.05f, -0.24f, 0.97f), RightPalm = new Vector3(-1f, 0f, -0.05f);
        static readonly Vector3 PistolRightForward = new Vector3(0.10f, 0.02f, 0.995f), PistolRightPalm = new Vector3(-0.995f, 0f, 0.10f);
        static readonly Vector3 LeftForward = new Vector3(0.58f, 0.22f, 0.78f), LeftPalm = new Vector3(-0.28f, 0.95f, -0.05f);
        static readonly Vector3 PistolLeftForward = new Vector3(0.45f, 0.02f, 0.9f), PistolLeftPalm = new Vector3(0.9f, 0f, -0.45f);

        public void RightHand(out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(rightGrip.position, pistol ? PistolRightForward : RightForward, pistol ? PistolRightPalm : RightPalm, pistol ? 0.060f : 0.088f, pistol ? 0.012f : 0.026f, out wrist, out forward, out palm);

        public void LeftHand(out Vector3 wrist, out Vector3 forward, out Vector3 palm)
        {
            if (pistol) Grip(leftGrip.position, PistolLeftForward, PistolLeftPalm, 0.075f, 0.030f, out wrist, out forward, out palm);
            else Grip(leftGrip.position, LeftForward, LeftPalm, 0.082f, 0.034f, out wrist, out forward, out palm);
        }

        /// Left hand wrapped around a magazine at the given point.
        public void LeftHandOnMagazine(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(0.35f, 0.5f, 0.78f), new Vector3(0.55f, 0.75f, -0.35f), 0.08f, 0.032f, out wrist, out forward, out palm);

        /// Left hand reaching over the top to pull a slide or charging handle.
        public void LeftHandOnSlide(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(0.75f, 0.05f, 0.65f), new Vector3(0.1f, -1f, 0f), 0.075f, 0.03f, out wrist, out forward, out palm);

        /// Left hand pushing a shell into the tube: thumb behind it, fingers underneath.
        public void LeftHandOnShell(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(0.18f, 0.42f, 0.89f), new Vector3(0.45f, 0.82f, -0.48f), 0.142f, 0.024f, out wrist, out forward, out palm);

        /// Left hand under the fore-end while the gun lies on its side: the arm comes round behind the gun.
        public void LeftHandRolled(float amount, ref Vector3 wrist, ref Vector3 forward, ref Vector3 palm)
        {
            Grip(leftGrip.position, new Vector3(0.42f, -0.46f, 0.78f), new Vector3(-0.10f, 0.86f, 0.50f), 0.082f, 0.034f, out Vector3 w, out Vector3 f, out Vector3 p);
            wrist = Vector3.Lerp(wrist, w, amount);
            forward = Vector3.Slerp(forward, f, amount).normalized;
            palm = Vector3.Slerp(palm, p, amount).normalized;
        }

        /// Right hand holding a magazine from the side while the gun lies on its left flank.
        public void RightHandOnMagazine(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(-0.10f, 0.80f, 0.55f), new Vector3(-0.93f, -0.05f, -0.25f), 0.078f, 0.026f, out wrist, out forward, out palm);

        /// Right hand hooking the charging handle on the right side of the receiver.
        public void RightHandOnHandle(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(-0.35f, 0.88f, 0.10f), new Vector3(-0.55f, -0.15f, -0.82f), 0.100f, 0.016f, out wrist, out forward, out palm);

        /// Right hand on a bolt handle.
        public void RightHandOnBolt(Vector3 at, out Vector3 wrist, out Vector3 forward, out Vector3 palm) =>
            Grip(at, new Vector3(-0.35f, 0.25f, 0.9f), new Vector3(-0.85f, -0.3f, -0.2f), 0.085f, 0.02f, out wrist, out forward, out palm);

        void Grip(Vector3 at, Vector3 f, Vector3 p, float back, float away, out Vector3 wrist, out Vector3 forward, out Vector3 palm)
        {
            forward = transform.TransformDirection(f).normalized;
            palm = transform.TransformDirection(p).normalized;
            wrist = at - forward * (back + 0.017f) - palm * (away + 0.004f);
        }

        /// Lets the gun fall as a physical object.
        public void Drop(Vector3 velocity)
        {
            transform.SetParent(null, true);
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Ragdoll;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in GetComponentsInChildren<MeshFilter>())
            {
                var m = r.sharedMesh.bounds;
                b.Encapsulate(transform.InverseTransformPoint(r.transform.TransformPoint(m.min)));
                b.Encapsulate(transform.InverseTransformPoint(r.transform.TransformPoint(m.max)));
            }
            var c = gameObject.AddComponent<BoxCollider>();
            c.center = b.center;
            c.size = Vector3.Max(b.size * 0.8f, Vector3.one * 0.03f);
            var body = gameObject.AddComponent<Rigidbody>();
            body.mass = 3f;
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 4f;
            if (flash) flash.enabled = false;
        }
    }
}
