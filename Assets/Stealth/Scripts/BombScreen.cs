#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// The charge in your hands: a slip of paper with the code, a small keypad, and the ACTIVATE button.
    public class BombScreen : MonoBehaviour
    {
        public static bool Open { get; private set; }
        public static BombScreen Instance { get; private set; }

        public string Code { get; private set; }
        string typed = "";
        ObjectiveInteractable bomb;
        Canvas canvas;
        CanvasScaler scaler;
        Font mono, hand;
        Text display, state, paper;
        Image go;
        readonly Image[] keys = new Image[12];
        readonly Vector2[] keyAt = new Vector2[12];
        static readonly string[] Names = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "DEL", "0", "CLR" };
        float opened, wrong, armed, health;
        static readonly Color Case = new Color(0.115f, 0.125f, 0.115f), Edge = new Color(0.20f, 0.215f, 0.20f), KeyUp = new Color(0.24f, 0.255f, 0.24f), KeyOver = new Color(0.36f, 0.38f, 0.35f), Lcd = new Color(0.045f, 0.075f, 0.05f), Glow = new Color(0.45f, 1f, 0.55f), Red = new Color(1f, 0.30f, 0.22f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Open = false; Instance = null; }
        public static void Forget() { Open = false; }

        public static void Begin(ObjectiveInteractable who)
        {
            if (!Instance) { Instance = new GameObject("Bomb screen").AddComponent<BombScreen>(); Instance.Build(); }
            Instance.Show(who);
        }

        // Measured from the middle of a 1080-high screen, y up.
        Image Box(string name, Transform parent, float x, float y, float w, float h, Color c)
        {
            var i = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = c;
            i.raycastTarget = false;
            i.rectTransform.anchoredPosition = new Vector2(x, y);
            i.rectTransform.sizeDelta = new Vector2(w, h);
            return i;
        }

        Text Label(Transform parent, float x, float y, float w, float h, int size, Color c, string text, Font f, TextAnchor at = TextAnchor.MiddleCenter)
        {
            var t = new GameObject("Text", typeof(RectTransform)).AddComponent<UiText>();
            t.transform.SetParent(parent, false);
            t.latin = f; t.font = f; t.fontSize = size; t.color = c; t.text = text; t.alignment = at;
            t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.rectTransform.anchoredPosition = new Vector2(x, y);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            return t;
        }

        void Build()
        {
            mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Lucida Console", "Courier New", "DejaVu Sans Mono" }, 40);
            hand = Font.CreateDynamicFontFromOSFont(new[] { "Ink Free", "Segoe Print", "Bradley Hand ITC", "Comic Sans MS", "DejaVu Sans" }, 50);
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            Box("Dark", transform, 0f, 0f, 6000f, 3000f, new Color(0f, 0f, 0f, 0.62f));

            // The slip of paper
            var slip = Box("Paper shadow", transform, -468f, -14f, 470f, 560f, new Color(0f, 0f, 0f, 0.4f)).transform;
            slip.localRotation = Quaternion.Euler(0f, 0f, 4.5f);
            slip = Box("Paper", transform, -480f, 0f, 470f, 560f, new Color(0.90f, 0.865f, 0.76f)).transform;
            slip.localRotation = Quaternion.Euler(0f, 0f, 4.5f);
            for (int i = 0; i < 9; i++) Box("Line", slip, 0f, 150f - i * 48f, 420f, 1.6f, new Color(0.35f, 0.45f, 0.62f, 0.35f));
            Box("Margin", slip, -170f, 0f, 1.6f, 560f, new Color(0.75f, 0.25f, 0.2f, 0.4f));
            Box("Tape", slip, 0f, 280f, 130f, 44f, new Color(0.80f, 0.74f, 0.55f, 0.75f)).transform.localRotation = Quaternion.Euler(0f, 0f, -3f);
            Color ink = new Color(0.10f, 0.13f, 0.30f);
            Label(slip, 24f, 205f, 360f, 60f, 36, ink, "Charge no. 3", hand);
            paper = Label(slip, 24f, 42f, 420f, 110f, 74, ink, "", hand);
            Label(slip, 24f, -112f, 350f, 190f, 28, ink, "Type it in.\nPress ACTIVATE.\nThen RUN. 25 seconds!", hand);

            // The device
            var box = Box("Edge", transform, 260f, 0f, 620f, 860f, Edge).transform;
            Box("Case", box, 0f, 0f, 604f, 844f, Case);
            foreach (float x in new[] { -280f, 280f }) foreach (float y in new[] { -400f, 400f }) Box("Screw", box, x, y, 16f, 16f, new Color(0.45f, 0.46f, 0.44f));
            Box("Screen", box, 0f, 312f, 520f, 130f, Lcd);
            display = Label(box, 0f, 318f, 500f, 90f, 76, Glow, "", mono);
            state = Label(box, 0f, 226f, 520f, 34f, 22, new Color(0.7f, 0.75f, 0.7f), "", mono);
            for (int i = 0; i < 12; i++)
            {
                keyAt[i] = new Vector2(-172f + i % 3 * 172f, 142f - i / 3 * 104f);
                keys[i] = Box("Key " + Names[i], box, keyAt[i].x, keyAt[i].y, 156f, 90f, KeyUp);
                Label(keys[i].transform, 0f, 0f, 150f, 80f, i == 9 || i == 11 ? 28 : 42, new Color(0.92f, 0.94f, 0.9f), Names[i], mono);
                keyAt[i] += new Vector2(260f, 0f);
            }
            go = Box("Activate", box, 0f, -330f, 500f, 110f, Red);
            Label(go.transform, 0f, 0f, 480f, 90f, 44, Color.white, "ACTIVATE", mono);
            Label(transform, 0f, -480f, 1400f, 40f, 24, new Color(1f, 1f, 1f, 0.8f), "Type the numbers or click them      Enter  activate      Q  leave", mono);
        }

        void Show(ObjectiveInteractable who)
        {
            if (bomb != who) Code = null; // every charge has its own slip of paper
            bomb = who;
            if (Code == null) { Code = ""; for (int i = 0; i < 6; i++) Code += Random.Range(0, 10); }
            paper.text = Code.Substring(0, 3) + " " + Code.Substring(3);
            typed = "";
            wrong = armed = -1f;
            opened = Time.time;
            health = PlayerController.Instance.Health;
            Open = true;
            canvas.enabled = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Sfx.Play2D("Draw", 0.4f);
            Refresh();
        }

        void Refresh()
        {
            display.text = armed >= 0f ? "ARMED" : typed.PadRight(6, '_').Insert(3, " ");
            display.color = armed >= 0f || wrong >= 0f ? Red : Glow;
            state.text = armed >= 0f ? "RUN!" : wrong >= 0f ? "WRONG CODE. LOOK AT THE PAPER" : typed.Length < 6 ? "ENTER THE CODE" : "NOW PRESS ACTIVATE";
        }

        /// One key. Also used by the self-test.
        public void Press(string key)
        {
            if (armed >= 0f) return;
            wrong = -1f;
            if (key == "DEL") { if (typed.Length > 0) typed = typed.Substring(0, typed.Length - 1); }
            else if (key == "CLR") typed = "";
            else if (typed.Length < 6) typed += key;
            Sfx.Play2D(Sfx.Any("Key", 3), 0.5f);
            Refresh();
        }

        public void Activate()
        {
            if (armed >= 0f) return;
            if (typed == Code) { armed = 0f; Sfx.Play2D("Access", 0.7f); }
            else { wrong = 0f; typed = ""; Sfx.Play2D("Wrong", 0.6f); }
            Refresh();
        }

        void Close()
        {
            Open = false;
            canvas.enabled = false;
            if (MissionManager.Running) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        void Update()
        {
            if (!Open) return;
            var p = PlayerController.Instance;
            if (p.Dead) { Close(); return; }
            if (!MissionManager.Playing) return;
            if (armed >= 0f)
            {
                armed += Time.deltaTime;
                if (armed > 0.7f) { Close(); bomb.Arm(); }
                return;
            }
            if (p.Health < health - 0.5f) { Hud.Message("You are hit. Finish the charge later!"); Close(); return; }
            health = p.Health;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null || Time.time < opened + 0.15f) return;
            for (int i = 0; i < 10; i++)
                if (kb[i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1)].wasPressedThisFrame || kb[Key.Numpad0 + i].wasPressedThisFrame) Press(i.ToString());
            if (kb.backspaceKey.wasPressedThisFrame) Press("DEL");
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { Activate(); return; }
            if (kb.qKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { Close(); return; }

            Vector2 m = mouse.position.ReadValue();
            float k = 1f / Mathf.Max(0.01f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
            Vector2 at = (m - new Vector2(Screen.width, Screen.height) * 0.5f) * k;
            bool click = mouse.leftButton.wasPressedThisFrame;
            for (int i = 0; i < 12; i++)
            {
                bool over = Mathf.Abs(at.x - keyAt[i].x) < 78f && Mathf.Abs(at.y - keyAt[i].y) < 45f;
                keys[i].color = over ? KeyOver : KeyUp;
                if (over && click) { Press(Names[i]); return; }
            }
            bool big = Mathf.Abs(at.x - 260f) < 250f && Mathf.Abs(at.y + 330f) < 55f;
            go.color = big ? new Color(1f, 0.42f, 0.32f) : typed.Length == 6 ? Red : new Color(0.55f, 0.16f, 0.13f);
            if (big && click) Activate();
        }

        void OnDestroy() { Open = false; }
    }
}
