using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// The welcome screen: SILENT OPS : GHOST. Behind it a slow camera looks over the base.
    [DefaultExecutionOrder(28)]
    public class MainMenu : MonoBehaviour
    {
        public Camera view;
        [Tooltip("The camera glides from here to there and back.")]
        public Transform from, to;
        public Transform lookAt;
        [Tooltip("What stands in front of that camera. Only there while the welcome screen is open.")]
        public GameObject set;

        class Item { public string name; public Action use; public Text label; public Image bar; public float y; }

        static readonly Color Ink = new Color(0.93f, 0.95f, 0.93f), Dim = new Color(0.70f, 0.76f, 0.73f), Amber = new Color(1f, 0.76f, 0.32f);
        public static MainMenu Instance { get; private set; }
        /// The instructions page is open, from here or from the pause menu.
        public bool Reading { get; private set; }

        Canvas canvas;
        RectTransform main, page;
        Image black;
        readonly List<Item> items = new List<Item>();
        int at;
        Vector2 lastMouse;
        float since;
        bool leaving;
        AudioSource music;

        void Awake()
        {
            Instance = this;
            Reading = leaving = false;
            since = 0f; at = 0;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 58;
            var s = gameObject.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Build();
            canvas.enabled = false;
            if (view) view.enabled = false;
        }

        // ---------------------------------------------------------------- building it

        RectTransform Page(string name)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(transform, false);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        static Image Box(Transform parent, float x, float y, float w, float h, Color c)
        {
            var i = new GameObject("Box", typeof(RectTransform)).AddComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = c;
            i.raycastTarget = false;
            Place(i.rectTransform, x, y, w, h);
            return i;
        }

        static Text Label(Transform parent, float x, float y, float w, float h, int size, Color c, string text, TextAnchor side = TextAnchor.UpperLeft)
        {
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<UiText>();
            t.transform.SetParent(parent, false);
            t.fontSize = size;
            t.color = c;
            t.alignment = side;
            t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }

        void Build()
        {
            main = Page("Welcome");
            // darker toward the left, so the words stand out in day and night
            for (int i = 0; i < 24; i++) Box(main, -900f + (i == 0 ? 0f : 900f + (i - 1) * 42f), 0f, i == 0 ? 900f : 42f, 1600f, new Color(0.01f, 0.018f, 0.02f, 0.80f * (1f - i / 24f)));
            Label(main, 118f, 150f, 1200f, 130f, 104, Ink, "<b>SILENT OPS</b>");
            Box(main, 124f, 286f, 88f, 6f, Amber);
            Label(main, 236f, 262f, 900f, 70f, 54, Amber, "<b>G H O S T</b>");
            Label(main, 122f, 346f, 900f, 40f, 25, Dim, "Mission 1: Cold Wire");
            float y = 470f;
            void Item(string name, Action use)
            {
                var it = new Item { name = name, use = use, y = y };
                it.bar = Box(main, 96f, y + 6f, 6f, 50f, Amber);
                it.label = Label(main, 124f, y, 700f, 62f, 38, Ink, name, TextAnchor.MiddleLeft);
                items.Add(it);
                y += 78f;
            }
            Item("Play", Begin);
            Item("Instructions", () => Read(true));
            Item("Settings", () => PauseMenu.FromMenu = true);
            Item("Quit to desktop", () => FindAnyObjectByType<PauseMenu>().Quit());
            Label(main, 122f, 1000f, 1200f, 34f, 20, Dim, "Up / Down  move        Enter or click  choose");

            page = Page("Instructions");
            Box(page, -900f, -300f, 3800f, 1800f, new Color(0.01f, 0.018f, 0.02f, 0.90f));
            Label(page, 120f, 56f, 1200f, 70f, 50, Ink, "<b>INSTRUCTIONS</b>");
            Box(page, 122f, 124f, 88f, 5f, Amber);
            int half = (Instructions.Keys.Length + 1) / 2;
            for (int i = 0; i < Instructions.Keys.Length; i++)
            {
                float x = i < half ? 120f : 990f, top = 152f + i % half * 46f;
                if (i % half % 2 == 0) Box(page, x - 14f, top - 1f, 830f, 46f, new Color(1f, 1f, 1f, 0.035f));
                Label(page, x, top, 190f, 44f, 23, Amber, "<b>" + Instructions.Keys[i].key + "</b>", TextAnchor.MiddleLeft);
                Label(page, x + 200f, top, 610f, 44f, 23, Ink, Instructions.Keys[i].what, TextAnchor.MiddleLeft);
            }
            for (int i = 0; i < Instructions.Advice.Length; i++) Label(page, 120f, 780f + i * 40f, 1700f, 38f, 23, Dim, Instructions.Advice[i], TextAnchor.MiddleLeft);
            Label(page, 120f, 1010f, 900f, 36f, 23, Amber, "Esc  back");
            page.gameObject.SetActive(false);
            black = Box(transform, -900f, -300f, 3800f, 1800f, Color.black);
        }

        // ---------------------------------------------------------------- using it

        public void Read(bool on) { Reading = on; Sfx.Play2D(on ? "Tag" : "Key1", 0.3f); }

        void Begin()
        {
            if (leaving) return;
            leaving = true;
            since = 0f;
            Sfx.Play2D("Access", 0.5f);
        }

        void Update()
        {
            var m = MissionManager.Instance;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (!m) return;
            bool welcome = m.State == MissionState.Menu;
            if (view) Film(welcome);
            if (!welcome && m.State != MissionState.Paused) Reading = false;
            bool settings = PauseMenu.FromMenu;
            canvas.enabled = welcome && !settings || Reading;
            main.gameObject.SetActive(welcome && !Reading);
            page.gameObject.SetActive(Reading);
            since += Time.unscaledDeltaTime;
            black.color = new Color(0f, 0f, 0f, !welcome ? 0f : leaving ? Mathf.Clamp01(since / 0.9f) : 1f - Mathf.Clamp01((since - 0.2f) / 1.4f));
            if (leaving && welcome) { if (since > 1f) { leaving = false; if (view) { view.enabled = false; PlanarReflection.Viewer = null; } if (set) set.SetActive(false); Eyes(true); m.Begin(); } return; }
            if (!canvas.enabled || kb == null || mouse == null) return;
            if (Reading) { if (kb.escapeKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame && since > 0.3f) Read(false); return; }

            float k = 1f / Mathf.Max(0.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
            Vector2 p = mouse.position.ReadValue();
            float x = p.x * k, y = (Screen.height - p.y) * k;
            bool moved = (p - lastMouse).sqrMagnitude > 1f;
            lastMouse = p;
            int over = items.FindIndex(i => x > 90f && x < 760f && y > i.y && y < i.y + 66f), old = at;
            if (moved && over >= 0) at = over;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) at = (at + 1) % items.Count;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) at = (at + items.Count - 1) % items.Count;
            if (at != old) Sfx.Play2D("Key1", 0.2f);
            for (int i = 0; i < items.Count; i++)
            {
                bool on = i == at;
                items[i].bar.enabled = on;
                items[i].label.color = on ? Amber : Ink;
                float want = on ? 142f : 124f;
                var r = items[i].label.rectTransform;
                r.anchoredPosition = new Vector2(Mathf.Lerp(r.anchoredPosition.x, want, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)), r.anchoredPosition.y);
            }
            if (since > 0.4f && (kb.enterKey.wasPressedThisFrame || mouse.leftButton.wasPressedThisFrame && over == at)) items[at].use();
        }

        /// Presses one of the rows. Used by the self-test.
        public void Choose(int i) { at = i; items[i].use(); }

        void Eyes(bool on)
        {
            var p = PlayerController.Instance;
            if (!p) return;
            p.cam.enabled = p.weaponCamera.enabled = on;
        }

        void Film(bool on)
        {
            if (set && set.activeSelf != on) set.SetActive(on);
            if (view.enabled != on && !leaving) { view.enabled = on; Eyes(!on || MissionManager.Instance.State == MissionState.Cutscene); if (MissionManager.Instance.State == MissionState.Cutscene) Eyes(false); }
            if (!on) { if (PlanarReflection.Viewer == view) PlanarReflection.Viewer = null; return; }
            float k = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 0.05f), s = Time.unscaledTime;
            Vector3 at = Vector3.Lerp(from.position, to.position, k) + new Vector3(Mathf.PerlinNoise(s * 0.2f, 1f) - 0.5f, Mathf.PerlinNoise(2f, s * 0.25f) - 0.5f, 0f) * 0.05f;
            PlanarReflection.Viewer = view;
            view.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt.position - at));
        }
    }
}
