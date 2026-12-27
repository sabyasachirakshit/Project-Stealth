using UnityEngine;

namespace ProjectStealth
{
    /// A computer that switches one part of the base off, or shows you where the guards are.
    public class ConsoleInteractable : Interactable
    {
        public enum Kind { Alarm, Cameras, Lights, Tracker }

        public Kind kind;
        public Renderer screen;
        public Material doneMaterial;

        bool used;

        void Awake() { used = false; }

        public override bool Available
        {
            get
            {
                if (used) return false;
                var a = AlarmSystem.Instance;
                return !(kind == Kind.Alarm && a.Offline) && !(kind == Kind.Cameras && a.CamerasOff);
            }
        }

        public static void LightsOut(Vector3 from)
        {
            StealthLight.CutPower();
            if (Squad.Instance) Squad.Instance.PowerCut(from);
            foreach (var p in Object.FindObjectsByType<ReflectionProbes>()) p.Refresh();
            Sfx.Play2D("PowerDown", 0.8f);
            Hud.Message("Lamps and building lights are out. The computers still have power");
            MissionManager.Instance.Complete(ObjectiveId.Lamps);
        }

        public override void Use(PlayerController player)
        {
            used = true;
            Sfx.Play2D("Confirm", 0.6f);
            if (screen && doneMaterial) screen.sharedMaterial = doneMaterial;
            switch (kind)
            {
                case Kind.Alarm:
                    AlarmSystem.Instance.ShutDownAlarm();
                    AlarmSystem.Instance.SwitchOffTowers();
                    Hud.Message("Alarm switched off. All tower lamps are green now, and guards may notice");
                    break;
                case Kind.Cameras:
                    AlarmSystem.Instance.ShutDownCameras();
                    Hud.Message("All CCTV cameras are off");
                    break;
                case Kind.Lights:
                    LightsOut(player.transform.position);
                    break;
                case Kind.Tracker:
                    foreach (var g in GuardAI.All) g.Tag();
                    Hud.Message("Guard tracking copied: every guard is marked");
                    break;
            }
        }
    }
}
