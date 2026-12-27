using UnityEngine;

namespace ProjectStealth
{
    public enum Temper { Steady, Bold, Careful, Rookie }

    /// What makes one guard different from the next. Set per guard in the Inspector, or drawn at random.
    [System.Serializable]
    public class GuardMind
    {
        public Temper temper = Temper.Steady;
        [Range(0f, 1f), Tooltip("0 = clumsy, 1 = expert. Changes reaction, aim and how long he keeps looking.")]
        public float skill = 0.5f;

        public float Reaction => Mathf.Lerp(1.35f, 0.75f, skill) * (temper == Temper.Rookie ? 1.25f : 1f);
        public float Error => Mathf.Lerp(1.35f, 0.8f, skill) * (temper == Temper.Rookie ? 1.2f : 1f);
        /// Seconds he waits behind cover between bursts.
        public float Hide => temper == Temper.Bold ? 0.9f : temper == Temper.Careful ? 2.3f : temper == Temper.Rookie ? 2.8f : 1.5f;
        /// Bullets close by scare him this much.
        public float Nerves => temper == Temper.Bold ? 0.55f : temper == Temper.Careful ? 1.1f : temper == Temper.Rookie ? 1.6f : 0.85f;
        /// Below this share of health he falls back.
        public float RunsAt => temper == Temper.Bold ? 0f : temper == Temper.Careful ? 0.5f : temper == Temper.Rookie ? 0.65f : 0.35f;
        public float SearchTime => Mathf.Lerp(85f, 130f, skill);
        /// How close he likes to fight, against his normal range.
        public float Distance => temper == Temper.Bold ? 0.65f : temper == Temper.Careful ? 1.2f : 1f;
    }

    /// What a guard remembers about you. Fades with time.
    public class GuardMemory
    {
        public Vector3 position, velocity;
        public float at = -999f;       // when
        public bool sure;              // seen with his own eyes, not guessed or told
        float strength;

        public void Clear() { at = -999f; strength = 0f; sure = false; velocity = Vector3.zero; }

        public void Saw(Vector3 p, Vector3 v) { position = p; velocity = v; at = Time.time; strength = 1f; sure = true; }

        /// Heard, told or guessed. Never replaces something he saw a moment ago.
        public void Heard(Vector3 p, float trust)
        {
            if (Certainty > trust && Age < 3f) return;
            position = p; velocity = Vector3.zero; at = Time.time; strength = trust; sure = false;
        }

        public float Age => Time.time - at;
        public float Certainty => strength * Mathf.Exp(-Age / 45f);
        /// Where you probably went in the first moments after he lost you.
        public Vector3 Likely => position + velocity * Mathf.Min(Age, 1.6f);
        /// How far you could have got since then.
        public float Spread => Mathf.Clamp(5f + Age * 0.55f, 5f, 36f);
    }

    /// Eyes. Checked a few times a second, more often when you are close, and never knows more than it can see.
    public class GuardSenses
    {
        static readonly Vector3[] probes = new Vector3[5];

        readonly GuardAI me;
        float next, rate;

        public GuardSenses(GuardAI me) { this.me = me; next = 0f; }

        /// 0 = can't see you. Otherwise how fast he notices, per second.
        public float Look()
        {
            if (Time.time < next) return rate;
            var p = PlayerController.Instance;
            float d = p ? Vector3.Distance(p.transform.position, me.transform.position) : 999f;
            next = Time.time + (me.State == GuardState.Combat ? 0.06f : d < 40f ? 0.09f : 0.24f) * Random.Range(0.85f, 1.15f);
            rate = Rate(p);
            return rate;
        }

        float Rate(PlayerController p)
        {
            if (!p || p.Dead) return 0f;
            bool combat = me.State == GuardState.Combat, alert = combat || me.State == GuardState.Search;
            Vector3 eye = me.eye.position, to = p.ChestPosition - eye;
            float dist = to.magnitude;
            float range = combat ? me.viewRange * 1.7f : Mathf.Max(p.Prone ? 3f : 6f, me.viewRange * p.Visibility * (alert ? 1.4f : me.Wary ? 1.12f : 1f));
            bool scope = me.type == GuardType.Sniper && me.holdPosition;
            // Through the glass he sees you from the other side of the base by day. At night only light gives you away.
            if (scope) range = Mathf.Lerp(p.Prone ? 14f : 30f, 172f, Mathf.Pow(Mathf.Clamp01(p.Visibility), 1.5f)) * (combat ? 1.35f : alert ? 1.15f : 1f);
            range *= GameSettings.GuardSight;
            if (dist > range) return 0f;

            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float limit = scope && !combat ? 40f : combat ? 100f : alert ? me.viewHalfAngle + 25f : me.viewHalfAngle;
            float angle = Vector3.Angle(me.transform.forward, flat);
            if (angle > limit) return 0f;

            // Several points, so a head and gun showing in a window still count.
            Vector3 side = Vector3.Cross(Vector3.up, flat).normalized * 0.22f;
            Vector3 head = p.HeadPosition;
            probes[0] = head;
            probes[1] = p.ChestPosition;
            probes[2] = head - Vector3.up * 0.28f + side;
            probes[3] = head - Vector3.up * 0.28f - side;
            probes[4] = p.GunPosition;
            int visible = 0;
            for (int i = 0; i < 5; i++)
                if (!Physics.Linecast(eye, probes[i], Layers.World, QueryTriggerInteraction.Ignore)
                    // a gun or shoulder that pokes through the wall you lean on does not give you away
                    && (i < 2 || !Physics.Linecast(head, probes[i], Layers.World, QueryTriggerInteraction.Ignore))) visible++;
            if (visible == 0) return 0f;

            float r = Mathf.Lerp(0.35f, 3.2f, 1f - dist / range) * Mathf.Lerp(0.45f, 1f, (visible - 1) / 3f);
            if (angle > 35f) r *= 0.6f; // edge of vision
            if (scope && !combat) return Mathf.Lerp(0.30f, 0.95f, 1f - dist / range) * (alert ? 1.7f : 1f) * (p.PlanarSpeed < 0.3f ? 0.75f : 1f) * GameSettings.SniperEyes; // seconds, not moments: watch the meter
            return alert ? r * 2.8f : me.Wary ? r * 1.35f : r;
        }
    }
}
