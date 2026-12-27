using UnityEngine;

namespace ProjectStealth
{
    /// Too close to a blast: a high tone in your ears and the world sounds far away.
    [RequireComponent(typeof(AudioListener))]
    public class EarRing : MonoBehaviour
    {
        AudioLowPassFilter low;
        float left, strength;

        public static void Hit(float amount)
        {
            var l = PlayerController.Instance ? PlayerController.Instance.GetComponentInChildren<AudioListener>() : null;
            if (!l || amount < 0.1f) return;
            var e = l.GetComponent<EarRing>(); if (!e) e = l.gameObject.AddComponent<EarRing>();
            e.left = Mathf.Max(e.left, 1.2f + 2.6f * amount);
            e.strength = Mathf.Clamp01(amount);
            Sfx.Play2D("EarRing", 0.30f * amount, 0f);
        }

        void Update()
        {
            if (left <= 0f) { if (low && low.enabled) low.enabled = false; return; }
            left -= Time.deltaTime;
            if (!low) low = gameObject.AddComponent<AudioLowPassFilter>();
            low.enabled = true;
            low.cutoffFrequency = Mathf.Lerp(20000f, Mathf.Lerp(6000f, 650f, strength), Mathf.Clamp01(left / 1.6f));
        }
    }
}
