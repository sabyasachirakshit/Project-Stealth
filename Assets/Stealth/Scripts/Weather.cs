#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectStealth
{
    /// Rain, splashes, its sound indoors and out, and far-off lightning.
    [DefaultExecutionOrder(950)]
    public class Weather : MonoBehaviour
    {
        public static Weather Instance { get; private set; }

        public Material streaks, splashes;
        [Tooltip("Height of the highest roof or ground, measured when the mission is built.")]
        public Texture2D roofs;
        public Vector4 roofArea;                 // x0, z0, width, depth
        [Range(0f, 1f)] public float amount = 1f;
        public Vector2 wind = new Vector2(1.3f, 0.5f);
        public int drops = 9000, crowns = 1600;
        public Light moon;
        [Tooltip("Lights only your gun and hands. Follows the moon, but goes out under a roof or in a shadow.")]
        public Light gunMoon;
        public float gunMoonStrength = 0.75f;
        /// How strongly the sun shines right now, 0..1. Set by DayCycle.
        [System.NonSerialized] public float Sunny;
        Light glint, shine;
        public AudioClip rainOutside, rainOnRoof, thunder;

        /// How hard it rains right now: the setting in the menu, and lighter in the daytime.
        public float Fall => amount * dayRain;
        float dayRain = 1f, sunPower = -1f;

        /// Set by DayCycle every frame.
        public void SetDaylight(float power, float rain)
        {
            dayRain = rain;
            baseMoon = power;
            if (sunPower < 0f) sunPower = Mathf.Max(0.01f, power);
            if (flash <= 0f && moon) moon.intensity = power;
            if (!gunMoon || !moon) return;
            gunMoon.color = moon.color;
            gunMoon.transform.rotation = moon.transform.rotation;
        }

        /// 1 under a roof, 0 in the open. Used for sound and for light on the gun.
        public float Sheltered { get; private set; }
        /// The same for your ears: where you are, not where the camera is that you look through.
        public float Covered { get; private set; }
        float coveredTarget;
        public float RainHeard { get; private set; }

        Mesh rainMesh, splashMesh;
        AudioSource outside, inside, rumble;
        float moonLight, shelterTarget, moonTarget, nextProbe, flashAt, flash, baseMoon, thunderAt;

        static readonly int Height = Shader.PropertyToID("_RainHeight"), Area = Shader.PropertyToID("_RainArea"), Wind = Shader.PropertyToID("_RainWind"), Amount = Shader.PropertyToID("_RainAmount");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        void Awake()
        {
            Instance = this;
            rainMesh = Quads(drops, 4);
            splashMesh = Quads(crowns, 9);
            outside = Source(rainOutside);
            inside = Source(rainOnRoof);
            rumble = Source(null);
            rumble.loop = false;
            rumble.volume = 1f;
            Sheltered = shelterTarget = 0f;
            moonLight = moonTarget = 1f;
            baseMoon = moon ? moon.intensity : 0f;
            flash = 0f;
            flashAt = Time.time + Random.Range(8f, 18f);
            thunderAt = float.MaxValue;
            Publish();
        }

        void OnDestroy()
        {
            if (rainMesh) Destroy(rainMesh);
            if (splashMesh) Destroy(splashMesh);
        }

        float thunderLoud = 0.7f;
        static readonly int SkyFlash = Shader.PropertyToID("_SkyFlash");

        /// Lightning somewhere behind the hills, more often than not where you are looking. Thunder follows by distance.
        public void Strike(float ahead = -1f)
        {
            var p = PlayerController.Instance;
            if (!p) return;
            float yaw = ahead >= 0f ? p.transform.eulerAngles.y + ahead : Random.value < 0.65f ? p.transform.eulerAngles.y + Random.Range(-38f, 38f) : Random.Range(0f, 360f);
            float far = Random.Range(210f, 430f);
            Vector3 at = p.transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * far;
            at.y = Physics.Raycast(at + Vector3.up * 400f, Vector3.down, out RaycastHit hit, 600f, Layers.World, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
            LightningBolt.Strike(at, Random.Range(190f, 270f));
            flash = 1f;
            thunderAt = Time.time + far / 340f;
            thunderLoud = Mathf.Lerp(1f, 0.55f, (far - 210f) / 220f);
        }

        /// Two small lights that only your gun and hands can see. They stand where the sun would mirror in the metal,
        /// so the highlight runs along the gun when you turn, like it does under a lamp.
        void Glint(PlayerController player)
        {
            if (!moon) return;
            if (!glint)
            {
                Light Make(string n)
                {
                    var l = new GameObject(n).AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None;
                    UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(l).renderingLayers = 2u;
                    return l;
                }
                glint = Make("Sun on your gun"); shine = Make("Sky on your gun");
            }
            float power = Sunny * (0.10f + 0.90f * moonLight);
            glint.enabled = shine.enabled = power > 0.01f;
            if (!glint.enabled) return;
            Transform c = player.cam.transform;
            Vector3 sun = -moon.transform.forward, grip = c.position + c.forward * 0.45f - c.up * 0.16f + c.right * 0.08f;
            // the mirror direction between you and the sun, never behind the gun
            Vector3 way = (sun * 1.05f + c.up * 0.85f + c.forward * 0.55f).normalized;
            glint.transform.position = grip + way * 0.95f;
            glint.color = Color.Lerp(moon.color, Color.white, 0.25f);
            glint.range = 4f;
            glint.intensity = 7.5f * power;
            shine.transform.position = grip + (c.up * 0.9f - c.right * 0.75f + sun * 0.4f).normalized * 0.8f;
            shine.color = new Color(0.80f, 0.90f, 1f);
            shine.range = 3f;
            shine.intensity = 2.1f * power;
        }

        /// Also called by the editor so the preview pictures have it.
        public void Publish()
        {
            if (roofs) Shader.SetGlobalTexture(Height, roofs);
            Shader.SetGlobalVector(Area, new Vector4(roofArea.x, roofArea.y, 1f / Mathf.Max(1f, roofArea.z), 1f / Mathf.Max(1f, roofArea.w)));
            Shader.SetGlobalVector(Wind, new Vector4(wind.x, 0f, wind.y, 0f));
            Shader.SetGlobalFloat(Amount, amount);
        }

        AudioSource Source(AudioClip clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.spatialBlend = 0f;
            s.volume = 0f;
            if (clip) s.Play();
            return s;
        }

        static Mesh Quads(int count, int seed)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var v = new Vector3[count * 4];
            Vector2[] uv = new Vector2[count * 4], rnd = new Vector2[count * 4];
            var t = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(R(), R(), R());
                var r = new Vector2(R(), R());
                for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; rnd[i * 4 + k] = r; uv[i * 4 + k] = new Vector2(k & 1, k >> 1); }
                int a = i * 4, b = i * 6;
                t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 1; t[b + 3] = a + 1; t[b + 4] = a + 2; t[b + 5] = a + 3;
            }
            var m = new Mesh { name = "Rain", indexFormat = IndexFormat.UInt32 };
            m.vertices = v; m.uv = uv; m.uv2 = rnd; m.triangles = t;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            return m;
        }

        void LateUpdate()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            float dt = Time.deltaTime;
            Shader.SetGlobalFloat(Amount, Fall);

            // Is there a roof above, and does the moon reach the gun?
            if (Time.time >= nextProbe)
            {
                nextProbe = Time.time + 0.12f;
                Vector3 eye = PlanarReflection.Viewer ? PlanarReflection.Viewer.transform.position : player.cam.transform.position;
                shelterTarget = Physics.Raycast(eye, Vector3.up, 30f, Layers.Solid, QueryTriggerInteraction.Ignore) ? 1f : 0f;
                Vector3 ears = player.transform.position + Vector3.up * 1.5f;
                coveredTarget = Physics.Raycast(ears, Vector3.up, 30f, Layers.Solid, QueryTriggerInteraction.Ignore) ? 1f : 0f;
                moonTarget = moon && !Physics.Raycast(eye, -moon.transform.forward, 120f, Layers.Solid, QueryTriggerInteraction.Ignore) ? 1f : 0f;
            }
            Sheltered = Mathf.MoveTowards(Sheltered, shelterTarget, dt * 1.6f);
            Covered = Mathf.MoveTowards(Covered, coveredTarget, dt * 1.6f);
            moonLight = Mathf.MoveTowards(moonLight, moonTarget, dt * 3.5f);
            if (gunMoon) gunMoon.intensity = gunMoonStrength * (sunPower > 0f ? baseMoon / sunPower : 1f) * (0.06f + 0.94f * moonLight) + flash * 2.5f * (1f - Sheltered);

            Glint(player);
            bool inRoom = MissionManager.Instance && MissionManager.Instance.State == MissionState.Cutscene;
            float deep = player.transform.position.y < -3f ? 0.12f : 1f; // hardly any rain is heard under the ground
            outside.volume = inRoom ? 0.03f : deep * Fall * Mathf.Lerp(0.50f, 0.13f, Covered);
            inside.volume = inRoom ? 0.09f : deep * Fall * Covered * 0.36f;
            RainHeard = outside.volume;

            // Lightning behind the hills, thunder a few seconds later.
            if (Fall > 0.3f && Time.time > flashAt)
            {
                flashAt = Time.time + Random.Range(9f, 26f) / Mathf.Clamp(Fall, 0.4f, 1f);
                Strike();
            }
            if (flash > 0f)
            {
                flash = Mathf.MoveTowards(flash, 0f, dt * 2.2f);
                float f = flash * flash * (0.55f + 0.45f * Mathf.PerlinNoise(Time.time * 34f, 0f));
                if (moon) moon.intensity = baseMoon + 2.9f * f;
                Shader.SetGlobalFloat(SkyFlash, f);
                if (flash <= 0f && moon) moon.intensity = baseMoon;
            }
            if (Time.time > thunderAt)
            {
                thunderAt = float.MaxValue;
                rumble.pitch = Random.Range(0.85f, 1.05f);
                {
                    // close: a crack that tears the air. Far: a long roll behind the hills.
                    var clip = Sfx.Get("Thunder" + (thunderLoud > 0.82f ? 1 : thunderLoud > 0.68f ? 2 : 3));
                    rumble.PlayOneShot(clip ? clip : thunder, Mathf.Lerp(0.75f, 1f, thunderLoud) * Mathf.Lerp(1f, 0.55f, Covered));
                }
            }

            if (Fall <= 0.01f) return;
            var where = new Bounds(player.transform.position, Vector3.one * 4000f);
            Graphics.RenderMesh(new RenderParams(streaks) { worldBounds = where, layer = 1, shadowCastingMode = ShadowCastingMode.Off }, rainMesh, 0, Matrix4x4.identity);
            Graphics.RenderMesh(new RenderParams(splashes) { worldBounds = where, layer = 1, shadowCastingMode = ShadowCastingMode.Off }, splashMesh, 0, Matrix4x4.identity);
        }
    }
}
