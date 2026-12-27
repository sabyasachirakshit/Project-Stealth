using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// Rest the gun on a wall, a crate, a window sill or against a corner: hardly any recoil, but you cannot walk.
    [DefaultExecutionOrder(-10)]
    public class PlayerMount : MonoBehaviour
    {
        public bool Active { get; private set; }
        /// 0 to 1, for recoil, spread and sway.
        public float Hold { get; private set; }

        PlayerController player;
        PlayerWeapons guns;

        void Awake() { player = GetComponent<PlayerController>(); guns = GetComponent<PlayerWeapons>(); Active = false; Hold = 0f; }

        float over = -1f, ahead;   // height of the thing the gun lies on, -1 = leaning on a corner
        bool ducked;

        /// 1 while the gun really lies on something.
        public float Lying => over >= 0f ? Hold : 0f;

        /// Is there something here to lean the gun on?
        public bool Find(out Vector3 shift)
        {
            shift = Vector3.zero;
            over = -1f;
            if (player.PlanarSpeed > 0.6f || player.Dead || player.Prone) return false;
            float eye = player.Crouched ? 0.91f : 1.66f, foot = transform.position.y;
            Vector3 f = transform.forward, r = transform.right, head = transform.position + Vector3.up * eye, tall = transform.position + Vector3.up * 1.56f;

            // A sill, a wall or a crate straight ahead, open above. You get down behind it.
            for (float d = 0.40f; d < 1.15f; d += 0.08f)
            {
                Vector3 above = tall + f * d;
                if (Physics.Linecast(tall, above, Layers.World, QueryTriggerInteraction.Ignore)) break;
                if (!Physics.Raycast(above, Vector3.down, out RaycastHit top, 1.15f, Layers.World, QueryTriggerInteraction.Ignore) || top.normal.y < 0.6f) continue;
                float high = top.point.y - foot;
                if (high < 0.42f || high > 1.42f || Physics.Raycast(top.point + Vector3.up * 0.16f, f, 1.0f, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                over = high;
                ahead = d;
                return true;
            }
            // The edge of a wall: solid on one side, open in the middle.
            if (Physics.Raycast(head, f, 1.6f, Layers.World, QueryTriggerInteraction.Ignore)) return false;
            foreach (float s in new[] { 1f, -1f })
                if (Physics.Raycast(head + r * (0.42f * s), f, 1.0f, Layers.World, QueryTriggerInteraction.Ignore) || Physics.Raycast(head + f * 0.55f, r * s, 0.45f, Layers.World, QueryTriggerInteraction.Ignore))
                {
                    shift = new Vector3(-0.06f * s, 0f, 0.08f);
                    return true;
                }
            return false;
        }

        /// Called while nothing else wants to use the prompt. Returns the text to show, or null.
        public string Offer(Keyboard kb)
        {
            if (Active)
            {
                if (kb.zKey.wasPressedThisFrame) { Leave(); return null; }
                return "Z  Lift the gun";
            }
            if (!guns.HandsFree || !Find(out Vector3 shift)) return null;
            if (kb.zKey.wasPressedThisFrame) Rest(shift);
            return "Z  Rest the gun here";
        }

        public void Rest(Vector3 shift)
        {
            Active = true;
            ducked = false;
            if (over >= 0f && !player.Crouched && over < 1.36f) { player.SetCrouch(true); ducked = true; }
            player.Rest(shift, 48f, 28f);
            Sfx.Play2D("PhoneDown", 0.55f);
            Noise.Emit(transform.position, 2f);
        }

        public void Leave()
        {
            if (!Active) return;
            Active = false;
            player.Rest(Vector3.zero, 0f, 0f);
            player.Peek = 0f;
            if (ducked) player.SetCrouch(false);
            ducked = false;
            Sfx.Play2D("Draw", 0.3f);
        }

        void Update()
        {
            Hold = Mathf.MoveTowards(Hold, Active ? 1f : 0f, Time.deltaTime * 5f);
            if (Active && over >= 0f)
            {
                // Only your eyes and the gun show above the edge. Everything else stays behind it.
                float eye = over + Mathf.Lerp(0.235f, 0.165f, guns.AimShare);
                player.Shift(new Vector3(0f, eye - (player.Crouched ? 0.91f : 1.66f), Mathf.Clamp(ahead - 0.36f, -0.05f, 0.40f)));
                player.Peek = eye;
            }
            if (!Active) return;
            var kb = Keyboard.current;
            bool walk = kb != null && (kb.wKey.isPressed || kb.aKey.isPressed || kb.sKey.isPressed || kb.dKey.isPressed || kb.spaceKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame);
            if (walk || player.Dead || player.controlsLocked || player.gravityOff || guns.lowered || !MissionManager.Running) Leave();
        }
    }
}
