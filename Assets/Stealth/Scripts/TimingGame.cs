#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// One moment to get it right: a square runs along a line, and F must be pressed while it sits on the mark.
    [DefaultExecutionOrder(-30)]
    public class TimingGame : MonoBehaviour
    {
        public enum Result { None, Running, Won, Lost }

        public static Result State { get; private set; }
        /// Self-test: 1 always hits, 0 always misses, -1 leaves it to the keyboard.
        public static int Auto = -1;

        const float Track = 620f, Mark = 72f, Tolerance = 42f;
        static TimingGame one;
        CanvasGroup group;
        RectTransform runner;
        Image runnerFill, frameGlow, line;
        readonly Image[] frame = new Image[4];
        Image fuse;
        Text key, note;
        RectTransform mark;
        float t, target, sweep, shown, flash, wide;
        int pass;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { one = null; State = Result.None; Auto = -1; }

        /// hard: 1 for a man who sleeps, more for one who is awake.
        public static void Begin(float hard)
        {
            if (!one) { one = new GameObject("Timing game").AddComponent<TimingGame>(); one.Build(); }
            one.t = 0f;
            one.pass = 0;
            one.target = Random.Range(0.52f, 0.86f);
            one.sweep = 2.05f / hard;
            one.wide = Tolerance * (GameSettings.Difficulty == Difficulty.Easy ? 1.35f : 1f);
            one.flash = 0f;
            State = Result.Running;
        }

        public static void Clear() { State = Result.None; }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;
            var s = gameObject.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            Color ink = new Color(0.95f, 0.96f, 0.93f), gold = new Color(1f, 0.80f, 0.34f);
            Box("Shade", transform, new Vector2(0f, -372f), new Vector2(Track + 130f, 128f), new Color(0.02f, 0.025f, 0.03f, 0.46f));
            line = Box("Line", transform, new Vector2(0f, -372f), new Vector2(Track, 3f), new Color(1f, 1f, 1f, 0.5f));
            for (int i = 0; i <= 10; i++) Box("Tick", transform, new Vector2((i / 10f - 0.5f) * Track, -372f), new Vector2(2f, i % 5 == 0 ? 16f : 9f), new Color(1f, 1f, 1f, 0.35f));
            fuse = Box("Fuse", transform, new Vector2(0f, -430f), new Vector2(Track, 4f), gold);
            mark = new GameObject("Mark", typeof(RectTransform)).GetComponent<RectTransform>();
            mark.SetParent(transform, false);
            frameGlow = Box("Glow", mark, Vector2.zero, Vector2.one * Mark, new Color(gold.r, gold.g, gold.b, 0.16f));
            Box("Aim line", mark, Vector2.zero, new Vector2(3f, 92f), gold);
            float h = Mark * 0.5f;
            frame[0] = Box("Frame", mark, new Vector2(0f, h), new Vector2(Mark + 4f, 4f), gold);
            frame[1] = Box("Frame", mark, new Vector2(0f, -h), new Vector2(Mark + 4f, 4f), gold);
            frame[2] = Box("Frame", mark, new Vector2(h, 0f), new Vector2(4f, Mark + 4f), gold);
            frame[3] = Box("Frame", mark, new Vector2(-h, 0f), new Vector2(4f, Mark + 4f), gold);
            runnerFill = Box("Square", transform, Vector2.zero, new Vector2(34f, 34f), ink);
            runner = runnerFill.rectTransform;
            key = Words("Key", mark, new Vector2(0f, 74f), 34, gold, "<b>F</b>");
            note = Words("Note", transform, new Vector2(0f, -456f), 22, ink, "");
        }

        Image Box(string name, Transform parent, Vector2 at, Vector2 size, Color c)
        {
            var i = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = c;
            i.raycastTarget = false;
            i.rectTransform.anchoredPosition = at;
            i.rectTransform.sizeDelta = size;
            return i;
        }

        Text Words(string name, Transform parent, Vector2 at, int size, Color c, string text)
        {
            var w = new GameObject(name, typeof(RectTransform)).AddComponent<UiText>();
            w.transform.SetParent(parent, false);
            w.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            w.fontSize = size; w.color = c; w.text = text; w.alignment = TextAnchor.MiddleCenter; w.raycastTarget = false;
            w.rectTransform.anchoredPosition = at;
            w.rectTransform.sizeDelta = new Vector2(900f, 50f);
            return w;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool on = State == Result.Running && MissionManager.Playing;
            flash = Mathf.MoveTowards(flash, 0f, dt * 1.6f);
            shown = Mathf.MoveTowards(shown, on ? 1f : flash > 0.05f ? 1f : 0f, dt * 7f);
            group.alpha = shown;
            if (!on) return;

            t += dt / sweep;
            // there, and back once more
            float k = pass == 0 ? t : 1f - t;
            float x = (Mathf.Clamp01(k) - 0.5f) * Track, aim = (target - 0.5f) * Track, off = Mathf.Abs(x - aim);
            runner.anchoredPosition = new Vector2(x, -372f);
            mark.anchoredPosition = new Vector2(aim, -372f);
            bool inside = off < wide;
            runnerFill.color = inside ? new Color(0.55f, 1f, 0.62f) : new Color(0.95f, 0.96f, 0.93f);
            runner.localScale = Vector3.one * (inside ? 1.12f : 1f);
            frameGlow.color = new Color(1f, 0.80f, 0.34f, inside ? 0.42f : 0.14f);
            key.transform.localScale = Vector3.one * (inside ? 1.25f : 1f);
            fuse.rectTransform.sizeDelta = new Vector2(Track * Mathf.Clamp01(1f - (pass + t) * 0.5f), 4f);
            note.text = "Press F when the square is on the mark";

            var kb = Keyboard.current;
            bool press = Auto < 0 ? kb != null && t + pass > 0.12f && kb.fKey.wasPressedThisFrame : Auto == 1 ? off < 14f : t > 0.2f;
            if (press) { Finish(inside); return; }
            if (t < 1f) return;
            t = 0f;
            if (++pass > 1) Finish(false);
        }

        void Finish(bool good)
        {
            State = good ? Result.Won : Result.Lost;
            flash = 0.55f;
            note.text = good ? "" : "MISSED";
            runnerFill.color = good ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.28f, 0.2f);
            Sfx.Play2D(good ? "Confirm" : "Wrong", 0.6f, 0f);
        }
    }
}
