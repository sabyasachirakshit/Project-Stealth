#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// The computer behind the cameras. You put your phone down, plug it in, change the program,
    /// and from then on the cameras work for you: they stop seeing you, and you can look through them.
    [DefaultExecutionOrder(10)]
    public class CctvComputer : Interactable
    {
        /// The computer you are sitting at right now, if any.
        public static CctvComputer Current { get; private set; }

        public Transform desk, phone, plug;
        public Renderer screen, phoneScreen;
        public Material lockedPicture, hackedPicture, phoneOn, phoneOff, cable;
        [Tooltip("This one also controls the alarm.")]
        public bool alarmToo;
        [Tooltip("What this computer runs.")]
        public HackJob job;
        public bool sentry => job == HackJob.Sentry;
        [Tooltip("Where the hacked picture does not fit: codes and lights.")]
        public ObjectiveId objective;
        bool done;
        /// The launch codes are on your phone, but not sent yet.
        public bool HasCodes { get; private set; }

        enum Stage { Arrive, Phone, Plug, Link, Zoom, Code, Live, Unplug, Take, Leave, PhoneUp, PhoneLive, PhoneDown }

        Stage stage;
        float t, health, lockedUntil, homeFov;
        bool plugged, wasLowered;
        PlayerController player;
        PlayerWeapons guns;
        HackScreen ui;
        Vector3 from, leaveFrom;
        Quaternion fromTurn, leaveTurn;
        Mesh rope;
        MeshRenderer ropeSkin;

        // Places on the desk, in its own space. The chair side is -z.
        static readonly Vector3 PhoneSpot = new Vector3(0.475f, 0.7885f, -0.205f), Port = new Vector3(0.665f, 0.925f, -0.0985f);
        static readonly Vector3 EyeAtDesk = new Vector3(0.33f, 1.40f, -0.70f), LookAtDesk = new Vector3(0.50f, 0.86f, -0.10f);
        static readonly Vector3 ScreenMiddle = new Vector3(0.05f, 1.10f, 0.1115f);
        const float Fov = 60f, ScreenHigh = 0.35f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Current = null; }
        public static void Forget() { Current = null; }

        /// Once hacked, there is nothing more to see or do on it.
        public bool OneTime => job == HackJob.Lights || job == HackJob.Radar || job == HackJob.Alarm || job == HackJob.Tracker;

        bool Hacked => job == HackJob.Codes ? HasCodes : OneTime ? done : sentry ? SentryGun.Yours : AlarmSystem.Instance && AlarmSystem.Instance.CamerasHacked && (!alarmToo || AlarmSystem.Instance.Offline);

        void Awake()
        {
            plugged = done = HasCodes = shown = false;
            lockedUntil = 0f;
            if (!desk) return; // only a link on her phone, see Mine
            phone.gameObject.SetActive(false);
            plug.gameObject.SetActive(false);
            var go = new GameObject("USB cable");
            go.transform.SetParent(desk, false);
            rope = new Mesh { name = "USB cable" };
            rope.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = rope;
            ropeSkin = go.AddComponent<MeshRenderer>();
            ropeSkin.sharedMaterial = cable;
            ropeSkin.renderingLayerMask = 3u;
            ropeSkin.enabled = false;
            if (screen) screen.sharedMaterial = lockedPicture;
        }

        void OnDestroy() { if (rope) Destroy(rope); }

        public override bool Available
        {
            get
            {
                if (!desk || Current || done || !AlarmSystem.Instance || job == HackJob.Cameras && AlarmSystem.Instance.CamerasOff || job == HackJob.Alarm && AlarmSystem.Instance.Offline) return false;
                if (sentry && !SentryGun.All.Exists(g => !g.Broken)) return false;
                if (plugged && ui && ui.HalfDone && !Hacked && Time.time >= lockedUntil) { prompt = "Go on with the hacking"; return true; }
                prompt = Time.time < lockedUntil ? "Locked out for " + Mathf.CeilToInt(lockedUntil - Time.time) + " s"
                    : job == HackJob.Codes ? HasCodes ? "Send the launch codes to your HQ" : "Hack the launch codes with your phone"
                    : job == HackJob.Radar ? "Hack the radar: switch off the air defence"
                    : job == HackJob.Alarm ? "Hack the alarm: silence the siren and the towers"
                    : job == HackJob.Tracker ? "Hack the guard tracker: see where everybody is"
                    : job == HackJob.Lights ? "Hack the power: cut the lamps, keep the computers"
                    : sentry ? Hacked ? "Fire control: automatic, manual, or aim yourself" : "Hack fire control with your phone"
                    : Hacked ? "Watch the hacked cameras" : "Hack the cameras with your phone";
                return true;
            }
        }

        bool shown;
        float nextLook;
        static PlayerController player0 => PlayerController.Instance;
        void Screens() { if (!ui) { ui = new GameObject("Hack screen").AddComponent<HackScreen>(); ui.transform.SetParent(transform, false); } }

        public override void Use(PlayerController who)
        {
            if (Time.time < lockedUntil) { Sfx.Play2D("Wrong", 0.5f); return; }
            if (!plugged && !Hacked) { var at = PhoneAt; if (at) { Sfx.Play2D("Wrong", 0.5f); Hud.Message("Your phone is still plugged into the other computer"); return; } }
            Current = this;
            player = who;
            guns = who.GetComponent<PlayerWeapons>();
            health = who.Health;
            homeFov = player.weaponCamera.fieldOfView;
            from = player.cam.transform.position;
            fromTurn = player.cam.transform.rotation;
            Screens();
            if (!shown && !Hacked) { shown = true; ui.OnMonitor(this, false); }
            Go(Stage.Arrive);
        }

        void Go(Stage s) { stage = s; t = 0f; }

        void Update()
        {
            if (Current != this)
            {
                if (!desk) return;
                // the real program is on the monitor before you come near enough to read it
                if (!shown && Time.time > nextLook)
                {
                    nextLook = Time.time + 0.4f;
                    if (player0 && Vector3.Distance(player0.transform.position, transform.position) < 26f) { shown = true; if (!Hacked) { Screens(); ui.OnMonitor(this, false); nextLook = Time.time + 0.1f; } }
                }
                if ((sentry || job == HackJob.Cameras) && Hacked && ui && Current == null && MissionManager.Playing) ui.Broadcast(this);
                return;
            }
            if (!MissionManager.Playing) { if (player.Dead) Finish(); return; }
            t += Time.deltaTime;
            player.controlsLocked = true;

            // Somebody is shooting at you: everything else can wait.
            if (player.Health < health - 0.5f && stage != Stage.Leave && stage != Stage.PhoneDown) { Hud.Message(OnPhone ? "You are hit. Put the phone away!" : "You are hit. Get off the computer!"); Leave(true); }
            health = Mathf.Max(player.Health, health - 100f);

            if (OnPhone) { PhoneStages(); return; }
            Vector3 eye = desk.TransformPoint(EyeAtDesk), close = desk.TransformPoint(ScreenMiddle - Vector3.forward * (ScreenHigh * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad)));
            Quaternion atDesk = Quaternion.LookRotation(desk.TransformPoint(LookAtDesk) - eye), atScreen = Quaternion.LookRotation(desk.forward);
            Transform c = player.cam.transform;
            float fov = Fov;

            switch (stage)
            {
                case Stage.Arrive:
                {
                    float k = S(t / 0.75f);
                    c.SetPositionAndRotation(Vector3.Lerp(from, eye, k), Quaternion.Slerp(fromTurn, atDesk, k));
                    fov = Mathf.Lerp(guns.baseFov, Fov, k);
                    if (t > 0.75f) Go(plugged || Hacked ? Stage.Zoom : Stage.Phone);
                    break;
                }
                case Stage.Phone:
                    Breathe(c, eye, atDesk);
                    if (!phone.gameObject.activeSelf) { phone.gameObject.SetActive(true); phoneScreen.sharedMaterial = phoneOff; Sfx.Play2D("Draw", 0.4f); }
                    if (Passed(0.78f)) Sfx.Play2D("PhoneDown", 0.7f);
                    if (t > 1.15f) Go(Stage.Plug);
                    break;
                case Stage.Plug:
                    Breathe(c, eye, atDesk);
                    if (!plug.gameObject.activeSelf) { plug.gameObject.SetActive(true); ropeSkin.enabled = true; }
                    if (Passed(1.28f)) { Sfx.Play2D("Plug", 0.85f); plugged = true; }
                    if (t > 1.65f) Go(Stage.Link);
                    break;
                case Stage.Link:
                    Breathe(c, eye, atDesk);
                    if (Passed(0.12f)) { phoneScreen.sharedMaterial = phoneOn; Sfx.Play2D("Confirm", 0.45f); if (!Hacked) ui.OnMonitor(this, true); }
                    if (t > 0.85f) Go(Stage.Zoom);
                    break;
                case Stage.Zoom:
                {
                    float k = S(t / 0.85f);
                    c.SetPositionAndRotation(Vector3.Lerp(eye, close, k), Quaternion.Slerp(atDesk, atScreen, S(t / 0.6f)));
                    if (t > 0.85f)
                    {
                        if (HasCodes) { ui.OpenCodes(this); Go(Stage.Live); }
                        else if (Hacked) { ui.OpenLive(this); Go(Stage.Live); }
                        else { ui.OpenCode(this); Go(Stage.Code); }
                    }
                    break;
                }
                case Stage.Code:
                case Stage.Live:
                    c.SetPositionAndRotation(close, atScreen);
                    break;
                case Stage.Unplug:
                {
                    // back from the glass, then her hand goes to the socket
                    float k = S(t / 0.5f);
                    c.SetPositionAndRotation(Vector3.Lerp(close, eye, k), Quaternion.Slerp(atScreen, atDesk, k));
                    if (Passed(1.02f)) { Sfx.Play2D("Plug", 0.7f, 0.05f); }
                    if (t > 1.75f) Go(Stage.Take);
                    break;
                }
                case Stage.Take:
                    Breathe(c, eye, atDesk);
                    if (Passed(0.42f)) Sfx.Play2D("Draw", 0.45f);
                    if (t > 1.15f) { PackUp(); leaveFrom = c.position; leaveTurn = c.rotation; Go(Stage.Leave); }
                    break;
                case Stage.Leave:
                {
                    float k = S(t / 0.55f);
                    c.SetPositionAndRotation(Vector3.Lerp(leaveFrom, player.head.position, k), Quaternion.Slerp(leaveTurn, player.head.rotation, k));
                    fov = Mathf.Lerp(Fov, guns.baseFov, k);
                    if (t > 0.55f) { Finish(); return; }
                    break;
                }
            }
            player.cam.fieldOfView = fov;
            player.weaponCamera.fieldOfView = stage == Stage.Leave ? Mathf.Lerp(Fov, homeFov, S(t / 0.55f)) : fov;
            player.weaponCamera.enabled = stage < Stage.Zoom || stage >= Stage.Unplug;
        }

        static float S(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
        bool Passed(float at) => t >= at && t - Time.deltaTime < at;

        static void Breathe(Transform c, Vector3 eye, Quaternion turn) =>
            c.SetPositionAndRotation(eye + Vector3.up * (Mathf.Sin(Time.time * 1.5f) * 0.0025f), turn * Quaternion.Euler(Mathf.Sin(Time.time * 1.1f) * 0.25f, Mathf.Sin(Time.time * 0.8f) * 0.25f, 0f));

        // ---------------------------------------------------------------- called by the screen

        public void Won()
        {
            if (job == HackJob.Codes) { HasCodes = true; Go(Stage.Live); return; }
            if (job == HackJob.Radar)
            {
                done = true;
                screen.sharedMaterial = hackedPicture;
                if (RadarDish.Instance) RadarDish.Instance.SwitchOff();
                Hud.Message("The radar is blind. The helicopter can come in now");
                MissionManager.Instance.Complete(ObjectiveId.Radar);
                Leave();
                return;
            }
            if (job == HackJob.Lights)
            {
                done = true;
                screen.sharedMaterial = hackedPicture;
                LightsOut(player.transform.position);
                Leave();
                return;
            }
            if (job == HackJob.Alarm || job == HackJob.Tracker)
            {
                done = true;
                screen.sharedMaterial = hackedPicture;
                Sfx.Play2D("Confirm", 0.6f);
                if (job == HackJob.Alarm)
                {
                    AlarmSystem.Instance.ShutDownAlarm();
                    AlarmSystem.Instance.SwitchOffTowers();
                    Hud.Message("Alarm switched off. All tower lamps are green now, and guards may notice");
                }
                else
                {
                    foreach (var g in GuardAI.All) g.Tag();
                    Hud.Message("Guard tracking copied: every guard is marked");
                }
                Leave();
                return;
            }
            if (sentry)
            {
                SentryGun.TakeOver();
                screen.sharedMaterial = hackedPicture;
                Hud.Message("Fire control is yours. Choose automatic or manual");
                Go(Stage.Live);
                return;
            }
            AlarmSystem.Instance.HackCameras();
            if (alarmToo) { AlarmSystem.Instance.ShutDownAlarm(); Hud.Message("The alarm is dead, but its lamps still show red. Nobody will notice"); }
            foreach (var other in FindObjectsByType<CctvComputer>()) if (other.screen && other.job == HackJob.Cameras) other.screen.sharedMaterial = other.hackedPicture;
            Go(Stage.Live);
        }

        static void LightsOut(Vector3 from)
        {
            StealthLight.CutPower();
            if (Squad.Instance) Squad.Instance.PowerCut(from);
            foreach (var p in FindObjectsByType<ReflectionProbes>()) p.Refresh();
            Sfx.Play2D("PowerDown", 0.8f);
            Hud.Message("Lamps and building lights are out. The computers still have power");
            MissionManager.Instance.Complete(ObjectiveId.Lamps);
        }

        /// Somebody blew this computer up. For the radar that is just as good, for the lamps it is the end of the plan.
        /// Is there anything left on this computer that you still need?
        public bool Finished => job == HackJob.Codes ? done : Hacked;

        public void Wrecked()
        {
            if (done || !MissionManager.Instance) return;
            if (job == HackJob.Radar)
            {
                done = true;
                if (RadarDish.Instance) RadarDish.Instance.SwitchOff();
                Hud.Message("The radar computer is destroyed. That works too, but everybody heard it");
                MissionManager.Instance.Complete(ObjectiveId.Radar);
            }
            if (job == HackJob.Lights) MissionManager.Instance.Lose(ObjectiveId.Lamps, "The power computer is destroyed. The lamps stay on");
        }

        /// Your own HQ has the launch codes.
        public void Delivered()
        {
            done = true;
            HasCodes = false;
            screen.sharedMaterial = hackedPicture;
            Hud.Message("HQ: Codes received. Good work. Now the fuel depot");
            MissionManager.Instance.Complete(objective);
            Leave();
        }

        /// The program noticed you. Guards nearby are told where you sit.
        public void Traced()
        {
            lockedUntil = Time.time + 20f;
            bool dead = AlarmSystem.Instance.Offline;
            Sfx.Play2D("Detected", 0.7f);
            ui.Drop();
            Vector3 at = player.transform.position;
            foreach (var g in GuardAI.All) if (!g.IsOut && Vector3.Distance(g.transform.position, at) < 45f) g.Alert(at);
            MissionManager.Instance.Spotted();
            Hud.Message(dead ? "Your connection was traced. Guards nearby are on their way" : "Your connection was traced. They sound the alarm!");
            if (!dead) AlarmSystem.Instance.Raise(at);
            Leave();
        }

        /// hurry: somebody shoots at her, there is no time to pack.
        public void Leave(bool hurry = false)
        {
            if (stage == Stage.Leave || stage == Stage.PhoneDown || !hurry && (stage == Stage.Unplug || stage == Stage.Take)) return;
            if (OnPhone) { ui.Close(); Glass(null); Go(Stage.PhoneDown); return; }
            bool mine = Hacked || done;
            if (HackScreen.Open) ui.OnMonitor(this, false, mine || ui.HalfDone); // the monitor keeps what you saw last
            ui.Close();
            // Finished: the cable comes out and the phone goes home. Not finished: it stays there and holds the connection.
            if (plugged && mine && !hurry) { Go(Stage.Unplug); return; }
            leaveFrom = player.cam.transform.position;
            leaveTurn = player.cam.transform.rotation;
            if (!plugged || mine || !ui.HalfDone) PackUp();
            Go(Stage.Leave);
        }

        /// Phone and cable are in her pocket again.
        void PackUp()
        {
            phone.gameObject.SetActive(false); plug.gameObject.SetActive(false); ropeSkin.enabled = false; plugged = false;
        }

        /// The computer is gone.
        public void Abort() { if (Current == this) Finish(); PackUp(); }

        // ---------------------------------------------------------------- everything you hacked, on your phone

        public bool OnPhone => stage >= Stage.PhoneUp;
        /// Your phone lies on a table somewhere and holds a connection.
        public static CctvComputer PhoneAt { get { foreach (var c in FindObjectsByType<CctvComputer>()) if (c.plugged) return c; return null; } }

        static CctvComputer Mine(bool guns)
        {
            var a = AlarmSystem.Instance;
            if (guns ? !SentryGun.Yours || !SentryGun.All.Exists(g => !g.Broken) : !a || !a.CamerasHacked || a.CamerasOff || SecurityCamera.All.Count == 0) return null;
            // The phone talks to the cameras and the guns by itself. What happens to the computer in the hut makes no difference.
            int i = guns ? 1 : 0;
            if (!links[i])
            {
                links[i] = new GameObject(guns ? "Phone link: sentry guns" : "Phone link: cameras").AddComponent<CctvComputer>();
                links[i].job = guns ? HackJob.Sentry : HackJob.Cameras;
            }
            return links[i];
        }
        static readonly CctvComputer[] links = new CctvComputer[2];

        static bool lastGuns;

        /// Left Alt. Returns true if the phone comes out.
        public static bool PhoneOut(PlayerController who, bool now = true)
        {
            if (Current) return false;
            var at = PhoneAt;
            if (at) { Hud.Message("Your phone is still plugged into the computer"); return false; }
            var c = Mine(lastGuns); if (!c) c = Mine(!lastGuns);
            if (!c) { Hud.Message("Nothing to control yet. Hack the cameras or the sentry guns first"); return false; }
            if (!now) return true; // it can come out
            Current = c;
            c.player = who; c.guns = who.GetComponent<PlayerWeapons>(); c.health = who.Health; c.homeFov = who.weaponCamera.fieldOfView;
            c.Screens();
            c.shown = true;
            lastGuns = c.sentry;
            c.Go(Stage.PhoneUp);
            Sfx.Play2D("Draw", 0.45f);
            return true;
        }

        /// F: from the cameras to the guns and back.
        public bool SwapPhone()
        {
            var o = Mine(!sentry);
            if (!o) { Hud.Message(sentry ? "The cameras are not hacked yet" : "The sentry guns are not hacked yet"); Sfx.Play2D("Wrong", 0.35f); return false; }
            ui.Close();
            stage = Stage.Leave;
            o.player = player; o.guns = guns; o.health = health; o.homeFov = homeFov;
            o.Screens(); o.shown = true;
            Current = o;
            lastGuns = o.sentry;
            o.Go(Stage.PhoneLive);
            o.Glass(o.ui.OpenOnPhone(o));
            Sfx.Play2D("Confirm", 0.4f);
            return true;
        }

        void Glass(RenderTexture what) { guns.PhoneShows(what, 0.72f); }

        const float PhoneFov = 21.4f;
        static RenderTexture behind;
        static Renderer backdrop;

        void PhoneStages()
        {
            float up = stage == Stage.PhoneUp ? S(t / 0.60f) : stage == Stage.PhoneDown ? 1f - S(t / 0.45f) : 1f;
            player.cam.transform.localPosition = Vector3.zero;
            player.cam.transform.localRotation = Quaternion.identity;
            player.weaponCamera.enabled = true;
            player.weaponCamera.fieldOfView = Mathf.Lerp(homeFov, PhoneFov, up);
            switch (stage)
            {
                case Stage.PhoneUp:
                    if (Passed(0.02f)) Glass(null);
                    if (t < 0.60f) break;
                    Behind(true);
                    Glass(ui.OpenOnPhone(this));
                    Sfx.Play2D("Confirm", 0.4f);
                    Go(Stage.PhoneLive);
                    break;
                case Stage.PhoneDown:
                    if (Passed(0.02f)) Behind(false);
                    if (t >= 0.45f) Finish();
                    break;
            }
        }

        /// While you look at the phone the world behind it is one blurred picture. That saves the work of drawing it.
        void Behind(bool on)
        {
            if (on)
            {
                if (!behind) behind = new RenderTexture(240, 135, 24, RenderTextureFormat.ARGB32) { name = "Behind the phone", filterMode = FilterMode.Bilinear };
                var c = player.cam;
                c.targetTexture = behind; c.Render(); c.targetTexture = null;
                if (!backdrop)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = "Behind the phone"; q.layer = Layers.FirstPerson;
                    backdrop = q.GetComponent<Renderer>();
                    var m = new Material(guns.phoneGlass.sharedMaterial); m.SetTexture("_BaseMap", null); m.SetColor("_BaseColor", Color.black); m.SetFloat("_Smoothness", 0f);
                    m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", behind); m.SetColor("_EmissionColor", Color.white * 0.10f);
                    backdrop.sharedMaterial = m; backdrop.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; backdrop.receiveShadows = false;
                }
                backdrop.transform.SetParent(player.weaponCamera.transform, false);
                float d = 1.2f, h = 2f * d * Mathf.Tan(PhoneFov * 0.5f * Mathf.Deg2Rad) * 1.06f;
                backdrop.transform.localPosition = new Vector3(0f, 0f, d); backdrop.transform.localRotation = Quaternion.identity;
                backdrop.transform.localScale = new Vector3(h * player.cam.aspect, h, 1f);
            }
            if (backdrop) backdrop.gameObject.SetActive(on);
        }

        /// Both hands on the phone, held sideways, close enough to read.
        void PhonePose(PlayerArms arms)
        {
            Transform v = arms.view, ph = guns.phone;
            float up = stage == Stage.PhoneUp ? S(t / 0.60f) : stage == Stage.PhoneDown ? 1f - S(t / 0.45f) : 1f, turn = S((up - 0.25f) / 0.6f);
            if (!ph.gameObject.activeSelf) ph.gameObject.SetActive(true);
            Vector3 x = v.right, u = v.up, f = v.forward;
            Vector3 local = Vector3.Lerp(new Vector3(0.16f, -0.34f, 0.22f), new Vector3(0f, -0.0015f + Mathf.Sin(Time.time * 1.4f) * 0.0004f, 0.252f), up);
            ph.SetPositionAndRotation(v.TransformPoint(local), Quaternion.Slerp(Quaternion.LookRotation((-f + u * 0.3f).normalized, u), Quaternion.LookRotation(-f, x), turn));
            HandPose r = arms.Away(true), l = arms.Away(false);
            bool shoot = UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed;
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                Vector3 end = Vector3.Lerp(-u * 0.055f, x * (0.079f * s) - u * 0.047f, turn);
                var h = new HandPose { curl = 0.42f, index = 0.36f, thumb = k == 0 && shoot ? 0.62f : 0.34f };
                h.forward = Vector3.Slerp((f * 0.45f + u * 0.85f - x * 0.20f * s).normalized, (f * 0.62f + u * 0.62f - x * (0.42f * s)).normalized, turn);
                h.palm = Vector3.ProjectOnPlane(-x * (0.80f * s) - f * 0.45f + u * 0.1f, h.forward).normalized;
                h.wrist = ph.position + end - h.forward * 0.098f - h.palm * 0.030f + f * 0.012f;
                if (k == 0) r = HandPose.Lerp(r, h, S(up * 2.2f)); else l = HandPose.Lerp(l, h, S((up - 0.35f) / 0.5f));
            }
            arms.Apply(r, l);
        }

        void Finish()
        {
            ui.Close();
            player.cam.transform.localPosition = Vector3.zero;
            player.cam.transform.localRotation = Quaternion.identity;
            player.weaponCamera.fieldOfView = homeFov;
            player.weaponCamera.enabled = true;
            player.controlsLocked = false;
            if (OnPhone) { Behind(false); guns.StopHandling(); stage = Stage.Leave; }
            Current = null;
        }

        // ---------------------------------------------------------------- hands, phone and cable

        /// Called by PlayerWeapons instead of its own hand animation.
        public void Pose(PlayerArms arms)
        {
            if (OnPhone) { PhonePose(arms); return; }
            HandPose r = arms.Away(true), l = arms.Away(false);
            Vector3 up = desk.up, f = desk.forward, x = desk.right;
            Quaternion flat = Quaternion.LookRotation(up, (f + x * 0.16f).normalized);
            Vector3 spot = desk.TransformPoint(PhoneSpot), port = desk.TransformPoint(Port);
            Vector3 start = arms.view.TransformPoint(new Vector3(0.20f, -0.36f, 0.34f));
            Vector3 tail = spot + flat * new Vector3(0f, 0.080f, 0f);

            if (stage == Stage.Phone)
            {
                float k = S(t / 0.78f), off = S((t - 0.84f) / 0.3f);
                Vector3 at = Vector3.Lerp(start, spot, k) + up * (Mathf.Sin(k * Mathf.PI) * 0.05f);
                phone.SetPositionAndRotation(at, Quaternion.Slerp(Quaternion.LookRotation(-arms.view.forward, arms.view.up), flat, k));
                var h = new HandPose { forward = (f * 0.92f - x * 0.35f).normalized, curl = Mathf.Lerp(0.30f, 0.12f, off), index = Mathf.Lerp(0.26f, 0.10f, off), thumb = 0.35f };
                h.palm = Vector3.ProjectOnPlane(-up, h.forward).normalized;
                h.wrist = phone.position - h.forward * 0.115f - h.palm * 0.034f + x * 0.012f;
                r = HandPose.Lerp(h, r, off);
            }
            else if (stage == Stage.Plug)
            {
                phone.SetPositionAndRotation(spot, flat);
                float take = S(t / 0.45f), go = S((t - 0.45f) / 0.62f), push = S((t - 1.12f) / 0.18f), off = S((t - 1.34f) / 0.3f);
                Vector3 beside = tail + x * 0.045f + up * 0.018f, before = port - f * 0.050f;
                Vector3 at = Vector3.Lerp(Vector3.Lerp(beside, before, go) + up * (Mathf.Sin(go * Mathf.PI) * 0.03f), port - f * 0.012f, push);
                Quaternion turn = Quaternion.Slerp(Quaternion.LookRotation(f * 0.7f + x * 0.7f, up), Quaternion.LookRotation(f, up), go);
                plug.SetPositionAndRotation(at, turn);
                var h = new HandPose { forward = (turn * Vector3.forward * 0.90f - x * 0.16f - up * 0.22f).normalized, curl = 0.62f, index = 0.46f, thumb = 0.62f };
                h.palm = Vector3.ProjectOnPlane(-x * 0.95f + up * 0.10f + f * 0.10f, h.forward).normalized; // the thumb is on top, the back of the hand to the right
                h.wrist = at - turn * Vector3.forward * 0.014f - h.forward * 0.150f - h.palm * 0.026f;
                r = HandPose.Lerp(HandPose.Lerp(r, h, take), r, off);
            }
            else if (stage == Stage.Unplug)
            {
                // the hand takes the plug, pulls, and lays it beside the phone
                phone.SetPositionAndRotation(spot, flat);
                float take = S((t - 0.42f) / 0.45f), pull = S((t - 0.98f) / 0.14f), back = S((t - 1.10f) / 0.55f);
                Vector3 inside = port - f * 0.012f, before = port - f * 0.060f, beside = tail + x * 0.045f + up * 0.012f;
                Vector3 at = Vector3.Lerp(Vector3.Lerp(inside, before, pull), beside, back) + up * (Mathf.Sin(back * Mathf.PI) * 0.03f);
                Quaternion turn = Quaternion.Slerp(Quaternion.LookRotation(f, up), Quaternion.LookRotation(f * 0.7f + x * 0.7f, up), back);
                plug.SetPositionAndRotation(at, turn);
                var h = new HandPose { forward = (turn * Vector3.forward * 0.90f - x * 0.16f - up * 0.22f).normalized, curl = 0.62f, index = 0.46f, thumb = 0.62f };
                h.palm = Vector3.ProjectOnPlane(-x * 0.95f + up * 0.10f + f * 0.10f, h.forward).normalized;
                h.wrist = at - turn * Vector3.forward * 0.014f - h.forward * 0.150f - h.palm * 0.026f;
                r = HandPose.Lerp(r, h, take);
            }
            else if (stage == Stage.Take)
            {
                // phone and cable together, off the table and into the pocket
                float reach = S(t / 0.36f), lift = S((t - 0.42f) / 0.60f);
                Vector3 at = Vector3.Lerp(spot, start, lift) + up * (Mathf.Sin(lift * Mathf.PI) * 0.06f);
                phone.SetPositionAndRotation(at, Quaternion.Slerp(flat, Quaternion.LookRotation(-arms.view.forward, arms.view.up), lift));
                plug.SetPositionAndRotation(at + phone.rotation * new Vector3(0.035f, 0.060f - 0.10f * lift, 0.012f), phone.rotation * Quaternion.Euler(-70f, 30f, 0f));
                var h = new HandPose { forward = (f * 0.92f - x * 0.35f).normalized, curl = Mathf.Lerp(0.14f, 0.34f, reach), index = Mathf.Lerp(0.12f, 0.28f, reach), thumb = 0.35f };
                h.palm = Vector3.ProjectOnPlane(-up, h.forward).normalized;
                h.wrist = phone.position - h.forward * 0.115f - h.palm * 0.034f + x * 0.012f;
                var from0 = new HandPose { forward = h.forward, palm = h.palm, curl = 0.5f, index = 0.4f, thumb = 0.5f, wrist = tail + x * 0.06f + up * 0.05f - h.forward * 0.13f };
                r = HandPose.Lerp(from0, h, reach);
            }
            else if (plugged)
            {
                phone.SetPositionAndRotation(spot, flat);
                plug.SetPositionAndRotation(port - f * 0.012f, Quaternion.LookRotation(f, up));
            }
            if (ropeSkin.enabled) Rope(phone.position + phone.rotation * new Vector3(0f, 0.080f, 0f), phone.rotation * Vector3.up, plug.position - plug.forward * 0.040f, -plug.forward);
            arms.Apply(r, l);
        }

        static readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        static readonly List<int> tri = new List<int>();

        /// A soft cable between two plugs. It hangs, but lies on the desk instead of going through it.
        void Rope(Vector3 a, Vector3 da, Vector3 b, Vector3 db)
        {
            const int Rings = 30, Sides = 8;
            const float Thick = 0.0022f;
            Transform d = desk;
            v.Clear(); n.Clear(); tri.Clear();
            Vector3 p0 = d.InverseTransformPoint(a), p3 = d.InverseTransformPoint(b);
            Vector3 p1 = p0 + d.InverseTransformDirection(da) * 0.10f + Vector3.right * 0.05f, p2 = p3 + d.InverseTransformDirection(db) * 0.11f + Vector3.down * 0.05f;
            Vector3 P(float k) { float m = 1f - k; Vector3 q = p0 * (m * m * m) + p1 * (3f * m * m * k) + p2 * (3f * m * k * k) + p3 * (k * k * k); q.y = Mathf.Max(q.y, 0.7825f + Thick); return q; }
            for (int i = 0; i <= Rings; i++)
            {
                float k = i / (float)Rings;
                Vector3 at = P(k), dir = (P(Mathf.Min(1f, k + 0.02f)) - P(Mathf.Max(0f, k - 0.02f))).normalized;
                Vector3 s = Vector3.Cross(dir, Vector3.up).normalized, u = Vector3.Cross(s, dir);
                for (int j = 0; j < Sides; j++) { float w = j * Mathf.PI * 2f / Sides; Vector3 o = s * Mathf.Cos(w) + u * Mathf.Sin(w); v.Add(at + o * Thick); n.Add(o); }
                if (i == 0) continue;
                for (int j = 0; j < Sides; j++)
                {
                    int p = (i - 1) * Sides + j, q = (i - 1) * Sides + (j + 1) % Sides;
                    tri.Add(p); tri.Add(q); tri.Add(p + Sides); tri.Add(q); tri.Add(q + Sides); tri.Add(p + Sides);
                }
            }
            rope.Clear();
            rope.SetVertices(v); rope.SetNormals(n); rope.SetTriangles(tri, 0);
        }
    }
}
