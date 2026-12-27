#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// A lamp that reveals the player. Shoot it to create a dark spot.
    public class StealthLight : MonoBehaviour, IShootable
    {
        public static readonly List<StealthLight> All = new List<StealthLight>();

        public Light source, bounce;
        public Renderer bulb;
        public Material offMaterial;
        public float strength = 1.4f;
        [Tooltip("Lamp posts, wall lamps and searchlights: the guards switch these off in the daytime.")]
        public bool outdoor;

        /// Light from the sky, 0 at night. Set by DayCycle.
        public static float Daylight;
        static bool powerCut;
        bool shot;
        Material lit;

        public void Switch(bool on)
        {
            if (shot || powerCut || !source) return;
            if (!lit && bulb) lit = bulb.sharedMaterial;
            source.enabled = on;
            if (bounce) bounce.enabled = on;
            if (bulb && offMaterial) bulb.sharedMaterial = on ? lit : offMaterial;
        }


        public static void Forget() { powerCut = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); Daylight = 0f; powerCut = false; }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void OnShot(Vector3 point)
        {
            if (!source || shot) return;
            shot = true;
            source.enabled = false;
            if (bounce) bounce.enabled = false;
            if (bulb && offMaterial) bulb.sharedMaterial = offMaterial;
            Vector3 at = bulb ? bulb.bounds.center : transform.position;
            Sfx.Play("Glass", at, 0.9f, 45f);
            Fx.Burst(at, Vector3.down, new Color(1f, 0.85f, 0.5f), 26, 4f, 0.03f, 0.6f, 1f, null, 70f, 1f, true);
            Fx.Burst(at, Vector3.down, new Color(0.85f, 0.92f, 0.95f, 0.8f), 30, 2.2f, 0.022f, 1.4f, 1.3f, null, 80f);
            Fx.Burst(at, Vector3.up, new Color(0.8f, 0.8f, 0.8f, 0.25f), 4, 0.5f, 0.25f, 2.4f, -0.04f, Fx.Lib.smoke, 30f, 2.6f);
            StartCoroutine(Spark(at));
            Noise.Emit(point, 9f);
        }

        /// The bare wire still spits a few times.
        System.Collections.IEnumerator Spark(Vector3 at)
        {
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSeconds(Random.Range(0.25f, 1.6f));
                if (powerCut) yield break;
                Fx.Burst(at, Vector3.down, new Color(0.8f, 0.9f, 1f), 14, 3f, 0.016f, 0.5f, 1f, null, 60f, 1f, true);
                Sfx.Play("Casing", at, 0.3f, 16f, 0.3f);
            }
        }

        public bool Shot => shot;

        /// Every lamp goes out at once.
        public static void CutPower()
        {
            powerCut = true;
            foreach (var s in All)
            {
                if (s.source) s.source.enabled = false;
                if (s.bounce) s.bounce.enabled = false;
                if (s.bulb && s.offMaterial) s.bulb.sharedMaterial = s.offMaterial;
            }
        }

        /// 0 = pitch dark, 1 = fully lit.
        public static float LevelAt(Vector3 p)
        {
            float level = 0.08f; // moonlight
            if (Daylight > 0.01f) level += Daylight * (Physics.Raycast(p, Vector3.up, 25f, Layers.Solid, QueryTriggerInteraction.Ignore) ? 0.35f : 1f);
            for (int i = 0; i < All.Count; i++)
            {
                Light l = All[i].source;
                if (!l || !l.enabled) continue;
                Vector3 from = l.transform.position;
                Vector3 to = p - from;
                float d = to.magnitude;
                if (d > l.range) continue;
                if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, to) > l.spotAngle * 0.5f) continue;
                if (Physics.Linecast(from, p, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                level += (1f - d / l.range) * All[i].strength;
            }
            return Mathf.Clamp01(level);
        }
    }
}
