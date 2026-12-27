#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectStealth
{
    /// Photographs each room and yard once, so metal and wet floors mirror the place they are in.
    public class ReflectionProbes : MonoBehaviour
    {
        public ReflectionProbe[] probes;

        /// While the photographs are taken, everything has to be visible.
        public static bool Busy { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Busy = false; }

        void Start() { StartCoroutine(Take(0.2f)); }

        /// After the lights go out, everything has to be photographed again.
        public void Refresh() { StopAllCoroutines(); StartCoroutine(Take(0.3f)); }

        IEnumerator Take(float wait)
        {
            Busy = true;
            yield return new WaitForSecondsRealtime(wait);
            foreach (var p in probes)
            {
                p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                int id = p.RenderProbe();
                for (int i = 0; i < 20 && !p.IsFinishedRendering(id); i++) yield return null;
            }
            Busy = false;
        }
    }
}
