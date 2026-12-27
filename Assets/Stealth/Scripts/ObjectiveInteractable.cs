using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// The three hands-on mission objectives.
    public class ObjectiveInteractable : Interactable
    {
        public ObjectiveId objective;
        public Renderer screen;
        public Material doneMaterial;

        [Header("Plant charge only")]
        public GameObject charge;
        public float fuse = 25f;
        public float blastRadius = 9f;
        public Renderer[] burnable;
        public Material burntMaterial;
        public Light fire;
        public AudioSource fireSound;

        bool used, placed;

        void Awake()
        {
            used = placed = false;
            if (charge) charge.SetActive(false);
            if (fire) fire.enabled = false;
        }

        public override bool Available => !used;

        public override void Use(PlayerController player)
        {
            if (charge)
            {
                // First the block goes on the pump, then you type the code from the paper.
                if (!placed) { placed = true; charge.SetActive(true); prompt = "Enter the code on the charge"; holdTime = 0f; Sfx.Play2D("PhoneDown", 0.7f); }
                BombScreen.Begin(this);
                return;
            }
            used = true;
            Sfx.Play2D("Confirm", 0.6f);
            if (screen && doneMaterial) screen.sharedMaterial = doneMaterial;

            switch (objective)
            {
                case ObjectiveId.Security:
                    AlarmSystem.Instance.ShutDown();
                    Hud.Message("Cameras and alarm are offline");
                    break;
                case ObjectiveId.Intel:
                    Hud.Message("Launch codes downloaded");
                    break;
            }
            MissionManager.Instance.Complete(objective);
        }

        /// The code was right and ACTIVATE was pressed.
        public void Arm()
        {
            if (used) return;
            used = true;
            Hud.Message("Charge armed: " + Mathf.RoundToInt(fuse) + " seconds. Get clear!");
            StartCoroutine(Countdown());
            if (objective != ObjectiveId.Launcher) MissionManager.Instance.Complete(objective); // the launcher counts when it is gone
        }

        IEnumerator Countdown()
        {
            float left = fuse;
            while (left > 0f)
            {
                float wait = left > 10f ? 1f : left > 4f ? 0.5f : 0.2f;
                Sfx.Play("Beep", charge.transform.position, 0.6f, 25f, 0f);
                yield return new WaitForSeconds(wait);
                left -= wait;
            }
            Explode();
        }

        void Explode()
        {
            Vector3 p = charge.transform.position;
            charge.SetActive(false);
            foreach (var r in burnable)
            {
                if (!r) continue;
                var m = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < m.Length; i++) m[i] = burntMaterial;
                r.sharedMaterials = m;
            }
            Explosion.At(p, blastRadius, 500f);
            if (objective == ObjectiveId.Launcher)
            {
                Hud.Message("The missile launcher is destroyed. The sky is safer now");
                MissionManager.Instance.Complete(objective);
                StartCoroutine(CookOff(p));
            }
            Fx.Burst(p + Vector3.up * 3f, Vector3.up, Color.white, 26, 11f, 8.5f, 2.6f, -0.14f, Fx.Lib.fire, 55f, 1.9f);
            Fx.Burst(p + Vector3.up * 5f, Vector3.up, new Color(1f, 1f, 1f, 0.9f), 22, 8f, 9f, 9f, -0.09f, Fx.Lib.heavySmoke, 30f, 2.8f);
            StartCoroutine(Burn(p));
        }

        /// The missiles on the truck go up one after the other.
        IEnumerator CookOff(Vector3 p)
        {
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(Random.Range(0.5f, 1.4f));
                Vector3 at = p + Vector3.up * (2.4f + i * 0.5f) + transform.right * Random.Range(-1.6f, 1.6f);
                Explosion.At(at, 5f, 160f);
                Fx.Burst(at, (Vector3.up + Random.insideUnitSphere * 0.6f).normalized, Color.white, 14, 16f, 1.6f, 1.2f, -0.05f, Fx.Lib.fire, 14f, 1.6f);
            }
        }

        IEnumerator Burn(Vector3 p)
        {
            if (fire) fire.enabled = true;
            if (fireSound) fireSound.Play();
            foreach (var (x, z, s) in new[] { (-3.6f, 2.6f, 2.4f), (0.4f, 3.4f, 3.2f), (3.8f, 2.4f, 2.6f), (0.2f, 0.4f, 1.5f) })
            {
                var f = new GameObject("Tank fire").AddComponent<FireSpot>();
                f.transform.position = p + new Vector3(x, -0.8f, z);
                f.size = s;
                f.forever = true;
                f.transform.SetParent(transform, true);
            }
            while (true)
            {
                if (fire) fire.intensity = 70f + 60f * Mathf.PerlinNoise(Time.time * 7f, 0f);
                if (Random.value < 0.02f) Fx.Burst(p + new Vector3(Random.Range(-4f, 4f), 2f, 2f), Vector3.up, Color.white, 6, 5f, 3.2f, 1.3f, -0.12f, Fx.Lib.fire, 30f, 1.8f); // a pocket of fuel goes up
                yield return new WaitForSeconds(0.08f);
            }
        }
    }
}
