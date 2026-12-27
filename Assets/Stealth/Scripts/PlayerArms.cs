using UnityEngine;

namespace ProjectStealth
{
    public struct HandPose
    {
        public Vector3 wrist, forward, palm;
        public float curl, index, thumb;

        public static HandPose Lerp(HandPose a, HandPose b, float t)
        {
            t = Mathf.SmoothStep(0f, 1f, t);
            return new HandPose
            {
                wrist = Vector3.Lerp(a.wrist, b.wrist, t),
                forward = Vector3.Slerp(a.forward, b.forward, t).normalized,
                palm = Vector3.Slerp(a.palm, b.palm, t).normalized,
                curl = Mathf.Lerp(a.curl, b.curl, t),
                index = Mathf.Lerp(a.index, b.index, t),
                thumb = Mathf.Lerp(a.thumb, b.thumb, t)
            };
        }
    }

    /// The arms you see in first person. Other scripts say where the hands go.
    public class PlayerArms : MonoBehaviour
    {
        public Transform skeleton;
        public Transform view; // the camera
        public Vector3 shoulderCentre = new Vector3(0f, -0.215f, -0.02f);

        LimbIK left, right;

        void Awake()
        {
            left = new LimbIK(skeleton, false) { fingerRange = 0.86f };
            right = new LimbIK(skeleton, true) { fingerRange = 0.86f };

            // Line the shoulders up with the camera, whichever way the model was exported.
            Vector3 across = right.upper.position - left.upper.position;
            Vector3 up = skeleton.up;
            Quaternion facing = Quaternion.LookRotation(Vector3.Cross(across, up).normalized, up);
            skeleton.rotation = view.rotation * Quaternion.Inverse(facing) * skeleton.rotation;
            Vector3 mid = (left.upper.position + right.upper.position) * 0.5f;
            skeleton.position += view.TransformPoint(shoulderCentre) - mid;
        }

        public void Apply(HandPose r, HandPose l)
        {
            right.ResetPose();
            left.ResetPose();
            Vector3 u = view.up, x = view.right, f = view.forward;
            right.Solve(r.wrist, r.forward, r.palm, -u * 0.8f + x * 0.65f - f * 0.1f, 1f, true);
            left.Solve(l.wrist, l.forward, l.palm, -u * 0.8f - x * 0.65f - f * 0.1f, 1f, true);
            right.Fingers(r.curl, r.index, r.thumb);
            left.Fingers(l.curl, l.index, l.thumb);
        }

        public void SetLayer(int layer)
        {
            foreach (var t in skeleton.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// A relaxed hand just out of view.
        public HandPose Away(bool rightHand)
        {
            float s = rightHand ? 1f : -1f;
            return new HandPose
            {
                wrist = view.TransformPoint(new Vector3(0.24f * s, -0.55f, 0.12f)),
                forward = view.TransformDirection(new Vector3(0f, 0.2f, 1f)).normalized,
                palm = view.TransformDirection(new Vector3(-s, -0.2f, 0f)).normalized,
                curl = 0.35f, index = 0.3f, thumb = 0.3f
            };
        }
    }
}
