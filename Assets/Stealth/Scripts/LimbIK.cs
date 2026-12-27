using UnityEngine;

namespace ProjectStealth
{
    /// Two-bone arm IK with hand orientation and finger curl. Works out each bone's own axes
    /// from the rest pose, so it doesn't care how the skeleton was authored.
    public class LimbIK
    {
        public readonly Transform upper, fore, hand;
        readonly bool right;
        readonly float upperLength, foreLength;
        readonly Quaternion upperRest, foreRest, handRest, handBasis;
        readonly Vector3 upperPosRest;
        readonly Transform[] joints = new Transform[15];
        readonly Quaternion[] jointRest = new Quaternion[15];
        readonly Vector3[] jointAxis = new Vector3[15];
        public float fingerRange = 1f;

        public LimbIK(Transform root, bool right)
        {
            this.right = right;
            string s = right ? "Bip01 R " : "Bip01 L ";
            upper = Find(root, s + "UpperArm");
            fore = Find(root, s + "Forearm");
            hand = Find(root, s + "Hand");
            upperLength = Vector3.Distance(upper.position, fore.position);
            foreLength = Vector3.Distance(fore.position, hand.position);
            upperRest = upper.localRotation;
            foreRest = fore.localRotation;
            handRest = hand.localRotation;
            upperPosRest = upper.localPosition;

            Transform index = Find(root, s + "Finger1"), middle = Find(root, s + "Finger2"), pinky = Find(root, s + "Finger4");
            Vector3 fwd = (middle.position - hand.position).normalized;
            Vector3 thumbSide = Vector3.ProjectOnPlane(index.position - pinky.position, fwd).normalized;
            Vector3 palm = Vector3.Cross(fwd, thumbSide) * (right ? 1f : -1f);
            handBasis = Quaternion.Inverse(hand.rotation) * Quaternion.LookRotation(fwd, palm);

            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++)
                {
                    Transform t = Find(root, s + "Finger" + f + (j == 0 ? "" : j.ToString()));
                    int k = f * 3 + j;
                    joints[k] = t;
                    if (!t) continue;
                    jointRest[k] = t.localRotation;
                    Transform next = j < 2 ? Find(root, s + "Finger" + f + (j + 1)) : null;
                    Vector3 dir = next ? next.position - t.position : t.position - t.parent.position;
                    Vector3 toward = f == 0 ? palm * 0.8f - thumbSide * 0.6f : palm;
                    jointAxis[k] = t.InverseTransformDirection(Vector3.Cross(dir.normalized, toward).normalized);
                }
            }
        }

        public static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var r = Find(c, name);
                if (r) return r;
            }
            return null;
        }

        /// Puts the arm back in its rest pose. Needed when no animation resets it each frame.
        public void ResetPose()
        {
            upper.localPosition = upperPosRest;
            upper.localRotation = upperRest;
            fore.localRotation = foreRest;
            hand.localRotation = handRest;
        }

        /// wrist: where the wrist goes. forward: wrist to knuckles. palm: the way the palm faces.
        public void Solve(Vector3 wrist, Vector3 forward, Vector3 palm, Vector3 elbowHint, float weight = 1f, bool stretchShoulder = false)
        {
            if (weight <= 0.001f) return;
            Quaternion u0 = upper.rotation, f0 = fore.rotation, h0 = hand.rotation;

            float reach = (upperLength + foreLength) * 0.985f;
            Vector3 to = wrist - upper.position;
            if (to.magnitude > reach)
            {
                if (stretchShoulder) upper.position += to.normalized * (to.magnitude - reach);
                else wrist = upper.position + to.normalized * reach;
                to = wrist - upper.position;
            }
            float d = Mathf.Max(to.magnitude, Mathf.Abs(upperLength - foreLength) + 0.02f);
            Vector3 dir = to.normalized;
            float along = (upperLength * upperLength - foreLength * foreLength + d * d) / (2f * d);
            float off = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 bend = Vector3.ProjectOnPlane(elbowHint, dir).normalized;
            Vector3 elbow = upper.position + dir * along + bend * off;

            upper.rotation = Quaternion.FromToRotation(fore.position - upper.position, elbow - upper.position) * upper.rotation;
            fore.rotation = Quaternion.FromToRotation(hand.position - fore.position, wrist - fore.position) * fore.rotation;

            Quaternion target = Quaternion.LookRotation(forward, palm) * Quaternion.Inverse(handBasis);
            // Share the wrist twist with the forearm, like a real arm does.
            Vector3 axis = (hand.position - fore.position).normalized;
            Quaternion delta = target * Quaternion.Inverse(hand.rotation);
            Vector3 r = new Vector3(delta.x, delta.y, delta.z);
            float twist = 2f * Mathf.Atan2(Vector3.Dot(r, axis), delta.w) * Mathf.Rad2Deg;
            twist = Mathf.DeltaAngle(0f, twist);
            fore.rotation = Quaternion.AngleAxis(twist * 0.55f, axis) * fore.rotation;
            hand.rotation = target;

            if (weight < 0.999f)
            {
                Quaternion u1 = upper.rotation, f1 = fore.rotation, h1 = hand.rotation;
                upper.rotation = Quaternion.Slerp(u0, u1, weight);
                fore.rotation = Quaternion.Slerp(f0, f1, weight);
                hand.rotation = Quaternion.Slerp(h0, h1, weight);
            }
        }

        /// curl 0 = open hand, 1 = fist. The index finger and thumb can differ.
        public void Fingers(float curl, float index, float thumb)
        {
            for (int k = 0; k < 15; k++)
            {
                if (!joints[k]) continue;
                int f = k / 3, j = k % 3;
                float c = f == 0 ? thumb * (j == 0 ? 22f : 34f) : (f == 1 ? index : curl) * (j == 0 ? 62f : j == 1 ? 84f : 52f) * fingerRange;
                joints[k].localRotation = jointRest[k] * Quaternion.AngleAxis(c, jointAxis[k]);
            }
        }
    }
}
