#if UNITY_EDITOR || STEALTH_TEST
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ProjectStealth
{
    /// Plays through the main features by itself and saves pictures and a report to Logs/StealthReport.
    /// Started from the Project Stealth menu; editor only.
    public partial class SelfTest : MonoBehaviour
    {
#if UNITY_EDITOR
        const string Dir = "Logs/StealthReport/";
#else
        const string Dir = "Logs/StealthReport/exe/";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InTheExe()
        {
            if (FindAnyObjectByType<SelfTest>()) return;
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-steps");
            if (i < 0) return;
            Directory.CreateDirectory(Dir);
            Only = a[i + 1];
            Finished = () => Application.Quit();
            DontDestroyOnLoad(new GameObject("Self test").AddComponent<SelfTest>().gameObject);
        }
#endif
        public static Action Finished;
        public static string Only = "";

        readonly StringBuilder log = new StringBuilder();
        PlayerController p;
        PlayerWeapons guns;
        PlayerInteractor hands;
        PlayerTakedown takedown;
        CharacterController cc;
        int errors;
        InputSettings.BackgroundBehavior oldBackground;
#if UNITY_EDITOR
        InputSettings.EditorInputBehaviorInPlayMode oldEditor;
#endif
        bool oldRun;

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable()
        {
            Application.logMessageReceived -= OnLog;
            if (!started) return;
            InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
#endif
        }

        bool started;
        float began;

        /// A test that hangs (for example because the mission has ended and time stands still) gives up by itself.
        void Update()
        {
            if (began == 0f) { began = Time.realtimeSinceStartup; return; }
            if (Time.realtimeSinceStartup - began < 420f) return;
            began = float.MaxValue;
            log.AppendLine("GAVE UP after 7 minutes\nTEST DONE");
            File.WriteAllText(Dir + "test.txt", log.ToString());
            Finished?.Invoke();
        }

        void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            if (errors++ < 25) log.AppendLine("ERROR " + text + "\n" + string.Join("\n", stack.Split('\n').Take(5)));
        }

        IEnumerator Start()
        {
            oldRun = Application.runInBackground;
            Application.runInBackground = true;
            oldBackground = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            oldEditor = InputSystem.settings.editorInputBehaviorInPlayMode;
#endif
            started = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            MissionManager.Testing = MissionManager.Invincible = true;
            GameSettings.Muted = !Only.Contains("quiet"); // only the step that measures loudness needs sound
            if (GameSettings.Muted) AudioListener.volume = 0f;
            if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();

            InputSystem.EnableDevice(Keyboard.current); // they switch off when the window is in the background
            InputSystem.EnableDevice(Mouse.current);

            yield return null;
            yield return null;
            p = PlayerController.Instance;
            guns = p.GetComponent<PlayerWeapons>();
            hands = p.GetComponent<PlayerInteractor>();
            takedown = p.GetComponent<PlayerTakedown>();
            cc = p.GetComponent<CharacterController>();
            yield return Shot("t00_briefing");
            MissionManager.Instance.StartNow();
            yield return new WaitForSeconds(0.6f);
            if (!Only.StartsWith("mission") && !Only.StartsWith("loud") && !Only.StartsWith("suspect") && !Only.StartsWith("alarm")) foreach (var g in GuardAI.All) { g.paused = true; g.body.speed = 0f; var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (a.enabled && a.isOnNavMesh) a.isStopped = true; } // stand down; steps switch on the ones they need
            log.AppendLine("guards " + GuardAI.All.Count + "  fps " + (1f / Time.smoothDeltaTime).ToString("0"));

            string[] steps = Only.Length > 0 ? Only.Split(',') : new[] { "guns", "vision", "guards", "takedowns", "combat", "world", "speed", "death" };
            foreach (var s in steps)
            {
                log.AppendLine("--- " + s);
                IEnumerator step = null;
                switch (s.Trim())
                {
                    case "guns": step = Guns(); break;
                    case "vision": step = Visions(); break;
                    case "guards": step = GuardPictures(); break;
                    case "takedowns": step = Takedowns(); break;
                    case "combat": step = Fight(); break;
                    case "world": step = World(); break;
                    case "weather": step = WeatherPictures(); break;
                    case "ak": step = AkReload(); break;
                    case "surgery": step = Surgery(); break;
                    case "hack": step = Hack(); break;
                    case "shells": step = Shells(); break;
                    case "laser": step = Lasers(); break;
                    case "menu": step = Menu(); break;
                    case "speed": step = Speed(); break;
                    case "mission": step = Mission(); break;
                    case "walk": step = Walk(); break;
                    case "heads": step = Heads(); break;
                    case "climb": step = Climb(); break;
                    case "inject": step = Injection(); break;
                    case "belt": step = Belt(); break;
                    case "alarm": step = Alarm(); break;
                    case "blood": step = BloodTest(); break;
                    case "tags": step = Tags(); break;
                    case "profile": step = Profile(); break;
                    case "doors": step = Doors(); break;
                    case "sentry": step = Sentries(); break;
                    case "bomb": step = Bomb(); break;
                    case "mount": step = Mounting(); break;
                    case "hunt": step = Hunt(); break;
                    case "day": step = DayPictures(); break;
                    case "alarmtower": step = AlarmTowers(); break;
                    case "gore": step = Gore(); break;
                    case "life": step = Life(); break;
                    case "moves": step = Moves(); break;
                    case "power": step = Power(); break;
                    case "sun": step = Sunlight(); break;
                    case "pistol": step = PistolReload(); break;
                    case "beam": step = BeamPictures(); break;
                    case "fix": step = Fixes(); break;
                    case "boom": step = Booms(); break;
                    case "look": step = Look(); break;
                    case "ai": step = Minds(); break;
                    case "death": step = Death(); break;
                    default: step = More(s.Trim()); break;
                    case "fire": step = OnFire(); break;
                    case "fumble": step = Fumbles(); break;
                    case "sniper": step = Snipers(); break;
                    case "radio": step = Radio(); break;
                    case "block": step = Block(); break;
                    case "loot": step = Loot(); break;
                    case "bunker": step = Bunkers(); break;
                    case "brief": step = Brief(); break;
                    case "firststart": step = FirstStart(); break;
                    case "sentryday": step = SentryDay(); break;
                    case "quiet": step = Quiet(); break;
                    case "storm": step = Storm(); break;
                    case "north": step = NorthPictures(); break;
                }
                yield return Safe(step);
                File.WriteAllText(Dir + "test_partial.txt", log.ToString());
            }
            log.AppendLine("errors " + errors);
            log.AppendLine("TEST DONE");
            File.WriteAllText(Dir + "test.txt", log.ToString());
            Application.runInBackground = oldRun;
            InputSystem.settings.backgroundBehavior = oldBackground;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditor;
#endif
            Finished?.Invoke();
        }

        /// Runs a step so that an error ends that step, not the whole test.
        IEnumerator Safe(IEnumerator step)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            if (step != null) stack.Push(step);
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    current = stack.Peek().Current;
                }
                catch (Exception e)
                {
                    errors++;
                    log.AppendLine("STEP FAILED " + e);
                    yield break;
                }
                if (current is IEnumerator inner) stack.Push(inner);
                else yield return current;
            }
        }

        // ---------------------------------------------------------------- tools

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Dir + name + ".jpg", t.EncodeToJPG(88));
            Destroy(t);
        }

        void Put(Vector3 at, Vector3 look)
        {
            cc.enabled = false;
            p.transform.position = at + Vector3.up * 0.05f;
            cc.enabled = true;
            Vector3 to = look - (at + Vector3.up * 1.66f);
            p.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg);
        }

        IEnumerator Press(params Key[] keys)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
        }

        void Buttons(bool left, bool right, float scroll = 0f)
        {
            var s = new MouseState { scroll = new Vector2(0f, scroll) };
            if (left) s = s.WithButton(MouseButton.Left);
            if (right) s = s.WithButton(MouseButton.Right);
            InputSystem.QueueStateEvent(Mouse.current, s);
        }

        IEnumerator Click(bool aim)
        {
            Buttons(true, aim);
            yield return null;
            yield return null;
            Buttons(false, aim);
        }

        static WaitForSeconds W(float s) => new WaitForSeconds(s);

        GuardAI Freeze(GuardType type, Vector3 at, float yaw)
        {
            var g = GuardAI.All.FirstOrDefault(x => x.type == type && x.Active && !x.holdPosition && !x.seated && !x.asleep && used.Add(x));
            if (!g)
            {
                g = Instantiate(AlarmSystem.Instance.guardPrefabs[type == GuardType.Shotgunner ? 1 : type == GuardType.Heavy ? 3 : 0], at, Quaternion.identity);
                g.holdPosition = true; // stays where it is put
                used.Add(g);
            }
            var agent = g.GetComponent<UnityEngine.AI.NavMeshAgent>();
            agent.enabled = false;
            g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            g.waypoints = new Vector3[0];
            g.viewRange = 0.1f;
            g.paused = true;
            g.body.speed = 0f;
            g.body.aiming = false;
            return g;
        }

        readonly System.Collections.Generic.HashSet<GuardAI> used = new System.Collections.Generic.HashSet<GuardAI>();

        static readonly Vector3 Stage = new Vector3(-12f, 0f, 14f); // open ground in the yard

        // ---------------------------------------------------------------- steps

        IEnumerator Guns()
        {
            Put(new Vector3(24f, 0f, -4f), new Vector3(42f, 1.4f, -16f));
            for (int i = 0; i < 6; i++) guns.weapons[i].owned = true;
            yield return W(0.8f);
            string[] n = { "pistol", "sniper", "rifle", "shotgun", "lmg", "smg" };
            for (int i = 0; i < 6; i++)
            {
                if (i > 0) { guns.Equip(i); yield return W(0.45f); if (i == 1) yield return Shot("g_switch"); yield return W(1.4f); }
                yield return Shot("g" + i + "_" + n[i] + "_hip");
                Buttons(false, true);
                yield return W(0.9f);
                yield return Shot("g" + i + "_" + n[i] + "_aim");
                yield return Click(true);
                yield return null;
                yield return Shot("g" + i + "_" + n[i] + "_fire");
                Buttons(false, false);
                yield return W(1.3f);
                if (i == 1 || i == 0) { guns.Current.magazine = 0; }
                guns.Current.magazine = Mathf.Min(guns.Current.magazine, 1);
                float len = guns.Current.reloadStyle == ReloadStyle.Shells ? 0.62f : guns.Current.reloadTime;
                guns.StartReload();
                yield return W(len * 0.16f); yield return Shot("g" + i + "_" + n[i] + "_reload1");
                yield return W(len * 0.12f); yield return Shot("g" + i + "_" + n[i] + "_reload2");
                yield return W(len * 0.24f); yield return Shot("g" + i + "_" + n[i] + "_reload3");
                yield return W(len * 0.22f); yield return Shot("g" + i + "_" + n[i] + "_reload4");
                yield return W(guns.Current.reloadStyle == ReloadStyle.Shells ? 4f : len * 0.5f);
                if (i == 0 || i == 2 || i == 5)
                {
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.R)); yield return W(3.2f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                    yield return W(1.1f); yield return Shot("g" + i + "_" + n[i] + "_inspect1");
                    yield return W(1.6f); yield return Shot("g" + i + "_" + n[i] + "_inspect2");
                    yield return W(1.8f);
                }
                log.AppendLine(n[i] + " magazine " + guns.Current.magazine + " reserve " + guns.Current.reserve);
            }
            guns.Equip(0);
            yield return W(1.6f);
        }

        IEnumerator Visions()
        {
            Put(new Vector3(-30f, 0f, -2f), new Vector3(10f, 1.5f, 4f));
            yield return W(1.2f);
            yield return Shot("v0_normal");
            yield return Press(Key.V); yield return W(1.2f); yield return Shot("v1_night"); yield return Press(Key.V); yield return W(0.5f); log.AppendLine("V again: " + hands.vision.Shown);
            yield return Press(Key.H); yield return W(0.4f); log.AppendLine("H does nothing: " + hands.vision.Shown); yield return Press(Key.B); yield return W(0.8f); log.AppendLine("binoculars " + hands.Binoculars + ", zoom " + hands.BinocularZoom.ToString("0.0")); yield return Shot("v1b_green"); yield return Press(Key.T); yield return W(1.2f); yield return Shot("v2_thermal");
            Put(new Vector3(-54f, 0f, 30f), new Vector3(-54f, 1.6f, 46f)); yield return W(0.8f); yield return Shot("v2b_barracks_outside");
            Put(new Vector3(-20f, 0f, 74f), new Vector3(-20f, 1.6f, 92f)); yield return W(0.8f); yield return Shot("v2c_guardhouse_outside");
            yield return Press(Key.T); yield return W(0.4f); yield return Press(Key.B); yield return W(0.5f);
            DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; Put(new Vector3(-30f, 0f, -2f), new Vector3(10f, 1.5f, 4f)); yield return W(1f); yield return Press(Key.B); yield return W(1f); yield return Shot("v2d_white"); yield return Press(Key.B); DayCycle.Instance.shift += 2f - DayCycle.Instance.Hour; yield return W(1f);
            Put(new Vector3(-122f, 0f, -72f), new Vector3(-104f, 5.6f, -60f));
            yield return Press(Key.B); yield return W(1.6f); yield return Shot("v3_binoculars");
            yield return Press(Key.B); yield return W(0.8f);
            log.AppendLine("tagged after binoculars " + GuardAI.All.Count(g => g.Tagged));
            foreach (var g in GuardAI.All.Take(14)) g.Tag();
            Put(new Vector3(-30f, 0f, 22f), new Vector3(-20f, 1.5f, 48f));
            yield return W(0.8f); yield return Shot("v4_tagged_through_walls");
            yield return Press(Key.M); yield return W(0.5f); yield return Shot("v5_map");
            Buttons(false, false, 360f); yield return null; Buttons(false, false, 0f); yield return null;
            Buttons(false, false, 360f); yield return null; Buttons(false, false, 0f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.E)); yield return W(0.5f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null; yield return Shot("v6_map_zoomed_rotated");
            yield return Press(Key.M); yield return W(0.4f);
        }

        IEnumerator GuardPictures()
        {
            var types = new[] { GuardType.Rifleman, GuardType.Shotgunner, GuardType.Heavy, GuardType.Officer };
            GuardAI[] line = types.Select((t, i) => Freeze(t, Stage + new Vector3(-1.8f + i * 1.2f, 0f, 3.2f), 180f)).ToArray();
            Put(Stage + new Vector3(0f, 0f, -0.2f), Stage + new Vector3(0f, 1.25f, 3.2f));
            guns.lowered = true;
            yield return W(1f); yield return Shot("c0_lineup");
            Put(Stage + new Vector3(-1.5f, 0f, 1.7f), Stage + new Vector3(-1.75f, 1.6f, 3.2f));
            yield return W(0.8f); yield return Shot("c1_face");
            foreach (var g in line) { g.body.aiming = true; g.body.aimPoint = p.HeadPosition; }
            Put(Stage + new Vector3(3.4f, 0f, 1.4f), Stage + new Vector3(0f, 1.2f, 3.2f));
            yield return W(0.9f); yield return Shot("c2_aiming");
            foreach (var g in line) { g.body.aiming = false; g.body.speed = 1.4f; }
            yield return W(0.8f); yield return Shot("c3_walking");
            foreach (var g in line) g.body.speed = 4.2f;
            yield return W(0.8f); yield return Shot("c4_running");
            foreach (var g in line) g.body.speed = 0f;
            Put(new Vector3(-27f, 0f, 47f), new Vector3(-22.5f, 0.9f, 50.6f));
            yield return W(0.8f); yield return Shot("c5_seated");
            Put(new Vector3(-59.5f, 0f, 46.8f), new Vector3(-61f, 0.7f, 49.8f));
            yield return W(0.8f); yield return Shot("c6_sleeping");
            Put(new Vector3(-42.5f, 0f, -43.6f), new Vector3(-54f, 1f, -42f));
            yield return W(0.8f); yield return Shot("c7_hut");
            foreach (var g in line) g.transform.position += new Vector3(60f, -40f, 0f);
        }

        IEnumerator Takedowns()
        {
            yield return Press(Key.C); yield return W(0.5f);
            yield return Take("k4_crouched", GuardType.Rifleman, 0f, true, 2.5f);
            yield return Take("k0_knife_behind", GuardType.Rifleman, 0f, true, 2.5f);
            yield return Take("k1_choke_behind", GuardType.Shotgunner, 0f, false, 3.4f);
            yield return Take("k2_knife_front", GuardType.Rifleman, 180f, true, 2.0f);
            yield return Take("k3_punch_front", GuardType.Rifleman, 180f, false, 1.25f);
            log.AppendLine("kills " + MissionManager.Instance.kills + " knockouts " + MissionManager.Instance.knockouts);
        }

        IEnumerator Take(string name, GuardType type, float yaw, bool lethal, float length)
        {
            var g = Freeze(type, Stage + Vector3.forward * 1.3f, yaw);
            Put(Stage, Stage + new Vector3(0f, 1.5f, 1.3f));
            yield return W(0.7f);
            yield return Press(lethal ? Key.F : Key.V);
            log.AppendLine(name + " active " + takedown.Active + "   eyes at " + (p.HeadPosition.y - p.transform.position.y).ToString("0.00") + " m");
            if (name == "k4_crouched") { yield return Shot(name + "_rise0"); while (!p.Upright) yield return null; yield return Shot(name + "_rise1"); }
            log.AppendLine("   eyes when the move starts " + (p.HeadPosition.y - p.transform.position.y).ToString("0.00") + " m");
            float from = Time.time;
            foreach (float f in new[] { 0.18f, 0.33f, 0.43f, 0.56f, 0.8f })
            {
                while (Time.time - from < f * length) yield return null;
                yield return Shot(name + "_" + (int)(f * 100)); if (takedown.Victim) log.AppendLine("   " + takedown.Doing + " on " + takedown.Victim.name + (takedown.Victim == g ? "" : " (NOT " + g.name + ")") + ", facing you by " + Vector3.Angle(takedown.Victim.transform.forward, Vector3.ProjectOnPlane(p.transform.position - takedown.Victim.transform.position, Vector3.up)).ToString("0") + " deg, chest by " + Vector3.Angle(Vector3.ProjectOnPlane(takedown.Victim.body.Head.position - takedown.Victim.body.Neck.position, Vector3.up), Vector3.forward).ToString("0"));
            }
            yield return W(length * 0.25f + 1.6f);
            Put(Stage + new Vector3(-0.8f, 0f, -0.8f), g.BodyPosition);
            yield return W(0.4f); yield return Shot(name + "_after");
            log.AppendLine(name + " out " + g.IsOut + " unconscious " + g.Unconscious);
        }

        IEnumerator Fight()
        {
            // body armour, headshot, ragdoll and blood
            var a = Freeze(GuardType.Rifleman, new Vector3(-6f, 0f, 19f), 180f);
            var wall = Freeze(GuardType.Heavy, new Vector3(-3.6f, 0f, 19f), 180f);
            Put(new Vector3(-6f, 0f, 13f), new Vector3(-6f, 1.2f, 19f));
            yield return W(0.8f);
            for (int i = 0; i < 6 && !a.IsOut && a.State != GuardState.Downed; i++) { a.TakeHit(42f, BodyPart.Torso, Vector3.forward, a.BodyPosition); log.AppendLine("body shot " + (i + 1) + " " + a.State); }
            Fx.Blood(a.BodyPosition, Vector3.forward, 1f);
            yield return W(0.25f); yield return Shot("f0_bodyshots");
            wall.TakeHit(42f, BodyPart.Head, Vector3.forward, wall.HeadPosition);
            Fx.Blood(wall.HeadPosition, Vector3.forward, 1.5f);
            log.AppendLine("heavy headshot out " + wall.IsOut);
            yield return W(0.35f); yield return Shot("f1_headshot");
            yield return W(5f); yield return Shot("f2_bodies");
            // real shot through the input path
            var c = Freeze(GuardType.Rifleman, new Vector3(-6f, 0f, 24f), 180f);
            Buttons(false, true);
            yield return W(0.8f);
            Put(new Vector3(-6f, 0f, 13f), c.HeadPosition);
            yield return W(0.5f);
            log.AppendLine("aim tag " + c.Tagged);
            yield return Click(true);
            yield return W(0.15f); yield return Shot("f3_real_shot");
            log.AppendLine("real headshot out " + c.IsOut);
            Buttons(false, false);
            // throwables
            Put(new Vector3(-24f, 0f, 2f), new Vector3(-10f, 2f, 8f));
            yield return W(0.4f);
            int rocks = hands.Rocks;
            yield return Press(Key.T); yield return W(0.22f); yield return Shot("f4_throw"); yield return W(1.2f);
            yield return Press(Key.G); yield return W(1.0f);
            log.AppendLine("rocks " + rocks + " -> " + hands.Rocks + "  grenades " + hands.Grenades);
            for (int i = 0; i < 9; i++) { yield return W(0.3f); yield return Shot("f5_grenade" + i); }
            yield return Press(Key.Q); yield return W(0.4f); yield return Shot("f6_whistle"); yield return W(1.2f);
            // barrels
            var barrel = FindObjectsByType<ExplosiveBarrel>().OrderBy(b => Vector3.Distance(b.transform.position, new Vector3(-19.6f, 0f, -13f))).First();
            Put(barrel.transform.position + new Vector3(-9f, 0f, 9f) - Vector3.up * barrel.transform.position.y, barrel.transform.position + Vector3.up);
            yield return W(0.4f);
            barrel.OnShot(barrel.transform.position);
            yield return W(0.42f); yield return Shot("f7_barrels");
            yield return W(0.9f); yield return Shot("f8_barrels_after");
            // enemy fire and alarm
            var shooter = Freeze(GuardType.Heavy, new Vector3(-20f, 0f, 6f), 180f);
            shooter.viewRange = 40f; shooter.paused = false;
            Put(new Vector3(-22f, 0f, -4f), new Vector3(-20f, 1.4f, 6f));
            float until = Time.time + 8f;
            while (Time.time < until && shooter.State != GuardState.Combat) yield return null;
            log.AppendLine("spotted: " + shooter.State);
            yield return W(1.6f); yield return Shot("f9_firefight");
            yield return W(3f);
            log.AppendLine("alarm active " + AlarmSystem.Instance.Active + " raised " + AlarmSystem.Instance.TimesRaised);
            yield return Shot("f10_alarm");
        }

        IEnumerator World()
        {
            foreach (var (n, at, look) in new[]
            {
                ("w0_start", new Vector3(-74f, 0f, -124f), new Vector3(-50f, 4f, -70f)),
                ("w1_road", new Vector3(5f, 0f, -108f), new Vector3(0f, 3f, -60f)),
                ("w2_hq", new Vector3(20f, 0f, 16f), new Vector3(40f, 3f, 34f)),
                ("w3_fuel", new Vector3(-9f, 0f, 26f), new Vector3(4f, 2.5f, 40f)),
                ("w4_warehouse", new Vector3(40f, 0f, -42f), new Vector3(60f, 1.5f, -44f)),
                ("w5_forest", new Vector3(-104f, 0f, -30f), new Vector3(-120f, 4f, 10f)),
                ("w6_vehicles", new Vector3(28f, 0f, -7f), new Vector3(40f, 1.3f, -17f)),
                ("w7_heli", new Vector3(153f, 0f, -10f), new Vector3(172f, 2f, 0f)),
                ("y0_guardhouse", new Vector3(-6f, 0f, 74f), new Vector3(-18f, 2f, 88f)),
                ("y1_datacentre", new Vector3(30f, 0f, 78f), new Vector3(44f, 2f, 92f)),
                ("y2_dc_inside", new Vector3(46f, 0f, 90f), new Vector3(43f, 1.4f, 97f)),
                ("y3_missile", new Vector3(72f, 0f, 78f), new Vector3(72f, 6f, 100f)),
                ("y4_power", new Vector3(96f, 0f, 52f), new Vector3(110f, 2f, 61f)),
                ("y5_power_inside", new Vector3(107f, 0f, 60f), new Vector3(118f, 1.2f, 63f)),
                ("y6_armoury", new Vector3(104f, 0f, -39f), new Vector3(116f, 1f, -37f)),
                ("y7_lab", new Vector3(103f, 0f, 94f), new Vector3(118f, 1.1f, 99f)),
                ("y8_storage", new Vector3(-84f, 0f, -24f), new Vector3(-100f, 1.5f, -31f)),
                ("y9_tower", new Vector3(8f, 0f, 92f), new Vector3(16f, 5f, 84f)),
                ("z0_fence_plain", new Vector3(22f, 0f, 120f), new Vector3(24f, 2f, 128f)),
                ("z1_fence_razor", new Vector3(-20f, 0f, 120f), new Vector3(-22f, 2.4f, 128f)),
                ("z2_hole", new Vector3(-68f, 0f, 122f), new Vector3(-70f, 0.4f, 128f)),
                ("z3_quarters", new Vector3(-62f, 0f, 78f), new Vector3(-62f, 1.6f, 92f)),
                ("w8_hq_inside", new Vector3(26.6f, 0f, 31f), new Vector3(36f, 1.2f, 33f)),
            })
            {
                Vector3 g = at;
                if (Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out RaycastHit hit, 80f, Layers.World, QueryTriggerInteraction.Ignore) && at.x < -115f || at.z < -70f) g.y = hit.point.y;
                Put(g, look + Vector3.up * g.y);
                yield return W(0.9f);
                yield return Shot(n);
            }
            log.AppendLine("fps " + (1f / Time.smoothDeltaTime).ToString("0"));
        }

        /// Where exactly does each guard's head get hit, standing and running?
        IEnumerator Heads()
        {
            foreach (var type in new[] { GuardType.Rifleman, GuardType.Shotgunner, GuardType.Heavy, GuardType.Officer })
            {
                var g = Freeze(type, Stage + new Vector3(0f, 0f, 8f), 180f);
                Put(Stage, Stage + new Vector3(0f, 1.6f, 8f));
                yield return W(0.8f);
                var baked = new Mesh();
                g.body.skin.BakeMesh(baked, true);
                Matrix4x4 m = Matrix4x4.TRS(g.body.skin.transform.position, g.body.skin.transform.rotation, g.body.skin.transform.lossyScale);
                m = g.body.skin.transform.localToWorldMatrix;
                var pts = baked.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray();
                Vector3 hb = g.body.Head.position;
                float top = pts.Max(v => v.y);
                Vector3 eye = p.cam.transform.position;
                Physics.SyncTransforms();
                string Hit(Vector3 at) => Physics.Raycast(eye, at - eye, out RaycastHit h, 60f, Layers.PlayerShot, QueryTriggerInteraction.Ignore) ? h.collider.name.Replace("Bip01 ", "") : "miss";
                var sb = new StringBuilder(type + ": top of helmet " + (top - g.transform.position.y).ToString("0.00") + " m  ");
                foreach (float down in new[] { 0.02f, 0.06f, 0.12f, 0.18f, 0.24f, 0.28f, 0.32f, 0.38f, 0.45f }) sb.Append((down * 100f).ToString("0") + "cm " + Hit(new Vector3(hb.x, top - down, hb.z)) + "  ");
                foreach (float side in new[] { -0.09f, 0.09f }) sb.Append("side " + Hit(new Vector3(hb.x + side, top - 0.14f, hb.z)) + "  ");
                log.AppendLine(sb.ToString());

                // now running across, aiming at the face you see
                g.body.speed = 4.4f;
                g.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                yield return W(0.6f);
                int shots = 0, stale = 0, exact = 0;
                for (float t = 0f; t < 1.2f; t += Time.deltaTime)
                {
                    yield return null;
                    Vector3 face = g.body.Head.position + Vector3.up * 0.1f;
                    if (Hit(face) == "Head") stale++;
                    Physics.SyncTransforms();
                    if (Hit(face) == "Head") exact++;
                    shots++;
                    g.transform.position += g.transform.forward * 4.4f * Time.deltaTime;
                }
                log.AppendLine($"   running: old way {stale}/{shots} head hits, now {exact}/{shots}");
                g.transform.position += new Vector3(60f, -40f, 0f);
            }
            // do the sights point where the bullet goes?
            yield return W(2f);
            for (int i = 0; i < 6; i++) guns.weapons[i].owned = true;
            Put(new Vector3(24f, 0f, -4f), new Vector3(42f, 1.4f, -16f));
            for (int i = 0; i < 6; i++)
            {
                if (i > 0) { guns.Equip(i); yield return W(2f); }
                Buttons(false, true); yield return W(1.6f);
                Vector3 s = p.cam.transform.InverseTransformPoint(guns.Current.model.sight.position);
                log.AppendLine($"{guns.Current.name}: sight is {Mathf.Atan2(s.x, s.z) * Mathf.Rad2Deg:0.000} / {Mathf.Atan2(s.y, s.z) * Mathf.Rad2Deg:0.000} degrees off the bullet line, magazine {guns.Current.magazine}/{guns.Current.reserve}, damage {guns.Current.damage}");
                yield return Shot("s" + i);
                Buttons(false, false); yield return W(0.5f);
            }
            guns.Equip(0); yield return W(2f);
            // the real thing, every gun, crosshair on the face
            for (int i = 0; i < 6; i++) guns.weapons[i].owned = true;
            for (int i = 0; i < 6; i++)
            {
                if (i > 0) { guns.Equip(i); yield return W(2f); }
                var g = Freeze(GuardType.Rifleman, Stage + new Vector3(0f, 0f, 9f), 180f);
                Put(Stage, g.HeadPosition);
                Buttons(false, true);
                yield return W(1.1f);
                Put(Stage, g.body.Head.position + Vector3.up * 0.12f);
                yield return W(0.4f);
                if (i < 3) yield return Shot("h" + i + "_aim");
                yield return Click(true);
                yield return W(0.1f);
                if (guns.Current.pellets > 1) { Buttons(false, true); yield return W(1.2f); yield return Click(true); yield return W(0.1f); } // pellets spread: two shots
                log.AppendLine(guns.Current.name + ": head " + guns.HitWasHead + ", dead " + g.IsOut);
                Buttons(false, false);
                yield return W(0.5f);
                g.transform.position += new Vector3(60f, -40f, 0f);
            }
        }

        IEnumerator Climb()
        {
            // over a plain fence from outside
            Vector3 at = new Vector3(-70f, 0f, -69.2f); Ground(ref at);
            Put(at, at + new Vector3(0f, 1.6f, 5f));
            yield return W(0.5f); yield return Shot("l0_before");
            log.AppendLine("prompt at plain fence: " + hands.Prompt);
            yield return Press(Key.E);
            foreach (var (n, w) in new[] { ("l1_up", 0.7f), ("l2_top", 0.75f), ("l3_over", 0.45f), ("l4_down", 1.2f) }) { yield return W(w); yield return Shot(n); }
            float since = Time.time; var climber = p.GetComponent<PlayerClimb>(); while (climber.Active && Time.time < since + 10f) yield return null; log.AppendLine("the whole climb took " + (3.1f + Time.time - since).ToString("0.0") + " s"); yield return W(0.4f);
            log.AppendLine("after climbing: z " + p.transform.position.z.ToString("0.0") + " (fence at -68), height " + p.transform.position.y.ToString("0.00") + ", climbing " + p.GetComponent<PlayerClimb>().Active);
            // razor wire says no
            at = new Vector3(-30f, 0f, -69.2f); Ground(ref at); Put(at, at + new Vector3(0f, 1.6f, 5f));
            yield return W(0.4f); log.AppendLine("prompt at razor wire: " + hands.Prompt);
            // under the hole
            at = new Vector3(60f, 0f, -71f); Ground(ref at); Put(at, at + new Vector3(0f, 0.9f, 5f));
            yield return Press(Key.C); yield return W(0.5f); yield return Shot("l5_hole");
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W)); yield return W(4.2f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            log.AppendLine("after crawling: z " + p.transform.position.z.ToString("0.0") + " (fence at -68), crouched " + p.Crouched);
            yield return Press(Key.C); yield return W(0.5f);
            // up the ladder of the middle tower and down again
            Ladder l0 = Ladder.All.OrderBy(b => Vector3.Distance(b.bottom.position, new Vector3(16f, 0f, 84f))).First();
            var w2 = GuardAI.All.OrderBy(g => Vector3.Distance(g.transform.position, l0.exit.position)).First(); if (w2.holdPosition) w2.KnockOut(Vector3.zero);
            Ladder l = Ladder.All.OrderBy(b => Vector3.Distance(b.bottom.position, new Vector3(16f, 0f, 84f))).First();
            Put(l.bottom.position - l.Facing * 0.5f, l.top.position + Vector3.down * 2f);
            yield return W(0.4f); log.AppendLine("prompt at ladder: " + hands.Prompt); yield return Shot("l6_ladder");
            yield return Press(Key.E); yield return W(1.3f); yield return Shot("l7_ladder_mid"); yield return W(5.2f);
            log.AppendLine("on the platform: height " + p.transform.position.y.ToString("0.00") + ", climbing " + p.GetComponent<PlayerClimb>().Active);
            yield return Shot("l8_button");
            Put(l.exit.position, l.exit.position - l.Facing * 3f + Vector3.up * 1.2f); yield return W(0.4f);
            log.AppendLine("prompt on top: " + hands.Prompt);
            yield return Press(Key.E); yield return W(7.2f);
            log.AppendLine("back on the ground: height " + p.transform.position.y.ToString("0.00") + ", climbing " + p.GetComponent<PlayerClimb>().Active);
        }

        IEnumerator Injection()
        {
            Put(new Vector3(23f, 0f, -9f), new Vector3(40f, 1.4f, -20f));
            p.Heal(35f - p.Health);
            yield return W(0.4f);
            float hp = p.Health; int n = hands.Injections;
            yield return Press(Key.LeftCtrl);
            float from = Time.time;
            foreach (var (name, at) in new[] { ("j0_ready", 0.24f), ("j1_in", 0.38f), ("j2_push", 0.53f), ("j3_out", 0.72f) }) { while (Time.time - from < at * 2.6f) yield return null; yield return Shot(name); }
            yield return W(1.2f);
            log.AppendLine("injections " + n + " -> " + hands.Injections + ", health " + hp + " -> " + p.Health);
            yield return Press(Key.LeftCtrl); yield return W(3f); yield return Press(Key.LeftCtrl); yield return W(0.3f);
            log.AppendLine("after a second one: injections " + hands.Injections + ", health " + p.Health);
        }

        IEnumerator Belt()
        {
            Put(new Vector3(24f, 0f, -4f), new Vector3(42f, 1.4f, -16f));
            guns.weapons[4].owned = true; guns.weapons[1].owned = true;
            guns.Equip(4); yield return W(2f);
            guns.Current.magazine = 0; guns.StartReload();
            float from = Time.time, len = guns.Current.reloadTime; int k = 0;
            foreach (float at in new[] { 0.09f, 0.17f, 0.24f, 0.31f, 0.37f, 0.44f, 0.53f, 0.60f, 0.68f, 0.76f, 0.79f, 0.88f }) { while (Time.time - from < at * len) yield return null; yield return Shot("b" + (k++).ToString("00")); }
            yield return W(1.6f);
            log.AppendLine("machine gun after reload " + guns.Current.magazine + " / " + guns.Current.reserve);
            guns.Equip(1); yield return W(2f);
            Buttons(false, true); yield return W(1.3f);
            yield return Click(true); yield return W(0.25f);
            log.AppendLine("sniper right after a shot: still in the scope " + guns.Scoped + ", busy " + guns.Busy);
            Buttons(false, false); yield return W(0.4f);
        }

        IEnumerator BloodTest()
        {
            var g = Freeze(GuardType.Rifleman, new Vector3(20f, 0f, -8.5f), 180f);
            Put(new Vector3(20f, 0f, -12.5f), new Vector3(20f, 1.2f, -8.5f));
            yield return W(0.6f);
            g.TakeHit(900f, BodyPart.Torso, Vector3.forward, g.BodyPosition); Fx.Blood(g.BodyPosition, Vector3.forward, 1.4f);
            yield return W(11f);
            yield return Shot("q0_far");
            Put(g.BodyPosition + new Vector3(-1.6f, -g.BodyPosition.y, -1.2f), g.BodyPosition); yield return W(0.4f); yield return Shot("q1_near");
        }

        /// Live guards: a body is found (no alarm), then the player is seen (a man runs, climbs, presses).
        Camera spectator;
        void Watch(Vector3 from, Vector3 at)
        {
            if (!spectator)
            {
                spectator = new GameObject("Spectator").AddComponent<Camera>();
                spectator.CopyFrom(p.cam);
                spectator.depth = 50; spectator.fieldOfView = 55f;
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(spectator).renderPostProcessing = true;
            }
            spectator.enabled = true;
            spectator.transform.position = from;
            spectator.transform.LookAt(at);
        }

        /// Guards thinking for themselves: hit from the dark, a fight with a squad, the search, the radio check.
        IEnumerator Minds()
        {
            log.AppendLine("cover spots " + (CoverMap.Instance ? CoverMap.Instance.spots.Length : -1) + ", minds " + string.Join(" ", GuardAI.All.GroupBy(g => g.mind.temper).Select(g => g.Key + " " + g.Count())));
            var pool = GuardAI.All.Where(g => !g.holdPosition && !g.seated && !g.asleep).ToList();
            GuardAI Wake(GuardType type, Vector3 at, Vector3 look)
            {
                var g = pool.First(x => x.type == type && !used.Contains(x)); used.Add(g);
                var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>();
                UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 4f, UnityEngine.AI.NavMesh.AllAreas);
                a.enabled = true; a.Warp(hit.position); a.isStopped = false;
                g.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(look - at, Vector3.up));
                g.waypoints = new[] { hit.position };
                g.paused = false;
                return g;
            }
            // 0. poses
            {
                var man = Wake(GuardType.Rifleman, new Vector3(-6f, 0f, 16f), new Vector3(-6f, 0f, 0f));
                man.paused = true; yield return W(0.3f);
                Put(new Vector3(-30f, 0f, -90f), Vector3.zero);
                Vector3 c = man.transform.position; man.body.aimPoint = c + new Vector3(0f, 1.2f, -20f);
                foreach (var (n, crouch, aim, reload, speed, v) in new[] { ("p0_aim", 0f, true, 0f, 0f, Vector3.zero), ("p1_crouch", 1f, true, 0f, 0f, Vector3.zero), ("p2_crouch_hidden", 1f, false, 0f, 0f, Vector3.zero), ("p3_reload_a", 1f, true, 0.3f, 0f, Vector3.zero), ("p4_reload_b", 0f, true, 0.6f, 0f, Vector3.zero), ("p5_side_right", 0f, true, 0f, 1.6f, new Vector3(-1.6f, 0f, 0f)), ("p6_side_left_run", 0f, true, 0f, 3.6f, new Vector3(3.6f, 0f, 0f)), ("p7_back", 0f, true, 0f, 1.6f, new Vector3(0f, 0f, 1.6f)), ("p8_crouch_walk", 1f, true, 0f, 1.4f, new Vector3(0f, 0f, -1.4f)) })
                {
                    man.body.crouch = crouch; man.body.aiming = aim; man.body.reload = reload; man.body.speed = speed; man.body.velocity = v;
                    Watch(c + new Vector3(-2.3f, 1.35f, -2.5f), c + Vector3.up * 0.85f);
                    yield return W(1.3f); yield return Shot(n);
                }
                man.body.reload = 0f;
                // one foot on a kerb
                man.body.crouch = 0f; man.body.speed = 0f; man.body.velocity = Vector3.zero;
                spectator.enabled = false; man.KnockOut(Vector3.zero); man.discovered = true;
            }
            // 1. shot from the dark
            Vector3 hide = new Vector3(-66f, 0f, -52f);
            Put(hide, new Vector3(-40f, 1f, -30f));
            yield return W(0.5f);
            var lone = Wake(GuardType.Rifleman, new Vector3(-42f, 0f, -30f), new Vector3(0f, 0f, -10f));
            yield return W(0.5f);
            int spotted = MissionManager.Instance.timesSpotted;
            Vector3 shot = (lone.transform.position - hide).normalized;
            lone.TakeHit(20f, BodyPart.Limb, shot, lone.BodyPosition);
            log.AppendLine("hit from the dark: " + lone.State + ", his guess is " + Vector3.Distance(lone.memory.position, hide).ToString("0.0") + " m off, real distance " + Vector3.Distance(lone.transform.position, hide).ToString("0") + " m, counted as spotted " + (MissionManager.Instance.timesSpotted - spotted));
            for (int i = 0; i < 5; i++) { yield return W(1f); log.AppendLine("   " + (i + 1) + " s " + lone.Doing + ", sees " + lone.Sees + ", crouched " + lone.body.Crouched.ToString("0.0")); if (i == 2) { Watch(lone.transform.position + new Vector3(3.5f, 1.8f, 3f), lone.transform.position + Vector3.up); yield return null; yield return Shot("y0_alone"); spectator.enabled = false; } }
            lone.KnockOut(Vector3.zero); lone.discovered = true;

            // 2. a squad
            var lamp = StealthLight.All.Where(l => l.source && l.source.type == LightType.Spot && l.transform.position.y < 9f).OrderBy(l => Vector3.Distance(l.transform.position, new Vector3(5f, 6f, -34f))).First().source.transform.position;
            Vector3 me = new Vector3(lamp.x + 1.5f, 0f, lamp.z); Ground(ref me);
            log.AppendLine("standing in the light at " + me);
            Put(me, new Vector3(10f, 1.2f, -10f));
            yield return W(0.4f);
            var squad = new[] { Wake(GuardType.Rifleman, me + new Vector3(0f, 0f, 24f), me), Wake(GuardType.Rifleman, me + new Vector3(5f, 0f, 25f), me), Wake(GuardType.Rifleman, me + new Vector3(-7f, 0f, 24f), me), Wake(GuardType.Shotgunner, me + new Vector3(-3f, 0f, 20f), me), Wake(GuardType.Heavy, me + new Vector3(3f, 0f, 28f), me) };
            foreach (var g in squad) log.AppendLine("   " + g.name + " " + g.mind.temper + " " + g.mind.skill);
            MissionManager.Absorbed = 0f;
            float from = Time.time; int k = 0; float nextLog = 0f, nextPic = 1.5f; bool hurt = false;
            var did = new System.Collections.Generic.HashSet<string>();
            var last = new System.Collections.Generic.Dictionary<GuardAI, Vector3>();
            while (Time.time - from < 26f)
            {
                float t = Time.time - from;
                foreach (var g in squad) did.Add(g.Doing);
                if (t > 12f && t < 12.2f) foreach (var g in squad) g.Scare(0.05f);
                if (k == 5 && !hurt) { hurt = true; squad[0].TakeHit(75f, BodyPart.Limb, (squad[0].transform.position - p.transform.position).normalized, squad[0].BodyPosition); log.AppendLine("   wounded " + squad[0].name + ": " + squad[0].Doing); }
                if (t > nextLog) { nextLog += 2f; log.AppendLine("   " + t.ToString("0") + " s: " + string.Join(" | ", squad.Select(g => g.Doing + " " + Vector3.Distance(g.transform.position, p.transform.position).ToString("0") + "m"))+ "   damage " + MissionManager.Absorbed.ToString("0")); }
                if (t > nextPic && k < 9)
                {
                    nextPic += 2.6f;
                    var g = squad.Where(x => x.Active).OrderByDescending(x => (x.InCover ? 2 : 0) + (x.duty == Duty.Flank ? 3 : 0) - k * 0.01f + UnityEngine.Random.value).First();
                    Vector3 to = (p.transform.position - g.transform.position).normalized, side = Vector3.Cross(Vector3.up, to);
                    Vector3 mid = g.transform.position + Vector3.up * 0.9f + to * 0.4f, best = mid; float room = 0f;
                    for (int a = 0; a < 12; a++)
                    {
                        Vector3 d = (Quaternion.Euler(0f, a * 30f, 0f) * side + Vector3.up * 0.25f).normalized;
                        float free = Physics.Raycast(mid, d, out var wall, 3.8f, Layers.World, QueryTriggerInteraction.Ignore) ? wall.distance - 0.3f : 3.8f;
                        if (free > room + 0.2f) { room = free; best = mid + d * free; }
                    }
                    Watch(best, mid);
                    yield return null; log.AppendLine("   y1_" + k + " " + g.name + " " + g.Doing); yield return Shot("y1_" + k++); spectator.enabled = false;
                }
                yield return null;
            }
            log.AppendLine("things they did: " + string.Join(", ", did.OrderBy(x => x)));
            log.AppendLine("damage in 26 s standing still in the open: " + MissionManager.Absorbed.ToString("0"));
            yield return Shot("y2_my_view");

            // 3. they lose sight of you
            Vector3 lastSeen = p.transform.position;
            Put(new Vector3(-96f, 0f, -100f), Vector3.zero);
            for (int i = 0; i < 12; i++) { yield return W(2f); if (i % 2 == 1) log.AppendLine("   lost " + (i + 1) * 2 + " s: " + string.Join(" | ", squad.Select(g => g.Doing + " " + Vector3.Distance(g.transform.position, lastSeen).ToString("0") + "m"))); }
            var spread = squad.Where(g => g.State == GuardState.Search).ToArray();
            if (spread.Length > 1) log.AppendLine("searching " + spread.Length + ", closest pair " + spread.Min(a => spread.Where(b => b != a).Min(b => Vector3.Distance(a.transform.position, b.transform.position))).ToString("0.0") + " m apart");
            Watch(lastSeen + new Vector3(-14f, 12f, -10f), lastSeen + new Vector3(4f, 0f, 8f)); yield return null; yield return Shot("y3_search"); spectator.enabled = false;

            // 4. a man who does not answer
            var gone = squad[1]; gone.KnockOut(Vector3.zero);
            foreach (var g in squad) if (g != gone) g.KnockOut(Vector3.zero);
            foreach (var g in squad) if (g != gone) g.missed = g.discovered = true;
            var friend = Wake(GuardType.Rifleman, gone.waypoints[0] + new Vector3(18f, 0f, 14f), gone.waypoints[0] + new Vector3(40f, 0f, 30f));
            gone.outAt = Time.time - 1000f;
            yield return W(6f);
            log.AppendLine("radio check: missed " + gone.missed + ", friend " + friend.State + ", wary " + friend.Wary);
            Destroy(spectator.gameObject);
        }

        IEnumerator Alarm()
        {
            var sys = AlarmSystem.Instance;
            var finder = GuardAI.All.First(g => g.name.Contains("crossroads"));
            var victim = Instantiate(sys.guardPrefabs[0], finder.transform.position + finder.transform.forward * 4f, Quaternion.identity);
            victim.holdPosition = true;
            Put(new Vector3(-150f, 0f, -100f), Vector3.zero);
            yield return W(0.5f);
            victim.Kill(Vector3.zero, true, true);
            yield return W(14f);
            log.AppendLine("body found " + victim.discovered + ", finder " + finder.State + ", alarm " + sys.Active + ", runner " + (sys.Runner ? sys.Runner.name : "none"));

            // seen from the ground, with the middle tower's man already gone
            var mid = AlarmButton.Buttons.OrderBy(b => Vector3.Distance(b.transform.position, new Vector3(6f, 0f, 60f))).First();
            var spotter = GuardAI.All.First(g => g.name.Contains("fuel depot") || g.name.Contains("north road"));
            Vector3 stand = new Vector3(6f, 0f, 60f);
            Put(stand, spotter.transform.position + Vector3.up);
            spotter.TakeHit(1f, BodyPart.Limb, Vector3.forward, spotter.BodyPosition);
            float from = Time.time; GuardState last = GuardState.Out; int shot = 0; bool climbing = false, reach = false;
            while (Time.time - from < 75f && !sys.Active)
            {
                var r = sys.Runner;
                if (r && r.State != last) { last = r.State; log.AppendLine((Time.time - from).ToString("0.0") + " s  runner " + r.name + " " + r.State + ", " + Vector3.Distance(r.transform.position, mid.stand.position).ToString("0") + " m from the middle tower"); }
                if (r && r.State == GuardState.Runner)
                {
                    if (shot == 0 && Time.time - from > 4f) { shot = 1; Put(r.transform.position - r.transform.forward * 6f + Vector3.up * 0.1f, r.transform.position + Vector3.up); yield return null; yield return Shot("a0_runner"); }
                    if (!climbing && r.body.climb > 1.5f) { climbing = true; log.AppendLine((Time.time - from).ToString("0.0") + " s  climbing"); Put(new Vector3(r.transform.position.x + 4f, 0f, r.transform.position.z + 4f), r.transform.position + Vector3.up * 1.4f); yield return null; yield return null; yield return Shot("a1_climb"); }
                    if (!reach && r.body.reaching) { reach = true; log.AppendLine((Time.time - from).ToString("0.0") + " s  pressing"); }
                }
                yield return null;
            }
            log.AppendLine((Time.time - from).ToString("0.0") + " s  alarm " + sys.Active);
            int before = GuardAI.All.Count;
            Put(new Vector3(-9f, 0f, 75f), new Vector3(-15.5f, 1.4f, 86f));
            for (int i = 0; i < 9; i++)
            {
                yield return W(1.25f);
                if (i >= 3) yield return Shot("a2_force" + i);
            }
            var force = GuardAI.All.Where(g => g.name == "Reaction force").ToArray();
            log.AppendLine("guards " + before + " -> " + GuardAI.All.Count + ", force: " + string.Join("  ", force.Select(g => g.State + " " + g.transform.position.ToString("0"))));
            yield return W(8f);
            log.AppendLine("later: " + string.Join("  ", force.Select(g => g.State + " " + g.transform.position.ToString("0"))) + "   shutter closed " + (sys.shutter.localScale.y > 0.99f));
        }

        /// Walks and runs a guard in a straight line and measures whether the body slips or jumps.
        IEnumerator Walk()
        {
            var g = Freeze(GuardType.Rifleman, Stage, 90f);
            Transform hips = g.body.Head.root == null ? null : g.body.bones[0].transform;
            Transform foot = g.GetComponentsInChildren<Transform>().First(x => x.name.EndsWith("L Foot"));
            foreach (float speed in new[] { 1.4f, 4.4f })
            {
                g.transform.position = Stage + new Vector3(-6f, 0f, 6f);
                Put(Stage + new Vector3(0f, 0f, -1f), Stage + new Vector3(0f, 1f, 6f));
                g.body.speed = speed;
                float t = 0f, min = 99f, max = -99f, jump = 0f, slip = 0f, last = 0f; int planted = 0; Vector3 lastFoot = foot.position; float low = 99f; bool first = true; int shot = 0; var steps = new System.Collections.Generic.List<Vector2>();
                while (t < (speed < 2f ? 7f : 2.6f))
                {
                    yield return new WaitForEndOfFrame();
                    float dt = Time.deltaTime; t += dt;
                    float local = g.transform.InverseTransformPoint(hips.position).z;
                    if (t > 1f)
                    {
                        min = Mathf.Min(min, local); max = Mathf.Max(max, local);
                        if (!first) jump = Mathf.Max(jump, Mathf.Abs(local - last));
                        low = Mathf.Min(low, foot.position.y);
                        if (!first) steps.Add(new Vector2(foot.position.y, (foot.position.x - lastFoot.x) / dt));
                        first = false;
                        if (shot < 0 && t > 1.5f + shot * 0.22f) { yield return Shot("n_" + (speed < 2f ? "walk" : "run") + shot++); }
                    }
                    last = local; lastFoot = foot.position;
                    g.transform.position += g.transform.forward * speed * Time.deltaTime;
                }
                foreach (var s in steps) if (s.x < low + 0.015f) { slip += s.y; planted++; }
                log.AppendLine($"speed {speed}: samples {steps.Count}/{planted} hips drift {(max - min) * 100f:0.0} cm, biggest jump in a frame {jump * 100f:0.0} cm, planted foot slides {(planted > 0 ? slip / planted : -1f):0.00} m/s");
            }
            g.body.speed = 0f;
        }

        /// Tagged guards behind other guards and behind walls.
        IEnumerator Tags()
        {
            var line = new[] { GuardType.Rifleman, GuardType.Shotgunner, GuardType.Officer }.Select((type, i) => Freeze(type, Stage + new Vector3(i * 0.25f, 0f, 3f + i * 1.6f), 180f)).ToArray();
            foreach (var g in GuardAI.All) g.Tag();
            Put(Stage, Stage + new Vector3(0f, 1.2f, 4f));
            yield return W(0.8f); yield return Shot("x0_line");
            Put(new Vector3(-24f, 0f, 30f), new Vector3(-24f, 1.4f, 45f));
            yield return W(0.8f); yield return Shot("x1_mess_hall");
            Put(new Vector3(-54f, 0f, 30f), new Vector3(-54f, 1.4f, 45f));
            yield return W(0.8f); yield return Shot("x2_barracks");
        }

        static void Ground(ref Vector3 v)
        {
            if (Physics.Raycast(v + Vector3.up * (v.z < -70f ? 30f : 0.7f), Vector3.down, out RaycastHit hit, 40f, Layers.World, QueryTriggerInteraction.Ignore)) v.y = hit.point.y;
        }

        /// Guards live: patrols, noises, supplies, then all objectives and the way out.
        /// Like a real player: on fire, she beats the flames out.
        IEnumerator BeatFlames() { var burn = FindAnyObjectByType<PlayerBurn>(); while (burn) { if (PlayerBurn.Burning) burn.Beat(); yield return new WaitForSeconds(0.14f); } }

        IEnumerator Mission()
        {
            StartCoroutine(BeatFlames());
            var m = MissionManager.Instance;
            var from = GuardAI.All.ToDictionary(g => g, g => g.transform.position);
            for (int i = 0; i < 4; i++)
            {
                yield return W(5f);
                log.AppendLine("after " + (i + 1) * 5 + " s: " + string.Join(", ", GuardAI.All.GroupBy(g => g.State).Select(s => s.Key + " " + s.Count())) + "   spotted " + m.timesSpotted);
            }
            var walkers = GuardAI.All.Where(g => g.waypoints != null && g.waypoints.Length > 1).ToArray();
            log.AppendLine("patrolling " + walkers.Length + ", moved " + walkers.Count(g => Vector3.Distance(from[g], g.transform.position) > 2f) + "   stuck: " + string.Join(", ", walkers.Where(g => Vector3.Distance(from[g], g.transform.position) < 0.5f).Select(g => g.name + " " + g.transform.position)));

            foreach (var (metres, radius, what) in new[] { (3f, 7f, "a step 3 m away"), (5f, 7f, "a step 5 m away"), (12f, 17f, "a whistle 12 m away"), (9f, 7f, "a step 9 m away") })
            {
                int heard = 0, asked = 0, behindWall = 0;
                foreach (var ear in walkers.Where(g => g.State == GuardState.Patrol).Take(8).ToArray())
                {
                    if (ear.State != GuardState.Patrol) continue; // a neighbour's noise reached him already
                    Vector3 at = ear.transform.position + ear.transform.right * metres;
                    bool wall = Physics.Linecast(at + Vector3.up, ear.eye.position, Layers.World, QueryTriggerInteraction.Ignore);
                    asked++;
                    ear.Hear(at, radius);
                    if (ear.State != GuardState.Patrol) heard++; else if (wall) behindWall++;
                }
                log.AppendLine($"{what}: {heard} of {asked} guards noticed, {behindWall} had a wall in between");
                yield return W(18f);
            }

            foreach (var s in FindObjectsByType<SupplyPickup>().Take(6))
            {
                guns.Current.reserve = 0;
                p.Heal(50f - p.Health);
                float hp = p.Health; int kind = guns.Current.reserve;
                yield return Reach(s);
                log.AppendLine("supply " + s.name + " (" + s.prompt + "): reserve " + kind + " -> " + guns.Current.reserve + ", health " + hp + " -> " + p.Health);
            }

            foreach (var job in new[] { HackJob.Tracker, HackJob.Alarm }) { yield return Hack(job, null); yield return W(3f); yield return OffPc(); log.AppendLine("computer " + job + ": works " + !FindObjectsByType<CctvComputer>().First(c => c.desk && c.job == job).Available + "   alarm dead " + AlarmSystem.Instance.Offline + ", guards marked " + GuardAI.All.Count(g => g.Tagged)); }
            yield return Hack();
            foreach (var id in new[] { ObjectiveId.Intel, ObjectiveId.Charge })
            {
                if (id == ObjectiveId.Intel)
                {
                    yield return StealCodes();
                    if (m.objectives.First(x => x.id == id).done) continue;
                    log.AppendLine("a guard shot me off the computer: everyone near is stopped and I try again. State " + m.State + ", health " + p.Health + ", guards near: " + string.Join(", ", GuardAI.All.Where(g => !g.IsOut && Vector3.Distance(g.transform.position, p.transform.position) < 30f).Select(g => g.name + " " + g.State))); // also shows that you can try twice
                    foreach (var g in GuardAI.All) if (Vector3.Distance(g.transform.position, p.transform.position) < 80f) g.paused = true;
                    yield return W(3f); yield return StealCodes(); continue;
                }
                var o = FindObjectsByType<ObjectiveInteractable>().First(x => x.objective == id);
                yield return Reach(o);
                if (id == ObjectiveId.Charge) yield return EnterCode();
                log.AppendLine(id + " done " + m.objectives.First(x => x.id == id).done);
                yield return Shot("m_" + id);
            }
            var charge = FindObjectsByType<ObjectiveInteractable>().First(x => x.objective == ObjectiveId.Charge);
            Vector3 away = new Vector3(-24f, 0f, 20f); Ground(ref away);
            Put(away, charge.transform.position + Vector3.up * 1.5f);
            yield return W(charge.fuse + 0.6f); yield return Shot("m_fuel_blast");
            yield return W(4f); yield return Shot("m_fuel_fire");
            log.AppendLine("ready with the first base only: " + m.ReadyToExtract);
            yield return SafeTest(); yield return RadarTest(); yield return LauncherTest();
            log.AppendLine("ready to leave " + m.ReadyToExtract);
            Vector3 exit = m.objectives.First(x => x.id == ObjectiveId.Extract).marker.position;
            Vector3 near = exit + new Vector3(-20f, 0f, 9f); near.y = Physics.Raycast(near + Vector3.up * 40f, Vector3.down, out RaycastHit floor, 90f, Layers.World) ? floor.point.y : 0f; Put(near, exit + Vector3.up * 9f);
            float w0 = Time.time; while (!ExtractionHeli.Instance.Ready && Time.time - w0 < 30f) { if ((int)((Time.time - w0) / 4f) != (int)((Time.time - w0 - Time.deltaTime) / 4f)) { p.Face(Quaternion.LookRotation(ExtractionHeli.Instance.body.position - p.HeadPosition).eulerAngles.y, Mathf.DeltaAngle(0f, Quaternion.LookRotation(ExtractionHeli.Instance.body.position - p.HeadPosition).eulerAngles.x)); yield return Shot("m_heli" + (int)((Time.time - w0) / 4f)); } yield return null; }
            log.AppendLine("helicopter on the ground after " + (Time.time - w0).ToString("0") + " s"); var door = FindAnyObjectByType<HeliDoor>(); Put(exit, door.transform.position); yield return W(0.7f); yield return Shot("m_door"); log.AppendLine("prompt " + hands.Prompt); yield return Press(Key.E); yield return new WaitForSecondsRealtime(1.5f); log.AppendLine("then " + m.State); yield return new WaitForSecondsRealtime(3f); yield return Shot("m_leave"); yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.5f); yield return Shot("m_won");
            log.AppendLine("state " + m.State + "   rating " + m.Rating + "   spotted " + m.timesSpotted + "   alarms " + AlarmSystem.Instance.TimesRaised);
        }

        /// Stands somewhere sensible next to a thing and holds E.
        IEnumerator Reach(Interactable i)
        {
            Vector3 at = i.transform.position;
            for (int k = 0; k < 8; k++)
            {
                Vector3 spot = at + Quaternion.Euler(0f, k * 45f, 0f) * -i.transform.forward * 1.1f;
                Ground(ref spot);
                Put(spot, at);
                yield return W(0.15f);
                if (hands.Prompt.Contains(i.prompt)) break;
            }
            if (!hands.Prompt.Contains(i.prompt)) log.AppendLine("   no prompt for " + i.name + " at " + at + " (saw '" + hands.Prompt + "')");
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.E));
            yield return W(i.holdTime + 0.5f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return W(0.2f);
        }

        /// Frame rate from a few places, and what each part of the picture costs.
        IEnumerator WeatherPictures()
        {
            var mirror = FindAnyObjectByType<PlanarReflection>();
            Vector4[] near = mirror.puddles.OrderBy(q => (new Vector2(q.x, q.z) - new Vector2(22f, -4f)).sqrMagnitude).Take(3).Concat(mirror.puddles.OrderBy(q => (new Vector2(q.x, q.z) - new Vector2(0f, 74f)).sqrMagnitude).Take(2)).ToArray();
            for (int i = 0; i < near.Length; i++)
            {
                var q = near[i];
                Vector3 at = new Vector3(q.x, 0f, q.z);
                Put(at + Quaternion.Euler(0f, 65f * i, 0f) * Vector3.back * (q.w + 1.6f), at + Quaternion.Euler(0f, 65f * i, 0f) * Vector3.forward * 1.5f + Vector3.up * 0.1f);
                yield return W(0.9f);
                yield return Shot("r" + i + "_puddle");
            }
            {
                var rt = Shader.GetGlobalTexture("_MirrorTex") as RenderTexture;
                log.AppendLine("mirror " + (rt ? rt.width + "x" + rt.height + " " + rt.format : "none") + " on " + Shader.GetGlobalFloat("_MirrorOn"));
                if (rt)
                {
                    var old = RenderTexture.active; RenderTexture.active = rt;
                    var t2 = new Texture2D(rt.width, rt.height, TextureFormat.RGBAFloat, false); t2.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t2.Apply(); RenderTexture.active = old;
                    var c = t2.GetPixels(); log.AppendLine("mirror brightness max " + c.Max(k => k.maxColorComponent) + " mean " + c.Average(k => k.g));
                    var t3 = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t3.SetPixels(c.Select(k => new Color(Mathf.Pow(k.r, 0.4f), Mathf.Pow(k.g, 0.4f), Mathf.Pow(k.b, 0.4f))).ToArray()); t3.Apply();
                    File.WriteAllBytes(Dir + "mirror.jpg", t3.EncodeToJPG(90));
                }
                var mc = GameObject.Find("Mirror camera").GetComponent<Camera>(); log.AppendLine("mirror cam " + mc.enabled + " " + mc.transform.position + " " + mc.transform.forward + " up " + mc.transform.up);
            }
            Put(new Vector3(-8f, 0f, -14f), new Vector3(-6f, 4f, -34f)); yield return W(1f); yield return Shot("r5_fog_lamp");
            Put(new Vector3(-20f, 0f, 62f), new Vector3(-40f, 3f, 72f)); yield return W(1f); yield return Shot("r6_fog_road");
            Put(new Vector3(48f, 0f, -47f), new Vector3(36f, 2f, -40f)); yield return W(1.5f); yield return Shot("r7_from_inside");
            foreach (var g in GuardAI.All) if (g.transform.position.y < 0.5f && StealthLight.LevelAt(g.transform.position + Vector3.up * 1.6f) > 0.6f) { Transform t = g.transform; Put(t.position + t.forward * 1.1f + t.right * 0.3f, t.position + Vector3.up * 1.62f); yield return W(0.8f); yield return Shot("r8_face"); break; }
        }
        IEnumerator AkReload()
        {
            Put(new Vector3(24f, 0f, -4f), new Vector3(42f, 1.4f, -16f));
            guns.weapons[2].owned = true;
            guns.Equip(2); yield return W(1.8f);
            guns.Current.magazine = 0; guns.StartReload();
            float from = Time.time, len = guns.Current.reloadTime; int k = 0;
            foreach (float at in new[] { 0.06f, 0.14f, 0.24f, 0.31f, 0.345f, 0.40f, 0.48f, 0.54f, 0.60f, 0.70f, 0.785f, 0.90f }) { while (Time.time - from < at * len) yield return null; yield return Shot("k" + (k++).ToString("00")); }
            yield return W(1.2f);
            log.AppendLine("AK after reload " + guns.Current.magazine + " / " + guns.Current.reserve);
        }
        IEnumerator Surgery()
        {
            Put(new Vector3(23f, 0f, -9f), new Vector3(40f, 1.4f, -20f));
            while (hands.Injections > 0) { p.Heal(20f - p.Health); yield return Press(Key.LeftCtrl); yield return W(3f); }
            p.Heal(25f - p.Health); yield return W(0.3f);
            float hp = p.Health;
            yield return Press(Key.LeftCtrl);
            float from = Time.time; int k = 0;
            foreach (float at in new[] { 0.10f, 0.17f, 0.25f, 0.36f, 0.45f, 0.485f, 0.525f, 0.63f, 0.69f, 0.76f, 0.84f, 0.91f }) { while (Time.time - from < at * 9.5f) yield return null; yield return Shot("m" + (k++).ToString("00")); }
            yield return W(1.6f);
            log.AppendLine("surgery: health " + hp + " -> " + p.Health);
        }
        IEnumerator Shells()
        {
            Put(new Vector3(24f, 0f, -4f), new Vector3(42f, 1.4f, -16f));
            guns.weapons[3].owned = true;
            guns.Equip(3); yield return W(1.8f);
            guns.Current.magazine = 1; guns.StartReload(); yield return W(0.62f);
            float from = Time.time; int k = 0;
            foreach (float at in new[] { 0.20f, 0.34f, 0.44f, 0.52f, 0.60f, 0.85f }) { while (Time.time - from < at * 0.62f) yield return null; yield return Shot("h" + k++); }
            yield return W(4.5f);
            log.AppendLine("shotgun after reload " + guns.Current.magazine + " / " + guns.Current.reserve + ", pellets " + guns.Current.pellets);
        }
        IEnumerator Hack()
        {
            var pc = FindObjectsByType<CctvComputer>().First(c => c.alarmToo);
            Vector3 seat = pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f));
            Put(seat, pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f)));
            yield return W(0.6f);
            yield return Shot("c00_desk");
            log.AppendLine("prompt: " + hands.Prompt);
            yield return Press(Key.E);
            if (!CctvComputer.Current) pc.Use(p);
            float from = Time.time; int k = 1;
            foreach (float at in new[] { 1.1f, 1.45f, 2.25f, 2.75f, 3.25f, 4.2f, 5.0f }) { while (Time.time - from < at) yield return null; yield return Shot("c" + (k++).ToString("00") + "_cable"); }
            float wait = Time.time + 4f; while (!HackScreen.Open && Time.time < wait) yield return null;
            var ui = pc.GetComponentInChildren<HackScreen>();
            log.AppendLine("code open " + HackScreen.Open + ", lines " + ui.Puzzle.lines.Count);
            yield return W(0.5f); yield return Shot("c10_code");
            ui.PickLine(ui.Puzzle.lines.Count - 1); yield return W(0.3f);
            for (int g = 0; g < 3; g++)
            {
                ui.PickLine(ui.Puzzle.LineOf(g)); yield return W(0.4f);
                if (g == 0) { ui.PickOption(1 - ui.Puzzle.goals[0].right); yield return W(0.3f); }
                yield return Shot("c11_option" + g);
                ui.PickOption(ui.Puzzle.goals[g].right); yield return W(0.4f);
            }
            yield return Shot("c12_done");
            wait = Time.time + 5f; while (!ui.Live && Time.time < wait) yield return null;
            log.AppendLine("live " + ui.Live + ", hacked " + AlarmSystem.Instance.CamerasHacked + ", alarm off " + AlarmSystem.Instance.Offline + ", objective " + MissionManager.Instance.objectives[0].done + ", cameras " + SecurityCamera.All.Count);
            foreach (var g in GuardAI.All) { g.paused = false; }
            yield return W(1.2f);
            for (int i = 0; i < SecurityCamera.All.Count; i++) { ui.Show(i); yield return W(1.1f); yield return Shot("d" + i.ToString("00") + "_cam"); if (i == 0) { ui.Turn(30f, 8f); yield return W(0.5f); yield return Shot("d00_turned"); } }
            log.AppendLine("fps on the cameras " + (1f / Time.smoothDeltaTime).ToString("0"));
            yield return Press(Key.E); yield return W(1.2f);
            yield return OffPc(); log.AppendLine("left: session " + (CctvComputer.Current ? "still open" : "closed") + ", cam local " + p.cam.transform.localPosition + ", mask back " + (p.cam.cullingMask != 0));
            yield return Shot("c13_back");
            float mood = SecurityCamera.All.Max(c => c.Awareness);
            log.AppendLine("prompt now: " + hands.Prompt + ", camera awareness " + mood);
        }
        IEnumerator Lasers()
        {
            Put(new Vector3(24f, 0f, -4f), new Vector3(36f, 1.2f, -14f));
            for (int i = 0; i < 6; i++) guns.weapons[i].owned = true;
            GameSettings.Laser = true;
            foreach (var (gun, colour) in new[] { (0, 0), (2, 1), (5, 2), (3, 3), (4, 4), (1, 0) })
            {
                GameSettings.LaserColour = colour; GameSettings.Apply();
                guns.Equip(gun); yield return W(2f);
                yield return Shot("l" + gun + "_hip");
                Buttons(false, true); yield return W(0.9f); yield return Shot("l" + gun + "_aim"); Buttons(false, false); yield return W(0.4f);
                log.AppendLine(guns.Current.name + " laser " + (guns.Current.model.laser != null));
            }
            GameSettings.LaserColour = 0;
        }
        IEnumerator Menu()
        {
            MissionManager.Instance.PauseNow();
            yield return new WaitForSecondsRealtime(0.5f); yield return Shot("n0_menu");
            var menu = FindAnyObjectByType<PauseMenu>();
            menu.Change(3, 1); menu.Change(3, 1); yield return new WaitForSecondsRealtime(0.2f); yield return Shot("n1_menu_colour");
            log.AppendLine("menu shown " + menu.Shown + ", laser colour now " + GameSettings.LaserColours[GameSettings.LaserColour].name);
            menu.Change(3, -1); menu.Change(3, -1);
            MissionManager.Instance.Resume(); yield return W(0.3f);
            log.AppendLine("resumed " + MissionManager.Playing + ", menu " + menu.Shown);
        }
        IEnumerator Speed()
        {
            log.AppendLine(SystemInfo.graphicsDeviceName + "  " + SystemInfo.graphicsDeviceType + "  " + SystemInfo.processorType + "  " + Screen.width + "x" + Screen.height + "  vsync " + QualitySettings.vSyncCount + "  focused " + Application.isFocused);
            yield return Measure("start", new Vector3(-74f, 0f, -124f), new Vector3(-50f, 4f, -70f));
            yield return Measure("road", new Vector3(5f, 0f, -108f), new Vector3(0f, 3f, -60f));
            yield return Measure("yard", new Vector3(-30f, 0f, -2f), new Vector3(10f, 1.5f, 4f));
            var grass = FindAnyObjectByType<GrassField>(); grass.enabled = false;
            yield return Measure("yard, no grass", null, null); grass.enabled = true;
            var sun = RenderSettings.sun; sun.shadows = LightShadows.None;
            yield return Measure("yard, no moon shadows", null, null); sun.shadows = LightShadows.Soft;
            var lamps = FindObjectsByType<Light>().Where(l => l != sun && l.enabled).ToArray();
            foreach (var l in lamps) l.enabled = false;
            yield return Measure("yard, no lamps (" + lamps.Length + ")", null, null); foreach (var l in lamps) l.enabled = true;
            p.weaponCamera.enabled = false; var hud = FindAnyObjectByType<Hud>(); hud.gameObject.SetActive(false);
            yield return Measure("yard, no gun or hud", null, null); hud.gameObject.SetActive(true);
            foreach (var g in GuardAI.All.ToArray()) g.gameObject.SetActive(false);
            yield return Measure("yard, no guards", null, null);
            foreach (var g in Resources.FindObjectsOfTypeAll<GuardAI>()) if (g.gameObject.scene.IsValid()) g.gameObject.SetActive(true);
            yield return Measure("yard again", null, null);
            VolumetricFogFeature.Strength = 0f; yield return Measure("yard, thin fog", null, null); VolumetricFogFeature.Strength = 1f;
            var extra = FindObjectsByType<AlarmButton>().Select(b => b.transform.parent.parent.gameObject).Concat(SentryGun.All.Select(s => s.gameObject)).ToArray(); foreach (var o in extra) o.SetActive(false);
            yield return Measure("yard, no alarm towers or sentries", null, null);
            var doors = FindObjectsByType<SlidingDoor>().Select(d => d.gameObject).ToArray(); foreach (var o in doors) o.SetActive(false);
            yield return Measure("yard, no doors either", null, null); foreach (var o in extra.Concat(doors)) o.SetActive(true);
            var day = DayCycle.Instance; day.enabled = false; yield return Measure("yard, clock stopped", null, null); day.enabled = true;
            var mirror = FindAnyObjectByType<PlanarReflection>(); if (mirror) { mirror.enabled = false; yield return Measure("yard, no reflections", null, null); mirror.enabled = true; }
            day.shift += 10f; yield return W(12f); yield return Measure("yard at noon", null, null);
        }

        /// Sits down at a computer and changes the three lines.
        IEnumerator Hack(HackJob job, string shot)
        {
            var pc = FindObjectsByType<CctvComputer>().First(c => c.job == job);
            Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(0.7f);
            log.AppendLine("prompt: " + hands.Prompt); yield return Press(Key.E); if (!CctvComputer.Current) pc.Use(p);
            float wait = Time.time + 9f; while (!HackScreen.Open && Time.time < wait) yield return null;
            var ui = pc.GetComponentInChildren<HackScreen>(); yield return W(0.5f); if (shot != null) yield return Shot(shot + "_code");
            for (int g = 0; g < 3; g++) { ui.PickLine(ui.Puzzle.LineOf(g)); yield return W(0.2f); ui.PickOption(ui.Puzzle.goals[g].right); yield return W(0.2f); }
            log.AppendLine(ui.Puzzle.file + " solved " + ui.Puzzle.Finished + ", lines " + ui.Puzzle.lines.Count);
        }

        /// Cable out, phone away, back on her feet.
        IEnumerator OffPc() { float t = Time.time; while (CctvComputer.Current && Time.time - t < 7f) yield return null; }

        IEnumerator StealCodes()
        {
            yield return Hack(HackJob.Codes, "h0");
            var pc = FindObjectsByType<CctvComputer>().First(c => c.job == HackJob.Codes); var ui = pc.GetComponentInChildren<HackScreen>();
            float wait = Time.time + 6f; while (!ui.Sending && Time.time < wait) yield return null; yield return W(2.2f); yield return Shot("h1_codes");
            ui.SendNow(); yield return W(1.6f); yield return Shot("h2_sending"); yield return W(2.2f); yield return Shot("h3_sent"); yield return W(1f); yield return OffPc();
            log.AppendLine("Intel done " + MissionManager.Instance.objectives.First(x => x.id == ObjectiveId.Intel).done + ", left the computer " + !CctvComputer.Current + ", state " + MissionManager.Instance.State + ", health " + p.Health);
        }

        IEnumerator EnterCode()
        {
            float wait = Time.time + 2f; while (!BombScreen.Open && Time.time < wait) yield return null;
            log.AppendLine("bomb panel open " + BombScreen.Open);
            var b = BombScreen.Instance; yield return W(0.3f);
            yield return Shot("B0_panel");
            foreach (char c in "000000") b.Press(c.ToString()); b.Activate(); yield return W(0.2f); yield return Shot("B1_wrong");
            log.AppendLine("wrong code refused " + BombScreen.Open);
            foreach (char c in b.Code) { b.Press(c.ToString()); yield return W(0.08f); } yield return Shot("B2_typed");
            b.Activate(); yield return W(0.3f); yield return Shot("B3_armed"); yield return W(0.8f);
            log.AppendLine("armed, panel closed " + !BombScreen.Open);
        }

        IEnumerator Bomb()
        {
            var o = FindObjectsByType<ObjectiveInteractable>().First(x => x.objective == ObjectiveId.Charge);
            yield return Reach(o); yield return EnterCode();
            log.AppendLine("charge objective " + MissionManager.Instance.objectives.First(x => x.id == ObjectiveId.Charge).done + ", block on the pump " + o.charge.activeSelf);
            yield return Shot("B4_after");
        }

        IEnumerator Doors()
        {
            foreach (var g in GuardAI.All) g.paused = true;
            var d = Interactable.All.OfType<SlidingDoor>().ToArray();
            log.AppendLine("sliding doors " + d.Length + ", windows to climb " + WindowOpening.All.Count);
            int blocked = 0; string names = "";
            foreach (var w in WindowOpening.All) foreach (float s in new[] { 1f, -1f }) if (!w.Landing(0f, s, out _, out _)) { blocked++; names += w.transform.parent.name + " " + w.transform.localPosition.ToString("0") + (s > 0 ? " out" : " in") + ", "; }
            log.AppendLine("windows with something in the way: " + blocked + "  " + names);
            var door = d.OrderBy(x => Vector3.Distance(x.transform.position, new Vector3(-54f, 1f, 41f))).First();
            Vector3 o = door.transform.position; o.y = 0f; Vector3 b = door.GetComponentInParent<Transform>().root.position;
            foreach (var (from, name) in new[] { (new Vector3(-54f, 0f, 36.5f), "out"), (new Vector3(-54f, 0f, 43.5f), "in") })
            {
                Put(from, door.transform.position); yield return W(0.8f); yield return Shot("W0_door_" + name);
                Put(Vector3.Lerp(from, new Vector3(-54f, 0f, 41f), 0.55f), door.transform.position); yield return W(0.4f);
                log.AppendLine("prompt " + hands.Prompt + ", through the door blocked " + Physics.Linecast(new Vector3(-54f, 1.2f, 39.5f), new Vector3(-54f, 1.2f, 43f), Layers.World));
                yield return Press(Key.E); yield return W(0.25f); yield return Shot("W1_half_" + name); yield return W(0.6f); yield return Shot("W2_open_" + name);
                log.AppendLine("open " + door.Open + ", blocked " + Physics.Linecast(new Vector3(-54f, 1.2f, 39.5f), new Vector3(-54f, 1.2f, 43f), Layers.World));
                door.Set(false); yield return W(0.8f);
            }
            // a guard walks up to it
            var walker = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.holdPosition && !x.seated && !x.asleep);
            walker.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(new Vector3(-54f, 0f, 34f)); walker.waypoints = new[] { new Vector3(-54f, 0f, 46f) }; walker.waitAtPoint = 1f; walker.CheckOn(new Vector3(-54f, 0f, 46f)); walker.paused = false; walker.CheckOn(new Vector3(-54f, 0f, 46f)); walker.paused = false;
            Put(new Vector3(-74f, 0f, -124f), Vector3.zero); walker.CheckOn(new Vector3(-54f, 0f, 46f));
            bool opened = false; for (int i = 0; i < 90; i++) { yield return W(0.1f); if (door.Open && !opened) { opened = true; } if (opened && !door.Open) break; }
            log.AppendLine("guard opened it " + opened + ", inside now " + walker.transform.position + ", shut behind him " + !door.Open);
            walker.paused = true;
            // through a window, in and out
            var win = WindowOpening.All.Where(x => x.Landing(0f, 1f, out _, out _) && x.Landing(0f, -1f, out _, out _)).OrderBy(x => Vector3.Distance(x.transform.position, new Vector3(-55f, 0f, -46f))).First();
            Vector3 c = win.transform.position, f = win.transform.forward; if (Physics.Raycast(c + f * 1.5f + Vector3.up, Vector3.up, 8f, Layers.World)) f = -f;
            foreach (float s in new[] { 1f, -1f })
            {
                Put(c + f * s * 1.0f, c - f * s * 3f + Vector3.up * 1.5f); yield return W(0.8f); log.AppendLine("window prompt: " + hands.Prompt); yield return Shot("W4_window" + s);
                yield return Press(Key.E); for (int i = 0; i < 5; i++) { yield return W(0.2f); yield return Shot("W5_through" + s + "_" + i); }
                yield return W(0.8f); log.AppendLine("now on the other side " + (Vector3.Dot(p.transform.position - c, f) * s < 0f) + " " + p.transform.position + ", climbing " + p.GetComponent<PlayerClimb>().Active); yield return Shot("W6_after" + s);
            }
            // roofs
            int r = 0;
            foreach (var l in Ladder.All.Where(x => x.top.position.y < 6f).ToArray())
            {
                Put(l.bottom.position - l.Facing * 5f + Vector3.Cross(Vector3.up, l.Facing) * 4f, l.bottom.position + Vector3.up * 2.4f); yield return W(1f); yield return Shot("R" + r + "0_house");
                Put(l.bottom.position, l.exit.position); yield return W(0.4f); log.AppendLine("ladder prompt: " + hands.Prompt); yield return Press(Key.E); yield return W(1.3f); yield return Shot("R" + r + "1_climb"); yield return W(3f);
                log.AppendLine("on the roof " + p.transform.position); yield return Shot("R" + r + "2_roof"); r++;
            }
            foreach (var g in GuardAI.All) g.paused = false;
        }

        IEnumerator Sentries()
        {
            foreach (var g in GuardAI.All) g.paused = true;
            log.AppendLine("sentry guns: " + string.Join("  ", SentryGun.All.Select(s => s.name.Substring(12) + " " + s.transform.position.ToString("0"))));
            var one = SentryGun.All[0]; Vector3 f = one.transform.forward;
            DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; guns.Equip(0); Put(one.transform.position + f * 2.2f + one.transform.right * 1.2f, one.transform.position + Vector3.up * 1.1f); yield return W(1.5f); yield return Shot("S00_day"); DayCycle.Instance.shift += 2f - DayCycle.Instance.Hour;
            Put(one.transform.position - f * 1.6f + one.transform.right * 1.9f, one.transform.position + Vector3.up * 1.1f); yield return W(1f); yield return Shot("S0_gun");
            Vector3 at = one.transform.position; foreach (float d in new[] { 13f, 11f, 9f, 7f }) { at = one.transform.position + f * d; if (!Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.6f, 0.4f, Layers.Solid) && one.Clear(at + Vector3.up * 1.5f)) break; }
            MissionManager.Invincible = true; float took = MissionManager.Absorbed;
            Put(at, one.tilt.position); float from = Time.time; while (one.Awareness < 1f && Time.time < from + 12f) yield return null;
            log.AppendLine("locked on after " + (Time.time - from).ToString("0.0") + " s at " + Vector3.Distance(at, one.transform.position).ToString("0") + " m, visibility " + p.Visibility.ToString("0.00")); yield return Shot("S1_locked");
            float dead = -1f, said = 0f; from = Time.time; while (Time.time < from + 3f) { if (dead < 0f && MissionManager.Absorbed - took >= 100f) dead = Time.time - from; if (Time.time > said) { said = Time.time + 0.3f; log.AppendLine("  " + one.Report); } yield return null; }
            log.AppendLine("damage in 3 s " + (MissionManager.Absorbed - took) + ", you would be dead after " + dead.ToString("0.00") + " s"); yield return Shot("S2_firing");
            Put(new Vector3(-74f, 0f, -124f), Vector3.zero); yield return W(3f); log.AppendLine("calm again: awareness " + one.Awareness);
            // the computer
            var pc = FindObjectsByType<CctvComputer>().First(c => c.sentry);
            Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(0.7f); log.AppendLine("prompt: " + hands.Prompt); yield return Shot("S3_desk");
            yield return Press(Key.E); if (!CctvComputer.Current) pc.Use(p);
            float wait = Time.time + 9f; while (!HackScreen.Open && Time.time < wait) yield return null;
            var ui = pc.GetComponentInChildren<HackScreen>(); yield return W(0.5f); yield return Shot("S4_code");
            for (int g = 0; g < 3; g++) { ui.PickLine(ui.Puzzle.LineOf(g)); yield return W(0.3f); if (g == 1) yield return Shot("S5_option"); ui.PickOption(ui.Puzzle.goals[g].right); yield return W(0.3f); }
            wait = Time.time + 5f; while (!ui.Live && Time.time < wait) yield return null; yield return W(1.2f);
            log.AppendLine("live " + ui.Live + ", guns yours " + SentryGun.Yours); yield return Shot("S6_live");
            var gun = ui.Gun; var target = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.holdPosition && !x.seated && !x.asleep);
            Vector3 stand = gun.transform.position + gun.transform.forward * 12f; foreach (float d in new[] { 14f, 11f, 9f, 7f }) { stand = gun.transform.position + gun.transform.forward * d; if (gun.Clear(stand + Vector3.up * 1.3f) && UnityEngine.AI.NavMesh.SamplePosition(stand, out var nh, 1f, UnityEngine.AI.NavMesh.AllAreas)) { stand = nh.position; break; } }
            target.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(stand); yield return W(0.3f);
            for (int i = 0; i < 12; i++) { Vector3 way = target.BodyPosition - gun.eye.position; float dy = Mathf.DeltaAngle(gun.tilt.eulerAngles.y, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg), dx = Mathf.DeltaAngle(gun.tilt.eulerAngles.x, -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg); gun.Steer(dy, dx); yield return null; }
            yield return W(0.4f); yield return Shot("S7_aim"); int shots = 0; for (float t = 0f; t < 2.5f && !target.IsOut; t += Time.deltaTime) { if (gun.Trigger()) shots++; yield return null; }
            yield return Shot("S8_fire"); log.AppendLine("guard down " + target.IsOut + " after " + shots + " hits");
            yield return Press(Key.E); yield return W(1.2f); log.AppendLine("left the computer " + !CctvComputer.Current);
            var second = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.IsOut && !x.holdPosition && !x.seated && !x.asleep); second.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(stand); from = Time.time; while (!second.IsOut && Time.time < from + 12f) yield return null;
            log.AppendLine("on its own the gun shot a guard: " + second.IsOut + " after " + (Time.time - from).ToString("0.0") + " s");
            Put(one.transform.position + f * 4f, one.tilt.position); yield return W(2.5f); log.AppendLine("ignores you now, awareness " + one.Awareness); yield return Shot("S9_friend");
            one.Wreck(); yield return W(0.5f); yield return Shot("S10_wreck");
            foreach (var g in GuardAI.All) g.paused = false;
        }

        IEnumerator Mounting()
        {
            foreach (var g in GuardAI.All) g.paused = true;
            guns.Give(2); yield return W(1.2f); guns.AddAmmo(2, 90); yield return W(0.5f);
            var m = p.GetComponent<PlayerMount>();
            var w = WindowOpening.All.OrderBy(x => Vector3.Distance(x.transform.position, new Vector3(-51f, 0f, -46f))).First(); Vector3 inside = w.transform.parent.position - w.transform.position; inside.y = 0f; inside = Vector3.Project(inside, w.transform.forward).normalized;
            Put(w.transform.position + inside * 0.75f, w.transform.position - inside * 20f + Vector3.up * 1.4f); yield return W(1f);
            log.AppendLine("at a window: " + hands.Prompt); yield return Shot("Z0_free");
            for (int round = 0; round < 2; round++)
            {
                if (round == 1) { yield return Press(Key.Z); yield return W(0.6f); log.AppendLine("resting " + m.Active + ", prompt " + hands.Prompt); yield return Shot("Z1_rest"); }
                float up = p.cam.transform.eulerAngles.x, most = 0f; Buttons(true, true); for (float t = 0f; t < 1.1f; t += Time.deltaTime) { most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(up, p.cam.transform.eulerAngles.x))); yield return null; }
                yield return Shot("Z2_fire" + round); Buttons(false, false); log.AppendLine((round == 1 ? "resting" : "free") + ": muzzle climbs " + most.ToString("0.0") + " degrees, spread " + guns.CurrentSpread.ToString("0.00")); yield return W(1f);
            }
            yield return Press(Key.W); yield return W(0.3f); log.AppendLine("walking lets go " + !m.Active);
            foreach (var g in GuardAI.All) g.paused = false;
        }

        IEnumerator Hunt()
        {
            MissionManager.Invincible = true;
            // laser on the wall in front of a guard
            foreach (var x in GuardAI.All) x.paused = true;
            var g = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.holdPosition && !x.seated && !x.asleep);
            var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); Vector3 wall = new Vector3(38f, 0f, 26.6f);
            a.Warp(new Vector3(36f, 0f, 21f)); g.transform.rotation = Quaternion.identity; g.waypoints = new[] { new Vector3(36f, 0f, 21f) }; g.waitAtPoint = 99f; yield return W(0.4f); log.AppendLine("guard before: " + g.State);
            GameSettings.Laser = true; guns.Equip(0); Put(new Vector3(37.4f, 0f, 9f), new Vector3(37.6f, 1.6f, 27f)); yield return W(1f); g.paused = false; yield return Shot("L0_dot");
            float from = Time.time; while (g.State == GuardState.Patrol && Time.time < from + 5f) yield return null;
            log.AppendLine("laser noticed: " + g.State + " after " + (Time.time - from).ToString("0.0") + " s"); yield return W(1.0f);
            log.AppendLine("he turned round, now " + Vector3.Angle(g.transform.forward, Vector3.ProjectOnPlane(p.transform.position - g.transform.position, Vector3.up)).ToString("0") + " degrees off you"); yield return Shot("L1_turned");
            // seen inside the barracks, then hidden
            GameSettings.Laser = false; Put(new Vector3(-74f, 0f, -124f), Vector3.zero); g.paused = true; yield return W(1f);
            var team = GuardAI.All.Where(x => !x.holdPosition && !x.seated && !x.asleep && !x.IsOut).Take(3).ToArray(); int i = 0;
            foreach (var x in team) { x.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(new Vector3(-51f + i++ * 1.5f, 0f, 46f)); x.transform.rotation = Quaternion.LookRotation(Vector3.left); }
            Put(new Vector3(-61f, 0f, 46f), new Vector3(-50f, 1.5f, 46f)); yield return W(0.4f); foreach (var x in team) x.paused = false;
            from = Time.time; while (!team.Any(x => x.State == GuardState.Combat) && Time.time < from + 8f) yield return null; yield return W(0.8f); log.AppendLine("they see you: " + string.Join(", ", team.Select(x => x.Doing)));
            Put(new Vector3(-54f, 3.4f, 60f), new Vector3(-54f, 0f, 46f)); // gone
            Put(new Vector3(-74f, 0f, -124f), Vector3.zero); int inside = 0, spots = 0; var last = team.Select(x => x.transform.position).ToArray(); float walked = 0f;
            for (int s = 0; s < 40; s++)
            {
                yield return W(1f);
                for (int k = 0; k < team.Length; k++) { walked += Vector3.Distance(last[k], team[k].transform.position); last[k] = team[k].transform.position; if (Mathf.Abs(last[k].x + 54f) < 12f && Mathf.Abs(last[k].z - 46f) < 5f) inside++; spots++; }
                if (s % 8 == 1) log.AppendLine(s + " s: " + string.Join(", ", team.Select(x => x.Doing + " " + x.transform.position.ToString("0"))));
            }
            log.AppendLine("in 40 s they walked " + walked.ToString("0") + " m, " + (100 * inside / Mathf.Max(1, spots)) + " % of the time inside that building, still searching " + team.Count(x => x.State == GuardState.Search || x.State == GuardState.Combat));
            foreach (var x in GuardAI.All) x.paused = false;
        }

        IEnumerator DayPictures()
        {
            var d = DayCycle.Instance; int i = 0;
            foreach (var g in GuardAI.All) g.paused = true;
            foreach (float h in new[] { 2f, 4.7f, 5.25f, 5.8f, 8f, 12f, 15.5f, 17.8f, 18.8f, 19.6f })
            {
                d.shift += h - d.Hour;
                Put(new Vector3(24f, 0f, 0f), new Vector3(42f, 2.4f, -16f)); yield return W(h == 5.25f || h == 18.8f ? 9f : 2.2f);
                log.AppendLine($"{d.Clock} {d.Phase}: night {d.Night:0.00} dusk {d.Dusk:0.00} day {d.Day:0.00}, sun {RenderSettings.sun.intensity:0.00}, outdoor lamps on {StealthLight.All.Count(l => l.outdoor && l.source.enabled)}, visible {p.Visibility:0.00}, rain {Weather.Instance.Fall:0.00}, fps {1f / Time.smoothDeltaTime:0}");
                yield return Shot("D" + i.ToString("00") + "a"); Put(new Vector3(-30f, 0f, 30f), new Vector3(20f, 9f, 60f)); yield return W(0.5f); yield return Shot("D" + i.ToString("00") + "b"); i++;
            }
            d.shift += 2f - d.Hour; yield return W(1f);
        }

        IEnumerator AlarmTowers()
        {
            foreach (var b in AlarmButton.Buttons) log.AppendLine("tower at " + b.transform.position + ", broken " + b.Broken);
            var one = AlarmButton.Buttons[0]; Vector3 s = one.stand.position;
            Vector3 Out(AlarmButton b) => Vector3.ProjectOnPlane(b.stand.position - b.transform.position, Vector3.up).normalized; Put(s + Out(one) * 5f, one.transform.position + Vector3.up * 2.5f); yield return W(1.2f); yield return Shot("T0_red");
            yield return Reach(one); yield return W(0.4f); log.AppendLine("switched off: green " + one.Green + ", broken " + one.Broken); yield return Shot("T1_green");
            var g = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.holdPosition && !x.seated && !x.asleep);
            var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.enabled = true; UnityEngine.AI.NavMesh.SamplePosition(s + Out(one) * 9f, out var nh, 6f, UnityEngine.AI.NavMesh.AllAreas); a.Warp(nh.position); g.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(one.transform.position - nh.position, Vector3.up)); g.waypoints = new[] { nh.position }; g.paused = false;
            Put(new Vector3(-74f, 0f, -124f), Vector3.zero); yield return W(4f); log.AppendLine("guard who sees green: " + g.State + ", wary " + g.Wary); g.KnockOut(Vector3.zero);
            var two = AlarmButton.Buttons[1]; s = two.stand.position; Put(s + Out(two) * 5f, two.transform.position); guns.Equip(0); yield return W(2.2f);
            Buttons(false, true); yield return W(0.8f); yield return Click(true); yield return W(0.15f); yield return Shot("T2_shot"); Buttons(false, false); yield return W(1f); yield return Shot("T3_wreck"); log.AppendLine("after a shot: broken " + two.Broken + ", green " + two.Green);
            var three = AlarmButton.Buttons[2]; Vector3 head = three.transform.root.position + Vector3.up * 10f; three.transform.GetComponentInParent<Transform>();
            foreach (var r in FindObjectsByType<ShotRelay>()) if (r.target == three && r.name == "Head") r.OnShot(r.transform.position);
            yield return W(0.5f); log.AppendLine("third wrecked from the siren: " + three.Broken + ", alarm dead " + AlarmSystem.Instance.Offline);
            Put(new Vector3(-96f, 0f, -48f), new Vector3(-104f, 7f, -60f)); yield return W(1f); yield return Shot("T4_guardtower");
        }

        IEnumerator Gore()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            // sleeping men
            var bed = GuardAI.All.Where(x => x.State == GuardState.Sleep).ToArray();
            log.AppendLine("asleep: " + bed.Length);
            guns.Equip(0); Vector3 head = bed[0].HeadPosition, side = bed[0].transform.position; Vector3 stand = bed[0].bedside; stand = Vector3.Lerp(stand, new Vector3(head.x, 0f, head.z), 0.1f);
            Vector3 By(GuardAI g) { Vector3 h = g.body.Neck.position; foreach (float a in new[] { 90f, -90f, 60f, -60f, 120f, -120f, 180f, 0f }) { Vector3 q = h + Quaternion.Euler(0f, a, 0f) * g.transform.forward * 1.0f; q.y = 0.1f; if (!Physics.CheckCapsule(q + Vector3.up * 0.4f, q + Vector3.up * 1.6f, 0.3f, Layers.World)) return q; } return g.bedside; }
            Vector3 at = By(bed[0]); Put(at, bed[0].body.Neck.position); bed[0].paused = false; yield return W(0.7f); log.AppendLine("beside a sleeper: " + hands.Prompt); yield return Shot("g0_sleeper");
            PlayerTakedown.Force = -1; yield return Press(Key.F); for (int i = 0; i < 6; i++) { yield return W(0.32f); yield return Shot("g1_throat" + i); } yield return W(1f); log.AppendLine("throat: out " + bed[0].IsOut + " unconscious " + bed[0].Unconscious);
            at = By(bed[1]); Vector3 far = at; Put(far, bed[1].HeadPosition); bed[1].paused = false; yield return W(0.8f); p.LookAt(bed[1].body.Head.position + Vector3.up * 0.06f); Buttons(false, true); yield return W(0.8f); yield return Click(true); p.ReleaseLook(); yield return W(0.3f); log.AppendLine("sleeper shot in the head: out " + bed[1].IsOut + ", head still on " + !bed[1].body.Headless); yield return Shot("g2_sleepshot"); Buttons(false, false); yield return W(0.5f);
            // one bullet, then more, by a desk with a computer
            var pc = FindObjectsByType<CctvComputer>().First(c => c.job == HackJob.Cameras && !c.alarmToo); var g1 = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.IsOut && !x.holdPosition && !x.seated && !x.asleep);
            Vector3 spot = pc.desk.TransformPoint(new Vector3(0.1f, 0f, -0.85f)); g1.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; g1.transform.position = spot; g1.transform.rotation = pc.desk.rotation * Quaternion.Euler(0f, 180f, 0f);
            Put(pc.desk.TransformPoint(new Vector3(-0.35f, 0f, -2.6f)), spot + Vector3.up * 1.6f); yield return W(0.6f); yield return Shot("g3_before");
            Vector3 way = (g1.body.Head.position - p.cam.transform.position).normalized; Collider hc = g1.body.Head.GetComponentInChildren<Collider>();
            for (int i = 0; i < 4; i++) { way = (g1.body.Head.position - p.cam.transform.position).normalized; Vector3 hit = g1.body.Head.position - way * 0.1f; g1.TakeHit(40f, BodyPart.Head, way, hit, 0f, false, hc); Fx.Blood(hit, way, 1.6f); yield return W(0.25f); log.AppendLine("head shot " + (i + 1) + ": out " + g1.IsOut + ", head gone " + g1.body.Headless); if (i == 0) yield return Shot("g4_first"); yield return W(0.3f); }
            yield return W(0.8f); yield return Shot("g5_desk"); Put(pc.desk.TransformPoint(new Vector3(-0.9f, 0f, -1.9f)), pc.desk.TransformPoint(new Vector3(0.3f, 0.8f, 0f))); yield return W(0.5f); yield return Shot("g6_desk");
            // bullets in the body
            var g2 = GuardAI.All.First(x => x.type == GuardType.Rifleman && !x.IsOut && !x.holdPosition && !x.seated && !x.asleep && x != g1); g2.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; g2.transform.position = new Vector3(20f, 0f, -4f); Put(new Vector3(20f, 0f, -8f), g2.transform.position + Vector3.up);
            yield return W(0.4f); foreach (var b in g2.body.bones.Where(b => !b.name.EndsWith("Head")).Take(9)) { way = (b.worldCenterOfMass - p.cam.transform.position).normalized; g2.TakeHit(30f, BodyPart.Torso, way, b.worldCenterOfMass - way * 0.1f, 0f, false, b.GetComponent<Collider>()); Fx.Blood(b.worldCenterOfMass, way, 1f); yield return W(0.1f); }
            log.AppendLine("nine bullets: out " + g2.IsOut + ", in pieces " + g2.body.InPieces + ", holes " + Bleeding.Of(g2).Holes); yield return W(3f); yield return Shot("g7_bleed3"); yield return W(9f); yield return Shot("g8_bleed12"); log.AppendLine("blood left after 12 s " + Bleeding.Of(g2).Left.ToString("0.00")); yield return W(12f); log.AppendLine("after 24 s " + Bleeding.Of(g2).Left.ToString("0.00")); yield return Shot("g9_bleed24");
            Put(spot + pc.desk.forward * -1.6f, spot); yield return W(0.4f); yield return Shot("g10_stays"); log.AppendLine("fps " + (1f / Time.smoothDeltaTime).ToString("0"));
            var car = FindObjectsByType<Vehicle>().OrderBy(v => Vector3.Distance(v.transform.position, new Vector3(14f, 0f, 28f))).First(); Vector3 cp = car.transform.position; Put(cp + new Vector3(-11f, 0f, -9f), cp + Vector3.up); yield return W(0.5f); yield return Shot("v0_car"); for (int i = 0; i < 3; i++) car.OnShot(cp + Vector3.up); yield return W(1f); yield return Shot("v1_smoke"); for (int i = 0; i < 4; i++) car.OnShot(cp + Vector3.up); yield return W(2f); yield return Shot("v2_burn"); yield return W(0.62f); yield return Shot("v3_boom"); yield return W(0.4f); yield return Shot("v4_boom"); yield return W(4f); yield return Shot("v5_wreck"); log.AppendLine("vehicle wrecked " + car.Wrecked);
        }

        IEnumerator Life()
        {
            GuardAI.HabitsInTests = true;
            foreach (var x in GuardAI.All) x.paused = true;
            var men = GuardAI.All.Where(x => x.type == GuardType.Rifleman && !x.holdPosition && !x.seated && !x.asleep).Take(4).ToArray();
            void Bring(GuardAI g, Vector3 to, float yaw) { var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.enabled = true; UnityEngine.AI.NavMesh.SamplePosition(to, out var h, 3f, UnityEngine.AI.NavMesh.AllAreas); a.Warp(h.position); g.transform.rotation = Quaternion.Euler(0f, yaw, 0f); g.waypoints = new[] { h.position }; g.paused = false; }
            DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; MissionManager.Invincible = true;
            // left alone, what do they do in a minute?
            GuardAI.Blind = true; foreach (var c in FindObjectsByType<SecurityCamera>()) c.enabled = false; foreach (var x in GuardAI.All) { x.paused = false; } Put(new Vector3(-74f, 0f, -124f), Vector3.zero); var seen = new System.Collections.Generic.Dictionary<string, int>(); for (int i = 0; i < 45; i++) { yield return W(2f); foreach (var x in GuardAI.All) if (x.Habit != GuardAI.Pastime.None) { string k = x.Habit + (x.HabitStage == 0 ? " (walking there)" : ""); seen.TryGetValue(k, out int c); seen[k] = c + 1; } }
            log.AppendLine("a quiet minute: " + string.Join(", ", seen.Select(k => k.Key + " " + k.Value)));
            foreach (var x in GuardAI.All) { x.StopHabit(); x.paused = true; }
            // smoke
            Bring(men[0], new Vector3(20f, 0f, -4f), 180f); yield return W(0.3f); log.AppendLine("smoke " + men[0].Begin(GuardAI.Pastime.Smoke)); p.enabled = true;
            Vector3 f = men[0].transform.position; Put(f + new Vector3(0f, 0f, 60f), f); for (int i = 0; i < 6; i++) { yield return W(1.3f); men[0].paused = true; Vector3 fw = men[0].transform.forward; Put(f + fw * 1.7f + men[0].transform.right * 0.7f, f + Vector3.up * 1.45f); yield return W(0.45f); yield return Shot("n0_smoke" + i); Put(f - fw * 40f, f); men[0].paused = false; }
            men[0].StopHabit(); men[0].paused = true;
            // chat
            Bring(men[1], new Vector3(24f, 0f, -4f), 0f); Bring(men[2], new Vector3(31f, 0f, -3f), 0f); yield return W(0.3f); log.AppendLine("chat " + men[1].Begin(GuardAI.Pastime.Chat)); Put(new Vector3(-74f, 0f, -124f), Vector3.zero); yield return W(5f);
            for (int i = 0; i < 5; i++) { f = (men[1].transform.position + men[2].transform.position) * 0.5f; Vector3 across = Vector3.Cross(Vector3.up, men[1].transform.position - men[2].transform.position).normalized; Put(f + across * 3.4f, f + Vector3.up * 1.2f); foreach (var x in men) x.paused = true; yield return null; yield return Shot("n1_chat" + i); Put(f + across * 20f, f); foreach (var x in new[] { men[1], men[2] }) x.paused = false; yield return W(3.2f); }
            log.AppendLine("chat stage " + men[1].HabitStage + " " + men[2].HabitStage + ", apart " + Vector3.Distance(men[1].transform.position, men[2].transform.position).ToString("0.0")); men[1].StopHabit(); men[1].paused = men[2].paused = true;
            // toilet
            var loo = Latrine.All[0]; Bring(men[3], loo.front.position + (loo.front.position - loo.seat.position).normalized * 3f, 0f); yield return W(0.3f); log.AppendLine("toilets " + Latrine.All.Count + ", goes " + men[3].Begin(GuardAI.Pastime.Toilet)); Put(loo.front.position + loo.seat.forward * 2.6f + loo.seat.right * 3f, loo.transform.position + Vector3.up); Vector3 watch = p.transform.position;
            float from = Time.time; int shots = 0; bool sat = false; Put(new Vector3(-74f, 0f, -124f), Vector3.zero);
            while (Time.time < from + 34f && men[3].Habit == GuardAI.Pastime.Toilet) { yield return W(0.8f); if (men[3].HabitStage == 1 && shots < 6) { men[3].paused = true; Put(watch, loo.transform.position + Vector3.up); if (shots == 4) loo.Set(true); yield return W(shots == 4 ? 0.7f : 0.1f); yield return Shot("n2_toilet" + shots); if (shots == 4) loo.Set(false); shots++; Put(new Vector3(-74f, 0f, -124f), Vector3.zero); men[3].paused = false; } sat |= men[3].body.sitting; }
            log.AppendLine("sat down " + sat + ", finished " + (men[3].Habit == GuardAI.Pastime.None) + " after " + (Time.time - from).ToString("0") + " s, now " + men[3].State + " at " + men[3].transform.position);
            // running
            var r = men[3]; foreach (var x in GuardAI.All) x.paused = true; Bring(r, new Vector3(-30f, 0f, 0f), 90f); yield return W(0.3f); r.StopHabit(); r.Alert(new Vector3(40f, 0f, 0f)); var ra = r.GetComponent<UnityEngine.AI.NavMeshAgent>(); yield return W(1.2f);
            for (int i = 0; i < 12; i++) { f = r.transform.position; f.y = 0f; bool front = i >= 8; Put(f + r.transform.forward * (front ? 4.2f : 0.9f) + r.transform.right * (front ? 0.9f : 3.1f), f + r.transform.forward * 0.5f + Vector3.up * 1.0f); yield return null; yield return Shot("n3_run" + i.ToString("00")); yield return W(0.03f); }
            log.AppendLine("running speed " + ra.velocity.magnitude.ToString("0.0") + ", clip " + r.body.runPace.ToString("0.0"));
        }

        IEnumerator Moves()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            // sliding
            guns.Equip(0); Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f)); yield return W(0.8f); log.AppendLine("time scale " + Time.timeScale);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift)); yield return W(0.9f); float x0 = p.transform.position.x; InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift, Key.C)); yield return null; yield return null; InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift));
            yield return W(0.25f); log.AppendLine("sliding " + p.Sliding + ", time " + Time.timeScale.ToString("0.00") + ", speed " + p.PlanarSpeed.ToString("0.0")); yield return Shot("m0_slide"); int before = guns.Current.magazine; yield return Click(true); yield return W(0.05f); log.AppendLine("shot while sliding " + (guns.Current.magazine < before)); yield return Shot("m1_slide"); yield return W(0.9f); log.AppendLine("slid " + (p.transform.position.x - x0).ToString("0.0") + " m, sliding " + p.Sliding + ", standing " + !p.Crouched); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return new WaitForSecondsRealtime(1f); log.AppendLine("time back to " + Time.timeScale.ToString("0.00"));
            // slow motion on the run
            yield return Press(Key.CapsLock); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift)); yield return W(0.4f); before = guns.Current.magazine; yield return Click(true); log.AppendLine("slow motion " + PlayerFocus.On + ", shot on the run " + (guns.Current.magazine < before)); yield return Shot("m2_run"); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return Press(Key.LeftAlt); yield return new WaitForSecondsRealtime(1f);
            // marker
            yield return Press(Key.M); yield return W(0.4f); yield return Click(true); yield return W(0.2f); log.AppendLine("marker " + Hud.Marker); yield return Shot("m3_map"); yield return Press(Key.M); yield return W(0.2f); Hud.SetMarker(p.transform.position + p.transform.forward * 14f + p.transform.right * 3f); yield return W(0.3f); yield return Shot("m4_marker"); Vector3 mk = Hud.Marker.Value; Put(mk + p.transform.right * 2f, mk); yield return W(0.3f); log.AppendLine("2 m away: still there " + Hud.Marker.HasValue); Put(mk + p.transform.right * 0.8f, mk); yield return W(0.3f); log.AppendLine("0.8 m away: gone " + !Hud.Marker.HasValue);
            // resting on a window sill
            guns.Give(2); yield return W(1.4f); guns.AddAmmo(2, 60); var m = p.GetComponent<PlayerMount>();
            var w = WindowOpening.All.OrderBy(q => Vector3.Distance(q.transform.position, new Vector3(-51f, 0f, -46f))).First(); Vector3 inside = w.transform.parent.position - w.transform.position; inside.y = 0f; inside = Vector3.Project(inside, w.transform.forward).normalized;
            Put(w.transform.position + inside * 0.8f, w.transform.position - inside * 20f + Vector3.up * 1.2f); yield return W(0.8f); yield return Press(Key.Z); yield return W(0.9f); log.AppendLine("resting " + m.Active + ", crouched " + p.Crouched + ", eye " + (p.cam.transform.position.y - p.transform.position.y).ToString("0.00") + ", sill 1.10"); yield return Shot("m5_sill"); Buttons(false, true); yield return W(0.7f); yield return Shot("m6_sill_aim"); Buttons(false, false); yield return W(0.3f); yield return Press(Key.Z); yield return W(0.6f); log.AppendLine("up again " + !p.Crouched);
            var cr = GameObject.FindObjectsByType<Transform>().Where(q => q.name == "WoodCrate" && q.position.y < 0.3f).OrderBy(q => Vector3.Distance(q.position, new Vector3(6f, 0f, -9f))).First(); Put(new Vector3(cr.position.x, 0f, cr.position.z - 1.35f), cr.position + Vector3.forward * 12f + Vector3.up); yield return W(0.8f); log.AppendLine("at a crate: " + hands.Prompt); yield return Press(Key.Z); yield return W(0.8f); yield return Shot("m7_crate"); if (m.Active) yield return Press(Key.Z);
            // dying with the scope up
            guns.Equip(1); yield return W(1.6f); Buttons(false, true); yield return W(1.5f); log.AppendLine("scoped " + guns.Scoped + ", view " + p.cam.fieldOfView.ToString("0")); yield return Shot("m8_scope"); MissionManager.Invincible = false; p.TakeDamage(500f, p.transform.position + Vector3.forward); yield return W(0.15f); log.AppendLine("dead " + p.Dead + ", view " + p.cam.fieldOfView.ToString("0")); yield return Shot("m9_dead"); Buttons(false, false); MissionManager.Invincible = true;
        }

        IEnumerator Power()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            yield return Hack(HackJob.Lights, "h5"); yield return W(4.5f);
            log.AppendLine("lamps lit " + StealthLight.All.Count(l => l.source && l.source.enabled) + ", left the computer " + !CctvComputer.Current + ", state " + MissionManager.Instance.State + ", health " + p.Health); yield return Shot("h6_dark");
            Put(new Vector3(-74f, 0f, -124f), new Vector3(-50f, 4f, -70f)); yield return W(0.5f); Weather.Instance.Strike(0f); yield return W(1.6f); var a = Weather.Instance.GetComponents<AudioSource>().Where(s => s.isPlaying && !s.loop).ToArray(); log.AppendLine("thunder playing: " + string.Join(", ", a.Select(s => "volume " + s.volume)));
        }

        IEnumerator Sunlight()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var d = DayCycle.Instance; int i = 0;
            foreach (var (h, at) in new[] { (5.6f, new Vector3(20f, 0f, -4f)), (6.5f, new Vector3(-20f, 0f, 0f)), (8f, new Vector3(-40f, 0f, -92f)), (9.5f, new Vector3(20f, 0f, 0f)), (12f, new Vector3(-30f, 0f, 24f)), (15f, new Vector3(-40f, 0f, -92f)), (17f, new Vector3(30f, 0f, 0f)), (18.2f, new Vector3(-6f, 0f, 4f)) })
            {
                d.shift += h - d.Hour; yield return null; yield return null; Vector3 spot = at; if (Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out RaycastHit gr, 80f, Layers.Solid)) spot.y = gr.point.y; Vector3 to = -RenderSettings.sun.transform.forward; Vector3 flat = Vector3.ProjectOnPlane(to, Vector3.up).normalized;
                Put(spot, spot + flat * 30f + Vector3.up * (1.6f + 30f * Mathf.Min(0.35f, to.y))); yield return W(1.2f); yield return Shot("u" + i + "a_into"); Put(spot, spot - flat * 30f + Vector3.up * 1.4f); yield return W(0.4f); yield return Shot("u" + i + "b_away"); if (i == 0) log.AppendLine("picture " + VolumetricFogFeature.Target + ", asset " + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name + " hdr " + ((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline).supportsHDR + ", camera " + p.cam.allowHDR); log.AppendLine(d.Clock + " sun " + RenderSettings.sun.intensity.ToString("0.0") + " rain " + Weather.Instance.Fall.ToString("0.00") + " fps " + (1f / Time.smoothDeltaTime).ToString("0")); i++;
            }
        }

        IEnumerator PistolReload()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; guns.Equip(0); Put(new Vector3(24f, 0f, 0f), new Vector3(42f, 1.2f, 0f)); yield return W(1f);
            for (int k = 0; k < 2; k++)
            {
                if (k == 0) { yield return Click(true); yield return W(0.4f); } else guns.Current.magazine = 0;
                guns.StartReload(); for (int i = 0; i < 12; i++) { yield return W(0.175f); yield return Shot("r" + k + "_" + i.ToString("00")); } yield return W(0.8f); log.AppendLine("magazine " + guns.Current.magazine);
            }
            guns.Equip(1); yield return W(1.5f); Buttons(false, true); yield return W(1.5f); yield return Shot("r2_scope"); Buttons(false, false); Put(new Vector3(-20f, 0f, -80f), new Vector3(-20f, 2f, -68f)); yield return W(0.6f); yield return Shot("r3_fence");
        }

        IEnumerator BeamPictures()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var all = FindObjectsByType<Light>().Where(l => l.name == "Beam" && l.intensity > 1000f).ToArray();
            log.AppendLine("searchlights " + all.Length);
            int n = 0;
            foreach (var l in all.OrderBy(l => l.transform.position.x + l.transform.position.z))
            {
                Vector3 foot = new Vector3(l.transform.position.x, 0f, l.transform.position.z), way = Vector3.ProjectOnPlane(l.transform.forward, Vector3.up).normalized, side = Vector3.Cross(Vector3.up, way);
                Vector3 at = foot + way * 16f + side * 34f; if (Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out RaycastHit h, 80f, Layers.Solid)) at.y = h.point.y;
                guns.Equip(1); Put(at, foot + way * 14f + Vector3.up * 7f); yield return W(1.6f); yield return Shot("b" + n + "_side");
                if (n == 0) { p.LookAt(l.transform.position); Buttons(false, true); yield return W(1.6f); yield return Shot("b0_scope"); Buttons(false, false); yield return W(0.6f); }
                at = foot + way * 45f + side * 5f; if (Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out h, 80f, Layers.Solid)) at.y = h.point.y;
                Put(at, l.transform.position); yield return W(0.5f); yield return Shot("b" + n + "_toward"); n++;
            }
            var s = SentryGun.All[0]; Put(s.transform.position + s.transform.right * 9f + s.transform.forward * 5f, s.transform.position + s.transform.forward * 5f + Vector3.up); yield return W(1f); yield return Shot("b_sentry");
        }

        IEnumerator Fixes()
        {
            // the scope on a searchlight beam, from a place with a clear line
            Vector3 spot = default, lamp = default; bool found = false;
            foreach (var tower in new[] { new Vector3(-104f, 9.9f, -60f), new Vector3(124f, 9.9f, 158f), new Vector3(-104f, 9.9f, 158f), new Vector3(124f, 9.9f, -60f) })
                for (int a = 0; a < 24 && !found; a++) foreach (float d in new[] { 55f, 45f, 70f })
                {
                    Vector3 q = new Vector3(tower.x, 0f, tower.z) + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * d;
                    if (Mathf.Abs(q.x) > 110f || q.z < -60f || q.z > 115f || !Physics.Raycast(q + Vector3.up * 40f, Vector3.down, out RaycastHit fl, 80f, Layers.World) || Mathf.Abs(fl.point.y) > 0.4f) continue;
                    if (Physics.SphereCast(q + Vector3.up * 1.6f, 0.8f, (tower - q - Vector3.up * 1.6f).normalized, out _, d - 5f, Layers.World)) continue;
                    spot = q; lamp = tower; found = true; break;
                }
            foreach (var x in GuardAI.All) x.paused = true;
            log.AppendLine("beam seen from " + spot + " to " + lamp);
            guns.Equip(1); Put(spot, lamp); yield return W(2f); Buttons(false, true); yield return W(1.6f); yield return Shot("q0_scope"); yield return W(1.5f); yield return Shot("q1_scope"); Buttons(false, false); yield return W(0.5f);
            guns.Equip(0); DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; Put(new Vector3(24f, 0f, 0f), new Vector3(42f, 1.6f, 0f)); yield return W(2.2f); yield return Shot("q9_hip"); Buttons(false, true); yield return W(1f); yield return Shot("q10_aim"); Buttons(false, false); DayCycle.Instance.shift += 2f - DayCycle.Instance.Hour; yield return W(1f);
            // the gate
            Put(new Vector3(1f, 0f, -80f), new Vector3(-2f, 2f, -69f)); yield return W(1f); yield return Shot("q2_gate");
            // blood on an indoor floor
            Put(new Vector3(-20f, 0.06f, 45.5f), new Vector3(-22f, 0.2f, 48.5f)); yield return W(0.4f);
            GrowingPool.Under(new Vector3(-22f, 1f, 48f), 2f, 1f); Fx.Blood(new Vector3(-20.5f, 1.4f, 47.5f), Vector3.forward, 1.5f); yield return W(1.4f); yield return Shot("q3_floor");
            // falling
            foreach (float h in new[] { 2.5f, 4.5f, 8.3f }) { Put(new Vector3(20f, h, -30f), new Vector3(20f, h, -10f)); float t0 = Time.time; float before = p.FallHarm; yield return W(1.6f); log.AppendLine("fall from " + h + " m: harm " + (p.FallHarm != before ? p.FallHarm.ToString("0") : "none")); }
            // lightning
            Put(new Vector3(0f, 0f, 20f), new Vector3(30f, 14f, 60f)); yield return W(0.5f); Weather.Instance.Strike(0f); yield return W(0.02f); yield return Shot("q4_bolt"); yield return W(0.08f); yield return Shot("q5_bolt"); yield return W(1f);
            Weather.Instance.Strike(8f); yield return null; yield return Shot("q6_bolt");
            // detection arc
            var e = GuardAI.All.First(x => x.Active && !x.holdPosition); foreach (var (v, n) in new[] { (0.3f, "q7_arc"), (0.75f, "q8_arc") }) { var f = typeof(GuardAI).GetProperty("Awareness"); f.SetValue(e, v); var o = GuardAI.All.Where(x => x != e).Skip(3).First(); f.SetValue(o, v * 0.7f); yield return Shot(n); }
        }

        IEnumerator Booms()
        {
            guns.Equip(0);
            Vector3 at = new Vector3(-6f, 0f, 18f);
            Put(new Vector3(-6f, 0f, 4f), at + Vector3.up * 1.5f); yield return W(1.5f);
            Explosion.At(at + Vector3.up * 0.3f, 7.5f, 0f);
            int i = 0; foreach (float w in new[] { 0.05f, 0.1f, 0.2f, 0.35f, 0.6f, 1f, 1.7f }) { yield return W(w); yield return Shot("e" + i++); }
            // a grenade among guards
            var a = Freeze(GuardType.Rifleman, new Vector3(6f, 0f, 14f), 180f); var b = Freeze(GuardType.Heavy, new Vector3(8f, 0f, 15f), 180f); var c = Freeze(GuardType.Officer, new Vector3(4f, 0f, 16f), 180f);
            Put(new Vector3(6f, 0f, 5f), new Vector3(6f, 1f, 15f)); yield return W(0.8f);
            Explosion.At(new Vector3(6.4f, 0.3f, 15f), 7.5f, 260f);
            yield return W(0.18f); yield return Shot("e7_gib"); yield return W(0.5f); yield return Shot("e8_gib"); yield return W(3f); yield return Shot("e9_gib");
            log.AppendLine("in pieces: " + new[] { a, b, c }.Count(x => x.body.InPieces) + " of 3");
            // head shots
            int k = 0;
            foreach (var type in new[] { GuardType.Rifleman, GuardType.Officer })
            {
                var g = Freeze(type, new Vector3(-20f, 0f, 8f), 180f); Put(new Vector3(-20f, 0f, 4.6f), g.HeadPosition); yield return W(0.7f);
                g.TakeHit(50f, BodyPart.Head, Vector3.forward, g.HeadPosition); Fx.Blood(g.HeadPosition, Vector3.forward, 1.5f);
                yield return W(0.04f); yield return Shot("e1" + k + "_head"); yield return W(0.12f); yield return Shot("e1" + k + "_head2"); yield return W(1.8f); yield return Shot("e1" + k + "_head3"); log.AppendLine("headless " + g.body.Headless); k++;
                g.transform.position += new Vector3(0f, -40f, 0f); foreach (var r in g.body.bones) r.isKinematic = true;
            }
            // knife from both sides
            foreach (bool behind in new[] { true, false })
            {
                PlayerTakedown.Force = 1;
                var g = Freeze(GuardType.Rifleman, new Vector3(-26f, 0f, 4f), behind ? 0f : 180f);
                Put(new Vector3(-26f, 0f, 2.6f), g.HeadPosition); yield return W(0.8f);
                takedown.Begin(g, true, behind); string n = behind ? "back" : "front"; float t0 = Time.time, len = behind ? 2.4f : 2.3f; int j = 0;
                foreach (float x in new[] { 0.2f, 0.31f, 0.42f, 0.54f, 0.66f, 0.85f }) { while (Time.time - t0 < x * len) yield return null; yield return Shot("k_" + n + j++); }
                yield return W(0.8f); log.AppendLine("stab " + n + ": out " + g.IsOut); g.transform.position += Vector3.right * 50f;
            }
            PlayerTakedown.Force = -1;
        }

        IEnumerator Look()
        {
            int i = 0;
            foreach (var (at, to) in new[]
            {
                (new Vector3(0.5f, 0f, -78f), new Vector3(0f, 0.5f, -56f)), (new Vector3(18f, 0f, -2.5f), new Vector3(38f, 0.4f, -14f)), (new Vector3(-22f, 0f, 1f), new Vector3(-32f, 0.3f, 18f)),
                (new Vector3(-48f, 0f, 36f), new Vector3(-58f, 2.2f, 42f)), (new Vector3(-24f, 0f, 38f), new Vector3(-14f, 4f, 50f)), (new Vector3(33f, 0f, -26f), new Vector3(40f, 2f, -36f)),
                (new Vector3(-6f, 0f, -26f), new Vector3(2f, 0.3f, -14f)), (new Vector3(-74f, 0f, -124f), new Vector3(-60f, 4f, -96f)), (new Vector3(-40f, 0f, 74f), new Vector3(-22f, 2.5f, 86f))
            })
            {
                Vector3 g = at; if (g.z < -70f && Physics.Raycast(g + Vector3.up * 40f, Vector3.down, out RaycastHit hit, 80f, Layers.World, QueryTriggerInteraction.Ignore)) g.y = hit.point.y;
                Put(g, to + Vector3.up * g.y); yield return W(1.6f); yield return Shot("z" + i++);
            }
            // wind: the same view twice
            Vector3 hill = new Vector3(-74f, 0f, -124f); Ground(ref hill); hill.y = Physics.Raycast(hill + Vector3.up * 40f, Vector3.down, out RaycastHit h9, 80f, Layers.World, QueryTriggerInteraction.Ignore) ? h9.point.y : 0f;
            Put(hill, hill + new Vector3(8f, 3f, 16f)); yield return W(1f); yield return Shot("z9a"); yield return W(1.6f); yield return Shot("z9b");
            Put(new Vector3(-48f, 0f, 30f), new Vector3(-58f, 2f, 42f)); yield return W(0.4f);
            Watch(new Vector3(-62f, 5.2f, 44.5f), new Vector3(-62.8f, 5.4f, 48f)); yield return W(0.5f); yield return Shot("z10_smoke");
            Watch(new Vector3(-22.5f, 1.6f, 41.6f), new Vector3(-17f, 2f, 42.9f)); yield return W(0.5f); yield return Shot("z11_drips"); Destroy(spectator.gameObject);
        }

        /// What every part of the picture costs, seen from the vehicle yard.
        IEnumerator Profile()
        {
            Vector3 at = new Vector3(-30f, 0f, -2f), to = new Vector3(10f, 1.5f, 4f);
            yield return Measure("yard", at, to); yield return Measure("yard again", null, null);
            VolumetricFogFeature.Strength = 0f; yield return Measure("no fog", null, null); VolumetricFogFeature.Strength = 1f;
            PlanarReflection.Allowed = false; yield return Measure("no puddle mirror", null, null); PlanarReflection.Allowed = true;
            Weather.Instance.gameObject.SetActive(false); yield return Measure("no rain", null, null); Weather.Instance.gameObject.SetActive(true);
            var lamps = FindObjectsByType<Light>().Where(l => l != RenderSettings.sun && l.enabled && l.shadows != LightShadows.None).ToArray();
            foreach (var l in lamps) l.shadows = LightShadows.None;
            yield return Measure("no lamp shadows (" + lamps.Length + ")", null, null);
            foreach (var l in lamps) if (Vector3.Distance(l.transform.position, at) < 38f) l.shadows = LightShadows.Soft;
            yield return Measure("lamp shadows within 38 m", null, null); foreach (var l in lamps) l.shadows = LightShadows.Soft;
            foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>())
                foreach (var c in v.profile.components)
                {
                    if (!c.active) continue;
                    c.active = false; yield return Measure("no " + c.GetType().Name.Replace("VolumeOverride", ""), null, null); c.active = true;
                }
            var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            float s = asset.renderScale; asset.renderScale = 0.67f; yield return Measure("render scale 67 %", null, null); asset.renderScale = s;
            var u = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(p.cam); var aa = u.antialiasing;
            u.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None; yield return Measure("no antialiasing", null, null); u.antialiasing = aa;
            yield return Measure("yard at the end", null, null);
        }

        IEnumerator Measure(string name, Vector3? at, Vector3? look)
        {
            if (at.HasValue)
            {
                Vector3 g = at.Value;
                if (g.z < -70f && Physics.Raycast(g + Vector3.up * 40f, Vector3.down, out RaycastHit hit, 80f, Layers.World, QueryTriggerInteraction.Ignore)) g.y = hit.point.y;
                Put(g, look.Value + Vector3.up * g.y);
            }
            yield return W(1f);
            string[] names = { "Main Thread", "Render Thread", "GPU Frame Time", "Batches Count", "SetPass Calls Count", "Draw Calls Count", "Triangles Count", "Shadow Casters Count" };
            var rec = names.Select((n, i) => Unity.Profiling.ProfilerRecorder.StartNew(i == 0 ? Unity.Profiling.ProfilerCategory.Internal : Unity.Profiling.ProfilerCategory.Render, n, 30)).ToArray();
            float t0 = Time.realtimeSinceStartup; int frames = 0;
            while (Time.realtimeSinceStartup - t0 < 2f) { frames++; yield return null; }
            var sb = new StringBuilder(name.PadRight(28) + (frames / (Time.realtimeSinceStartup - t0)).ToString("0") + " fps");
            for (int i = 0; i < rec.Length; i++)
            {
                double v = rec[i].Valid ? rec[i].LastValue : -1;
                sb.Append("   " + names[i].Replace(" Count", "") + " " + (i < 3 ? (v / 1e6).ToString("0.0") + "ms" : v.ToString("0")));
                rec[i].Dispose();
            }
            log.AppendLine(sb.ToString());
        }

        // ---------------------------------------------------------------- the 30 changes

        IEnumerator OnFire()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            Vector3 at = new Vector3(-6f, 0f, 18f); guns.Equip(0); Put(new Vector3(-6f, 0f, 10f), at + Vector3.up); yield return W(1f);
            Explosion.At(at + Vector3.up * 0.3f, 6.5f, 0f); yield return W(2.5f); yield return Shot("f0_fire");
            var spots = FindObjectsByType<FireSpot>(); log.AppendLine("fires " + spots.Length); if (spots.Length == 0) yield break;
            Vector3 hot = spots.OrderBy(s => (s.transform.position - at).sqrMagnitude).First().transform.position; hot.y = 0f;
            MissionManager.Absorbed = 0f; Put(hot, hot + Vector3.forward * 5f + Vector3.up * 1.4f); yield return W(2f); log.AppendLine("burning " + PlayerBurn.Burning + ", flames " + PlayerBurn.Flames.ToString("0.00") + ", harm in 2 s " + MissionManager.Absorbed.ToString("0.0") + ", prompt " + hands.Prompt); yield return Shot("f1_burning");
            Put(new Vector3(-6f, 0f, 4f), new Vector3(-6f, 1.4f, 18f)); yield return W(1.5f); log.AppendLine("out of the fire, still burning " + PlayerBurn.Burning + ", harm " + MissionManager.Absorbed.ToString("0.0")); yield return Shot("f2_still");
            int n = 0; while (PlayerBurn.Burning && n < 40) { yield return Press(Key.E); n++; yield return W(0.09f); } log.AppendLine("put out after " + n + " presses"); yield return W(0.6f); yield return Shot("f3_out");
        }

        IEnumerator Fumbles()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var g = Freeze(GuardType.Rifleman, Stage + Vector3.forward * 1.3f, 0f); Put(Stage, Stage + new Vector3(0f, 1.5f, 1.3f)); yield return W(0.8f);
            TimingGame.Auto = 0; yield return Press(Key.F); yield return W(0.45f); yield return Shot("g0_game"); yield return W(0.25f); yield return Shot("g1_game");
            float t0 = Time.realtimeSinceStartup; while (takedown.HasKnife && Time.realtimeSinceStartup - t0 < 9f) yield return null; log.AppendLine("knife gone " + !takedown.HasKnife + " after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s, guard " + g.State); yield return W(0.12f); yield return Shot("g2_fumble"); yield return W(1.2f); yield return Shot("g3_after");
            log.AppendLine("knife lies " + ThrownKnife.Lying); g.paused = true; g.transform.position += Vector3.right * 60f;
            var g2 = Freeze(GuardType.Rifleman, Stage + new Vector3(0f, 0f, 1.3f), 0f); Put(Stage, Stage + new Vector3(0f, 1.5f, 1.3f)); yield return W(1f); log.AppendLine("prompt without knife: " + hands.Prompt); yield return Press(Key.F); yield return W(0.2f); log.AppendLine("no throat without knife " + !takedown.Active); g2.transform.position += Vector3.right * 62f;
            Vector3 k = ThrownKnife.Lying.transform.position; Vector3 by = k + new Vector3(0f, 0f, -0.9f); by.y = 0f; Put(by, k); yield return W(0.8f); yield return Shot("g4_knife"); log.AppendLine("prompt: " + hands.Prompt); yield return Press(Key.E); yield return W(0.5f); log.AppendLine("knife back " + takedown.HasKnife);
            // the real thing: E by hand, on the mark
            TimingGame.Auto = 1; foreach (var (type, sleep) in new[] { (GuardType.Officer, false), (GuardType.Rifleman, true) })
            {
                var v = Freeze(type, Stage + Vector3.forward * 1.3f, sleep ? 180f : 0f); if (sleep) { v.asleep = true; typeof(GuardAI).GetProperty("State").SetValue(v, GuardState.Sleep); v.body.sleeping = true; yield return W(0.5f); }
                Put(Stage, sleep ? v.body.Neck.position : Stage + new Vector3(0f, 1.5f, 1.3f)); yield return W(1f); PlayerTakedown.Force = 0; takedown.Begin(v, true, true); string n = sleep ? "gs" : "gc"; for (int i = 0; i < 9; i++) { yield return new WaitForSecondsRealtime(0.42f); yield return Shot(n + i); } yield return W(1.2f); log.AppendLine(type + " out " + v.IsOut); v.transform.position += Vector3.right * 70f; foreach (var r in v.body.bones) r.isKinematic = true;
            }
            PlayerTakedown.Force = -1;
        }

        IEnumerator Snipers()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var s = GuardAI.All.First(x => x.type == GuardType.Sniper && x.holdPosition && x.transform.position.z < 0f && x.transform.position.x < 0f);
            var nav = s.GetComponent<UnityEngine.AI.NavMeshAgent>(); log.AppendLine("snipers in towers " + GuardAI.All.Count(x => x.type == GuardType.Sniper && x.holdPosition) + ", view range " + s.viewRange);
            s.paused = false; var seen = new System.Collections.Generic.HashSet<int>(); Put(new Vector3(-74f, 0f, -170f), Vector3.zero); for (float t = 0f; t < 40f; t += 0.5f) { yield return W(0.5f); seen.Add(Mathf.RoundToInt(Mathf.Repeat(s.transform.eulerAngles.y, 360f) / 45f) % 8); } log.AppendLine("looked into " + seen.Count + " of 8 directions in 40 s");
            foreach (float hour in new[] { 2f, 10f }) foreach (float want in new[] { 30f, 48f, 80f, 120f })
            {
                DayCycle.Instance.shift += hour - DayCycle.Instance.Hour; s.paused = true; Put(new Vector3(-74f, 0f, -170f), Vector3.zero); yield return W(0.5f); s.paused = false; float w0 = Time.time; while (s.State != GuardState.Patrol && Time.time - w0 < 1f) yield return null;
                typeof(GuardAI).GetProperty("State").SetValue(s, GuardState.Patrol); typeof(GuardAI).GetProperty("Awareness").SetValue(s, 0f);
                Vector3 at = Vector3.zero; bool got = false; for (int a = 0; a < 90 && !got; a++) { at = s.transform.position + Quaternion.Euler(0f, a * 4f, 0f) * Vector3.forward * want; if (!Physics.Raycast(new Vector3(at.x, 60f, at.z), Vector3.down, out RaycastHit fl, 90f, Layers.World)) continue; at = fl.point; got = at.y < 3f && !Physics.Linecast(s.eye.position, at + Vector3.up * 1.6f, Layers.World) && !Physics.Linecast(s.eye.position, at + Vector3.up * 1.2f, Layers.World); } float x = want; Put(at, s.eye.position); MissionManager.Absorbed = 0f; float from = Time.time, sawAt = -1f, deadAt = -1f; bool pic = false;
                while (Time.time - from < 22f) { if (sawAt < 0f && s.State == GuardState.Combat) sawAt = Time.time - from; if (!pic && s.Awareness > 0.4f && s.State != GuardState.Combat) { pic = true; yield return Shot("n" + hour + "_" + x + "_meter"); } if (MissionManager.Absorbed >= 100f) { deadAt = Time.time - from; break; } yield return null; }
                if (hour == 10f && x == 48f) yield return Shot("n_shot");
                log.AppendLine($"{hour}:00, {Vector3.Distance(at, s.transform.position):0} m, visible {p.Visibility:0.00}, line {!Physics.Linecast(s.eye.position, p.HeadPosition, Layers.World)}: spotted {sawAt:0.0} s, dead {deadAt:0.0} s, awareness {s.Awareness:0.00}");
            }
            DayCycle.Instance.shift += 2f - DayCycle.Instance.Hour;
        }

        IEnumerator Radio()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var men = GuardAI.All.Where(x => x.type == GuardType.Signaller).ToArray(); log.AppendLine("radio men " + men.Length);
            foreach (bool kill in new[] { true, false })
            {
                var g = men[kill ? 0 : 1]; var nav = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); nav.enabled = true; nav.Warp(new Vector3(-6f, 0f, 4f)); g.transform.rotation = Quaternion.Euler(0f, 180f, 0f); g.paused = false; Put(new Vector3(-6f, 0f, -2.5f), new Vector3(-6f, 1.5f, 4f)); float from = Time.time; while (g.Calling <= 0f && Time.time - from < 10f) yield return null;
                log.AppendLine("calling after " + (Time.time - from).ToString("0.0") + " s"); from = Time.time; yield return W(1.2f); yield return Shot(kill ? "r0_radio" : "r1_radio"); if (kill) { yield return W(0.8f); g.TakeHit(500f, BodyPart.Torso, Vector3.forward, g.BodyPosition); yield return W(5f); log.AppendLine("killed in time: alarm " + AlarmSystem.Instance.Active); continue; }
                while (!AlarmSystem.Instance.Active && Time.time - from < 9f) { if (g.Calling > 0f && g.Calling < 0.5f) { yield return Shot("r2_press"); } yield return null; } log.AppendLine("not killed: alarm " + AlarmSystem.Instance.Active + " after " + (Time.time - from).ToString("0.0") + " s, alert guards " + GuardAI.All.Count(x => x.Awareness > 0.3f)); yield return W(0.5f); yield return Shot("r3_alarm");
            }
        }

        IEnumerator Block()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            foreach (bool front in new[] { true, false })
            {
                var g = GuardAI.All.First(x => x.type == GuardType.Rifleman && x.Active && !x.holdPosition && !x.seated && !x.asleep && x.State == GuardState.Patrol && x.transform.position.y > -3f && used.Add(x)); var nav = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); nav.enabled = true; nav.Warp(new Vector3(20f, 0f, 1f)); g.paused = false;
                var b = AlarmButton.Buttons.OrderBy(q => -Vector3.Distance(q.stand.position, new Vector3(20f, 0f, 1f))).First(); Put(new Vector3(20f, 0f, -20f), Vector3.zero); g.RunForAlarm(b, new Vector3(20f, 0f, -20f)); yield return W(0.9f); Vector3 way = nav.desiredVelocity.normalized; if (way.sqrMagnitude < 0.1f) way = g.transform.forward;
                MissionManager.Absorbed = 0f; Put(g.transform.position + way * (front ? 6f : -5f), g.BodyPosition); float moved = 0f; Vector3 last = g.transform.position; for (float t = 0f; t < 2.5f; t += Time.deltaTime) { moved += Vector3.Distance(last, g.transform.position); last = g.transform.position; if (!front) { var f = g.transform.position - g.transform.forward * 5f; Put(f, g.BodyPosition); } yield return null; }
                yield return Shot(front ? "l0_front" : "l1_back"); log.AppendLine((front ? "in front" : "behind") + ": state " + g.State + ", moved " + moved.ToString("0.0") + " m, shot at you for " + MissionManager.Absorbed.ToString("0")); g.paused = true; Put(new Vector3(-74f, 0f, -124f), Vector3.zero); yield return W(1f);
            }
        }

        IEnumerator Loot()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            foreach (var type in new[] { GuardType.Heavy, GuardType.Heavy, GuardType.Shotgunner, GuardType.Signaller, GuardType.Rifleman })
            {
                var g = GuardAI.All.FirstOrDefault(x => x.type == type && x.Active && !x.holdPosition && !x.seated && used.Add(x)); if (!g) { log.AppendLine("no more " + type); continue; }
                g.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; g.transform.position = Stage + Vector3.forward * 1.5f; Put(Stage, Stage + new Vector3(0f, 1f, 1.5f)); yield return W(0.3f); g.TakeHit(900f, BodyPart.Torso, Vector3.forward, g.BodyPosition); yield return W(2.2f);
                Vector3 body = g.BodyPosition; Vector3 by = body + new Vector3(0f, 0f, -1f); by.y = 0f; Put(by, body); yield return W(0.5f); bool lies = g.body.Dropped; string say = hands.Prompt; int owned = guns.weapons.Count(w => w.owned); yield return Press(Key.E); yield return W(0.6f); log.AppendLine(type + ": gun on the ground " + lies + ", prompt '" + say + "', guns owned " + owned + " -> " + guns.weapons.Count(w => w.owned) + ", still on the ground " + (bool)g.body.Dropped); yield return Shot("o_" + type); g.transform.position += Vector3.right * 80f; foreach (var r in g.body.bones) r.isKinematic = true;
            }
        }

        IEnumerator Bunkers()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var hole = FindObjectsByType<Manhole>().OrderBy(m => m.transform.position.x).First(); Vector3 top = hole.transform.position;
            Put(top + new Vector3(-1.4f, 0f, -0.9f), top); yield return W(0.8f); log.AppendLine("prompt: " + hands.Prompt); yield return Shot("w0_top"); var climb = p.GetComponent<PlayerClimb>(); yield return Press(Key.E); float t0 = Time.time; int i = 1; while (Time.time - t0 < 0.5f || climb.Active && Time.time - t0 < 12f) { yield return W(0.55f); yield return Shot("w" + i++ + "_down"); }
            log.AppendLine("down after " + (Time.time - t0).ToString("0.0") + " s at " + p.transform.position); Vector3 o = new Vector3(top.x, p.transform.position.y, top.z); yield return W(0.6f); yield return Shot("w_a_foot"); log.AppendLine("fps below " + (1f / Time.smoothDeltaTime).ToString("0") + ", sheltered " + Weather.Instance.Sheltered.ToString("0.0"));
            foreach (var (n, x, z, lx, lz) in new[] { ("mess", 0f, 2.6f, 8f, 7f), ("kitchen", 22f, 2.6f, 18f, 8.5f), ("quarters", 25f, 2.6f, 33f, 7.5f), ("plans", 38f, 2.6f, 43f, 6f), ("shower", 8f, -2.4f, 2f, -8f), ("toilet", 15.5f, -2.6f, 12f, -8f), ("store", 25f, -3.6f, 20f, -8f), ("boiler", 27.2f, -5.6f, 33f, -7.5f), ("common", 37.2f, -2.6f, 42.5f, -7f), ("corridor", 45f, 0f, 10f, 0f) }) { Put(o + new Vector3(x, 0f, z), o + new Vector3(lx, 1.2f, lz)); yield return W(0.9f); yield return Shot("w_" + n); }
            // the patrol walks
            var walker = GuardAI.All.First(x => x.transform.position.y < -3f && !x.seated && !x.asleep); Vector3 was = walker.transform.position; Put(top, top + Vector3.forward * 5f); foreach (var x in GuardAI.All) if (x.transform.position.y < -3f) x.paused = false; yield return W(9f); log.AppendLine("guards below " + GuardAI.All.Count(x => x.transform.position.y < -3f) + ", patrol moved " + Vector3.Distance(was, walker.transform.position).ToString("0") + " m, drawn from above " + !FindAnyObjectByType<UnderGround>().things[0].forceRenderingOff);
            foreach (var x in GuardAI.All) x.paused = true; var m2 = MissionManager.Instance; foreach (var task in FindObjectsByType<BunkerTask>().OrderBy(x => x.objective)) { yield return ReachBelow(task); yield return Shot("w_task_" + task.objective); yield return W(2f); log.AppendLine(task.objective + " done " + m2.objectives.First(x => x.id == task.objective).done); }
            foreach (var x in GuardAI.All) if (x.transform.position.y < -3f) x.paused = false; Put(top + Vector3.forward * 3f, top); yield return W(24f); foreach (var x in GuardAI.All) log.Append(x.transform.position.y < -3f ? x.name + " out " + x.IsOut + "; " : ""); yield return W(18f); log.AppendLine("\nsoup done " + m2.objectives.First(x => x.id == ObjectiveId.Soup).done + ", asleep below " + GuardAI.All.Count(x => x.transform.position.y < -3f && x.IsOut));
            Put(o, o + Vector3.forward * 3f + Vector3.up * 1.5f); yield return W(0.8f); log.AppendLine("prompt below: " + hands.Prompt); yield return Press(Key.E); t0 = Time.time; i = 0; while (Time.time - t0 < 0.5f || climb.Active && Time.time - t0 < 12f) { yield return W(0.8f); yield return Shot("w_up" + i++); } yield return W(0.5f); log.AppendLine("up again at " + p.transform.position); yield return Shot("w_z_top");
        }

        IEnumerator ReachBelow(Interactable i)
        {
            Vector3 at = i.transform.position; for (int k = 0; k < 8; k++) { Vector3 spot = at + Quaternion.Euler(0f, 180f + k * 45f, 0f) * Vector3.forward * 1.25f; spot.y = -7f; if (Physics.CheckCapsule(spot + Vector3.up * 0.5f, spot + Vector3.up * 1.5f, 0.3f, Layers.Solid)) continue; Put(spot, at); yield return W(0.2f); if (hands.Prompt.Contains(i.prompt)) break; }
            log.AppendLine("prompt " + hands.Prompt); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.E)); yield return W(i.holdTime + 0.35f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        }

        IEnumerator Brief()
        {
            var m = MissionManager.Instance; m.PlayOpening(); var c = m.opening; int last = -2; float t0 = Time.realtimeSinceStartup; int n = 0;
            while (m.State == MissionState.Cutscene && Time.realtimeSinceStartup - t0 < 160f) { if (c.At != last) { last = c.At; yield return new WaitForSecondsRealtime(3.4f); yield return Shot("y" + (n++).ToString("00")); log.AppendLine("line " + last + " at " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s"); } yield return null; }
            log.AppendLine("finished after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s, state " + m.State + ", your eyes back " + p.cam.enabled); yield return W(0.6f); yield return Shot("y_back");
            m.PlayOpening(); yield return new WaitForSecondsRealtime(3f); yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.5f); log.AppendLine("Space skips: state " + m.State + ", your eyes back " + p.cam.enabled);
        }

        /// The game as a player starts it: scene, briefing film, text, play. Must be the last step.
        IEnumerator FirstStart()
        {
            DontDestroyOnLoad(gameObject); MissionManager.Testing = false; MissionManager.ForgetBriefing();
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
            yield return new WaitForSecondsRealtime(2.6f); yield return Shot("fs0_menu"); log.AppendLine("state " + MissionManager.Instance.State);
            var menu = MainMenu.Instance; menu.Choose(1); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("fs1_keys"); yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.3f);
            menu.Choose(2); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("fs2_settings"); yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("fs3_back"); log.AppendLine("back in the menu " + !PauseMenu.FromMenu + " " + MissionManager.Instance.State);
            menu.Choose(0); for (int i = 0; i < 5; i++) { yield return new WaitForSecondsRealtime(1.4f); yield return Shot("fs4_film" + i); log.AppendLine("state " + MissionManager.Instance.State + ", line " + MissionManager.Instance.opening.At); }
            yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.8f); yield return Shot("fs5"); log.AppendLine("second film: " + MissionManager.Instance.State); yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.5f); log.AppendLine("after Space: " + MissionManager.Instance.State + ", eyes " + PlayerController.Instance.cam.enabled + ", time " + Time.timeScale);
            // die, press Enter: straight into the next attempt, with nothing left over
            SentryGun.Yours = true; Hud.Message("OLD MESSAGE"); p = PlayerController.Instance; yield return W(0.5f); MissionManager.Invincible = false; p.TakeDamage(500f, p.transform.position + Vector3.forward * 5f); yield return W(4f); yield return Shot("fs6_dead"); log.AppendLine("dead: " + MissionManager.Instance.State + ", prompt " + MissionManager.Instance.DeathPrompt);
            yield return Press(Key.Space); yield return new WaitForSecondsRealtime(3f); log.AppendLine("after Space: " + MissionManager.Instance.State); yield return Shot("fs7_film"); yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.8f); log.AppendLine("then: " + MissionManager.Instance.State); yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.8f); yield return Shot("fs7_again"); log.AppendLine("again: " + MissionManager.Instance.State + ", guns yours " + SentryGun.Yours + ", guards out " + GuardAI.All.Count(x => x.IsOut) + ", time " + Time.timeScale + ", eyes " + PlayerController.Instance.cam.enabled);
        }

        IEnumerator SentryDay()
        {
            foreach (var x in GuardAI.All) x.paused = true; DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; yield return W(2f);
            foreach (var one in SentryGun.All.ToArray()) foreach (float a in new[] { 0f, 50f, -80f, 140f }) foreach (float d in new[] { 6f, 16f, 28f })
            {
                Vector3 at = one.transform.position + Quaternion.Euler(0f, a, 0f) * one.transform.forward * d; at.y = 0f; if (Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.6f, 0.4f, Layers.Solid) || !one.Clear(at + Vector3.up * 1.4f)) continue;
                Put(new Vector3(-74f, 0f, -124f), Vector3.zero); yield return W(3.2f); MissionManager.Absorbed = 0f; Put(at, one.tilt.position); float from = Time.time; while (MissionManager.Absorbed < 100f && Time.time - from < 12f) yield return null; log.AppendLine(one.name.Substring(12) + " " + a + " deg " + d + " m: " + (MissionManager.Absorbed >= 100f ? "dead after " + (Time.time - from).ToString("0.0") + " s" : "ALIVE, awareness " + one.Awareness.ToString("0.00") + ", harm " + MissionManager.Absorbed)); if (Time.realtimeSinceStartup - began > 380f) yield break;
            }
            yield return Shot("sd_day");
        }

        IEnumerator Quiet()
        {
            foreach (var x in GuardAI.All) x.paused = true; float Loud() { var d = new float[1024]; AudioListener.GetOutputData(d, 0); return Mathf.Sqrt(d.Average(v => v * v)); }
            yield return W(1f); float a = 0f; for (int i = 0; i < 20; i++) { a = Mathf.Max(a, Loud()); yield return null; } yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.5f); float b = 0f; for (int i = 0; i < 20; i++) { b = Mathf.Max(b, Loud()); yield return null; } log.AppendLine("state " + MissionManager.Instance.State + ", loudness playing " + a.ToString("0.0000") + ", paused " + b.ToString("0.0000") + ", listener paused " + AudioListener.pause); yield return Shot("z_pause"); yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.4f); log.AppendLine("after: " + MissionManager.Instance.State + ", listener paused " + AudioListener.pause);
            // one press of Shift, then only W
            Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f)); yield return W(0.4f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift)); yield return null; yield return null; InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W)); yield return W(1.2f); log.AppendLine("running after one press " + p.Sprinting + ", " + p.PlanarSpeed.ToString("0.0") + " m/s"); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return W(0.4f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W)); yield return W(0.6f); log.AppendLine("after stopping: running " + p.Sprinting);
            // slide, then aim: the time must stay slow
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift)); yield return W(0.8f); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.C)); yield return null; yield return null; Buttons(false, true); var sb = new StringBuilder(); for (int i = 0; i < 12; i++) { yield return new WaitForSecondsRealtime(0.25f); sb.Append(Time.timeScale.ToString("0.00")).Append(' '); } log.AppendLine("time while sliding and aiming: " + sb); Buttons(false, false); InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return new WaitForSecondsRealtime(1.5f); log.AppendLine("afterwards " + Time.timeScale.ToString("0.00"));
        }

        IEnumerator Storm()
        {
            foreach (var x in GuardAI.All) x.paused = true; for (int i = 0; i < 4; i++) { yield return Shot("st" + i + "_rain"); log.AppendLine("rain " + Weather.Instance.Fall.ToString("0.00") + " hour " + DayCycle.Instance.Hour.ToString("0.0")); yield return W(4f); }
            var a = new[] { 90f, 150f, 210f, 300f }; for (int i = 0; i < 4; i++) { p.Face(a[i], -14f); yield return W(0.3f); yield return Shot("st_dir" + i); } VolumetricFogFeature.Strength = 1f; DayCycle.Instance.enabled = false; VolumetricFogFeature.SunFog = 1f; for (int i = 0; i < 4; i++) { p.Face(a[i], -14f); yield return W(0.3f); yield return Shot("st_old" + i); } DayCycle.Instance.enabled = true;
        }

        IEnumerator NorthPictures()
        {
            foreach (var x in GuardAI.All) x.paused = true; int k = 0; foreach (float h in new[] { 9f, 2f }) { DayCycle.Instance.shift += h - DayCycle.Instance.Hour; yield return W(2f); foreach (var (x, z, lx, ly, lz) in new[] { (-40f, 118f, -62f, 3f, 142f), (-66f, 140f, -72f, 1.5f, 150f), (-20f, 134f, -16f, 2f, 142f), (-21f, 145f, -12f, 1f, 151f), (14f, 134f, 40f, 9f, 150f), (62f, 136f, 78f, 3f, 146f), (71f, 144.6f, 80f, 1.4f, 151f), (-98f, 139f, -98f, 1f, 157f), (-8f, 74f, -8f, 1.4f, 81f), (0f, -92f, 6f, 1.6f, -60f) }) { Put(new Vector3(x, 0.06f, z), new Vector3(lx, ly, lz)); yield return W(0.8f); yield return Shot("N" + (k++).ToString("00")); } log.AppendLine("fps " + (1f / Time.smoothDeltaTime).ToString("0")); }
            DayCycle.Instance.shift += 2f - DayCycle.Instance.Hour;
        }

        IEnumerator Death()
        {
            Vector3 at = new Vector3(25f, 0f, -8f);
            Put(at, at + new Vector3(-6f, 1.4f, 3f));
            yield return W(0.5f);
            MissionManager.Invincible = false;
            p.TakeDamage(60f, at + Vector3.forward * 5f);
            yield return W(0.2f); yield return Shot("d0_hurt");
            p.TakeDamage(500f, at + Vector3.forward * 5f);
            yield return W(0.5f); yield return Shot("d1_stagger");
            yield return W(0.9f); yield return Shot("d2_fallen");
            yield return W(1.8f); yield return Shot("d3_pool");
            yield return new WaitForSecondsRealtime(3.6f); yield return Shot("d4_failed");
            log.AppendLine("state " + MissionManager.Instance.State);
        }
    }
}
#endif
