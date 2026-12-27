#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Sounds, sparks, tracers and flashes are reused instead of being created and thrown away with every shot.
    public class EffectsPool : MonoBehaviour
    {
        static EffectsPool instance;

        const int MaxVoices = 48;
        readonly List<AudioSource> voices = new List<AudioSource>();
        int nextVoice;

        class Brief { public GameObject go; public Transform follow; public Vector3 at; public Quaternion turn; public float until; }
        readonly List<Brief> lines = new List<Brief>(), flashes = new List<Brief>();
        readonly Dictionary<(int, bool, int, int), ParticleSystem> systems = new Dictionary<(int, bool, int, int), ParticleSystem>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { instance = null; jobs.Clear(); }

        static EffectsPool I => instance ? instance : instance = new GameObject("Effects pool").AddComponent<EffectsPool>();

        // ---------------------------------------------------------------- sound

        /// A free voice, or the one that has played longest.
        public static AudioSource Voice()
        {
            var p = I;
            for (int i = 0; i < p.voices.Count; i++)
            {
                var v = p.voices[(p.nextVoice + i) % p.voices.Count];
                if (v.isPlaying) continue;
                p.nextVoice = (p.nextVoice + i + 1) % p.voices.Count;
                return v;
            }
            if (p.voices.Count < MaxVoices)
            {
                var go = new GameObject("Voice");
                go.transform.SetParent(p.transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                p.voices.Add(s);
                return s;
            }
            var old = p.voices[p.nextVoice];
            p.nextVoice = (p.nextVoice + 1) % p.voices.Count;
            old.Stop();
            return old;
        }

        // ---------------------------------------------------------------- particles

        /// One particle system for every look; each burst only adds particles to it.
        public static ParticleSystem Particles(Material mat, bool stretch, float gravity, float grow)
        {
            var p = I;
            var key = (mat.GetHashCode(), stretch, Mathf.RoundToInt(gravity * 20f), Mathf.RoundToInt(grow * 10f));
            if (p.systems.TryGetValue(key, out var ps) && ps) return ps;

            var go = new GameObject("Particles " + mat.name);
            go.transform.SetParent(p.transform, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            if (grow != 1f)
            {
                var sol = ps.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, grow));
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.03f;
                r.lengthScale = 1.2f;
            }
            if (mat.shader.name == "Stealth/Fire")
                r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX });
            ps.Play();
            p.systems[key] = ps;
            return ps;
        }

        // ---------------------------------------------------------------- things that show for a blink

        static Brief Take(List<Brief> from, float time, System.Func<GameObject> make)
        {
            foreach (var b in from)
            {
                if (b.go.activeSelf) continue;
                b.until = Time.time + time;
                b.follow = null;
                b.go.SetActive(true);
                return b;
            }
            var n = new Brief { go = make(), until = Time.time + time };
            n.go.transform.SetParent(I.transform, false);
            from.Add(n);
            return n;
        }

        public static LineRenderer Line(Material mat, float time) => Take(I.lines, time, () =>
        {
            var go = new GameObject("Tracer");
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = mat;
            l.positionCount = 2;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }).go.GetComponent<LineRenderer>();

        public static Transform Flash(Mesh quad, Material mat, float time) => Take(I.flashes, time, () =>
        {
            var go = new GameObject("Flash");
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }).go.transform;

        /// Keeps a flash on the muzzle while the gun moves.
        public static void Follow(Transform flash, Transform muzzle)
        {
            foreach (var b in I.flashes)
            {
                if (b.go.transform != flash) continue;
                b.follow = muzzle;
                b.at = muzzle.InverseTransformPoint(flash.position);
                b.turn = Quaternion.Inverse(muzzle.rotation) * flash.rotation;
            }
        }

        static readonly Queue<System.Action> jobs = new Queue<System.Action>();

        /// Small jobs that may wait a frame or two, so one shot never makes the picture stutter.
        public static void Later(System.Action job) { if (I && jobs.Count < 400) jobs.Enqueue(job); }

        void Update() { for (int i = 0; i < 4 && jobs.Count > 0; i++) jobs.Dequeue()(); }

        void LateUpdate()
        {
            foreach (var b in lines) if (b.go.activeSelf && Time.time > b.until) b.go.SetActive(false);
            foreach (var b in flashes)
            {
                if (!b.go.activeSelf) continue;
                if (Time.time > b.until || !b.follow) b.go.SetActive(false);
                else b.go.transform.SetPositionAndRotation(b.follow.TransformPoint(b.at), b.follow.rotation * b.turn);
            }
        }
    }
}
