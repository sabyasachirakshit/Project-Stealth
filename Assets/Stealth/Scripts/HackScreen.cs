#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// What you see on the monitor: first the code, then the live cameras.
    [DefaultExecutionOrder(20)]
    public class HackScreen : MonoBehaviour
    {
        /// True while the monitor fills your view.
        public static bool Open { get; private set; }
        public HackPuzzle Puzzle { get; private set; }
        public bool Live { get; private set; }

        const float LineHigh = 42f, CodeTop = 78f, TraceTime = 105f;
        /// So many mistakes and they have you.
        const int Chances = 5;
        int mistakes;
        Text chanceText;
        public int Left => Chances - mistakes;
        static readonly Color Back = new Color(0.050f, 0.062f, 0.078f), Side = new Color(0.075f, 0.092f, 0.115f), Text1 = new Color(0.80f, 0.84f, 0.88f), Dim = new Color(0.42f, 0.48f, 0.55f), Green = new Color(0.40f, 0.90f, 0.58f), Amber = new Color(1f, 0.76f, 0.32f), Red = new Color(1f, 0.36f, 0.30f);

        CctvComputer owner;
        Canvas canvas;
        CanvasScaler scaler;
        RectTransform root, code, live;
        Font mono;
        readonly List<Text> rows = new List<Text>(), numbers = new List<Text>();
        readonly Image[] marks = new Image[3];
        Text title;
        Image highlight, traceFill, traceBack;
        Text goalText, stepsText, terminal, traceText, optionHead, help;
        readonly Image[] optionBack = new Image[3];
        readonly Text[] optionText = new Text[3];
        readonly List<string> said = new List<string>();
        int cursor;
        bool choosing;
        float trace, running, opened;
        Vector2 lastMouse;

        // live view
        RawImage picture;
        Material look;
        RenderTexture feed;
        Camera eye;
        Light infrared;
        Text camName, camInfo, camHelp, noSignal;
        readonly List<Image> boxes = new List<Image>();
        readonly List<Text> boxNames = new List<Text>();
        int shown;
        float pan, tilt, zoom = 58f, glitch;
        int oldMask;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Open = false; }
        public static void Forget() { Open = false; }

        // ---------------------------------------------------------------- building the screen

        void Build()
        {
            mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Cascadia Mono", "Lucida Console", "Courier New", "DejaVu Sans Mono" }, 20);
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = (RectTransform)transform;

            code = Page("Code");
            Box(code, 0f, 0f, 4000f, 1080f, Back, true);
            Box(code, 0f, 0f, 4000f, 46f, Side, true);
            title = Label(code, 24f, 10f, 1200f, 30f, 20, Text1, "");
            Box(code, 1228f, 46f, 1400f, 1034f, Side);
            Box(code, 0f, 46f, 66f, 1034f, new Color(0.060f, 0.074f, 0.092f));
            for (int i = 0; i < 3; i++) marks[i] = Box(code, 66f, 0f, 1162f, LineHigh - 4f, Color.clear);
            highlight = Box(code, 66f, 0f, 1162f, LineHigh, new Color(0.22f, 0.36f, 0.55f, 0.55f));
            var brand = Label(code, 1262f, 68f, 620f, 40f, 30, Green, "<b>GHOSTLINK</b>   <size=18><color=#6b7885>your phone</color></size>");
            locked = Label(code, 1262f, 68f, 620f, 200f, 24, Dim, "<b>RUNNING</b>\n\n<size=19>This program is locked.\nStaff only.</size>");
            goalText = Guide(code, 1262f, 116f, 610f, 130f, 23, Text1, "");
            stepsText = Guide(code, 1262f, 262f, 600f, 110f, 20, Dim, "");
            traceText = Guide(code, 1262f, 392f, 600f, 26f, 18, Dim, "");
            traceBack = Box(code, 1262f, 420f, 590f, 12f, new Color(0f, 0f, 0f, 0.5f));
            traceFill = Box(code, 1262f, 420f, 0f, 12f, Amber);
            chanceText = Guide(code, 1262f, 434f, 600f, 26f, 18, Amber, "");
            optionHead = Guide(code, 1262f, 468f, 600f, 30f, 22, Amber, "");
            for (int i = 0; i < 3; i++)
            {
                optionBack[i] = Box(code, 1262f, 502f + i * 74f, 590f, 62f, new Color(0.13f, 0.17f, 0.22f));
                optionText[i] = Label(code, 1278f, 512f + i * 74f, 566f, 46f, 19, Text1, "");
                optionText[i].alignment = TextAnchor.MiddleLeft;
            }
            terminal = Label(code, 1262f, 742f, 600f, 240f, 18, Dim, "");
            help = Guide(code, 1262f, 1012f, 640f, 50f, 18, Dim, "");

            guides.AddRange(marks); guides.AddRange(new Graphic[] { highlight, brand, goalText, stepsText, traceText, traceBack, traceFill, chanceText, optionHead, terminal, help });

            live = Page("Live");
            Box(live, 0f, 0f, 4000f, 1080f, Color.black, true);
            var go = new GameObject("Picture", typeof(RectTransform));
            go.transform.SetParent(live, false);
            picture = go.AddComponent<RawImage>();
            picture.raycastTarget = false;
            var rt = picture.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var s = Shader.Find("Stealth/Cctv");
            if (s) { look = new Material(s); picture.material = look; }
            camName = Label(live, 60f, 46f, 1200f, 50f, 38, Color.white, "");
            camInfo = Label(live, 60f, 96f, 1200f, 80f, 22, new Color(1f, 1f, 1f, 0.8f), "");
            noSignal = Label(live, 0f, 480f, 1920f, 100f, 60, Color.white, "NO SIGNAL");
            noSignal.alignment = TextAnchor.MiddleCenter;
            camHelp = Guide(live, 60f, 1010f, 1800f, 40f, 22, new Color(1f, 1f, 1f, 0.75f), "");
        }

        RectTransform Page(string name)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(root, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        // Everything is measured from the top left of a 1080-high screen.
        static void At(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        static Image Box(RectTransform parent, float x, float y, float w, float h, Color c, bool wide = false)
        {
            var i = new GameObject("Box", typeof(RectTransform)).AddComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = c;
            i.raycastTarget = false;
            At(i.rectTransform, x, y, w, h);
            return i;
        }

        /// Your own notes and the help speak your language. The program, the terminal and the keyboard stay English.
        Text Guide(RectTransform parent, float x, float y, float w, float h, int size, Color c, string text) { guide = true; var t = Label(parent, x, y, w, h, size, c, text); guide = false; return t; }
        bool guide;

        Text Label(RectTransform parent, float x, float y, float w, float h, int size, Color c, string text)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text t;
            if (guide) { var u = go.AddComponent<UiText>(); u.latin = mono; u.grow = 1.18f; t = u; } else t = go.AddComponent<Text>();
            t.font = mono;
            t.fontSize = size;
            t.color = c;
            t.text = text;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            At(t.rectTransform, x, y, w, h);
            return t;
        }

        // ---------------------------------------------------------------- the code

        public void OpenCode(CctvComputer who)
        {
            if (!canvas) Build();
            owner = who;
            Open = true;
            Live = false;
            canvas.enabled = true;
            code.gameObject.SetActive(true);
            live.gameObject.SetActive(false);
            opened = Time.time;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetGuide(true);
            // Your phone stayed on the table and kept the connection: everything is as you left it.
            if (begun && Puzzle != null && trace < 1f)
            {
                Say("still connected. Go on where you stopped", "#8fc7ff");
                Refresh();
                return;
            }
            begun = true;
            Fill(who);
            cursor = 0;
            choosing = false;
            trace = 0f;
            mistakes = 0;
            running = -1f;
            Say("connected as root");
            Say(Puzzle.intro);
            Say("the three glowing lines are the ones that matter", "#8fc7ff");
            Refresh();
        }

        bool begun;
        /// A hack that was started and not finished.
        public bool HalfDone => begun && Puzzle != null && trace < 1f;
        /// For the self-test.
        public float Trace => trace;
        public void Drop() { begun = false; }

        int seed = -1;

        /// Writes the program of this computer. It is the same one every time, on the monitor and close up.
        void Fill(CctvComputer who)
        {
            if (seed < 0) seed = Random.Range(0, 100000);
            Puzzle = new HackPuzzle(seed, who.job);
            title.text = Puzzle.file + "   <color=#6b7885>-   " + Puzzle.server + "</color>";
            foreach (var r in rows) Destroy(r.gameObject);
            foreach (var r in numbers) Destroy(r.gameObject);
            rows.Clear(); numbers.Clear(); said.Clear();
            for (int i = 0; i < Puzzle.lines.Count; i++)
            {
                numbers.Add(Label(code, 14f, CodeTop + i * LineHigh, 44f, LineHigh, 24, Dim, (i + 1).ToString()));
                numbers[i].alignment = TextAnchor.UpperRight;
                rows.Add(Label(code, 84f, CodeTop + i * LineHigh, 1130f, LineHigh, 29, Text1, HackPuzzle.Paint(Puzzle.lines[i].text)));
            }
        }

        /// What only your phone adds: the glowing lines and the notes on the right.
        void SetGuide(bool on)
        {
            foreach (var g in guides) if (g) g.enabled = on;
            if (locked) locked.enabled = !on;
        }
        readonly List<Graphic> guides = new List<Graphic>();
        Text locked;

        RenderTexture photo;
        public void Save(string file)
        {
            foreach (var (t, n) in new[] { (photo, "_monitor"), (feed, "_feed") })
            {
                if (!t) continue;
                var old = RenderTexture.active; RenderTexture.active = t; var x = new Texture2D(t.width, t.height, TextureFormat.RGB24, false); x.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); x.Apply(); RenderTexture.active = old;
                System.IO.File.WriteAllBytes(file + n + ".jpg", x.EncodeToJPG(85)); Destroy(x);
            }
        }
        Material glass;
        Camera lens;
        float nextPicture;
        /// Pictures sent to the monitor while nobody sits there. For the self-test.
        public int Sent { get; private set; }

        /// The guns are yours and you have left the chair: the monitor goes on showing what the gun sees.
        /// Many pictures while it fires, few while nothing happens, none when you cannot see the monitor.
        public void Broadcast(CctvComputer who)
        {
            if (!canvas || !eye || (who.sentry ? SentryGun.All.Count : SecurityCamera.All.Count) == 0 || Time.time < nextPicture) return;
            var p = PlayerController.Instance;
            Vector3 at = who.screen.bounds.center, to = at - p.cam.transform.position;
            if (to.sqrMagnitude > 26f * 26f || Vector3.Dot(to, who.desk.forward) < 0f || Vector3.Dot(to.normalized, p.cam.transform.forward) < 0.3f) { nextPicture = Time.time + 0.15f; return; }
            if (Physics.Linecast(p.cam.transform.position, at - who.desk.forward * 0.12f, out var wall, Layers.World, QueryTriggerInteraction.Ignore) && !wall.transform.IsChildOf(who.transform) && Vector3.Distance(wall.point, at) > 1.1f) { nextPicture = Time.time + 0.2f; return; }
            if (!who.sentry) { CameraPicture(who, to.magnitude); return; }
            // the gun that was on the screen stays there, unless it is quiet and another one fires
            if (!Gun || Gun.Broken || !Gun.Firing) for (int i = 0; i < SentryGun.All.Count; i++) if (SentryGun.All[i].Firing) { gun = i; break; }
            if (!Gun) return;
            bool busy = Gun.Firing;
            nextPicture = Time.time + (busy ? 0.06f : to.magnitude < 9f ? 0.085f : 0.2f);
            owner = who;
            code.gameObject.SetActive(false); live.gameObject.SetActive(true); if (codes) codes.gameObject.SetActive(false);
            zoom = 52f; glitch = 0f;
            GunPicture();
            eye.fieldOfView = 52f;
            var e = eye.GetUniversalAdditionalCameraData();
            float thin = VolumetricFogFeature.Thin;
            eye.gameObject.SetActive(true); eye.enabled = false; e.renderShadows = false; VolumetricFogFeature.Thin = 0.22f;
            if (!Gun.Broken) eye.Render();
            eye.gameObject.SetActive(false); e.renderShadows = true; VolumetricFogFeature.Thin = thin;
            camName.text = (busy ? "<color=#ff5a4a>●  FIRING</color>   " : "") + camName.text;
            camHelp.enabled = askBack.enabled = ask.enabled = false;
            OnMonitor(who, true, true);
            camHelp.enabled = true;
            Sent++;
        }

        /// The cameras go on turning by themselves, and the monitor shows what one of them sees, as moving pictures.
        void CameraPicture(CctvComputer who, float far)
        {
            int n = SecurityCamera.All.Count;
            shown = Mathf.Clamp(shown, 0, n - 1);
            for (int i = 0; i < n && SecurityCamera.All[shown].Broken; i++) shown = (shown + 1) % n;
            var c = SecurityCamera.All[shown];
            nextPicture = Time.time + (far < 9f ? 0.066f : 0.18f);
            owner = who;
            code.gameObject.SetActive(false); live.gameObject.SetActive(true); if (codes) codes.gameObject.SetActive(false);
            zoom = 58f; glitch = 0f; held = null; lockOn = 0f;
            Vector3 at = c.lens.position + c.lens.forward * 0.02f;
            if (look) { look.SetFloat("_Glitch", c.Broken ? 1f : 0f); look.SetFloat("_Gain", Gain); }
            noSignal.enabled = c.Broken;
            infrared.transform.localPosition = Vector3.zero;
            eye.transform.SetPositionAndRotation(at, Quaternion.LookRotation(c.lens.forward, Vector3.up));
            eye.fieldOfView = zoom;
            var e = eye.GetUniversalAdditionalCameraData();
            float thin = VolumetricFogFeature.Thin;
            eye.gameObject.SetActive(true); eye.enabled = false; e.renderShadows = false; VolumetricFogFeature.Thin = 0.22f;
            if (!c.Broken) eye.Render();
            int seen = Boxes(at, 70f, c.Broken, out _);
            eye.gameObject.SetActive(false); e.renderShadows = true; VolumetricFogFeature.Thin = thin;
            Title(at, seen);
            foreach (var q in square) if (q) q.enabled = false;
            if (squareText) squareText.enabled = false;
            camHelp.enabled = false;
            OnMonitor(who, true, true);
            foreach (var q in square) if (q) q.enabled = true;
            if (squareText) squareText.enabled = true;
            camHelp.enabled = true;
            Sent++;
        }

        void Lens()
        {
            if (lens) return;
            lens = new GameObject("Monitor camera").AddComponent<Camera>();
            lens.enabled = false;
            lens.orthographic = true; lens.orthographicSize = 5f; lens.nearClipPlane = 0.1f; lens.farClipPlane = 4f;
            lens.clearFlags = CameraClearFlags.SolidColor; lens.backgroundColor = Back;
            lens.cullingMask = 1 << gameObject.layer;
            var e = lens.GetUniversalAdditionalCameraData(); e.renderPostProcessing = false; e.renderShadows = false; e.requiresColorOption = CameraOverrideOption.Off; e.requiresDepthOption = CameraOverrideOption.Off;
        }

        // ---------------------------------------------------------------- the same thing on your phone

        RenderTexture glassPicture, wideFeed;
        bool onPhone;
        public bool OnPhone => onPhone;
        const int PhoneWide = 1760, PhoneHigh = 800;

        /// The live view, but drawn on the glass of the phone in her hands.
        public RenderTexture OpenOnPhone(CctvComputer who)
        {
            onPhone = true;
            OpenLive(who);
            Lens();
            if (!glassPicture) glassPicture = new RenderTexture(PhoneWide, PhoneHigh, 16, RenderTextureFormat.ARGB32) { name = "Phone glass", anisoLevel = 4, filterMode = FilterMode.Bilinear };
            if (!wideFeed) wideFeed = new RenderTexture(1408, 640, 24, RenderTextureFormat.ARGB32) { name = "Phone feed" };
            eye.targetTexture = wideFeed; picture.texture = wideFeed;
            lens.transform.SetPositionAndRotation(new Vector3(0f, -900f, 0f), Quaternion.identity);
            lens.targetTexture = glassPicture; lens.depth = -4; lens.enabled = true;
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = lens; canvas.planeDistance = 2f; canvas.scaleFactor = PhoneHigh / 1080f;
            return glassPicture;
        }

        void OffPhone()
        {
            if (!onPhone) return;
            onPhone = false;
            if (lens) { lens.enabled = false; lens.targetTexture = photo; }
            if (eye) eye.targetTexture = feed;
            picture.texture = feed;
            canvas.worldCamera = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.scaleFactor = 1f; scaler.enabled = true;
        }

        /// Puts what this computer shows on its monitor in the room: the program itself, with or without the notes of your phone,
        /// or whatever is open right now. So nothing changes when you lean in.
        public void OnMonitor(CctvComputer who, bool linked, bool asItIs = false)
        {
            if (!canvas) Build();
            if (!asItIs)
            {
                code.gameObject.SetActive(true); live.gameObject.SetActive(false);
                Fill(who);
                said.Clear();
                cursor = 0; choosing = false; trace = 0f; mistakes = 0; running = -1f;
                if (linked) { Say("connected as root"); Say(Puzzle.intro); Say("the three glowing lines are the ones that matter", "#8fc7ff"); } else terminal.text = "";
                traceText.text = "They trace your connection: 0 %"; traceFill.rectTransform.sizeDelta = new Vector2(0f, 12f); chanceText.text = "Mistakes left before the alarm:  <b>" + Chances + "</b>"; chanceText.color = Amber;
                Refresh();
                Glow();
                SetGuide(linked);
            }
            if (!photo) photo = new RenderTexture(1280, 720, 16, RenderTextureFormat.ARGB32) { name = "Monitor", useMipMap = true, autoGenerateMips = true, anisoLevel = 6, filterMode = FilterMode.Trilinear };
            bool was = Open && owner == who && CctvComputer.Current == who; // only the one you sit at may fill your view
            Lens();
            lens.targetTexture = photo; lens.enabled = false;
            lens.transform.SetPositionAndRotation(new Vector3(0f, -900f, 0f), Quaternion.identity); // on its own: the page moves in front of it
            scaler.enabled = false;
            canvas.enabled = true;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = lens; canvas.planeDistance = 2f; canvas.scaleFactor = 720f / 1080f;
            Canvas.ForceUpdateCanvases();
            lens.Render();
            canvas.worldCamera = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.scaleFactor = 1f; // the scaler only writes when it thinks the number changed
            scaler.enabled = true;
            canvas.enabled = was;
            if (!glass)
            {
                glass = new Material(who.lockedPicture) { name = "Screen of its own" };
                // the monitor is a little narrower than the picture
                foreach (var n in new[] { "_BaseMap", "_EmissionMap" }) if (glass.HasProperty(n)) { glass.SetTexture(n, photo); glass.SetTextureScale(n, new Vector2(0.980f, 1f)); glass.SetTextureOffset(n, new Vector2(0.010f, 0f)); }
            }
            if (who.screen && who.enabled) who.screen.sharedMaterial = glass;
        }

        void Glow()
        {
            At(highlight.rectTransform, 66f, CodeTop + cursor * LineHigh - 3f, 1162f, LineHigh);
            for (int i = 0; i < 3; i++)
            {
                int line = Puzzle.LineOf(i);
                At(marks[i].rectTransform, 66f, CodeTop + line * LineHigh - 1f, 1162f, LineHigh - 4f);
                float beat = Puzzle.step == i ? 0.13f + 0.09f * Mathf.Sin(Time.time * 4f) : 0.09f;
                marks[i].color = Puzzle.lines[line].patched ? new Color(0.2f, 0.9f, 0.45f, 0.10f) : new Color(1f, 0.76f, 0.32f, beat);
            }
        }

        void Say(string s, string colour = null)
        {
            said.Add("> " + (colour != null ? "<color=" + colour + ">" + s + "</color>" : s));
            while (said.Count > 8) said.RemoveAt(0);
            terminal.text = string.Join("\n", said);
        }

        void Refresh()
        {
            bool all = Puzzle.Finished;
            goalText.text = all ? "All three lines changed. Restarting the program ..." : "<color=#ffc252>" + (Puzzle.step + 1) + " of 3</color>\n" + Puzzle.goals[Puzzle.step].find;
            string s = "";
            for (int i = 0; i < 3; i++) s += (i < Puzzle.step ? "<color=#66e694>[done]  " : i == Puzzle.step ? "<color=#d8dee6>[now]   " : "<color=#6b7885>[    ]  ") + Puzzle.goals[i].name + "</color>\n";
            stepsText.text = s;
            optionHead.text = choosing ? "Replace line " + (cursor + 1) + " with:" : "";
            for (int i = 0; i < 3; i++)
            {
                bool there = choosing && i < Puzzle.goals[Puzzle.step].options.Length;
                optionBack[i].enabled = optionText[i].enabled = there;
                if (there) optionText[i].text = "<color=#ffc252>" + (i + 1) + "</color>  " + HackPuzzle.Paint(Puzzle.goals[Puzzle.step].options[i].Trim());
            }
            help.text = choosing ? "1 / 2 or click  choose      Backspace  back" : "Click the line, or W / S and Enter      Q  leave, and go on later";
            for (int i = 0; i < rows.Count; i++) rows[i].text = Puzzle.lines[i].patched ? "<color=#66e694>" + Puzzle.lines[i].text + "</color>" : HackPuzzle.Paint(Puzzle.lines[i].text);
        }

        /// Pick a line of code. Also used by the self-test.
        public void PickLine(int i)
        {
            if (choosing || Puzzle.Finished || i < 0 || i >= Puzzle.lines.Count) return;
            cursor = i;
            var l = Puzzle.lines[i];
            if (l.goal == Puzzle.step)
            {
                choosing = true;
                Sfx.Play2D("Tag", 0.5f);
                Say("line " + (i + 1) + ": that is the one", "#66e694");
            }
            else if (l.text.Length > 0)
            {
                Mistake(0.03f);
                Sfx.Play2D("Wrong", 0.35f);
                Say("line " + (i + 1) + ": " + (l.goal >= 0 ? "important, but not for this step" : l.note), "#ffb060");
            }
            Refresh();
        }

        void Mistake(float t) { trace += t; mistakes++; if (mistakes >= Chances) trace = 1f; }

        public void PickOption(int i)
        {
            if (!choosing || i < 0 || i >= Puzzle.goals[Puzzle.step].options.Length) return;
            var g = Puzzle.goals[Puzzle.step];
            if (i == g.right)
            {
                var l = Puzzle.lines[cursor];
                l.text = g.result;
                l.patched = true;
                choosing = false;
                Puzzle.step++;
                Sfx.Play2D("Confirm", 0.6f);
                Say(g.done, "#66e694");
                if (Puzzle.Finished) running = 0f;
            }
            else
            {
                Mistake(0.09f);
                Sfx.Play2D("Wrong", 0.55f);
                Say(g.wrong[i], "#ff7060");
            }
            Refresh();
        }

        void Type()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null || Time.time < opened + 0.2f) return;

            if (running >= 0f)
            {
                float before = running;
                running += Time.deltaTime;
                foreach (var (at, text) in new[] { (0.35f, Puzzle.start[0]), (0.75f, Puzzle.start[1]), (1.15f, Puzzle.start[2]) }) if (before < at && running >= at) { Say(text); Sfx.Play2D("Key1", 0.5f); }
                if (before < 1.5f && running >= 1.5f) { Say("ACCESS GRANTED", "#66e694"); Sfx.Play2D("Access", 0.7f); }
                if (running > 2.2f) { owner.Won(); if (owner.job == HackJob.Codes) OpenCodes(owner); else if (!owner.OneTime) OpenLive(owner); }
                return;
            }

            // The connection is noticed sooner or later.
            trace += Time.deltaTime / TraceTime;
            traceFill.rectTransform.sizeDelta = new Vector2(590f * Mathf.Clamp01(trace), 12f);
            traceFill.color = trace > 0.7f ? Red : Amber;
            traceText.text = "They trace your connection: " + Mathf.Clamp(Mathf.RoundToInt(trace * 100f), 0, 100) + " %";
            chanceText.text = "Mistakes left before the alarm:  <b>" + Mathf.Max(0, Left) + "</b>";
            chanceText.color = Left <= 2 ? Red : Amber;
            if (trace >= 1f) { owner.Traced(); return; }
            if (!choosing && Time.time - opened > 9f + Puzzle.step * 9f && !said.Exists(x => x.Contains(Puzzle.goals[Puzzle.step].hint))) Say("hint: " + Puzzle.goals[Puzzle.step].hint, "#8fc7ff");

            Vector2 m = mouse.position.ReadValue();
            float k = 1f / Mathf.Max(0.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f)), x = m.x * k, y = (Screen.height - m.y) * k;
            bool moved = (m - lastMouse).sqrMagnitude > 1f;
            lastMouse = m;
            bool click = mouse.leftButton.wasPressedThisFrame;

            if (choosing)
            {
                for (int i = 0; i < Puzzle.goals[Puzzle.step].options.Length; i++)
                {
                    bool over = x > 1262f && x < 1852f && y > 502f + i * 74f && y < 564f + i * 74f;
                    optionBack[i].color = over ? new Color(0.22f, 0.36f, 0.55f) : new Color(0.13f, 0.17f, 0.22f);
                    if (over && click || kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) { PickOption(i); return; }
                }
                if (kb.backspaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { choosing = false; Refresh(); }
                return;
            }

            int under = Mathf.FloorToInt((y - CodeTop) / LineHigh);
            bool inCode = x < 1228f && under >= 0 && under < rows.Count;
            int old = cursor;
            if (moved && inCode) cursor = under;
            if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) cursor++;
            if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) cursor--;
            cursor = Mathf.Clamp(cursor, 0, rows.Count - 1);
            if (cursor != old) Sfx.Play2D(Sfx.Any("Key", 3), 0.18f);
            if (click && inCode || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame) PickLine(cursor);
            if (kb.qKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) owner.Leave();
        }

        // ---------------------------------------------------------------- live cameras

        public void OpenLive(CctvComputer who)
        {
            if (!canvas) Build();
            owner = who;
            Open = Live = true;
            canvas.enabled = true;
            code.gameObject.SetActive(false);
            live.gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            opened = Time.time;
            if (!eye)
            {
                feed = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { name = "CCTV feed" };
                eye = new GameObject("CCTV eye").AddComponent<Camera>();
                eye.transform.SetParent(transform, false);
                eye.targetTexture = feed;
                eye.nearClipPlane = 0.08f;
                eye.farClipPlane = 700f;
                eye.cullingMask = ~(1 << Layers.FirstPerson);
                eye.depth = -5;
                var e = eye.GetUniversalAdditionalCameraData();
                e.renderPostProcessing = true; e.stopNaN = true;
                infrared = new GameObject("CCTV infrared").AddComponent<Light>();
                infrared.transform.SetParent(eye.transform, false);
                infrared.type = LightType.Spot;
                infrared.spotAngle = 85f;
                infrared.innerSpotAngle = 40f;
                infrared.range = 60f;
                infrared.intensity = 26f;
                infrared.color = new Color(0.8f, 1f, 0.92f);
                infrared.shadows = LightShadows.None;
                infrared.GetUniversalAdditionalLightData().renderingLayers = 1u;
                picture.texture = feed;
            }
            var p = PlayerController.Instance;
            oldMask = p.cam.cullingMask;
            p.cam.cullingMask = 0; // nothing behind the monitor needs drawing
            PlanarReflection.Viewer = eye;
            VolumetricFogFeature.Thin = 0.22f;
            eye.gameObject.SetActive(true);
            Label2();
            if (who.sentry) { gun = -1; Pick(1); return; }
            shown = Mathf.Clamp(shown, 0, Mathf.Max(0, SecurityCamera.All.Count - 1));
            Show(shown);
        }

        // ---------------------------------------------------------------- launch codes

        RectTransform codes;
        Text codeText, sendText, sendState;
        Image sendBack, sendBar;
        bool sending;
        float sent, shownFor;
        readonly string[] secret = new string[3];
        /// Used by the self-test.
        public bool Sending => sending;
        public void SendNow() { if (sent < 0f) { sent = 0f; Sfx.Play2D("Access", 0.6f); } }

        public void OpenCodes(CctvComputer who)
        {
            if (!canvas) Build();
            owner = who;
            Open = sending = true;
            Live = false;
            canvas.enabled = true;
            code.gameObject.SetActive(false);
            live.gameObject.SetActive(false);
            if (!codes)
            {
                codes = Page("Launch codes");
                Box(codes, 0f, 0f, 4000f, 1080f, Back, true);
                Box(codes, 560f, 90f, 800f, 900f, new Color(0.02f, 0.025f, 0.03f));
                Box(codes, 576f, 106f, 768f, 868f, Side);
                Label(codes, 620f, 140f, 700f, 40f, 34, Green, "<b>GHOSTLINK</b>   <color=#6b7885>your phone</color>");
                Label(codes, 620f, 214f, 700f, 40f, 26, Text1, "LAUNCH CODES SAVED");
                codeText = Label(codes, 620f, 280f, 700f, 260f, 44, Amber, "");
                sendState = Guide(codes, 620f, 590f, 700f, 150f, 26, Text1, "");
                sendBack = Box(codes, 620f, 800f, 680f, 100f, new Color(0.16f, 0.42f, 0.26f));
                sendBar = Box(codes, 620f, 800f, 0f, 100f, new Color(0.30f, 0.75f, 0.45f));
                sendText = Guide(codes, 620f, 800f, 680f, 100f, 34, Color.white, "");
                sendText.alignment = TextAnchor.MiddleCenter;
                for (int i = 0; i < 3; i++) secret[i] = "SILO " + (char)('A' + i) + "   " + Random.Range(16, 256).ToString("X2") + "-" + Random.Range(16, 256).ToString("X2") + "-" + Random.Range(16, 256).ToString("X2") + "-" + Random.Range(16, 256).ToString("X2");
            }
            codes.gameObject.SetActive(true);
            sent = -1f;
            shownFor = 0f;
            opened = Time.time;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Transmit()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            float dt = Time.deltaTime, before = shownFor;
            shownFor += dt;
            // the codes arrive letter by letter
            string all = string.Join("\n\n", secret);
            int n = Mathf.Clamp((int)(shownFor * 34f), 0, all.Length);
            codeText.text = all.Substring(0, n);
            if (n < all.Length && (int)(before * 11f) != (int)(shownFor * 11f)) Sfx.Play2D(Sfx.Any("Key", 3), 0.3f);
            if (sent < 0f)
            {
                sendState.text = "Your HQ is waiting for them.";
                sendText.text = "E   SEND TO HQ";
                sendBar.rectTransform.sizeDelta = new Vector2(0f, 100f);
                float k = 1f / Mathf.Max(0.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
                Vector2 m = mouse.position.ReadValue() * k;
                float y = Screen.height * k - m.y, x = m.x - (Screen.width * k - root.rect.width) * 0.5f;
                bool over = x > 620f && x < 1300f && y > 800f && y < 900f;
                sendBack.color = over ? new Color(0.22f, 0.55f, 0.34f) : new Color(0.16f, 0.42f, 0.26f);
                if (shownFor < 0.8f) return;
                if (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || over && mouse.leftButton.wasPressedThisFrame) SendNow();
                else if (kb.qKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { sending = false; owner.Leave(); }
                return;
            }
            float was = sent;
            sent += dt;
            float share = Mathf.Clamp01(sent / 3.2f);
            sendBar.rectTransform.sizeDelta = new Vector2(680f * share, 100f);
            sendText.text = share < 1f ? "SENDING   " + Mathf.RoundToInt(share * 100f) + " %" : "SENT";
            sendState.text = share < 0.35f ? "Looking for the satellite ..." : share < 1f ? "Connected. Sending three codes ..." : "<color=#66e694>HQ:  Codes received. That missile is not going anywhere.\nGood work.</color>";
            if ((int)(was * 5f) != (int)(sent * 5f) && share < 1f) Sfx.Play2D("Beep", 0.25f, 0f);
            if (was < 3.2f && sent >= 3.2f) { Sfx.Play2D("Access", 0.8f); Sfx.Play2D("Radio", 0.5f); }
            if (sent > 5.2f) { sending = false; owner.Delivered(); }
        }

        // ---------------------------------------------------------------- fire control

        readonly Image[] choiceBack = new Image[2];
        readonly Text[] choice = new Text[2];
        Image askBack;
        Text ask;

        /// Automatic: they fire on guards by themselves. Manual: only when you pull the trigger. Also used by the self-test.
        public void Choose(bool automatic)
        {
            SentryGun.SetAutomatic(automatic);
            Sfx.Play2D("Confirm", 0.6f);
        }

        int gun;
        readonly Image[] square = new Image[8];
        Text squareText, mode;
        Image modeBack;
        float lockOn;
        GuardAI held;
        Image[] cross;
        Image lifeBack, lifeRoom, lifeFill;
        Text lifeText;
        float hitShown;

        void Label2()
        {
            bool g = owner.sentry;
            camHelp.text = g ? "Mouse  aim      Left mouse  fire      Scroll  zoom      A / D  other gun      1  automatic      2  manual      E  leave" : "A / D  other camera      Mouse  turn it      Scroll  zoom      Hold the square on a guard, or click, to mark him      E  leave";
            if (onPhone) camHelp.text = g ? "Mouse  aim      Left mouse  fire      A / D  other gun      1  automatic      2  manual      F  cameras      Left Alt  put it away" : "A / D  other camera      Mouse  turn it      Scroll  zoom      F  sentry guns      Left Alt  put it away";
            if (!square[0])
            {
                for (int i = 0; i < 8; i++) square[i] = Box(live, 0f, 0f, 1f, 1f, Color.white);
                squareText = Guide(live, 0f, 0f, 420f, 30f, 22, Color.white, "");
                squareText.alignment = TextAnchor.UpperCenter;
                modeBack = Box(live, 60f, 196f, 420f, 46f, new Color(0f, 0f, 0f, 0.55f));
                mode = Guide(live, 76f, 204f, 420f, 34f, 25, Color.white, "");
                for (int i = 0; i < 2; i++)
                {
                    choiceBack[i] = Box(live, 60f + i * 290f, 196f, 280f, 60f, new Color(0f, 0f, 0f, 0.6f));
                    choice[i] = Guide(live, 60f + i * 290f, 196f, 280f, 60f, 25, Color.white, i == 0 ? "1   AUTOMATIC" : "2   MANUAL");
                    choice[i].alignment = TextAnchor.MiddleCenter;
                }
                askBack = Box(live, 510f, 330f, 900f, 400f, new Color(0.02f, 0.03f, 0.03f, 0.94f));
                ask = Guide(live, 550f, 356f, 820f, 350f, 30, Color.white, "");
                ask.alignment = TextAnchor.MiddleCenter;
            }
            if (!lifeBack)
            {
                lifeBack = Box(live, 60f, 272f, 570f, 44f, new Color(0f, 0f, 0f, 0.55f));
                lifeText = Guide(live, 74f, 281f, 300f, 30f, 22, Color.white, "");
                lifeRoom = Box(live, 330f, 287f, 284f, 14f, new Color(1f, 1f, 1f, 0.16f));
                lifeFill = Box(live, 330f, 287f, 284f, 14f, Green);
            }
            lifeBack.enabled = lifeText.enabled = lifeRoom.enabled = lifeFill.enabled = g;
            if (cross == null)
            {
                cross = new Image[5];
                for (int i = 0; i < 5; i++) cross[i] = Box(live, 0f, 0f, 1f, 1f, Red);
            }
            foreach (var c in cross) c.enabled = g;
            foreach (var q in square) q.enabled = !g;
            squareText.enabled = !g;
            mode.enabled = modeBack.enabled = false;
            for (int i = 0; i < 2; i++) choiceBack[i].enabled = choice[i].enabled = g;
            askBack.enabled = ask.enabled = false;
            if (g) SentryGun.Wait();
            noSignal.enabled = false;
        }

        /// The next gun that still works. Also used by the self-test.
        public void Pick(int step)
        {
            int n = SentryGun.All.Count;
            if (gun >= 0 && gun < n) SentryGun.All[gun].byHand = false;
            for (int i = 0; i < n; i++)
            {
                gun = ((gun + step) % n + n) % n;
                if (!SentryGun.All[gun].Broken) break;
            }
            if (n == 0) return;
            SentryGun.All[gun].byHand = true;
            zoom = 52f;
            glitch = 1f;
            Sfx.Play2D("Static", 0.35f);
        }

        public SentryGun Gun => gun >= 0 && gun < SentryGun.All.Count ? SentryGun.All[gun] : null;

        /// Looking along the barrel of a sentry gun, with your finger on the trigger.
        void Gunner()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null || !Gun) return;
            if (Time.time > opened + 0.3f)
            {
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Pick(1);
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Pick(-1);
                if (onPhone ? kb.leftAltKey.wasPressedThisFrame : kb.eKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { owner.Leave(); return; }
                if (onPhone && kb.fKey.wasPressedThisFrame && owner.SwapPhone()) return;
                Vector2 d = mouse.delta.ReadValue() * (0.06f * zoom / 58f * GameSettings.Sensitivity);
                Gun.Steer(d.x, -d.y);
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.1f) zoom = Mathf.Clamp(zoom * (s > 0f ? 0.82f : 1.2f), 12f, 60f);
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Choose(true);
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Choose(false);
                if (kb.tKey.wasPressedThisFrame) Choose(!SentryGun.Automatic);
                if (SentryGun.Chosen && mouse.leftButton.isPressed && Gun.Trigger()) hitShown = 1f;
            }
            // in the middle of the picture you sit in the root's own width, not in 1920
            float shift = (root.rect.width - 1920f) * 0.5f;
            askBack.enabled = ask.enabled = !SentryGun.Chosen;
            if (!SentryGun.Chosen)
            {
                At(askBack.rectTransform, 510f + shift, 330f, 900f, 400f); At(ask.rectTransform, 550f + shift, 356f, 820f, 350f);
                ask.text = "<b>HOW SHOULD THE GUNS WORK?</b>\n\n<color=#66e694><b>1   AUTOMATIC</b></color>\nThe guns fire on guards by themselves\n\n<color=#ffc252><b>2   MANUAL</b></color>\nThe guns stay quiet. Only you pull the trigger";
            }
            for (int i = 0; i < 2; i++)
            {
                bool on = SentryGun.Chosen && SentryGun.Automatic == (i == 0);
                choiceBack[i].color = on ? i == 0 ? new Color(0.10f, 0.42f, 0.22f, 0.92f) : new Color(0.52f, 0.36f, 0.06f, 0.92f) : new Color(0f, 0f, 0f, 0.55f);
                choice[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            }
            GunPicture();
        }

        /// The camera turns itself up at night. By day that would only burn the picture out.
        static float Gain => Mathf.Lerp(0.95f, 2.6f, DayCycle.Instance ? DayCycle.Instance.Night : 1f);

        /// The gun's own view with everything that is written over it.
        void GunPicture()
        {
            var g = Gun;
            glitch = Mathf.MoveTowards(glitch, 0f, Time.deltaTime * 2.6f);
            if (look) { look.SetFloat("_Glitch", g.Broken ? 1f : glitch * glitch); look.SetFloat("_Gain", Gain); }
            noSignal.enabled = g.Broken;
            infrared.intensity = 26f * Mathf.Lerp(0.12f, 1f, DayCycle.Instance ? DayCycle.Instance.Night : 1f); // by day it would only wash everything out
            infrared.transform.localPosition = Vector3.forward * 1.3f; // past the barrels, or they would glow white
            eye.transform.SetPositionAndRotation(g.eye.position, g.tilt.rotation);
            eye.fieldOfView = Mathf.Lerp(eye.fieldOfView, zoom, 1f - Mathf.Exp(-10f * Time.deltaTime));
            eye.enabled = !g.Broken;
            hitShown = Mathf.MoveTowards(hitShown, 0f, Time.deltaTime * 4f);
            Color c = Color.Lerp(Red, Color.white, hitShown);
            float mx = root.rect.width * 0.5f, my = root.rect.height * 0.5f, gap = 10f + 8f * hitShown;
            At(cross[0].rectTransform, mx - gap - 26f, my - 1f, 26f, 2f); At(cross[1].rectTransform, mx + gap, my - 1f, 26f, 2f);
            At(cross[2].rectTransform, mx - 1f, my - gap - 26f, 2f, 26f); At(cross[3].rectTransform, mx - 1f, my + gap, 2f, 26f);
            At(cross[4].rectTransform, mx - 2f, my - 2f, 4f, 4f);
            foreach (var i in cross) i.color = c;
            float life = g.Broken ? 0f : g.Health;
            lifeFill.rectTransform.sizeDelta = new Vector2(284f * life, 14f);
            lifeFill.color = life < 0.3f ? Red : life < 0.6f ? Amber : Green;
            lifeText.text = g.Broken ? "GUN DESTROYED" : "GUN HEALTH   " + Mathf.CeilToInt(life * 100f) + " %";
            int seen = Boxes(g.eye.position, 90f, g.Broken, out _);
            camName.text = "FIRE CONTROL   GUN " + (gun + 1) + "   " + Hud.PlaceNear(g.transform.position).ToUpperInvariant();
            int left = 0;
            foreach (var o in SentryGun.All) if (!o.Broken) left++;
            camInfo.text = (DayCycle.Instance ? DayCycle.Instance.Clock + "      " : "") + left + " guns online\n" + (seen == 0 ? "nobody in view" : seen == 1 ? "1 guard in view" : seen + " guards in view");
        }

        // ---------------------------------------------------------------- cameras

        /// Switch to camera number i. Also used by the self-test.
        public void Show(int i)
        {
            if (SecurityCamera.All.Count == 0) return;
            if (shown < SecurityCamera.All.Count) SecurityCamera.All[shown].Release();
            shown = (i % SecurityCamera.All.Count + SecurityCamera.All.Count) % SecurityCamera.All.Count;
            pan = tilt = 0f;
            zoom = 58f;
            glitch = 1f;
            Sfx.Play2D("Static", 0.35f);
        }

        public void Turn(float x, float y) { pan = Mathf.Clamp(pan + x, -65f, 65f); tilt = Mathf.Clamp(tilt + y, -22f, 38f); }

        void Watch()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (SecurityCamera.All.Count == 0 || kb == null || mouse == null) return;
            if (Time.time > opened + 0.3f)
            {
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Show(shown + 1);
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Show(shown - 1);
                if (onPhone ? kb.leftAltKey.wasPressedThisFrame : kb.eKey.wasPressedThisFrame || kb.qKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { owner.Leave(); return; }
                if (onPhone && kb.fKey.wasPressedThisFrame && owner.SwapPhone()) return;
                Vector2 d = mouse.delta.ReadValue() * (0.06f * zoom / 58f);
                Turn(d.x, -d.y);
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.1f) zoom = Mathf.Clamp(zoom * (s > 0f ? 0.86f : 1.16f), 14f, 62f);
            }

            var c = SecurityCamera.All[shown];
            glitch = Mathf.MoveTowards(glitch, 0f, Time.deltaTime * 2.6f);
            if (look) { look.SetFloat("_Glitch", c.Broken ? 1f : glitch * glitch); look.SetFloat("_Gain", Gain); }
            noSignal.enabled = c.Broken;
            infrared.transform.localPosition = Vector3.zero;
            c.Aim(pan, tilt, out Vector3 at, out Quaternion turn);
            eye.transform.SetPositionAndRotation(at, turn);
            eye.fieldOfView = Mathf.Lerp(eye.fieldOfView, zoom, 1f - Mathf.Exp(-10f * Time.deltaTime));
            eye.enabled = !c.Broken && Time.frameCount % 2 == 0; // half the frame rate, like the real thing

            int seen = Boxes(at, 70f, c.Broken, out GuardAI best);
            // keep him in the square for a moment and he is marked
            if (best != held) { held = best; lockOn = 0f; }
            if (best && !best.Tagged)
            {
                lockOn += Time.deltaTime / 0.45f;
                if (lockOn >= 1f || mouse.leftButton.wasPressedThisFrame) { best.Tag(); Hud.Message("Marked"); }
            }
            Square(best);

            Title(at, seen);
        }

        void Title(Vector3 at, int seen)
        {
            camName.text = "CAM " + (shown + 1).ToString("00") + "   " + Hud.PlaceNear(at).ToUpperInvariant();
            int clock = DayCycle.Instance ? (int)(DayCycle.Instance.Hour * 3600f) : 2 * 3600;
            camInfo.text = (Time.unscaledTime % 1.2f < 0.7f ? "<color=#ff4a40>●</color> REC   " : "    REC   ") + (clock / 3600).ToString("00") + ":" + (clock / 60 % 60).ToString("00") + ":" + (clock % 60).ToString("00") + "      " + (shown + 1) + " / " + SecurityCamera.All.Count + "\n" + (seen == 0 ? "nobody in view" : seen == 1 ? "1 guard in view" : seen + " guards in view");
        }

        /// Four corners in the middle of the picture. They close in on whoever is inside.
        void Square(GuardAI inside)
        {
            float mx = root.rect.width * 0.5f, my = root.rect.height * 0.5f, size = inside && !inside.Tagged ? Mathf.Lerp(112f, 78f, lockOn) : inside ? 84f : 112f;
            const float Long = 34f, T = 3f;
            Color c = inside ? inside.Tagged ? Amber : Color.Lerp(Color.white, Green, lockOn) : new Color(1f, 1f, 1f, 0.75f);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sy = i < 2 ? -1f : 1f, x = mx + sx * size, y = my + sy * size;
                At(square[i * 2].rectTransform, sx < 0f ? x : x - Long, y - T * 0.5f, Long, T);
                At(square[i * 2 + 1].rectTransform, x - T * 0.5f, sy < 0f ? y : y - Long, T, Long);
                square[i * 2].color = square[i * 2 + 1].color = c;
            }
            squareText.color = c;
            squareText.text = inside ? inside.Tagged ? "MARKED" : "MARKING  " + Mathf.RoundToInt(lockOn * 100f) + " %" : "";
            At(squareText.rectTransform, mx - 210f, my + size + 12f, 420f, 30f);
        }

        /// Draws a frame around every guard in the picture. best = the one closest to the middle.
        int Boxes(Vector3 at, float far, bool off, out GuardAI best)
        {
            int seen = 0, used = 0;
            float w = root.rect.width, tall = root.rect.height;
            best = null;
            float bestOff = 0.115f;
            if (!off)
                foreach (var g in GuardAI.All)
                {
                    if (g.IsOut) continue;
                    Vector3 head = eye.WorldToViewportPoint(g.HeadPosition + Vector3.up * 0.18f), feet = eye.WorldToViewportPoint(g.transform.position);
                    if (head.z < 0.5f || head.z > far || head.x < 0f || head.x > 1f || head.y < 0f || feet.y > 1f) continue;
                    if (Physics.Linecast(at, g.HeadPosition, Layers.World, QueryTriggerInteraction.Ignore) && Physics.Linecast(at, g.BodyPosition, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                    seen++;
                    float high = Mathf.Max(26f, (head.y - feet.y) * tall), wide = high * 0.52f, x = (head.x + feet.x) * 0.5f * w - wide * 0.5f, y = (1f - head.y) * tall;
                    Frame(used++, x, y, wide, high, g.Tagged ? Amber : new Color(1f, 1f, 1f, 0.85f), (g.Tagged ? "MARKED  " : "") + Mathf.RoundToInt(head.z) + " m");
                    float aside = new Vector2(head.x - 0.5f, (head.y + feet.y) * 0.5f - 0.5f).magnitude;
                    if (aside < bestOff) { bestOff = aside; best = g; }
                }
            for (int i = used * 4; i < boxes.Count; i++) boxes[i].enabled = false;
            for (int i = used; i < boxNames.Count; i++) boxNames[i].enabled = false;
            return seen;
        }

        void Frame(int i, float x, float y, float w, float h, Color c, string name)
        {
            while (boxes.Count < (i + 1) * 4) boxes.Add(Box(live, 0f, 0f, 1f, 1f, Color.white));
            while (boxNames.Count <= i) boxNames.Add(Label(live, 0f, 0f, 240f, 24f, 17, Color.white, ""));
            const float T = 3f;
            var r = new[] { new Vector4(x, y, w, T), new Vector4(x, y + h, w, T), new Vector4(x, y, T, h), new Vector4(x + w, y, T, h) };
            for (int k = 0; k < 4; k++) { var b = boxes[i * 4 + k]; b.enabled = true; b.color = c; At(b.rectTransform, r[k].x, r[k].y, r[k].z, r[k].w); }
            boxNames[i].enabled = true;
            boxNames[i].color = c;
            boxNames[i].text = name;
            At(boxNames[i].rectTransform, x, y - 24f, 240f, 24f);
        }

        // ---------------------------------------------------------------- running

        void Update()
        {
            if (!Open || !canvas || !canvas.enabled || !MissionManager.Playing) return;
            if (sending) { Transmit(); return; }
            if (Live) { if (owner.sentry) Gunner(); else Watch(); return; }
            Type();
            if (!Open || Live) return;
            Glow();
        }

        public void Close()
        {
            sending = false;
            if (codes) codes.gameObject.SetActive(false);
            if (!Open) return;
            if (Live)
            {
                var p = PlayerController.Instance;
                if (p) p.cam.cullingMask = oldMask;
                PlanarReflection.Viewer = null;
                VolumetricFogFeature.Thin = 1f;
                if (eye) eye.gameObject.SetActive(false);
                foreach (var c in SecurityCamera.All) c.Release();
                foreach (var g in SentryGun.All) g.byHand = false;
            }
            OffPhone();
            Open = Live = false;
            canvas.enabled = false;
            if (MissionManager.Running) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void OnDestroy()
        {
            Open = false;
            if (feed) feed.Release();
            if (look) Destroy(look);
            if (lens) Destroy(lens.gameObject);
            if (glassPicture) glassPicture.Release();
            if (wideFeed) wideFeed.Release();
            if (photo) photo.Release();
            if (glass) Destroy(glass);
        }
    }
}
