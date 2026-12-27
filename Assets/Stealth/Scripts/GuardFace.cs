using UnityEngine;

namespace ProjectStealth
{
    /// Moves the small bones of the face: eyes that close, and a face in pain.
    public class GuardFace
    {
        class Bone { public Transform t; public Vector3 rest, shut, pain; }

        readonly System.Collections.Generic.List<Bone> bones = new System.Collections.Generic.List<Bone>();
        readonly Transform head, jaw;
        readonly Quaternion jawRest;
        readonly Vector3 hinge;
        float shut, pain;
        bool moved;

        public GuardFace(Transform model, Transform head)
        {
            this.head = head;
            Transform F(string n) => LimbIK.Find(model, "Bip01 " + n);
            jaw = F("MJaw");
            Transform le = F("LEye"), re = F("REye"), brow = F("MMiddleEyebrow"), lip = F("MUpperLip");
            if (!jaw || !le || !re || !brow || !lip) { jaw = null; return; }
            jawRest = jaw.localRotation;
            Vector3 right = (re.position - le.position).normalized, up = (brow.position - lip.position).normalized, front = Vector3.Cross(right, up).normalized;
            hinge = jaw.parent.InverseTransformDirection(right);

            // outwards, up, forward, in metres
            void Pair(string n, Vector3 s, Vector3 p) { One("L" + n, new Vector3(-s.x, s.y, s.z), new Vector3(-p.x, p.y, p.z)); One("R" + n, s, p); }
            void One(string n, Vector3 s, Vector3 p)
            {
                Transform t = F(n);
                if (!t) return;
                Vector3 Local(Vector3 v) => t.parent.InverseTransformVector(right * v.x + up * v.y + front * v.z);
                bones.Add(new Bone { t = t, rest = t.localPosition, shut = Local(s), pain = Local(p) });
            }
            Pair("EyeBlinkTop", new Vector3(0f, -0.0125f, 0.0012f), new Vector3(0f, -0.0075f, 0.0008f));
            Pair("EyeBlinkBottom", new Vector3(0f, 0.0012f, 0f), new Vector3(0f, 0.0035f, 0.0005f));
            Pair("InnerEyebrow", Vector3.zero, new Vector3(-0.0045f, -0.005f, 0.001f));
            Pair("OuterEyebrow", Vector3.zero, new Vector3(-0.001f, 0.0005f, 0f));
            Pair("Cheek", Vector3.zero, new Vector3(0.001f, 0.005f, 0.0015f));
            Pair("Upperlip", Vector3.zero, new Vector3(0.0015f, 0.0045f, 0f));
            Pair("MouthCorner", Vector3.zero, new Vector3(0.0075f, 0.002f, -0.002f));
            One("MMiddleEyebrow", Vector3.zero, new Vector3(0f, -0.0045f, 0.001f));
            One("MUpperLip", Vector3.zero, new Vector3(0f, 0.003f, 0f));
        }

        /// shutNow: eyes closed. painNow: teeth, brows and a scream. talk: the jaw only.
        public void Set(float shutNow, float painNow, float talk = 0f)
        {
            if (!jaw) return;
            if (shutNow < 0.001f && painNow < 0.001f && talk < 0.001f && !moved) return;
            moved = shutNow > 0.001f || painNow > 0.001f || talk > 0.001f;
            shut = shutNow; pain = painNow;
            foreach (var b in bones) b.t.localPosition = b.rest + b.shut * Mathf.Clamp01(shut) + b.pain * pain * (1f - 0.8f * Mathf.Clamp01(shut) * Mathf.Clamp01(1f - pain));
            jaw.localRotation = Quaternion.AngleAxis(13f * pain + 3f * shut + 7f * talk, hinge) * jawRest;
        }
    }
}
