#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// A window without glass, big enough to climb through. Stands on the floor line, in the middle of the wall; z points out.
    public class WindowOpening : MonoBehaviour
    {
        public static readonly List<WindowOpening> All = new List<WindowOpening>();
        public float width = 1.6f, sill = 1.1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// Is there room to come down on the other side? low = only when crouched.
        public bool Landing(float along, float side, out Vector3 spot, out bool low)
        {
            float half = width * 0.5f - 0.32f;
            foreach (float deep in new[] { 0.85f, 1.15f, 1.5f, 0.6f })
                foreach (float x in new[] { along, 0f, half, -half })
                {
                    Vector3 p = transform.TransformPoint(new Vector3(Mathf.Clamp(x, -half, half), 0f, side * deep));
                    if (!Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out RaycastHit floor, 2.4f, Layers.Solid, QueryTriggerInteraction.Ignore) || floor.point.y > p.y + 0.3f) continue;
                    p.y = floor.point.y + 0.04f;
                    if (Physics.CheckCapsule(p + Vector3.up * 0.36f, p + Vector3.up * 0.75f, 0.29f, Layers.Solid, QueryTriggerInteraction.Ignore)) continue;
                    spot = p;
                    low = Physics.CheckCapsule(p + Vector3.up * 0.36f, p + Vector3.up * 1.5f, 0.29f, Layers.Solid, QueryTriggerInteraction.Ignore);
                    return true;
                }
            spot = default; low = false;
            return false;
        }
    }
}
