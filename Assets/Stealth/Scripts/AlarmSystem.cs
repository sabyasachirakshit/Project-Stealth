#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using UnityEngine;

namespace ProjectStealth
{
    /// Base-wide alarm. Only a button in a watchtower can start it: a guard has to get there and press it.
    /// Then the siren sounds, everyone searches, and the reaction force walks out of the guard house.
    public class AlarmSystem : MonoBehaviour
    {
        public static AlarmSystem Instance { get; private set; }

        public GuardAI[] guardPrefabs;
        [Tooltip("Inside the closed room of the guard house.")]
        public Transform[] spawnPoints;
        public Transform shutter;
        public float shutterRise = 2.7f;
        public Light[] warningLights;
        public AudioSource siren;
        public Vector3[] rally = new Vector3[2];
        public float duration = 45f;
        public int maxWaves = 2;

        public bool Active => timeLeft > 0f;
        /// The alarm itself is dead: buttons do nothing.
        public bool Offline { get; private set; }
        public bool CamerasOff { get; private set; }
        /// The cameras still run, but they report to the player.
        public bool CamerasHacked { get; private set; }
        public int TimesRaised { get; private set; }
        public GuardAI Runner { get; private set; }

        float timeLeft, spawnIn, shutterOpenUntil, shutterAt, nextRun;
        int waves;
        Vector3 position, shutterHome;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        void Awake()
        {
            Instance = this;
            timeLeft = shutterOpenUntil = shutterAt = nextRun = 0f;
            spawnIn = -1f;
            waves = TimesRaised = 0;
            Offline = CamerasOff = CamerasHacked = false;
            Runner = null;
            if (shutter) shutterHome = shutter.localPosition;
            foreach (var l in warningLights) l.enabled = false;
        }

        // ---------------------------------------------------------------- getting to a button

        /// A guard has seen the player. Someone runs for the nearest tower button.
        public void CallForAlarm(GuardAI who, Vector3 at)
        {
            if (Offline || Active || Time.time < nextRun || who.transform.position.y < -3f) return;
            if (Runner && Runner.State == GuardState.Runner) return;
            Runner = null;

            GuardAI best = null;
            AlarmButton button = null;
            {
                float cost = 1e9f;
                foreach (var g in GuardAI.All)
                {
                    if (!g.CanRun || g.transform.position.y < -3f || (g != who && Vector3.Distance(g.transform.position, who.transform.position) > 45f)) continue;
                    foreach (var b in AlarmButton.Buttons)
                    {
                        if (b.Broken) continue;
                        float c = Vector3.Distance(g.transform.position, b.stand.position) + (g == who ? 25f : g.State == GuardState.Combat ? 12f : 0f);
                        if (c < cost) { cost = c; best = g; button = b; }
                    }
                }
            }
            if (!best) return;
            nextRun = Time.time + 6f;
            Runner = best;
            best.RunForAlarm(button, at);
            Hud.Message("A guard is running for an alarm tower. Stop him!");
        }

        public void HandOver(GuardAI next) { Runner = next; }

        /// Called by the button in a tower, and by nothing else.
        public void Raise(Vector3 at)
        {
            position = at;
            if (Offline) { Hud.Message("He pressed the alarm, but it is dead"); return; }

            bool fresh = !Active;
            timeLeft = duration;
            foreach (var g in GuardAI.All) g.Alert(at);
            if (!fresh) return;

            TimesRaised++;
            Hud.Message("ALARM! The reaction force is leaving the guard house");
            siren.clip = Sfx.Get("Alarm");
            siren.loop = true;
            siren.Play();
            if (waves < maxWaves) spawnIn = 5f;
        }

        // ---------------------------------------------------------------- switching things off

        public void ShutDown() { ShutDownAlarm(); ShutDownCameras(); }

        /// Every tower at once, and every lamp turns green.
        public void SwitchOffTowers() { foreach (var b in AlarmButton.Buttons) b.SwitchOff(); }

        public void ShutDownAlarm()
        {
            Offline = true;
            timeLeft = 0f;
            spawnIn = -1f;
            siren.Stop();
            foreach (var l in warningLights) l.enabled = false;
            CheckObjective();
        }

        public void ShutDownCameras()
        {
            CamerasOff = true;
            CheckObjective();
        }

        public void HackCameras()
        {
            CamerasHacked = true;
            CheckObjective();
        }

        void CheckObjective() { if (Offline && (CamerasOff || CamerasHacked)) MissionManager.Instance.Complete(ObjectiveId.Security); }

        public void ButtonDown(bool wrecked)
        {
            int left = 0;
            foreach (var b in AlarmButton.Buttons) if (!b.Broken) left++;
            Hud.Message((wrecked ? "Alarm tower wrecked. " : "Alarm tower switched off. Its lamp is green now. ") + (left > 0 ? left + " left" : "That was the last one: the alarm is dead"));
            if (left == 0) ShutDownAlarm();
        }

        // ---------------------------------------------------------------- running

        void Update()
        {
            if (!MissionManager.Running) { if (siren.isPlaying) siren.Pause(); return; }
            MoveShutter();
            if (!Active) return;
            siren.UnPause();

            timeLeft -= Time.deltaTime;
            bool on = Mathf.Repeat(Time.time, 1f) < 0.5f;
            foreach (var l in warningLights) l.enabled = on;

            if (spawnIn > 0f)
            {
                spawnIn -= Time.deltaTime;
                if (spawnIn <= 0f) StartCoroutine(SendForce());
            }
            if (timeLeft > 0f) return;
            siren.Stop();
            foreach (var l in warningLights) l.enabled = false;
            Hud.Message("Alarm ended. Guards are returning to their posts");
        }

        void MoveShutter()
        {
            if (!shutter) return;
            float want = Time.time < shutterOpenUntil ? 1f : 0f;
            if (Mathf.Approximately(shutterAt, want)) return;
            shutterAt = Mathf.MoveTowards(shutterAt, want, Time.deltaTime / 1.8f);
            // rolls up into the box above the door
            shutter.localScale = new Vector3(1f, 1f - 0.94f * shutterAt, 1f);
            shutter.localPosition = shutterHome + Vector3.up * (shutterRise * 0.47f * shutterAt);
        }

        /// The reaction force gets ready behind the shutter, then comes out one by one.
        IEnumerator SendForce()
        {
            waves++;
            var force = new GuardAI[Mathf.Min(spawnPoints.Length, guardPrefabs.Length)];
            for (int i = 0; i < force.Length; i++)
            {
                Transform s = spawnPoints[i];
                GuardAI g = Instantiate(guardPrefabs[i], s.position, s.rotation);
                g.name = "Reaction force";
                g.mind = new GuardMind { temper = i % 2 == 0 ? Temper.Bold : Temper.Steady, skill = 0.75f };
                g.waypoints = new[] { s.position, rally[0], rally[1] };
                force[i] = g;
            }
            yield return null;
            shutterOpenUntil = Time.time + 14f;
            Sfx.Play("Shutter", shutter ? shutter.position : transform.position, 0.8f, 70f);
            yield return new WaitForSeconds(1.7f);
            foreach (var g in force)
            {
                if (g) g.Alert(position);
                yield return new WaitForSeconds(0.9f);
            }
        }
    }
}
