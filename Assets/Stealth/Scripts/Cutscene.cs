using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    /// The briefing at headquarters, before the first attempt. Space skips it.
    public class Cutscene : MonoBehaviour
    {
        public enum Shot { Room, Chief, Screen, Agent, Her, Enter, Him, Hers, Phone, Both }

        [Serializable]
        public class Line
        {
            [TextArea] public string text;
            public string clip;
            public bool agent;           // you are speaking
            public bool friend;          // Kabir is speaking
            public int hand;             // the phone: 0 not there, 1 he holds it out, 2 she reads it, 3 she has lowered it
            public int live;             // what the phone shows: 0 nothing, 1 a camera, 2 a sentry gun
            public Shot shot;
            public string title;         // on the wall screen
            public Vector3 place;        // where the map looks
            public float metres = 420f;  // how much of the map it shows
            public Vector3[] marks;
            public float after;          // a pause when it is said
        }

        public Camera eye;
        public GuardBody chief;
        public GuardBody aanya;
        public GuardBody kabir;          // he builds things that open other people's computers
        public Transform phone;
        public Renderer phoneGlass;
        public Light kabirLight, phoneLight;
        public Transform wallScreen;     // a 4.4 x 2.4 m panel, its face toward -z
        public Line[] lines;
        public Sprite ring, dot;
        public string speaker = "COLONEL HALE", you = "AANYA", friendName = "KABIR";

        Action done;
        Canvas over, wall;
        Image fade, barTop, barLow;
        Text words, who, skip, place, title, small;
        RawImage map;
        RectTransform mapFrame;
        readonly Image[] marks = new Image[6];
        AudioSource voice, room;
        Font font;
        int at;
        float t, length, blend, leaving;
        Vector2 mapAt;
        float mapWide;
        readonly float[] wave = new float[256];
        bool running;
        public bool Running => running;
        /// For the self-test: go on with this line.
        public void Jump(int line) { at = line - 1; t = length; voice.Stop(); fade.color = Color.clear; }
        /// The line that is being spoken. Used by the self-test.
        public int At => at;

        void Awake() { gameObject.SetActive(running); }

        public void Play(Action then)
        {
            done = then;
            running = true;
            gameObject.SetActive(true);
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            var p = FindAnyObjectByType<PlayerController>();
            if (p) { p.cam.enabled = false; p.weaponCamera.enabled = false; }
            VolumetricFogFeature.Strength = 0f;
            eye.enabled = true;
            at = -1;
            t = leaving = 0f;
            length = 1.6f; // black, then the door
            mapWide = 420f;
            second = false;
            if (chief) chief.gameObject.SetActive(true);
            if (kabir) kabir.gameObject.SetActive(false);
            if (phone) phone.gameObject.SetActive(false);
            if (kabirLight) kabirLight.enabled = phoneLight.enabled = false;
            if (aanya) { herHome = aanya.transform.localPosition; herTurn = aanya.transform.localRotation; aanya.device = null; aanya.grip = 0; }
        }

        void Build()
        {
            if (over) return;
            voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 0f;
            room = gameObject.AddComponent<AudioSource>();
            room.clip = Sfx.Get("Generator");
            room.loop = true; room.volume = 0.05f; room.pitch = 0.7f; room.spatialBlend = 0f;
            room.Play();

            over = new GameObject("Cutscene words").AddComponent<Canvas>();
            over.transform.SetParent(transform, false);
            over.renderMode = RenderMode.ScreenSpaceOverlay;
            over.sortingOrder = 80;
            var s = over.gameObject.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 0.5f;
            Transform o = over.transform;
            barTop = Img(o, "Bar", null, Color.black); Stretch(barTop, 0f, 0.885f, 1f, 1f);
            barLow = Img(o, "Bar", null, Color.black); Stretch(barLow, 0f, 0f, 1f, 0.165f);
            who = Txt(o, 21, new Color(1f, 0.78f, 0.36f), TextAnchor.LowerCenter); Stretch(who, 0.1f, 0.118f, 0.9f, 0.156f);
            words = Txt(o, 31, new Color(0.95f, 0.96f, 0.93f), TextAnchor.UpperCenter); Stretch(words, 0.13f, 0.012f, 0.87f, 0.112f);
            place = Txt(o, 25, new Color(0.95f, 0.96f, 0.93f), TextAnchor.UpperLeft); Stretch(place, 0.045f, 0.76f, 0.6f, 0.855f);
            place.text = "<b>TEAM HEADQUARTERS</b>\n<size=20><color=#9fb0a6>Six hours before launch</color></size>";
            skip = Txt(o, 20, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleRight); Stretch(skip, 0.7f, 0.91f, 0.97f, 0.975f);
            skip.text = "SPACE  skip";
            fade = Img(o, "Fade", null, Color.black); Stretch(fade, 0f, 0f, 1f, 1f);

            // the picture on the wall
            wall = new GameObject("Wall picture").AddComponent<Canvas>();
            wall.transform.SetParent(wallScreen, false);
            wall.renderMode = RenderMode.WorldSpace;
            var wr = (RectTransform)wall.transform;
            wr.sizeDelta = new Vector2(1100f, 600f);
            wr.localScale = Vector3.one * (4.36f / 1100f);
            wr.localPosition = new Vector3(0f, 0f, -0.035f);
            var frame = Img(wall.transform, "Frame", null, new Color(0.03f, 0.05f, 0.05f)); Stretch(frame, 0f, 0f, 1f, 1f);
            frame.gameObject.AddComponent<Mask>();
            mapFrame = frame.rectTransform;
            map = new GameObject("Map", typeof(RectTransform)).AddComponent<RawImage>();
            map.transform.SetParent(frame.transform, false);
            map.raycastTarget = false;
            var hud = FindAnyObjectByType<Hud>();
            map.texture = hud ? hud.mapPicture : null;
            map.color = new Color(0.66f, 0.90f, 0.86f);
            for (int i = 0; i < marks.Length; i++) marks[i] = Img(frame.transform, "Mark", ring, Color.red);
            for (int i = 1; i < 11; i++) { var l = Img(frame.transform, "Grid", null, new Color(0.6f, 1f, 0.9f, 0.07f)); l.rectTransform.sizeDelta = new Vector2(2f, 600f); l.rectTransform.anchoredPosition = new Vector2(-550f + i * 100f, 0f); }
            for (int i = 1; i < 6; i++) { var l = Img(frame.transform, "Grid", null, new Color(0.6f, 1f, 0.9f, 0.07f)); l.rectTransform.sizeDelta = new Vector2(1100f, 2f); l.rectTransform.anchoredPosition = new Vector2(0f, -300f + i * 100f); }
            var strip = Img(frame.transform, "Strip", null, new Color(0.01f, 0.025f, 0.03f, 0.85f)); Stretch(strip, 0f, 0.85f, 1f, 1f);
            title = Txt(frame.transform, 46, new Color(1f, 0.80f, 0.38f), TextAnchor.MiddleLeft); Stretch(title, 0.03f, 0.85f, 0.98f, 1f);
            small = Txt(frame.transform, 22, new Color(0.6f, 0.95f, 0.88f, 0.8f), TextAnchor.LowerRight); Stretch(small, 0.4f, 0.02f, 0.98f, 0.10f);
            small.text = "SATELLITE 04      LIVE      TOP SECRET";
        }

        static void Stretch(Graphic g, float x0, float y0, float x1, float y1)
        {
            var r = g.rectTransform;
            r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        static Image Img(Transform parent, string name, Sprite s, Color c)
        {
            var i = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            i.transform.SetParent(parent, false);
            i.sprite = s; i.color = c; i.raycastTarget = false;
            return i;
        }

        Text Txt(Transform parent, int size, Color c, TextAnchor side)
        {
            var w = new GameObject("Text", typeof(RectTransform)).AddComponent<UiText>();
            w.transform.SetParent(parent, false);
            w.font = font; w.fontSize = size; w.color = c; w.alignment = side; w.raycastTarget = false; w.supportRichText = true;
            w.verticalOverflow = VerticalWrapMode.Overflow;
            return w;
        }

        void Update()
        {
            if (!running) return;
            if (MissionManager.Instance && MissionManager.Instance.State != MissionState.Cutscene) { Stop(); return; } // the self-test starts the mission by itself
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) && leaving <= 0f) leaving = 0.001f;
            t += dt;
            blend += dt;
            if (leaving <= 0f && t >= length) Next();
            if (leaving > 0f)
            {
                leaving += dt / 0.7f;
                voice.volume = Mathf.Clamp01(1f - leaving);
                if (leaving >= 1f) { Stop(); return; }
            }
            bool enter = at >= 0 && at < lines.Length && lines[at].shot == Shot.Enter;
            // between the colonel and Kabir some minutes go by
            float dark = at < 0 ? 1f - Mathf.Clamp01((t - 0.4f) / 1.2f) : enter ? 1f - Mathf.Clamp01((t - 0.5f) / 0.9f) : at + 1 < lines.Length && lines[at + 1].shot == Shot.Enter ? Mathf.Clamp01((t - length + 0.6f) / 0.5f) : 0f;
            fade.color = new Color(0f, 0f, 0f, Mathf.Max(leaving, dark));
            place.enabled = at <= 0 && !(at == 0 && t > 3.4f) || enter && t < 5f;
            place.color = new Color(0.95f, 0.96f, 0.93f, enter ? Mathf.Clamp01((t - 0.9f) * 2f) * Mathf.Clamp01(5f - t) : at <= 0 ? Mathf.Clamp01(at < 0 ? (t - 0.7f) * 2f : 1f - (t - 2.6f)) : 0f);
            if (enter && !late) { late = true; place.text = "<b>TEAM HEADQUARTERS</b>\n<size=20><color=#9fb0a6>Ten minutes later</color></size>"; }
            Meet();
            Film();
            Act();
        }

        void Next()
        {
            at++;
            t = 0f;
            if (at >= lines.Length) { leaving = 0.001f; words.text = who.text = ""; return; }
            var l = lines[at];
            if (at == 0 || lines[at - 1].shot != l.shot) blend = 0f;
            var clip = Sfx.Get(l.clip);
            voice.clip = clip;
            float wait = l.shot == Shot.Enter ? 2.7f : 0f; // he has to come in first
            if (clip) voice.PlayDelayed(wait);
            length = (clip ? clip.length : 1.2f + l.text.Length * 0.055f) + 0.45f + wait + l.after;
            words.text = l.text;
            who.text = l.agent ? you : l.friend ? friendName : speaker;
        }

        void Film()
        {
            var l = lines[Mathf.Clamp(at, 0, lines.Length - 1)];
            Transform r = transform;
            Vector3 face = chief && chief.Head ? r.InverseTransformPoint(chief.Head.position) : new Vector3(1.6f, 1.65f, 2.2f);
            float k = Mathf.Clamp01(blend / 9f);
            Vector3 from, to;
            float fov;
            switch (l.shot)
            {
                case Shot.Chief: from = Vector3.Lerp(new Vector3(0.62f, 1.60f, 0.45f), new Vector3(0.80f, 1.62f, 0.78f), k); to = face + new Vector3(-0.10f, -0.03f, 0f); fov = 33f; break;
                case Shot.Screen: from = Vector3.Lerp(new Vector3(-0.75f, 1.66f, -1.5f), new Vector3(-0.40f, 1.74f, -0.75f), Mathf.Clamp01(blend / 24f)); to = new Vector3(Mathf.Lerp(0.15f, -0.05f, k), 1.74f, 3.3f); fov = 50f; break;
                case Shot.Her:
                {
                    // her face over the colonel's table
                    Vector3 her = aanya && aanya.Head ? r.InverseTransformPoint(aanya.Head.position) : new Vector3(-0.55f, 1.62f, -1.75f);
                    from = Vector3.Lerp(new Vector3(0.62f, 1.60f, -0.55f), new Vector3(0.34f, 1.62f, -0.78f), k * 1.5f); to = her + new Vector3(0.05f, -0.03f, 0f); fov = 32f; break;
                }
                case Shot.Agent: from = Vector3.Lerp(new Vector3(-1.45f, 1.62f, -2.75f), new Vector3(-1.25f, 1.64f, -2.5f), k); to = face + new Vector3(-0.55f, -0.16f, 0f); fov = 44f; break;
                case Shot.Enter: from = Vector3.Lerp(new Vector3(1.05f, 1.66f, -2.75f), new Vector3(0.62f, 1.60f, -2.55f), Mathf.Clamp01(blend / 6f)); to = new Vector3(-2.3f, 1.42f, -1.80f); fov = 40f; break;
                case Shot.Him:
                {
                    Vector3 h = Place(kabir), a = Place(aanya), d = Vector3.ProjectOnPlane(h - a, Vector3.up).normalized, s1 = Vector3.Cross(Vector3.up, d);
                    from = a - d * Mathf.Lerp(0.66f, 0.56f, k) + s1 * 0.36f + Vector3.up * 0.03f; to = h + s1 * 0.10f - Vector3.up * 0.07f; fov = 34f; break;
                }
                case Shot.Hers:
                {
                    Vector3 h = Place(kabir), a = Place(aanya), d = Vector3.ProjectOnPlane(a - h, Vector3.up).normalized, s1 = Vector3.Cross(Vector3.up, d);
                    from = h - d * Mathf.Lerp(0.62f, 0.52f, k) - s1 * 0.38f + Vector3.up * 0.02f; to = a - s1 * 0.09f - Vector3.up * 0.07f; fov = 32f; break;
                }
                case Shot.Phone:
                {
                    // over her shoulder, on the glass
                    Vector3 a = Place(aanya), q = r.InverseTransformPoint(phone.position), d = (q - a).normalized, s1 = Vector3.Cross(Vector3.up, d).normalized;
                    from = q - d * Mathf.Lerp(0.33f, 0.30f, k) + s1 * 0.045f + Vector3.up * 0.030f; to = q - s1 * 0.006f; fov = 40f; break;
                }
                case Shot.Both:
                {
                    Vector3 h = Place(kabir), a = Place(aanya), mid = (h + a) * 0.5f;
                    float near = l.hand == 1 ? 0.24f : 0.12f; from = mid + new Vector3(0.22f, 0.02f - near * 0.4f, -1.30f) * Mathf.Lerp(1.12f, 1f, k * 2f); to = mid - Vector3.up * near; fov = l.hand == 1 ? 46f : 42f; break;
                }
                default: from = Vector3.Lerp(new Vector3(-3.55f, 2.05f, -2.95f), new Vector3(-2.3f, 1.72f, -2.5f), Mathf.SmoothStep(0f, 1f, (blend + (at < 0 ? 0f : 1.6f)) / 7f)); to = new Vector3(0.7f, 1.25f, 2.0f); fov = 54f; break;
            }
            // a hand-held breath
            float s = Time.unscaledTime;
            from += new Vector3(Mathf.PerlinNoise(s * 0.35f, 1f) - 0.5f, Mathf.PerlinNoise(2f, s * 0.4f) - 0.5f, 0f) * 0.028f;
            eye.transform.SetPositionAndRotation(r.TransformPoint(from), Quaternion.LookRotation(r.TransformPoint(to) - r.TransformPoint(from)));
            eye.fieldOfView = fov;
            eye.nearClipPlane = l.shot == Shot.Phone ? 0.19f : 0.05f; // looks out of her eyes, past her nose and the peak of her cap

            // the map glides to whatever he talks about
            float ease = 1f - Mathf.Exp(-1.9f * Time.unscaledDeltaTime);
            var hud = map.texture ? FindHud() : null;
            Vector3 area = hud ? hud.mapArea : new Vector3(116f, 6f, 600f);
            Vector2 want = l.metres > 300f && l.place == Vector3.zero ? new Vector2(24f, 46f) : new Vector2(l.place.x, l.place.z);
            if (at <= 0 && t < 0.1f) mapAt = want;
            mapAt = Vector2.Lerp(mapAt, want, ease);
            mapWide = Mathf.Lerp(mapWide, l.metres, ease);
            float pixels = 1100f / mapWide;
            map.rectTransform.sizeDelta = Vector2.one * area.z * pixels;
            map.rectTransform.anchoredPosition = (new Vector2(area.x, area.y) - mapAt) * pixels;
            int n = l.marks == null ? 0 : l.marks.Length;
            float beat = 1f + 0.16f * Mathf.Sin(s * 5f);
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i].enabled = i < n;
                if (i >= n) continue;
                marks[i].rectTransform.anchoredPosition = (new Vector2(l.marks[i].x, l.marks[i].z) - mapAt) * pixels;
                marks[i].rectTransform.sizeDelta = Vector2.one * (n > 1 ? 74f : 132f) * beat;
                marks[i].color = new Color(1f, n > 1 ? 0.25f : 0.72f, 0.18f, Mathf.Clamp01(t * 1.5f));
            }
            title.text = l.title;
        }

        Vector3 Place(GuardBody b) => b && b.Head ? transform.InverseTransformPoint(b.Head.position) + Vector3.up * 0.05f : new Vector3(-0.55f, 1.62f, -1.75f);

        // ---------------------------------------------------------------- Kabir

        bool second, late;
        Vector3 herHome;
        Quaternion herTurn;
        float stepAt;
        Camera lens;
        RenderTexture view;
        RawImage big;
        Material look, glass;
        int shows = -1;
        static readonly Vector3 Door = new Vector3(-4.75f, 0f, -1.92f), By = new Vector3(-1.62f, 0f, -1.88f);

        /// He comes in, gives her the phone, and tells her what it can do.
        void Meet()
        {
            if (at < 0 || at >= lines.Length || !kabir) return;
            var l = lines[at];
            if (l.shot == Shot.Enter && !second)
            {
                second = true; stepAt = 0f;
                if (chief) chief.gameObject.SetActive(false);
                kabir.gameObject.SetActive(true);
                kabir.transform.localPosition = Door;
                kabirLight.enabled = true;
                kabir.attentive = true; if (aanya) aanya.attentive = true;
            }
            if (!second) return;
            float dt = Time.deltaTime;
            Vector3 was = kabir.transform.localPosition, now = l.shot == Shot.Enter && t < 0.3f ? Door : Vector3.MoveTowards(was, By, dt * Mathf.Min(1.5f, 0.35f + Vector3.Distance(was, By) * 1.6f));
            kabir.transform.localPosition = now;
            Vector3 way = Vector3.ProjectOnPlane((aanya ? aanya.transform.localPosition : Vector3.zero) - now, Vector3.up);
            kabir.transform.localRotation = Quaternion.LookRotation(way);
            float pace = dt > 0f ? (now - was).magnitude / dt : 0f;
            kabir.speed = pace; kabir.velocity = kabir.transform.forward * pace;
            if (pace > 0.4f && Time.unscaledTime > stepAt) { stepAt = Time.unscaledTime + 0.52f; Sfx.Play2D(Sfx.Any("Step", 4), 0.25f, 0.1f); }
            // she turns round when she hears him
            if (aanya) aanya.transform.localRotation = Quaternion.RotateTowards(aanya.transform.localRotation, Quaternion.LookRotation(-way), dt * (l.shot == Shot.Enter && t < 2.1f ? 0f : 170f));

            int hand = l.hand;
            if (hand == 1 && t < 1.6f) hand = 0; // first the words, then the present
            phone.gameObject.SetActive(hand > 0);
            kabir.device = hand == 1 ? phone : null; kabir.grip = hand == 1 ? 1 : 0;
            if (aanya) { aanya.device = hand >= 2 ? phone : null; aanya.grip = hand >= 2 ? hand : 0; }
            Live(l.live, l.shot == Shot.Phone);
            if (lampPower <= 0f) lampPower = kabirLight.intensity;
            kabirLight.intensity = lampPower * (l.shot == Shot.Phone ? 0.3f : 1f);
            phoneLight.enabled = hand > 0 && l.live > 0;
            if (phoneLight.enabled) phoneLight.transform.position = phone.position + phone.forward * 0.26f;
        }

        /// A real picture from the base, on the phone and on the wall.
        void Live(int what, bool close)
        {
            if (!lens)
            {
                view = new RenderTexture(960, 446, 24, RenderTextureFormat.ARGB32) { name = "Live from the base" };
                lens = new GameObject("Live from the base").AddComponent<Camera>();
                lens.transform.SetParent(transform, false);
                lens.targetTexture = view; lens.nearClipPlane = 0.06f; lens.farClipPlane = 400f; lens.depth = -7; lens.enabled = false;
                lens.cullingMask = eye.cullingMask;
                var e = lens.GetUniversalAdditionalCameraData(); e.renderPostProcessing = false;
                glass = new Material(phoneGlass.sharedMaterial); glass.SetTexture("_BaseMap", null); glass.SetColor("_BaseColor", Color.black); glass.EnableKeyword("_EMISSION");
                phoneGlass.sharedMaterial = glass;
                var f = phoneGlass.GetComponent<MeshFilter>(); var m = Instantiate(f.sharedMesh); var uv = m.uv;
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].y, 1f - uv[i].x); // she holds it sideways
                m.uv = uv; f.sharedMesh = m;
                big = new GameObject("Live", typeof(RectTransform)).AddComponent<RawImage>();
                big.transform.SetParent(mapFrame, false); big.transform.SetSiblingIndex(title.transform.GetSiblingIndex() - 1); big.raycastTarget = false; big.texture = view;
                Stretch(big, 0f, 0f, 1f, 0.85f);
                var s = Shader.Find("Stealth/Cctv"); if (s) { look = new Material(s); big.material = look; }
            }
            float night = DayCycle.Instance ? DayCycle.Instance.Night : 1f, gain = Mathf.Lerp(0.95f, 2.6f, night);
            bool on = what > 0;
            if (what != shows) { shows = what; glitch = 1f; }
            glitch = Mathf.MoveTowards(glitch, 0f, Time.unscaledDeltaTime * 2.2f);
            big.enabled = on;
            if (look) { look.SetFloat("_Glitch", glitch * glitch); look.SetFloat("_Gain", gain); }
            // before that: her own reflection in black glass, and one green light
            glass.SetTexture("_EmissionMap", on ? view : null);
            glass.SetColor("_EmissionColor", on ? new Color(0.86f, 1f, 0.94f) * (0.85f * gain * (1f - 0.7f * glitch)) : new Color(0.01f, 0.05f, 0.035f));
            lens.enabled = on && Time.frameCount % 2 == 0;
            if (!on) return;
            float sway = Mathf.Sin(t * 0.55f);
            if (what == 1 && SecurityCamera.All.Count > 0)
            {
                var c = SecurityCamera.All[(int)(t / 2.6f) % Mathf.Min(3, SecurityCamera.All.Count)];
                c.Aim(sway * 22f, -4f, out Vector3 p, out Quaternion q);
                lens.transform.SetPositionAndRotation(p, q); lens.fieldOfView = 56f;
            }
            else if (what == 2 && SentryGun.All.Count > 0)
            {
                var g = SentryGun.All[0];
                lens.transform.SetPositionAndRotation(g.eye.position, g.transform.rotation * Quaternion.Euler(2f, sway * 30f, 0f)); lens.fieldOfView = 52f;
            }
        }
        float glitch, lampPower;

        /// Everything as it was, for the next time.
        void Apart()
        {
            if (!second) return;
            second = late = false; shows = -1;
            foreach (var c in SecurityCamera.All) c.Release();
            if (lens) lens.enabled = false;
            if (big) big.enabled = false;
            if (kabir) { kabir.device = null; kabir.grip = 0; kabir.gameObject.SetActive(false); }
            if (aanya) { aanya.attentive = false; aanya.device = null; aanya.grip = 0; aanya.transform.localPosition = herHome; aanya.transform.localRotation = herTurn; }
            if (phone) phone.gameObject.SetActive(false);
            place.text = "<b>TEAM HEADQUARTERS</b>\n<size=20><color=#9fb0a6>Six hours before launch</color></size>";
        }

        void OnDestroy() { if (view) view.Release(); }

        Hud cached;
        Hud FindHud() => cached ? cached : cached = FindAnyObjectByType<Hud>();

        void Act()
        {
            if (!chief) return;
            bool his = at >= 0 && at < lines.Length && !lines[at].agent && !lines[at].friend && voice.isPlaying;
            float loud = 0f;
            if (his) { voice.GetOutputData(wave, 0); foreach (float x in wave) loud += x * x; loud = Mathf.Sqrt(loud / wave.Length); }
            chief.talk = Mathf.Lerp(chief.talk, Mathf.Clamp01(loud * 5.5f), 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
            if (aanya) { bool hers = at >= 0 && at < lines.Length && lines[at].agent && voice.isPlaying; float l2 = 0f; if (hers) { voice.GetOutputData(wave, 0); foreach (float x in wave) l2 += x * x; l2 = Mathf.Sqrt(l2 / wave.Length); } aanya.talk = Mathf.Lerp(aanya.talk, Mathf.Clamp01(l2 * 5.5f), 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime)); }
            if (kabir && second)
            {
                bool he = at >= 0 && at < lines.Length && lines[at].friend && voice.isPlaying && voice.time > 0f; float l3 = 0f;
                if (he) { voice.GetOutputData(wave, 0); foreach (float x in wave) l3 += x * x; l3 = Mathf.Sqrt(l3 / wave.Length); }
                kabir.talk = Mathf.Lerp(kabir.talk, Mathf.Clamp01(l3 * 5.5f), 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime));
                kabir.act = he && kabir.speed < 0.2f && kabir.grip == 0 ? at % 2 == 0 ? GuardBody.Talk : GuardBody.Talk2 : kabir.speed < 0.2f ? GuardBody.Listen : -1;
            }
            chief.act = !his ? GuardBody.Listen : at % 2 == 0 ? GuardBody.Talk : GuardBody.Talk2;
        }

        void Stop()
        {
            running = false;
            Apart();
            voice.Stop();
            room.Stop();
            eye.enabled = false;
            VolumetricFogFeature.Strength = 1f;
            var p = PlayerController.Instance;
            if (p) { p.cam.enabled = true; p.weaponCamera.enabled = true; }
            gameObject.SetActive(false);
            var then = done;
            done = null;
            if (MissionManager.Instance.State == MissionState.Cutscene) then?.Invoke();
        }
    }
}
