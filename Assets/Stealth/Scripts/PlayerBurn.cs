#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// Stand in a fire and you burn. It eats you slowly until you beat the flames out with E.
    [DefaultExecutionOrder(-25)]
    public class PlayerBurn : MonoBehaviour
    {
        /// 0 = not burning, 1 = ablaze.
        public static float Flames { get; private set; }
        public static bool Burning => Flames > 0f;

        PlayerController player;
        AudioSource sound;
        float next, sting, slap, inFire;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Flames = 0f; }
        public static void Forget() { Flames = 0f; }

        void Awake()
        {
            player = GetComponent<PlayerController>();
            Flames = inFire = 0f;
            sound = gameObject.AddComponent<AudioSource>();
            sound.clip = Sfx.Get("Fire");
            sound.loop = true;
            sound.spatialBlend = 0f;
            sound.volume = 0f;
        }

        void Update()
        {
            if (!MissionManager.Playing || player.Dead) { if (player.Dead) { Flames = 0f; sound.Stop(); } return; }
            float dt = Time.deltaTime;
            float heat = FireSpot.HeatAt(transform.position);
            inFire = heat > 0f ? inFire + dt : 0f;
            if (Flames <= 0f)
            {
                if (inFire < 0.25f) return;
                Flames = 0.45f;
                sting = 0f;
                sound.Play();
                Sfx.Play2D(Sfx.Any("PlayerHurt", 5), 0.8f);
                Hud.Message("You are on fire! Get out of it and hammer E");
            }
            Flames = Mathf.Clamp01(Flames + dt * (heat > 0f ? 0.55f : 0.05f));
            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame) Beat();
            if (Flames <= 0f) { Flames = 0f; sound.Stop(); Sfx.Play2D("Throw", 0.5f); Hud.Message("The flames are out"); return; }

            player.Burn(dt * Mathf.Lerp(3f, 7f, Flames) * GameSettings.GuardDamage);
            sound.volume = 0.25f + 0.6f * Flames;
            if ((sting -= dt) < 0f) { sting = Random.Range(1.5f, 2.4f); player.Shake(0.22f); Sfx.Play2D(Sfx.Any("PlayerHurt", 5), 0.5f, 0.08f); Noise.Emit(transform.position, 12f); }
            if ((next -= dt) > 0f) return;
            // flames licking up from your own clothes, at the edge of what you see
            next = 0.045f;
            Transform c = player.cam.transform;
            for (int i = 0; i < 2; i++)
            {
                float side = Random.Range(-1f, 1f);
                Vector3 at = c.position + c.forward * Random.Range(0.55f, 0.8f) + c.right * side * 0.62f - Vector3.up * (0.62f - 0.14f * Mathf.Abs(side));
                Fx.Burst(at + player.Velocity * 0.06f, Vector3.up, new Color(1f, 1f, 1f, 0.55f + 0.4f * Flames), 1, 0.7f, Mathf.Lerp(0.22f, 0.52f, Flames), 0.55f, -0.25f, Fx.Lib.flame, 14f, 0.7f);
            }
            if (Random.value < 0.35f) Fx.Burst(transform.position + Vector3.up * 1.2f, Vector3.up, new Color(1f, 1f, 1f, 0.35f), 1, 1.2f, 0.7f, 2.2f, -0.1f, Fx.Lib.heavySmoke, 20f, 2.4f);
        }

        /// One slap at the flames. Also used by the self-test.
        public void Beat()
        {
            if (Flames <= 0f) return;
            Flames = Mathf.Max(0f, Flames - 0.115f);
            Sfx.Play2D("Throw", 0.35f, 0.25f);
            player.Shake(0.12f);
        }
    }
}
