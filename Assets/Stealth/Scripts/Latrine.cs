#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// A field toilet. Guards use it, and so can you, for hiding or for a surprise.
    public class Latrine : Interactable
    {
        public static readonly List<Latrine> All = new List<Latrine>();

        public Transform door, seat, front;
        public bool Open { get; private set; }
        [System.NonSerialized] public GuardAI user;
        float at;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); }

        protected override void OnEnable() { base.OnEnable(); All.Add(this); }
        protected override void OnDisable() { base.OnDisable(); All.Remove(this); }
        void Awake() { Open = false; at = 0f; user = null; }

        public override bool Available { get { prompt = Open ? "Close the toilet door" : "Open the toilet door"; return true; } }
        public override void Use(PlayerController player) { Set(!Open); Noise.Emit(transform.position, 4f); }

        public void Set(bool open)
        {
            if (Open == open) return;
            Open = open;
            Sfx.Play("Switch", transform.position, 0.35f, 14f, 0.15f);
        }

        void Update()
        {
            float want = Open ? 1f : 0f;
            if (Mathf.Approximately(at, want)) return;
            at = Mathf.MoveTowards(at, want, Time.deltaTime / 0.5f);
            door.localRotation = Quaternion.Euler(0f, 105f * Mathf.SmoothStep(0f, 1f, at), 0f);
        }
    }
}
