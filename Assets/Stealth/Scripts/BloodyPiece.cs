using UnityEngine;

namespace ProjectStealth
{
    /// A part of somebody: leaves marks where it lands, then lies still.
    public class BloodyPiece : MonoBehaviour
    {
        int marks;
        float age;

        void OnCollisionEnter(Collision c)
        {
            if (marks >= 3 || c.gameObject.layer != 0 || c.relativeVelocity.magnitude < 1.5f) return;
            marks++;
            var p = c.GetContact(0);
            Fx.Stain(p.point + p.normal * 0.15f, -p.normal, 0.5f, Random.Range(0.3f, 0.8f));
            if (marks == 1) Sfx.Play("Squish", p.point, 0.35f, 12f, 0.15f);
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age < 6f) return;
            if (TryGetComponent<Rigidbody>(out var b)) b.isKinematic = true;
            foreach (var c in GetComponents<Collider>()) c.enabled = false;
            enabled = false;
        }
    }
}
