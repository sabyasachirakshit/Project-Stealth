using UnityEngine;

namespace ProjectStealth
{
    /// What only happens on Hard and Veteran: a loud shot wakes the whole base, and one suspicious thing starts a real hunt.
    public partial class GuardAI
    {
        float huntAt = -1f, searchLimit = -1f;
        Vector3 huntPlace;
        static float heardAt = -99f, toldAt = -99f;
        static Vector3 heardFrom;

        void ResetTough() { huntAt = searchLimit = -1f; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetToughAll() { heardAt = toldAt = -99f; }
        /// An unsilenced shot or an explosion. Everybody comes to look where it was.
        public static void BaseHears(Vector3 at)
        {
            if (!GameSettings.Tough || Blind) return;
            if (Time.time - heardAt < 1.5f && (at - heardFrom).sqrMagnitude < 25f) return; // one burst is one noise
            heardAt = Time.time; heardFrom = at;
            GuardAI near = null; float best = 999f;
            int coming = 0;
            foreach (var g in All)
            {
                if (g.paused || !g.Active || g.State == GuardState.Combat || g.State == GuardState.Runner || !g.SameLevel(at)) continue;
                float d = Vector3.Distance(g.transform.position, at);
                if (d < best && g.State != GuardState.Sleep) { best = d; near = g; }
                g.huntPlace = at + Blur(3f + d * 0.05f);
                if (g.huntAt < 0f) g.huntAt = Time.time + 0.25f + Random.value * 0.6f + d * 0.012f; // the sound and the thought take their time
                coming++;
            }
            if (coming == 0 || Time.time - toldAt < 25f) return;
            toldAt = Time.time;
            Hud.Message("The whole base heard that shot. They are coming to look!");
            if (near && Squad.Instance) Squad.Instance.Say(near, "Gunfire! Everyone to that position!");
        }

        void Hunt()
        {
            if (huntAt < 0f || Time.time < huntAt) return;
            huntAt = -1f;
            if (State == GuardState.Search) { memory.Heard(huntPlace, 0.75f); focus = huntPlace; waitLeft = 0f; stateTime = 0f; Go(focus, runSpeed); }
            else Alert(huntPlace);
            searchLimit = mind.SearchTime * 1.4f;
        }

        /// He found nothing where the noise was. On Hard he does not walk away: he and his friends turn the place over.
        void TurnOver(Vector3 place)
        {
            int helpers = GameSettings.Difficulty == Difficulty.Veteran ? 5 : 3;
            memory.Heard(place, 0.62f);
            Enter(GuardState.Search);
            searchLimit = GameSettings.Difficulty == Difficulty.Veteran ? 80f : 55f;
            Awareness = Mathf.Max(Awareness, 0.6f);
            StayWary(180f);
            Go(Squad.Instance ? Squad.Instance.SearchNext(this) : place + Blur(8f), runSpeed * 0.9f);
            if (Squad.Instance) Squad.Instance.Say(this, "Something is wrong here. Search everything!");
            for (int n = 0; n < helpers; n++)
            {
                GuardAI pick = null; float best = 75f;
                foreach (var g in All)
                {
                    if (g == this || g.paused || g.State != GuardState.Patrol || g.holdPosition || g.seated || !SameLevel(g.transform.position)) continue;
                    float d = Vector3.Distance(g.transform.position, place);
                    if (d < best) { best = d; pick = g; }
                }
                if (!pick) break;
                pick.Alert(place + Blur(5f));
                pick.searchLimit = searchLimit;
            }
        }
    }
}
