using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// Climbing over fences and up ladders, with both hands.
    public class PlayerClimb : MonoBehaviour
    {
        public bool Active { get; private set; }

        PlayerController player;
        CharacterController cc;
        float climbed, over;
        Vector3 face, wallPoint;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            cc = GetComponent<CharacterController>();
            Active = false;
        }

        /// There is something to climb, and nothing in the way.
        public bool Can { get; private set; }

        /// Shows what can be climbed here, and with go she starts. Returns the text to show, or null.
        public string Offer(bool go)
        {
            Can = false;
            foreach (var l in Ladder.All)
            {
                bool up = Near(l.bottom.position, 1.35f) && Vector3.Dot(transform.forward, l.Facing) > 0.2f;
                bool down = l.around ? Near(new Vector3(l.bottom.position.x, l.exit.position.y, l.bottom.position.z), 1.7f) : Near(l.exit.position, 1.0f) && Vector3.Dot(transform.forward, l.Facing) < 0.1f;
                if (!up && !down) continue;
                Can = true;
                if (go) StartCoroutine(Ladder_(l, up));
                return up ? l.upText : l.downText;
            }

            foreach (var w in WindowOpening.All)
            {
                if (Mathf.Abs(w.transform.position.y - transform.position.y) > 0.6f) continue;
                Vector3 at = w.transform.InverseTransformPoint(transform.position);
                if (Mathf.Abs(at.x) > w.width * 0.5f || Mathf.Abs(at.z) > 1.25f) continue;
                float side = at.z > 0f ? -1f : 1f;
                if (Vector3.Dot(transform.forward, w.transform.forward * side) < 0.55f) continue;
                if (!w.Landing(at.x, side, out Vector3 spot, out bool low)) return "Something stands behind this window";
                Can = true;
                if (go) StartCoroutine(Window(w, side, spot, low));
                return "E  Climb through the window";
            }

            Vector3 from = transform.position + Vector3.up * 0.95f;
            if (!Physics.Raycast(from, transform.forward, out RaycastHit hit, 1.45f, 1 << Layers.SeeThrough, QueryTriggerInteraction.Ignore)) return null;
            var fence = hit.collider.GetComponent<ClimbFence>();
            if (!fence) return null;
            if (fence.razor) return "Razor wire: find a plain fence or a hole";
            Can = true;
            if (go) StartCoroutine(Fence(fence, hit));
            return "E  Climb over";
        }

        bool Near(Vector3 p, float d) => Mathf.Abs(p.y - transform.position.y) < 1.1f && new Vector2(p.x - transform.position.x, p.z - transform.position.z).magnitude < d;

        void Begin()
        {
            Active = true;
            climbed = over = 0f;
            player.SetCrouch(false);
            player.controlsLocked = true;
            player.gravityOff = true;
            cc.enabled = false;
        }

        void End()
        {
            cc.enabled = true;
            player.controlsLocked = false;
            player.gravityOff = false;
            player.ReleaseLook();
            Active = false;
        }

        IEnumerator Fence(ClimbFence fence, RaycastHit hit)
        {
            Vector3 through = Vector3.ProjectOnPlane(-hit.normal, Vector3.up).normalized;
            float ground = transform.position.y, foot = fence.foot;
            Vector3 line = new Vector3(hit.point.x, 0f, hit.point.z);
            Vector3 near = line - through * 0.42f, far = line + through * 0.55f;
            // Something solid right behind the fence?
            Vector3 land = far + Vector3.up * (foot + 1f);
            if (Physics.CheckCapsule(land, land + Vector3.up * 0.7f, 0.28f, Layers.World, QueryTriggerInteraction.Ignore)) { Hud.Message("No room on the other side"); yield break; }

            Begin();
            face = through;
            wallPoint = line;
            float topY = foot + fence.height;
            Rattle(7f);
            // up, in four pulls
            Vector3 start = transform.position;
            int pulls = Mathf.Max(4, Mathf.RoundToInt(fence.height * 1.4f));
            float upTime = 0.375f * pulls;
            float high = topY - 1.05f;
            for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / upTime)
            {
                float steps = t * pulls, s = (Mathf.Floor(steps) + Mathf.SmoothStep(0f, 1f, Mathf.Repeat(steps, 1f))) / pulls;
                if (Mathf.Floor(steps) != Mathf.Floor((t - Time.deltaTime / upTime) * pulls) && t > 0.1f) Rattle(4.5f);
                climbed = s * (high - ground);
                Vector3 p = Vector3.Lerp(new Vector3(start.x, 0f, start.z), near, Mathf.Clamp01(t * 5f));
                transform.position = new Vector3(p.x, Mathf.Lerp(ground, high, s), p.z);
                player.LookAt(new Vector3(line.x, player.cam.transform.position.y + 0.35f, line.z) + through);
                yield return null;
            }
            // over the top
            for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / 0.75f)
            {
                over = Mathf.SmoothStep(0f, 1f, t);
                Vector3 p = Vector3.Lerp(near, far, over);
                transform.position = new Vector3(p.x, Mathf.Lerp(high, topY - 0.55f, Mathf.Sin(over * Mathf.PI * 0.62f)), p.z);
                player.LookAt(far + through * 1.6f + Vector3.up * (topY - 0.6f));
                yield return null;
            }
            // down the other side, hanging on for as long as possible
            Vector3 from = transform.position;
            float floor = Physics.Raycast(new Vector3(far.x, from.y + 0.3f, far.z), Vector3.down, out RaycastHit g, 12f, Layers.World, QueryTriggerInteraction.Ignore) ? g.point.y + 0.04f : ground;
            Rattle(5f);
            for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / 0.85f)
            {
                transform.position = new Vector3(from.x, Mathf.Lerp(from.y, floor, t * t * (1.6f - 0.6f * t)), from.z);
                player.LookAt(from + through * 3f + Vector3.up * Mathf.Lerp(0.2f, 1f - from.y + floor, t));
                yield return null;
            }
            transform.position = new Vector3(from.x, floor, from.z);
            Sfx.Play(Sfx.Any("Step", 4), transform.position, 0.6f, 20f);
            player.Shake(0.22f);
            Rattle(6f);
            End();
        }

        /// Hands on the sill, up, through feet last, and down on the other side.
        IEnumerator Window(WindowOpening w, float side, Vector3 spot, bool low)
        {
            Begin();
            Vector3 through = w.transform.forward * side, start = transform.position;
            Vector3 mid = w.transform.InverseTransformPoint(start);
            mid = w.transform.TransformPoint(new Vector3(Mathf.Clamp(mid.x, -w.width * 0.5f + 0.32f, w.width * 0.5f - 0.32f), 0f, 0f));
            Vector3 near = mid - through * 0.50f;
            face = through;
            onSill = true;
            wallPoint = new Vector3(mid.x, w.transform.position.y + w.sill, mid.z) - through * 0.12f;
            float ground = w.transform.position.y;
            Sfx.Play(Sfx.Any("Step", 4), transform.position, 0.3f, 14f);
            Noise.Emit(transform.position, 4f);
            for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / 0.5f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.position = Vector3.Lerp(start, new Vector3(near.x, ground + 0.22f, near.z), k);
                player.LookAt(mid + through * 1.6f + Vector3.up * (w.sill + 0.25f));
                yield return null;
            }
            for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / 0.85f)
            {
                over = t;
                float k = Mathf.SmoothStep(0f, 1f, t);
                Vector3 q = Vector3.Lerp(near, spot, k);
                // the head ducks under the top of the frame while it passes the wall
                q.y = Mathf.Lerp(ground + 0.22f, spot.y, Seg(k, 0.55f, 1f)) - 0.13f * Mathf.Sin(Mathf.Clamp01(k * 1.6f) * Mathf.PI);
                transform.position = q;
                player.LookAt(spot + through * 2.5f + Vector3.up * 1.25f);
                yield return null;
            }
            transform.position = spot;
            if (low) player.SetCrouch(true);
            Sfx.Play(Sfx.Any("Step", 4), transform.position, 0.35f, 16f);
            onSill = false;
            End();
        }

        bool onSill;
        static float Seg(float x, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        IEnumerator Ladder_(Ladder l, bool up)
        {
            Begin();
            face = l.Facing;
            Vector3 a = l.bottom.position, b = l.top.position, exit = l.exit.position, start = transform.position;
            float length = Vector3.Distance(a, b);
            if (!up)
                for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / 0.7f)
                {
                    over = 1f - t;
                    transform.position = Vector3.Lerp(start, b, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.25f);
                    player.LookAt(b + face * 0.8f + Vector3.up * 1.1f);
                    yield return null;
                }
            over = 0f;
            float next = 0f;
            for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime * 1.9f / length)
            {
                float k = up ? t : 1f - t;
                climbed = k * length;
                wallPoint = Vector3.Lerp(a, b, k) + face * 0.36f;
                transform.position = Vector3.Lerp(up && t < 0.08f ? start : a, up && t < 0.08f ? Vector3.Lerp(a, b, 0.08f) : b, up && t < 0.08f ? t / 0.08f : k);
                player.LookAt(transform.position + face + Vector3.up * (up ? 2.0f : 1.2f));
                if (t * length > next) { next += 0.55f; Sfx.Play(Sfx.Any("Step", 4), transform.position, 0.22f, 14f, 0.1f); Noise.Emit(transform.position, 3f); }
                yield return null;
            }
            if (up)
            {
                Vector3 from = transform.position;
                for (float t = 0f; t < 1f && !player.Dead; t += Time.deltaTime / 0.8f)
                {
                    over = t;
                    transform.position = Vector3.Lerp(from, exit, Mathf.SmoothStep(0f, 1f, t)) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.35f);
                    player.LookAt(exit + face * 2f + Vector3.up * 1.4f);
                    yield return null;
                }
                transform.position = exit + Vector3.up * 0.03f;
            }
            else transform.position = a + Vector3.up * 0.05f;
            End();
        }

        void Rattle(float noise)
        {
            Sfx.Play(Sfx.Any("Fence", 2), transform.position, 0.4f, 20f, 0.08f);
            Noise.Emit(transform.position, noise);
        }

        /// Called by PlayerWeapons while climbing.
        public void Pose(PlayerArms arms)
        {
            Transform view = arms.view;
            Vector3 u = Vector3.up, r = Vector3.Cross(u, face);
            float eye = view.position.y, swing = Mathf.Sin(climbed * 5.6f) * 0.17f;
            Vector3 wall = new Vector3(wallPoint.x, 0f, wallPoint.z);
            HandPose Grab(float side, float y)
            {
                Vector3 point = wall + r * (side * 0.21f) + u * y - face * 0.02f;
                Vector3 f = (u * 0.92f + face * 0.35f).normalized;
                return new HandPose { wrist = point - f * 0.085f - face * 0.03f, forward = f, palm = face, curl = 0.8f, index = 0.8f, thumb = 0.5f };
            }
            if (onSill)
            {
                HandPose Lean(float side)
                {
                    Vector3 f = (face * 0.96f - u * 0.10f + r * (side * -0.10f)).normalized, down2 = Vector3.ProjectOnPlane(-u, f).normalized;
                    return new HandPose { wrist = wallPoint + r * (side * 0.24f) - f * 0.07f + u * 0.055f, forward = f, palm = down2, curl = 0.30f, index = 0.26f, thumb = 0.25f };
                }
                float gone = Mathf.InverseLerp(0.35f, 0.75f, over);
                arms.Apply(HandPose.Lerp(Lean(1f), arms.Away(true), gone), HandPose.Lerp(Lean(-1f), arms.Away(false), gone));
                return;
            }
            float down = over * 0.45f;
            var right = HandPose.Lerp(Grab(1f, eye + 0.02f + swing - down), arms.Away(true), Mathf.InverseLerp(0.55f, 1f, over));
            var left = HandPose.Lerp(Grab(-1f, eye + 0.02f - swing - down), arms.Away(false), Mathf.InverseLerp(0.55f, 1f, over));
            arms.Apply(right, left);
        }
    }
}
