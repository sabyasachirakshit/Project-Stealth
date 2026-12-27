using UnityEngine;

namespace ProjectStealth
{
    /// Keeps the feet on the ground when the hips drop (crouching) or the floor is uneven.
    public class LegIK
    {
        readonly Transform thigh, calf, foot;
        readonly float a, b;
        float lift;
        Vector3 up = Vector3.up;

        public LegIK(Transform root, bool right)
        {
            string s = right ? "Bip01 R " : "Bip01 L ";
            thigh = LimbIK.Find(root, s + "Thigh");
            calf = LimbIK.Find(root, s + "Calf");
            foot = LimbIK.Find(root, s + "Foot");
            a = Vector3.Distance(thigh.position, calf.position);
            b = Vector3.Distance(calf.position, foot.position);
        }

        public Vector3 Foot => foot.position;
        public Quaternion Turn => foot.rotation;

        /// How much higher or lower the floor is under this foot than under the man.
        public float Floor(float ground, float dt, bool probe)
        {
            float want = 0f;
            Vector3 n = Vector3.up;
            if (probe && Physics.Raycast(foot.position + Vector3.up * 0.55f, Vector3.down, out RaycastHit hit, 1.1f, Layers.Solid, QueryTriggerInteraction.Ignore))
            {
                want = Mathf.Clamp(hit.point.y - ground, -0.32f, 0.32f);
                if (hit.normal.y > 0.7f) n = hit.normal;
            }
            lift = Mathf.Lerp(lift, want, 1f - Mathf.Exp(-14f * dt));
            up = Vector3.Slerp(up, n, 1f - Mathf.Exp(-10f * dt));
            return lift;
        }

        /// ankle and turn: where the animation wanted the foot. knee: the way the knee points.
        public void Solve(Vector3 ankle, Quaternion turn, Vector3 knee)
        {
            Vector3 to = ankle - thigh.position;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.03f, (a + b) * 0.995f);
            Vector3 dir = to.normalized;
            float along = (a * a - b * b + d * d) / (2f * d), off = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(knee, dir).normalized;
            Vector3 k = thigh.position + dir * along + bend * off, end = thigh.position + dir * d;
            thigh.rotation = Quaternion.FromToRotation(calf.position - thigh.position, k - thigh.position) * thigh.rotation;
            calf.rotation = Quaternion.FromToRotation(foot.position - calf.position, end - calf.position) * calf.rotation;
            foot.rotation = Quaternion.FromToRotation(Vector3.up, up) * turn;
        }
    }
}
