using UnityEngine;

namespace ProjectStealth
{
    /// Put on a fence so the player knows whether it can be climbed. Razor wire on top means no.
    public class ClimbFence : MonoBehaviour
    {
        public bool razor;
        public float height = 2.9f, foot;
    }
}
