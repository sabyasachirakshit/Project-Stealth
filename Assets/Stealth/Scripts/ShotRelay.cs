using UnityEngine;

namespace ProjectStealth
{
    /// Passes a bullet on to something else that can be shot.
    public class ShotRelay : MonoBehaviour, IShootable
    {
        public MonoBehaviour target;
        public void OnShot(Vector3 point) { (target as IShootable)?.OnShot(point); }
    }
}
