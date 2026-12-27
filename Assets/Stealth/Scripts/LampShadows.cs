using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Lamps only cast shadows near you. Nobody sees the shadow of a door 80 m away, but the graphics card draws it.
    public class LampShadows : MonoBehaviour
    {
        public Light[] lamps = new Light[0];
        [Tooltip("Shadows come on inside this distance, and go off a little beyond it.")]
        public float distance = 38f;

        readonly List<int> on = new List<int>();
        int next;

        void OnEnable()
        {
            var eye = PlayerController.Instance;
            if (!eye) return;
            for (int i = 0; i < lamps.Length; i++) Check(i, eye.transform.position, 1f);
        }

        void Start() { OnEnable(); }

        void Update()
        {
            Transform eye = PlanarReflection.Viewer ? PlanarReflection.Viewer.transform : PlayerController.Instance ? PlayerController.Instance.transform : null;
            if (!eye || lamps.Length == 0) return;
            // A few lamps each frame is enough.
            for (int k = 0; k < 6; k++) { next = (next + 1) % lamps.Length; Check(next, eye.position, lamps[next] && lamps[next].shadows != LightShadows.None ? 1.15f : 1f); }
        }

        void Check(int i, Vector3 eye, float slack)
        {
            Light l = lamps[i];
            if (!l) return;
            float d = Vector3.Distance(l.transform.position, eye), limit = distance * slack * GameSettings.ShadowReach;
            l.shadows = d < limit ? LightShadows.Soft : LightShadows.None;
        }
    }
}
