#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// Pause and options. Mouse or keyboard: up and down to move, left and right to change.
    [DefaultExecutionOrder(30)]
    public class PauseMenu : MonoBehaviour
    {
        class Row { public string name; public Func<string> value; public Action<int> change; public Action use; public Text label, shown; public Image back; public Image[] swatches; public float y, high; public bool playing; }

        static readonly Color Panel = new Color(0.045f, 0.058f, 0.060f, 0.96f), Idle = new Color(1f, 1f, 1f, 0.035f), Over = new Color(1f, 0.76f, 0.32f, 0.20f), Ink = new Color(0.90f, 0.93f, 0.90f), Dim = new Color(0.60f, 0.67f, 0.63f), Amber = new Color(1f, 0.76f, 0.32f);
        const float X = 610f, W = 700f;

        Canvas canvas;
        RectTransform root;
        Font font;
        readonly List<Row> rows = new List<Row>();
        int at;
        Vector2 lastMouse;
        /// The welcome screen opens the same page as its settings.
        public static bool FromMenu;
        Text head, foot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { FromMenu = false; }

        public bool Shown => canvas && canvas.enabled;

        void Awake()
        {
            FromMenu = false;
            GameSettings.Apply();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            var s = gameObject.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            root = (RectTransform)transform;
            Build();
            canvas.enabled = false;
        }

        void OnDestroy() { GameSettings.Restore(); }

        void Build()
        {
            Box(-600f, -200f, 3200f, 1500f, new Color(0.01f, 0.02f, 0.02f, 0.72f));
            Box(X - 60f, 80f, W + 120f, 920f, Panel);
            Box(X - 60f, 80f, 6f, 920f, Amber);
            head = Label(X, 104f, W, 60f, 44, Ink, "<b>PAUSED</b>", TextAnchor.UpperLeft);
            float y = 170f;
            void Button(string name, Action use, bool playing = false) { Add(new Row { name = name, use = use, playing = playing }, ref y, 42f); }
            void Choice(string name, Func<string> value, Action<int> change) { Add(new Row { name = name, value = value, change = change }, ref y, 42f); }
            void Head(string name) { y += 6f; Label(X, y, W, 26f, 17, Amber, name, TextAnchor.UpperLeft); y += 25f; }

            Button("Resume", Close);
            Button("Restart mission", () => MissionManager.Instance.RestartMission(), true);
            Button("Instructions", () => MainMenu.Instance.Read(true), true);
            Head("WEAPONS");
            Choice("Laser sight", () => GameSettings.Laser ? "On" : "Off", d => GameSettings.Laser = !GameSettings.Laser);
            Choice("Laser colour", () => GameSettings.LaserColours[GameSettings.LaserColour].name, d => GameSettings.LaserColour = Wrap(GameSettings.LaserColour + d, GameSettings.LaserColours.Length));
            var laser = rows[rows.Count - 1];
            laser.swatches = new Image[GameSettings.LaserColours.Length];
            for (int i = 0; i < laser.swatches.Length; i++) laser.swatches[i] = Box(X + 214f + i * 36f, laser.y + 10f, 26f, 24f, GameSettings.LaserColours[i].colour);
            Head("GAME");
            Choice("Language", () => Loc.Name(GameSettings.Language), d => GameSettings.Language = (Language)Wrap((int)GameSettings.Language + d, 3));
            Choice("Difficulty", () => GameSettings.Difficulty.ToString(), d => GameSettings.Difficulty = (Difficulty)Wrap((int)GameSettings.Difficulty + d, 4));
            Choice("Mouse speed", () => GameSettings.Sensitivity.ToString("0.0"), d => GameSettings.Sensitivity = Mathf.Clamp(Mathf.Round((GameSettings.Sensitivity + d * 0.1f) * 10f) / 10f, 0.2f, 3f));
            Choice("Volume", () => Mathf.RoundToInt(GameSettings.Volume * 100f) + " %", d => GameSettings.Volume = Mathf.Clamp01(Mathf.Round((GameSettings.Volume + d * 0.1f) * 10f) / 10f));
            Head("PICTURE");
            Choice("Graphics", () => GameSettings.Graphics.ToString(), d => GameSettings.Graphics = (Graphics3D)Wrap((int)GameSettings.Graphics + d, 4));
            Choice("Rain", () => GameSettings.Rain == 0 ? "Off" : GameSettings.Rain * 10 + " %", d => GameSettings.Rain = Mathf.Clamp(GameSettings.Rain + d, 0, 10));
            Choice("Fog", () => GameSettings.Fog == 0 ? "Off" : GameSettings.Fog * 10 + " %", d => GameSettings.Fog = Mathf.Clamp(GameSettings.Fog + d, 0, 15));
            y += 8f;
            Button("Quit to main menu", () => MissionManager.Instance.ToMenu(), true);
            Button("Quit to desktop", Quit, true);
            foot = Label(X, 960f, W, 30f, 18, Dim, "Up / Down  move        Left / Right  change        Esc  back to the game", TextAnchor.UpperLeft);
        }

        static int Wrap(int i, int n) => (i % n + n) % n;

        void Add(Row r, ref float y, float high)
        {
            r.y = y;
            r.high = high - 4f;
            r.back = Box(X - 14f, y, W + 28f, r.high, Idle);
            r.label = Label(X, y, 420f, r.high, 23, Ink, r.name, TextAnchor.MiddleLeft);
            if (r.value != null) r.shown = Label(X + W - 260f, y, 260f, r.high, 23, Ink, "", TextAnchor.MiddleRight);
            rows.Add(r);
            y += high;
        }

        static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        Image Box(float x, float y, float w, float h, Color c)
        {
            var i = new GameObject("Box", typeof(RectTransform)).AddComponent<Image>();
            i.transform.SetParent(root, false);
            i.color = c;
            i.raycastTarget = false;
            Place(i.rectTransform, x, y, w, h);
            return i;
        }

        Text Label(float x, float y, float w, float h, int size, Color c, string text, TextAnchor side)
        {
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<UiText>();
            t.transform.SetParent(root, false);
            t.font = font;
            t.fontSize = size;
            t.color = c;
            t.text = text;
            t.alignment = side;
            t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Place(t.rectTransform, x, y, w, h);
            return t;
        }

        /// Filled in by the editor tools, because Quit does nothing inside the editor.
        public static Action StopInEditor;

        void Close() { if (FromMenu) { FromMenu = false; Sfx.Play2D("Key1", 0.3f); } else MissionManager.Instance.Resume(); }

        public void Quit()
        {
            if (StopInEditor != null) StopInEditor(); else Application.Quit();
        }

        void Update()
        {
            var m = MissionManager.Instance;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (!m || kb == null || mouse == null) return;
            if (m.State != MissionState.Menu) FromMenu = false;
            if (FromMenu && canvas.enabled && kb.escapeKey.wasPressedThisFrame) { Close(); canvas.enabled = false; return; }
            bool show = m.State == MissionState.Paused && !(MainMenu.Instance && MainMenu.Instance.Reading) || FromMenu;
            if (show && !canvas.enabled) { at = 0; since = 0; Refresh(); }
            canvas.enabled = show;
            if (!show) return;
            if (since++ < 2) return; // the click that opened it

            float k = 1f / Mathf.Max(0.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
            Vector2 p = mouse.position.ReadValue();
            // wider screens add room on both sides
            float x = p.x * k - (Screen.width * k - 1920f) * 0f, y = (Screen.height - p.y) * k;
            bool moved = (p - lastMouse).sqrMagnitude > 1f;
            lastMouse = p;

            int over = rows.FindIndex(r => !(r.playing && FromMenu) && x > X - 14f && x < X + W + 14f && y > r.y && y < r.y + r.high);
            if (moved && over >= 0) at = over;
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) { do at = Wrap(at + 1, rows.Count); while (rows[at].playing && FromMenu); Sfx.Play2D("Key1", 0.2f); }
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) { do at = Wrap(at - 1, rows.Count); while (rows[at].playing && FromMenu); Sfx.Play2D("Key1", 0.2f); }

            Row row = rows[at];
            int step = 0;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) step = 1;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) step = -1;
            bool click = mouse.leftButton.wasPressedThisFrame && over == at, back = mouse.rightButton.wasPressedThisFrame && over == at, enter = kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            if (row.use != null) { if (click || enter) { row.use(); return; } }
            else
            {
                if (row.swatches != null && click)
                    for (int i = 0; i < row.swatches.Length; i++) if (x > X + 211f + i * 36f && x < X + 243f + i * 36f) { GameSettings.LaserColour = i; Sfx.Play2D("Tag", 0.3f); GameSettings.Save(); Refresh(); return; }
                if (click || enter) step = 1;
                if (back) step = -1;
                if (step != 0) Change(at, step);
            }
            Refresh();
        }

        /// Also used by the self-test.
        public void Change(int row, int step) { rows[row].change?.Invoke(step); Sfx.Play2D("Tag", 0.3f); GameSettings.Save(); Refresh(); }

        int since;

        void Refresh()
        {
            head.text = FromMenu ? "<b>SETTINGS</b>" : "<b>PAUSED</b>";
            foot.text = "Up / Down  move        Left / Right  change        " + (FromMenu ? "Esc  back" : "Esc  back to the game");
            rows[0].label.text = FromMenu ? "Back" : "Resume";
            foreach (var r in rows) if (r.playing) r.back.enabled = r.label.enabled = !FromMenu;
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                r.back.color = i == at ? Over : Idle;
                if (r.shown) r.shown.text = i == at ? "<color=#ffc252><</color>  " + r.value() + "  <color=#ffc252>></color>" : r.value();
                if (r.swatches == null) continue;
                for (int k = 0; k < r.swatches.Length; k++)
                {
                    bool on = k == GameSettings.LaserColour;
                    Place(r.swatches[k].rectTransform, X + 214f + k * 36f - (on ? 3f : 0f), r.y + (on ? 5f : 10f), on ? 32f : 26f, on ? 30f : 20f);
                    Color c = GameSettings.LaserColours[k].colour;
                    r.swatches[k].color = on ? c : new Color(c.r, c.g, c.b, 0.55f);
                }
            }
        }
    }
}
