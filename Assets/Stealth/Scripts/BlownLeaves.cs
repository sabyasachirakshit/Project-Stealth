using UnityEngine;

namespace ProjectStealth
{
    /// A few wet leaves carried past you by the wind. Stays with you, but only out in the open.
    public class BlownLeaves : MonoBehaviour
    {
        public ParticleSystem leaves;
        public float perSecond = 5f;

        void LateUpdate()
        {
            var p = PlayerController.Instance;
            var w = Weather.Instance;
            if (!p || !w || !leaves) return;
            // Released upwind, so they drift through the view.
            Vector3 wind = new Vector3(w.wind.x, 0f, w.wind.y);
            transform.position = p.transform.position + Vector3.up * 3.2f - wind.normalized * 9f;
            var e = leaves.emission;
            e.rateOverTime = w.Sheltered > 0.5f || GameSettings.Graphics == Graphics3D.Low ? 0f : perSecond;
        }
    }
}
