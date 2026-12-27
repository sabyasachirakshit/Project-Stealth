#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    public enum Stuff { Wood, Metal, Electronics, Stone, Sand, Post, Plastic, Cloth }

    /// Furniture, machines, crates, computers. Everything gives way the way it would in life:
    /// boards come off a crate, a locker is dented and falls over, a grave stone loses a corner, a bag of sand is thrown aside.
    /// The parts are the real parts of the model. They stay where they fall.
    public class Breakable : MonoBehaviour, IShootable
    {
        public Stuff stuff;
        [Tooltip("How much it takes. A grenade right beside it does 100.")]
        public float strength = 40f;
        [Tooltip("Kilograms. Light things are thrown, heavy ones only fall over, and above 250 they stay where they are.")]
        public float weight = 60f;
        [Tooltip("The mission needs this one. Losing it ends the mission.")]
        public bool mission;
        [Tooltip("Rifle bullets hurt it too.")]
        public bool bullets;
        [Tooltip("There is water in it.")]
        public bool wet;

        public static readonly List<Breakable> All = new List<Breakable>();
        public static int Broke;
        /// Milliseconds the most difficult one took. For the self-test.
        public static float Slowest;
        public bool Broken { get; private set; }
        /// Moved, dented, burnt or worse. For the self-test.
        public bool Touched { get; private set; }
        /// The machine is dead: the screen is dark and nobody can use it.
        public bool Dead { get; private set; }
        float damage;
        MaterialPropertyBlock block;
        int marks, inScreen, inCase;
        bool dented, busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); Broke = 0; Slowest = 0f; raws.Clear(); }

        void OnEnable() { All.Add(this); Broken = Touched = Dead = dented = busy = false; damage = 0f; marks = inScreen = inCase = 0; }
        void OnDisable() { All.Remove(this); }

        public static void Blast(Vector3 p, float radius)
        {
            float wait = 0f;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var b = All[i];
                if (b.Broken || (b.transform.position - p).sqrMagnitude > (radius + 6f) * (radius + 6f)) continue;
                Bounds box = b.Box();
                float d = Vector3.Distance(box.ClosestPoint(p), p);
                if (d > radius) continue;
                float power = 125f * Mathf.Pow(1f - d / radius, 1.35f);
                // a wall in between takes most of it
                if (Physics.Linecast(p + Vector3.up * 0.35f, box.center, out RaycastHit hit, Layers.World, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(b.transform) && (hit.point - box.ClosestPoint(hit.point)).sqrMagnitude > 0.09f && !hit.collider.GetComponentInParent<Breakable>()) power *= 0.22f;
                if (power < 7f) continue;
                b.StartCoroutine(b.Take(power, p, wait));
                wait += 0.018f; // one after the other, so there is never a hitch
            }
        }

        IEnumerator Take(float power, Vector3 from, float wait)
        {
            if (wait > 0f) yield return new WaitForSeconds(wait);
            Hurt(power, from, 5.5f);
        }

        Bounds Box()
        {
            var all = new Bounds(transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) { if (!r.enabled) continue; if (any) all.Encapsulate(r.bounds); else all = r.bounds; any = true; }
            return all;
        }

        /// A bullet that was meant for you. It breaks ordinary things, but it can never lose the mission for you:
        /// the computers with the mission on them and the helicopter only spark.
        public static void EnemyShot(RaycastHit hit)
        {
            var thing = hit.collider.GetComponentInParent<IShootable>();
            if (thing is Breakable b && b.mission || thing is RotorHit || thing is ExtractionHeli || thing is ShotRelay relay && relay.target is ExtractionHeli)
            {
                Fx.Burst(hit.point, hit.normal, new Color(1f, 0.85f, 0.5f), 10, 4f, 0.016f, 0.4f, 1f, null, 80f, 1f, true);
                return;
            }
            thing?.OnShot(hit.point);
        }

        // ---------------------------------------------------------------- bullets

        Renderer Screen { get { foreach (var r in GetComponentsInChildren<MeshRenderer>()) if (r.name == "Screen") return r; return null; } }

        public void OnShot(Vector3 point)
        {
            if (Broken) return;
            Touched = true;
            if (stuff == Stuff.Electronics) { Machine(point); return; }
            if (!bullets) return;
            damage += (stuff == Stuff.Wood ? 5f : 2.5f) * SentryGun.Power;
            if (stuff == Stuff.Wood) Fx.Burst(point, Vector3.up, new Color(0.50f, 0.36f, 0.20f), 8, 2.6f, 0.035f, 1f, 1.2f, null, 70f);
            if (weight < 30f && PlayerController.Instance) { if (damage >= strength * 0.5f) Come(point - (transform.position - PlayerController.Instance.transform.position).normalized, 1.5f); return; }
            if (damage >= strength) Come(point + (point - Box().center).normalized * 0.2f, 1.3f);
        }

        /// A computer is a screen, a case and a table. The bullet only spoils what it hits.
        void Machine(Vector3 point)
        {
            var screen = Screen;
            Vector3 at = transform.InverseTransformPoint(point);
            bool glass = screen && at.y > 0.86f && at.x > -0.32f && at.x < 0.42f, tower = screen && at.x > 0.56f && at.y > 0.77f, rack = !screen;
            if (!glass && !tower && !rack) return; // only wood: a hole and nothing more
            Fx.Burst(point, -transform.forward + Vector3.up * 0.4f, new Color(0.75f, 0.88f, 1f), glass ? 18 : 26, 4f, 0.018f, 0.5f, 1f, null, 70f, 1f, true);
            StartCoroutine(Wisp(point, glass ? 22f : 34f));
            if (glass)
            {
                Sfx.Play("Glass", point, 0.8f, 30f, 0.1f);
                Crack(screen, point);
                Fx.Burst(point, -transform.forward, new Color(0.7f, 0.85f, 0.9f, 0.6f), 14, 2.4f, 0.014f, 0.9f, 1.2f, null, 60f);
                inScreen++;
            }
            else { Sfx.Play("ImpactMetal", point, 0.7f, 30f, 0.1f); inCase++; if (inCase >= 2) Sfx.Play("PowerDown", point, 0.5f, 20f, 0.1f); }
            if (Dead) return;
            // one warning, if the mission needs it
            if (mission && inScreen + inCase < 2) { Hud.Message("Careful! The mission needs this computer"); if (screen) StartCoroutine(Flicker(screen)); return; }
            if (glass || inCase >= (rack ? 4 : 2)) Kill();
        }

        IEnumerator Flicker(Renderer screen)
        {
            for (int i = 0; i < 7 && !Dead; i++) { screen.enabled = !screen.enabled; yield return new WaitForSeconds(Random.Range(0.04f, 0.14f)); }
            if (!busy) screen.enabled = true;
        }

        /// White lines in the glass around the hole.
        void Crack(Renderer screen, Vector3 point)
        {
            if (!Fx.Lib || !Fx.Lib.glassCrack) return;
            Vector3 l = transform.InverseTransformPoint(point), mid = transform.InverseTransformPoint(screen.bounds.center);
            l.z = mid.z - 0.006f - 0.0008f * inScreen;
            l.x = Mathf.Clamp(l.x, mid.x - 0.27f, mid.x + 0.27f); l.y = Mathf.Clamp(l.y, mid.y - 0.14f, mid.y + 0.14f);
            var go = new GameObject("Crack");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = l;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            go.transform.localScale = Vector3.one * Random.Range(0.17f, 0.25f);
            go.AddComponent<MeshFilter>().sharedMesh = Fx.Lib.quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Fx.Lib.glassCrack; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// No picture, no lamps, no fan. The machine is only a box now.
        void Kill()
        {
            if (Dead) return;
            Dead = Touched = true;
            foreach (var c in GetComponentsInChildren<CctvComputer>()) c.Abort();
            foreach (var i in GetComponentsInChildren<Interactable>()) i.enabled = false;
            foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var a in GetComponentsInChildren<AudioSource>()) a.Stop();
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < m.Length; i++) if (m[i] && (r.name == "Screen" || m[i].name.StartsWith("Glow") || m[i].name.StartsWith("Screen"))) { m[i] = Fx.Lib && Fx.Lib.deadScreen ? Fx.Lib.deadScreen : m[i]; any = true; }
                if (any) r.sharedMaterials = m;
            }
            foreach (var pc in GetComponentsInChildren<CctvComputer>(true)) pc.Wrecked();
            // hacked already: it has given you everything, and your phone does the rest
            var brain = GetComponentInChildren<CctvComputer>(true);
            if (mission && !(brain && brain.Finished)) MissionManager.Instance.Ruin("You destroyed a computer the mission needs");
        }

        /// A thin thread of smoke that gets weaker.
        IEnumerator Wisp(Vector3 at, float time)
        {
            for (float t = 0f; t < time; t += 0.16f)
            {
                float k = 1f - t / time;
                Fx.Burst(at, Vector3.up, new Color(0.75f, 0.75f, 0.75f, 0.10f + 0.22f * k), 1, 0.5f, 0.10f + 0.08f * k, 2.4f, -0.05f, Fx.Lib.smoke, 7f, 3.6f);
                if (Random.value < 0.05f * k) { Fx.Burst(at, -transform.forward + Vector3.up, new Color(0.75f, 0.88f, 1f), 8, 2.4f, 0.014f, 0.35f, 1f, null, 80f, 1f, true); Sfx.Play("Casing", at, 0.25f, 10f, 0.3f); }
                yield return new WaitForSeconds(0.16f);
            }
        }

        // ---------------------------------------------------------------- explosions

        public void Hurt(float power, Vector3 from, float push, bool shove = true)
        {
            if (Broken) return;
            Touched = true;
            damage += power;
            if (damage >= strength) { Come(from, push); return; }
            if (!shove) return;
            float k = strength > 5000f ? Mathf.Min(0.7f, damage / 150f) : damage / strength; // a container only gets dents
            if (stuff == Stuff.Electronics && k > 0.4f && !Dead)
            {
                var s = Screen;
                if (s) { for (int i = 0; i < 2; i++) { inScreen++; Crack(s, s.bounds.center + transform.right * Random.Range(-0.2f, 0.2f) + Vector3.up * Random.Range(-0.1f, 0.1f)); } Sfx.Play("Glass", transform.position + Vector3.up, 0.8f, 30f, 0.1f); StartCoroutine(Wisp(s.transform.position, 20f)); }
                Kill();
            }
            if (TryGetComponent<SlidingDoor>(out _))
            {
                // a door that is hit hard comes off its rail. It never hangs there half broken.
                if (k > 0.30f) Come(from, Mathf.Max(push, 3.2f)); else Soot(k * 0.75f);
                return;
            }
            // still in one piece: knocked aside and black with soot
            Vector3 way = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized;
            if (weight < 25f && k > 0.25f && stuff != Stuff.Post) { Come(from, push * 0.6f); return; } // light things simply fly
            if (marks++ < 3 && stuff != Stuff.Post && weight < 250f)
            {
                Vector3 to = way * (0.10f * k);
                if (!Physics.Raycast(Box().center, way, Box().extents.magnitude * 0.75f + 0.15f, Layers.World & ~(1 << gameObject.layer))) transform.position += to;
                transform.rotation = Quaternion.Euler(Random.Range(-2.5f, 2.5f) * k, Random.Range(-7f, 7f) * k, Random.Range(-2.5f, 2.5f) * k) * transform.rotation;
            }
            if (stuff == Stuff.Metal && k > 0.4f && !dented) { dented = true; Dent(from, 0.6f * k); }
            Soot(k * 0.75f);
        }

        void Soot(float k)
        {
            block ??= new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.sharedMaterial;
                if (!m || !m.HasProperty("_BaseColor") || r.name == "Crack") continue;
                Color c = m.GetColor("_BaseColor");
                block.Clear();
                block.SetColor("_BaseColor", new Color(c.r * (1f - k), c.g * (1f - k), c.b * (1f - k), c.a));
                r.SetPropertyBlock(block);
            }
        }

        /// It is finished. push: 5.5 for an explosion, less for bullets.
        void Come(Vector3 from, float push)
        {
            if (Broken) return;
            Broken = Touched = true;
            Broke++;
            Bounds box = Box();
            if (stuff == Stuff.Post) { StartCoroutine(Topple(from)); return; }
            if (stuff == Stuff.Electronics) Kill();
            foreach (var i in GetComponentsInChildren<Interactable>()) i.enabled = false;
            foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var a in GetComponentsInChildren<AudioSource>()) a.Stop();
            busy = true;
            Fx.Wipe(box); // bullet holes do not hang in the air
            StartCoroutine(Spread(Apart(from, push, box)));
            if (push > 3f || weight > 25f) Effects(box);
            if (wet) StartCoroutine(Water(box));
            Drop(box);
        }

        IEnumerator Water(Bounds box)
        {
            Vector3 at = new Vector3(box.center.x, box.min.y + 0.7f, box.center.z);
            for (float t = 0f; t < 25f; t += 0.05f)
            {
                float k = 1f - t / 25f;
                Fx.Burst(at, Vector3.up, new Color(0.70f, 0.80f, 0.88f, 0.55f), 3, 1.2f + 3.4f * k, 0.028f, 0.9f, 1.3f, null, 16f, 1f, true);
                if (Random.value < 0.05f) Sfx.Play("Drip", at, 0.5f, 12f, 0.2f);
                yield return new WaitForSeconds(0.05f);
            }
        }

        /// Things that stood on it fall down.
        static void Drop(Bounds box)
        {
            foreach (var s in FindObjectsByType<SupplyPickup>())
            {
                Vector3 q = s.transform.position;
                if (q.x < box.min.x || q.x > box.max.x || q.z < box.min.z || q.z > box.max.z || q.y < box.min.y + 0.2f || q.y > box.max.y + 0.4f) continue;
                if (Physics.Raycast(q + Vector3.up * 0.1f, Vector3.down, out RaycastHit hit, 4f, Layers.World, QueryTriggerInteraction.Ignore)) s.transform.position = hit.point + Vector3.up * 0.02f;
            }
        }

        void Effects(Bounds box)
        {
            Vector3 at = box.center;
            float size = Mathf.Clamp(box.size.magnitude * 0.5f, 0.4f, 2f);
            var lib = Fx.Lib;
            switch (stuff)
            {
                case Stuff.Wood:
                    Fx.Burst(at, Vector3.up, new Color(0.40f, 0.28f, 0.16f), 40, 4.5f, 0.045f, 1.6f, 1.2f, null, 75f);
                    Fx.Burst(at, Vector3.up, new Color(0.7f, 0.62f, 0.5f, 0.4f), 8, 1.6f, size, 2.4f, -0.02f, lib.smoke, 70f, 2f);
                    Sfx.Play("WoodBreak", at, 1f, 55f, 0.12f);
                    break;
                case Stuff.Electronics:
                    Fx.Burst(at, Vector3.up, new Color(0.75f, 0.88f, 1f), 60, 6f, 0.02f, 0.9f, 1f, null, 80f, 1f, true);
                    Fx.Burst(at, Vector3.up, new Color(0.7f, 0.85f, 0.9f, 0.6f), 30, 3.5f, 0.02f, 1.2f, 1.2f, null, 80f);
                    Sfx.Play("Glass", at, 1f, 45f, 0.1f); Sfx.Play("MetalBreak", at, 0.7f, 50f, 0.15f);
                    StartCoroutine(Smoulder(at));
                    break;
                case Stuff.Plastic:
                    Fx.Burst(at, Vector3.up, new Color(0.75f, 0.78f, 0.80f), 34, 5f, 0.04f, 1.4f, 1.2f, null, 80f);
                    Fx.Burst(at, Vector3.up, new Color(0.5f, 0.5f, 0.5f, 0.45f), 8, 1.6f, size, 3f, -0.03f, lib.smoke, 70f, 2f);
                    Sfx.Play("WoodBreak", at, 0.8f, 50f, 0.15f); Sfx.Play("MetalBreak", at, 0.4f, 45f, 0.2f);
                    break;
                case Stuff.Cloth:
                    Fx.Burst(at, Vector3.up, new Color(0.72f, 0.70f, 0.64f), 40, 3f, 0.05f, 2.4f, 0.35f, null, 80f);
                    Sfx.Play("Draw", at, 0.7f, 25f, 0.2f);
                    break;
                case Stuff.Metal:
                    Fx.Burst(at, Vector3.up, new Color(1f, 0.72f, 0.35f), 40, 6f, 0.025f, 0.9f, 1.1f, null, 80f, 1f, true);
                    Sfx.Play("MetalBreak", at, 1f, 65f, 0.12f);
                    break;
                case Stuff.Stone:
                    Fx.Burst(at, Vector3.up, new Color(0.55f, 0.53f, 0.50f), 46, 5f, 0.05f, 1.5f, 1.3f, null, 75f);
                    Fx.Burst(at, Vector3.up, new Color(0.62f, 0.60f, 0.56f, 0.6f), 12, 2f, size * 1.2f, 3.2f, -0.01f, lib.heavySmoke, 70f, 2.4f);
                    Sfx.Play("StoneBreak", at, 1f, 60f, 0.12f);
                    break;
                case Stuff.Sand:
                    Fx.Burst(at, Vector3.up, new Color(0.62f, 0.52f, 0.36f), 90, 5f, 0.05f, 1.6f, 1.3f, null, 70f);
                    Fx.Burst(at, Vector3.up, new Color(0.66f, 0.56f, 0.40f, 0.7f), 16, 2.2f, size * 1.3f, 3.4f, 0f, lib.heavySmoke, 70f, 2.4f);
                    Sfx.Play("StoneBreak", at, 0.6f, 40f, 0.12f);
                    break;
            }
        }

        IEnumerator Smoulder(Vector3 at)
        {
            for (float t = 0f; t < 26f; t += 0.25f)
            {
                Fx.Burst(at, Vector3.up, new Color(1f, 1f, 1f, 0.32f * (1f - t / 26f)), 1, 0.7f, 0.35f, 2.8f, -0.06f, Fx.Lib.heavySmoke, 14f, 2.6f);
                if (Random.value < 0.10f) { Fx.Burst(at + Random.insideUnitSphere * 0.3f, Vector3.up, new Color(0.75f, 0.88f, 1f), 12, 3f, 0.016f, 0.4f, 1f, null, 80f, 1f, true); Sfx.Play("Casing", at, 0.35f, 14f, 0.3f); }
                yield return new WaitForSeconds(0.25f);
            }
        }

        /// A lamp post does not splinter. It goes over.
        IEnumerator Topple(Vector3 from)
        {
            foreach (var l in GetComponentsInChildren<StealthLight>()) l.OnShot(transform.position);
            foreach (var l in GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Sfx.Play("MetalBreak", transform.position, 1f, 70f, 0.1f);
            Vector3 way = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized;
            if (way == Vector3.zero) way = Vector3.forward;
            Vector3 axis = Vector3.Cross(Vector3.up, way);
            Quaternion home = transform.rotation;
            float angle = 3f, speed = 9f;
            while (angle < 86.5f)
            {
                speed += Mathf.Sin(angle * Mathf.Deg2Rad) * 130f * Time.deltaTime;
                angle = Mathf.Min(86.5f, angle + speed * Time.deltaTime);
                transform.rotation = Quaternion.AngleAxis(angle, axis) * home;
                yield return null;
            }
            Vector3 end = transform.position + way * 4f;
            Sfx.Play("MetalBreak", end, 1f, 80f, 0.1f);
            Noise.Emit(end, 30f);
            Fx.Burst(end, Vector3.up, new Color(0.5f, 0.46f, 0.4f, 0.5f), 10, 1.8f, 0.8f, 2.4f, 0f, Fx.Lib.smoke, 75f, 2f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f) { transform.rotation = Quaternion.AngleAxis(86.5f - Mathf.Abs(Mathf.Sin(t * Mathf.PI)) * 3.5f * (1f - t), axis) * home; yield return null; }
        }

        /// A door hangs in front of the wall. Torn off its rail it always comes down flat, on the side where there is room.
        IEnumerator FallFlat(Transform leaf, SlidingDoor door, Bounds box, Vector3 from)
        {
            var shape = leaf.GetComponent<BoxCollider>();
            Vector3 mid = box.center, slide = door.transform.TransformDirection(door.travel).normalized; // along the wall
            Vector3 away = Vector3.Cross(Vector3.up, slide).normalized;
            float half = Mathf.Abs(Vector3.Dot(box.extents, new Vector3(Mathf.Abs(slide.x), 0f, Mathf.Abs(slide.z))));
            int Wall(Vector3 d)
            {
                int n = 0;
                foreach (float s in new[] { -1.15f, -0.85f, 0.85f, 1.15f }) foreach (float y in new[] { -0.5f, 0.4f })
                    if (Physics.Raycast(mid + slide * (half * s) + Vector3.up * y - d * 0.05f, d, 0.45f, Layers.World, QueryTriggerInteraction.Ignore)) n++;
                return n;
            }
            int a = Wall(away), b = Wall(-away);
            if (a > b || a == b && Vector3.Dot(mid - from, away) < 0f) away = -away;
            Vector3 foot = new Vector3(mid.x, box.min.y, mid.z), axis = Vector3.Cross(Vector3.up, away);
            float floor = Physics.Raycast(foot + away * 0.9f + Vector3.up * 0.6f, Vector3.down, out RaycastHit g, 1.6f, Layers.World, QueryTriggerInteraction.Ignore) ? g.point.y : box.min.y;
            float drop = Mathf.Clamp(floor + 0.05f - box.min.y, -0.5f, 0.2f);
            Vector3 home = leaf.position; Quaternion turn = leaf.rotation;
            void Pose(float angle, float out_, float down)
            {
                Quaternion q = Quaternion.AngleAxis(angle, axis);
                leaf.SetPositionAndRotation(foot + q * (home - foot) + away * out_ + Vector3.up * down, q * turn);
            }
            float tip = 4f, speed = 55f, t = 0f;
            while (tip < 88f && leaf)
            {
                t += Time.deltaTime;
                speed += Mathf.Sin(tip * Mathf.Deg2Rad) * 420f * Time.deltaTime;
                tip = Mathf.Min(88f, tip + speed * Time.deltaTime);
                Pose(tip, Mathf.Min(0.16f, t * 0.8f), Mathf.Lerp(0f, drop, t / 0.2f));
                yield return null;
            }
            if (!leaf) yield break;
            Vector3 end = foot + away;
            Sfx.Play("MetalBreak", end, 1f, 70f, 0.08f);
            Noise.Emit(end, 22f);
            Fx.Burst(new Vector3(end.x, floor + 0.1f, end.z), Vector3.up, new Color(0.5f, 0.46f, 0.4f, 0.5f), 12, 1.8f, 0.7f, 2f, 0f, Fx.Lib.smoke, 80f, 2f);
            for (float k = 0f; k < 1f && leaf; k += Time.deltaTime / 0.35f) { Pose(88f - Mathf.Abs(Mathf.Sin(k * Mathf.PI)) * 5f * (1f - k), 0.16f, drop); yield return null; }
            if (!leaf) yield break;
            Pose(88f, 0.16f, drop);
            if (shape) shape.size = Vector3.Max(shape.size * 0.96f, Vector3.one * 0.03f);
        }

        // ---------------------------------------------------------------- taking it apart

        /// The work is spread over a few frames, hidden by the flash.
        static IEnumerator Spread(IEnumerator work)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                watch.Restart();
                bool more = work.MoveNext();
                Slowest = Mathf.Max(Slowest, (float)watch.Elapsed.TotalMilliseconds);
                if (!more) break;
                yield return null;
            }
        }

        /// A mesh, and which of its triangles belong to the same loose part (a board, a leg, a door, a handle).
        class Raw { public Vector3[] v, n; public Vector2[] u; public int[][] t, part; public int parts; }
        static readonly Dictionary<Mesh, Raw> raws = new Dictionary<Mesh, Raw>();
        static Raw Of(Mesh m)
        {
            if (raws.TryGetValue(m, out var r)) return r;
            r = new Raw { v = m.vertices, n = m.normals, u = m.uv, t = new int[m.subMeshCount][], part = new int[m.subMeshCount][] };
            for (int i = 0; i < r.t.Length; i++) r.t[i] = m.GetTriangles(i);
            // corners at the same place are the same corner
            var same = new Dictionary<Vector3Int, int>(r.v.Length);
            var root = new int[r.v.Length];
            for (int i = 0; i < r.v.Length; i++)
            {
                var k = Vector3Int.RoundToInt(r.v[i] * 5000f);
                if (same.TryGetValue(k, out int j)) root[i] = j; else { same[k] = i; root[i] = i; }
            }
            int Find(int a) { while (root[a] != a) { root[a] = root[root[a]]; a = root[a]; } return a; }
            foreach (var t in r.t) for (int i = 0; i < t.Length; i += 3) { int a = Find(t[i]), b = Find(t[i + 1]); if (a != b) root[b] = a; int c = Find(t[i + 2]); if (a != c) root[c] = a; }
            var number = new Dictionary<int, int>();
            for (int s = 0; s < r.t.Length; s++)
            {
                r.part[s] = new int[r.t[s].Length / 3];
                for (int i = 0; i < r.part[s].Length; i++) { int a = Find(r.t[s][i * 3]); if (!number.TryGetValue(a, out int n)) number[a] = n = number.Count; r.part[s][i] = n; }
            }
            r.parts = number.Count;
            return raws[m] = r;
        }

        struct Tri { public Material m; public Vector3 a, b, c, na, nb, nc, mid; public Vector2 ua, ub, uc; }
        class Part { public readonly List<Tri> tris = new List<Tri>(); public Bounds box; public bool fly; public float Size => (box.size.x + 0.02f) * (box.size.y + 0.02f) * (box.size.z + 0.02f); public float Long => Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)); }

        static readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        static readonly List<Vector2> u = new List<Vector2>();
        static readonly List<Vector4> g4 = new List<Vector4>();

        List<Part> Gather(float split)
        {
            var parts = new List<Part>();
            foreach (var f in GetComponentsInChildren<MeshFilter>())
            {
                if (!f.sharedMesh || !f.sharedMesh.isReadable || !f.TryGetComponent<MeshRenderer>(out var r) || !r.enabled || f.name == "Decal" || f.name == "Mark" || f.name == "Crack") continue;
                var raw = Of(f.sharedMesh);
                var P = new Vector3[raw.v.Length]; var N = new Vector3[raw.n.Length]; var U = raw.u; var mats = r.sharedMaterials;
                Matrix4x4 to = f.transform.localToWorldMatrix;
                for (int i = 0; i < P.Length; i++) { P[i] = to.MultiplyPoint3x4(raw.v[i]); if (N.Length > 0) N[i] = to.MultiplyVector(raw.n[i]).normalized; }
                int first = parts.Count;
                for (int i = 0; i < raw.parts; i++) parts.Add(new Part());
                for (int s = 0; s < raw.t.Length; s++)
                {
                    var I = raw.t[s];
                    var m = mats[Mathf.Min(s, mats.Length - 1)];
                    for (int i = 0; i < I.Length; i += 3)
                    {
                        int x = I[i], y = I[i + 1], z = I[i + 2];
                        var t = new Tri { m = m, a = P[x], b = P[y], c = P[z], mid = (P[x] + P[y] + P[z]) / 3f };
                        if (N.Length > 0) { t.na = N[x]; t.nb = N[y]; t.nc = N[z]; } else t.na = t.nb = t.nc = Vector3.Cross(t.b - t.a, t.c - t.a).normalized;
                        if (U.Length > 0) { t.ua = U[x]; t.ub = U[y]; t.uc = U[z]; }
                        var p = parts[first + raw.part[s][i / 3]];
                        if (p.tris.Count == 0) p.box = new Bounds(t.a, Vector3.zero);
                        p.box.Encapsulate(t.a); p.box.Encapsulate(t.b); p.box.Encapsulate(t.c);
                        if (split > 0f) Split(p.tris, t, split, 0); else p.tris.Add(t);
                    }
                }
            }
            parts.RemoveAll(p => p.tris.Count == 0);
            return parts;
        }

        /// Screws and handles stay on the board they are fixed to.
        List<Part> Join(List<Part> parts, Bounds box)
        {
            parts.Sort((a, b) => b.Size.CompareTo(a.Size));
            var whole = new List<Part>();
            if (stuff == Stuff.Electronics && Screen)
            {
                // the table is one thing; the screen on its foot, the case, the keyboard and the papers are others
                var table = new Part { box = parts[0].box };
                whole.Add(table);
                float top = transform.position.y + 0.784f;
                foreach (var p in parts)
                {
                    if (p.box.center.y < top) { Add(table, p); continue; }
                    Part best = null;
                    foreach (var w in whole) { if (w == table) continue; var b = w.box; b.Expand(0.025f); if (b.Intersects(p.box)) { best = w; break; } }
                    if (best == null) { best = new Part { box = p.box }; whole.Add(best); }
                    Add(best, p);
                }
                return whole;
            }
            float big = parts[0].Size * 0.035f, far = Mathf.Max(box.size.x, Mathf.Max(box.size.y, box.size.z)) * 0.34f;
            int most = stuff == Stuff.Wood ? 26 : 20;
            foreach (var p in parts) if (whole.Count < most && (p.Size > big || p.Long > far)) whole.Add(p);
            foreach (var p in parts)
            {
                if (whole.Contains(p)) continue;
                Part best = whole[0]; float near = 1e9f;
                foreach (var w in whole) { float d = w.box.SqrDistance(p.box.center) + w.Size * 0.02f; if (d < near) { near = d; best = w; } }
                Add(best, p);
            }
            return whole;
        }

        static void Add(Part to, Part p) { if (to == p) return; to.tris.AddRange(p.tris); to.box.Encapsulate(p.box); }

        IEnumerator Apart(Vector3 from, float push, Bounds box)
        {
            var skins = GetComponentsInChildren<MeshRenderer>();
            uint layerMask = skins.Length > 0 ? skins[0].renderingLayerMask : 1u;
            bool stone = stuff == Stuff.Stone, metal = stuff == Stuff.Metal || stuff == Stuff.Electronics && !Screen;
            float soot = push > 3f ? stone ? 0.35f : 0.55f : 0f;
            var parts = Gather(stone ? 0.32f : metal ? 0.30f : 0f);
            if (parts.Count == 0) yield break;
            yield return null;
            List<Part> whole;
            if (stone) whole = Chunks(parts, from, box);
            else
            {
                whole = Join(parts, box);
                Loosen(whole, from, push, box);
            }
            yield return null;

            // what stays together
            var rest = new List<Tri>();
            foreach (var w in whole) if (!w.fly) rest.AddRange(w.tris);
            if (metal) Bend(rest, from, box, push > 3f ? 1f : 0.4f);
            bool falls = weight <= 250f && !stone && stuff != Stuff.Sand && rest.Count > 0;
            GameObject left = rest.Count > 0 ? Build("Rest of " + name, rest, soot, layerMask) : null;
            foreach (var g in GetComponentsInChildren<LODGroup>()) g.enabled = false;
            foreach (var r in skins) if (r) r.enabled = false;
            foreach (var r in GetComponentsInChildren<MeshRenderer>()) if (r.gameObject != left && (r.name == "Decal" || r.name == "Mark" || r.name == "Crack")) r.enabled = false;
            if (left)
            {
                if (falls)
                {
                    foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                    var body = Body(left, weight);
                    if (TryGetComponent<SlidingDoor>(out var door)) { body.isKinematic = true; StartCoroutine(FallFlat(left.transform, door, box, from)); goto fallen; }
                    Vector3 way = Vector3.ProjectOnPlane(box.center - from, Vector3.up).normalized;
                    float speed = push * Mathf.Clamp(26f / Mathf.Max(6f, weight), 0.10f, 1.1f);
                    body.linearVelocity = way * speed + Vector3.up * speed * 0.55f;
                    float high = Mathf.Max(0.4f, box.size.y);
                    // tall things go over, away from the blast
                    body.angularVelocity = Vector3.Cross(Vector3.up, way) * (push > 3f ? Mathf.Clamp(3.4f / high, 1.4f, 7f) : 1f) + Random.insideUnitSphere * (weight < 25f ? 5f : 0.4f);
                    Litter.Keep(left, Mathf.Clamp(box.size.magnitude * 90f, 30f, 140f));
                    if (weight > 30f) StartCoroutine(Settle(left));
                    fallen: ;
                }
                else
                {
                    left.transform.SetParent(transform, true);
                    // you can walk where a piece is missing
                    if (stone || stuff == Stuff.Sand || stuff == Stuff.Plastic)
                    {
                        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                        if (stuff != Stuff.Plastic) { var c = left.AddComponent<BoxCollider>(); c.size *= 0.9f; }
                    }
                }
            }
            yield return null;
            int k = 0;
            foreach (var w in whole)
            {
                if (!w.fly) continue;
                Fly(Build("Part of " + name, w.tris, soot, layerMask), from, push);
                if (++k % 3 == 0) yield return null;
            }
        }

        /// Which parts come off: the nearest ones first.
        void Loosen(List<Part> whole, Vector3 from, float push, Bounds box)
        {
            if (whole.Count < 2) return;
            float share = stuff == Stuff.Wood ? weight < 30f ? 0.30f : 0.62f : stuff == Stuff.Sand ? 0.55f : stuff == Stuff.Plastic ? 0.42f : stuff == Stuff.Electronics && Screen ? 1f : stuff == Stuff.Cloth ? 0f : 0.16f;
            if (push < 3f) share *= 0.5f;
            var order = new List<(float d, Part p)>();
            float big = box.size.magnitude;
            foreach (var w in whole)
            {
                float d = Mathf.Sqrt(w.box.SqrDistance(from)) / big + Random.value * 0.22f;
                if (stuff == Stuff.Sand || stuff == Stuff.Wood && weight >= 30f) d += Mathf.InverseLerp(box.max.y, box.min.y, w.box.center.y) * 0.5f; // what carries the rest stays
                if (metal(w)) d += 1f;
                order.Add((d, w));
            }
            bool metal(Part w) => stuff == Stuff.Metal && w == whole[0];
            order.Sort((a, b) => a.d.CompareTo(b.d));
            int n = Mathf.Clamp(Mathf.RoundToInt(whole.Count * share), push > 3f ? 1 : 0, whole.Count - 1);
            for (int i = 0; i < order.Count && n > 0; i++)
            {
                if (order[i].p == whole[0] && stuff != Stuff.Wood) continue;
                order[i].p.fly = true; n--;
            }
        }

        // ---------------------------------------------------------------- metal

        /// Sheet metal is pushed in where the blast hit it, in folds.
        static void Bend(List<Tri> tris, Vector3 from, Bounds box, float force)
        {
            float reach = Mathf.Max(1.1f, box.size.magnitude * 0.62f), deep = Mathf.Min(0.20f, Mathf.Min(box.size.x, box.size.z) * 0.30f) * force;
            Vector3 near = box.ClosestPoint(from);
            Vector3 Move(Vector3 p)
            {
                Vector3 way = p - from; way.y *= 0.35f; way.Normalize();
                float d = (p - near).magnitude / reach;
                float fold = Mathf.PerlinNoise(p.x * 3.1f + p.y * 1.7f + 40f, p.z * 3.3f - p.y * 2.1f + 40f), small = Mathf.PerlinNoise(p.x * 9f + 90f, p.y * 8f + p.z * 9f + 90f);
                float k = Mathf.Exp(-d * d * 1.6f) * (0.25f + 1.1f * fold) + (small - 0.5f) * 0.16f;
                return p + way * (deep * k * Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(box.min.y, box.min.y + 0.35f, p.y)));
            }
            for (int i = 0; i < tris.Count; i++)
            {
                var t = tris[i];
                Vector3 old = Vector3.Cross(t.b - t.a, t.c - t.a);
                t.a = Move(t.a); t.b = Move(t.b); t.c = Move(t.c);
                Vector3 now = Vector3.Cross(t.b - t.a, t.c - t.a);
                if (old.sqrMagnitude > 1e-12f && now.sqrMagnitude > 1e-12f)
                {
                    Quaternion turn = Quaternion.FromToRotation(old, now);
                    t.na = turn * t.na; t.nb = turn * t.nb; t.nc = turn * t.nc;
                }
                tris[i] = t;
            }
        }

        /// Dented, but still standing and still in one piece.
        void Dent(Vector3 from, float force)
        {
            Bounds box = Box();
            var skins = GetComponentsInChildren<MeshRenderer>();
            foreach (var f in GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh && f.sharedMesh.vertexCount > 9000) return;
            var all = new List<Tri>();
            foreach (var p in Gather(0.30f)) all.AddRange(p.tris);
            if (all.Count == 0 || all.Count > 14000) return;
            Bend(all, from, box, force);
            var go = Build("Dented " + name, all, 0f, skins[0].renderingLayerMask);
            go.transform.SetParent(transform, true);
            foreach (var g in GetComponentsInChildren<LODGroup>()) g.enabled = false;
            foreach (var r in skins) if (r) r.enabled = false;
        }

        // ---------------------------------------------------------------- stone

        /// Stone breaks off in lumps with a rough inside. What is far from the blast stays standing.
        List<Part> Chunks(List<Part> parts, Vector3 from, Bounds box)
        {
            var tris = new List<Tri>();
            foreach (var p in parts) tris.AddRange(p.tris);
            int pieces = Mathf.Clamp(Mathf.RoundToInt(7f + box.size.x * box.size.y * box.size.z * 6f), 8, 14);
            var seeds = new List<Vector3> { tris[Random.Range(0, tris.Count)].mid };
            while (seeds.Count < pieces)
            {
                // the farthest of a handful of random spots: pieces of about the same size
                Vector3 best = default; float far = -1f;
                for (int k = 0; k < 14; k++)
                {
                    Vector3 q = tris[Random.Range(0, tris.Count)].mid;
                    float d = float.MaxValue;
                    foreach (var s in seeds) d = Mathf.Min(d, (s - q).sqrMagnitude);
                    if (d > far) { far = d; best = q; }
                }
                seeds.Add(best);
            }
            var whole = new List<Part>();
            for (int i = 0; i < pieces; i++) whole.Add(new Part());
            foreach (var t in tris)
            {
                int best = 0; float d = float.MaxValue;
                // front and back belong together, so the depth hardly counts
                for (int k = 0; k < pieces; k++) { Vector3 q = transform.InverseTransformVector(t.mid - seeds[k]); q.z *= box.size.y > 0.6f ? 0.35f : 1f; float m = q.sqrMagnitude; if (m < d) { d = m; best = k; } }
                var p = whole[best];
                if (p.tris.Count == 0) p.box = new Bounds(t.mid, Vector3.zero);
                p.box.Encapsulate(t.a); p.box.Encapsulate(t.b); p.box.Encapsulate(t.c);
                p.tris.Add(t);
            }
            whole.RemoveAll(p => p.tris.Count == 0);
            whole.Sort((a, b) => (Mathf.Sqrt(a.box.SqrDistance(from)) - a.box.center.y * 0.55f).CompareTo(Mathf.Sqrt(b.box.SqrDistance(from)) - b.box.center.y * 0.55f));
            int off = Mathf.Clamp(Mathf.RoundToInt(whole.Count * 0.45f), 1, whole.Count - 1);
            var rest = new Part { box = whole[whole.Count - 1].box };
            for (int i = 0; i < whole.Count; i++) if (i < off) { whole[i].fly = true; Fill(whole[i].tris, whole[i].box.center); } else Add(rest, whole[i]);
            whole.RemoveAll(p => !p.fly);
            Fill(rest.tris, new Vector3(rest.box.center.x, rest.box.center.y, rest.box.center.z));
            whole.Add(rest);
            return whole;
        }

        /// Closes the torn side: every open edge gets a face that runs to the middle of the lump.
        static void Fill(List<Tri> tris, Vector3 middle)
        {
            var edges = new Dictionary<(Vector3Int, Vector3Int), Tri>();
            Vector3Int K(Vector3 p) => Vector3Int.RoundToInt(p * 2000f);
            void Edge(Vector3 a, Vector3 b, Tri t)
            {
                var x = K(a); var y = K(b);
                if (!edges.Remove((y, x))) { t.a = a; t.b = b; edges[(x, y)] = t; }
            }
            foreach (var t in tris) { Edge(t.a, t.b, t); Edge(t.b, t.c, t); Edge(t.c, t.a, t); }
            foreach (var e in edges.Values)
            {
                Vector3 a = e.a, b = e.b, c = middle, mid = (a + b) * 0.5f;
                // halfway in it is rough
                Vector3 h = Vector3.Lerp(mid, c, 0.45f) + Random.insideUnitSphere * Mathf.Min(0.05f, (c - mid).magnitude * 0.15f);
                void Face(Vector3 p, Vector3 q, Vector3 r)
                {
                    Vector3 nn = Vector3.Cross(q - p, r - p); if (nn.sqrMagnitude < 1e-12f) return; nn.Normalize();
                    tris.Add(new Tri { m = e.m, a = p, b = q, c = r, na = nn, nb = nn, nc = nn, mid = (p + q + r) / 3f, ua = new Vector2(p.x + p.z, p.y) * 0.4f, ub = new Vector2(q.x + q.z, q.y) * 0.4f, uc = new Vector2(r.x + r.z, r.y) * 0.4f });
                }
                Face(b, a, h); Face(b, h, c); Face(h, a, c);
            }
        }

        static void Split(List<Tri> tris, Tri t, float most, int deep)
        {
            float ab = (t.a - t.b).sqrMagnitude, bc = (t.b - t.c).sqrMagnitude, ca = (t.c - t.a).sqrMagnitude, big = Mathf.Max(ab, Mathf.Max(bc, ca));
            if (deep > 5 || big < most * most) { t.mid = (t.a + t.b + t.c) / 3f; tris.Add(t); return; }
            Tri p = t, q = t;
            if (big == ab) { Vector3 h = (t.a + t.b) * 0.5f, g = (t.na + t.nb).normalized; Vector2 w = (t.ua + t.ub) * 0.5f; p.b = h; p.nb = g; p.ub = w; q.a = h; q.na = g; q.ua = w; }
            else if (big == bc) { Vector3 h = (t.b + t.c) * 0.5f, g = (t.nb + t.nc).normalized; Vector2 w = (t.ub + t.uc) * 0.5f; p.c = h; p.nc = g; p.uc = w; q.b = h; q.nb = g; q.ub = w; }
            else { Vector3 h = (t.c + t.a) * 0.5f, g = (t.nc + t.na).normalized; Vector2 w = (t.uc + t.ua) * 0.5f; p.c = h; p.nc = g; p.uc = w; q.a = h; q.na = g; q.ua = w; }
            Split(tris, p, most, deep + 1); Split(tris, q, most, deep + 1);
        }

        // ---------------------------------------------------------------- pieces

        GameObject Build(string title, List<Tri> tris, float soot, uint layerMask)
        {
            Vector3 lo = tris[0].a, hi = lo;
            foreach (var t in tris) { lo = Vector3.Min(lo, Vector3.Min(t.a, Vector3.Min(t.b, t.c))); hi = Vector3.Max(hi, Vector3.Max(t.a, Vector3.Max(t.b, t.c))); }
            Vector3 mid = (lo + hi) * 0.5f;
            v.Clear(); n.Clear(); u.Clear(); g4.Clear();
            var parts = new Dictionary<Material, List<int>>();
            foreach (var t in tris)
            {
                if (!parts.TryGetValue(t.m, out var idx)) parts[t.m] = idx = new List<int>();
                int s = v.Count;
                v.Add(t.a - mid); v.Add(t.b - mid); v.Add(t.c - mid);
                n.Add(t.na); n.Add(t.nb); n.Add(t.nc);
                u.Add(t.ua); u.Add(t.ub); u.Add(t.uc);
                // the direction in which the picture runs, for the bumps
                Vector3 e1 = t.b - t.a, e2 = t.c - t.a; Vector2 d1 = t.ub - t.ua, d2 = t.uc - t.ua; float det = d1.x * d2.y - d2.x * d1.y;
                Vector3 way = Mathf.Abs(det) > 1e-9f ? (e1 * d2.y - e2 * d1.y) / det : e1; Vector3 up = Mathf.Abs(det) > 1e-9f ? (e2 * d1.x - e1 * d2.x) / det : e2;
                way = Vector3.ProjectOnPlane(way, t.na).normalized; if (way == Vector3.zero) way = Vector3.right;
                var tangent = new Vector4(way.x, way.y, way.z, Vector3.Dot(Vector3.Cross(t.na, way), up) < 0f ? -1f : 1f); g4.Add(tangent); g4.Add(tangent); g4.Add(tangent);
                idx.Add(s); idx.Add(s + 1); idx.Add(s + 2);
            }
            var mesh = new Mesh { name = "Fragment" };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTangents(g4); mesh.SetUVs(0, u);
            mesh.subMeshCount = parts.Count;
            var mats = new Material[parts.Count];
            int k = 0;
            foreach (var p in parts) { mesh.SetTriangles(p.Value, k); mats[k++] = p.Key; }
            var go = new GameObject(title);
            go.transform.position = mid;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.renderingLayerMask = layerMask;
            if (soot > 0f)
            {
                block ??= new MaterialPropertyBlock();
                float d = 1f - soot * Random.Range(0.55f, 1.2f);
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].HasProperty("_BaseColor")) continue;
                    Color c = mats[i].GetColor("_BaseColor");
                    block.Clear();
                    block.SetColor("_BaseColor", new Color(c.r * d, c.g * d, c.b * d, c.a));
                    if (mats[i].HasProperty("_EmissionColor")) block.SetColor("_EmissionColor", Color.black);
                    r.SetPropertyBlock(block, i);
                }
            }
            return go;
        }

        static Rigidbody Body(GameObject go, float kilos)
        {
            go.layer = Layers.Ragdoll;
            var b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            var col = go.AddComponent<BoxCollider>();
            col.center = b.center;
            col.size = Vector3.Max(b.size * 0.88f, Vector3.one * 0.03f);
            var body = go.AddComponent<Rigidbody>();
            body.mass = kilos;
            body.angularDamping = 0.6f;
            return body;
        }

        void Fly(GameObject go, Vector3 from, float push)
        {
            var b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            var body = Body(go, Mathf.Clamp(b.size.x * b.size.y * b.size.z * 60f, 0.4f, 30f));
            Vector3 way = go.transform.position - from; way.y = Mathf.Max(way.y, 0.1f);
            float near = Mathf.Clamp01(1.3f - way.magnitude / 6f);
            body.linearVelocity = (way.normalized + Vector3.up * 0.45f + Random.insideUnitSphere * 0.35f) * (push * Mathf.Lerp(0.35f, 0.9f, near) * Random.Range(0.5f, 1.1f) / Mathf.Pow(Mathf.Max(1f, body.mass), 0.3f));
            body.angularVelocity = Random.insideUnitSphere * (push * 1.3f);
            Litter.Keep(go, Mathf.Clamp(b.size.magnitude * 90f, 25f, 130f));
        }

        /// A locker on the floor is something you bump into.
        IEnumerator Settle(GameObject go)
        {
            yield return new WaitForSeconds(1.2f);
            if (go) Sfx.Play(stuff == Stuff.Wood ? "WoodBreak" : "MetalBreak", go.transform.position, 0.5f, 45f, 0.2f);
        }
    }
}
