#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// A ladder used by the player, and by guards on their way to the alarm button.
    public class Ladder : MonoBehaviour
    {
        public static readonly List<Ladder> All = new List<Ladder>();
        public Transform bottom, top, exit;
        public string upText = "E  Climb ladder", downText = "E  Climb down";
        public bool around; // a manhole: you can go down from any side

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public Vector3 Facing => Vector3.ProjectOnPlane(exit.position - bottom.position, Vector3.up).normalized;
    }
}
