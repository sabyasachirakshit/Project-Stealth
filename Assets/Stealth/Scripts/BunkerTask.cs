#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using System.Linq;
using UnityEngine;

namespace ProjectStealth
{
    /// Something extra to do under the ground: photograph the plans, or put the guards to sleep with their own dinner.
    public class BunkerTask : Interactable
    {
        public ObjectiveId objective;
        public Light flash;
        [Tooltip("What this needs: the soup pot, the table with the plans.")]
        public Breakable[] needs;
        bool done, finished;
        float sprinkle;

        void Awake() { done = finished = false; sprinkle = 0f; if (flash) flash.enabled = false; }
        public override bool Available => !done;

        /// The pot is gone, and the soup with it.
        void Update()
        {
            if (!done && objective == ObjectiveId.Soup && PlayerInteractor.Holding(this) && Time.time > sprinkle)
            {
                sprinkle = Time.time + 0.07f;
                Fx.Burst(transform.position + Vector3.up * 0.10f, Vector3.down, new Color(1f, 1f, 1f, 0.8f), 3, 0.15f, 0.012f, 0.45f, 0.5f);
            }
            if (finished || needs == null || needs.Length == 0 || !MissionManager.Running) return;
            foreach (var n in needs)
            {
                if (n && !n.Broken) continue;
                finished = done = true;
                StopAllCoroutines();
                if (shooting) { Busy = shooting = false; PlayerController.Instance.GetComponent<PlayerWeapons>().StopHandling(); }
                if (flash) flash.enabled = false;
                MissionManager.Instance.Lose(objective, objective == ObjectiveId.Soup ? "The soup is spilled all over the floor" : "The missile plans are burnt");
                return;
            }
        }

        public override void Use(PlayerController player)
        {
            done = true;
            if (objective == ObjectiveId.Soup) { Sfx.Play2D("Pickup", 0.5f); Hud.Message("Sleeping powder is in the soup. Give it half a minute"); StartCoroutine(Dinner()); }
            else StartCoroutine(Photos());
        }

        /// Your hands are busy and your eyes are on the table.
        public static bool Busy { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Busy = false; }
        protected override void OnDisable() { base.OnDisable(); if (shooting) Busy = shooting = false; }
        bool shooting;

        /// Gun away, phone out, three pictures, phone away, gun out again.
        IEnumerator Photos()
        {
            var p = PlayerController.Instance;
            var guns = p.GetComponent<PlayerWeapons>();
            Vector3 paper = transform.position + Vector3.down * 0.08f;
            Busy = shooting = true;
            guns.Handle(PlayerWeapons.Gadget.Phone);
            float took = 0f, length = PlayerWeapons.PhoneTime, health = p.Health;
            int pictures = 0;
            float yaw = p.transform.eulerAngles.y, pitch = Mathf.DeltaAngle(0f, p.cam.transform.eulerAngles.x);
            while (took < length)
            {
                took += Time.deltaTime;
                if (!guns.Handling && took < length * 0.9f || p.Dead || p.Health < health - 1f && pictures < 3)
                {
                    // somebody spoiled it
                    Busy = shooting = done = false;
                    guns.StopHandling();
                    if (flash) flash.enabled = false;
                    if (!p.Dead) Hud.Message("Interrupted. Photograph the plans again");
                    yield break;
                }
                // the eyes go to the plans, and a little further along the table for every picture
                Vector3 to = paper + transform.right * (pictures == 0 ? -0.10f : pictures == 1 ? 0.12f : 0f) - p.cam.transform.position;
                float k = 1f - Mathf.Exp(-6f * Time.deltaTime);
                var want = Quaternion.LookRotation(to).eulerAngles;
                yaw = Mathf.LerpAngle(yaw, want.y, k); pitch = Mathf.LerpAngle(pitch, Mathf.Min(62f, Mathf.DeltaAngle(0f, want.x)), k);
                p.Face(yaw, pitch);
                if (pictures < 3 && took > PlayerWeapons.PhoneShots[pictures])
                {
                    pictures++;
                    Sfx.Play2D("Photo", 0.9f, 0.04f);
                    if (flash) flash.enabled = true;
                    yield return new WaitForSeconds(0.07f);
                    took += 0.07f;
                    if (flash) flash.enabled = false;
                    if (pictures == 3) { finished = true; MissionManager.Instance.Complete(objective); }
                }
                yield return null;
            }
            Busy = shooting = false;
        }

        IEnumerator Dinner()
        {
            yield return new WaitForSeconds(18f);
            foreach (var g in GuardAI.All.Where(x => x.transform.position.y < -3f && x.Active && x.State == GuardState.Patrol).OrderBy(x => Vector3.Distance(x.transform.position, transform.position)).ToArray())
            {
                yield return new WaitForSeconds(Random.Range(2f, 5f));
                if (!g || !g.Active || g.State != GuardState.Patrol) continue;
                Sfx.Play("Snore", g.HeadPosition, 0.6f, 14f);
                g.KnockOut(Vector3.zero);
            }
            finished = true;
            Hud.Message("The soup works. It is quiet down here now");
            MissionManager.Instance.Complete(objective);
        }
    }
}
