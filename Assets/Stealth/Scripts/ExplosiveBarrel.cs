using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// Red fuel barrel. One bullet sets it off, and nearby barrels follow.
    public class ExplosiveBarrel : MonoBehaviour, IShootable
    {
        public float radius = 6.5f;
        public float damage = 320f;
        bool lit;

        void Awake() { lit = false; }

        public void OnShot(Vector3 point)
        {
            if (lit) return;
            lit = true;
            StartCoroutine(Blow(point));
        }

        IEnumerator Blow(Vector3 point)
        {
            Fx.Burst(point, Vector3.up, new Color(1f, 0.6f, 0.2f), 20, 4f, 0.1f, 0.4f, 0.4f, null, 30f, 1f, true);
            yield return new WaitForSeconds(Random.Range(0.12f, 0.4f));
            Vector3 p = transform.position + Vector3.up * 0.5f;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            Explosion.At(p, radius, damage);
            Destroy(gameObject, 0.1f);
        }
    }
}
