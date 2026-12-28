#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    public enum Difficulty { Easy, Normal, Hard, Veteran }
    public enum Graphics3D { Low, Medium, High, Ultra }

    /// Everything the options menu can change. Saved on this computer between sessions.
    public static class GameSettings
    {
        public static readonly (string name, Color colour)[] LaserColours =
        {
            ("Red", new Color(1f, 0.05f, 0.03f)), ("Green", new Color(0.08f, 1f, 0.12f)), ("Blue", new Color(0.08f, 0.25f, 1f)), ("Violet", new Color(0.55f, 0.10f, 1f)),
            ("Yellow", new Color(1f, 0.80f, 0.05f)), ("Cyan", new Color(0.05f, 0.90f, 1f)), ("Orange", new Color(1f, 0.36f, 0.03f)), ("Pink", new Color(1f, 0.12f, 0.55f)), ("White", new Color(0.9f, 0.95f, 1f))
        };

        public static int LaserColour, Rain = 10, Fog = 10;
        public static bool Laser = true;
        public static Language Language = Language.English;
        public static float Sensitivity = 1f, Volume = 1f;
        public static Difficulty Difficulty = Difficulty.Normal;
        public static Graphics3D Graphics = Graphics3D.High;
        public static event Action Changed;

        static float baseScale, baseShadows, baseLod;
        static UniversalRenderPipelineAsset asset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Load()
        {
            Changed = null;
            asset = null;
            LaserColour = Mathf.Clamp(PlayerPrefs.GetInt("stealth.laser", 0), 0, LaserColours.Length - 1);
            Language = (Language)Mathf.Clamp(PlayerPrefs.GetInt("stealth.language", 0), 0, 2);
            Laser = PlayerPrefs.GetInt("stealth.laserOn", 1) == 1;
            Rain = Mathf.Clamp(PlayerPrefs.GetInt("stealth.rain", 10), 0, 10);
            Fog = Mathf.Clamp(PlayerPrefs.GetInt("stealth.fog", 10), 0, 15);
            Sensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("stealth.mouse", 1f), 0.2f, 3f);
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat("stealth.volume", 1f));
            Difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt("stealth.difficulty", 1), 0, 3);
            Graphics = (Graphics3D)Mathf.Clamp(PlayerPrefs.GetInt("stealth.graphics", 2), 0, 3);
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("stealth.laser", LaserColour);
            PlayerPrefs.SetInt("stealth.laserOn", Laser ? 1 : 0);
            PlayerPrefs.SetInt("stealth.language", (int)Language);
            PlayerPrefs.SetInt("stealth.rain", Rain);
            PlayerPrefs.SetInt("stealth.fog", Fog);
            PlayerPrefs.SetFloat("stealth.mouse", Sensitivity);
            PlayerPrefs.SetFloat("stealth.volume", Volume);
            PlayerPrefs.SetInt("stealth.difficulty", (int)Difficulty);
            PlayerPrefs.SetInt("stealth.graphics", (int)Graphics);
            PlayerPrefs.Save();
            Apply();
        }

        /// Puts the settings to work. Values that live in project files are put back by Restore.
        public static void Apply()
        {
            if (!asset)
            {
                asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset) { baseScale = asset.renderScale; baseShadows = asset.shadowDistance; baseLod = QualitySettings.lodBias; }
            }
            if (!Application.isEditor) Application.targetFrameRate = 120; // the welcome screen need not heat the computer
            int g = (int)Graphics;
            if (asset)
            {
                asset.renderScale = new[] { 0.60f, 0.70f, 0.80f, 1f }[g];
                asset.shadowDistance = new[] { 45f, 70f, 95f, 120f }[g];
                QualitySettings.lodBias = new[] { 0.8f, 1.2f, 1.6f, 2.2f }[g];
            }
            VolumetricFogFeature.Strength = Fog / 10f;
            VolumetricFogFeature.Coarser = new[] { 2, 1, 0, 0 }[g];
            PlanarReflection.Allowed = g > 0;
            AudioListener.volume = Muted ? 0f : Volume;
            Loc.Use(Language);
            if (Weather.Instance) Weather.Instance.amount = Rain / 10f;
            Changed?.Invoke();
        }

        /// The self-test plays without a sound, so that nobody at the computer is disturbed.
        public static bool Muted;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Unmute() { Muted = false; }

        public static void Restore()
        {
            if (!asset) return;
            asset.renderScale = baseScale;
            asset.shadowDistance = baseShadows;
            QualitySettings.lodBias = baseLod;
            AudioListener.volume = 1f;
            asset = null;
        }

        /// How far from you lamps still cast shadows, against the normal distance.
        public static float ShadowReach => new[] { 0.45f, 0.75f, 1f, 1.7f }[(int)Graphics];

        // How much each difficulty changes the guards.
        static float Pick(float easy, float normal, float hard, float veteran) => Difficulty == Difficulty.Easy ? easy : Difficulty == Difficulty.Normal ? normal : Difficulty == Difficulty.Hard ? hard : veteran;
        public static float GuardDamage => Pick(0.6f, 1f, 1.25f, 1.6f);
        public static float GuardReaction => Pick(1.5f, 1f, 0.8f, 0.62f);
        public static float GuardError => Pick(1.5f, 1f, 0.85f, 0.7f);
        public static float GuardSight => Pick(0.82f, 1f, 1.1f, 1.2f);
        /// How many guards may shoot at the same moment.
        public static int GuardShooters => (int)Pick(2f, 3f, 4f, 5f);
        /// Hard and Veteran play by other rules: see GuardTough.
        public static bool Tough => Difficulty >= Difficulty.Hard;
        /// Share of a body shot that gets through on top of the armour. A shot in the head always kills.
        public static float GuardVest => Pick(1f, 1f, 0.70f, 0.55f);
        /// How fast the man in the tower makes up his mind, and how long he holds his breath.
        public static float SniperEyes => Pick(1f, 1f, 1.7f, 2.4f);
        public static float SniperAim => Pick(1.5f, 1.5f, 1.05f, 0.90f);
        /// Seconds a camera gives you, and how quickly it notices you.
        public static float CameraPatience => Pick(5f, 5f, 2f, 2f);
        public static float CameraEyes => Pick(1f, 1f, 1.7f, 2f);
        /// Veteran: they aim at your head. Four or five bullets and it is over.
        public static bool HeadHunters => Difficulty == Difficulty.Veteran;
        /// Grenades thrown at you: seconds between two of them, seconds you have once it lies there, how far off they land, how hard they hit.
        public static float BombPause => Pick(32f, 20f, 13f, 9f);
        public static float BombFuse => Pick(3.0f, 2.5f, 2.1f, 1.8f);
        public static float BombError => Pick(3.2f, 2.3f, 1.6f, 1.1f);
        public static float BombPower => Pick(140f, 180f, 230f, 260f);
        public static float GuardHearing => Pick(0.8f, 1f, 1.1f, 1.25f);
    }
}
