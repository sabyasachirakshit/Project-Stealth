using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    public enum Vision { Normal, Night, Thermal, Binoculars }

    /// Night vision, thermal and the tinted binocular view.
    public class VisionModes : MonoBehaviour
    {
        public Light infrared;

        public Vision Goggles { get; private set; }
        public Vision Shown { get; private set; }
        /// Heat picture inside the binoculars.
        [System.NonSerialized] public bool LensThermal;
        bool dark;
        /// By day the binoculars show the world as it is; at night they are green.
        static bool Dark => !DayCycle.Instance || DayCycle.Instance.Night > 0.5f;

        Volume volume;
        VolumeProfile profile;
        ChannelMixer mixer;
        ColorAdjustments grade;
        ShadowsMidtonesHighlights tones;
        FilmGrain grain;
        Bloom bloom;
        float flicker;

        void Awake()
        {
            Goggles = Shown = Vision.Normal;
            LensThermal = false;
            var go = new GameObject("Vision volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            mixer = profile.Add<ChannelMixer>();
            grade = profile.Add<ColorAdjustments>();
            tones = profile.Add<ShadowsMidtonesHighlights>();
            grain = profile.Add<FilmGrain>();
            bloom = profile.Add<Bloom>();
            volume.sharedProfile = profile;
            volume.enabled = false;
            infrared.enabled = false;
            flicker = 0f;
        }

        // Night vision has no lamp of its own: that looked like a torch. It takes the little light that is everywhere and makes
        // it stronger, the same amount near and far, so nothing glows in the middle.
        /// The old lamp, only to compare in the self-test.
        public static bool Lamp;
        public static float Gain = 0.75f;
        bool lifted;
        float nextLook, bright, glare;
        static readonly int Extra = Shader.PropertyToID("_EyeExtra");
        Color sky, side, ground;
        Camera eye;

        void OnEnable() { RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End; }
        void OnDisable() { Back(); RenderPipelineManager.beginCameraRendering -= Begin; RenderPipelineManager.endCameraRendering -= End; }

        void Begin(ScriptableRenderContext c, Camera which)
        {
            Back();
            if (Shown != Vision.Night || Lamp) return;
            if (!eye) { var p = GetComponent<PlayerController>(); eye = p ? p.cam : null; }
            if (which != eye) return;
            float k = Gain * Mathf.Lerp(1f, 2.4f, glare) * (DayCycle.Instance ? Mathf.Lerp(0.15f, 1f, DayCycle.Instance.Night) : 1f);
            sky = RenderSettings.ambientSkyColor; side = RenderSettings.ambientEquatorColor; ground = RenderSettings.ambientGroundColor;
            RenderSettings.ambientSkyColor = sky + new Color(k, k, k); RenderSettings.ambientEquatorColor = side + new Color(k, k, k) * 0.72f; RenderSettings.ambientGroundColor = ground + new Color(k, k, k) * 0.45f;
            Shader.SetGlobalFloat(Extra, k / (k + sky.g)); // puddles mirror the sky, and the sky did not get brighter
            lifted = true;
        }
        void End(ScriptableRenderContext c, Camera which) { if (which == eye) Back(); }
        void Back()
        {
            if (!lifted) return;
            lifted = false;
            Shader.SetGlobalFloat(Extra, 0f);
            RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = side; RenderSettings.ambientGroundColor = ground;
        }

        void OnDestroy() { if (profile) Destroy(profile); }

        public void Toggle(Vision v)
        {
            Goggles = Goggles == v ? Vision.Normal : v;
            Sfx.Play2D(Goggles == Vision.Normal ? "GogglesOff" : "Goggles", 0.5f);
        }

        /// Goggles up for a moment, without forgetting which ones were on.
        public void Lift() { if (Shown != Vision.Normal) Apply(Vision.Normal); }

        public void Tick(bool binoculars)
        {
            Vision want = binoculars ? LensThermal ? Vision.Thermal : Vision.Binoculars : Goggles;
            if (want != Shown || want == Vision.Binoculars && dark != Dark) Apply(want);
            flicker = Mathf.MoveTowards(flicker, 0f, Time.deltaTime * 2.2f);
            if (Shown == Vision.Night)
            {
                // the goggles turn themselves down where a lamp burns
                if (Time.time > nextLook) { nextLook = Time.time + 0.2f; Vector3 at = transform.position + Vector3.up * 1.5f; bright = Mathf.Max(StealthLight.LevelAt(at), StealthLight.LevelAt(at + transform.forward * 3f) * 0.8f); }
                glare = Mathf.Lerp(glare, Mathf.InverseLerp(0.12f, 0.75f, bright), 1f - Mathf.Exp(-4f * Time.deltaTime));
                grade.postExposure.Override((Lamp ? 1.75f : Mathf.Lerp(1.55f, 0.15f, glare)) + flicker * 2.6f);
                bloom.intensity.Override(Mathf.Lerp(1.2f, 0.25f, glare));
            }
            else if (Shown == Vision.Thermal) grade.postExposure.Override(1.6f + flicker);
        }

        void Apply(Vision v)
        {
            Shown = v;
            dark = Dark;
            flicker = 1f;
            volume.enabled = v != Vision.Normal && !(v == Vision.Binoculars && !dark);
            infrared.enabled = Lamp && v == Vision.Night;
            VolumetricFogFeature.Thin = v == Vision.Night ? 0.10f : v == Vision.Thermal ? 0.06f : v == Vision.Binoculars ? 0.35f : 1f; // goggles see through mist
            foreach (var g in GuardAI.All) if (g.body.heat) g.body.heat.enabled = v == Vision.Thermal;

            if (v == Vision.Night)
            {
                Mono(0.16f, 1.05f, 0.22f);
                grade.contrast.Override(12f);
                Tones(Vector4.one, Vector4.one, Vector4.one);
                Grain(0.75f);
                bloom.intensity.Override(1.6f);
                bloom.threshold.Override(0.8f);
            }
            else if (v == Vision.Thermal)
            {
                // Cold = deep blue, warm = orange to white.
                Mono(1f, 1f, 1f);
                grade.contrast.Override(28f);
                Tones(new Vector4(0.55f, 0.62f, 1.6f, 0f), new Vector4(1.0f, 0.72f, 1.05f, 0f), new Vector4(1.5f, 1.05f, 0.45f, 0f));
                Grain(0.35f);
                bloom.intensity.Override(0.5f);
                bloom.threshold.Override(1.1f);
            }
            else if (v == Vision.Binoculars)
            {
                Mono(0.34f, 1.0f, 0.42f);
                grade.contrast.Override(8f);
                grade.postExposure.Override(1.6f);
                Tones(Vector4.one, Vector4.one, Vector4.one);
                Grain(0.25f);
                bloom.intensity.Override(0.8f);
                bloom.threshold.Override(1f);
            }
        }

        /// Turns the picture to brightness only, tinted by r, g, b.
        void Mono(float r, float g, float b)
        {
            mixer.redOutRedIn.Override(30f * r); mixer.redOutGreenIn.Override(59f * r); mixer.redOutBlueIn.Override(22f * r);
            mixer.greenOutRedIn.Override(30f * g); mixer.greenOutGreenIn.Override(59f * g); mixer.greenOutBlueIn.Override(22f * g);
            mixer.blueOutRedIn.Override(30f * b); mixer.blueOutGreenIn.Override(59f * b); mixer.blueOutBlueIn.Override(22f * b);
        }

        void Tones(Vector4 s, Vector4 m, Vector4 h)
        {
            if (s == Vector4.one) s.w = 0f;
            if (m == Vector4.one) m.w = 0f;
            if (h == Vector4.one) h.w = 0f;
            tones.shadows.Override(s);
            tones.midtones.Override(m);
            tones.highlights.Override(h);
        }

        void Grain(float amount)
        {
            grain.type.Override(FilmGrainLookup.Medium4);
            grain.intensity.Override(amount);
            grain.response.Override(0.5f);
        }
    }
}
