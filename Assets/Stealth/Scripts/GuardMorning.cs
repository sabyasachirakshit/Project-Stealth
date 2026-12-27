using UnityEngine;

namespace ProjectStealth
{
    /// Sleeping men do not sleep for ever: a loud shot gets them out of bed, and so does the sun.
    public partial class GuardAI
    {
        float wakeHour = -1f;
        bool calmly;

        void ResetMorning() { wakeHour = -1f; calmly = false; }

        /// While he sleeps. Everybody has his own hour, between five and a quarter to six.
        void Morning()
        {
            if (huntAt >= 0f && Time.time >= huntAt)
            {
                huntAt = -1f;
                Alert(huntPlace); // wakes him, and he runs there
                searchLimit = mind.SearchTime * 1.4f;
                return;
            }
            var day = DayCycle.Instance;
            if (!day) return;
            if (wakeHour < 0f) wakeHour = 5.05f + Mathf.Abs(Mathf.Sin(transform.position.x * 12.9f + transform.position.z * 4.1f)) * 0.7f;
            if (day.Hour < wakeHour || day.Hour >= 19f) return;
            calmly = true;
            WakeUp(bedside + transform.forward * 3f, false);
        }

        /// Up, a stretch, and to work. Returns true if there is nothing to worry about.
        bool GoodMorning()
        {
            if (!calmly) return false;
            calmly = false;
            Enter(GuardState.Patrol);
            waypoint = 0; waitLeft = 0f;
            if (waypoints != null && waypoints.Length > 0) Go(waypoints[waypoint], patrolSpeed);
            if (Squad.Instance) Squad.Instance.Say(this, "Good morning. Time to get up.", "Radio");
            return true;
        }
    }
}
