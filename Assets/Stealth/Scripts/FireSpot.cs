#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Flames that stay for a while: they lick, smoke, flicker and crackle, then die down.
    public class FireSpot : MonoBehaviour
    {
        public float size = 2f, life = 9f;
        [Tooltip("Burns until the mission ends.")]
        public bool forever;

        float age, next, nextSmoke;
        Light glow;
        AudioSource sound;
        static int burning;
        static readonly List<FireSpot> all = new List<FireSpot>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { all.Clear(); burning = 0; }

        public static bool Any => all.Count > 0;
        /// The middle of the nearest fire that reaches this place.
        public static Vector3 Hottest { get; private set; }

        /// 0 outside every fire, up to 1 in the middle of one. near: metres around it that count as well.
        public static float HeatAt(Vector3 feet, float near = 0f)
        {
            float most = 0f;
            foreach (var f in all)
            {
                if (!f || !f.forever && f.age > f.life * 0.8f) continue;
                Vector3 d = f.transform.position - feet;
                if (d.y > 2.2f || d.y < -1.2f - f.size) continue;
                d.y = 0f;
                float reach = 0.55f + f.size * 0.75f + near, heat = 1f - d.magnitude / reach;
                if (heat > most) { most = heat; Hottest = f.transform.position; }
            }
            return most;
        }

        public static FireSpot Light(Vector3 at, float size, float life)
        {
            if (burning > 7) return null; // plenty of fire already
            var f = new GameObject("Fire").AddComponent<FireSpot>();
            f.transform.position = at;
            f.size = size;
            f.life = life;
            return f;
        }

        UnityEngine.AI.NavMeshObstacle round;
        void OnEnable() { burning++; all.Add(this); }
        void OnDisable() { burning = Mathf.Max(0, burning - 1); all.Remove(this); }

        void Start()
        {
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = Vector3.up * (0.5f + size * 0.35f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.52f, 0.20f);
            glow.range = 7f + size * 5f;
            sound = gameObject.AddComponent<AudioSource>();
            sound.clip = Sfx.Get("Fire");
            sound.loop = true;
            sound.spatialBlend = 1f;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 2f;
            sound.maxDistance = 20f + size * 6f;
            sound.volume = 0.6f;
            sound.time = Random.value * 0.5f * (sound.clip ? sound.clip.length : 0f);
            sound.Play();
        }

        void Update()
        {
            age += Time.deltaTime;
            // people walk round a fire, once it burns
            if (!round && age > 1.2f && size > 0.6f)
            {
                round = gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                round.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule; round.radius = 0.35f + size * 0.6f; round.height = 2f;
                round.carving = true; round.carveOnlyStationary = true; round.carvingTimeToStationary = 0.4f;
            }
            float power = forever ? 1f : Mathf.Clamp01((life - age) / (life * 0.45f));
            if (power <= 0f) { Destroy(gameObject, 0.1f); return; }
            glow.intensity = (9f + size * 9f) * power * (0.72f + 0.5f * Mathf.PerlinNoise(Time.time * 9f, size * 3f));
            sound.volume = 0.6f * power;
            if (Time.time > next)
            {
                next = Time.time + 0.05f / Mathf.Clamp(size * 0.5f, 0.6f, 2f);
                Vector2 o = Random.insideUnitCircle * size * 0.6f;
                float tall = (1f - o.magnitude / (size * 0.75f)) * power;
                Fx.Burst(transform.position + new Vector3(o.x, 0.12f + size * 0.22f, o.y), Vector3.up, new Color(1f, 1f, 1f, 0.9f), 1, 0.7f + size * 0.6f, Mathf.Max(0.45f, size * (0.55f + 0.6f * tall)) * 1.6f, 0.75f, -0.22f, Fx.Lib.flame, 12f, 0.75f);
            }
            if (Time.time > nextSmoke)
            {
                nextSmoke = Time.time + 0.16f;
                Fx.Burst(transform.position + Vector3.up * size * 1.1f, Vector3.up, new Color(1f, 1f, 1f, 0.55f * power), 1, 1.6f + size * 0.4f, size * 0.95f, 5f, -0.08f, Fx.Lib.heavySmoke, 14f, 2.8f);
                if (Random.value < 0.4f) Fx.Burst(transform.position + Vector3.up * size * 0.4f, Vector3.up, new Color(1f, 0.55f, 0.18f), 1, 3f, 0.03f, 1.4f, -0.15f, null, 30f);
            }
        }
    }
}
