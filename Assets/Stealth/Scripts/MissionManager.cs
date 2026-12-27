#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProjectStealth
{
    public enum ObjectiveId { Security, Intel, Charge, Extract, Lamps, Plans, Soup, Key, Radar, Launcher }
    public enum MissionState { Briefing, Playing, Paused, Dying, Won, Failed, Cutscene, Menu }

    [Serializable]
    public class Objective
    {
        public ObjectiveId id;
        public string text;
        public Transform marker;
        [Tooltip("Not needed to win. Counts for the rating.")]
        public bool optional;
        [NonSerialized] public bool done;
        /// Can never be done any more. Only optional ones: a lost main objective ends the mission.
        [NonSerialized] public bool failed;
    }

    [DefaultExecutionOrder(-200)] // first of all, so nothing is left over from the last attempt
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }
        public static bool Playing => Instance && Instance.State == MissionState.Playing;
        /// True while the world moves: playing, or watching yourself fall.
        public static bool Running => Instance && (Instance.State == MissionState.Playing || Instance.State == MissionState.Dying);
        /// Used by the self-test only.
        public static bool Invincible, Testing;
        public static float Absorbed; // damage that would have been taken during a test

        public string missionName = "OPERATION COLD WIRE";
        [TextArea(3, 8)] public string briefing;
        public Objective[] objectives;
        public float extractRadius = 5f;

        [Tooltip("Played once, before the first attempt.")]
        public Cutscene opening;
        static bool seenBriefing;

        public MissionState State { get; private set; }
        public string FailReason { get; private set; }
        public float Elapsed { get; private set; }

        [NonSerialized] public int kills, knockouts, takedowns, timesSpotted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; Invincible = Testing = GuardAI.Blind = seenBriefing = false; }

        void Awake()
        {
            Instance = this;
            FreshStart.Run();
            DeathPrompt = Black = false;
            kills = knockouts = takedowns = timesSpotted = 0;
            Elapsed = 0f;
            FailReason = "";
            foreach (var o in objectives) o.done = o.failed = false;
            if (Testing) { SetState(MissionState.Briefing); return; }
            // a new attempt starts with the films again; Space skips them
            again = seenBriefing && opening;
            SetState(again ? MissionState.Cutscene : seenBriefing || !welcome ? MissionState.Playing : MissionState.Menu);
        }

        bool again;
        void Start() { if (again) opening.Play(PlayArrival); }

        [Tooltip("The films outside: the parachute and the way home.")]
        public Film film;
        [Tooltip("The welcome screen.")]
        public MainMenu welcome;

        /// "Play" in the welcome screen: first the film, then the mission.
        public void Begin()
        {
            if (State != MissionState.Menu) return;
            seenBriefing = true;
            if (!opening) { SetState(MissionState.Playing); return; }
            SetState(MissionState.Cutscene);
            opening.Play(PlayArrival);
        }

        /// The flight and the parachute, and then you are there.
        public void PlayArrival()
        {
            if (!film) { SetState(MissionState.Playing); return; }
            SetState(MissionState.Cutscene);
            film.Arrive(() => SetState(MissionState.Playing));
        }

        /// You are in. The last film, and then it is over.
        public void Board()
        {
            if (State != MissionState.Playing || !ReadyToExtract) return;
            foreach (var o in objectives) if (o.id == ObjectiveId.Extract) o.done = true;
            if (!film) { SetState(MissionState.Won); return; }
            SetState(MissionState.Cutscene);
            film.Leave(() => SetState(MissionState.Won));
        }

        /// Back to the welcome screen.
        public void ToMenu() { seenBriefing = false; Restart(); }

        public static void ForgetBriefing() { seenBriefing = false; }

        /// Shows the briefing again and then goes on. Used by the self-test.
        public void PlayOpening() { SetState(MissionState.Cutscene); opening.Play(() => SetState(MissionState.Playing)); }

        void OnDestroy() { Time.timeScale = 1f; AudioListener.pause = false; }

        void SetState(MissionState s)
        {
            State = s;
            Time.timeScale = s == MissionState.Playing || s == MissionState.Dying || s == MissionState.Cutscene || s == MissionState.Menu ? 1f : 0f;
            AudioListener.pause = s == MissionState.Paused; // complete silence
            bool play = s == MissionState.Playing || s == MissionState.Dying || s == MissionState.Cutscene;
            Cursor.lockState = play ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !play;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            bool confirm = kb.spaceKey.wasPressedThisFrame;

            switch (State)
            {
                case MissionState.Briefing:
                    if (confirm) SetState(MissionState.Playing);
                    break;
                case MissionState.Paused:
                    if (kb.escapeKey.wasPressedThisFrame && !(welcome && welcome.Reading)) SetState(MissionState.Playing); // the menu does the rest
                    break;
                case MissionState.Dying:
                    dead += Time.deltaTime;
                    if (dead > 1.6f && !DeathPrompt) { DeathPrompt = true; GuardAI.SendAvenger(PlayerController.Instance.transform.position); }
                    if (DeathPrompt && confirm) Restart();
                    break;
                case MissionState.Won:
                case MissionState.Failed:
                    if (confirm) Restart();
                    break;
                case MissionState.Playing:
                    Elapsed += Time.deltaTime;
                    if (kb.escapeKey.wasPressedThisFrame && !CctvComputer.Current && !BombScreen.Open) SetState(MissionState.Paused);
                    break;
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !Testing && State == MissionState.Playing) SetState(MissionState.Paused);
        }

        public bool ReadyToExtract
        {
            get
            {
                foreach (var o in objectives) if (o.id != ObjectiveId.Extract && !o.optional && !o.done) return false;
                return true;
            }
        }

        public void Complete(ObjectiveId id)
        {
            bool ready = ReadyToExtract, extra = false;
            foreach (var o in objectives) if (o.id == id && !o.done && !o.failed) { o.done = true; extra = o.optional; if (extra) Hud.Message("Optional objective done: " + o.text); }
            if (extra) Sfx.Play2D("Access", 0.5f);
            if (ReadyToExtract && !ready) { Sfx.Play2D("Film10", 0.9f, 0f); Hud.Message("Pilot: \"Ghost, this is your ride. I am heading for the jungle clearing, east of the base. Come and find me.\""); }
        }

        /// What an optional objective needed is gone. The mission goes on without it.
        public void Lose(ObjectiveId id, string why)
        {
            foreach (var o in objectives)
            {
                if (o.id != id || o.done || o.failed) continue;
                o.failed = true;
                Hud.Message(why);
                Hud.Message("Optional objective failed: " + o.text);
                Sfx.Play2D("Wrong", 0.6f);
            }
        }

        public void Spotted() { timesSpotted++; }

        /// You are dead, but the world goes on. Enter starts again.
        public bool DeathPrompt { get; private set; }
        /// Somebody made sure. Nothing left to see.
        public bool Black { get; private set; }
        float dead;

        public void BeginDying() { dead = 0f; DeathPrompt = false; SetState(MissionState.Dying); }
        public void Executed() { Black = true; DeathPrompt = true; }

        /// Something the mission needs is gone for ever.
        public void Ruin(string what)
        {
            if (State != MissionState.Playing) return;
            StartCoroutine(Ruined(what));
        }

        bool ruined;
        System.Collections.IEnumerator Ruined(string what)
        {
            if (ruined) yield break;
            ruined = true;
            Hud.Message(what);
            yield return new WaitForSeconds(2.2f); // long enough to see what you have done
            if (Testing) { Hud.Message("Mission would have failed: " + what); LastRuin = what; ruined = false; yield break; }
            Fail(what);
        }
        public static string LastRuin; // self-test
        public void StartNow() { SetState(MissionState.Playing); }
        public void Resume() { if (State == MissionState.Paused || State == MissionState.Briefing) SetState(MissionState.Playing); }
        public void PauseNow() { if (State == MissionState.Playing) SetState(MissionState.Paused); }
        public void RestartMission() { Restart(); }

        public void Fail(string reason)
        {
            if (State != MissionState.Playing && State != MissionState.Dying) return;
            FailReason = reason;
            SetState(MissionState.Failed);
        }

        /// Optional objectives done and in total.
        public (int done, int all) Extras { get { int d = 0, a = 0; foreach (var o in objectives) if (o.optional) { a++; if (o.done) d++; } return (d, a); } }

        public string Rating
        {
            get
            {
                if (AlarmSystem.Instance.TimesRaised == 0 && timesSpotted == 0) return kills == 0 ? "PHANTOM" : "GHOST";
                if (AlarmSystem.Instance.TimesRaised == 0) return "PROFESSIONAL";
                return AlarmSystem.Instance.TimesRaised == 1 ? "OPERATIVE" : "ONE-MAN ARMY";
            }
        }

        void Restart()
        {
            Time.timeScale = 1f;
            FreshStart.Run();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
