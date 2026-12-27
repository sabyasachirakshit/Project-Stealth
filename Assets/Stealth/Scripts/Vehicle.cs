using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// A truck or a jeep. A few bullets and it smokes, a few more and it burns, then the tank goes up.
    public class Vehicle : MonoBehaviour, IShootable
    {
        public float radius = 8f, damage = 380f;
        public int hitsToBurn = 5;
        public Material burnt;
        public Vector3 engine = new Vector3(0f, 1.1f, 1.3f);

        public bool Wrecked { get; private set; }
        int hits;
        bool burning;

        void Awake() { Wrecked = burning = false; hits = 0; }

        public void OnShot(Vector3 point)
        {
            if (Wrecked) return;
            hits++;
            if (hits == 2) StartCoroutine(Smoke());
            if (hits >= hitsToBurn && !burning) StartCoroutine(Burn(2.4f));
        }

        /// An explosion right beside it needs no fuse.
        public void Blast() { if (!Wrecked && !burning) StartCoroutine(Burn(Random.Range(0.35f, 0.8f))); }

        Vector3 Engine => transform.TransformPoint(engine);

        IEnumerator Smoke()
        {
            while (!Wrecked)
            {
                Fx.Burst(Engine, Vector3.up, burning ? new Color(0.5f, 0.5f, 0.5f, 0.8f) : new Color(1f, 1f, 1f, 0.35f), 1, 1.3f, 0.8f, 3f, -0.09f, Fx.Lib.heavySmoke, 14f, 2.6f);
                yield return new WaitForSeconds(burning ? 0.10f : 0.22f);
            }
        }

        IEnumerator Burn(float fuse)
        {
            burning = true;
            if (hits < 2) StartCoroutine(Smoke());
            Sfx.Play("Fire", Engine, 0.9f, 40f);
            for (float t = 0f; t < fuse; t += 0.09f)
            {
                Fx.Burst(Engine + Random.insideUnitSphere * 0.25f, Vector3.up, Color.white, 2, 1.4f, Mathf.Lerp(0.9f, 2.1f, t / fuse), 0.7f, -0.12f, Fx.Lib.fire, 25f, 1.7f);
                yield return new WaitForSeconds(0.09f);
            }
            Wrecked = true;
            Vector3 p = transform.position + Vector3.up * 0.9f;
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var m = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < m.Length; i++) m[i] = burnt;
                r.sharedMaterials = m;
            }
            Explosion.At(p, radius, damage);
            foreach (var (at, size) in new[] { (engine, 1.5f), (new Vector3(0f, 1.0f, -0.6f), 2.4f) })
            {
                var f = new GameObject("Vehicle fire").AddComponent<FireSpot>();
                f.transform.position = transform.TransformPoint(at);
                f.size = size;
                f.forever = true;
                f.transform.SetParent(transform, true);
            }
            // thrown up a little, and it comes down crooked
            Vector3 home = transform.position;
            Quaternion a = transform.rotation, b = a * Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(-7f, 7f), Random.Range(-5f, 5f));
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.75f)
            {
                transform.position = home + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.1f);
                transform.rotation = Quaternion.Slerp(a, b * Quaternion.Euler(Mathf.Sin(t * Mathf.PI) * -9f, 0f, Mathf.Sin(t * Mathf.PI) * 6f), t);
                yield return null;
            }
            transform.SetPositionAndRotation(home - Vector3.up * 0.06f, b);
            Sfx.Play("ImpactMetal", home, 1f, 60f);
        }
    }
}
