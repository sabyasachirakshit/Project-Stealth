using System.Linq;
using UnityEngine;

namespace ProjectStealth
{
    /// The bunker is only drawn while you can see it: when you are down there, or beside a manhole.
    public class UnderGround : MonoBehaviour
    {
        public Renderer[] things;
        public Light[] lamps;
        public Transform[] ways;
        Renderer[] men;
        float[] reach;
        bool shown;
        float next;

        void Awake()
        {
            shown = true;
            next = 0f;
            men = null;
            reach = lamps.Select(l => l.range).ToArray();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.1f;
            var p = PlayerController.Instance;
            if (!p) return;
            Vector3 at = p.transform.position;
            bool see = at.y < -1f || ReflectionProbes.Busy;
            foreach (var w in ways) if (!see && (w.position - at).sqrMagnitude < 9f) see = true;
            if (see == shown) return;
            shown = see;
            if (men == null) men = GuardAI.All.Where(g => g.transform.position.y < -3f).SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToArray();
            foreach (var r in things) if (r) r.forceRenderingOff = !see;
            foreach (var r in men) if (r) r.forceRenderingOff = !see;
            for (int i = 0; i < lamps.Length; i++) if (lamps[i]) lamps[i].range = see ? reach[i] : 0.05f;
        }
    }
}
