#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    /// The clock. One minute of play is one hour: night, sunrise at 5, evening from 14, night again at 19.
    /// It moves the sun and moon, colours the sky and fog, and has the guards switch the lamps off and on.
    [DefaultExecutionOrder(940)]
    public class DayCycle : MonoBehaviour
    {
        public static DayCycle Instance { get; private set; }

        public Light sun;           // the moon at night
        public Volume look;
        public float startHour = 2f;
        [Tooltip("Real minutes for one hour in the game.")]
        public float minutesPerHour = 1f;

        /// 0 to 24.
        public float Hour { get; private set; }
        public float Night { get; private set; }
        public float Dusk { get; private set; }
        public float Day { get; private set; }
        public string Clock => Mathf.FloorToInt(Hour).ToString("00") + ":" + (Mathf.FloorToInt(Hour * 60f) % 60).ToString("00");
        public string Phase => Hour >= 19f || Hour < 5f ? "NIGHT" : Hour < 7f ? "SUNRISE" : Hour < 14f ? "DAY" : "EVENING";

        /// Moves the clock. Used by the self-test.
        [System.NonSerialized] public float shift;

        Quaternion moonTurn, lastLook;
        bool gliding;
        Color moonColour, nightSky, nightSide, nightGround, nightFog;
        float moonPower, nextPhoto, moonNormal, moonBias, storm;
        ColorAdjustments grade;
        LiftGammaGain bright;
        bool lampsOn, begun;
        int photo;
        static readonly float[] Photos = { 5.35f, 6.6f, 10f, 15.5f, 18f, 19.4f };
        static readonly int Mix = Shader.PropertyToID("_SkyMix"), Overcast = Shader.PropertyToID("_SkyOvercast");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; Shader.SetGlobalVector(Mix, Vector4.zero); Shader.SetGlobalVector(Overcast, Vector4.zero); Shader.SetGlobalFloat("_SkyFlash", 0f); Shader.SetGlobalFloat("_SkyStorm", 0f); }

        void Awake()
        {
            Instance = this;
            moonTurn = sun.transform.rotation;
            gliding = false;
            lastLook = Quaternion.identity;
            moonColour = sun.color;
            moonPower = sun.intensity;
            moonNormal = sun.shadowNormalBias;
            moonBias = sun.shadowBias;
            nightSky = RenderSettings.ambientSkyColor;
            nightSide = RenderSettings.ambientEquatorColor;
            nightGround = RenderSettings.ambientGroundColor;
            nightFog = RenderSettings.fogColor;
            if (look && look.profile.TryGet(out ColorAdjustments g)) grade = g;
            if (look && !look.profile.TryGet(out bright)) bright = look.profile.Add<LiftGammaGain>();
            lampsOn = true;
            begun = false;
            photo = 0;
            shift = 0f;
        }

        void OnDestroy()
        {
            VolumetricFogFeature.Daylight = 0f;
            VolumetricFogFeature.Sun = Vector4.zero;
            VolumetricFogFeature.SunFog = 1f;
            Shader.SetGlobalVector("_SunDisc", Vector4.zero);
            Shader.SetGlobalVector(Mix, Vector4.zero);
            Shader.SetGlobalVector(Overcast, Vector4.zero);
        }

        static float Ramp(float x, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        void Update()
        {
            float run = MissionManager.Instance ? MissionManager.Instance.Elapsed : 0f;
            Hour = Mathf.Repeat(startHour + run / 60f / minutesPerHour + shift, 24f);
            float h = Hour;

            Night = h < 12f ? 1f - Ramp(h, 4.5f, 5.5f) : Ramp(h, 18.3f, 19.3f);
            Dusk = h < 12f ? Ramp(h, 4.5f, 5.4f) * (1f - Ramp(h, 5.9f, 7.2f)) : Ramp(h, 13.8f, 16.8f) * (1f - Ramp(h, 18.5f, 19.4f));
            Day = Mathf.Clamp01(1f - Night - Dusk);
            float sum = Mathf.Max(0.001f, Night + Dusk + Day);
            Night /= sum; Dusk /= sum; Day /= sum;

            // One light for both: it goes dark for a moment while the sun takes over from the moon.
            bool up = h >= 5f && h < 19f;
            float power;
            if (up)
            {
                float k = (h - 5f) / 14f, high = Mathf.Max(3f, Mathf.Sin(k * Mathf.PI) * 48f);
                // Turning the sun every frame makes the edges of long shadows boil. So it waits, and catches up while you
                // look around quickly. If you stand still for long, it glides on once in a while.
                Quaternion turn = Quaternion.Euler(Mathf.Max(7f, high), Mathf.Lerp(-100f, 80f, k), 0f);
                float off = Quaternion.Angle(sun.transform.rotation, turn);
                var viewer = PlayerController.Instance;
                Quaternion look = viewer && viewer.cam ? viewer.cam.transform.rotation : Quaternion.identity;
                float swing = Quaternion.Angle(look, lastLook) / Mathf.Max(0.001f, Time.deltaTime);
                lastLook = look;
                if (off > 12f || off > 0.2f && swing > 110f) { sun.transform.rotation = turn; gliding = false; }
                else if (off > 2.2f) gliding = true;
                if (gliding)
                {
                    sun.transform.rotation = Quaternion.RotateTowards(sun.transform.rotation, turn, Time.deltaTime * 1.6f);
                    if (Quaternion.Angle(sun.transform.rotation, turn) < 0.05f) gliding = false;
                }
                sun.shadowStrength = Mathf.Lerp(0.70f, 0.90f, Mathf.InverseLerp(6f, 26f, high));
                sun.shadowNormalBias = Mathf.Lerp(1.7f, 0.9f, Mathf.InverseLerp(6f, 26f, high));
                sun.shadowBias = Mathf.Lerp(0.10f, 0.05f, Mathf.InverseLerp(6f, 26f, high));
                sun.color = Color.Lerp(new Color(1f, 0.52f, 0.26f), new Color(1f, 0.92f, 0.78f), Mathf.InverseLerp(4f, 34f, high));
                power = Mathf.Lerp(3.4f, 6.2f, Mathf.InverseLerp(5f, 30f, high)) * Ramp(h, 5f, 5.45f) * (1f - Ramp(h, 18.55f, 19f));
            }
            else
            {
                sun.transform.rotation = moonTurn;
                sun.shadowStrength = 0.88f;
                sun.shadowNormalBias = moonNormal;
                sun.shadowBias = moonBias;
                sun.color = moonColour;
                power = moonPower * (h < 12f ? 1f - Ramp(h, 4.6f, 5f) : Ramp(h, 19f, 19.4f));
            }

            Color Blend(Color n, Color e, Color d) => n * Night + e * Dusk + d * Day;
            RenderSettings.ambientSkyColor = Blend(nightSky, new Color(1.00f, 0.86f, 0.92f), new Color(1.30f, 1.50f, 1.80f));
            RenderSettings.ambientEquatorColor = Blend(nightSide, new Color(0.98f, 0.74f, 0.62f), new Color(1.08f, 1.16f, 1.24f));
            RenderSettings.ambientGroundColor = Blend(nightGround, new Color(0.50f, 0.40f, 0.35f), new Color(0.72f, 0.69f, 0.60f));
            RenderSettings.fogColor = Blend(nightFog, new Color(0.40f, 0.31f, 0.28f), new Color(0.56f, 0.62f, 0.67f));
            RenderSettings.reflectionIntensity = 0.7f + 0.2f * (1f - Night);
            if (grade)
            {
                grade.postExposure.Override(0.8f * Night + 0.52f * Dusk + 0.34f * Day);
                grade.saturation.Override(-12f * Night - 13f * Dusk - 8f * Day);
                // The gun's own camera grades the picture a second time, which turns white into grey. By day the sun needs real white.
                bright.gain.Override(new Vector4(1f, 1f, 1f, 0.10f * Dusk + 0.22f * Day));
            }
            float rain = Night + 0.45f * Dusk; // dry and clear by day
            if (Weather.Instance) Weather.Instance.SetDaylight(power, rain);
            else sun.intensity = power;
            VolumetricFogFeature.Daylight = 1f - Night;
            Vector3 toSun = -sun.transform.forward;
            float shine = up ? Mathf.Clamp01(power / 3f) : 0f;
            VolumetricFogFeature.Sun = new Vector4(toSun.x, toSun.y, toSun.z, shine * Mathf.Lerp(0.42f, 0.55f, Dusk));
            VolumetricFogFeature.SunColour = Color.Lerp(sun.color, new Color(1f, 0.62f, 0.32f), Dusk * 0.45f);
            VolumetricFogFeature.SunFog = Mathf.Lerp(0.16f, Mathf.Lerp(0.42f, 0.75f, Dusk), 1f - Night);
            Shader.SetGlobalVector("_SunDisc", new Vector4(toSun.x, toSun.y, toSun.z, shine));
            if (Weather.Instance) Weather.Instance.Sunny = up ? shine * (1f - 0.6f * storm) : 0f;
            Shader.SetGlobalColor("_SunDiscColor", sun.color);
            StealthLight.Daylight = 0.85f * Day + 0.5f * Dusk;
            float wet = Weather.Instance ? Weather.Instance.Fall : 0f;
            // While it rains the sky is closed: no stars, only dark clouds.
            storm = Mathf.MoveTowards(storm, Mathf.Clamp01(wet * 2.4f), Time.deltaTime * 0.12f);
            if (run < 1f) storm = Mathf.Clamp01(wet * 2.4f);
            Shader.SetGlobalFloat("_SkyStorm", storm);
            Shader.SetGlobalVector(Mix, new Vector4(Night, Dusk, Day, 1f));
            Color cloud = new Color(0.50f, 0.42f, 0.40f) * Dusk + new Color(0.60f, 0.65f, 0.70f) * Day;
            Shader.SetGlobalVector(Overcast, new Vector4(cloud.r, cloud.g, cloud.b, Mathf.Clamp01(wet * 0.7f)));

            if (!MissionManager.Playing) return;
            if (!begun) { begun = true; photo = 0; while (photo < Photos.Length && Photos[photo] < h) photo++; }
            if (photo < Photos.Length && h >= Photos[photo] && h < Photos[photo] + 1f)
            {
                photo++;
                foreach (var p in FindObjectsByType<ReflectionProbes>()) p.Refresh();
            }
            bool want = h >= 18.4f || h < 5.1f;
            if (want != lampsOn)
            {
                lampsOn = want;
                StartCoroutine(Lamps(want));
            }
        }

        /// A guard walks along the switches: lamp after lamp, not all at once.
        IEnumerator Lamps(bool on)
        {
            Hud.Message(on ? Clock + "  It is getting dark. The guards switch the lamps on" : Clock + "  Sunrise. The guards switch the lamps off");
            var eye = PlayerController.Instance.transform;
            foreach (var l in StealthLight.All.Where(s => s && s.outdoor).OrderBy(s => s.transform.position.x + s.transform.position.z * 0.4f).ToArray())
            {
                if (!l) continue;
                l.Switch(on);
                if (Vector3.Distance(l.transform.position, eye.position) < 30f) Sfx.Play("Switch", l.transform.position, 0.35f, 30f);
                yield return new WaitForSeconds(0.22f);
            }
        }
    }
}
