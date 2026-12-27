using UnityEngine;

namespace ProjectStealth
{
    /// Blades, lamps and engine sound of the helicopter. Shared by the real one and the one in the films.
    public class HeliRig : MonoBehaviour
    {
        public Transform rotor, tail;
        public Light[] red, green;
        public Light cabin, landing, door;
        public AudioSource engine;
        /// 0 = blades still, 1 = full speed.
        [System.NonSerialized] public float power = 1f;
        /// Dust or spray blown up from the ground below.
        [System.NonSerialized] public bool wash = true;
        float nextDust;

        void Update()
        {
            float dt = Time.deltaTime;
            if (rotor) rotor.Rotate(0f, 1450f * power * dt, 0f, Space.Self);
            if (tail) tail.Rotate(2300f * power * dt, 0f, 0f, Space.Self);
            // red and green take turns, like on a real one
            float t = Mathf.Repeat(Time.time, 1.3f);
            foreach (var l in red) l.enabled = t < 0.16f || t > 0.26f && t < 0.36f;
            foreach (var l in green) l.enabled = t > 0.65f && t < 0.81f || t > 0.91f && t < 1.01f;
            if (engine) { engine.volume = 0.85f * Mathf.Clamp01(power * 1.2f); engine.pitch = Mathf.Lerp(0.45f, 1f, power); }
            if (!wash || power < 0.5f || Time.time < nextDust) return;
            nextDust = Time.time + 0.06f;
            if (!Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 15f, Layers.World, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform)) return;
            float near = 1f - hit.distance / 15f, a = Random.value * Mathf.PI * 2f;
            Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 at = hit.point + way * Random.Range(3f, 7f) + Vector3.up * 0.2f;
            Fx.Burst(at, (way + Vector3.up * 0.10f).normalized, new Color(0.55f, 0.52f, 0.46f, 0.22f * near), 1, 9f * near + 2f, 1.5f, 1.3f, 0f, Fx.Lib.smoke, 12f, 2.6f);
            if (Random.value < 0.6f) Fx.Burst(at, (way + Vector3.up * 0.25f).normalized, new Color(0.22f, 0.24f, 0.13f), 2, 11f * near + 2f, 0.035f, 1.2f, 0.35f, null, 20f);
        }
    }
}
