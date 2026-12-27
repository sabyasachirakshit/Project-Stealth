#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    /// You fly with one bullet: out of the barrel, over the base, into whoever it was meant for. The world almost stands still.
    public class BulletCam : MonoBehaviour
    {
        static BulletCam me;
        public static bool On { get; private set; }
        /// How far along, 0 to 1. For the self-test.
        public static float Share { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { me = null; On = false; Share = 0f; }
        public static void Forget() { Reset(); }

        const float Muzzle = 0.55f, Flight = 1.55f, After = 1.15f;
        Camera eye;
        Transform bullet;
        LineRenderer trail, shock;
        Vector3 from, last;
        Func<Vector3> goal;
        Action land;
        bool atYou, landed;
        float t, after, side, step;
        PlayerController player;

        /// goal: where it will hit, asked every frame. land: the hit itself.
        public static void Follow(Vector3 from, Func<Vector3> goal, Action land, bool atYou)
        {
            if (On) { land(); return; }
            if (!me) { me = new GameObject("Bullet camera").AddComponent<BulletCam>(); me.Make(); }
            me.Go(from, goal, land, atYou);
        }

        void Make()
        {
            eye = new GameObject("Eye").AddComponent<Camera>();
            eye.transform.SetParent(transform, false);
            eye.nearClipPlane = 0.015f; eye.farClipPlane = 1100f; eye.depth = 6; eye.enabled = false;
            eye.cullingMask = ~(1 << Layers.FirstPerson);
            var e = eye.GetUniversalAdditionalCameraData(); e.renderPostProcessing = true; e.stopNaN = true; e.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // a jacketed bullet, turned on a lathe
            (float z, float r)[] shape = { (-0.020f, 0f), (-0.020f, 0.0034f), (-0.014f, 0.0042f), (0.002f, 0.0042f), (0.010f, 0.0036f), (0.017f, 0.0022f), (0.0215f, 0.0008f), (0.022f, 0f) };
            const int S = 28;
            var v = new System.Collections.Generic.List<Vector3>(); var tri = new System.Collections.Generic.List<int>();
            for (int k = 0; k < shape.Length; k++) for (int i = 0; i < S; i++) { float a = i * Mathf.PI * 2f / S; v.Add(new Vector3(Mathf.Cos(a) * shape[k].r, Mathf.Sin(a) * shape[k].r, shape[k].z)); }
            for (int k = 0; k < shape.Length - 1; k++) for (int i = 0; i < S; i++) { int p = k * S + i, q = k * S + (i + 1) % S; tri.AddRange(new[] { p, q, p + S, q, q + S, p + S }); }
            var m = new Mesh { name = "Bullet" }; m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            bullet = new GameObject("Bullet").transform; bullet.SetParent(transform, false);
            bullet.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
            var r = bullet.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = Fx.Lib.brass; r.shadowCastingMode = ShadowCastingMode.Off;
            bullet.localScale = Vector3.one * 1.9f; // a little larger than life, or nobody would see it
            LineRenderer Line(string n, float a, float b)
            {
                var l = new GameObject(n).AddComponent<LineRenderer>();
                l.transform.SetParent(transform, false); l.sharedMaterial = Fx.Lib.particle; l.positionCount = 2; l.startWidth = a; l.endWidth = b; l.shadowCastingMode = ShadowCastingMode.Off;
                return l;
            }
            trail = Line("Trail", 0.010f, 0.055f); shock = Line("Air", 0.003f, 0.003f);
            gameObject.SetActive(false);
        }

        void OnDestroy() { if (On) Restore(); if (bullet) Destroy(bullet.GetComponent<MeshFilter>().sharedMesh); }

        void Go(Vector3 a, Func<Vector3> g, Action l, bool you)
        {
            from = a; goal = g; land = l; atYou = you; landed = false; t = after = 0f; side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            last = goal();
            player = PlayerController.Instance;
            step = Time.fixedDeltaTime / Mathf.Max(0.01f, Time.timeScale);
            On = true; Share = 0f;
            gameObject.SetActive(true);
            bullet.gameObject.SetActive(true); trail.enabled = shock.enabled = true;
            player.cam.enabled = player.weaponCamera.enabled = false;
            eye.enabled = true;
            PlanarReflection.Viewer = eye;
            Sfx.Play2D("SlowIn", 0.6f, 0f);
            Place();
        }

        void Update()
        {
            if (!On) return;
            if (MissionManager.Instance && MissionManager.Instance.State == MissionState.Paused) return;
            if (!MissionManager.Running) { Restore(); return; }
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!landed)
            {
                Time.timeScale = 0.035f; Time.fixedDeltaTime = step * 0.035f;
                float before = t;
                t += dt;
                if (before < Muzzle && t >= Muzzle) Sfx.Play2D("BulletFly", 0.7f, 0.04f);
                if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) t = Muzzle + Flight;
                if (t >= Muzzle + Flight)
                {
                    landed = true;
                    bullet.gameObject.SetActive(false); trail.enabled = shock.enabled = false;
                    if (atYou) { Restore(); land(); return; }
                    Physics.SyncTransforms();
                    land();
                }
            }
            else
            {
                after += dt;
                float slow = Mathf.Lerp(0.16f, 0.5f, after / After);
                Time.timeScale = slow; Time.fixedDeltaTime = step * slow;
                if (after >= After || !MissionManager.Playing) { Restore(); return; }
            }
        }

        void LateUpdate() { if (On) Place(); }

        /// Where the bullet is: it leaves slowly enough to be seen, crosses the distance, and takes its time again at the end.
        float Way(float far)
        {
            float first = Mathf.Min(1.1f, far * 0.2f), end = Mathf.Min(2.6f, far * 0.3f);
            if (t < Muzzle) return first * Mathf.Pow(t / Muzzle, 1.7f);
            float k = (t - Muzzle) / Flight;
            if (k < 0.62f) { float s = k / 0.62f; return Mathf.Lerp(first, far - end, s * s * (3f - 2f * s)); }
            return Mathf.Lerp(far - end, far, (k - 0.62f) / 0.38f);
        }

        void Place()
        {
            if (!landed) last = goal();
            Vector3 d = last - from; float far = Mathf.Max(0.5f, d.magnitude); d /= far;
            float at = landed ? far : Way(far);
            Vector3 b = from + d * at, x = Vector3.Cross(Vector3.up, d).normalized * side, u = Vector3.Cross(d, x * side).normalized; if (u.y < 0f) u = -u;
            Share = Mathf.Clamp01(t / (Muzzle + Flight));
            bullet.SetPositionAndRotation(b, Quaternion.LookRotation(d) * Quaternion.Euler(0f, 0f, Time.unscaledTime * 1400f));
            float tail = Mathf.Min(at, 3.2f);
            trail.SetPosition(0, b - d * 0.05f); trail.SetPosition(1, b - d * (0.05f + tail));
            trail.startColor = new Color(1f, 1f, 1f, 0.42f); trail.endColor = new Color(1f, 1f, 1f, 0f);
            shock.SetPosition(0, b + d * 0.035f); shock.SetPosition(1, b - d * 0.6f);
            shock.startColor = new Color(1f, 1f, 1f, 0.5f); shock.endColor = new Color(1f, 1f, 1f, 0f);

            // three shots that melt into each other: beside the barrel, behind the bullet, beside the target
            float k = Mathf.SmoothStep(0f, 1f, (t - Muzzle * 0.75f) / 0.55f), e = Mathf.SmoothStep(0f, 1f, (t - Muzzle - Flight * 0.60f) / (Flight * 0.36f));
            Vector3 c0 = b + d * 0.26f + x * 0.24f + u * 0.05f, l0 = b - d * 0.05f;
            Vector3 c1 = b - d * 0.36f + x * 0.07f + u * 0.075f, l1 = b + d * 1.6f;
            Vector3 c2 = atYou ? b - d * 0.42f + x * 0.10f + u * 0.06f : last - d * 1.15f + x * 0.62f + u * 0.12f, l2 = atYou ? last : Vector3.Lerp(b, last, 0.55f);
            Vector3 c = Vector3.Lerp(Vector3.Lerp(c0, c1, k), c2, e), l = Vector3.Lerp(Vector3.Lerp(l0, l1, k), l2, e);
            if (landed) c += (-d * 0.35f + x * 0.12f) * Mathf.SmoothStep(0f, 1f, after / After);
            // never inside a wall
            Vector3 off = c - b;
            if (off.magnitude > 0.02f && Physics.SphereCast(b - d * 0.02f, 0.03f, off.normalized, out RaycastHit h, off.magnitude, Layers.World, QueryTriggerInteraction.Ignore)) c = b + off.normalized * Mathf.Max(0.06f, h.distance - 0.03f);
            eye.transform.SetPositionAndRotation(c, Quaternion.LookRotation(l - c));
            eye.fieldOfView = Mathf.Lerp(Mathf.Lerp(42f, 66f, k), atYou ? 40f : 46f, e);
        }

        void Restore()
        {
            On = false;
            Time.timeScale = 1f; Time.fixedDeltaTime = step > 0f ? step : 0.02f;
            if (eye) eye.enabled = false;
            PlanarReflection.Viewer = null;
            if (player) { player.cam.enabled = player.weaponCamera.enabled = true; }
            if (this && gameObject) gameObject.SetActive(false);
            Sfx.Play2D("SlowOut", 0.45f, 0f);
        }
    }
}
