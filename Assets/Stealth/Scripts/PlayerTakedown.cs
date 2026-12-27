using UnityEngine;

namespace ProjectStealth
{
    /// First-person takedowns: knife or bare hands, from behind, from the front, or on a man who is down.
    public class PlayerTakedown : MonoBehaviour
    {
        public enum Kind { KnifeBack, KnifeFront, KnifeGround, KnifeSleep, ChokeBack, PunchFront, PunchGround, StabBack, StabFront, Tie }

        /// Used by the self-test: 0 always the throat, 1 always the stab, -1 either.
        public static int Force = -1;

        public PlayerArms arms;
        public Transform knife;
        public float range = 2.1f;

        public bool Active { get; private set; }
        public Kind Doing => kind;
        public GuardAI Victim => victim;
        /// False after a guard has thrown your knife away.
        public bool HasKnife { get; private set; } = true;
        public void TakeKnife() { HasKnife = true; }

        PlayerController player;
        PlayerWeapons guns;
        GuardAI victim;
        Kind kind;
        float t, length, rising;
        bool cut, released;
        Vector3 anchor, facing;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            guns = GetComponent<PlayerWeapons>();
            Active = false;
            HasKnife = true;
            game = 0;
            victim = null;
            knife.gameObject.SetActive(false);
        }

        /// The guard who could be taken down right now, if any.
        public GuardAI Find(out bool behind)
        {
            GuardAI best = null;
            behind = false;
            float bestDist = range;
            foreach (var g in GuardAI.All)
            {
                if (g.IsOut || g.State == GuardState.Grabbed || g.State == GuardState.Tied) continue;
                bool ground = g.State == GuardState.Downed || g.State == GuardState.Sleep;
                Vector3 to = (ground ? g.BodyPosition : g.transform.position) - transform.position;
                if (Mathf.Abs(to.y) > 1.6f) continue;
                to.y = 0f;
                float d = to.magnitude;
                if (d > bestDist || Vector3.Dot(transform.forward, to.normalized) < 0.5f) continue;
                bool back = Vector3.Dot(g.transform.forward, to.normalized) > 0.1f;
                if (!ground && !back && g.State == GuardState.Combat && d > 1.6f) continue;     // too far to rush an armed man
                if (!ground && !back && g.type == GuardType.Heavy) continue;                    // only from behind
                if (Physics.Linecast(player.HeadPosition, g.HeadPosition, Layers.Solid, QueryTriggerInteraction.Ignore) && !(ground && !Physics.Linecast(player.ChestPosition, g.HeadPosition, Layers.Solid, QueryTriggerInteraction.Ignore)) && !(ground && !Physics.Linecast(player.HeadPosition, g.BodyPosition + Vector3.up * 0.2f, Layers.Solid, QueryTriggerInteraction.Ignore))) continue;
                best = g;
                bestDist = d;
                behind = back;
            }
            return best;
        }

        static bool Stabs => Force >= 0 ? Force == 1 : Random.value < 0.55f;
        int stabs, game; // 0 no game, 1 the square is running, 2 done
        float holdAt;    // how far the move goes before your timing decides
        bool slept;

        public void Begin(GuardAI guard, bool lethal, bool behind)
        {
            victim = guard;
            bool ground = guard.State == GuardState.Downed || guard.State == GuardState.Sleep;
            kind = ground ? (!lethal ? Kind.PunchGround : guard.State == GuardState.Sleep ? Kind.KnifeSleep : Kind.KnifeGround)
                 : behind ? (!lethal ? Kind.ChokeBack : Stabs ? Kind.StabBack : Kind.KnifeBack)
                 : !lethal ? Kind.PunchFront : Stabs ? Kind.StabFront : Kind.KnifeFront;
            stabs = 0;
            length = kind == Kind.ChokeBack ? 3.4f : kind == Kind.PunchFront ? 1.25f : kind == Kind.KnifeBack ? 2.5f : kind == Kind.StabBack ? 2.4f : kind == Kind.StabFront ? 2.3f : kind == Kind.KnifeSleep ? 2.3f : ground ? 1.7f : 2.0f;
            t = 0f;
            cut = released = false;
            Active = true;
            bool blade = lethal && kind != Kind.KnifeGround && !guard.HandsUp; // a man who is already down, or has given up, does not fight back
            failing = -1f;
            game = blade ? 1 : 0;
            holdAt = kind == Kind.KnifeBack ? 0.33f : kind == Kind.KnifeFront ? 0.29f : kind == Kind.KnifeSleep ? 0.36f : 0.23f;
            slept = guard.State == GuardState.Sleep;
            if (blade) { if (MissionManager.Testing && TimingGame.Auto < 0) TimingGame.Auto = 1; TimingGame.Begin(slept ? 1f : behind ? 1.08f : 1.22f); }

            bool sleeping = guard.State == GuardState.Sleep;
            Vector3 lying = guard.BodyPosition;
            guard.Grab();
            if (sleeping) guard.body.sleeping = true; // stays on his back
            player.controlsLocked = true;
            player.gravityOff = !ground;
            rising = !ground && (player.Crouched || !player.Upright) ? 0.8f : 0f;
            if (!ground && player.Crouched) player.SetCrouch(false);
            if (player.Crouched) rising = 0f; // no room to stand

            Vector3 to = Vector3.ProjectOnPlane((ground ? kind == Kind.KnifeSleep ? guard.body.Neck.position : lying : guard.transform.position) - transform.position, Vector3.up);
            facing = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
            anchor = guard.transform.position;

            arms.SetLayer(0); // drawn in the world, so hands can go around him
            foreach (var x in knife.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = 0;
            knife.gameObject.SetActive(lethal);
            if (lethal) Sfx.Play2D("KnifeDraw", 0.55f);
            Noise.Emit(transform.position, behind || ground ? 2f : 4.5f);
        }

        /// Where your eyes go: right up to him, so you see what your hands do.
        void MoveIn(GuardBody b, float n, Vector3 r)
        {
            Vector3 neck = b.Neck.position, u = Vector3.up;
            switch (kind)
            {
                case Kind.KnifeSleep: player.EyeAt(neck - facing * 0.36f + u * 0.40f); break;
                case Kind.KnifeGround:
                case Kind.PunchGround: player.EyeAt(neck - facing * 0.40f + u * 0.62f); break;
                case Kind.KnifeBack: player.EyeAt(neck - facing * 0.31f + r * 0.27f + u * 0.20f); break;
                case Kind.KnifeFront: player.EyeAt(neck - facing * 0.44f + r * 0.05f + u * 0.13f); break;
                case Kind.ChokeBack: player.EyeAt(neck - facing * 0.33f + r * 0.12f + u * 0.20f); break;
                case Kind.StabBack: player.EyeAt(Vector3.Lerp(neck - facing * 0.36f + r * 0.24f + u * 0.10f, Belly(b) - facing * 0.40f + r * 0.26f + u * 0.34f, Seg(n, 0.08f, 0.26f) * (1f - Seg(n, 0.62f, 0.76f)))); break;
                case Kind.StabFront: player.EyeAt(Vector3.Lerp(neck - facing * 0.46f + u * 0.08f, Belly(b) - facing * 0.44f + r * 0.08f + u * 0.36f, Seg(n, 0.08f, 0.26f) * (1f - Seg(n, 0.54f, 0.66f)))); break;
            }
        }

        // ---------------------------------------------------------------- a man who has given up

        /// He turns round, you tie his hands, and he goes down on his belly.
        public void Tie(GuardAI guard)
        {
            victim = guard;
            kind = Kind.Tie;
            length = 4.6f;
            t = 0f;
            cut = released = false;
            failing = -1f;
            game = 0;
            Active = true;
            guard.Grab();
            guard.body.handsUp = 1f;
            guard.body.crouch = 0f;
            player.controlsLocked = true;
            player.gravityOff = true;
            rising = player.Crouched ? 0.8f : 0f;
            if (player.Crouched) player.SetCrouch(false);
            if (player.Crouched) rising = 0f;
            Vector3 to = Vector3.ProjectOnPlane(guard.transform.position - transform.position, Vector3.up);
            facing = to.sqrMagnitude > 0.01f ? to.normalized : transform.forward;
            anchor = guard.transform.position;
            arms.SetLayer(0);
            knife.gameObject.SetActive(false);
            Noise.Emit(transform.position, 2f);
        }

        void Tying(float n)
        {
            GuardBody b = victim.body;
            victim.transform.rotation = Quaternion.RotateTowards(victim.transform.rotation, Quaternion.LookRotation(facing), Time.deltaTime * 210f);
            victim.transform.position = Vector3.Lerp(anchor, new Vector3(transform.position.x, anchor.y, transform.position.z) + facing * 0.72f, Seg(n, 0.05f, 0.25f));
            b.handsUp = n < 0.13f ? 1f : 0f;
            b.tied = n > 0.18f ? 1f : 0f;
            b.pain = 0.2f;
            Vector3 wrists = Wrists(b);
            player.LookAt(Vector3.Lerp(b.Neck.position, wrists, Seg(n, 0.16f, 0.34f)));
            if (n < 0.86f) player.EyeAt(Vector3.Lerp(b.Neck.position - facing * 0.62f + Vector3.up * 0.10f, wrists - facing * 0.44f + Vector3.up * 0.42f, Seg(n, 0.18f, 0.38f))); else player.EyeHome();
            if (!cut && n > 0.44f) { cut = true; Sfx.Play2D("Wrap", 0.8f, 0.1f); }
            if (!b.roped && n > 0.56f) { b.roped = true; Sfx.Play2D("Wrap", 0.9f, 0.05f); player.Shake(0.12f); }
            if (!released && n > 0.74f)
            {
                released = true;
                victim.TieUp();
                MissionManager.Instance.takedowns++;
                Sfx.Play("BodyFall", b.Center, 0.4f, 12f, 0.1f);
                player.ReleaseLook();
            }
            if (n >= 1f) End();
        }

        static Vector3 Wrists(GuardBody b) => b.Neck.position + Vector3.down * 0.50f - b.transform.forward * 0.20f;

        // ---------------------------------------------------------------- when it goes wrong

        float failing = -1f;
        bool thrown;
        const float FailTime = 1.5f;

        /// Too early or too late: he catches your wrist, twists the knife out of it and throws it away.
        void Fumble()
        {
            failing = 0f;
            thrown = false;
            player.EyeHome();
            Vector3 r = Vector3.Cross(Vector3.up, facing);
            Sfx.Play("ImpactFlesh", player.ChestPosition, 0.8f, 12f);
            Sfx.Play(Sfx.Any("GuardAlert", 3), victim.HeadPosition, 0.9f, 40f);
            player.Shake(0.7f);
        }

        void Failing()
        {
            failing += Time.deltaTime / FailTime;
            GuardBody b = victim.body;
            float n = failing;
            b.struggle = 0f; b.headTilt = 0f; b.bend = 0f; b.shut = 0f; b.pain = 0.3f;
            if (!slept)
            {
                victim.transform.rotation = Quaternion.RotateTowards(victim.transform.rotation, Quaternion.LookRotation(-facing), Time.deltaTime * 520f);
                Vector3 want = new Vector3(transform.position.x, anchor.y, transform.position.z) + facing * 0.85f;
                victim.transform.position = Vector3.Lerp(victim.transform.position, want, 1f - Mathf.Exp(-9f * Time.deltaTime));
            }
            player.LookAt(Vector3.Lerp(b.Head.position + Vector3.down * 0.10f, knife.position, 0.45f * Seg(n, 0.05f, 0.2f) * (1f - Seg(n, 0.7f, 0.85f))));
            // his right hand: to your wrist, back with the knife, and out to the side
            Vector3 side = Vector3.Cross(Vector3.up, b.transform.forward), chest = b.Neck.position + Vector3.down * 0.18f;
            Vector3 yours = chest + b.transform.forward * 0.42f + side * 0.06f, his = chest + b.transform.forward * 0.30f + side * 0.24f + Vector3.up * 0.06f, wind = chest - b.transform.forward * 0.02f + side * 0.42f + Vector3.up * 0.26f, fling = chest + b.transform.forward * 0.22f + side * 0.66f + Vector3.up * 0.10f;
            b.reaching = true;
            b.reachPoint = n < 0.50f ? Vector3.Lerp(yours, his, Seg(n, 0.28f, 0.48f)) : n < 0.70f ? Vector3.Lerp(his, wind, Seg(n, 0.50f, 0.68f)) : Vector3.Lerp(wind, fling, Seg(n, 0.70f, 0.78f));
            if (n > 0.28f && n - Time.deltaTime / FailTime <= 0.28f) { Sfx.Play("KnifeSlash", knife.position, 0.4f, 10f); Sfx.Play2D("PlayerHurt1", 0.5f); player.Shake(0.5f); }
            if (!thrown && n > 0.76f)
            {
                thrown = true;
                HasKnife = false;
                Sfx.Play("Throw", knife.position, 0.8f, 15f);
                ThrownKnife.Throw(knife, knife.position, side * 5.2f + b.transform.forward * Random.Range(-1f, 2f) + Vector3.up * 3.4f);
                knife.gameObject.SetActive(false);
                Hud.Message("He took your knife and threw it away! Pick it up again");
            }
            if (n < 1f) return;
            var g = victim;
            released = true; // End must not finish him
            failing = -1f;
            End();
            b.pain = 0f;
            g.BreakFree(transform.position, slept);
            player.Knock(-facing * 4.5f);
            player.TakeDamage(12f, g.transform.position);
            player.Shake(0.9f);
            Sfx.Play("ImpactFlesh", player.ChestPosition, 0.8f, 12f);
        }

        void Update()
        {
            if (!Active) return;
            if (player.Dead) { failing = -1f; End(); return; }
            if (failing >= 0f) { Failing(); return; }
            GuardBody body = victim.body;
            if (rising > 0f)
            {
                // Come up out of the crouch behind him before anything else happens.
                rising -= Time.deltaTime;
                player.LookAt(body.Neck.position);
                if (player.Upright) rising = 0f;
                return;
            }
            t += Time.deltaTime;
            Vector3 r = Vector3.Cross(Vector3.up, facing);
            if (game == 1)
            {
                // The hand is over his mouth and the blade is close. Now it is up to you.
                PlayerFocus.Moment = 1f;
                t = Mathf.Min(t, length * holdAt);
                if (TimingGame.State == TimingGame.Result.Lost) { TimingGame.Clear(); Fumble(); return; }
                if (TimingGame.State == TimingGame.Result.Won && t >= length * holdAt * 0.98f) { TimingGame.Clear(); game = 2; }
            }
            else PlayerFocus.Moment = Mathf.MoveTowards(PlayerFocus.Moment, 0f, Time.unscaledDeltaTime * 1.5f);
            float n = t / length;
            if (kind == Kind.Tie) { Tying(n); return; }
            if (n < 0.90f && !(released && n > 0.8f)) MoveIn(body, n, r); else player.EyeHome();
            // what he feels shows on his face
            bool steel = kind != Kind.ChokeBack && kind != Kind.PunchFront && kind != Kind.PunchGround;
            body.pain = released ? 0f : cut ? 1f : kind == Kind.ChokeBack ? 0.8f * Seg(n, 0.08f, 0.2f) * (1f - Seg(n, 0.6f, 0.8f)) : steel ? 0.35f * Seg(n, 0.1f, 0.25f) : 0f;
            body.shut = kind == Kind.ChokeBack ? Seg(n, 0.62f, 0.82f) : cut ? 0.25f + 0.75f * Seg(n, 0.62f, 0.8f) : 0f;

            if (kind == Kind.KnifeSleep)
            {
                // hand over his mouth, one long cut, hold him until he is quiet
                player.LookAt(body.Neck.position + Vector3.up * 0.04f);
                body.struggle = Mathf.InverseLerp(0.50f, 0.56f, n) * (1f - Mathf.InverseLerp(0.68f, 0.76f, n)) * 0.7f;
                body.grabPoint = body.Neck.position + Vector3.up * 0.1f;
                if (!cut && n > 0.44f)
                {
                    Cut(body.Neck.position + Vector3.up * 0.07f, Vector3.up + r * 0.4f, 1.5f);
                    player.Shake(0.2f);
                    Bleeding.Of(victim).Open(body.Neck, body.Neck.position + Vector3.up * 0.06f, Vector3.up, 3f);
                }
                if (cut && n < 0.74f && Random.value < Time.deltaTime * 24f) Fx.Burst(body.Neck.position + Vector3.up * 0.07f, Vector3.up + r * Random.Range(-0.6f, 0.6f), new Color(0.42f, 0.01f, 0.01f), 6, 1.2f, 0.035f, 0.5f, 1.5f, null, 26f, 1f, true);
                if (!released && n > 0.78f) Release(Vector3.zero);
                if (n >= 1f) End();
                return;
            }

            if (kind == Kind.KnifeGround || kind == Kind.PunchGround)
            {
                player.LookAt(body.Neck.position);
                if (!cut && n > 0.44f)
                {
                    cut = true;
                    if (kind == Kind.KnifeGround)
                    {
                        Sfx.Play("KnifeSlash", body.Neck.position, 0.8f, 10f);
                        Fx.Blood(body.Neck.position + Vector3.up * 0.06f, (Vector3.up * 0.5f + r * 0.5f).normalized, 1.2f);
                    }
                    else Sfx.Play("ImpactFlesh", body.Head.position, 0.9f, 10f);
                    player.Shake(0.3f);
                }
                if (!released && n > 0.7f) Release(Vector3.zero);
                if (n >= 1f) End();
                return;
            }

            // Bring both of you into position, then hold him there.
            bool back = kind == Kind.KnifeBack || kind == Kind.ChokeBack || kind == Kind.StabBack;
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.28f));
            float gap = back ? (kind == Kind.ChokeBack ? 0.46f : kind == Kind.StabBack ? 0.60f : 0.52f) : kind == Kind.PunchFront ? 0.72f : kind == Kind.StabFront ? 0.78f : 0.62f;
            if (!released)
            {
                Vector3 want = transform.position + facing * gap - (kind == Kind.StabBack ? r * 0.21f : kind == Kind.StabFront ? r * 0.10f : back ? r * 0.09f : Vector3.zero);
                float sag = kind == Kind.StabBack || kind == Kind.StabFront ? 0f : kind == Kind.ChokeBack ? Mathf.SmoothStep(0f, 0.34f, Mathf.InverseLerp(0.35f, 0.8f, n)) : cut ? Mathf.SmoothStep(0f, 0.16f, Mathf.InverseLerp(0.4f, 0.62f, n)) : 0f;
                want.y = anchor.y - sag * 0.5f - (back && kind != Kind.StabBack ? 0.15f : 0f); // bent back over your shoulder
                victim.transform.position = Vector3.Lerp(anchor, want, pull);
                Quaternion face = Quaternion.LookRotation(back ? facing : -facing);
                float jerk = kind == Kind.ChokeBack && n < 0.72f ? Mathf.Sin(t * 13f) * 2.4f * (1f - n) : 0f;
                victim.transform.rotation = Quaternion.Slerp(victim.transform.rotation, face * Quaternion.Euler(back ? -4f - sag * 14f : 0f, 0f, jerk), pull);
                player.LookAt(kind == Kind.StabBack ? Vector3.Lerp(body.Neck.position + r * 0.16f, Belly(body) + r * 0.2f, Seg(n, 0.08f, 0.25f) * 0.98f) : kind == Kind.StabFront ? Vector3.Lerp(body.Head.position, Belly(body), Seg(n, 0.08f, 0.25f) * 0.92f * (1f - Seg(n, 0.54f, 0.66f))) : back ? body.Neck.position + facing * 0.3f + Vector3.down * 0.02f : body.Neck.position + Vector3.up * 0.05f);
            }

            switch (kind)
            {
                case Kind.KnifeBack:
                    body.headTilt = 24f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.06f, 0.24f, n));
                    body.grabPoint = body.Neck.position + facing * 0.09f;
                    body.struggle = Mathf.InverseLerp(0.12f, 0.26f, n) * (1f - Mathf.InverseLerp(0.5f, 0.62f, n)) * 0.8f;
                    if (!cut && n > 0.40f) Cut(body.Neck.position + facing * 0.10f, facing, 2.2f);
                    if (cut && n < 0.62f && Random.value < Time.deltaTime * 26f)
                        Fx.Burst(body.Neck.position + facing * 0.10f, facing + Vector3.down * 0.4f, new Color(0.42f, 0.01f, 0.01f), 7, 1.8f, 0.045f, 0.5f, 1.5f, null, 22f, 1f, true);
                    if (!released && n > 0.68f) Release(facing * 0.9f);
                    break;

                case Kind.KnifeFront:
                    body.headTilt = 16f * Mathf.InverseLerp(0.1f, 0.25f, n);
                    body.grabPoint = body.Neck.position - facing * 0.09f;
                    body.struggle = Mathf.InverseLerp(0.46f, 0.6f, n);
                    if (!cut && n > 0.42f) { Cut(body.Neck.position - facing * 0.10f, -facing, 1.6f); player.Shake(0.25f); }
                    if (!released && n > 0.72f) Release(facing * 1.3f);
                    break;

                case Kind.StabBack:
                    // over the kidneys, twice
                    body.headTilt = 7f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.2f, n));
                    body.grabPoint = body.Neck.position + facing * 0.09f;
                    body.struggle = Mathf.InverseLerp(0.12f, 0.24f, n) * (1f - Mathf.InverseLerp(0.54f, 0.68f, n)) * 0.7f;
                    body.bend = -13f * Mathf.InverseLerp(0.28f, 0.34f, n) - 8f * Jolt(n);
                    Wound(body, n, -1f);
                    if (!released && n > 0.76f) Release(facing * 0.8f);
                    break;

                case Kind.StabFront:
                    // up into the belly, twice; he folds over the knife
                    body.headTilt = -14f * Mathf.InverseLerp(0.3f, 0.45f, n);
                    body.grabPoint = Belly(body) - facing * 0.12f;
                    body.struggle = Mathf.InverseLerp(0.34f, 0.5f, n) * 0.8f;
                    body.bend = 24f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.42f, n)) + 9f * Jolt(n);
                    Wound(body, n, 1f);
                    if (!released && n > 0.76f) Release(facing * 0.7f + Vector3.down * 0.2f);
                    break;

                case Kind.ChokeBack:
                    body.headTilt = 14f;
                    body.grabPoint = body.Neck.position + facing * 0.12f;
                    body.struggle = Mathf.InverseLerp(0.06f, 0.18f, n) * (1f - Mathf.InverseLerp(0.58f, 0.76f, n));
                    if (!cut && n > 0.1f) { cut = true; Sfx.Play("Choke", body.Neck.position, 0.6f, 8f); }
                    if (n > 0.1f && n < 0.65f) player.Shake(0.13f);
                    if (!released && n > 0.86f) Release(Vector3.down * 0.3f);
                    break;

                case Kind.PunchFront:
                    if (!cut && n > 0.36f)
                    {
                        cut = true;
                        Sfx.Play("ImpactFlesh", body.Head.position, 0.9f, 10f);
                        Sfx.Play(Sfx.Any("GuardHurt", 3), body.Head.position, 0.4f, 9f);
                        player.Shake(0.45f);
                        Release(facing * 2.4f + Vector3.up * 0.4f);
                    }
                    break;
            }
            if (released && n > 0.8f) player.ReleaseLook();
            if (n >= 1f) End();
        }

        const float First = 0.30f, Second = 0.52f;

        /// The jerk that goes through him with each thrust.
        static float Jolt(float n) => Mathf.Max(Mathf.Exp(-Mathf.Abs(n - First - 0.02f) * 34f), Mathf.Exp(-Mathf.Abs(n - Second - 0.02f) * 34f));

        static Vector3 Belly(GuardBody b) => b.Neck.position + Vector3.down * 0.47f;

        /// front = 1 when he faces you, -1 when you are behind him.
        void Wound(GuardBody body, float n, float front)
        {
            if (stabs < 2 && n > (stabs == 0 ? First : Second))
            {
                stabs++;
                cut = true;
                Sfx.Play2D(stabs == 1 ? "PlayerEffort2" : "PlayerEffort1", 0.25f, 0.07f);
                Vector3 at = Belly(body) - facing * 0.13f + Vector3.Cross(Vector3.up, facing) * (front < 0f ? 0.07f : 0.02f);
                Sfx.Play("KnifeSlash", at, 0.6f, 9f, 0.12f);
                Sfx.Play("Squish", at, 0.9f, 10f, 0.12f);
                if (stabs == 1) Sfx.Play(Sfx.Any("GuardHurt", 3), body.Head.position, 0.28f, 8f, 0.1f);
                Fx.Blood(at, (-facing + Vector3.down * 0.35f).normalized, 0.7f);
                player.Shake(0.28f);
            }
            if (stabs > 0 && n < 0.74f && Random.value < Time.deltaTime * 16f)
                Fx.Burst(Belly(body) - facing * 0.14f, -facing + Vector3.down, new Color(0.40f, 0.01f, 0.01f), 4, 1f, 0.035f, 0.5f, 1.6f, null, 18f, 1f, true);
        }

        void Cut(Vector3 at, Vector3 spray, float amount)
        {
            cut = true;
            Sfx.Play2D("PlayerEffort2", 0.25f, 0.07f);
            Sfx.Play("KnifeSlash", at, 0.85f, 10f);
            Fx.Blood(at, (spray + Vector3.up * 0.15f).normalized, amount);
        }

        void Release(Vector3 push)
        {
            released = true;
            victim.body.struggle = 0f;
            victim.body.headTilt = victim.body.bend = 0f;
            bool lethal = kind == Kind.KnifeSleep || kind == Kind.KnifeBack || kind == Kind.KnifeFront || kind == Kind.KnifeGround || kind == Kind.StabBack || kind == Kind.StabFront;
            MissionManager.Instance.takedowns++;
            if (lethal && Bleeding.Of(victim).Holes == 0)
            {
                bool belly = kind == Kind.StabBack || kind == Kind.StabFront;
                Transform where = belly ? LimbIK.Find(victim.body.model, "Bip01 Spine1") : victim.body.Neck;
                Vector3 front = victim.transform.forward * (kind == Kind.StabBack ? -1f : 1f);
                Bleeding.Of(victim).Open(where, (belly ? Belly(victim.body) : victim.body.Neck.position) + front * 0.11f, front, belly ? 1.8f : 3f);
            }
            if (lethal) victim.Kill(push, true, true);
            else victim.KnockOut(push);
        }

        void End()
        {
            if (!released && victim) Release(Vector3.zero);
            Active = false;
            victim = null;
            player.controlsLocked = false;
            player.gravityOff = false;
            player.EyeHome();
            PlayerFocus.Moment = 0f;
            TimingGame.Clear();
            game = 0;
            player.ReleaseLook();
            knife.gameObject.SetActive(false);
            arms.SetLayer(Layers.FirstPerson);
        }

        // ---------------------------------------------------------------- hands

        static HandPose Hold(Vector3 point, Vector3 forward, Vector3 palm, float curl, float back = 0.085f, float away = 0.02f)
        {
            forward.Normalize();
            palm = Vector3.ProjectOnPlane(palm, forward).normalized;
            return new HandPose { wrist = point - forward * back - palm * away, forward = forward, palm = palm, curl = curl, index = curl, thumb = curl * 0.6f };
        }

        /// Right fist around the knife handle; the blade comes out on the thumb side.
        HandPose KnifeGrip(Vector3 handle, Vector3 blade, Vector3 forward, Vector3 edgeAway)
        {
            blade.Normalize();
            forward = Vector3.ProjectOnPlane(forward, blade).normalized;
            knife.SetPositionAndRotation(handle, Quaternion.LookRotation(blade, edgeAway));
            var h = Hold(handle, forward, Vector3.Cross(forward, blade), 0.95f, 0.082f, 0.026f);
            h.thumb = 0.9f;
            return h;
        }

        static float Seg(float x, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        /// Called by PlayerWeapons after everything has moved this frame.
        public void Pose(PlayerArms a, float dt)
        {
            float n = Mathf.Clamp01(t / length);
            Transform view = a.view;
            Vector3 f = facing, u = Vector3.up, r = Vector3.Cross(u, f);
            GuardBody b = victim ? victim.body : null;
            Vector3 neck = b ? b.Neck.position + u * 0.03f : view.position + f * 0.5f;
            Vector3 head = b ? b.Head.position : neck + u * 0.12f;
            HandPose right = a.Away(true), left = a.Away(false);
            Vector3 rest = view.TransformPoint(new Vector3(0.3f, -0.42f, 0.25f));
            float outro = Seg(n, 0.82f, 1f);
            if (failing >= 0f && b)
            {
                // your wrist in his hand; then only your empty fingers
                Vector3 theirs = b.reachPoint, yoursAt = Vector3.Lerp(theirs, view.TransformPoint(new Vector3(0.20f, -0.22f, 0.34f)), Seg(failing, 0.34f, 0.5f));
                Vector3 blade = failing < 0.34f ? (f * 0.6f + u * 0.7f).normalized : Vector3.Slerp((u * 0.8f - f * 0.3f).normalized, (-f * 0.4f + u * 0.5f + r * 0.6f).normalized, Seg(failing, 0.34f, 0.6f));
                right = Hold(yoursAt + (failing < 0.34f ? f * 0.02f : Vector3.zero), f * 0.8f + u * 0.45f, -r + u * 0.2f, failing < 0.34f ? 0.9f : 0.35f);
                knife.SetPositionAndRotation(failing < 0.34f ? yoursAt : theirs + b.transform.forward * 0.02f, Quaternion.LookRotation(blade, r));
                left = HandPose.Lerp(left, Hold(view.TransformPoint(new Vector3(-0.16f, -0.16f, 0.40f)), f * 0.6f + u * 0.7f, f, 0.15f), Seg(failing, 0.1f, 0.3f) * (1f - Seg(failing, 0.85f, 1f)));
                a.Apply(right, left);
                return;
            }
            if (kind == Kind.Tie && b)
            {
                // cord round the wrists, pulled tight, then a hand between the shoulders
                Vector3 w = Wrists(b);
                float come = Seg(n, 0.24f, 0.38f) * (1f - Seg(n, 0.80f, 0.92f)), round = Mathf.Clamp01((n - 0.36f) / 0.20f) * Mathf.PI * 4f, tight = Seg(n, 0.55f, 0.58f) * (1f - Seg(n, 0.62f, 0.68f)), push = Seg(n, 0.66f, 0.74f);
                Vector3 loop = n < 0.57f ? r * Mathf.Cos(round) * 0.05f + u * Mathf.Sin(round) * 0.045f : Vector3.zero;
                Vector3 rh = Vector3.Lerp(w - f * 0.03f + r * (0.085f + 0.10f * tight) + loop, b.Chest.position - f * 0.17f + r * 0.10f, push), lh = Vector3.Lerp(w - f * 0.03f - r * (0.085f + 0.10f * tight), b.Chest.position - f * 0.17f - r * 0.10f, push);
                right = HandPose.Lerp(right, Hold(rh, (f * 0.9f + u * 0.15f - r * 0.35f), Vector3.Lerp((-r + u * 0.2f).normalized, f, push), Mathf.Lerp(0.62f, 0.12f, push)), come);
                left = HandPose.Lerp(left, Hold(lh, (f * 0.9f + u * 0.15f + r * 0.35f), Vector3.Lerp((r + u * 0.2f).normalized, f, push), Mathf.Lerp(0.62f, 0.12f, push)), come);
                a.Apply(right, left);
                return;
            }

            switch (kind)
            {
                case Kind.KnifeBack:
                {
                    // Left hand over the mouth, blade across the throat.
                    var mouth = Hold(head + f * 0.135f + u * 0.02f, (r + u * 0.25f), -f, 0.32f, 0.10f, 0.012f);
                    left = HandPose.Lerp(left, mouth, Seg(n, 0f, 0.14f) * (1f - Seg(n, 0.66f, 0.8f)));
                    float reach = Seg(n, 0.10f, 0.30f), slash = Seg(n, 0.37f, 0.47f), away = Seg(n, 0.52f, 0.7f);
                    Vector3 start = view.TransformPoint(new Vector3(0.28f, -0.2f, 0.34f));
                    Vector3 onThroat = neck + f * 0.115f + r * 0.115f - u * 0.015f;
                    Vector3 through = neck + f * 0.10f + r * 0.265f - u * 0.03f;
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(rest, start, Seg(n, 0f, 0.1f)), onThroat, reach), through, slash);
                    p = Vector3.Lerp(p, start, away);
                    Vector3 blade = Vector3.Slerp(Vector3.Slerp((f * 0.7f + u * 0.7f - r * 0.2f).normalized, (-r + f * 0.12f).normalized, reach), (-r * 0.55f + f * 0.8f).normalized, slash);
                    blade = Vector3.Slerp(blade, (f + u * 0.5f).normalized, away);
                    right = KnifeGrip(Vector3.Lerp(p, rest, outro), blade, f * 0.85f + u * 0.35f - r * 0.1f, f);
                    break;
                }
                case Kind.KnifeFront:
                {
                    // Grab the vest, pull him in, cut across.
                    var grab = Hold(neck - f * 0.10f - u * 0.13f - r * 0.10f, (f * 0.75f + u * 0.45f), f - u * 0.2f, 0.8f, 0.07f, 0.02f);
                    left = HandPose.Lerp(left, grab, Seg(n, 0f, 0.16f) * (1f - Seg(n, 0.7f, 0.82f)));
                    float wind = Seg(n, 0.05f, 0.3f), slash = Seg(n, 0.35f, 0.47f), away = Seg(n, 0.55f, 0.75f);
                    Vector3 side = neck - f * 0.14f + r * 0.30f + u * 0.02f, end = neck - f * 0.15f - r * 0.14f - u * 0.02f;
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(rest, side, wind), end, slash);
                    p = Vector3.Lerp(p, rest, away);
                    Vector3 blade = Vector3.Slerp((f * 0.75f + u * 0.5f - r * 0.3f).normalized, (f * 0.75f - r * 0.65f).normalized, slash);
                    right = KnifeGrip(p, blade, -r * 0.6f + f * 0.45f + u * 0.4f, -f);
                    break;
                }
                case Kind.StabBack:
                case Kind.StabFront:
                {
                    bool front = kind == Kind.StabFront;
                    HandPose hold;
                    if (front) hold = Hold(neck - f * 0.02f - u * 0.05f - r * 0.15f, (f * 0.80f + u * 0.30f + r * 0.2f), r * 0.6f + f * 0.2f - u * 0.5f, 0.55f, 0.08f, 0.02f); // on his shoulder, pulling him in
                    else hold = Hold(head + f * 0.135f + u * 0.02f, (r + u * 0.25f), -f, 0.32f, 0.10f, 0.012f);                                                          // over his mouth
                    left = HandPose.Lerp(left, hold, Seg(n, 0f, 0.14f) * (1f - Seg(n, 0.74f, 0.86f)));
                    Vector3 skin = (b ? Belly(b) + u * 0.07f : view.position + f * 0.5f - u * 0.4f) - f * 0.13f + r * (front ? 0.02f : 0.07f);
                    Vector3 ready = skin - f * 0.27f + r * 0.13f - u * (front ? 0.10f : 0.02f), deep = skin - f * 0.035f + u * 0.02f;
                    float draw = Seg(n, 0.02f, 0.18f), one = Seg(n, First - 0.055f, First + 0.01f) * (1f - Seg(n, 0.38f, 0.45f)), two = Seg(n, Second - 0.055f, Second + 0.01f) * (1f - Seg(n, 0.66f, 0.74f));
                    float drive = Mathf.Max(one, two), away = Seg(n, 0.76f, 0.9f);
                    Vector3 at = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(rest, ready, draw), deep, drive), rest, away);
                    // the blade twists a little while it is in
                    Vector3 blade = Vector3.Slerp((f * 0.9f + u * 0.35f - r * 0.35f).normalized, (f + u * (front ? 0.38f : 0.12f) - r * 0.10f).normalized, drive);
                    Vector3 edge = Quaternion.AngleAxis(26f * two * Seg(n, Second, Second + 0.1f), blade) * -u;
                    right = KnifeGrip(at, blade, u * 0.75f + f * 0.45f - r * 0.28f, edge);
                    break;
                }
                case Kind.KnifeSleep:
                {
                    // left hand over the mouth; the blade goes on the far side of the throat and is drawn toward you
                    var hush = Hold(head + u * 0.115f - f * 0.01f, f + u * 0.12f - r * 0.25f, -u, 0.28f, 0.10f, 0.012f);
                    left = HandPose.Lerp(left, hush, Seg(n, 0.02f, 0.2f) * (1f - Seg(n, 0.80f, 0.95f)));
                    float come = Seg(n, 0.10f, 0.33f), draw = Seg(n, 0.40f, 0.53f), off = Seg(n, 0.60f, 0.78f);
                    Vector3 blade = Vector3.Slerp((f * 0.7f + u * 0.7f).normalized, (f * 0.93f - u * 0.20f - r * 0.28f).normalized, come);
                    blade = Vector3.Slerp(blade, (f * 0.80f - u * 0.10f - r * 0.60f).normalized, draw);
                    Vector3 touch = Vector3.Lerp(neck + f * 0.055f + u * 0.055f, neck - f * 0.10f + u * 0.045f, draw), start = view.TransformPoint(new Vector3(0.22f, -0.20f, 0.36f));
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(rest, start, Seg(n, 0f, 0.12f)), touch - blade * 0.17f + r * 0.02f, come), start, off);
                    right = KnifeGrip(Vector3.Lerp(p, rest, outro), blade, f * 0.75f + r * -0.5f + u * 0.2f, u);
                    break;
                }
                case Kind.KnifeGround:
                {
                    var hold = Hold(head + u * 0.10f - f * 0.02f, f + u * 0.1f, -u, 0.35f);
                    left = HandPose.Lerp(left, hold, Seg(n, 0f, 0.2f) * (1f - Seg(n, 0.72f, 0.95f)));
                    float raise = Seg(n, 0.04f, 0.26f), stab = Seg(n, 0.36f, 0.45f), pull = Seg(n, 0.58f, 0.72f);
                    Vector3 high = neck + u * 0.52f + r * 0.08f - f * 0.06f, lowPoint = neck + u * 0.21f + r * 0.02f;
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(rest, high, raise), lowPoint, stab), rest, pull);
                    Vector3 blade = Vector3.Slerp((f + u * 0.4f).normalized, (-u + f * 0.12f).normalized, raise * (1f - pull));
                    right = KnifeGrip(p, blade, -r * 0.5f + f * 0.8f, -f);
                    break;
                }
                case Kind.ChokeBack:
                {
                    float squeeze = Seg(n, 0.02f, 0.13f) * (1f - Seg(n, 0.86f, 0.97f));
                    float strain = Mathf.Sin(t * 17f) * 0.006f;
                    var arm = Hold(neck + f * 0.10f - r * (0.13f + strain) + u * 0.0f, -r + f * 0.05f, -f, 0.85f, 0.03f, 0.015f);
                    right = HandPose.Lerp(right, arm, squeeze);
                    var push = Hold(head - f * 0.10f - r * 0.05f + u * 0.04f, u * 0.75f + r * 0.65f, f, 0.3f, 0.07f, 0.02f);
                    left = HandPose.Lerp(left, push, squeeze);
                    break;
                }
                case Kind.PunchFront:
                {
                    float wind = Seg(n, 0f, 0.2f), hit = Seg(n, 0.26f, 0.37f), back = Seg(n, 0.45f, 0.75f);
                    Vector3 cock = view.TransformPoint(new Vector3(0.24f, -0.1f, 0.12f)), strike = head - f * 0.10f + u * 0.02f;
                    var fist = Hold(Vector3.Lerp(Vector3.Lerp(rest, cock, wind), strike, hit), f - r * 0.15f, -u * 0.6f - r * 0.6f, 1f, 0.10f, 0f);
                    right = HandPose.Lerp(fist, right, back);
                    var guardUp = Hold(view.TransformPoint(new Vector3(-0.17f, -0.13f, 0.32f)), u + f * 0.4f, r, 1f, 0.09f, 0f);
                    left = HandPose.Lerp(left, guardUp, wind * (1f - back));
                    break;
                }
                case Kind.PunchGround:
                {
                    var hold = Hold(neck + u * 0.10f - u * 0.02f, f, -u, 0.5f);
                    left = HandPose.Lerp(left, hold, Seg(n, 0f, 0.2f) * (1f - Seg(n, 0.7f, 0.95f)));
                    float raise = Seg(n, 0.02f, 0.25f), hit = Seg(n, 0.36f, 0.45f), back = Seg(n, 0.55f, 0.8f);
                    var fist = Hold(Vector3.Lerp(head + u * 0.5f - f * 0.15f + r * 0.1f, head + u * 0.12f, hit), -u + f * 0.35f, -r, 1f, 0.10f, 0f);
                    right = HandPose.Lerp(right, fist, raise * (1f - back));
                    break;
                }
            }
            a.Apply(right, left);
        }
    }
}
