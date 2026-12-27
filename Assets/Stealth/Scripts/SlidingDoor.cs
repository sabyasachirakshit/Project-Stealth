#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;

namespace ProjectStealth
{
    /// A steel door on a rail, outside the wall. E slides it; guards open it for themselves and shut it behind them.
    public class SlidingDoor : Interactable
    {
        public Transform panel;
        [Tooltip("How far it moves, in the space of this object.")]
        public Vector3 travel;

        public bool Open { get; private set; }
        float at, look, shutIn;
        bool byGuard;
        Vector3 home;

        void Awake() { Open = byGuard = false; at = look = 0f; shutIn = 0f; home = panel.localPosition; }

        public override bool Available { get { prompt = Open ? "Close door" : "Open door"; return true; } }

        public override void Use(PlayerController player)
        {
            byGuard = false;
            Set(!Open);
            Noise.Emit(transform.position, 5f);
        }

        public void Set(bool open)
        {
            if (Open == open) return;
            Open = open;
            var s = Sfx.Play("Shutter", transform.position, 0.4f, 22f, 0f);
            if (s) s.pitch = 1.9f;
        }

        void Update()
        {
            float want = Open ? 1f : 0f;
            if (!Mathf.Approximately(at, want))
            {
                at = Mathf.MoveTowards(at, want, Time.deltaTime / 0.55f);
                panel.localPosition = home + travel * Mathf.SmoothStep(0f, 1f, at);
            }
            if (Time.time < look) return;
            look = Time.time + Random.Range(0.10f, 0.16f);
            float near = 99f;
            Vector3 p = transform.position;
            for (int i = 0; i < GuardAI.All.Count; i++)
            {
                var g = GuardAI.All[i];
                if (!g.Active || g.State == GuardState.Sleep || g.seated || g.holdPosition) continue;
                Vector3 to = g.transform.position - p;
                if (Mathf.Abs(to.y) > 2.2f) continue;
                near = Mathf.Min(near, new Vector2(to.x, to.z).magnitude);
            }
            if (near < 2.1f)
            {
                shutIn = Time.time + 1.6f;
                if (!Open) { byGuard = true; Set(true); }
                return;
            }
            if (!byGuard || !Open || near < 2.6f || Time.time < shutIn) return;
            var pl = PlayerController.Instance;
            if (pl && new Vector2(pl.transform.position.x - p.x, pl.transform.position.z - p.z).magnitude < 1.2f) return;
            byGuard = false;
            Set(false);
        }
    }
}
