using UnityEngine;

namespace ProjectStealth
{
    /// The lid over a way down. It swings open while you climb and falls shut behind you.
    public class Manhole : MonoBehaviour
    {
        public Transform lid;
        public Ladder ladder;
        PlayerClimb climb;
        float at;

        void Awake() { at = 0f; climb = null; }

        void Update()
        {
            var p = PlayerController.Instance;
            if (!p) return;
            if (!climb) climb = p.GetComponent<PlayerClimb>();
            Vector3 d = p.transform.position - transform.position;
            bool here = new Vector2(d.x, d.z).magnitude < 2.2f && d.y > -8.5f && d.y < 2f;
            float want = here && climb.Active ? 1f : 0f;
            if (Mathf.Approximately(at, want)) return;
            float before = at;
            at = Mathf.MoveTowards(at, want, Time.deltaTime / (want > 0f ? 0.45f : 0.6f));
            lid.localRotation = Quaternion.Euler(102f * Mathf.SmoothStep(0f, 1f, at), 0f, 0f);
            if (before == 0f) { Sfx.Play("CoverOpen", lid.position, 0.8f, 22f); Noise.Emit(transform.position, 5f); }
            if (at == 0f) Sfx.Play("ImpactMetal", lid.position, 0.5f, 24f);
        }
    }
}
