#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// Physics layers used by the game. MissionBuilder names them in the project settings.
    public static class Layers
    {
        public const int Player = 8;
        public const int Guard = 9;
        public const int SeeThrough = 10; // fences: block movement, not sight or bullets
        public const int Ragdoll = 11;    // bodies, thrown things and dropped guns

        public const int FirstPerson = 12; // your own arms and gun, drawn on top of the world

        public const int World = 1 << 0;
        public const int Solid = World | (1 << SeeThrough);
        public const int PlayerShot = World | (1 << Guard) | (1 << Ragdoll);
        public const int GuardShot = World | (1 << Player);
    }

    /// Anything a bullet can affect besides guards (lamps, cameras, explosive barrels).
    public interface IShootable
    {
        void OnShot(Vector3 point);
    }

    public static class Noise
    {
        /// Tells every living guard about a sound. Walls muffle it.
        public static void Emit(Vector3 position, float radius)
        {
            for (int i = 0; i < GuardAI.All.Count; i++) GuardAI.All[i].Hear(position, radius);
        }
    }

    /// Plays a sound by file name from Resources/Sounds.
    /// To use your own, put a clip with the same name in Assets/Stealth/Resources/CustomSounds.
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { cache.Clear(); }

        public static AudioClip Get(string name)
        {
            if (cache.TryGetValue(name, out var c) && c) return c;
            c = Resources.Load<AudioClip>("CustomSounds/" + name);
            if (!c) c = Resources.Load<AudioClip>("Sounds/" + name);
            cache[name] = c;
            return c;
        }

        /// Picks one of several numbered clips: Any("Step", 4) gives Step1 to Step4.
        public static string Any(string name, int count) => name + Random.Range(1, count + 1);

        public static AudioSource Play(string name, Vector3 pos, float volume = 1f, float maxDistance = 40f, float jitter = 0.06f)
        {
            var s = Make(name, volume, jitter);
            if (!s) return null;
            s.transform.position = pos;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1.5f;
            s.maxDistance = maxDistance;
            s.dopplerLevel = 0f;
            s.Play();
            return s;
        }

        public static AudioSource Play2D(string name, float volume = 1f, float jitter = 0.03f)
        {
            var s = Make(name, volume, jitter);
            if (!s) return null;
            s.spatialBlend = 0f;
            s.Play();
            return s;
        }

        static AudioSource Make(string name, float volume, float jitter)
        {
            var clip = Get(name);
            if (!clip) return null;
            var s = EffectsPool.Voice();
            s.clip = clip;
            s.volume = volume;
            s.pitch = 1f + Random.Range(-jitter, jitter);
            return s;
        }
    }

    public static class Fx
    {
        public static EffectsLibrary Lib;

        static readonly Queue<GameObject> decals = new Queue<GameObject>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { decals.Clear(); Lib = null; }

        public static void Burst(Vector3 pos, Vector3 dir, Color color, int count, float speed, float size, float life,
                                 float gravity = 1f, Material mat = null, float angle = 35f, float grow = 1f, bool stretch = false)
        {
            if (!Lib) return;
            var ps = EffectsPool.Particles(mat ? mat : Lib.particle, stretch, gravity, grow);
            Quaternion turn = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 way = turn * (Quaternion.Euler(r.y * angle, r.x * angle, 0f) * Vector3.forward);
                e.position = pos + turn * new Vector3(r.x, r.y, 0f) * 0.02f;
                e.velocity = way * Random.Range(speed * 0.3f, speed);
                e.startSize = Random.Range(size * 0.5f, size);
                e.startLifetime = Random.Range(life * 0.5f, life);
                e.rotation = Random.Range(0f, 360f);
                e.startColor = color;
                ps.Emit(e, 1);
            }
        }

        /// A thin stream of blood: drops spread over the time since the last frame, so it looks poured and not spat.
        public static void Stream(Vector3 at, Vector3 way, int drops, float speed, float dt)
        {
            if (!Lib) return;
            var ps = EffectsPool.Particles(Lib.particle, true, 1.5f, 1f);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < drops; i++)
            {
                float late = (i + Random.value) / drops * dt;
                Vector3 v = (way + Random.insideUnitSphere * 0.10f).normalized * speed * Random.Range(0.75f, 1.05f);
                e.position = at + v * late + Physics.gravity * (0.75f * late * late);
                e.velocity = v + Physics.gravity * 1.5f * late;
                e.startSize = Random.Range(0.009f, 0.022f);
                e.startLifetime = Random.Range(0.45f, 0.75f);
                e.startColor = new Color(0.34f, 0.007f, 0.007f, 0.95f);
                ps.Emit(e, 1);
            }
        }

        static Mesh casing;

        /// One empty shell. It bounces, rolls and stays.
        public static void Casing(Vector3 at, Vector3 speed, float size)
        {
            if (!Lib) return;
            if (!casing)
            {
                const int S = 9;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
                (float z, float r)[] ring = { (-0.012f, 0.0030f), (-0.012f, 0.0055f), (-0.0105f, 0.0055f), (-0.0102f, 0.0046f), (-0.0092f, 0.0050f), (0.012f, 0.0049f), (0.012f, 0.0040f), (0.002f, 0.0038f) };
                for (int k = 0; k < ring.Length; k++) for (int i = 0; i < S; i++) { float a = i * Mathf.PI * 2f / S; Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); v.Add(o * ring[k].r + Vector3.forward * ring[k].z); n.Add(k < 2 ? (o * 0.3f + Vector3.back).normalized : k == 7 ? -o : o); }
                for (int k = 0; k < ring.Length - 1; k++) for (int i = 0; i < S; i++) { int p = k * S + i, q = k * S + (i + 1) % S; t.AddRange(new[] { p, p + S, q, q, p + S, q + S }); }
                casing = new Mesh { name = "Empty shell" };
                casing.SetVertices(v); casing.SetNormals(n); casing.SetTriangles(t, 0); casing.RecalculateBounds();
            }
            var go = new GameObject("Empty shell") { layer = Layers.Ragdoll };
            go.transform.SetPositionAndRotation(at, Random.rotation);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = casing;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Lib.brass ? Lib.brass : Lib.white;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.renderingLayerMask = 1u;
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 2; c.radius = 0.0052f; c.height = 0.025f;
            var b = go.AddComponent<Rigidbody>();
            b.mass = 0.02f; b.linearVelocity = speed; b.angularVelocity = Random.insideUnitSphere * 40f; b.angularDamping = 1.2f;
            Litter.Keep(go, 13f);
        }

        /// A few drops of something else.
        public static void Drops(Vector3 at, Vector3 way, int drops, float speed, float dt, Color colour)
        {
            if (!Lib) return;
            var ps = EffectsPool.Particles(Lib.particle, true, 1f, 1f);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < drops; i++)
            {
                if (Random.value > dt * 14f) continue;
                Vector3 v = (way + Random.insideUnitSphere * 0.05f).normalized * speed * Random.Range(0.85f, 1.05f);
                e.position = at; e.velocity = v; e.startSize = Random.Range(0.006f, 0.013f); e.startLifetime = Random.Range(0.35f, 0.5f); e.startColor = colour;
                ps.Emit(e, 1);
            }
        }

        public static void Tracer(Vector3 from, Vector3 to, Color color)
        {
            if (!Lib) return;
            var line = EffectsPool.Line(Lib.particle, 0.05f);
            // A short streak somewhere along the path, not a laser beam.
            float len = Vector3.Distance(from, to), streak = Mathf.Min(len, Random.Range(6f, 14f)), at = Random.Range(Mathf.Min(2f, len * 0.3f), Mathf.Max(0f, len - streak));
            Vector3 dir = (to - from).normalized;
            line.SetPosition(0, from + dir * at);
            line.SetPosition(1, from + dir * Mathf.Min(len, at + streak));
            line.startWidth = 0.006f;
            line.endWidth = 0.02f;
            line.startColor = new Color(color.r, color.g, color.b, 0f);
            line.endColor = color;
        }

        public static void MuzzleFlash(Transform muzzle, float size)
        {
            if (!Lib) return;
            Transform go = EffectsPool.Flash(Lib.quad, Lib.flash, 0.04f);
            go.SetPositionAndRotation(muzzle.position + muzzle.forward * size * 0.35f, muzzle.rotation * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            go.localScale = Vector3.one * size;
            go.gameObject.layer = muzzle.gameObject.layer;
            EffectsPool.Follow(go, muzzle);
            Burst(muzzle.position, muzzle.forward, new Color(0.7f, 0.7f, 0.7f, 0.16f), 3, 1.6f, 0.22f, 0.7f, -0.05f, Lib.smoke, 12f, 2.4f);
        }

        static GameObject Quad(string name, Material mat, Vector3 pos, Quaternion rot, float size)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Lib.quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// A flat mark on a surface: bullet hole, blood splatter or pool.
        public static GameObject Decal(Material mat, Vector3 point, Vector3 normal, float size, Transform parent = null)
        {
            if (!Lib) return null;
            var go = Quad("Decal", mat, point + normal * Random.Range(0.006f, 0.014f), Quaternion.LookRotation(-normal), size);
            go.transform.Rotate(0f, 0f, Random.Range(0f, 360f), Space.Self);
            if (parent && parent.lossyScale == Vector3.one) go.transform.SetParent(parent, true);
            decals.Enqueue(go);
            if (decals.Count > 1500)
            {
                var old = decals.Dequeue();
                if (old) Object.Destroy(old);
            }
            return go;
        }

        static readonly Queue<GameObject> stains = new Queue<GameObject>();
        const int MostStains = 1400;

        static void Keep(GameObject go)
        {
            if (!go) return;
            stains.Enqueue(go);
            if (stains.Count <= MostStains) return;
            var old = stains.Dequeue();
            if (!old) return;
            Object.Destroy(old.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(old);
        }

        /// Takes the marks off something that is about to come apart.
        public static void Wipe(Bounds box)
        {
            box.Expand(0.06f);
            foreach (var q in new[] { decals, stains }) foreach (var go in q) if (go && go.activeSelf && box.Contains(go.transform.position)) go.SetActive(false);
        }

        /// One mark of blood on whatever is in that direction. It stays there.
        public static void Stain(Vector3 from, Vector3 way, float reach, float size)
        {
            if (!Lib) return;
            EffectsPool.Later(() =>
            {
                if (Surface.Ray(from, way, reach, out Vector3 at, out Vector3 normal, out Collider on)) Keep(Surface.Stamp(Lib.Splat(), at, normal, size, on));
            });
        }

        /// Spray from a wound: some in the air, and marks and drops on everything behind and below it.
        public static void Blood(Vector3 point, Vector3 shotDirection, float amount = 1f)
        {
            if (!Lib) return;
            Burst(point, -shotDirection, new Color(0.42f, 0.015f, 0.01f), (int)(12 * amount), 2.4f, 0.05f, 0.55f, 1.3f, null, 30f, 1f, true);
            Burst(point, shotDirection, new Color(0.45f, 0.015f, 0.01f), (int)(20 * amount), 4.5f, 0.055f, 0.6f, 1.2f, null, 18f, 1f, true);
            Burst(point, shotDirection, new Color(0.4f, 0.02f, 0.015f, 0.55f), (int)(4 * amount) + 1, 0.8f, 0.28f, 0.4f, 0.2f, Lib.smoke, 25f, 1.8f);
            float big = Mathf.Sqrt(Mathf.Clamp(amount, 0.1f, 2f));
            Stain(point, shotDirection, 3.6f, Random.Range(0.45f, 0.85f) * big);
            Stain(point + shotDirection * Random.Range(0.1f, 0.5f), Vector3.down, 3f, Random.Range(0.35f, 0.7f) * big);
            int drops = Mathf.RoundToInt(3f + 7f * Mathf.Min(amount, 1.6f));
            for (int i = 0; i < drops; i++)
                Stain(point, (shotDirection + Random.insideUnitSphere * 0.75f + Vector3.down * Random.Range(0f, 0.6f)).normalized, 4f, Random.Range(0.05f, 0.24f));
            for (int i = 0; i < 2; i++) Stain(point, (-shotDirection + Random.insideUnitSphere * 0.7f + Vector3.down * 0.5f).normalized, 2.5f, Random.Range(0.04f, 0.13f));
        }

        /// One splash of blood on whatever is in that direction.
        public static void Splatter(Vector3 from, Vector3 way, float reach, float size) => Stain(from, way, reach, size);

        /// A ring of puffs running outward along the floor.
        public static void Ring(Vector3 pos, float speed, Color color, int count, float size, float life, Material mat)
        {
            if (!Lib) return;
            var ps = EffectsPool.Particles(mat, false, 0f, 2.4f);
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float a = (i + Random.value) / count * Mathf.PI * 2f;
                Vector3 way = new Vector3(Mathf.Cos(a), Random.Range(0.02f, 0.14f), Mathf.Sin(a));
                e.position = pos + way * size * 0.4f;
                e.velocity = way * Random.Range(speed * 0.55f, speed);
                e.startSize = Random.Range(size * 0.6f, size);
                e.startLifetime = Random.Range(life * 0.6f, life);
                e.rotation = Random.Range(0f, 360f);
                e.startColor = color;
                ps.Emit(e, 1);
            }
        }

        /// Stones and scraps that fly, bounce and stay for a moment.
        public static void Rubble(Vector3 at, int count, float force)
        {
            for (int i = 0; i < count; i++) Chunk(Lib.lump, i % 3 == 0 ? new[] { Lib.rubble } : new[] { Lib.scorchSolid }, at + Random.insideUnitSphere * 0.4f, Random.rotation, Vector3.one * Random.Range(0.10f, 0.34f), (Random.onUnitSphere + Vector3.up * 1.3f) * Random.Range(force * 0.5f, force * 1.3f), Random.Range(5f, 9f));
        }

        /// One loose piece of something.
        public static Rigidbody Chunk(Mesh mesh, Material[] mats, Vector3 at, Quaternion turn, Vector3 scale, Vector3 velocity, float life)
        {
            if (!mesh) return null;
            var go = new GameObject("Piece") { layer = Layers.Ragdoll };
            go.transform.SetPositionAndRotation(at, turn);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.renderingLayerMask = 1u;
            var c = go.AddComponent<BoxCollider>();
            c.center = mesh.bounds.center;
            c.size = mesh.bounds.size * 0.75f;
            var b = go.AddComponent<Rigidbody>();
            b.mass = 0.6f;
            b.linearVelocity = velocity;
            b.angularVelocity = Random.insideUnitSphere * 14f;
            b.angularDamping = 0.8f;
            Litter.Keep(go, Mathf.Clamp(mesh.bounds.size.magnitude * Mathf.Max(scale.x, scale.y, scale.z) * 90f, 18f, 120f)); // nothing that falls down disappears
            return b;
        }

        public static void Impact(RaycastHit hit, Vector3 dir)
        {
            if (!Lib) return;
            bool metal = hit.collider.sharedMaterial && hit.collider.sharedMaterial.name.StartsWith("Metal");
            if (metal)
            {
                Burst(hit.point, hit.normal, new Color(1f, 0.75f, 0.35f), 14, 7f, 0.03f, 0.3f, 1f, null, 45f, 1f, true);
                Sfx.Play("ImpactMetal", hit.point, 0.4f, 30f, 0.15f);
            }
            else
            {
                Burst(hit.point, hit.normal, new Color(0.45f, 0.42f, 0.36f), 9, 3f, 0.05f, 0.45f);
                Sfx.Play("ImpactDirt", hit.point, 0.4f, 25f, 0.15f);
            }
            Burst(hit.point, hit.normal, new Color(0.55f, 0.52f, 0.46f, 0.35f), 4, 1.2f, 0.35f, 0.8f, -0.02f, Lib.smoke, 20f, 2f);
            if (hit.collider is TerrainCollider) return;
            Vector3 back = hit.point - dir * 0.08f;
            EffectsPool.Later(() =>
            {
                if (!Surface.Ray(back, dir, 2.5f, out Vector3 at, out Vector3 normal, out Collider on)) return;
                var go = Surface.Stamp(Lib.bulletHole, at, normal, 0.16f, on, 0.006f);
                if (!go) return;
                decals.Enqueue(go);
                if (decals.Count > 1500) { var old = decals.Dequeue(); if (old) Object.Destroy(old); }
            });
        }
    }

    public static class Explosion
    {
        static readonly RaycastHit[] between = new RaycastHit[12];

        /// Nothing solid between the two points. Things that break do not count.
        static bool Open(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float far = d.magnitude;
            if (far < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(a, d / far, between, far, Layers.World, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (!between[i].collider.GetComponentInParent<Breakable>()) return false;
            return true;
        }

        public static void At(Vector3 p, float radius, float damage, bool byPlayer = true)
        {
            var lib = Fx.Lib;
            Sfx.Play("Explosion", p, 1f, 190f, 0.08f);
            bool ground = Physics.Raycast(p + Vector3.up, Vector3.down, out RaycastHit g, 4f, Layers.World, QueryTriggerInteraction.Ignore);
            float r = radius;
            // white-hot flash, then a ball of burning gas that rolls upward and turns into smoke
            Fx.Burst(p, Vector3.up, new Color(1f, 0.85f, 0.6f), 4, 1f, r * 1.5f, 0.13f, 0f, lib.flash, 80f, 1.3f);
            Fx.Burst(p, Vector3.up, Color.white, 22, r * 1.05f, r * 0.62f, 1.25f, -0.10f, lib.fire, 88f, 1.9f);
            Fx.Burst(p + Vector3.up * r * 0.15f, Vector3.up, Color.white, 12, r * 0.95f, r * 0.72f, 2.1f, -0.16f, lib.fire, 24f, 1.9f);
            Fx.Burst(p + Vector3.up * r * 0.2f, Vector3.up, new Color(1f, 1f, 1f, 0.9f), 20, r * 0.75f, r * 0.75f, 6.5f, -0.09f, lib.heavySmoke, 34f, 2.8f);
            if (ground)
            {
                // the blast wave throws dirt and spray outward along the floor
                Fx.Ring(g.point + Vector3.up * 0.25f, r * 1.7f, new Color(2.2f, 2.0f, 1.7f, 0.55f), 26, r * 0.42f, 1.5f, lib.heavySmoke);
                Fx.Burst(g.point, Vector3.up, new Color(0.09f, 0.075f, 0.06f), 46, r * 1.9f, 0.10f, 1.9f, 1.4f, null, 42f);
                Fx.Decal(lib.scorch, g.point, g.normal, radius * 0.9f);
                // walls close by are burnt too
                for (int i = 0; i < 8; i++)
                {
                    Vector3 way = Quaternion.Euler(-12f, i * 45f, 0f) * Vector3.forward;
                    if (!Physics.Raycast(p + Vector3.up * 0.4f, way, out RaycastHit side, radius * 0.55f, Layers.World, QueryTriggerInteraction.Ignore) || side.collider is TerrainCollider || side.collider.GetComponentInParent<Breakable>()) continue;
                    Vector3 from = p + Vector3.up * 0.4f;
                    EffectsPool.Later(() => { if (Surface.Ray(from, way, radius, out Vector3 at, out Vector3 normal, out Collider on)) Surface.Stamp(lib.scorch, at, normal, Mathf.Lerp(3.2f, 1.2f, side.distance / (radius * 0.55f)), on, 0.008f); });
                }
                Fx.Rubble(g.point + Vector3.up * 0.3f, 9, r);
                if (r > 5f) FireSpot.Light(g.point, r * 0.30f, Random.Range(16f, 24f));
            }
            Fx.Burst(p, Vector3.up, new Color(1f, 0.66f, 0.25f), 70, r * 3f, 0.07f, 1.2f, 1.1f, null, 80f, 1f, true);

            var flash = new GameObject("Blast light").AddComponent<Light>();
            flash.transform.position = p + Vector3.up;
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.6f, 0.25f);
            flash.range = radius * 5f;
            flash.intensity = 260f;
            flash.gameObject.AddComponent<FadeLight>();

            for (int i = GuardAI.All.Count - 1; i >= 0; i--)
            {
                GuardAI guard = GuardAI.All[i];
                Vector3 to = guard.BodyPosition - p;
                if (to.magnitude > radius * 1.3f) continue;
                float f = Mathf.Max(0f, 1f - to.magnitude / radius);
                // tables, chairs and crates are no shelter; only a real wall is
                bool open = Open(p + Vector3.up * 0.3f, guard.BodyPosition) || Open(p + Vector3.up * 0.3f, guard.HeadPosition) || Open(p + Vector3.up * 1.2f, guard.HeadPosition);
                if (!open && to.magnitude > radius) continue;
                bool sat = guard.seated || guard.body.sitting;
                float hit = damage * (0.35f + f) * (open ? 1f : 0.4f);
                if (open && damage > 100f && (f > 0.38f || sat)) hit = Mathf.Max(hit, guard.maxHealth * 3f); // this close, or sitting down, nobody lives
                if (!guard.IsOut) guard.TakeHit(hit, BodyPart.Torso, to.normalized, guard.BodyPosition, 1f, true);
                // close to the middle nothing stays in one piece
                if (guard.IsOut && open && f > (sat ? 0.02f : 0.24f)) { guard.body.BlowApart(p, 5f + 8f * f); continue; }
                if (!guard.IsOut && open && damage > 1f) guard.KnockedOver();
                guard.body.Push((to.normalized + Vector3.up * 0.7f) * (3f + 9f * f));
            }

            for (int i = 0; i < SentryGun.All.Count; i++) { float far = Vector3.Distance(SentryGun.All[i].transform.position, p); if (far < radius) SentryGun.All[i].Hurt(Mathf.Lerp(38f, 8f, far / radius) * (byPlayer ? 1f : 0.6f), SentryGun.All[i].yaw.position); }

            foreach (var c in Physics.OverlapSphere(p, radius * 0.75f, Layers.World, QueryTriggerInteraction.Ignore)) c.GetComponentInParent<Vehicle>()?.Blast();

            var player = PlayerController.Instance;
            if (player)
            {
                float d = Vector3.Distance(player.ChestPosition, p);
                player.Shake(Mathf.Clamp01(1.3f - d / (radius * 5f)));
                EarRing.Hit(Mathf.Clamp01(1.25f - d / (radius * 1.7f)));
                if (d < radius && !Physics.Linecast(p + Vector3.up * 0.4f, player.ChestPosition, Layers.World, QueryTriggerInteraction.Ignore))
                    player.TakeDamage(damage * 0.75f * (1f - d / radius) + 8f, p);
            }

            foreach (var c in Physics.OverlapSphere(p, radius, Layers.World | (1 << Layers.Ragdoll), QueryTriggerInteraction.Ignore))
            {
                var thing = c.GetComponentInParent<IShootable>();
                if (!(thing is SentryGun) && !(thing is Breakable) && !(thing is RotorHit) && !(thing is ShotRelay relay && relay.target is ExtractionHeli)) thing?.OnShot(p);
                if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic) c.attachedRigidbody.AddExplosionForce(420f, p, radius, 0.6f);
            }
            Breakable.Blast(p, radius);
            FenceBlast.At(p);
            ExtractionHeli.Blast(p, radius);
            // embers that keep glowing on the way down, a second wave of clods, and spray if the ground is wet
            Fx.Burst(p, Vector3.up, new Color(1f, 0.55f, 0.18f), 34, r * 2.1f, 0.045f, 2.6f, 0.75f, null, 80f, 1f, true);
            if (ground && g.collider is TerrainCollider) for (int i = 0; i < 12; i++) Fx.Chunk(lib.lump, new[] { lib.rubble }, g.point + Vector3.up * 0.15f + Random.insideUnitSphere * 0.2f, Random.rotation, Vector3.one * Random.Range(0.03f, 0.11f), (Vector3.up * Random.Range(0.8f, 1.5f) + Random.insideUnitSphere) * Random.Range(3f, 7.5f), 0f);
            if (ground && Weather.Instance && Weather.Instance.Fall > 0.15f) Fx.Burst(g.point, Vector3.up, new Color(0.75f, 0.82f, 0.88f, 0.55f), 80, r * 1.5f, 0.05f, 1.1f, 1.5f, null, 60f);
            Noise.Emit(p, 75f);
            GuardAI.BaseHears(p);
            if (byPlayer) GuardAI.Anger += 2;
        }
    }
}
