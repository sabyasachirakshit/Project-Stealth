#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;

namespace ProjectStealth
{
    /// Your knife, after a guard has knocked it out of your hand. No more knife work until you pick it up again.
    public class ThrownKnife : Interactable
    {
        /// The knife that lies somewhere, if any.
        public static ThrownKnife Lying { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Lying = null; }

        Light glow;
        Rigidbody body;
        Vector3 home;
        bool clanged;

        public static void Throw(Transform model, Vector3 from, Vector3 velocity)
        {
            var go = Instantiate(model.gameObject, from, Random.rotation);
            go.name = "Your knife";
            go.transform.localScale = model.lossyScale;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Ragdoll;
            go.SetActive(true);
            var c = go.AddComponent<BoxCollider>();
            c.size = new Vector3(0.05f, 0.04f, 0.30f);
            var b = go.AddComponent<Rigidbody>();
            b.mass = 0.5f;
            b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            b.angularDamping = 1.2f;
            b.linearVelocity = velocity;
            b.angularVelocity = Random.onUnitSphere * 22f;
            var k = go.AddComponent<ThrownKnife>();
            k.prompt = "Pick up your knife";
            k.body = b;
            k.home = PlayerController.Instance.transform.position;
            Lying = k;
        }

        void Start()
        {
            glow = new GameObject("Glint").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.type = LightType.Point;
            glow.color = new Color(0.75f, 0.92f, 1f);
            glow.range = 0.9f;
        }

        void Update()
        {
            glow.transform.position = transform.position + Vector3.up * 0.25f;
            glow.intensity = 0.05f + 0.035f * Mathf.Sin(Time.time * 4f);
            if (transform.position.y < home.y - 25f) { body.linearVelocity = Vector3.zero; transform.position = home + Vector3.up; } // never lost for good
        }

        void OnCollisionEnter(Collision c)
        {
            if (clanged || c.relativeVelocity.magnitude < 1f) return;
            clanged = true;
            Sfx.Play("Casing", transform.position, 0.9f, 25f, 0.2f);
            Sfx.Play("ImpactMetal", transform.position, 0.35f, 25f, 0.2f);
        }

        public override bool Available => body && body.linearVelocity.sqrMagnitude < 1.5f;

        public override void Use(PlayerController player)
        {
            player.GetComponent<PlayerTakedown>().TakeKnife();
            Sfx.Play2D("KnifeDraw", 0.6f);
            Hud.Message("You have your knife again");
            Lying = null;
            Destroy(gameObject);
        }
    }
}
