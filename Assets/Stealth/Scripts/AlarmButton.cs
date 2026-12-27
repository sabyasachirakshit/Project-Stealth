#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// The switch at the foot of an alarm tower. Red: ready, a guard can press it. Green: switched off. Dark: shot to pieces.
    /// A guard who sees a green lamp knows that somebody was here.
    public class AlarmButton : Interactable, IShootable
    {
        public static readonly List<AlarmButton> Buttons = new List<AlarmButton>();

        [Tooltip("Where a guard stands to press it.")]
        public Transform stand;
        public Transform knob;
        public Renderer[] lamps;
        public Material red, green, dark;
        public Light glow, beacon;

        /// Can no longer raise the alarm.
        public bool Broken => state != State.Ready;
        public bool Green => state == State.Off;

        enum State { Ready, Off, Wrecked }
        State state;
        float pressed, look;
        readonly HashSet<GuardAI> saw = new HashSet<GuardAI>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetList() { Buttons.Clear(); }

        protected override void OnEnable() { base.OnEnable(); Buttons.Add(this); }
        protected override void OnDisable() { base.OnDisable(); Buttons.Remove(this); }

        void Awake() { state = State.Ready; pressed = look = 0f; saw.Clear(); Show(red, new Color(1f, 0.10f, 0.05f), 2.2f); }

        public override bool Available => state == State.Ready;

        void Show(Material m, Color c, float power)
        {
            foreach (var l in lamps) if (l) l.sharedMaterial = m;
            foreach (var l in new[] { glow, beacon })
            {
                if (!l) continue;
                l.color = c;
                l.enabled = power > 0f;
                l.intensity = l == beacon ? 14f : power;
            }
        }

        public override void Use(PlayerController player)
        {
            Sfx.Play("Switch", transform.position, 0.6f, 10f);
            SwitchOff();
            AlarmSystem.Instance.ButtonDown(false);
        }

        /// Quietly, and the lamp turns green.
        public void SwitchOff()
        {
            if (state != State.Ready) return;
            state = State.Off;
            Show(green, new Color(0.10f, 1f, 0.25f), 1.5f);
        }

        /// Bullets and explosions wreck it. Loud, but nobody wonders about a green lamp.
        public void OnShot(Vector3 point)
        {
            if (state == State.Wrecked) return;
            bool was = state == State.Ready;
            state = State.Wrecked;
            Show(dark, Color.black, 0f);
            Sfx.Play("Glass", transform.position, 0.8f, 30f);
            Sfx.Play("PowerDown", transform.position, 0.6f, 35f);
            Fx.Burst(transform.position, -transform.forward, new Color(1f, 0.8f, 0.35f), 60, 5f, 0.03f, 0.9f, 1f, null, 70f, 1f, true);
            Fx.Burst(transform.position, Vector3.up, new Color(1f, 1f, 1f, 0.7f), 8, 1f, 0.7f, 3.5f, -0.06f, Fx.Lib.heavySmoke, 25f, 2.4f);
            Noise.Emit(transform.position, 13f);
            if (was) AlarmSystem.Instance.ButtonDown(true);
        }

        public void Press(Vector3 at)
        {
            if (Broken) return;
            pressed = 1f;
            Sfx.Play("Switch", transform.position, 0.9f, 40f);
            AlarmSystem.Instance.Raise(at);
        }

        void Update()
        {
            if (beacon && state != State.Wrecked) beacon.intensity = 17f * (0.25f + 0.75f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * (AlarmSystem.Instance && AlarmSystem.Instance.Active ? 7f : 1.6f))), 4f));
            if (knob && pressed > 0f)
            {
                pressed = Mathf.MoveTowards(pressed, 0f, Time.deltaTime * 2.5f);
                knob.localScale = new Vector3(1f, 1f, 1f - 0.45f * pressed);
            }
            if (state != State.Off || Time.time < look || !MissionManager.Playing) return;
            look = Time.time + 0.5f;
            foreach (var g in GuardAI.All)
            {
                if (g.State != GuardState.Patrol || g.paused || g.seated || saw.Contains(g)) continue;
                Vector3 to = transform.position - g.eye.position;
                if (to.magnitude > 30f || Vector3.Angle(g.transform.forward, new Vector3(to.x, 0f, to.z)) > g.viewHalfAngle) continue;
                if (Physics.Linecast(g.eye.position, transform.position - transform.forward * 0.3f + Vector3.up * 0.2f, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                saw.Add(g);
                if (Squad.Instance) Squad.Instance.Say(g, "The alarm lamp is green? Somebody switched it off. Look around!");
                if (g.holdPosition) g.StayWary(120f); else g.Alert(stand.position);
                foreach (var o in GuardAI.All)
                    if (o != g && Vector3.Distance(o.transform.position, g.transform.position) < 28f) { saw.Add(o); o.StayWary(120f); if (!o.holdPosition && !o.seated) o.CheckOn(stand.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * 9f); }
                break;
            }
        }
    }
}
