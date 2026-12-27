using UnityEngine;

namespace ProjectStealth
{
    public class FadeLight : MonoBehaviour
    {
        public float time = 0.5f;
        Light l;
        float start, t;

        void Awake() { l = GetComponent<Light>(); start = -1f; t = 0f; }

        void Update()
        {
            if (start < 0f) start = l.intensity;
            t += Time.deltaTime / time;
            l.intensity = start * (1f - t) * (1f - t);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
