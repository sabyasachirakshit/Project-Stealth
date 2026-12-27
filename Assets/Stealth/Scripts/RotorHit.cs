using UnityEngine;

namespace ProjectStealth
{
    /// The circle the blades fly through. A bullet in there does real harm.
    public class RotorHit : MonoBehaviour, IShootable
    {
        public ExtractionHeli heli;
        public void OnShot(Vector3 point) { if (heli) heli.HitBlades(point); }
    }
}
