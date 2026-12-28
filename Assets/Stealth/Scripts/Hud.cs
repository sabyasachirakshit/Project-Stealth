#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectStealth
{
    /// Builds and updates the whole on-screen interface from code: radar, map, scope, binoculars, menus.
    [DefaultExecutionOrder(100)]
    public class Hud : MonoBehaviour
    {
        [System.Serializable]
        public class MapPlace { public string name; public Vector3 position; [Tooltip("Number of its symbol in the legend.")] public int kind; }
        [System.Serializable]
        public class MapKind { public string label; public Sprite icon; }

        [Header("Artwork")]
        public Texture2D mapPicture;
        [Tooltip("World area shown by the map picture: centre x, centre z, width in metres.")]
        public Vector3 mapArea = new Vector3(0f, 0f, 320f);
        public Sprite circle, ring, playerIcon, guardIcon, objectiveIcon;
        public Sprite binocularMask, scopeMask, goggleMask, binocularReticle, scopeReticle, screenBlood, detectArc, detectTip;
        [Tooltip("One symbol for every kind of guard, in the order of GuardType. Then: runner, knife.")]
        public Sprite[] typeIcons;
        public Sprite bellIcon, knifeIcon;
        [Tooltip("Side views of the guns, in the order of the player's weapons.")]
        public Sprite[] gunIcons;
        public Sprite grenadeIcon, rockIcon, syringeIcon, magazineIcon, bulletIcon;
        public MapPlace[] places;
        [Tooltip("The legend of the map.")]
        public MapKind[] legend;
        [Tooltip("1 to 9 in a circle.")]
        public Sprite[] numbers;
        public Sprite heartIcon, eyeIcon, focusIcon, markerIcon;
        [Tooltip("Standing, crouched, running, sliding.")]
        public Sprite[] stances;

        static Hud instance;

        static readonly Color Ink = new Color(0.87f, 0.93f, 0.89f);
        static readonly Color Dim = new Color(0.87f, 0.93f, 0.89f, 0.55f);
        static readonly Color Amber = new Color(1f, 0.76f, 0.28f);
        static readonly Color Red = new Color(1f, 0.27f, 0.2f);
        static readonly Color Panel = new Color(0.03f, 0.05f, 0.05f, 0.68f);
        static readonly Color Lens = new Color(0.45f, 1f, 0.55f, 0.85f);

        PlayerController player;
        PlayerWeapons guns;
        PlayerInteractor hands;
        PlayerTakedown takedown;
        RectTransform root, play, world, cross;
        Font font;

        Text ammo, weapon, prompt, feed, alarm, title, bodyText, footer, throwables, lensData, mapHelp, goggleText, injections;
        Image healthFill, lightFill, holdBack, holdFill, damage, blood, fade, hitDirection, scopeImage, scopeCross, binoImage, binoCross, goggleImage;
        readonly Image[] crossLines = new Image[4];
        readonly Image[] pips = new Image[PlayerWeapons.Ticks];
        readonly Image[] hit = new Image[4];
        GameObject panel;
        Image panelBack;

        // radar and map
        class Chart
        {
            public GameObject holder;
            public RectTransform frame, picture, icons;
            public float metresAcross = 90f, rotation;
            public Vector2 centre;
            public readonly List<Image> marks = new List<Image>();
            public readonly List<Text> names = new List<Text>();
            public int marksUsed, namesUsed;
        }
        Chart radar, map;
        Text radarNorth;

        class Detector { public RectTransform root; public Image[] back = new Image[2], fill = new Image[2]; public Image tip; public float shown; }
        readonly List<Detector> arrows = new List<Detector>();
        readonly List<Image> dots = new List<Image>();
        readonly List<Text> labels = new List<Text>();
        readonly StringBuilder sb = new StringBuilder();
        int dotCount, labelCount;
        readonly List<string> messages = new List<string>();
        readonly List<float> messageTimes = new List<float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { instance = null; }

        float bloodNow, damageNow, fireNow;
        Text clock, clockPhase;
        Image focusFill, focusTint;

        /// Where you clicked on the map.
        public static Vector3? Marker { get; private set; }
        static readonly Color MarkerColour = new Color(0.35f, 0.95f, 1f);

        public static void SetMarker(Vector3? at) { Marker = at; }

        void PlaceMarker()
        {
            Vector2 c = map.centre;
            if (Marker.HasValue && (Flat(Marker.Value) - c).magnitude < map.metresAcross * 0.018f) { Marker = null; Sfx.Play2D("Switch", 0.4f); return; }
            float y = Physics.Raycast(new Vector3(c.x, 60f, c.y), Vector3.down, out RaycastHit hit, 120f, Layers.World, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
            if (y > 2f && Physics.Raycast(new Vector3(c.x, 1.6f, c.y), Vector3.down, out hit, 4f, Layers.World, QueryTriggerInteraction.Ignore)) y = hit.point.y; // indoors: the floor, not the roof
            Marker = new Vector3(c.x, y, c.y);
            Sfx.Play2D("Tag", 0.5f);
        }

        /// The marker in the world. At the edge of the screen it still shows which way to turn.
        void DrawMarker(Camera cam)
        {
            if (!Marker.HasValue) return;
            Vector3 p = Marker.Value + Vector3.up * 1.2f, me = player.transform.position;
            float away = Vector2.Distance(Flat(Marker.Value), Flat(me));
            if (away < 1.2f && Mathf.Abs(Marker.Value.y - me.y) < 3.5f) { Marker = null; Sfx.Play2D("Confirm", 0.35f); return; }
            Vector3 s = cam.WorldToViewportPoint(p);
            Vector2 at = new Vector2(s.x - 0.5f, s.y - 0.5f);
            if (s.z < 0f) { at = -at; at.y = -0.5f; }
            Vector2 size = root.rect.size, lim = new Vector2(0.44f, 0.36f);
            float over = Mathf.Max(Mathf.Abs(at.x) / lim.x, Mathf.Abs(at.y) / lim.y);
            bool off = s.z < 0f || over > 1f;
            if (off) at /= Mathf.Max(0.001f, over);
            at = Vector2.Scale(at, size);
            Symbol(at + new Vector2(0f, 14f), markerIcon, MarkerColour, off ? 30f : 34f);
            Label(at + new Vector2(0f, 42f), Mathf.RoundToInt(away) + " m", MarkerColour);
        }

        /// The name on the map closest to a point.
        public static string PlaceNear(Vector3 at)
        {
            string best = "Perimeter";
            float d = 46f;
            if (instance) foreach (var q in instance.places)
            {
                if (q.name == "Climb" || q.name == "Hole" || q.name == "Manhole" || q.name == "Guard tower" || q.name == "Toilets") continue;
                float k = Vector2.Distance(new Vector2(at.x, at.z), new Vector2(q.position.x, q.position.z));
                if (k < d) { d = k; best = q.name; }
            }
            return best;
        }

        public static void Message(string text)
        {
            if (!instance) return;
            int same = instance.messages.IndexOf(text); // never the same line twice
            if (same >= 0) { instance.messages.RemoveAt(same); instance.messageTimes.RemoveAt(same); }
            instance.messages.Add(text);
            instance.messageTimes.Add(Time.unscaledTime);
            if (instance.messages.Count > 4) { instance.messages.RemoveAt(0); instance.messageTimes.RemoveAt(0); }
        }

        void Awake()
        {
            instance = this;
            Marker = null;
            messages.Clear(); messageTimes.Clear(); arrows.Clear(); notices.Clear(); dots.Clear(); labels.Clear(); symbols.Clear();
            bloodNow = damageNow = fireNow = 0f;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void Start()
        {
            player = PlayerController.Instance;
            if (!player) return;
            guns = player.GetComponent<PlayerWeapons>();
            hands = player.GetComponent<PlayerInteractor>();
            takedown = player.GetComponent<PlayerTakedown>();
            map.centre = Flat(player.transform.position);
        }

        // ---------------------------------------------------------------- construction

        void Build()
        {
            var go = new GameObject("HUD Canvas");
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root = (RectTransform)go.transform;

            Vector2 mid = new Vector2(0.5f, 0.5f), bl = Vector2.zero, br = new Vector2(1f, 0f), tl = new Vector2(0f, 1f);
            Vector2 top = new Vector2(0.5f, 1f), bottom = new Vector2(0.5f, 0f);

            focusTint = Full("Slow motion", null, Color.clear);
            goggleImage = Full("Goggles", goggleMask, Color.white);
            goggleImage.rectTransform.localScale = new Vector3(1.42f, 1.55f, 1f); // green to the edges, only the corners are dark
            goggleText = Txt("Goggle text", goggleImage.transform, mid, new Vector2(0f, -404f / 1.55f), new Vector2(500f, 34f), 22, TextAnchor.MiddleCenter, new Color(0.7f, 1f, 0.75f, 0.7f));
            goggleText.rectTransform.localScale = new Vector3(1f / 1.42f, 1f / 1.55f, 1f);
            scopeImage = Full("Scope", scopeMask, Color.white);
            scopeCross = Img("Reticle", scopeImage.transform, mid, Vector2.zero, new Vector2(1000f, 1000f), new Color(0f, 0f, 0f, 0.92f), scopeReticle);
            Img("Red dot glow", scopeImage.transform, mid, Vector2.zero, new Vector2(6.5f, 6.5f), new Color(1f, 0.08f, 0.04f, 0.22f), circle);
            Img("Red dot", scopeImage.transform, mid, Vector2.zero, new Vector2(2.4f, 2.4f), new Color(1f, 0.12f, 0.06f, 1f), circle);
            binoImage = Full("Binoculars", binocularMask, Color.white);
            binoCross = Img("Reticle", binoImage.transform, mid, Vector2.zero, new Vector2(1000f, 1000f), Lens, binocularReticle);
            lensData = Txt("Lens data", root, mid, new Vector2(470f, 215f), new Vector2(360f, 110f), 26, TextAnchor.UpperLeft, Lens);

            damage = Full("Damage", null, new Color(0.7f, 0f, 0f, 0f));
            blood = Full("Blood", screenBlood, new Color(1f, 1f, 1f, 0f));
            world = Group("World markers", root);
            play = Group("Play", root);

            // Crosshair
            cross = Group("Crosshair", play);
            cross.anchorMin = cross.anchorMax = mid;
            cross.sizeDelta = Vector2.zero;
            for (int i = 0; i < 4; i++) crossLines[i] = Img("Line", cross, mid, Vector2.zero, i < 2 ? new Vector2(9f, 2f) : new Vector2(2f, 9f), Ink);
            for (int i = 0; i < 4; i++)
            {
                float a = 45f + i * 90f;
                hit[i] = Img("Hit", cross, mid, new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 17f, new Vector2(12f, 2.5f), Ink);
                hit[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, a);
            }
            hitDirection = Img("Hit from", play, mid, Vector2.zero, new Vector2(170f, 12f), Red);

            // Objectives, top left
            goals = Group("Objectives", play);
            goalsBack = Img("Objectives back", goals, tl, new Vector2(30f, -30f), new Vector2(520f, GoalsHigh), Panel);
            var head = Txt("Objectives", goals, tl, new Vector2(48f, -38f), new Vector2(460f, 32f), 20, TextAnchor.MiddleLeft, Ink); head.text = "<b>OBJECTIVES</b>";
            goalsKey = Txt("Tab", goals, tl, new Vector2(48f, -38f), new Vector2(484f, 32f), 17, TextAnchor.MiddleRight, Dim); goalsKey.text = "TAB  hide";
            listTop = MakeList(goals, tl, new Vector2(46f, -76f), 456f, 19);
            goalsShort = Group("Objectives short", play);
            Img("Back", goalsShort, tl, new Vector2(30f, -30f), new Vector2(250f, 44f), Panel);
            goalsCount = Txt("Count", goalsShort, tl, new Vector2(46f, -36f), new Vector2(220f, 32f), 20, TextAnchor.MiddleLeft, Ink);

            // Radar, bottom left, with health and visibility beside it
            radar = MakeChart("Radar", play, bl, new Vector2(30f, 30f), new Vector2(270f, 270f), true);
            radar.metresAcross = 85f;
            var rim = Img("Rim", radar.holder.transform, mid, Vector2.zero, new Vector2(278f, 278f), new Color(0.75f, 0.85f, 0.78f, 0.75f), ring);
            radarNorth = Txt("N", radar.holder.transform, mid, Vector2.zero, new Vector2(40f, 30f), 22, TextAnchor.MiddleCenter, Amber);
            radarNorth.text = "<b>N</b>";
            rim.transform.SetAsLastSibling();
            radarNorth.transform.SetAsLastSibling();
            Img("Clock back", play, bl, new Vector2(30f, 316f), new Vector2(270f, 46f), Panel);
            clock = Txt("Clock", play, bl, new Vector2(46f, 320f), new Vector2(110f, 38f), 30, TextAnchor.MiddleLeft, Ink);
            clockPhase = Txt("Phase", play, bl, new Vector2(150f, 320f), new Vector2(136f, 38f), 19, TextAnchor.MiddleRight, Amber);

            Img("Status back", play, bl, new Vector2(316f, 62f), new Vector2(330f, 118f), Panel);
            Img("HP", play, bl, new Vector2(384f, 139f), new Vector2(28f, 28f), Ink, heartIcon);
            Img("LT", play, bl, new Vector2(384f, 107f), new Vector2(28f, 28f), Amber, eyeIcon);
            Img("HP back", play, bl, new Vector2(434f, 147f), new Vector2(194f, 12f), new Color(1f, 1f, 1f, 0.13f));
            Img("LT back", play, bl, new Vector2(434f, 115f), new Vector2(194f, 12f), new Color(1f, 1f, 1f, 0.13f));
            healthFill = Img("HP fill", play, bl, new Vector2(434f, 147f), new Vector2(194f, 12f), Ink);
            lightFill = Img("LT fill", play, bl, new Vector2(434f, 115f), new Vector2(194f, 12f), Amber);
            Img("FC", play, bl, new Vector2(384f, 75f), new Vector2(28f, 28f), new Color(0.45f, 0.80f, 1f), focusIcon);
            Img("FC back", play, bl, new Vector2(434f, 83f), new Vector2(194f, 12f), new Color(1f, 1f, 1f, 0.13f));
            focusFill = Img("FC fill", play, bl, new Vector2(434f, 83f), new Vector2(194f, 12f), new Color(0.45f, 0.80f, 1f));
            stance = Img("Stance", play, bl, new Vector2(328f, 66f), new Vector2(50f, 78f), Ink, stances != null && stances.Length > 0 ? stances[0] : null);
            stance.preserveAspect = true;

            // Weapon, bottom right
            Img("Ammo back", play, br, new Vector2(-30f, 30f), new Vector2(404f, 212f), Panel);
            gunPicture = Img("Gun", play, br, new Vector2(-226f, 152f), new Vector2(196f, 73.5f), Ink);
            weapon = Txt("Weapon", play, br, new Vector2(-218f, 116f), new Vector2(214f, 30f), 17, TextAnchor.MiddleCenter, Dim);
            Img("Magazine", play, br, new Vector2(-46f, 112f), new Vector2(54f, 118f), Ink, magazineIcon);
            for (int i = 0; i < Rounds; i++) rounds[i] = Img("Round", play, br, new Vector2(-54f, 122f + i * 9.4f), new Vector2(38f, 9f), Amber, bulletIcon);
            ammo = Txt("Ammo", play, br, new Vector2(-108f, 160f), new Vector2(112f, 60f), 50, TextAnchor.MiddleRight, Ink);
            spare = Txt("Spare", play, br, new Vector2(-108f, 122f), new Vector2(112f, 34f), 25, TextAnchor.MiddleRight, Dim);
            Img("Line", play, br, new Vector2(-46f, 102f), new Vector2(372f, 1.5f), new Color(1f, 1f, 1f, 0.16f));
            Text Small(Sprite s, float x, float size, Color c) { smallPictures.Add(Img("Symbol", play, br, new Vector2(x, 62f - size * 0.5f + 3f), new Vector2(size, size), c, s)); return Txt("Count", play, br, new Vector2(x + 62f, 40f), new Vector2(60f, 50f), 30, TextAnchor.MiddleLeft, c); }
            throwables = Small(grenadeIcon, -372f, 52f, Ink);
            stones = Small(rockIcon, -250f, 48f, Ink);
            injections = Small(syringeIcon, -124f, 56f, new Color(0.62f, 1f, 0.68f));

            healBack = Img("Heal back", play, mid, new Vector2(0f, -262f), new Vector2(380f, 58f), new Color(0.02f, 0.03f, 0.03f, 0.72f));
            healPicture = Img("Heal picture", healBack.transform, mid, new Vector2(-150f, 0f), new Vector2(58f, 58f), new Color(0.62f, 1f, 0.68f), syringeIcon);
            heal = Txt("Heal", healBack.transform, mid, new Vector2(32f, 0f), new Vector2(300f, 50f), 27, TextAnchor.MiddleLeft, new Color(0.80f, 1f, 0.84f));

            promptBack = Img("Prompt back", play, mid, new Vector2(0f, -170f), new Vector2(100f, 46f), Dark);
            feedBack = Img("Feed back", play, bottom, new Vector2(0f, 194f), new Vector2(100f, 40f), Dark);
            cctvBack = Img("CCTV back", play, top, new Vector2(0f, -206f), new Vector2(430f, 88f), new Color(0.02f, 0.03f, 0.03f, 0.74f));
            cctv = Txt("CCTV", cctvBack.transform, mid, new Vector2(0f, 14f), new Vector2(420f, 50f), 30, TextAnchor.MiddleCenter, Red);
            cctvFill = Img("CCTV bar", cctvBack.transform, mid, new Vector2(-190f, -26f), new Vector2(380f, 10f), Red);
            cctvFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            prompt = Txt("Prompt", play, mid, new Vector2(0f, -170f), new Vector2(1000f, 44f), 28, TextAnchor.MiddleCenter, Ink);
            holdBack = Img("Hold back", play, mid, new Vector2(0f, -204f), new Vector2(260f, 8f), new Color(1f, 1f, 1f, 0.2f));
            holdFill = Img("Hold fill", play, mid, new Vector2(-130f, -204f), new Vector2(260f, 8f), Amber);
            holdFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            for (int i = 0; i < pips.Length; i++) pips[i] = Img("Tick", play, mid, new Vector2((i - 3) * 26f, -84f), new Vector2(20f, 9f), Ink);
            feed = Txt("Feed", play, bottom, new Vector2(0f, 202f), new Vector2(1060f, 150f), 25, TextAnchor.LowerCenter, Ink);
            alarm = Txt("Alarm", play, top, new Vector2(0f, -40f), new Vector2(700f, 60f), 42, TextAnchor.MiddleCenter, Red);
            foreach (var t in new[] { prompt, feed, alarm }) Edge(t);

            // Full map
            map = MakeChart("Map", root, mid, new Vector2(-225f, 10f), new Vector2(1410f, 900f), false);
            map.metresAcross = 235f;
            MakeLegend(map.holder.transform);
            mapHelp = Txt("Map help", map.holder.transform, bottom, new Vector2(0f, -42f), new Vector2(1400f, 36f), 23, TextAnchor.MiddleCenter, Ink);
            ((UiText)mapHelp).grow = 1.04f; mapHelp.horizontalOverflow = HorizontalWrapMode.Overflow;
            mapHelp.text = "Mouse or WASD  move     Left click  set or remove a marker in the ring     Scroll  zoom     Q / E  rotate     Space  centre on you     M  close";

            fade = Full("Fade", null, new Color(0f, 0f, 0f, 0f));
            deadBack = Img("Dead back", root, bottom, new Vector2(0f, 96f), new Vector2(720f, 74f), new Color(0.02f, 0.02f, 0.02f, 0.72f));
            deadTitle = Txt("Dead title", root, mid, new Vector2(0f, 60f), new Vector2(1300f, 100f), 72, TextAnchor.MiddleCenter, Red);
            deadTitle.text = "MISSION FAILED";
            deadText = Txt("Dead text", root, bottom, new Vector2(0f, 96f), new Vector2(1300f, 74f), 32, TextAnchor.MiddleCenter, Ink);
            deadText.text = "Press SPACE to restart the mission";

            // Briefing, pause and result screen
            panel = Group("Panel", root).gameObject;
            panelBack = Img("Back", panel.transform, bl, Vector2.zero, Vector2.zero, new Color(0.02f, 0.035f, 0.035f, 0.88f));
            Stretch(panelBack.rectTransform);
            title = Txt("Title", panel.transform, mid, new Vector2(0f, 390f), new Vector2(1300f, 90f), 62, TextAnchor.MiddleCenter, Ink);
            bodyText = Txt("Body", panel.transform, mid, new Vector2(0f, -10f), new Vector2(1300f, 680f), 26, TextAnchor.MiddleCenter, Ink);
            footer = Txt("Footer", panel.transform, mid, new Vector2(0f, -430f), new Vector2(1300f, 50f), 30, TextAnchor.MiddleCenter, Amber);
        }

        // ---------------------------------------------------------------- numbered objectives and the legend

        class Goal { public Image icon; public Text text; public int state = -1; }
        RectTransform goals, goalsShort;
        Image goalsBack;
        Text goalsKey, goalsCount;
        /// Tab folds the list away and brings it back. It stays that way in the next attempt, too.
        public static bool GoalsHidden;
        Language laidOut = (Language)(-1);

        void Goals(MissionManager m)
        {
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame && !CctvComputer.Current) { GoalsHidden = !GoalsHidden; Sfx.Play2D("Switch", 0.35f); }
            if (goals.gameObject.activeSelf == GoalsHidden || goalsShort.gameObject.activeSelf != GoalsHidden) { goals.gameObject.SetActive(!GoalsHidden); goalsShort.gameObject.SetActive(GoalsHidden); }
            if (GoalsHidden)
            {
                int done = 0; foreach (var o in m.objectives) if (o.done) done++;
                goalsCount.text = "<color=#9fb0a6>TAB</color>   " + done + " / " + m.objectives.Length;
                return;
            }
            if (laidOut != Loc.Current)
            {
                // the plate is as wide as the longest line of this language
                laidOut = Loc.Current;
                float wide = 0f; foreach (var g in listTop) { g.text.horizontalOverflow = HorizontalWrapMode.Overflow; wide = Mathf.Max(wide, g.text.preferredWidth); }
                wide = Mathf.Clamp(wide + 74f, 440f, 760f);
                goalsBack.rectTransform.sizeDelta = new Vector2(wide, GoalsHigh);
                goalsKey.rectTransform.sizeDelta = new Vector2(wide - 36f, 32f);
            }
            ShowList(listTop, m);
        }
        Goal[] listTop, listMap;
        float GoalsHigh => 83f + 31f * (FindAnyObjectByType<MissionManager>() is MissionManager m ? m.objectives.Length : 7);
        Image stance;

        Goal[] MakeList(Transform parent, Vector2 anchor, Vector2 at, float wide, int size)
        {
            var m = FindAnyObjectByType<MissionManager>();
            var all = new Goal[m ? m.objectives.Length : 0];
            bool extra = false;
            for (int i = 0; i < all.Length; i++)
            {
                if (m.objectives[i].optional && !extra)
                {
                    extra = true;
                    Txt("Optional", parent, anchor, at + new Vector2(2f, -i * 31f), new Vector2(wide, 22f), 16, TextAnchor.MiddleLeft, new Color(0.56f, 0.72f, 0.85f)).text = "OPTIONAL";
                    at.y -= 24f;
                }
                all[i] = new Goal { icon = Img("Number", parent, anchor, at + new Vector2(0f, -i * 31f), new Vector2(27f, 27f), Amber, NumberOf(i)), text = Txt("Goal", parent, anchor, at + new Vector2(38f, -i * 31f), new Vector2(wide - 38f, 27f), size, TextAnchor.MiddleLeft, Ink) };
                if (size < 19) { ((UiText)all[i].text).grow = 1.08f; all[i].text.horizontalOverflow = HorizontalWrapMode.Overflow; }
                all[i].text.text = m.objectives[i].text;
            }
            return all;
        }

        Sprite NumberOf(int i) => numbers != null && i < numbers.Length ? numbers[i] : circle;

        static readonly Color Lost = new Color(0.86f, 0.36f, 0.30f), Done = new Color(0.44f, 0.80f, 0.52f), Locked = new Color(0.54f, 0.58f, 0.56f);

        /// 0 = to do, 1 = done, 2 = not yet possible, 3 = failed.
        static int StateOf(Objective o, MissionManager m) => o.failed ? 3 : o.done ? 1 : o.id == ObjectiveId.Extract && !m.ReadyToExtract ? 2 : 0;

        void ShowList(Goal[] list, MissionManager m)
        {
            if (list == null) return;
            for (int i = 0; i < list.Length; i++)
            {
                int s = StateOf(m.objectives[i], m);
                if (s == list[i].state) continue;
                list[i].state = s;
                Color c = s == 1 ? Done : s == 2 ? Locked : s == 3 ? Lost : m.objectives[i].optional ? new Color(0.62f, 0.80f, 0.95f) : Amber;
                list[i].icon.color = c;
                list[i].text.color = s == 0 ? Ink : c;
                if (s == 3) list[i].text.text = "<b>FAILED</b>  <color=#b58a84>" + m.objectives[i].text + "</color>";
            }
        }

        void MakeLegend(Transform parent)
        {
            Vector2 tl = new Vector2(0f, 1f);
            var box = Img("Legend", parent, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(438f, 900f), new Color(0.03f, 0.05f, 0.05f, 0.93f));
            box.rectTransform.pivot = new Vector2(0f, 0.5f);
            box.rectTransform.anchoredPosition = new Vector2(12f, 0f);
            Transform t = box.transform;
            Txt("Head", t, tl, new Vector2(20f, -14f), new Vector2(400f, 30f), 21, TextAnchor.MiddleLeft, Ink).text = "<b>OBJECTIVES</b>";
            listMap = MakeList(t, tl, new Vector2(18f, -50f), 404f, 18);
            float y = -50f - listMap.Length * 31f - 24f - 14f;
            Img("Line", t, tl, new Vector2(18f, y), new Vector2(402f, 1.5f), new Color(1f, 1f, 1f, 0.2f));
            Txt("Head", t, tl, new Vector2(20f, y - 8f), new Vector2(400f, 30f), 21, TextAnchor.MiddleLeft, Ink).text = "<b>WHAT THE SYMBOLS MEAN</b>";
            y -= 46f;
            var all = new List<(Sprite s, Color c, string label)> { (playerIcon, new Color(0.45f, 0.85f, 1f), "You"), (guardIcon, new Color(1f, 0.45f, 0.38f), "Guard"), (markerIcon, MarkerColour, "Your marker") };
            if (legend != null) foreach (var k in legend) all.Add((k.icon, KindColour(k.label), k.label));
            int half = (all.Count + 1) / 2;
            float step = Mathf.Min(33f, (900f + y - 14f) / half);
            for (int i = 0; i < all.Count; i++)
            {
                Vector2 at = new Vector2(18f + (i / half) * 206f, y - (i % half) * step);
                Img("Symbol", t, tl, at, new Vector2(26f, 26f), all[i].c, all[i].s).preserveAspect = true;
                var word = (UiText)Txt("Meaning", t, tl, at + new Vector2(36f, 1f), new Vector2(168f, 26f), 17, TextAnchor.MiddleLeft, Ink);
                word.grow = 1.2f; word.horizontalOverflow = HorizontalWrapMode.Overflow; word.text = all[i].label;
            }
        }

        /// Ways in and out are green, danger is red, everything else is white.
        static Color KindColour(string label) => label == "Manhole" || label == "Climb here" || label == "Hole in the fence" ? new Color(0.50f, 1f, 0.62f) : label == "Alarm tower" || label == "Guard tower" || label == "Fire control" ? new Color(1f, 0.56f, 0.48f) : new Color(0.93f, 0.96f, 0.94f);

        Chart MakeChart(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, bool round)
        {
            var c = new Chart();
            var holder = Group(name, parent);
            Place(holder, anchor, pos, size);
            c.holder = holder.gameObject;
            var frame = Img("Frame", holder, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.06f, 1f), round ? circle : null);
            Stretch(frame.rectTransform);
            c.frame = frame.rectTransform;
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var pic = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
            pic.transform.SetParent(frame.transform, false);
            pic.texture = mapPicture;
            pic.color = round ? new Color(1f, 1f, 1f, 0.85f) : Color.white;
            pic.raycastTarget = false;
            c.picture = pic.rectTransform;
            c.icons = Group("Icons", frame.transform);
            return c;
        }

        Image Full(string name, Sprite sprite, Color c)
        {
            var i = Img(name, root, Vector2.zero, Vector2.zero, Vector2.zero, c, sprite);
            Stretch(i.rectTransform);
            i.rectTransform.pivot = new Vector2(0.5f, 0.5f); // grow from the middle, so a scope cross stays on the bullet line
            if (sprite) i.rectTransform.localScale = new Vector3(1.02f, 1.02f, 1f);
            return i;
        }

        RectTransform Group(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt);
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image Img(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Sprite sprite = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var i = go.AddComponent<Image>();
            i.color = c;
            i.sprite = sprite;
            i.raycastTarget = false;
            Place(i.rectTransform, anchor, pos, size);
            return i;
        }

        Text Txt(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<UiText>();
            t.fontSize = fontSize;
            t.alignment = align;
            t.color = c;
            t.raycastTarget = false;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Place(t.rectTransform, anchor, pos, size);
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        // ---------------------------------------------------------------- symbols and plates

        const int Rounds = 10;
        static readonly Color Dark = new Color(0.02f, 0.03f, 0.03f, 0.60f);
        Image gunPicture, promptBack, feedBack, healBack, healPicture, cctvBack, cctvFill, deadBack;
        readonly Image[] rounds = new Image[Rounds];
        readonly List<Image> smallPictures = new List<Image>();
        Text spare, stones, heal, cctv, deadTitle, deadText;

        /// A dark rim, so white words stay readable in front of a bright sky.
        static void Edge(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.85f);
            o.effectDistance = new Vector2(1.4f, -1.4f);
        }

        /// A dark plate exactly as wide as the words on it.
        static void Plate(Image plate, Text t, float side, float upDown)
        {
            bool on = !string.IsNullOrEmpty(t.text);
            plate.enabled = on;
            if (on) plate.rectTransform.sizeDelta = new Vector2(Mathf.Min(t.preferredWidth, t.rectTransform.rect.width) + side, t.preferredHeight + upDown);
        }

        void ShowGun()
        {
            Weapon w = guns.Current;
            var picture = gunIcons != null && guns.Index < gunIcons.Length ? gunIcons[guns.Index] : null;
            gunPicture.enabled = picture;
            gunPicture.sprite = picture;
            weapon.text = w.name;
            // up to ten rounds are drawn one by one; a bigger magazine shows how full it is
            int full = Mathf.Min(Rounds, w.magazineSize), left = w.magazine <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt((float)w.magazine / w.magazineSize * full));
            float step = 98f / full;
            bool low = w.magazine <= w.magazineSize * 0.25f;
            for (int i = 0; i < Rounds; i++)
            {
                rounds[i].enabled = i < full;
                if (i >= full) continue;
                rounds[i].rectTransform.anchoredPosition = new Vector2(-54f, 121f + i * step + (step - 9f) * 0.5f);
                rounds[i].color = guns.Reloading ? new Color(1f, 1f, 1f, 0.12f + 0.25f * Mathf.PingPong(Time.time * 2f + i * 0.1f, 1f)) : i < left ? (low ? Red : Amber) : new Color(1f, 1f, 1f, 0.10f);
            }
            ammo.text = w.magazine.ToString();
            ammo.color = low ? Red : Ink;
            spare.text = "/ " + w.reserve;
            throwables.text = hands.Grenades.ToString();
            stones.text = hands.Rocks.ToString();
            injections.text = hands.Injections.ToString();
            void Fade(int i, int n) { var c = smallPictures[i].color; c.a = n > 0 ? 1f : 0.3f; smallPictures[i].color = c; }
            Fade(0, hands.Grenades); Fade(1, hands.Rocks); Fade(2, hands.Injections);

            bool hurt = player.Health < player.maxHealth * 0.45f && !guns.Injecting && !takedown.Active && !PlayerBurn.Burning;
            healBack.gameObject.SetActive(hurt);
            if (hurt)
            {
                heal.text = hands.Injections > 0 ? "Press Left Ctrl to heal" : "Left Ctrl  cut the bullet out";
                float beat = 0.72f + 0.28f * Mathf.Sin(Time.time * 5f);
                healPicture.color = new Color(0.62f, 1f, 0.68f, beat);
                healBack.rectTransform.sizeDelta = new Vector2(Mathf.Max(300f, heal.preferredWidth + 110f), 58f);
                healPicture.rectTransform.anchoredPosition = new Vector2(-healBack.rectTransform.sizeDelta.x * 0.5f + 42f, 0f);
                heal.rectTransform.anchoredPosition = new Vector2(-healBack.rectTransform.sizeDelta.x * 0.5f + 82f + 150f, 0f);
            }

            float worst = 99f;
            foreach (var c in SecurityCamera.All) if (c.Countdown >= 0f && c.Countdown < worst) worst = c.Countdown;
            cctvBack.gameObject.SetActive(worst < 90f);
            if (worst < 90f)
            {
                cctv.text = "<b>CCTV SEES YOU</b>   " + worst.ToString("0.0");
                cctvFill.rectTransform.sizeDelta = new Vector2(380f * worst / SecurityCamera.Patience, 10f);
            }
        }

        /// What you see when it is over for you.
        void ShowDeath(MissionManager m, bool dying)
        {
            deadTitle.enabled = dying && m.Black;
            deadText.enabled = deadBack.enabled = dying && m.DeathPrompt;
            if (deadBack.enabled) deadBack.rectTransform.sizeDelta = new Vector2(deadText.preferredWidth + 70f, 66f);
            deadBack.enabled &= !m.Black;
        }

        /// How much a sentry gun can still take.
        void Bar(Vector2 at, float share, Color c)
        {
            if (barCount + 1 >= bars.Count) { bars.Add(Img("Bar", world, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one, c)); bars.Add(Img("Bar", world, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one, c)); }
            Image b = bars[barCount++], f = bars[barCount++];
            b.enabled = f.enabled = true;
            b.color = new Color(0f, 0f, 0f, 0.65f); b.rectTransform.anchoredPosition = at; b.rectTransform.sizeDelta = new Vector2(96f, 12f);
            f.color = c; f.rectTransform.sizeDelta = new Vector2(92f * share, 8f); f.rectTransform.anchoredPosition = at - new Vector2(46f * (1f - share), 0f);
        }
        readonly List<Image> bars = new List<Image>();
        int barCount;

        void SentryMarks(Camera cam)
        {
            barCount = 0;
            foreach (var s in SentryGun.All)
            {
                bool hurt = Time.time - s.HitAt < 5f;
                if (s.Broken || !s.Tagged && !hurt) continue;
                if (!ToCanvas(cam, s.tilt.position + Vector3.up * 0.75f, out Vector2 at)) continue;
                Color c = SentryGun.Yours ? new Color(0.45f, 1f, 0.6f) : Red;
                float far = Vector3.Distance(s.transform.position, player.transform.position);
                Label(at + new Vector2(0f, 22f), SentryGun.Yours ? SentryGun.Automatic ? "AUTOMATIC" : "MANUAL" : "SENTRY  " + Mathf.RoundToInt(far) + " m", c);
                if (hurt || far < 45f) Bar(at, s.Health, s.Health > 0.5f ? c : s.Health > 0.25f ? Amber : Red);
            }
            for (int i = barCount; i < bars.Count; i++) bars[i].enabled = false;
        }

        // ---------------------------------------------------------------- updates

        void LateUpdate()
        {
            var m = MissionManager.Instance;
            if (!m || !player) return;

            bool playing = m.State == MissionState.Playing, dying = m.State == MissionState.Dying;
            bool mapOpen = playing && hands.MapOpen, bino = playing && hands.Binoculars, scoped = playing && guns.Scoped;
            if (mapOpen && !map.holder.activeSelf) { map.centre = Flat(player.transform.position); map.rotation = 0f; }
            bool goggles = playing && !mapOpen && (hands.vision.Shown == Vision.Night || hands.vision.Shown == Vision.Thermal);

            bool busy = mapOpen || CctvComputer.Current || BombScreen.Open || BulletCam.On;
            play.gameObject.SetActive(playing && !busy);
            world.gameObject.SetActive(playing && !busy);
            map.holder.SetActive(mapOpen);
            panel.SetActive(!playing && !dying && m.State != MissionState.Cutscene && m.State != MissionState.Menu);
            ShowDeath(m, dying);
            binoImage.gameObject.SetActive(bino);
            scopeImage.gameObject.SetActive(scoped);
            goggleImage.gameObject.SetActive(goggles && !bino && !scoped);
            lensData.gameObject.SetActive(bino || scoped);

            float hurt = player.DamageFlash;
            float weak = playing ? Mathf.Clamp01(1f - player.Health / 45f) : 0f;
            // Blood on your face comes quickly and dries slowly, without jumps.
            float ease = Time.unscaledDeltaTime;
            float wantBlood = dying ? 0.12f : playing ? Mathf.Clamp01(Mathf.Max(hurt * 0.9f, weak * (0.80f + 0.05f * Mathf.Sin(Time.time * 2.4f)))) : 0f;
            bloodNow = Mathf.Lerp(bloodNow, wantBlood, 1f - Mathf.Exp(-(wantBlood > bloodNow ? 11f : 2.2f) * ease));
            damageNow = Mathf.Lerp(damageNow, dying ? 0.05f : playing ? hurt * 0.28f : 0f, 1f - Mathf.Exp(-9f * ease));
            float fire = playing ? PlayerBurn.Flames : 0f;
            fireNow = Mathf.Lerp(fireNow, fire, 1f - Mathf.Exp(-6f * ease));
            damage.color = Color.Lerp(new Color(0.55f, 0f, 0f, damageNow), new Color(1f, 0.32f, 0.04f, 0.015f + 0.025f * fireNow + 0.02f * Mathf.PerlinNoise(Time.time * 7f, 0f)), Mathf.Clamp01(fireNow * 2f));
            blood.color = new Color(1f, 1f, 1f, bloodNow);
            fade.color = new Color(0f, 0f, 0f, dying ? (m.Black ? 1f : player.DeathFade) : m.State == MissionState.Failed ? 1f : 0f);

            if (mapOpen) { ShowList(listMap, m); UpdateMap(m); }
            else if (playing) UpdatePlay(m, bino, scoped);
            else if (!dying) UpdatePanel(m);
        }

        void UpdatePlay(MissionManager m, bool bino, bool scoped)
        {
            Goals(m);

            float hp = player.Health / player.maxHealth;
            healthFill.rectTransform.sizeDelta = new Vector2(194f * hp, 12f);
            healthFill.color = hp < 0.35f ? Red : Ink;
            focusFill.rectTransform.sizeDelta = new Vector2(194f * PlayerFocus.Charge, 12f);
            focusTint.color = new Color(0.10f, 0.30f, 0.42f, 0.13f * PlayerFocus.Depth);
            lightFill.rectTransform.sizeDelta = new Vector2(194f * Mathf.Clamp01(player.Visibility), 12f);
            int how = player.Sliding ? 3 : player.Prone ? 4 : player.Crouched ? 1 : player.Sprinting ? 2 : 0;
            if (stances != null && how < stances.Length) stance.sprite = stances[how];
            stance.color = how == 2 ? Amber : how == 1 || how == 4 ? new Color(0.62f, 1f, 0.70f) : Ink; // running is loud

            ShowGun();

            prompt.text = takedown.Active ? "" : hands.Prompt;
            Plate(promptBack, prompt, 44f, 16f);
            holdBack.enabled = holdFill.enabled = hands.HoldProgress > 0f;
            holdFill.rectTransform.sizeDelta = new Vector2(260f * hands.HoldProgress, 8f);

            // the grenade in your hand: seven ticks, then it does not ask any more
            int gone = guns.Cooking ? (int)(guns.Cooked / PlayerWeapons.TickTime) : -1;
            for (int i = 0; i < pips.Length; i++)
            {
                pips[i].enabled = gone >= 0;
                if (gone < 0) continue;
                bool last = pips.Length - gone <= 2;
                pips[i].color = i < gone ? new Color(1f, 1f, 1f, 0.16f) : last ? Color.Lerp(Red, Color.white, 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f))) : i == gone ? Amber : Ink;
            }

            // Crosshair and hit feedback
            bool showCross = !guns.lowered && !guns.Aiming && !guns.Fitting && guns.WallShare < 0.4f && !takedown.Active && !guns.Inspecting && !guns.Reloading && !guns.Injecting;
            float gap = 7f + guns.CurrentSpread * 9f;
            for (int i = 0; i < 4; i++) crossLines[i].enabled = showCross;
            crossLines[0].rectTransform.anchoredPosition = new Vector2(-gap, 0f);
            crossLines[1].rectTransform.anchoredPosition = new Vector2(gap, 0f);
            crossLines[2].rectTransform.anchoredPosition = new Vector2(0f, gap);
            crossLines[3].rectTransform.anchoredPosition = new Vector2(0f, -gap);
            Color hc = guns.HitWasHead ? Red : Ink;
            hc.a = guns.HitMarker;
            foreach (var h in hit) h.color = hc;

            hitDirection.enabled = player.DamageFlash > 0.02f;
            float ang = player.DamageAngle * Mathf.Deg2Rad;
            hitDirection.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * 250f;
            hitDirection.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -player.DamageAngle);
            hitDirection.color = new Color(1f, 0.2f, 0.12f, player.DamageFlash);

            sb.Clear();
            for (int i = 0; i < messages.Count; i++)
                if (Time.unscaledTime - messageTimes[i] < 5f) sb.Append(messages[i]).Append('\n');
            feed.text = sb.ToString().TrimEnd();
            Plate(feedBack, feed, 48f, 14f);
            alarm.text = AlarmSystem.Instance.Active && Mathf.Repeat(Time.time, 1f) < 0.65f ? "ALARM" : "";

            if (bino || scoped)
            {
                string r = hands.RangeFinder > 0f ? Mathf.RoundToInt(hands.RangeFinder) + " m" : "--- m";
                bool green = DayCycle.Instance && DayCycle.Instance.Night > 0.5f;
                Color lens = hands.vision.Shown == Vision.Thermal ? new Color(1f, 0.85f, 0.55f, 0.9f) : green ? Lens : new Color(0.96f, 0.98f, 1f, 0.92f);
                binoCross.color = lens;
                lensData.color = bino ? lens : new Color(0.05f, 0.08f, 0.05f, 0.95f);
                lensData.text = "RNG  " + r + "\nZOOM  " + (bino ? hands.BinocularZoom : guns.ScopeZoom).ToString("0.0") + "x" + (bino ? "\nBRG  " + Mathf.RoundToInt(player.transform.eulerAngles.y).ToString("000") : "");
            }
            goggleText.text = hands.vision.Shown == Vision.Thermal ? "THERMAL     T  off" : "NIGHT VISION     V  off";

            if (DayCycle.Instance) { clock.text = DayCycle.Instance.Clock; clockPhase.text = DayCycle.Instance.Phase; }
            UpdateArrows();
            UpdateMarkers(m);
            DrawChart(radar, Flat(player.transform.position), player.transform.eulerAngles.y, m, true);
            float n = -player.transform.eulerAngles.y * Mathf.Deg2Rad;
            radarNorth.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(n), Mathf.Cos(n)) * 124f;
        }

        // ---------------------------------------------------------------- radar and map

        static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);

        void UpdateMap(MissionManager m)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Time.unscaledDeltaTime;
            Vector2 move = Vector2.zero;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                move *= map.metresAcross * 0.55f * dt;
                if (kb.qKey.isPressed) map.rotation -= 80f * dt;
                if (kb.eKey.isPressed) map.rotation += 80f * dt;
                if (kb.spaceKey.wasPressedThisFrame) { map.centre = Flat(player.transform.position); map.rotation = 0f; }
            }
            if (mouse != null)
            {
                move += mouse.delta.ReadValue() * (map.metresAcross / 1410f);
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.1f) map.metresAcross = Mathf.Clamp(map.metresAcross * (s > 0f ? 0.85f : 1.18f), 45f, 480f);
            }
            map.centre += Rotate(move, -map.rotation);
            float half = mapArea.z * 0.5f;
            map.centre.x = Mathf.Clamp(map.centre.x, mapArea.x - half, mapArea.x + half);
            map.centre.y = Mathf.Clamp(map.centre.y, mapArea.y - half, mapArea.y + half);
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) PlaceMarker();
            DrawChart(map, map.centre, map.rotation, m, false);
        }

        /// Turns v clockwise by the given degrees when seen from above.
        static Vector2 Rotate(Vector2 v, float degrees)
        {
            float a = -degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        void DrawChart(Chart c, Vector2 centre, float heading, MissionManager m, bool small)
        {
            float scale = c.frame.rect.width / c.metresAcross; // pixels per metre
            c.picture.sizeDelta = Vector2.one * (mapArea.z * scale);
            Vector2 offset = new Vector2(mapArea.x, mapArea.y) - centre;
            c.picture.anchoredPosition = Rotate(offset, -heading) * scale;
            c.picture.localRotation = Quaternion.Euler(0f, 0f, heading);
            c.marksUsed = c.namesUsed = 0;
            float edge = small ? c.frame.rect.width * 0.5f - 12f : 0f;

            Vector2 At(Vector3 p, bool clamp)
            {
                Vector2 v = Rotate(Flat(p) - centre, -heading) * scale;
                return clamp && edge > 0f ? Vector2.ClampMagnitude(v, edge) : v;
            }

            if (!small)
            {
                // symbols stay readable: they shrink a little when you see the whole base
                float size = Mathf.Lerp(38f, 24f, Mathf.InverseLerp(90f, 420f, c.metresAcross));
                MapPlace under = null;
                float near = 30f;
                foreach (var p in places)
                {
                    Vector2 at = At(p.position, false);
                    if (Mathf.Abs(at.x) > c.frame.rect.width * 0.5f + 30f || Mathf.Abs(at.y) > c.frame.rect.height * 0.5f + 30f) continue;
                    var k = legend != null && p.kind < legend.Length ? legend[p.kind] : null;
                    if (k == null) continue;
                    Mark(c, circle, at, 0f, size * 1.45f, new Color(0f, 0f, 0f, 0.55f));
                    Mark(c, k.icon, at, 0f, size, KindColour(k.label));
                    if (at.magnitude < near) { near = at.magnitude; under = p; }
                }
                if (under != null) Name(c, new Vector2(0f, -46f), under.name == "Hole" || under.name == "Climb" ? legend[under.kind].label : under.name, Color.white, 23); // what the ring is on
            }
            else
                foreach (var p in places)
                {
                    if (p.name != "Manhole") continue;
                    Vector2 at = At(p.position, false);
                    if (at.magnitude < edge) Mark(c, legend[p.kind].icon, at, 0f, 22f, new Color(0.50f, 1f, 0.62f));
                }

            for (int i = 0; i < m.objectives.Length; i++)
            {
                var o = m.objectives[i];
                if (StateOf(o, m) != 0) continue;
                Vector2 at = At(o.marker.position, true);
                if (!small) Mark(c, circle, at, 0f, 52f, new Color(0f, 0f, 0f, 0.65f));
                Mark(c, NumberOf(i), at, 0f, small ? 25f : 42f, o.optional ? new Color(0.62f, 0.80f, 0.95f) : Amber);
            }
            if (Marker.HasValue)
            {
                Vector2 at = At(Marker.Value, true);
                Mark(c, markerIcon, at + new Vector2(0f, small ? 11f : 19f), 0f, small ? 24f : 40f, MarkerColour);
            }
            if (!small) { Mark(c, ring, Vector2.zero, 0f, 34f, Color.white); Mark(c, circle, Vector2.zero, 0f, 6f, Color.white); }
            Vector3 me = player.transform.position;
            foreach (var g in GuardAI.All)
            {
                if (g.IsOut) continue;
                if (Mathf.Abs(g.transform.position.y - me.y) > 3.6f && !(g.holdPosition && me.y > -2f)) continue;
                if (!g.Tagged && g.State != GuardState.Runner && Vector3.Distance(g.transform.position, me) > 38f) continue;
                Vector2 at = At(g.transform.position, false);
                if (edge > 0f && at.magnitude > edge) continue;
                Color col = g.State == GuardState.Combat ? Red : g.State == GuardState.Runner ? (Mathf.Repeat(Time.time, 0.4f) < 0.2f ? Red : Color.white) : g.State == GuardState.Search || g.State == GuardState.Investigate ? Amber
                    : g.State == GuardState.Sleep || g.State == GuardState.Downed ? new Color(0.6f, 0.7f, 0.8f, 0.8f) : new Color(1f, 0.45f, 0.38f);
                Mark(c, guardIcon, at, heading - g.transform.eulerAngles.y, small ? 40f : 58f, col);
            }
            Mark(c, playerIcon, At(me, false), heading - player.transform.eulerAngles.y, small ? 20f : 30f, new Color(0.45f, 0.85f, 1f));

            for (int i = c.marksUsed; i < c.marks.Count; i++) c.marks[i].enabled = false;
            for (int i = c.namesUsed; i < c.names.Count; i++) c.names[i].enabled = false;
        }

        void Mark(Chart c, Sprite s, Vector2 at, float angle, float size, Color col)
        {
            if (c.marksUsed >= c.marks.Count) c.marks.Add(Img("Mark", c.icons, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one, col));
            var i = c.marks[c.marksUsed++];
            i.enabled = true;
            i.sprite = s;
            i.color = col;
            i.rectTransform.anchoredPosition = at;
            i.rectTransform.sizeDelta = Vector2.one * size;
            i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        void Name(Chart c, Vector2 at, string text, Color col, int size)
        {
            if (c.namesUsed >= c.names.Count) c.names.Add(Txt("Name", c.icons, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 30f), size, TextAnchor.MiddleCenter, col));
            var t = c.names[c.namesUsed++];
            t.enabled = true;
            t.text = text;
            t.color = col;
            t.rectTransform.anchoredPosition = at;
        }

        // ---------------------------------------------------------------- world markers

        /// How long a mark stays: long enough to see it, then it leaves you alone.
        class Notice { public int stage; public float until, quiet, seen = -99f; }
        readonly Dictionary<Object, Notice> notices = new Dictionary<Object, Notice>();
        /// Marks on the screen at this moment. For the self-test.
        public static int MarksShown { get; private set; }

        /// Returns 0..1, how clearly the mark is drawn now. It comes back only when things get worse.
        /// Only somebody who sees you right now counts, or did a moment ago. A man who searches because he heard something does not.
        float Visible(Object who, float amount, bool combat, bool sees)
        {
            if (!notices.TryGetValue(who, out var n)) notices[who] = n = new Notice();
            float now = Time.time;
            if (sees) n.seen = now;
            else if (now - n.seen > 0.8f) amount = 0f;
            if (amount < 0.03f) { if (now - n.quiet > 1f) n.stage = 0; return 0f; }
            n.quiet = now;
            int stage = combat ? 3 : amount > 0.6f ? 2 : 1;
            if (stage > n.stage) { n.stage = stage; n.until = now + (stage == 1 ? 2.5f : stage == 2 ? 1.5f : 1.6f); }
            return Mathf.Clamp01((n.until - now) / 0.4f);
        }

        readonly Dictionary<GuardAI, float> sniperSeen = new Dictionary<GuardAI, float>();
        /// The sniper's meter is up. For the self-test.
        public static bool SniperShown { get; private set; }

        /// Arcs around the crosshair pointing at whoever is noticing the player.
        void UpdateArrows()
        {
            int n = 0;
            GuardAI worst = null;
            foreach (var g in GuardAI.All)
            {
                bool sniper = g.type == GuardType.Sniper;
                float k = g.Active ? g.Awareness : 0f;
                if (!sniper && k > 0f && Vector3.Distance(g.transform.position, player.transform.position) > 65f) k = 0f;
                float see = Visible(g, k, g.State == GuardState.Combat, g.Sees);
                if (see > 0f && n < 5) Arrow(n++, g.transform.position, g.Awareness, g.State == GuardState.Combat, see);
                // the sniper's own meter: while he sees you, and a short moment after
                if (sniper && g.Active && g.Sees) sniperSeen[g] = Time.time;
                if (sniper && g.Active && g.Awareness > 0.03f && sniperSeen.TryGetValue(g, out float last) && Time.time - last < 2f && (!worst || g.Steady + g.Awareness > worst.Steady + worst.Awareness)) worst = g;
            }
            if (!SentryGun.Yours) foreach (var s in SentryGun.All) { float see = Visible(s, s.Awareness, s.Awareness >= 1f, s.SeesYou); if (see > 0f && n < 6) Arrow(n++, s.transform.position, s.Awareness, s.Awareness >= 1f, see); }
            MarksShown = n;
            for (int i = n; i < arrows.Count; i++) arrows[i].root.gameObject.SetActive(false);
            SniperMeter(worst);
        }

        RectTransform sniperBox;
        Image sniperIcon, sniperFill, sniperBack;
        Text sniperText;

        /// A sniper far away is easy to miss, so he gets a meter at the top: white while he looks, red while he aims.
        void SniperMeter(GuardAI g)
        {
            if (!sniperBox)
            {
                Vector2 top = new Vector2(0.5f, 1f), mid = new Vector2(0.5f, 0.5f);
                sniperBox = Group("Sniper", play);
                Place(sniperBox, top, new Vector2(0f, -112f), new Vector2(360f, 96f));
                Img("Back", sniperBox, mid, Vector2.zero, new Vector2(360f, 84f), Panel);
                sniperIcon = Img("Icon", sniperBox, mid, new Vector2(-142f, 0f), new Vector2(60f, 60f), Ink, typeIcons != null && typeIcons.Length > 3 ? typeIcons[3] : null);
                sniperText = Txt("Words", sniperBox, mid, new Vector2(36f, 18f), new Vector2(270f, 30f), 20, TextAnchor.MiddleLeft, Ink);
                sniperText.horizontalOverflow = HorizontalWrapMode.Overflow;
                sniperText.resizeTextForBestFit = false;
                sniperBack = Img("Bar", sniperBox, mid, new Vector2(31f, -14f), new Vector2(260f, 12f), new Color(1f, 1f, 1f, 0.16f));
                sniperFill = Img("Fill", sniperBox, mid, new Vector2(-99f, -14f), new Vector2(0f, 12f), Ink);
                sniperFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            sniperBox.gameObject.SetActive(g);
            SniperShown = g;
            if (!g) return;
            bool aims = g.State == GuardState.Combat;
            float k = aims ? g.Steady : g.Awareness;
            Color c = aims ? Red : k < 0.5f ? Color.Lerp(Color.white, Amber, k * 2f) : Color.Lerp(Amber, Red, (k - 0.5f) * 1.6f);
            float beat = aims ? 1f + 0.10f * Mathf.Sin(Time.unscaledTime * 18f) : 1f;
            sniperIcon.color = sniperFill.color = sniperText.color = c;
            sniperIcon.rectTransform.localScale = Vector3.one * beat;
            sniperFill.rectTransform.sizeDelta = new Vector2(260f * k, 12f);
            sniperText.text = (aims ? "<b>SNIPER AIMS AT YOU</b>" : g.Sees ? "SNIPER SEES YOU" : "SNIPER WATCHES THIS SPOT") + "   " + Mathf.RoundToInt(Vector3.Distance(g.transform.position, player.transform.position)) + " m";
        }

        /// A curved bar around the crosshair that fills from the middle, with an arrow pointing at the man who is noticing you.
        void Arrow(int i, Vector3 target, float amount, bool combat, float see)
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            if (i >= arrows.Count)
            {
                var d = new Detector { root = Group("Detection", play) };
                d.root.anchorMin = d.root.anchorMax = mid;
                d.root.sizeDelta = Vector2.zero;
                for (int k = 0; k < 2; k++)
                    foreach (bool front in new[] { false, true })
                    {
                        // The picture is the right half of the arc. The left half is the same one, mirrored.
                        var half = Img(front ? "Fill" : "Back", d.root, mid, new Vector2(k == 0 ? 56f : -56f, 197f), new Vector2(112f, 56f), front ? Ink : new Color(0f, 0f, 0f, 0.42f), detectArc);
                        half.rectTransform.localScale = new Vector3(k == 0 ? 1f : -1f, 1f, 1f);
                        if (front) { half.type = Image.Type.Filled; half.fillMethod = Image.FillMethod.Horizontal; half.fillOrigin = 0; d.fill[k] = half; }
                        else d.back[k] = half;
                    }
                d.tip = Img("Tip", d.root, mid, new Vector2(0f, 232f), new Vector2(26f, 24f), Ink, detectTip);
                arrows.Add(d);
            }
            Vector3 to = target - player.transform.position;
            float angle = Vector3.SignedAngle(player.transform.forward, new Vector3(to.x, 0f, to.z), Vector3.up);
            var a = arrows[i];
            a.root.gameObject.SetActive(true);
            a.root.localRotation = Quaternion.Euler(0f, 0f, -angle);
            float beat = combat ? 1f + 0.05f * Mathf.Sin(Time.time * 14f) : 1f;
            a.root.localScale = Vector3.one * beat;
            Color c = combat ? Red : amount < 0.5f ? Color.Lerp(Color.white, Amber, amount * 2f) : Color.Lerp(Amber, Red, (amount - 0.5f) * 1.6f);
            c.a = Mathf.Clamp01(0.45f + amount) * see;
            foreach (var f in a.fill) { f.fillAmount = combat ? 1f : Mathf.Lerp(0.08f, 1f, amount); f.color = c; }
            foreach (var f in a.back) f.color = new Color(0f, 0f, 0f, (0.20f + 0.25f * amount) * see);
            a.tip.color = c;
            a.tip.rectTransform.sizeDelta = new Vector2(26f, 24f) * Mathf.Lerp(0.65f, 1.15f, amount);
        }

        void UpdateMarkers(MissionManager m)
        {
            dotCount = labelCount = symbolCount = 0;
            Camera cam = player.cam;
            for (int i = 0; i < m.objectives.Length; i++)
            {
                var o = m.objectives[i];
                if (StateOf(o, m) != 0) continue;
                Vector3 p = o.marker.position + Vector3.up;
                if (!ToCanvas(cam, p, out Vector2 at)) continue;
                Color c = o.optional ? new Color(0.62f, 0.80f, 0.95f, 0.9f) : new Color(1f, 0.76f, 0.28f, 0.9f);
                float far = Vector3.Distance(p, player.transform.position);
                if (far > 170f) { c.a = 0.35f; Symbol(at, NumberOf(i), c, 22f); continue; } // the other base: only a small number
                Symbol(at, NumberOf(i), c, 28f);
                Label(at + new Vector2(0f, 24f), Mathf.RoundToInt(Vector3.Distance(p, player.transform.position)) + " m", c);
            }
            DrawMarker(cam);
            SentryMarks(cam);
            // Nearest first, so names never pile up and a man behind another man stays hidden.
            Vector3 eye = cam.transform.position;
            nearest.Clear();
            foreach (var g in GuardAI.All) if (!g.IsOut) nearest.Add(g);
            nearest.Sort((x, y) => (x.transform.position - eye).sqrMagnitude.CompareTo((y.transform.position - eye).sqrMagnitude));
            taken.Clear();
            for (int n = 0; n < nearest.Count; n++)
            {
                var g = nearest[n];
                bool runner = g.State == GuardState.Runner;
                if (!g.Tagged && !runner && g.Calling <= 0f) continue;
                if (!ToCanvas(cam, g.HeadPosition + Vector3.up * 0.42f, out Vector2 at)) continue;
                if (runner || g.Calling > 0f)
                {
                    // The one man who matters now: a bell for the runner, a radio with a clock for the caller.
                    float throb = 44f + 7f * Mathf.Sin(Time.unscaledTime * 11f);
                    Symbol(at + new Vector2(0f, 14f), runner ? bellIcon : IconOf(g.type), Red, throb);
                    Label(at + new Vector2(0f, 50f), runner ? Mathf.RoundToInt(Vector3.Distance(g.transform.position, eye)) + " m" : g.Calling.ToString("0.0"), Red);
                    taken.Add(at);
                    continue;
                }
                if (BehindAnother(eye, n)) continue;
                Color c = g.State == GuardState.Patrol || g.State == GuardState.Sleep ? new Color(1f, 0.45f, 0.35f, 0.9f) : Red;
                float far = Vector3.Distance(g.transform.position, player.transform.position);
                Symbol(at + new Vector2(0f, 6f), IconOf(g.type), c, Mathf.Lerp(30f, 17f, Mathf.InverseLerp(12f, 90f, far)));
                bool room = true;
                foreach (var o in taken) if (Mathf.Abs(o.x - at.x) < 150f && Mathf.Abs(o.y - at.y) < 22f) { room = false; break; }
                if (room) taken.Add(at);
                if (room && (hands.Binoculars || guns.Scoped)) Label(at + new Vector2(0f, 30f), Mathf.RoundToInt(far) + " m", new Color(1f, 0.7f, 0.62f, 0.85f));
            }
            if (ThrownKnife.Lying && ToCanvas(cam, ThrownKnife.Lying.transform.position + Vector3.up * 0.35f, out Vector2 kn))
            {
                Symbol(kn, knifeIcon, new Color(0.70f, 0.92f, 1f), 34f + 3f * Mathf.Sin(Time.time * 5f));
                Label(kn + new Vector2(0f, 30f), Mathf.RoundToInt(Vector3.Distance(ThrownKnife.Lying.transform.position, player.transform.position)) + " m", new Color(0.70f, 0.92f, 1f));
            }
            // A live grenade: a red one around the crosshair shows the way to it, and another one lies on the thing itself.
            foreach (var t in Throwable.AtYou)
            {
                if (!t) continue;
                Vector3 to = t.transform.position - player.transform.position;
                if (to.magnitude > 16f) continue;
                float a = Vector3.SignedAngle(player.transform.forward, new Vector3(to.x, 0f, to.z), Vector3.up) * Mathf.Deg2Rad, beat = 1f + 0.14f * Mathf.Sin(Time.time * (t.Left < 0.7f ? 34f : 18f));
                Vector2 way = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                bool danger = to.magnitude < t.blastRadius;
                Color c = danger ? Red : Amber;
                Symbol(way * 140f, grenadeIcon, c, 72f * beat);
                Label(way * 140f + new Vector2(0f, -48f), Mathf.RoundToInt(to.magnitude) + " m", c);
                if (ToCanvas(cam, t.transform.position + Vector3.up * 0.3f, out Vector2 lies) && lies.magnitude > 230f) Symbol(lies, grenadeIcon, c, 30f);
            }
            for (int i = symbolCount; i < symbols.Count; i++) symbols[i].enabled = false;
            for (int i = dotCount; i < dots.Count; i++) dots[i].enabled = false;
            for (int i = labelCount; i < labels.Count; i++) labels[i].enabled = false;
        }

        readonly List<GuardAI> nearest = new List<GuardAI>();
        readonly List<Vector2> taken = new List<Vector2>();

        /// True if a closer guard in plain sight stands in front of this one.
        bool BehindAnother(Vector3 eye, int n)
        {
            Vector3 to = nearest[n].BodyPosition - eye;
            for (int i = 0; i < n; i++)
            {
                Vector3 near = nearest[i].BodyPosition - eye;
                if (to.magnitude - near.magnitude < 0.6f) continue;
                if (Vector3.Angle(to, near) > Mathf.Atan2(0.38f, near.magnitude) * Mathf.Rad2Deg) continue;
                if (!Physics.Linecast(eye, nearest[i].BodyPosition, Layers.World, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        bool ToCanvas(Camera cam, Vector3 p, out Vector2 at)
        {
            at = Vector2.zero;
            Vector3 s = cam.WorldToScreenPoint(p);
            if (s.z <= 0f) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(root, s, null, out at);
        }

        readonly List<Image> symbols = new List<Image>();
        int symbolCount;

        public Sprite IconOf(GuardType t) => typeIcons != null && (int)t < typeIcons.Length && typeIcons[(int)t] ? typeIcons[(int)t] : guardIcon;
        public static Sprite Icon(GuardType t) => instance ? instance.IconOf(t) : null;

        /// A symbol floating over something.
        void Symbol(Vector2 at, Sprite s, Color c, float size)
        {
            if (symbolCount >= symbols.Count) symbols.Add(Img("Symbol", world, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one, c));
            var i = symbols[symbolCount++];
            i.enabled = true;
            i.sprite = s;
            i.color = c;
            i.rectTransform.anchoredPosition = at;
            i.rectTransform.sizeDelta = Vector2.one * size;
        }

        void Dot(Vector2 at, Color c, float size)
        {
            if (dotCount >= dots.Count)
            {
                var img = Img("Dot", world, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one, c);
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                dots.Add(img);
            }
            var d = dots[dotCount++];
            d.enabled = true;
            d.color = c;
            d.rectTransform.anchoredPosition = at;
            d.rectTransform.sizeDelta = Vector2.one * size;
        }

        void Label(Vector2 at, string text, Color c)
        {
            if (labelCount >= labels.Count)
            {
                labels.Add(Txt("Label", world, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 30f), 18, TextAnchor.MiddleCenter, c));
                Edge(labels[labels.Count - 1]);
            }
            var l = labels[labelCount++];
            l.enabled = true;
            l.text = text;
            l.color = c;
            l.rectTransform.anchoredPosition = at;
        }

        // ---------------------------------------------------------------- menus

        void UpdatePanel(MissionManager m)
        {
            bool over = m.State == MissionState.Won || m.State == MissionState.Failed;
            panelBack.color = over ? Color.black : new Color(0.02f, 0.035f, 0.035f, 0.88f); // nothing but the result
            switch (m.State)
            {
                case MissionState.Briefing:
                    title.text = m.missionName;
                    bodyText.text = m.briefing;
                    footer.text = "SPACE  begin";
                    break;
                case MissionState.Paused:
                    title.text = bodyText.text = footer.text = ""; // PauseMenu
                    break;
                case MissionState.Won:
                    title.text = "MISSION COMPLETE";
                    bodyText.text = "Rating\n<size=52><b>" + m.Rating + "</b></size>\n\n" + Stats(m);
                    footer.text = "Press SPACE to play again";
                    break;
                case MissionState.Failed:
                    title.text = "MISSION FAILED";
                    bodyText.text = "<size=34>" + m.FailReason + "</size>";
                    footer.text = "Press SPACE to restart the mission";
                    break;
            }
        }

        static string Stats(MissionManager m)
        {
            int s = Mathf.FloorToInt(m.Elapsed);
            return "Time  " + s / 60 + ":" + (s % 60).ToString("00") +
                   "\nGuards killed  " + m.kills + "     Knocked out  " + m.knockouts +
                   "\nTakedowns  " + m.takedowns +
                   "\nTimes spotted  " + m.timesSpotted +
                   "\nAlarms  " + AlarmSystem.Instance.TimesRaised +
                   "\nOptional objectives  " + m.Extras.done + " of " + m.Extras.all;
        }
    }
}
