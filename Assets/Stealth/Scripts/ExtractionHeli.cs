using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// Your way out. It comes down into the jungle clearing when you get near, and waits.
    /// Grenades, a lot of bullets, or a few in the blades, and it goes nowhere any more.
    public class ExtractionHeli : MonoBehaviour, IShootable
    {
        public Transform body;
        public HeliRig rig;
        public Material burnt;
        [Tooltip("Rifle bullets it can take, and how many in the blades.")]
        public float toughness = 45f, blades = 7f;

        enum Step { Away, Coming, Landed, Lost, Filmed }
        Step step;
        float t, hurt, bladeHurt;
        Vector3 pad;
        Quaternion padTurn;

        public static ExtractionHeli Instance { get; private set; }
        public bool Ready => step == Step.Landed;
        public bool Lost => step == Step.Lost;
        /// For the self-test.
        public float Health => 1f - hurt / toughness;

        void Awake()
        {
            Instance = this;
            step = Step.Away;
            t = hurt = bladeHurt = 0f;
            pad = body.position; padTurn = body.rotation;
            body.gameObject.SetActive(false);
        }

        /// The film takes over.
        public void Film() { StopAllCoroutines(); step = Step.Filmed; body.gameObject.SetActive(true); body.SetPositionAndRotation(pad, padTurn); rig.power = 1f; }

        void Update()
        {
            var m = MissionManager.Instance;
            if (!MissionManager.Playing) return;
            switch (step)
            {
                case Step.Away:
                    if (!m.ReadyToExtract) return;
                    var p = PlayerController.Instance.transform.position;
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(pad.x, pad.z)) > 115f) return;
                    step = Step.Coming;
                    t = 0f;
                    body.gameObject.SetActive(true);
                    rig.power = 1f;
                    Place(0f);
                    Sfx.Play2D("Film6", 0.9f, 0f);
                    Hud.Message("Pilot: \"Ghost, I see you. Coming down now. Keep your head low.\"");
                    break;
                case Step.Coming:
                    t += Time.deltaTime / 15f;
                    Place(t);
                    if (t >= 1f) { step = Step.Landed; Hud.Message("The helicopter is on the ground. Get in!"); }
                    break;
                case Step.Landed:
                    body.position = pad + Vector3.up * (Mathf.Sin(Time.time * 17f) * 0.004f);
                    break;
            }
            if (step == Step.Coming || step == Step.Landed)
                if (Health < 0.55f && Random.value < Time.deltaTime * 9f) Fx.Burst(body.TransformPoint(new Vector3(0f, 3.3f, -1.4f)), Vector3.up, new Color(0.3f, 0.3f, 0.3f, 0.7f), 1, 1.5f, 1.1f, 3.4f, -0.08f, Fx.Lib.heavySmoke, 16f, 2.6f);
        }

        /// In over the trees, a turn, and straight down.
        void Place(float k)
        {
            Vector3 far = pad + new Vector3(150f, 85f, 120f), near = pad + new Vector3(24f, 34f, 34f), high = pad + Vector3.up * 17f;
            Vector3 at;
            if (k < 0.62f) { float s = Mathf.SmoothStep(0f, 1f, k / 0.62f); at = Vector3.Lerp(Vector3.Lerp(far, near, s), Vector3.Lerp(near, high, s), s); }
            else at = Vector3.Lerp(high, pad, Mathf.SmoothStep(0f, 1f, (k - 0.62f) / 0.38f));
            Vector3 v = Time.deltaTime > 0.0001f ? (at - body.position) / Time.deltaTime : Vector3.zero;
            v.y = 0f;
            float turn = Mathf.SmoothStep(0f, 1f, (k - 0.35f) / 0.40f);
            Quaternion fly = v.sqrMagnitude > 1f ? Quaternion.LookRotation(v.normalized) * Quaternion.Euler(Mathf.Clamp(v.magnitude * 0.45f, 0f, 13f), 0f, 0f) : padTurn;
            body.SetPositionAndRotation(at, Quaternion.Slerp(body.rotation, Quaternion.Slerp(fly, padTurn, turn), k < 0.02f ? 1f : 1f - Mathf.Exp(-3f * Time.deltaTime)));
        }

        public void OnShot(Vector3 point)
        {
            if (step != Step.Coming && step != Step.Landed) return;
            Fx.Burst(point, Vector3.up, new Color(1f, 0.8f, 0.4f), 8, 5f, 0.025f, 0.4f, 1f, null, 70f, 1f, true);
            float before = Health;
            hurt += SentryGun.Power;
            if (before > 0.55f && Health <= 0.55f) Hud.Message("Stop! You are shooting down your own helicopter!");
            if (hurt >= toughness) Lose("The helicopter is destroyed. There is no way out");
        }

        public void HitBlades(Vector3 point)
        {
            if (step != Step.Coming && step != Step.Landed) return;
            Fx.Burst(point, Vector3.up, new Color(1f, 0.8f, 0.4f), 26, 9f, 0.03f, 0.6f, 1f, null, 90f, 1f, true);
            Sfx.Play("MetalBreak", point, 0.7f, 90f, 0.2f);
            bladeHurt += SentryGun.Power;
            if (bladeHurt >= blades) Lose("The blades are broken. The helicopter will never fly again");
        }

        public static void Blast(Vector3 p, float radius)
        {
            var h = Instance;
            if (!h || h.step != Step.Coming && h.step != Step.Landed) return;
            Vector3 q = h.body.InverseTransformPoint(p);
            q.z -= Mathf.Clamp(q.z, -10f, 5.5f); q.x -= Mathf.Clamp(q.x, -1.2f, 1.2f); q.y -= Mathf.Clamp(q.y, 0.6f, 3.5f);
            if (q.magnitude < radius * 0.8f) h.Lose("The helicopter is destroyed. There is no way out");
        }

        void Lose(string why)
        {
            bool airborne = step == Step.Coming;
            step = Step.Lost;
            StartCoroutine(Die(airborne));
            MissionManager.Instance.Ruin(why);
        }

        IEnumerator Die(bool airborne)
        {
            Vector3 fall = Vector3.zero;
            float spin = 0f;
            for (float s = 0f; airborne && s < 6f; s += Time.deltaTime)
            {
                fall += Vector3.down * 9f * Time.deltaTime;
                spin = Mathf.MoveTowards(spin, 190f, Time.deltaTime * 160f);
                body.position += fall * Time.deltaTime;
                body.rotation = Quaternion.Euler(0f, spin * Time.deltaTime, 0f) * body.rotation * Quaternion.Euler(7f * Time.deltaTime, 0f, 11f * Time.deltaTime);
                Fx.Burst(body.TransformPoint(new Vector3(0f, 3f, -1.5f)), Vector3.up, Color.white, 2, 2f, 2.2f, 1.2f, -0.1f, Fx.Lib.fire, 30f, 1.8f);
                if (Physics.Raycast(body.position + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 2.4f - fall.y * Time.deltaTime, 1 << 0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(body)) { body.position = hit.point; break; }
                yield return null;
            }
            for (float s = 0f; !airborne && s < 0.7f; s += Time.deltaTime) { rig.power = 1f - s; Fx.Burst(body.TransformPoint(new Vector3(Random.Range(-1f, 1f), 3f, -1f)), Vector3.up, Color.white, 2, 1.6f, 1.6f, 0.8f, -0.1f, Fx.Lib.fire, 30f, 1.8f); yield return null; }
            rig.power = 0f; rig.wash = false;
            foreach (var l in body.GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var l in rig.red) l.gameObject.SetActive(false);
            foreach (var l in rig.green) l.gameObject.SetActive(false);
            Explosion.At(body.TransformPoint(new Vector3(0f, 1.8f, 0f)), 12f, 420f, false);
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>()) { var ms = new Material[r.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = burnt; r.sharedMaterials = ms; }
            if (rig.rotor) { rig.rotor.SetParent(null, true); var b = rig.rotor.gameObject.AddComponent<Rigidbody>(); b.mass = 90f; b.linearVelocity = new Vector3(3f, 9f, -4f); b.angularVelocity = new Vector3(2f, 14f, 3f); foreach (var c in rig.rotor.GetComponentsInChildren<Collider>()) c.enabled = false; var box = rig.rotor.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(9f, 0.15f, 0.6f); rig.rotor.gameObject.layer = Layers.Ragdoll; Litter.Keep(rig.rotor.gameObject, 400f); rig.rotor = null; }
            body.rotation *= Quaternion.Euler(4f, 3f, 7f);
            foreach (var (at, size) in new[] { (new Vector3(0f, 2.6f, -0.8f), 3f), (new Vector3(0f, 1.6f, 2.6f), 2f), (new Vector3(0f, 2.6f, -5f), 1.4f) })
            {
                var f = new GameObject("Helicopter fire").AddComponent<FireSpot>();
                f.transform.position = body.TransformPoint(at); f.size = size; f.forever = true; f.transform.SetParent(body, true);
            }
        }
    }
}
