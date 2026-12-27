using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// The commander's safe. First you find the number by ear, then the door swings open, then you take the launch key.
    public class SafeBox : Interactable
    {
        public Transform door, dial, key;
        public Light glow;
        bool open, moving, taken;

        void Awake() { open = moving = taken = false; if (glow) glow.enabled = false; prompt = "Crack the safe"; holdTime = 4f; }
        public override bool Available => !moving && !taken;
        public bool Open => open;

        float turning;
        void Update()
        {
            // the wheel turns while you hold the button
            if (open || !dial || !PlayerInteractor.Holding(this)) return;
            turning += Time.deltaTime;
            dial.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(turning * 2.2f) * 150f);
            if (Mathf.Repeat(turning, 0.28f) < Time.deltaTime) Sfx.Play("Casing", dial.position, 0.22f, 5f, 0.15f);
        }

        public override void Use(PlayerController player)
        {
            if (!open) { StartCoroutine(Swing()); return; }
            taken = true;
            Sfx.Play2D("Pickup", 0.7f);
            if (key) key.gameObject.SetActive(false);
            if (glow) glow.enabled = false;
            Hud.Message("You have the launch key. Without it they cannot fire by hand");
            MissionManager.Instance.Complete(ObjectiveId.Key);
        }

        IEnumerator Swing()
        {
            open = moving = true;
            Sfx.Play("Switch", transform.position, 0.8f, 10f);
            yield return new WaitForSeconds(0.25f);
            Sfx.Play("Shutter", transform.position, 0.25f, 12f, 0.1f);
            if (glow) glow.enabled = true;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f) { door.localRotation = Quaternion.Euler(0f, Mathf.SmoothStep(0f, 1f, t) * 118f, 0f); yield return null; }
            prompt = "Take the launch key"; holdTime = 0f;
            moving = false;
        }
    }
}
