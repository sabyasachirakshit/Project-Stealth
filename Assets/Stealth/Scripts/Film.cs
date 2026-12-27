using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// The two films in the open: how Aanya gets there, and how she gets away. Seen from outside, Space skips them.
    public class Film : MonoBehaviour
    {
        public Camera eye;
        public GuardBody aanya;
        public GameObject backpack;      // the parachute, before it opens
        public Transform chute;
        public HeliRig heli;             // the one that brings her
        public Transform home;           // the pad where it starts
        public GameObject homeSet;
        public Transform landing;        // where the mission begins, facing the base
        public ExtractionHeli ride;      // the one that takes her away
        public Vector3 sitHips;          // hips when sitting, against the feet marker
        public Light key;

        Canvas over;
        Image fade;
        Text words, who, skip, big, small;
        AudioSource voice, wind;
        Action done;
        IEnumerator run;
        float leaving, talkUntil;
        bool running, talks;
        readonly float[] wave = new float[256];
        HeliRig craft;
        /// Which shot is on. Used by the self-test.
        public int At { get; private set; }

        const float T = 0.0001f;

        public void Arrive(Action then) { Begin(then, Arrival()); }
        public void Leave(Action then) { Begin(then, Departure()); }

        void Begin(Action then, IEnumerator what)
        {
            done = then; run = what; running = true; leaving = 0f; At = -1;
            gameObject.SetActive(true);
            Build();
            var p = PlayerController.Instance;
            if (p) { p.cam.enabled = false; p.weaponCamera.enabled = false; }
            PlanarReflection.Viewer = eye;
            eye.enabled = true;
            words.text = who.text = big.text = small.text = "";
            fade.color = Color.black;
        }

        void Build()
        {
            if (over) return;
            voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f;
            wind = gameObject.AddComponent<AudioSource>(); wind.clip = Sfx.Get("Night"); wind.loop = true; wind.volume = 0f; wind.spatialBlend = 0f; wind.Play();
            over = new GameObject("Film words").AddComponent<Canvas>();
            over.transform.SetParent(transform, false);
            over.renderMode = RenderMode.ScreenSpaceOverlay;
            over.sortingOrder = 80;
            var s = over.gameObject.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 0.5f;
            Transform o = over.transform;
            Stretch(Img(o, Color.black), 0f, 0.885f, 1f, 1f);
            Stretch(Img(o, Color.black), 0f, 0f, 1f, 0.165f);
            who = Txt(o, 21, new Color(1f, 0.78f, 0.36f), TextAnchor.LowerCenter); Stretch(who, 0.1f, 0.118f, 0.9f, 0.156f);
            words = Txt(o, 31, new Color(0.95f, 0.96f, 0.93f), TextAnchor.UpperCenter); Stretch(words, 0.13f, 0.012f, 0.87f, 0.112f);
            skip = Txt(o, 20, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleRight); Stretch(skip, 0.7f, 0.91f, 0.97f, 0.975f); skip.text = "SPACE  skip";
            fade = Img(o, Color.black); Stretch(fade, 0f, 0f, 1f, 1f);
            big = Txt(o, 92, Color.white, TextAnchor.MiddleCenter); Stretch(big, 0f, 0.48f, 1f, 0.66f);
            small = Txt(o, 34, new Color(1f, 0.76f, 0.32f), TextAnchor.MiddleCenter); Stretch(small, 0f, 0.41f, 1f, 0.48f);
        }

        static void Stretch(Graphic g, float x0, float y0, float x1, float y1)
        {
            var r = g.rectTransform;
            r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero;
        }
        static Image Img(Transform parent, Color c) { var i = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>(); i.transform.SetParent(parent, false); i.color = c; i.raycastTarget = false; return i; }
        static Text Txt(Transform parent, int size, Color c, TextAnchor side)
        {
            var w = new GameObject("Text", typeof(RectTransform)).AddComponent<UiText>();
            w.transform.SetParent(parent, false);
            w.fontSize = size; w.color = c; w.alignment = side; w.raycastTarget = false; w.supportRichText = true; w.verticalOverflow = VerticalWrapMode.Overflow; w.horizontalOverflow = size > 60 ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
            return w;
        }

        // ---------------------------------------------------------------- running it

        void LateUpdate()
        {
            if (!running) return;
            var m = MissionManager.Instance;
            if (!m || m.State != MissionState.Cutscene) { Stop(false); return; }
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && leaving <= 0f && At >= 0) leaving = T;
            Talk();
            if (leaving > 0f)
            {
                leaving += Time.deltaTime / 0.6f;
                fade.color = new Color(0f, 0f, 0f, Mathf.Max(fade.color.a, leaving));
                voice.volume = 1f - leaving;
                if (leaving >= 1f) { Stop(true); return; }
            }
            if (!Step(run)) Stop(true);
        }

        /// Runs nested routines within one frame, so there is never an empty picture between two shots.
        IEnumerator inner;
        bool Step(IEnumerator r)
        {
            while (true)
            {
                if (inner != null) { if (inner.MoveNext()) return true; inner = null; }
                if (!r.MoveNext()) return false;
                if (r.Current is IEnumerator next) { inner = next; continue; }
                return true;
            }
        }

        void Stop(bool call)
        {
            running = false;
            inner = null;
            voice.Stop(); wind.Stop();
            eye.enabled = false;
            aanya.transform.SetParent(transform, true);
            PlanarReflection.Viewer = null;
            if (homeSet) homeSet.SetActive(false);
            if (heli) heli.gameObject.SetActive(false);
            var p = PlayerController.Instance;
            if (p) { p.cam.enabled = true; p.weaponCamera.enabled = true; }
            gameObject.SetActive(false);
            var then = done; done = null;
            if (call) then?.Invoke();
        }

        void Say(string name, string clip, string text, bool hers)
        {
            var c = Sfx.Get(clip);
            voice.clip = c; voice.volume = 1f;
            if (c) voice.Play();
            words.text = text; who.text = name; talks = hers;
            talkUntil = Time.time + (c ? c.length : 1f + text.Length * 0.06f) + 0.5f;
        }

        void Talk()
        {
            if (Time.time > talkUntil && words.text.Length > 0) { words.text = who.text = ""; talks = false; }
            float loud = 0f;
            if (talks && voice.isPlaying) { voice.GetOutputData(wave, 0); foreach (float x in wave) loud += x * x; loud = Mathf.Sqrt(loud / wave.Length); }
            aanya.talk = Mathf.Lerp(aanya.talk, Mathf.Clamp01(loud * 5.5f), 1f - Mathf.Exp(-20f * Time.deltaTime));
        }

        IEnumerator Shot(float secs, Action<float, float> frame, float fadeIn = 0f, float fadeOut = 0f)
        {
            At++;
            for (float t = 0f; t < secs; t += Time.deltaTime)
            {
                frame(t / secs, t);
                float a = fadeIn > 0f ? 1f - Mathf.Clamp01(t / fadeIn) : 0f;
                if (fadeOut > 0f) a = Mathf.Max(a, Mathf.Clamp01((t - secs + fadeOut) / fadeOut));
                if (leaving <= 0f) fade.color = new Color(0f, 0f, 0f, a);
                yield return null;
            }
        }

        void Look(Vector3 from, Vector3 to, float fov, float shake = 0.02f)
        {
            float s = Time.time;
            from += new Vector3(Mathf.PerlinNoise(s * 0.7f, 1f) - 0.5f, Mathf.PerlinNoise(2f, s * 0.8f) - 0.5f, Mathf.PerlinNoise(s * 0.6f, 5f) - 0.5f) * shake;
            if (Terrain.activeTerrain) from.y = Mathf.Max(from.y, Terrain.activeTerrain.SampleHeight(from) + Terrain.activeTerrain.transform.position.y + 0.35f);
            eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            eye.fieldOfView = fov;
        }

        /// A soft light from the camera's side, so her face never sinks into the night.
        void Key(Vector3 at, float power, Color c) { key.enabled = power > 0f; key.transform.position = at; key.intensity = power * Mathf.Lerp(0.07f, 1f, DayCycle.Instance ? DayCycle.Instance.Night : 1f); key.color = c; }
        static readonly Color Warm = new Color(1f, 0.86f, 0.70f), Cold = new Color(0.62f, 0.78f, 1f), RedLamp = new Color(1f, 0.22f, 0.12f);

        static float S(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        static float S(float t, float a, float b) => S((t - a) / (b - a));
        static readonly RaycastHit[] below = new RaycastHit[24];
        /// The floor under a point. Helicopters and trees do not count.
        float Ground(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 60f, p.z), Vector3.down, below, 200f, 1 << 0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                if (ride && below[i].collider.transform.IsChildOf(ride.body) || !(below[i].collider is TerrainCollider || below[i].collider.name == "Pad")) continue;
                best = Mathf.Max(best, below[i].point.y);
            }
            return best > float.MinValue ? best : p.y;
        }

        void Stand(Vector3 at, Vector3 way, float speed)
        {
            aanya.sitting = false; aanya.fly = 0f; aanya.risers = false; aanya.handsUp = 0f;
            aanya.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
            aanya.speed = speed; aanya.velocity = way * speed;
        }

        /// In the open door, legs outside.
        void Sit(float down)
        {
            aanya.transform.SetParent(craft.transform, true);
            aanya.speed = 0f; aanya.velocity = Vector3.zero; aanya.crouch = 0f;
            aanya.sitting = down > 0.02f;
            Quaternion out_ = Quaternion.Euler(0f, 90f, 0f);
            Vector3 seat = new Vector3(0.98f, 1.13f, -0.45f) - out_ * sitHips, stand = new Vector3(0.62f, 1.0f, -0.45f);
            aanya.transform.localRotation = out_;
            aanya.transform.localPosition = Vector3.Lerp(stand, seat, S(down));
        }

        // ---------------------------------------------------------------- how she gets there

        IEnumerator Arrival()
        {
            craft = heli;
            homeSet.SetActive(true);
            heli.gameObject.SetActive(true);
            heli.transform.SetPositionAndRotation(home.position, home.rotation);
            heli.power = 1f; heli.wash = true;
            backpack.SetActive(true);
            chute.gameObject.SetActive(false);
            aanya.transform.SetParent(transform, true);
            aanya.crouch = 0f;
            Vector3 door = heli.transform.TransformPoint(new Vector3(1.95f, 0f, -0.45f)), start = heli.transform.TransformPoint(new Vector3(12.5f, 0f, -3.5f)), way = Vector3.ProjectOnPlane(door - start, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, way);
            float long_ = Vector3.Distance(start, door);

            // behind her, across the pad, into the noise
            yield return Shot(5.2f, (k, t) =>
            {
                Vector3 at = start + way * (long_ * 0.74f * k); at.y = Ground(at);
                Stand(at, way, 1.55f);
                Look(at - way * Mathf.Lerp(2.7f, 2.2f, k) + side * Mathf.Lerp(0.95f, 0.65f, k) + Vector3.up * Mathf.Lerp(1.35f, 1.62f, k), at + way * 3.2f + Vector3.up * 1.5f, 50f, 0.05f);
                Key(at - way * 1.6f + side * 1.8f + Vector3.up * 2.3f, 9f, Warm);
                if (t > 1.2f && t - Time.deltaTime <= 1.2f) Say("COLONEL HALE", "Film1", "From here on you are a ghost, Aanya. No name. No flag. Nobody was ever there.", false);
            }, 1.4f);

            // her face
            yield return Shot(5.0f, (k, t) =>
            {
                Vector3 at = start + way * (long_ * 0.74f + Mathf.Min(1.1f, t * 0.45f)); at.y = Ground(at);
                Stand(at, way, t < 2.4f ? 1.1f : 0f);
                Vector3 face = aanya.Head.position + Vector3.up * 0.03f;
                Look(face + way * Mathf.Lerp(1.45f, 1.05f, k) - side * 0.42f + Vector3.down * 0.02f, face + Vector3.down * 0.03f, 34f, 0.02f);
                Key(face + way * 1.1f + side * 0.9f + Vector3.up * 0.55f, 1.2f, Warm);
                if (t > 2.6f && t - Time.deltaTime <= 2.6f) Say("AANYA", "Film2", "That is how I like it.", true);
            });

            // up and away
            Vector3 pad = home.position;
            yield return Shot(4.4f, (k, t) =>
            {
                float lift = S(t, 0.5f, 5.6f);
                heli.transform.SetPositionAndRotation(pad + Vector3.up * (22f * lift * lift) + home.forward * (30f * lift * lift * lift), home.rotation * Quaternion.Euler(9f * S(t, 1.8f, 4f), 0f, Mathf.Sin(t * 1.3f) * 1.5f));
                Sit(1f);
                Look(pad + home.right * 9.5f + home.forward * 7.5f + Vector3.up * 0.9f, heli.transform.TransformPoint(new Vector3(0f, 1.9f, 0f)), 54f, 0.12f);
                Key(heli.transform.TransformPoint(new Vector3(3.4f, 2.4f, 0.4f)), 8f, Warm);
            });

            // over the mountains
            Vector3 drop = landing.position, dir = landing.forward;
            drop.y = Ground(landing.position);
            Vector3 air = drop + Vector3.up * 190f;
            Vector3 track = Quaternion.Euler(0f, 62f, 0f) * dir;
            homeSet.SetActive(false);
            yield return Shot(5.6f, (k, t) =>
            {
                Vector3 at = air - track * (46f * (5.6f + 3.4f - t)) + Vector3.up * Mathf.Sin(t * 0.8f) * 1.5f;
                heli.wash = false;
                heli.transform.SetPositionAndRotation(at, Quaternion.LookRotation(track) * Quaternion.Euler(8f, 0f, Mathf.Sin(t * 0.7f) * 4f));
                Sit(1f);
                Vector3 r = Vector3.Cross(Vector3.up, track);
                Look(at + track * Mathf.Lerp(17f, 4f, S(k)) + r * Mathf.Lerp(15f, 10.5f, S(k)) + Vector3.up * Mathf.Lerp(6.5f, 2.2f, S(k)), at + Vector3.up * 1.7f, 44f, 0.25f);
                Key(at + r * 4.2f + Vector3.up * 2.4f, 12f, Cold);
                wind.volume = 0.25f;
                if (t > 0.5f && t - Time.deltaTime <= 0.5f) Say("PILOT", "Film3", "Ghost, thirty seconds to drop. It is dark, wet and ugly down there.", false);
            });

            // in the red light of the door, and out
            yield return Shot(3.4f, (k, t) =>
            {
                Vector3 at = air - track * (46f * (3.4f - t) * (1f - 0.55f * S(t, 1.6f, 3.4f)));
                heli.transform.SetPositionAndRotation(at, Quaternion.LookRotation(track) * Quaternion.Euler(5f, 0f, 1f));
                Sit(1f);
                Transform h = heli.transform;
                Vector3 face = aanya.Head.position;
                Look(h.TransformPoint(new Vector3(Mathf.Lerp(2.75f, 2.45f, k), 1.98f, 1.05f)), face + Vector3.down * 0.10f, 42f, 0.05f);
                Key(h.TransformPoint(new Vector3(2.0f, 2.35f, 0.55f)), 1.6f, Color.Lerp(RedLamp, Warm, 0.35f));
                if (t > 1.0f && t - Time.deltaTime <= 1.0f) Say("AANYA", "Film4", "Perfect.", true);
            });

            aanya.transform.SetParent(transform, true);
            Vector3 jump = heli.transform.TransformPoint(new Vector3(1.6f, 0.9f, -0.45f)), out2 = heli.transform.right;
            Vector3 Fall(float t) => jump + out2 * (3.2f * t) + track * (9f * t) + Vector3.down * (0.5f * 9f * t * t);
            yield return Shot(2.6f, (k, t) =>
            {
                heli.transform.position += track * (21f * Time.deltaTime);
                Vector3 at = Fall(t);
                aanya.sitting = false; aanya.speed = 0f; aanya.fly = S(t, 0.1f, 0.7f);
                Quaternion upright = Quaternion.LookRotation(out2), flat = Quaternion.LookRotation(Vector3.down, (track + out2 * 0.3f).normalized);
                aanya.transform.SetPositionAndRotation(at, Quaternion.Slerp(upright, flat, S(t, 0.15f, 1.0f)));
                Look(jump + out2 * 5.5f - track * 3.4f + Vector3.up * 1.4f, Vector3.Lerp(heli.transform.TransformPoint(new Vector3(0.6f, 1.6f, -0.4f)), at, S(t, 0.1f, 0.8f)), 52f, 0.16f);
                Key(at + out2 * 3f + Vector3.up * 1.5f, 18f, Cold);
                wind.volume = 0.5f;
            });

            // the base far below
            yield return Shot(3.6f, (k, t) =>
            {
                heli.gameObject.SetActive(false);
                Vector3 at = Vector3.Lerp(drop - dir * 42f + Vector3.up * 150f, drop - dir * 34f + Vector3.up * 96f, k);
                aanya.fly = 1f;
                Quaternion flat = Quaternion.LookRotation(Vector3.down, dir) * Quaternion.Euler(-14f + Mathf.Sin(t * 2.1f) * 4f, Mathf.Sin(t * 1.6f) * 7f, 0f);
                aanya.transform.SetPositionAndRotation(at, flat);
                Look(at - dir * 3.3f + Vector3.up * Mathf.Lerp(3.4f, 2.3f, k) + Vector3.Cross(Vector3.up, dir) * 0.9f, at + dir * 9f + Vector3.down * 7f, 60f, 0.22f);
                Key(at + Vector3.up * 2.6f - dir * 1.6f, 16f, Cold);
                wind.volume = 0.8f;
            });

            // the parachute
            chute.gameObject.SetActive(true);
            backpack.SetActive(false);
            Sfx.Play2D("Throw", 0.9f, 0f); Sfx.Play2D("CoverOpen", 0.7f, 0f);
            yield return Shot(5.4f, (k, t) =>
            {
                float open = S(t, 0f, 0.9f);
                Vector3 at = Vector3.Lerp(drop - dir * 58f + Vector3.up * 62f, drop - dir * 17f + Vector3.up * 15f, k) + Vector3.up * (4f * (1f - open));
                Hang(at, dir, t, open);
                Vector3 r = Vector3.Cross(Vector3.up, dir);
                Look(at - dir * Mathf.Lerp(16.5f, 12.5f, k) + r * Mathf.Lerp(-8f, 4.5f, S(k)) + Vector3.up * Mathf.Lerp(5.0f, 3.2f, k), at + dir * 5f + Vector3.up * 3.5f, 62f, 0.12f);
                Key(at - dir * 4.5f + r * 2f + Vector3.up * 3.2f, 34f, Cold);
                wind.volume = Mathf.Lerp(0.8f, 0.35f, k);
            });

            // down
            yield return Shot(3.6f, (k, t) =>
            {
                float land = S(t / 1.5f);
                Vector3 at = Vector3.Lerp(drop - dir * 6.5f + Vector3.up * 5.2f, drop, t / 1.5f);
                at.y = Mathf.Max(at.y, Ground(at));
                bool on = t >= 1.5f;
                if (!on) Hang(at, dir, t, 1f);
                else
                {
                    if (t - Time.deltaTime < 1.5f) { Sfx.Play2D("BodyFall", 0.5f); Fx.Burst(at, Vector3.up, new Color(0.4f, 0.36f, 0.3f, 0.5f), 10, 2f, 0.6f, 1.4f, 0f, Fx.Lib.smoke, 80f, 2f); aanya.crouch = 1f; }
                    Stand(at, dir, 0f);
                    aanya.crouch = t < 2.6f ? 1f : 0f;
                    // the cloth sinks down behind her
                    float f = S(t, 1.5f, 3.3f);
                    chute.SetPositionAndRotation(at - dir * (2.2f * f) + Vector3.up * (1.25f - 1.0f * f), Quaternion.LookRotation(dir) * Quaternion.Euler(-78f * f, 0f, 6f * f));
                    chute.localScale = new Vector3(1f - 0.25f * f, 1f - 0.35f * f, 1f);
                }
                Vector3 r = Vector3.Cross(Vector3.up, dir);
                Vector3 cam = drop + dir * 4.6f + r * 2.1f; cam.y = Ground(cam) + 0.75f;
                Look(cam, Vector3.Lerp(at + Vector3.up * 1.4f, drop + Vector3.up * 1.1f, land), 50f, 0.04f);
                Key(drop + dir * 1.8f - r * 1.6f + Vector3.up * 2.3f, 7f, Cold);
                wind.volume = 0.3f;
            });

            // she looks at what waits for her, and you look with her
            big.text = "";
            yield return Shot(5.6f, (k, t) =>
            {
                chute.gameObject.SetActive(t < 0.6f);
                aanya.crouch = 0f;
                Stand(drop, dir, 0f);
                Vector3 r = Vector3.Cross(Vector3.up, dir), face = aanya.Head.position + Vector3.up * 0.04f;
                float round = S(t, 1.3f, 5.4f), a = Mathf.Lerp(28f, 196f, round), far = Mathf.Lerp(1.55f, 0.55f, round * round);
                Vector3 from = face + Quaternion.AngleAxis(a, Vector3.up) * dir * far + Vector3.up * (0.05f + 0.16f * Mathf.Sin(round * Mathf.PI));
                Look(from, Vector3.Lerp(face, face + dir * 30f + Vector3.down * 2.5f, S(t, 3.3f, 5.2f)), Mathf.Lerp(36f, 60f, round), 0.02f);
                Key(face + dir * 1.2f - r * 0.9f + Vector3.up * 0.5f, 1.3f * (1f - S(t, 3.5f, 5f)), Cold);
                wind.volume = 0.3f * (1f - k);
                if (t > 0.5f && t - Time.deltaTime <= 0.5f) Say("AANYA", "Film5", "Ghost is on the ground. Moving in.", true);
            }, 0f, 0.7f);
            key.enabled = false;
            // the name of it
            big.text = "<b>SILENT OPS : GHOST</b>"; small.text = "Mission 1: Cold Wire";
            yield return Shot(2.4f, (k, t) => { fade.color = Color.black; float a = Mathf.Clamp01(t * 3f) * Mathf.Clamp01((2.4f - t) * 2.5f); big.color = new Color(1f, 1f, 1f, a); small.color = new Color(1f, 0.76f, 0.32f, a); }, 99999f);
            big.text = small.text = "";
        }

        void Hang(Vector3 at, Vector3 dir, float t, float open)
        {
            aanya.fly = 0f; aanya.speed = 0f; aanya.sitting = false; aanya.handsUp = 1f; aanya.risers = true; aanya.crouch = 0f;
            Quaternion swing = Quaternion.LookRotation(dir) * Quaternion.Euler(-10f + Mathf.Sin(t * 1.7f) * 4f, 0f, Mathf.Sin(t * 1.15f) * 6f);
            aanya.transform.SetPositionAndRotation(at, swing);
            chute.SetPositionAndRotation(at + swing * (Vector3.up * 1.30f), swing);
            chute.localScale = new Vector3(Mathf.Lerp(0.12f, 1f, open), Mathf.Lerp(0.75f, 1f, open), Mathf.Lerp(0.3f, 1f, open));
        }

        // ---------------------------------------------------------------- how she gets away

        IEnumerator Departure()
        {
            ride.Film();
            craft = ride.rig;
            heli.gameObject.SetActive(false);
            homeSet.SetActive(false);
            backpack.SetActive(false);
            chute.gameObject.SetActive(false);
            Transform h = ride.body;
            Vector3 pad = h.position;
            Quaternion turn = h.rotation;
            aanya.transform.SetParent(transform, true);
            aanya.crouch = 0f;
            Vector3 door = h.TransformPoint(new Vector3(1.95f, 0f, -0.45f)), start = h.TransformPoint(new Vector3(10.5f, 0f, 2.6f)), way = Vector3.ProjectOnPlane(door - start, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, way);
            float long_ = Vector3.Distance(start, door);

            yield return Shot(2.7f, (k, t) =>
            {
                Vector3 at = start + way * (long_ * k); at.y = Ground(at);
                Stand(at, way, 3.6f);
                Look(at - way * 3.0f - side * 1.5f + Vector3.up * 1.15f, at + way * 2.6f + Vector3.up * 1.35f, 56f, 0.14f);
                Key(at - way * 1.2f - side * 1.8f + Vector3.up * 2.2f, 9f, Warm);
            }, 0.7f);

            yield return Shot(7.6f, (k, t) =>
            {
                Sit(1f);
                if (craft.door) craft.door.intensity = 1.5f; // a face needs less light than a doorstep
                craft.cabin.intensity = 5f;
                h.position = pad + Vector3.up * (0.004f * Mathf.Sin(Time.time * 17f));
                Vector3 face = aanya.Head.position;
                Look(h.TransformPoint(new Vector3(Mathf.Lerp(3.5f, 2.75f, S(k)), 1.95f, Mathf.Lerp(1.5f, 0.75f, S(k)))), face + Vector3.down * 0.12f, 38f, 0.03f);
                Key(h.TransformPoint(new Vector3(3.2f, 2.5f, 0.9f)), 0.9f, Warm);
                if (t > 0.6f && t - Time.deltaTime <= 0.6f) Say("COLONEL HALE", "Film7", "Ghost, report.", false);
                if (t > 2.9f && t - Time.deltaTime <= 2.9f) Say("AANYA", "Film8", "Codes sent. Fuel gone. They never knew my name.", true);
            });

            Vector3 home2 = pad + new Vector3(0f, 0f, 0f);
            Vector3 track = new Vector3(0.35f, 0f, 0.94f).normalized;
            Vector3 Path(float t) { float u = S(t, 0.2f, 3.6f), v = Mathf.Max(0f, t - 2.4f); return home2 + Vector3.up * (19f * u + 12f * v) + track * (3.2f * v * v); }
            Quaternion Turned(float t) => Quaternion.Slerp(turn, Quaternion.LookRotation(track), S(t, 1.8f, 4.6f)) * Quaternion.Euler(13f * S(t, 3f, 5f), 0f, -7f * Mathf.Sin(Mathf.Clamp01((t - 2f) / 3f) * Mathf.PI));
            yield return Shot(4.6f, (k, t) =>
            {
                h.SetPositionAndRotation(Path(t), Turned(t));
                Sit(1f);
                Vector3 cam = pad + turn * new Vector3(9.5f, 0f, 9f); cam.y = Ground(cam) + 0.85f;
                Look(cam, h.TransformPoint(new Vector3(0f, 1.8f, 0f)), 54f, 0.16f);
                if (craft.door) craft.door.intensity = 7f;
                Key(h.TransformPoint(new Vector3(3.6f, 2.4f, 0f)), 6f, Warm);
            });
            yield return Shot(5.6f, (k, t) =>
            {
                float s = t + 4.6f;
                h.SetPositionAndRotation(Path(s), Turned(s));
                craft.wash = false;
                Sit(1f);
                Vector3 r = Vector3.Cross(Vector3.up, track);
                Vector3 at = h.position;
                // she looks back, and there it burns
                Look(at + track * Mathf.Lerp(9f, 15f, k) + r * Mathf.Lerp(11f, 8f, k) + Vector3.up * Mathf.Lerp(3f, 6f, k), Vector3.Lerp(at + Vector3.up * 1.6f, at - track * 8f + Vector3.down * 3f, S(k)), 50f, 0.2f);
                Key(at + r * 4f + track * 1.5f + Vector3.up * 2.4f, 10f, Warm);
                if (t > 1.0f && t - Time.deltaTime <= 1.0f) Say("COLONEL HALE", "Film9", "Good work, Aanya. Come home.", false);
            }, 0f, 1.4f);
            key.enabled = false;
        }
    }
}
