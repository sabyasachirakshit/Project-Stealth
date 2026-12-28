using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// How a guard fights and searches: cover, leaning out, reloading, going round you, falling back.
    public partial class GuardAI
    {
        enum Step { Open, ToCover, Hidden, Peek, Round, Back }

        /// He has pulled back once and stays careful.
        public bool FallenBack { get; private set; }
        public bool InCover => step == Step.Hidden || step == Step.Peek;
        public string Doing => State == GuardState.Combat ? step + (reloading > 0f ? " reloading" : "") + " " + duty : State.ToString();

        Step step;
        int cover, rounds, peeks;
        float think, stepTime, hideFor, scared, tracking, reloading, seenFor;
        bool saidReload;
        Vector3 way, lean;

        void ResetCombat()
        {
            step = Step.Open;
            cover = -1;
            rounds = magazine;
            peeks = 0;
            think = stepTime = hideFor = scared = tracking = reloading = seenFor = 0f;
            FallenBack = saidReload = false;
            duty = Duty.Hold;
        }

        void LeaveCover()
        {
            if (CoverMap.Instance) CoverMap.Instance.Leave(cover, this);
            cover = -1;
            step = Step.Open;
            if (Squad.Instance) Squad.Instance.FlankDone(this);
        }

        void To(Step next) { step = next; stepTime = 0f; }

        void StartFight(bool seen)
        {
            reaction = reactionTime * GameSettings.GuardReaction * mind.Reaction * (seen ? 1f : 1.4f);
            burst = 0;
            tracking = seenFor = 0f;
            think = Random.Range(0.15f, 0.5f);
            To(Step.Open);
            if (Squad.Instance) Squad.Instance.Say(this, seen ? new[] { "There she is!", "Contact! Open fire!", "Intruder! Right there!" }[Random.Range(0, 3)] : "I'm hit! Someone's shooting!");
        }

        /// Shot at. He feels where the bullet came from, but not how far away you are.
        void Hurt(Vector3 direction)
        {
            Scare(0.45f);
            Vector3 back = new Vector3(-direction.x, 0f, -direction.z).normalized;
            if (back.sqrMagnitude > 0.5f && !seesPlayer)
            {
                float real = Vector3.Distance(PlayerController.Instance.transform.position, transform.position);
                Vector3 guess = transform.position + Quaternion.Euler(0f, Random.Range(-14f, 14f), 0f) * back * Mathf.Clamp(real * Random.Range(0.5f, 1.3f), 5f, 32f);
                memory.Heard(guess, 0.75f);
                focus = memory.position;
            }
            if (State != GuardState.Combat) EnterCombat(false);
            // Badly hurt: he gives up (see WantsToLive), he goes down, or he fights on. He never hides behind a box and waits.
            if (health > 0f && health < maxHealth * 0.3f && !holdPosition && type != GuardType.Heavy && Random.value < 0.45f) GoDown(direction);
        }

        /// A friend who sees you calls out where you are. Good to a metre or two.
        public void Told(Vector3 position)
        {
            if (seesPlayer || State != GuardState.Combat) return;
            if (memory.Age > 0.9f) memory.Heard(position + Blur(1.6f), 0.99f);
            sinceSeen = Mathf.Min(sinceSeen, 3.2f);
        }

        /// A bullet came close.
        public void Scare(float amount) { scared = Mathf.Clamp01(scared + amount * mind.Nerves); }

        void FallBack()
        {
            FallenBack = true;
            if (!CoverMap.Instance) return;
            float now = Vector3.Distance(transform.position, memory.position);
            int i = CoverMap.Instance.Find(this, transform.position, memory.position, 34f, now + 5f, now + 34f, now + 16f);
            if (i < 0) return;
            Occupy(i, runSpeed * 1.05f);
            To(Step.Back);
            if (Squad.Instance) Squad.Instance.Say(this, "I'm hurt! Falling back!");
        }

        /// The squad sends him round your side.
        public void GoRound(Vector3 point)
        {
            if (CoverMap.Instance) CoverMap.Instance.Leave(cover, this);
            cover = -1;
            way = point;
            To(Step.Round);
            Go(way, runSpeed);
        }

        void Occupy(int i, float speed)
        {
            CoverMap.Instance.Leave(cover, this);
            CoverMap.Instance.Take(i, this);
            cover = i;
            Go(CoverMap.Instance.spots[i].at, speed);
        }

        // ---------------------------------------------------------------- the fight

        void Combat()
        {
            var p = PlayerController.Instance;
            if (p.Dead) { body.aiming = false; Enter(GuardState.Search); focus = p.transform.position; Go(focus, patrolSpeed * 1.4f); return; }
            float dt = Time.deltaTime;
            stepTime += dt;
            scared = Mathf.MoveTowards(scared, 0f, dt * 0.22f);
            tracking = seesPlayer ? Mathf.Min(tracking + dt, 3f) : Mathf.Max(tracking - dt * 0.8f, 0f);
            seenFor = seesPlayer ? seenFor + dt : 0f;
            if (seesPlayer && spottedAt < 0f) EnterCombat(true); // first he was only shot at, now he sees who it is

            Vector3 threat = memory.position;
            focus = threat;
            body.aimPoint = seesPlayer ? p.ChestPosition : threat + Vector3.up * 1.25f;

            if (Time.time > nextCall && Calling <= 0f)
            {
                nextCall = Time.time + 3f;
                AlarmSystem.Instance.CallForAlarm(this, focus);
                if (State != GuardState.Combat) return; // he is the one running
            }

            if (BombHer(p, dt)) return;
            Reload(dt);
            if (CallIn(p, dt)) return;
            if (type == GuardType.Sniper && holdPosition)
            {
                body.aiming = true;
                body.crouch = 0f;
                Face(seesPlayer ? p.transform.position : threat, 260f);
                SnipeAt(p, Vector3.Distance(transform.position, p.transform.position), dt);
                think -= dt;
                if (think <= 0f) { think = 0.4f; Decide(threat); }
                return;
            }
            think -= dt;
            if (think <= 0f) { think = Random.Range(0.3f, 0.45f); Decide(threat); if (State != GuardState.Combat) return; }
            Act(threat, dt);
        }

        void Reload(float dt)
        {
            if (reloading > 0f)
            {
                reloading -= dt;
                body.reload = 1f - Mathf.Clamp01(reloading / reloadTime);
                if (reloading > 0f) return;
                rounds = magazine;
                reloading = 0f;
                body.reload = 0f;
                Sfx.Play("MagIn", eye.position, 0.5f, 18f);
                return;
            }
            body.reload = 0f;
            bool low = rounds <= magazine / 4 && step == Step.Hidden;
            if (rounds > 0 && !low) return;
            reloading = reloadTime * Mathf.Lerp(1.2f, 0.85f, mind.skill);
            burst = 0;
            Sfx.Play("MagOut", eye.position, 0.5f, 18f);
            if (Squad.Instance && rounds <= 0) Squad.Instance.Say(this, "Reloading! Cover me!");
            if (step == Step.Peek) To(Step.Hidden);
        }

        void Decide(Vector3 threat)
        {
            // Nothing seen for a while: stop shooting at shadows and go looking.
            float patience = duty == Duty.Suppress ? 14f : holdPosition ? 14f : 16f;
            bool there = sinceSeen > 2f && !holdPosition && new Vector2(transform.position.x - threat.x, transform.position.z - threat.z).magnitude < 2.2f && Mathf.Abs(transform.position.y - threat.y) < 2f;
            if ((sinceSeen > patience || there) && step != Step.Round && step != Step.Back)
            {
                Enter(GuardState.Search);
                Awareness = 0.8f;
                if (Squad.Instance)
                {
                    string[] say = there ? new[] { "She was just here! Check every corner!", "She is still close. Search the room!", "She can't have gone far. Look everywhere!" } : new[] { "I know you are in here! Search!", "Don't let her slip away! Keep looking!" };
                    Squad.Instance.Say(this, say[Random.Range(0, say.Length)]);
                }
                return;
            }
            // You vanished: nobody waits behind a wall. They come for you, one keeps his gun on the spot.
            if (sinceSeen > 1.8f && !holdPosition && Moving && duty != Duty.Suppress && type != GuardType.Sniper && step != Step.Round && step != Step.Back && reloading <= 0f)
            {
                if (step != Step.Open) { LeaveCover(); To(Step.Open); }
                return;
            }
            if (holdPosition || !Moving || !CoverMap.Instance) { if (step != Step.Open) To(Step.Open); return; }

            float dist = Vector3.Distance(transform.position, threat);
            float ideal = preferredRange * mind.Distance * (duty == Duty.Assault ? 0.7f : 1f);
            switch (step)
            {
                case Step.Open:
                    if (type == GuardType.Heavy) return; // his armour is his cover
                    if (dist < 5.5f && seesPlayer) return; // too close to run
                    if (FindCover(threat, ideal, 17f)) return;
                    break;
                case Step.ToCover:
                    if (stepTime > 1.5f && !CoverMap.Instance.Protects(cover, threat) && !FindCover(threat, ideal, 15f)) To(Step.Open);
                    else if (stepTime > 9f) To(Step.Open);
                    break;
                case Step.Hidden:
                case Step.Peek:
                    if (!CoverMap.Instance.Protects(cover, threat)) { if (!FindCover(threat, ideal, 17f)) LeaveCover(); return; }
                    // Bold men press forward; the rest move after a few peeks so you can't wait for them.
                    bool press = duty == Duty.Assault && (sinceSeen > 2.5f || peeks >= 2) && dist > 9f;
                    if (step == Step.Hidden && reloading <= 0f && scared < 0.5f && (press || peeks >= 4))
                        if (FindCover(threat, press ? Mathf.Max(8f, dist * 0.6f) : ideal, press ? 20f : 12f)) peeks = 0;
                    break;
                case Step.Round:
                    if (Arrived && stepTime > 0.6f || stepTime > 16f || (seesPlayer && dist < 9f))
                    {
                        Squad.Instance?.FlankDone(this);
                        To(Step.Open);
                        if (!seesPlayer) sinceSeen = Mathf.Min(sinceSeen, 3f);
                    }
                    break;
                case Step.Back:
                    if (Arrived && stepTime > 0.5f || stepTime > 12f) { To(Step.Hidden); hideFor = 4f; }
                    break;
            }
        }

        bool FindCover(Vector3 threat, float ideal, float reach)
        {
            int i = CoverMap.Instance.Find(this, transform.position, threat, reach, 5f, Mathf.Max(preferredRange * 1.9f, 26f), ideal);
            if (i < 0 || i == cover) return false;
            Occupy(i, runSpeed);
            To(Step.ToCover);
            return true;
        }

        void Act(Vector3 threat, float dt)
        {
            var p = PlayerController.Instance;
            float dist = Vector3.Distance(transform.position, threat);
            body.aiming = true;
            body.crouch = 0f;
            switch (step)
            {
                case Step.Open:
                    if (agent.enabled) agent.updateRotation = false;
                    Face(threat, 420f);
                    if (holdPosition || !Moving) { if (seesPlayer) Fire(p, dist); else Pin(threat); break; }
                    if (seesPlayer)
                    {
                        if (type == GuardType.Heavy) { if (dist > preferredRange * 0.45f) Go(threat, runSpeed * 0.38f); else Stop(); }
                        else if (dist > preferredRange * 1.3f) Go(threat, runSpeed * 0.8f);
                        else if (dist < 4f) Go(transform.position - (threat - transform.position).normalized * 3f, runSpeed * 0.6f);
                        Fire(p, dist);
                    }
                    else if (sinceSeen > 0.6f)
                    {
                        if (duty == Duty.Suppress && sinceSeen < 5f) { Stop(); Pin(threat); }
                        else Go(threat, type == GuardType.Heavy ? runSpeed * 0.6f : runSpeed);
                    }
                    break;

                case Step.ToCover:
                case Step.Back:
                {
                    bool close = agent.remainingDistance < 3f && !agent.pathPending;
                    body.aiming = close || (seesPlayer && dist < 14f);
                    agent.updateRotation = !body.aiming;
                    if (body.aiming) Face(threat, 420f);
                    if (seesPlayer && dist < 14f && reloading <= 0f && step == Step.ToCover) Fire(p, dist);
                    if (step == Step.ToCover && Arrived && stepTime > 0.3f) { To(Step.Hidden); hideFor = mind.Hide * Random.Range(0.3f, 0.8f); peeks = 0; }
                    break;
                }

                case Step.Round:
                    body.aiming = seesPlayer && dist < 16f;
                    agent.updateRotation = !body.aiming;
                    if (body.aiming) { Face(threat, 420f); Fire(p, dist); }
                    break;

                case Step.Hidden:
                {
                    CoverSpot s = CoverMap.Instance.spots[Mathf.Max(0, cover)];
                    agent.updateRotation = false;
                    Face(threat, 300f);
                    // Down for a moment only: to change the magazine, or between two bursts.
                    body.crouch = s.high || stepTime > 1.1f ? 0f : 1f;
                    if ((transform.position - s.at).sqrMagnitude > 0.2f) Go(s.at, 2.2f);
                    if (reloading > 0f || stepTime < Mathf.Min(hideFor, 0.9f) + scared * 0.5f) break;
                    // Lean out: over the top, or past the side that is open.
                    if (s.high && !s.left && !s.right) { LeaveCover(); To(Step.Open); break; }
                    lean = s.at;
                    if (s.high)
                    {
                        Vector3 side = Vector3.Cross(Vector3.up, s.toward);
                        bool right = s.right && (!s.left || Vector3.Dot(threat - s.at, side) > 0f);
                        if (s.left && s.right && Physics.Linecast(s.at + side * (right ? 0.95f : -0.95f) + Vector3.up * 1.55f, threat + Vector3.up * 1.2f, Layers.World, QueryTriggerInteraction.Ignore)) right = !right;
                        lean += side * (right ? 0.95f : -0.95f);
                        Go(lean, 2.4f);
                    }
                    burst = 0;
                    reaction = Mathf.Max(reaction, 0.28f * mind.Reaction);
                    peeks++;
                    To(Step.Peek);
                    break;
                }

                case Step.Peek:
                    agent.updateRotation = false;
                    Face(threat, 420f);
                    if (seesPlayer) Fire(p, dist);
                    else if (stepTime > 0.5f) Pin(threat);
                    if (stepTime > (duty == Duty.Suppress ? 4.6f : 3.4f) + mind.skill)
                    {
                        hideFor = mind.Hide * Random.Range(0.7f, 1.4f);
                        To(Step.Hidden);
                        if (cover >= 0) Go(CoverMap.Instance.spots[cover].at, 2.6f);
                    }
                    break;
            }
        }

        // ---------------------------------------------------------------- shooting

        void Fire(PlayerController p, float dist)
        {
            reaction -= Time.deltaTime;
            if (reaction > 0f || reloading > 0f || Time.time < nextShot || dist > Mathf.Max(preferredRange * 1.8f, 24f)) return;
            if (burst <= 0 && Squad.Instance && !Squad.Instance.MayShoot(this)) { nextShot = Time.time + 0.3f; return; }

            float error = 0.011f + 0.0006f * dist;
            error *= Mathf.Lerp(2.6f, 1f, tracking / Mathf.Lerp(2.6f, 1.3f, mind.skill)); // aim settles while he follows you
            error *= 1f + Mathf.Clamp01(p.PlanarSpeed / 6f) * 1.4f;       // moving targets are harder
            error *= 1f + Mathf.Clamp01(body.speed / 4f) * 1.1f;          // so is shooting on the move
            error *= 1f + scared * 1.3f;
            error *= Mathf.Lerp(1.6f, 1f, Mathf.InverseLerp(0.15f, 0.6f, p.Visibility)); // you are hard to make out in the dark
            error *= GameSettings.GuardError * mind.Error;
            if (p.Prone) error *= 1.55f; else if (p.Crouched) error *= 1.25f;
            if (type == GuardType.Sniper) error *= 0.45f;
            Vector3 mark = GameSettings.HeadHunters ? p.HeadPosition - Vector3.up * 0.04f : p.ChestPosition;
            Shoot(mark + Random.insideUnitSphere * (error * dist * 2f));
        }

        /// Keeps your last position under fire so the others can move.
        void Pin(Vector3 threat)
        {
            if (duty != Duty.Suppress && !holdPosition) return;
            if (sinceSeen > 6f || reloading > 0f || Time.time < nextShot || type == GuardType.Sniper || !memory.sure) return;
            Vector3 at = threat + Vector3.up * 1.1f;
            // Never through a friend, never into the wall in front of him.
            if (Physics.Raycast(eye.position, (at - eye.position).normalized, 3.5f, Layers.World | 1 << Layers.Guard, QueryTriggerInteraction.Ignore)) return;
            if (burst <= 0 && Squad.Instance && !Squad.Instance.MayShoot(this)) { nextShot = Time.time + 0.3f; return; }
            Shoot(at + Random.insideUnitSphere * Mathf.Lerp(1.5f, 0.8f, mind.skill));
        }

        void Shoot(Vector3 target)
        {
            if (burst <= 0) burst = Random.Range(burstMin, burstMax + 1);
            Vector3 origin = body.gun ? Vector3.Lerp(eye.position, body.gun.muzzle.position, 0.35f) : eye.position;
            Vector3 aimDir = (target - origin).normalized;
            if (Physics.Raycast(origin + aimDir * 0.6f, aimDir, out RaycastHit friend, 12f, Layers.World | 1 << Layers.Guard, QueryTriggerInteraction.Ignore) && friend.collider.gameObject.layer == Layers.Guard && !friend.collider.transform.IsChildOf(transform))
            {
                nextShot = Time.time + 0.35f; // a friend is in the way
                return;
            }
            for (int i = 0; i < pellets; i++)
            {
                Vector3 dir = (aimDir + Random.insideUnitSphere * shotSpread).normalized;
                Vector3 end = origin + dir * 140f;
                if (Physics.Raycast(origin, dir, out RaycastHit hit, 140f, Layers.GuardShot, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var victim = hit.collider.GetComponentInParent<PlayerController>();
                    // Behind a sill there is very little of you to hit.
                    var you = PlayerController.Instance;
                    if (!victim && you.Peek > 0f)
                    {
                        float along = Vector3.Dot(you.HeadPosition - origin, dir);
                        if (along > 0f && along < hit.distance && Vector3.Distance(origin + dir * along, you.HeadPosition) < 0.24f && Random.value < 0.3f) victim = you;
                    }
                    if (victim) victim.TakeDamage(GameSettings.HeadHunters ? Random.Range(21f, 27f) / Mathf.Max(1f, pellets * 0.4f) : shotDamage * GameSettings.GuardDamage, transform.position);
                    else if (i < 3) Fx.Impact(hit, dir);
                    if (!victim) Breakable.EnemyShot(hit);
                }
                if (body.gun) Fx.Tracer(body.gun.muzzle.position, end, new Color(1f, 0.8f, 0.45f, 0.8f));
            }
            Sfx.Play(shotSound, origin, 0.75f, 120f);
            body.Fired();

            rounds--;
            burst--;
            nextShot = Time.time + (burst > 0 && rounds > 0 ? shotInterval : burstPause * Random.Range(0.75f, 1.35f));
            if (burst == 0 && step == Step.Open && !holdPosition && type != GuardType.Heavy) Go(transform.position + transform.right * Random.Range(-4f, 4f), runSpeed * 0.7f);
        }

        // ---------------------------------------------------------------- searching

        float nextShout;
        static readonly string[] SearchLines = { "Check behind the crates!", "Look in every room!", "She's hiding. I can feel it.", "You can't hide for ever!", "Cover the door, I'll look inside!", "Over here! Check this corner!", "Nobody rests until we have her!" };

        void Search()
        {
            if (seesPlayer) Face(memory.position, 240f);
            if (rounds < magazine / 2 && reloading <= 0f) { reloading = reloadTime; }
            if (reloading > 0f) { reloading -= Time.deltaTime; if (reloading <= 0f) { rounds = magazine; reloading = 0f; } }
            if (stateTime > (searchLimit > 0f ? searchLimit : mind.SearchTime * (GameSettings.Tough ? 1.4f : 1f)) && !AlarmSystem.Instance.Active && !Stares || holdPosition && type == GuardType.Sniper && Awareness <= 0.02f && stateTime > 6f && !AlarmSystem.Instance.Active)
            {
                if (Squad.Instance && Random.value < 0.4f) Squad.Instance.Say(this, "Nothing here. Back to your posts, but stay sharp.", "Radio");
                BackToPatrol();
                return;
            }
            if (holdPosition) { Face(focus, 150f); if (type == GuardType.Sniper) { body.aiming = true; body.aimPoint = Scope(focus); } return; }
            if (!Arrived) return;

            waitLeft += Time.deltaTime;
            transform.Rotate(0f, Mathf.Sin(waitLeft * 4.2f) * 170f * Time.deltaTime, 0f); // looks left and right, quickly
            if (waitLeft < (GameSettings.Tough ? 0.65f : 1.1f)) return;
            waitLeft = 0f;
            if (Squad.Instance && Time.time > nextShout)
            {
                nextShout = Time.time + Random.Range(9f, 15f);
                Squad.Instance.Say(this, SearchLines[Random.Range(0, SearchLines.Length)]);
            }
            Go(Squad.Instance ? Squad.Instance.SearchNext(this) : focus + Blur(13f), runSpeed * (GameSettings.Tough ? 0.95f : memory.Age < 50f ? 0.85f : 0.6f));
        }
    }
}
