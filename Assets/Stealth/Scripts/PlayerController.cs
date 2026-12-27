#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// First-person movement, health, and how visible/noisy the player is.
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-20)]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        [Header("References")]
        public Transform head;
        public Camera cam;
        public Camera weaponCamera;

        [Header("Movement")]
        public float walkSpeed = 3.5f;
        public float sprintSpeed = 6.2f;
        public float crouchSpeed = 1.9f;
        public float crawlSpeed = 0.95f;
        public float jumpHeight = 0.95f;
        public float mouseSensitivity = 0.08f;

        [Header("Noise radius in metres")]
        public float walkNoise = 5f;
        public float sprintNoise = 13f;
        public float crouchNoise = 1.2f;

        [Header("Health")]
        public float maxHealth = 100f;

        public float Health { get; private set; }
        public bool Dead { get; private set; }
        public bool Crouched { get; private set; }
        /// Flat on your belly. Counts as crouched for everything that only asks whether you are down.
        public bool Prone { get; private set; }
        public bool Sprinting { get; private set; }
        public float LightLevel { get; private set; }
        public float Visibility { get; private set; }
        public Vector3 Velocity { get; private set; }
        static readonly int Feet = Shader.PropertyToID("_PlayerFeet"); // grass gives way
        public float DamageFlash { get; private set; }
        public float DamageAngle { get; private set; }
        public float PlanarSpeed { get; private set; }
        public float DeathFade { get; private set; }
        /// Somebody pushes your body with his boot.
        [System.NonSerialized] public float Nudged;
        public Vector2 LookDelta { get; private set; }

        // Set by other player components.
        [System.NonSerialized] public float speedMultiplier = 1f;
        [System.NonSerialized] public float lookMultiplier = 1f;
        [System.NonSerialized] public bool controlsLocked;
        [System.NonSerialized] public bool gravityOff;

        public Vector3 ChestPosition => transform.position + Vector3.up * (cc.height * 0.62f);
        public Vector3 HeadPosition => transform.position + Vector3.up * (Peek > 0f ? Peek : cc.height * 0.93f);
        /// Height of the eyes while they look over an edge, 0 = not doing that.
        [System.NonSerialized] public float Peek;
        public Vector3 GunPosition => cam.transform.position + cam.transform.forward * 0.6f - Vector3.up * 0.12f;

        const float StandHeight = 1.8f, CrouchHeight = 1.05f, ProneHeight = 0.56f;

        CharacterController cc;
        float pitch, yaw, verticalSpeed, stepDistance, lightTimer, recoilPitch, exposed, shake, viewDrop, viewDropTarget, heartbeat;
        float recoilKeep = 0.25f, recoilRecover = 7f;
        Vector2 recoilTarget;
        bool lookOverride;
        Vector3 restShift, restNow;
        float restYaw, restPitch, restSide, restUp;
        Vector3 lookTarget;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; }

        void Awake()
        {
            Instance = this;
            cc = GetComponent<CharacterController>();
            wide = cc.radius; stepUp = cc.stepOffset; slopeUp = cc.slopeLimit; eyeHigh = cc.height; heldC = -1f; standAfter = false;
            Health = maxHealth;
            Dead = Crouched = Prone = Sprinting = controlsLocked = gravityOff = lookOverride = false;
            speedMultiplier = lookMultiplier = 1f;
            pitch = verticalSpeed = stepDistance = recoilPitch = DamageFlash = exposed = shake = viewDrop = viewDropTarget = DeathFade = heartbeat = 0f;
            recoilTarget = Vector2.zero;
            restShift = restNow = Vector3.zero; air = blocked = 0f; Freed = 0;
            restSide = restUp = Peek = 0f;
            slide = -1f;
            ran = nextBreath = 0f;
            eyeBlend = 0f; eyeAway = running = false;
            yaw = transform.eulerAngles.y;
            Visibility = 0.4f;
        }

        Vector3 firm;

        void Update()
        {
            DamageFlash = Mathf.MoveTowards(DamageFlash, 0f, Time.deltaTime * 0.9f);
            shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 1.4f);
            exposed = Mathf.MoveTowards(exposed, 0f, Time.deltaTime * 0.45f);
            if (!MissionManager.Playing || Dead || BulletCam.On) return;

            Look();
            if (!gravityOff) Move(); else peak = float.MinValue; // on a ladder or in a takedown
            if (cc.isGrounded && transform.position.y > -20f) firm = transform.position;
            else if (transform.position.y < -40f) // slipped through the ground: back to the last firm place
            {
                cc.enabled = false; transform.position = firm + Vector3.up * 0.6f; cc.enabled = true;
                verticalSpeed = 0f; peak = float.MinValue;
            }
            Stance();
            UpdateVisibility();

            if (Health < 35f)
            {
                heartbeat -= Time.deltaTime;
                if (heartbeat <= 0f) { heartbeat = 1.05f; Sfx.Play2D("Heartbeat", 0.55f); }
            }
        }

        void Look()
        {
            LookDelta = Vector2.zero;
            if (lookOverride)
            {
                Vector3 to = lookTarget - head.position;
                float k = 1f - Mathf.Exp(-9f * Time.deltaTime);
                yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, k);
                pitch = Mathf.Lerp(pitch, -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, k);
            }
            else if (!controlsLocked && Mouse.current != null)
            {
                Vector2 d = Mouse.current.delta.ReadValue() * mouseSensitivity * lookMultiplier * GameSettings.Sensitivity;
                LookDelta = d;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            }
            if (restSide > 0f) // the gun lies on something and only swings so far
            {
                yaw = restYaw + Mathf.Clamp(Mathf.DeltaAngle(restYaw, yaw), -restSide, restSide);
                pitch = Mathf.Clamp(pitch, restPitch - restUp, restPitch + restUp);
            }
            // The kick itself is quick but not instant; most of it settles back, the rest stays.
            Vector2 step = recoilTarget * (1f - Mathf.Exp(-Time.deltaTime * 38f));
            recoilTarget -= step;
            recoilPitch += step.y * (1f - recoilKeep);
            pitch = Mathf.Clamp(pitch - step.y * recoilKeep, -85f, 85f);
            yaw += step.x;
            recoilPitch = Mathf.Lerp(recoilPitch, 0f, 1f - Mathf.Exp(-Time.deltaTime * recoilRecover));
            float s = shake * shake * 3.5f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            head.localRotation = Quaternion.Euler(pitch - recoilPitch + (Mathf.PerlinNoise(Time.time * 24f, 0f) - 0.5f) * s,
                (Mathf.PerlinNoise(0f, Time.time * 24f) - 0.5f) * s, (Mathf.PerlinNoise(Time.time * 19f, 7f) - 0.5f) * s + 5.5f * SlideShare + (Prone ? 2.2f * Mathf.Sin(stepDistance * Mathf.PI * 2f) * Mathf.Clamp01(PlanarSpeed / crawlSpeed) : 0f));
        }

        /// Leans on something: moves the eye there and limits how far you can turn. Zero to let go.
        public void Rest(Vector3 shift, float side, float up)
        {
            restShift = shift; restSide = side; restUp = up;
            restYaw = yaw; restPitch = Mathf.Clamp(pitch, -20f, 20f);
        }

        public void Shift(Vector3 to) { restShift = to; }

        Vector3 eyeGoal;
        float eyeBlend;
        bool eyeAway;

        /// Moves your eyes to a place in the world for a moment, as if you lean or step in. Never through a wall.
        public void EyeAt(Vector3 point) { eyeGoal = eyeAway ? Vector3.Lerp(eyeGoal, point, 1f - Mathf.Exp(-7f * Time.deltaTime)) : point; eyeAway = true; }
        public void EyeHome() { eyeAway = false; }

        public void LookAt(Vector3 point) { lookOverride = true; lookTarget = point; }
        public void ReleaseLook() { lookOverride = false; }
        public void DropView(float metres) { viewDropTarget = metres; }
        public void Shake(float amount) { shake = Mathf.Clamp(Mathf.Max(shake, amount * 1.4f), 0f, 1.6f); }
        public void Face(float newYaw, float newPitch) { yaw = newYaw; pitch = newPitch; }

        /// Firing gives your position away for a moment.
        public void Expose(float amount) { exposed = Mathf.Max(exposed, amount); }

        /// up and side in degrees. keep = the share you have to pull back down yourself. recover = how fast the rest comes back.
        public void AddRecoil(float up, float side, float keep = 0.25f, float recover = 7f)
        {
            recoilTarget += new Vector2(side, up);
            recoilKeep = keep;
            recoilRecover = recover;
        }

        void Move()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            Vector2 input = Vector2.zero;
            bool wantsSprint = false;
            if (!controlsLocked)
            {
                if (kb.wKey.isPressed) input.y += 1f;
                if (kb.sKey.isPressed) input.y -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                input = Vector2.ClampMagnitude(input, 1f);
                // One press and you run, until you stop, aim or duck. Press again to walk.
                if (kb.leftShiftKey.wasPressedThisFrame) running = !running || !Sprinting && !Sliding;
                if (input.y < 0.1f || speedMultiplier < 0.9f && !Sliding) running = false;
                wantsSprint = running && speedMultiplier > 0.9f;

                // C: down or up. Keep it down and you lie flat.
                if (kb.cKey.wasPressedThisFrame && !Sliding)
                {
                    if (!Sprinting) running = false;
                    if (Sprinting && cc.isGrounded && PlanarSpeed > 4f) BeginSlide();
                    else if (Prone) { SetCrouch(true); heldC = -1f; }
                    else { standAfter = Crouched; if (!Crouched) SetCrouch(true); heldC = 0f; }
                }
                else if (heldC >= 0f)
                {
                    heldC += Time.deltaTime;
                    if (!kb.cKey.isPressed) { if (standAfter) SetCrouch(false); heldC = -1f; }
                    else if (heldC > 0.32f) { LieDown(); heldC = -1f; }
                }
                if (wantsSprint && Crouched && !Sliding) SetCrouch(false);
            }

            Sprinting = wantsSprint && !Crouched;
            // out of breath after a long run
            ran = Sprinting ? Mathf.Min(ran + Time.deltaTime, 12f) : Mathf.Max(0f, ran - Time.deltaTime * 1.4f);
            if (ran > 5f && Time.time > nextBreath) { nextBreath = Time.time + 1.9f; Sfx.Play2D(Sfx.Any("PlayerBreath", 2), Mathf.InverseLerp(4f, 12f, ran) * 0.22f + 0.05f, 0.05f); }
            float target = Prone ? crawlSpeed : Crouched ? crouchSpeed : Sprinting ? sprintSpeed : walkSpeed;
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * (target * speedMultiplier);

            if (Sliding)
            {
                // feet first: fast, then the ground takes over
                float before = slide;
                slide += Time.deltaTime / 1.05f;
                wish = Vector3.ProjectOnPlane(slideWay + transform.right * (input.x * 0.22f), Vector3.up).normalized * Mathf.Lerp(9.2f, 3.0f, slide * slide);
                Sprinting = false;
                if (slide < 0.85f && (int)(before * 14f) != (int)(slide * 14f)) Fx.Burst(transform.position + Vector3.up * 0.08f + slideWay * 0.4f, Vector3.up * 0.6f + slideWay, new Color(0.45f, 0.42f, 0.36f, 0.30f), 3, 1.6f, 0.30f, 0.8f, 0.05f, Fx.Lib.smoke, 45f, 2f);
                air = cc.isGrounded ? 0f : air + Time.deltaTime;
                // Bumps, kerbs and the edge of a hole do not end it. Only time does, or a real drop.
                if (slide >= 1f || air > 0.5f && verticalSpeed < -6f)
                {
                    slide = -1f; blocked = 0f;
                    if (!Room(CrouchHeight)) { Crouched = Prone = true; running = false; } // ended under something low
                    else if (running && input.y > 0.1f) SetCrouch(false);
                }
            }

            if (!cc.isGrounded) peak = Mathf.Max(peak, transform.position.y);
            else
            {
                float fell = peak - transform.position.y;
                peak = transform.position.y;
                if (fell > 1.2f) Land(fell);
            }
            if (cc.isGrounded)
            {
                verticalSpeed = -3f;
                if (!controlsLocked && kb.spaceKey.wasPressedThisFrame)
                {
                    slide = -1f;
                    if (Crouched) SetCrouch(false);
                    else { verticalSpeed = Mathf.Sqrt(2f * 19f * jumpHeight); Sfx.Play2D("PlayerEffort1", 0.22f, 0.08f); }
                }
            }
            else verticalSpeed -= 19f * Time.deltaTime;

            knock = Vector3.Lerp(knock, Vector3.zero, 1f - Mathf.Exp(-5f * Time.deltaTime));
            cc.Move((wish * Mathf.Lerp(1f, 1.45f, PlayerFocus.Depth) + knock + Vector3.up * verticalSpeed) * Time.deltaTime);
            Shader.SetGlobalVector(Feet, new Vector4(transform.position.x, transform.position.y, transform.position.z, 1f));
            Velocity = new Vector3(cc.velocity.x, 0f, cc.velocity.z);
            if (Sliding) KeepSliding(wish);
            PlanarSpeed = Velocity.magnitude;

            if (cc.isGrounded && PlanarSpeed > 0.4f)
            {
                stepDistance += PlanarSpeed * Time.deltaTime / (Sprinting ? 2.3f : Prone ? 0.62f : Crouched ? 1.3f : 1.7f);
                if (stepDistance >= 1f)
                {
                    stepDistance -= 1f;
                    float radius = Prone ? 0.5f : Crouched ? crouchNoise : Sprinting ? sprintNoise : walkNoise;
                    Sfx.Play(Sfx.Any("Step", 4), transform.position, Prone ? 0.05f : Crouched ? 0.1f : Sprinting ? 0.6f : 0.32f, 20f, 0.1f);
                    Noise.Emit(transform.position, radius);
                }
            }
        }

        float slide = -1f, ran, nextBreath, air, blocked;
        /// How often the slide had to find its way round something. For the self-test.
        public int Freed { get; private set; }

        /// Something small caught her: a post, the rim of the hole, a stone. She slips past it, over it or beside it.
        void KeepSliding(Vector3 wish)
        {
            float want = wish.magnitude;
            if (want < 0.5f || Vector3.Dot(Velocity, wish / want) > want * 0.45f) { blocked = 0f; return; }
            blocked += Time.deltaTime;
            if (blocked < 0.03f) return;
            Vector3 f = wish / want, x = Vector3.Cross(Vector3.up, f);
            float r = cc.radius * 0.92f, high = cc.height;
            Vector3 at = transform.position;
            foreach (float up in new[] { 0f, 0.16f, 0.32f })
                foreach (float s in new[] { 0f, 0.10f, -0.10f, 0.20f, -0.20f, 0.32f, -0.32f, 0.46f, -0.46f })
                {
                    if (up == 0f && s == 0f) continue;
                    Vector3 q = at + x * s + Vector3.up * (up + 0.03f), a = q + Vector3.up * r, b = q + Vector3.up * Mathf.Max(r, high - r);
                    if (Physics.CheckCapsule(a, b, r, Layers.Solid, QueryTriggerInteraction.Ignore) || Physics.CapsuleCast(a, b, r, f, 0.55f, Layers.Solid, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(at + Vector3.up * 0.4f, q + Vector3.up * 0.4f, Layers.Solid, QueryTriggerInteraction.Ignore)) continue;
                    cc.enabled = false; transform.position = q; cc.enabled = true;
                    blocked = 0f; Freed++;
                    return;
                }
        }
        bool running;
        Vector3 slideWay;
        public bool Sliding => slide >= 0f;

        void BeginSlide()
        {
            slide = 0f; air = blocked = 0f;
            slideWay = Velocity.sqrMagnitude > 1f ? Velocity.normalized : transform.forward;
            SetCrouch(true);
            Sfx.Play("Slide", transform.position, 0.7f, 26f, 0.05f);
            Sfx.Play2D("PlayerEffort3", 0.28f, 0.06f);
            Noise.Emit(transform.position, 9f);
            if (TryGetComponent<PlayerFocus>(out var focus)) focus.Slide();
        }

        float peak = float.MinValue; // highest point since the feet last touched something

        /// Jumping down from a wall is fine, from a roof it hurts, from a tower it kills.
        void Land(float fell)
        {
            Sfx.Play(Sfx.Any("Step", 4), transform.position, Mathf.Clamp01(0.4f + fell * 0.15f), 25f);
            Noise.Emit(transform.position, Mathf.Clamp(fell * 5f, 5f, 22f));
            Shake(Mathf.Clamp01(fell * 0.12f));
            float harm = (fell - 3.2f) * 21f;
            if (harm <= 0f) return;
            Sfx.Play2D("BodyFall", 0.8f);
            FallHarm = harm;
            TakeDamage(harm, transform.position + transform.forward);
        }

        /// Damage of the last fall. Used by the self-test.
        public float FallHarm { get; private set; }

        /// Smooth stance change, keeping the feet planted. Runs during takedowns too.
        void Stance()
        {
            // getting down on your belly and up again takes a moment
            float pace = gravityOff ? 2.4f : Prone || eyeHigh < CrouchHeight - 0.01f ? 1.9f : 5f;
            if (eyeHigh <= 0f) eyeHigh = cc.height;
            float h = eyeHigh = Mathf.MoveTowards(eyeHigh, Prone ? ProneHeight : Crouched ? CrouchHeight : StandHeight, Time.deltaTime * pace);
            // The body is down at once when you slide, only the eyes need a moment. So nothing above catches your head.
            float body = Sliding ? Mathf.Min(h, 0.74f) : h;
            cc.radius = Mathf.Min(Sliding ? 0.23f : wide, body * 0.5f - 0.005f);
            cc.height = body;
            cc.center = Vector3.up * (body * 0.5f);
            cc.stepOffset = Sliding ? 0.34f : Mathf.Min(stepUp, body * 0.6f);
            cc.slopeLimit = Sliding ? 62f : slopeUp;
            viewDrop = Mathf.Lerp(viewDrop, viewDropTarget, 1f - Mathf.Exp(-8f * Time.deltaTime));

            float bob = cc.isGrounded && !gravityOff ? Mathf.Sin(stepDistance * Mathf.PI) * 0.03f * Mathf.Clamp01(PlanarSpeed / walkSpeed) : 0f;
            restNow = Vector3.Lerp(restNow, restShift, 1f - Mathf.Exp(-9f * Time.deltaTime));
            head.localPosition = new Vector3(0f, Mathf.Max(h - 0.14f + bob - viewDrop - 0.20f * SlideShare, Mathf.Min(0.16f, h)), 0f) + restNow;
            eyeBlend = Mathf.MoveTowards(eyeBlend, eyeAway ? 1f : 0f, Time.deltaTime / (eyeAway ? 0.55f : 0.40f));
            if (eyeBlend > 0f)
            {
                Vector3 from = head.position, way = eyeGoal - from;
                if (Physics.SphereCast(from, 0.07f, way.normalized, out RaycastHit wall, way.magnitude, Layers.World, QueryTriggerInteraction.Ignore)) way = way.normalized * Mathf.Max(0f, wall.distance - 0.02f);
                head.position = from + way * Mathf.SmoothStep(0f, 1f, eyeBlend);
            }
        }

        /// 0 to 1: how far down you are in the slide.
        public float SlideShare => Sliding ? Mathf.SmoothStep(0f, 1f, slide / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (slide - 0.78f) / 0.22f)) : 0f;

        public bool Upright => eyeHigh > StandHeight - 0.03f;

        float wide = 0.32f, heldC = -1f, eyeHigh, stepUp = 0.3f, slopeUp = 45f;
        bool standAfter;

        /// Is there room above you to be this high?
        bool Room(float high)
        {
            float low = Mathf.Min(cc.height, high) - 0.28f;
            return !Physics.SphereCast(transform.position + Vector3.up * low, 0.26f, Vector3.up, out _, high - 0.28f - low, Layers.Solid, QueryTriggerInteraction.Ignore);
        }

        /// Flat on the ground. Nobody is harder to see, and nobody is slower.
        public void LieDown()
        {
            if (Prone || gravityOff || Sliding || !cc.isGrounded) return;
            Crouched = Prone = true;
            running = Sprinting = false;
            Sfx.Play("Draw", transform.position, 0.35f, 8f, 0.1f);
            Noise.Emit(transform.position, 1.5f);
        }

        public void SetCrouch(bool crouch)
        {
            if (Prone && !Room(CrouchHeight)) return; // something is right above you
            if (!crouch && !Room(StandHeight)) { if (Prone) Prone = false; return; } // don't stand up into a ceiling
            if (Prone) Sfx.Play("Draw", transform.position, 0.3f, 8f, 0.1f);
            Prone = false;
            Crouched = crouch;
        }

        void UpdateVisibility()
        {
            lightTimer -= Time.deltaTime;
            if (lightTimer <= 0f)
            {
                lightTimer = 0.12f;
                LightLevel = Mathf.Max(StealthLight.LevelAt(ChestPosition), StealthLight.LevelAt(HeadPosition) * 0.8f);
            }
            float v = Mathf.Lerp(0.3f, 1f, LightLevel);
            if (Prone) v *= 0.24f; else if (Crouched) v *= 0.55f;
            if (PlanarSpeed < 0.3f) v *= 0.85f;
            else if (Sprinting) v *= 1.25f;
            Visibility = Mathf.MoveTowards(Visibility, Mathf.Clamp(v + exposed, Prone ? 0.04f : 0.12f, 1.4f), Time.deltaTime * 2.5f);
        }

        public void TakeDamage(float amount, Vector3 from)
        {
            if (MissionManager.Invincible) MissionManager.Absorbed += amount;
            if (Dead || !MissionManager.Playing || MissionManager.Invincible || BulletCam.On) return;
            Health -= amount;
            DamageFlash = Mathf.Min(1f, DamageFlash + 0.5f);
            DamageAngle = Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(from - transform.position, Vector3.up), Vector3.up);
            Shake(0.35f);
            if (Health > 0f)
            {
                Sfx.Play2D("ImpactFlesh", 0.7f);
                Sfx.Play2D(Sfx.Any("PlayerHurt", 5), 0.75f);
                return;
            }
            Health = 0f;
            Dead = true;
            StartCoroutine(Die(from));
        }

        /// Heat instead of a bullet: it hurts all the time, but does not throw you about.
        public void Burn(float amount)
        {
            if (MissionManager.Invincible) MissionManager.Absorbed += amount;
            if (Dead || !MissionManager.Playing || MissionManager.Invincible) return;
            Health -= amount;
            if (Health > 0f) return;
            Health = 0f;
            Dead = true;
            StartCoroutine(Die(transform.position + transform.forward));
        }

        /// Pushed off your feet by somebody stronger.
        public void Knock(Vector3 velocity) { knock = velocity; }
        Vector3 knock;

        public void Heal(float amount) { Health = Mathf.Min(maxHealth, Health + amount); }

        /// The body gives way, the gun drops, and the view ends up on the ground in a pool of blood.
        IEnumerator Die(Vector3 from)
        {
            MissionManager.Instance.BeginDying();
            Sfx.Play2D("PlayerDeath", 0.9f);
            GetComponent<PlayerWeapons>().DropCurrent();
            if (weaponCamera) weaponCamera.enabled = false;
            lookOverride = false;

            float ground = transform.position.y;
            if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out RaycastHit hit, 30f, Layers.Solid, QueryTriggerInteraction.Ignore)) ground = hit.point.y;
            Vector3 away = Vector3.ProjectOnPlane(transform.position - from, Vector3.up).normalized;
            if (away == Vector3.zero) away = -transform.forward;
            Vector3 start = head.position;
            Vector3 end = new Vector3(start.x, ground + 0.24f, start.z);
            if (!Physics.Raycast(start, away, 1f, Layers.Solid, QueryTriggerInteraction.Ignore)) end += away * 0.6f;
            Quaternion a = head.rotation;
            Quaternion stagger = a * Quaternion.Euler(-14f, 6f, 13f);
            Quaternion b = Quaternion.Euler(13f, head.eulerAngles.y + 24f, 74f);

            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                head.rotation = Quaternion.Slerp(a, stagger, Mathf.Sin(t * Mathf.PI * 0.5f));
                head.position = start + (Vector3.down * 0.14f + away * 0.08f) * t;
                yield return null;
            }
            Vector3 mid = head.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.62f)
            {
                float e = t * t;
                head.position = Vector3.Lerp(mid, end, e);
                head.rotation = Quaternion.Slerp(stagger, b, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            Sfx.Play2D("BodyFall", 0.9f);
            // Lying on the right side: the chest is to the right of the head, in line with the body.
            Quaternion flat = Quaternion.Euler(0f, b.eulerAngles.y, 0f);
            Vector3 fwd = flat * Vector3.forward, body = flat * Vector3.right;
            Vector3 floor = new Vector3(end.x, ground + 0.035f, end.z);
            GetComponent<PlayerWeapons>().DeadHands(
                new HandPose { wrist = floor + fwd * 0.34f + body * 0.40f + Vector3.up * 0.02f, forward = (fwd * 0.75f - body * 0.65f).normalized, palm = Vector3.down, curl = 0.35f, index = 0.25f, thumb = 0.2f },
                new HandPose { wrist = floor + fwd * 0.50f + body * 0.16f + Vector3.up * 0.02f, forward = (fwd * 0.9f - body * 0.35f).normalized, palm = Vector3.down, curl = 0.22f, index = 0.15f, thumb = 0.15f });
            GrowingPool.Under(floor + body * 0.42f + fwd * 0.10f, 2.5f, 6.5f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.5f)
            {
                head.position = end + Vector3.up * (Mathf.Abs(Mathf.Sin(t * Mathf.PI)) * 0.05f * (1f - t));
                head.rotation = b * Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 2f) * 3f * (1f - t));
                yield return null;
            }
            // You lie there and see what they do.
            float turn = 0f, roll = 0f;
            while (true)
            {
                DeathFade = Mathf.MoveTowards(DeathFade, 0.18f, Time.deltaTime * 0.05f);
                Nudged = Mathf.MoveTowards(Nudged, 0f, Time.deltaTime * 1.5f);
                turn = Mathf.Lerp(turn, Nudged * 9f, 1f - Mathf.Exp(-10f * Time.deltaTime));
                roll = Mathf.Lerp(roll, Nudged * 13f, 1f - Mathf.Exp(-8f * Time.deltaTime));
                head.position = end + Vector3.up * (0.012f * Nudged);
                head.rotation = b * Quaternion.Euler(-turn, turn * 0.6f, 2f - roll);
                yield return null;
            }
        }
    }
}
