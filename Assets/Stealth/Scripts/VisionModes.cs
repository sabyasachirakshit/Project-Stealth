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
            if (Shown == Vision.Night) grade.postExposure.Override(1.75f + flicker * 2.6f);
            else if (Shown == Vision.Thermal) grade.postExposure.Override(1.6f + flicker);
        }

        void Apply(Vision v)
        {
            Shown = v;
            dark = Dark;
            flicker = 1f;
            volume.enabled = v != Vision.Normal && !(v == Vision.Binoculars && !dark);
            infrared.enabled = v == Vision.Night;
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
