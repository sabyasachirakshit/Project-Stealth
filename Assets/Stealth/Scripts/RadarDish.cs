#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// The big radar of the second base. While it turns, no helicopter can come near.
    public class RadarDish : MonoBehaviour
    {
        public static RadarDish Instance { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        public Sweep dish;
        public Renderer[] lamps;
        public Light[] glows;
        public Material green;
        public AudioSource hum;
        public bool Off { get; private set; }

        void Awake() { Instance = this; Off = false; }

        public void SwitchOff()
        {
            if (Off) return;
            Off = true;
            StartCoroutine(Stop());
        }

        IEnumerator Stop()
        {
            Sfx.Play("PowerDown", transform.position, 1f, 90f);
            foreach (var r in lamps) if (r) r.sharedMaterial = green;
            foreach (var l in glows) if (l) l.color = new Color(0.2f, 1f, 0.4f);
            float fast = dish ? dish.speed : 0f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 5f)
            {
                if (dish) dish.speed = fast * (1f - t) * (1f - t);
                if (hum) { hum.pitch = 1f - 0.7f * t; hum.volume *= 1f - 0.4f * Time.deltaTime; }
                yield return null;
            }
            if (dish) dish.speed = 0f;
            if (hum) hum.Stop();
        }
    }
}
