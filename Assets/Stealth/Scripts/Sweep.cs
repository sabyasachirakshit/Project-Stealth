using UnityEngine;

namespace ProjectStealth
{
    /// Spins continuously, or swings back and forth when arc is above zero.
    public class Sweep : MonoBehaviour
    {
        public Vector3 axis = Vector3.up;
        public float speed = 20f;
        public float arc = 0f;

        Quaternion start;

        void Awake() { start = transform.localRotation; }

        void Update()
        {
            if (arc > 0f)
                transform.localRotation = Quaternion.AngleAxis(Mathf.Sin(Time.time * speed * Mathf.Deg2Rad) * arc, axis) * start;
            else
                transform.Rotate(axis, speed * Time.deltaTime, Space.Self);
        }
    }
}
