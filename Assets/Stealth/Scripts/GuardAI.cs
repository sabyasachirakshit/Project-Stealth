#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    public enum GuardState { Sleep, Patrol, Investigate, Search, Combat, Grabbed, Downed, Out, Runner, Surrender, Tied }
    public enum GuardType { Rifleman, Shotgunner, Heavy, Sniper, Officer, Signaller }

    /// Patrols, sees, hears, investigates, finds bodies, calls the alarm and shoots back.
    /// Fighting and searching live in GuardCombat.cs, his eyes and memory in GuardMinds.cs, teamwork in Squad.cs.
    public partial class GuardAI : MonoBehaviour
    {
        public static readonly List<GuardAI> All = new List<GuardAI>();

        public GuardType type;

        [Header("Route (one point = stands guard there)")]
        public Vector3[] waypoints;
        public float waitAtPoint = 3f;
        [Tooltip("Tower guards never leave their spot.")]
        public bool holdPosition;
        [Tooltip("Sits at the first waypoint until disturbed.")]
        public bool seated;
        [Tooltip("Sleeps until something wakes him.")]
        public bool asleep;
        [Tooltip("Where he stands up, if he starts asleep.")]
        public Vector3 bedside;

        [Header("Senses")]
        public float viewRange = 30f;
        public float viewHalfAngle = 55f;
        public float reactionTime = 0.6f;

        [Header("Mind")]
        public GuardMind mind = new GuardMind();

        [Header("Body")]
        public float maxHealth = 130f;
        [Range(0f, 1f), Tooltip("Share of body damage his vest stops. Heads are never protected.")]
        public float armour = 0.45f;
        public float patrolSpeed = 1.4f;
        public float runSpeed = 4.4f;

        [Header("Gun")]
        public string shotSound = "Rifle";
        public float shotDamage = 9f;
        public int pellets = 1;
        public float shotSpread = 0f;
        public float shotInterval = 0.12f;
        public int burstMin = 3, burstMax = 6;
        public float burstPause = 1.1f;
        public float preferredRange = 20f;
        public int ammo = 20;
        [Tooltip("Shots before he has to reload.")]
        public int magazine = 30;
        public float reloadTime = 2.6f;

        [Header("References")]
        public Transform eye;
        public GuardBody body;

        public GuardState State { get; private set; }
        public float Awareness { get; private set; }
        public bool IsOut => State == GuardState.Out;
        public bool Active => State != GuardState.Out && State != GuardState.Grabbed && State != GuardState.Downed && State != GuardState.Surrender && State != GuardState.Tied;
        public bool Unconscious { get; private set; }
        public bool Tagged { get; private set; }
        /// Free to run for the alarm.
        public bool CanRun => Active && rising < 0f && !paused && !holdPosition && State != GuardState.Sleep && State != GuardState.Runner;
        public Vector3 BodyPosition => body.Center;
        public Vector3 HeadPosition => body.Head ? body.Head.position + Vector3.up * 0.08f : eye.position;

        [System.NonSerialized] public bool discovered; // body already found
        [System.NonSerialized] public bool missed;     // did not answer the radio
        [System.NonSerialized] public float outAt;     // when he went down
        [System.NonSerialized] public Duty duty;       // given by the squad
        public readonly GuardMemory memory = new GuardMemory();
        public bool Sees => seesPlayer;
        /// Something happened lately: he looks harder and walks faster.
        public bool Wary => Time.time < waryUntil;
        public static bool Blind;                      // nobody sees you (self-test)
        [System.NonSerialized] public bool paused;     // stands still and notices nothing (self-test)

        NavMeshAgent agent;
        float health, waitLeft, stateTime, sinceSeen, nextShot, nextCall, runTime, bodyCheck, reaction, moan, turnSpeed;
        int waypoint, burst;
        bool seesPlayer;
        Vector3 lastSeenAt;
        /// He has noticed something, you are gone, and he still stares at the place.
        bool Stares => holdPosition && !seesPlayer && Awareness > 0.02f;
        float waryUntil, spottedAt, skullHits;
        int skullFrame;
        GuardSenses senses;
        Vector3 focus, homeForward, alarmAt;
        AlarmButton button;
        int runStage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); }

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = maxHealth;
            State = asleep ? GuardState.Sleep : GuardState.Patrol;
            Awareness = waitLeft = stateTime = sinceSeen = nextShot = reaction = moan = 0f;
            nextCall = runTime = 0f;
            button = null;
            runStage = 0;
            bodyCheck = Random.value;
            waypoint = burst = 0;
            rising = -1f;
            lastSeenAt = transform.position + transform.forward * 20f;
            Tagged = Unconscious = discovered = seesPlayer = missed = false;
            waryUntil = spottedAt = outAt = -1f;
            skullHits = 0f;
            skullFrame = -1;
            turnSpeed = 0f;
            memory.Clear();
            senses = new GuardSenses(this);
            agent.avoidancePriority = Random.Range(35, 65);
            ResetCombat();
            ResetHabits();
            homeForward = transform.forward;
            ResetSpecial();
            ResetSentry();
            ResetBurn();
            ResetSurrender();
            ResetRevenge();
            ResetGrenade();
            ResetTough();
            ResetMorning();
        }

        void Start()
        {
            body.sleeping = asleep;
            body.sitting = seated;
            // The agent starts disabled because the walkable area is baked at launch.
            if (asleep || seated || holdPosition) return;
            StartWalking();
            if (State == GuardState.Patrol && waypoints != null && waypoints.Length > 0) Go(waypoints[0], patrolSpeed);
        }

        void StartWalking()
        {
            agent.enabled = true;
            agent.speed = patrolSpeed;
        }

        /// Your own bullet is on its way to him. Until it is there he does not know, and stays exactly as he is.
        [System.NonSerialized] public bool BulletComing;

        void Update()
        {
            if (lobbing >= 0f && (IsOut || State == GuardState.Grabbed || State == GuardState.Downed)) Fumble();
            if (paused || IsOut || BulletComing || State == GuardState.Grabbed || !MissionManager.Running) return;
            stateTime += Time.deltaTime;
            if (lobbing >= 0f && State != GuardState.Combat && !foe) DropBomb();

            if (GetUp()) return;
            if (State == GuardState.Downed) { Downed(); return; }
            if (State == GuardState.Sleep) { Sleep(); return; }
            if (State == GuardState.Surrender) { Surrendered(); return; }
            if (State == GuardState.Tied) { TiedUp(); return; }
            if (Panics()) return;
            if (AtYourBody(Time.deltaTime)) return;
            if (lobbing < 0f && Ducking()) return;

            Sense();
            Hunt();
            LookForBodies();
            if (foe && State != GuardState.Runner && !(State == GuardState.Combat && seesPlayer && Vector3.Distance(transform.position, lastSeenAt) < 12f) && FightGun(Time.deltaTime))
            {
                body.speed = Moving ? agent.velocity.magnitude : 0f;
                body.velocity = Moving ? agent.velocity : Vector3.zero;
                return;
            }

            switch (State)
            {
                case GuardState.Patrol: Patrol(); break;
                case GuardState.Investigate: Investigate(); break;
                case GuardState.Search: Search(); break;
                case GuardState.Combat: Combat(); break;
                case GuardState.Runner: RunAlarm(); break;
            }

            body.speed = Moving ? agent.velocity.magnitude : 0f;
            body.velocity = Moving ? agent.velocity : Vector3.zero;
            if (State != GuardState.Combat && !(State == GuardState.Runner && blockedFor > 0f) && !(type == GuardType.Sniper && holdPosition))
            {
                body.aiming = State == GuardState.Search && body.speed < 2.2f;
                body.aimPoint = eye.position + transform.forward * 12f;
                body.crouch = 0f;
                body.reload = 0f;
            }
            Vector3 e = eye.localPosition;
            e.y = Mathf.Lerp(1.68f, 1.12f, body.Crouched);
            eye.localPosition = e;
        }

        // ---------------------------------------------------------------- senses

        void Sense()
        {
            float rate = Blind ? 0f : senses.Look();
            seesPlayer = rate > 0f;
            if (State == GuardState.Runner) { Awareness = 1f; return; } // nothing stops him but you
            var player = PlayerController.Instance;

            if (seesPlayer)
            {
                sinceSeen = 0f;
                lastSeenAt = player.transform.position;
                Awareness = Mathf.Min(1f, Awareness + rate * Time.deltaTime);
                if (State != GuardState.Patrol) { memory.Saw(player.transform.position, player.Velocity); focus = memory.position; }
                if (Awareness >= 1f && State != GuardState.Combat) { memory.Saw(player.transform.position, player.Velocity); EnterCombat(true); }
                else if (Awareness > 0.4f && State == GuardState.Patrol) Suspect(player.transform.position);
            }
            else
            {
                sinceSeen += Time.deltaTime;
                // What he has noticed stays with him for a while, wherever you hide. Only then does it fade.
                if (State != GuardState.Combat && sinceSeen > (type == GuardType.Sniper ? 14f : Wary ? 11f : 8f))
                    Awareness = Mathf.Max(0f, Awareness - Time.deltaTime * (State == GuardState.Patrol ? Wary ? 0.2f : 0.35f : 0.15f));
            }
        }

        /// Stays on edge for a while.
        public void StayWary(float seconds) { waryUntil = Mathf.Max(waryUntil, Time.time + seconds); }

        /// Sent by the others to look at a place. He does not know what he will find.
        public void CheckOn(Vector3 position)
        {
            if (paused || State != GuardState.Patrol) return;
            StayWary(90f);
            Suspect(position);
        }

        public void Hear(Vector3 position, float radius)
        {
            if (paused || BulletComing || !Active || State == GuardState.Combat || State == GuardState.Runner || !SameLevel(position)) return;
            radius *= GameSettings.GuardHearing;
            if (Weather.Instance && radius < 30f) radius *= 1f - 0.18f * Weather.Instance.Fall * (1f - Weather.Instance.Sheltered); // rain covers small sounds
            if (State == GuardState.Sleep) radius *= 0.45f;
            float d = Vector3.Distance(position, transform.position);
            if (d > radius) return;
            if (d > radius * 0.55f && Physics.Linecast(position + Vector3.up, eye.position, Layers.World, QueryTriggerInteraction.Ignore)) return;

            if (State == GuardState.Sleep) WakeUp(position, radius >= 13f);
            else if (radius >= 30f) Alert(position + Blur(d * 0.12f)); // gunfire or an explosion: he knows roughly where from
            else if (State == GuardState.Search) { memory.Heard(position, 0.7f); focus = position; waitLeft = 0f; Go(focus, runSpeed * 0.65f); }
            else Suspect(position);
        }

        /// A laser dot in front of him: he spins round and goes to see who is aiming there.
        public void SawLaser(Vector3 from, bool onFriend)
        {
            if (paused || !Active) return;
            StayWary(120f);
            string[] say = onFriend ? new[] { "Watch out! There is a laser on you!" } : new[] { "What is that red dot?  ... Who's there?", "A laser! Someone is behind us!", "Is somebody aiming at that wall?" };
            if (Squad.Instance) Squad.Instance.Say(this, say[Random.Range(0, say.Length)]);
            Vector3 guess = from + Blur(Vector3.Distance(from, transform.position) * 0.10f);
            if (onFriend) { Alert(guess); return; }
            Suspect(guess);
            waitLeft = Mathf.Max(waitLeft, 1.5f); // turns round and looks first
        }

        /// A bullet went past: he looks at where it came from.
        public static void BulletPassed(Vector3 from, Vector3 to, GuardAI except)
        {
            Vector3 dir = to - from;
            float len = dir.magnitude;
            if (len < 0.1f) return;
            dir /= len;
            for (int i = 0; i < All.Count; i++)
            {
                GuardAI g = All[i];
                if (g == except || g.paused || !g.Active || g.State == GuardState.Runner) continue;
                Vector3 rel = g.eye.position - from;
                float along = Mathf.Clamp(Vector3.Dot(rel, dir), 0f, len);
                float miss = Vector3.Distance(g.eye.position, from + dir * along);
                if (miss > (g.State == GuardState.Sleep ? 1.5f : 3.5f)) continue;
                if (g.State == GuardState.Combat) { g.Scare((1f - miss / 3.5f) * 0.5f); continue; }
                Vector3 guess = g.transform.position + (from - g.transform.position) * Random.Range(0.55f, 0.95f) + Blur(len * 0.08f);
                if (g.State == GuardState.Sleep) g.WakeUp(guess, true);
                else g.Alert(guess);
            }
        }

        void LookForBodies()
        {
            bodyCheck -= Time.deltaTime;
            if (bodyCheck > 0f || State == GuardState.Runner) return;
            bodyCheck = 0.4f;
            foreach (var g in All)
            {
                if ((!g.IsOut && g.State != GuardState.Downed && g.State != GuardState.Tied) || g.discovered) continue;
                Vector3 at = g.BodyPosition + Vector3.up * 0.15f;
                Vector3 to = at - eye.position;
                if (to.magnitude > 16f) continue;
                if (Vector3.Angle(transform.forward, new Vector3(to.x, 0f, to.z)) > viewHalfAngle) continue;
                if (Physics.Linecast(eye.position, at, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                g.discovered = true;
                g.missed = true;
                Hud.Message(g.Tied ? "A guard found the man you tied up!" : "A guard found a body!");
                if (Squad.Instance) Squad.Instance.Say(this, "Man down! Over here!");
                foreach (var other in All) if (Vector3.Distance(other.transform.position, transform.position) < 60f) other.StayWary(150f);
                // He calls the men near him over. No alarm: he has not seen you.
                foreach (var other in All) if (Vector3.Distance(other.transform.position, transform.position) < (GameSettings.Tough ? 60f : 20f)) other.Alert(g.BodyPosition);
                break;
            }
        }

        public void Tag()
        {
            if (Tagged || IsOut) return;
            Tagged = true;
            body.Tag(true);
            foreach (var g in All) g.body.Mask(); // needed once anyone is tagged
            Sfx.Play2D("Tag", 0.5f);
        }

        // ---------------------------------------------------------------- state changes

        void Enter(GuardState next)
        {
            StopHabit();
            if (next != GuardState.Combat) StopCalling();
            blockedFor = 0f;
            State = next;
            body.climb = 0f;
            body.reaching = false;
            stateTime = 0f;
            waitLeft = 0f;
            searchLimit = -1f;
            LeaveCover();
            if (seated && next != GuardState.Patrol)
            {
                seated = body.sitting = false;
                if (!holdPosition) StartWalking();
            }
            if (agent.enabled) agent.updateRotation = true;
        }

        float rising = -1f;
        Vector3 wakeAt;
        bool wakeAlarmed;
        /// He is getting out of bed.
        public bool Rising => rising >= 0f;

        void WakeUp(Vector3 position, bool alarmed, bool atOnce = false)
        {
            asleep = false;
            Vector3 bed = transform.position, out_ = bedside - bed; out_.y = 0f;
            Vector3 to = position - bedside; to.y = 0f;
            State = GuardState.Patrol;
            if (!atOnce && out_.sqrMagnitude > 0.2f)
            {
                // sits up, legs over the end of the bed, up
                body.BeginRise(bed + out_.normalized * 0.98f + Vector3.up * 0.80f);
                transform.SetPositionAndRotation(bedside, Quaternion.LookRotation(out_));
                rising = 0f; wakeAt = position; wakeAlarmed = alarmed;
                Sfx.Play("Draw", bed, 0.35f, 9f, 0.2f);
                return;
            }
            body.Snap();
            transform.position = bedside;
            StartWalking();
            if (to.sqrMagnitude > 0.1f) transform.rotation = Quaternion.LookRotation(to);
            if (alarmed) Alert(position);
            else Suspect(position);
            waitLeft = Mathf.Max(waitLeft, 1.6f); // groggy
        }

        /// Returns true until he stands beside his bed.
        bool GetUp()
        {
            if (rising < 0f) return false;
            rising += Time.deltaTime / (wakeAlarmed ? 1.9f : 2.9f);
            body.rise = rising; body.speed = 0f; body.aiming = false;
            if (rising < 1f) return true;
            rising = body.rise = -1f;
            StartWalking();
            State = GuardState.Patrol;
            if (wakeAlarmed) { calmly = false; Alert(wakeAt); } else if (!GoodMorning()) Suspect(wakeAt);
            return false;
        }

        void Sleep()
        {
            Morning();
            if (State != GuardState.Sleep) return;
            moan -= Time.deltaTime;
            if (moan < 0f)
            {
                moan = Random.Range(4.5f, 7f);
                Sfx.Play("Snore", HeadPosition, 0.35f, 9f, 0.12f);
            }
        }

        void Suspect(Vector3 position)
        {
            if (rising >= 0f) { wakeAt = position; calmly = false; return; }
            Awareness = Mathf.Max(Awareness, 0.42f);
            memory.Heard(position, 0.5f);
            focus = position;
            if (State == GuardState.Investigate)
            {
                // Already on the way: just change course.
                stateTime = 0f;
                if (waitLeft <= 0f) { waitLeft = 0f; Go(focus, GameSettings.Tough ? runSpeed * 0.72f : patrolSpeed * 1.35f); }
                return;
            }
            Sfx.Play("Radio", eye.position, 0.2f, 18f);
            Enter(GuardState.Investigate);
            waitLeft = GameSettings.Tough ? 0.6f : 1.1f; // looks first, then walks over
            Stop();
        }

        /// Knows something is wrong: runs to the spot and searches around it.
        /// Seven metres of earth lie between the bunker and the base: nobody hears through that.
        bool SameLevel(Vector3 p) => p.y < -3f == transform.position.y < -3f;

        public void Alert(Vector3 position)
        {
            if (paused || BulletComing || !Active || State == GuardState.Combat || State == GuardState.Runner || !SameLevel(position)) return;
            if (rising >= 0f) { wakeAt = position; wakeAlarmed = true; return; }
            if (State == GuardState.Sleep) { WakeUp(position, true); return; }
            memory.Heard(position, 0.6f);
            focus = position;
            StayWary(120f);
            Awareness = Mathf.Max(Awareness, 0.6f);
            bool shout = State != GuardState.Search;
            Enter(GuardState.Search);
            Go(focus, runSpeed);
            if (shout && Random.value < 0.5f) Sfx.Play(Sfx.Any("GuardAlert", 3), eye.position, 0.6f, 40f);
        }

        /// seen: he saw you himself. Otherwise he only knows he is being shot at.
        void EnterCombat(bool seen)
        {
            if (!Active || rising >= 0f) return;
            if (seen && Time.time > spottedAt + 20f)
            {
                spottedAt = Time.time;
                Sfx.Play2D("Detected", 0.45f);
                MissionManager.Instance.Spotted();
            }
            if (State == GuardState.Combat) return;
            if (Unarmed) { PutHandsUp(); return; }
            Enter(GuardState.Combat);
            StayWary(200f);
            Awareness = 1f;
            sinceSeen = seen ? 0f : 0.6f;
            focus = memory.position;
            StartFight(seen);
            nextCall = Time.time + (seen ? 1.2f : 4f); // shot from the dark, he looks after himself first
            for (int i = 0; i < All.Count; i++) // shouts to anyone nearby
                if (All[i] != this && Vector3.Distance(All[i].transform.position, transform.position) < 30f) All[i].Alert(focus);
        }

        // ---------------------------------------------------------------- the run for the alarm

        public void RunForAlarm(AlarmButton target, Vector3 seenAt)
        {
            button = target;
            alarmAt = seenAt;
            Enter(GuardState.Runner);
            runTime = 0f;
            runStage = 0;
            if (agent.enabled) agent.updateRotation = true;
            Go(target.stand.position, runSpeed * 1.08f);
            Sfx.Play(Sfx.Any("GuardAlert", 3), eye.position, 0.9f, 50f);
        }

        /// 0 run to the tower, 1 press the switch.
        void RunAlarm()
        {
            body.reaching = false;
            if (button.Broken || AlarmSystem.Instance.Offline || AlarmSystem.Instance.Active) { GiveUp(); return; }
            runTime += Time.deltaTime;
            if (runStage == 0)
            {
                if (Blocked(Time.deltaTime)) return;
                Vector3 to = button.stand.position - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.7f || (Arrived && runTime > 1f && to.magnitude < 2f)) { runStage = 1; runTime = 0f; Stop(); }
                else if (runTime > 60f) GiveUp();
                return;
            }
            Face(button.transform.position, 540f);
            if (runTime < 0.45f) return;
            body.reaching = true;
            body.reachPoint = button.knob ? button.knob.position : button.transform.position;
            if (runTime < 1.3f) return;
            button.Press(alarmAt);
            focus = alarmAt;
            Enter(GuardState.Search);
            Go(focus, runSpeed);
        }

        void GiveUp()
        {
            focus = alarmAt;
            Enter(GuardState.Search);
            Go(focus, runSpeed);
        }

        // ---------------------------------------------------------------- behaviour

        void Patrol()
        {
            if (seated) { SeatedHabits(); return; }
            if (waypoints == null || waypoints.Length == 0) return;
            if (holdPosition && type == GuardType.Sniper) { Watch(); return; }
            if (holdPosition)
            {
                if (Stares) { Face(lastSeenAt, 90f); return; }
                // Tower: slowly scan left and right.
                Vector3 look = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.45f + transform.position.x) * 55f, 0f) * homeForward;
                Face(transform.position + look, 60f);
                return;
            }
            if (Habits()) return;
            if (!Arrived) return;

            waitLeft += Time.deltaTime;
            if (waypoints.Length == 1) Face(transform.position + homeForward, 120f);
            else if (waitLeft > 0.8f && waitLeft < waitAtPoint - 0.6f)
                transform.Rotate(0f, Mathf.Sin(waitLeft * 1.8f) * (Wary ? 75f : 45f) * Time.deltaTime, 0f);

            if (waitLeft < waitAtPoint || waypoints.Length == 1) return;
            waitLeft = 0f;
            waypoint = (waypoint + 1) % waypoints.Length;
            Go(waypoints[waypoint], patrolSpeed * (Wary ? 1.2f : 1f));
        }

        void Investigate()
        {
            if (holdPosition)
            {
                // up here he cannot go and look: his eyes stay on the spot until he is calm again
                Face(focus, 200f);
                if (type == GuardType.Sniper) { body.aiming = true; body.aimPoint = Scope(focus); }
                if (Awareness <= 0.02f && stateTime > 3f) BackToPatrol();
                return;
            }
            if (waitLeft > 0f)
            {
                Face(focus, 200f);
                waitLeft -= Time.deltaTime;
                if (waitLeft <= 0f) Go(focus, GameSettings.Tough ? runSpeed * 0.72f : patrolSpeed * 1.35f);
                return;
            }
            if (!holdPosition && !Arrived && stateTime < 30f) return;
            waitLeft -= Time.deltaTime;
            LookAround();
            if (GameSettings.Tough && waitLeft < -1.2f) TurnOver(focus);
            else if (waitLeft < -5f) BackToPatrol();
        }

        void BackToPatrol()
        {
            Enter(GuardState.Patrol);
            Awareness = Mathf.Min(Awareness, 0.35f);
            StayWary(150f);
            reloading = 0f;
            if (waypoints != null && waypoints.Length > 0) Go(waypoints[waypoint], patrolSpeed);
        }

        // ---------------------------------------------------------------- damage

        public void TakeHit(float amount, BodyPart part, Vector3 direction, Vector3 point, float pierce = 0f, bool blast = false, Collider collider = null)
        {
            if (!blast && part == BodyPart.Head && skullFrame != Time.frameCount)
            {
                // The first bullet kills. It takes a few more before the skull gives way.
                skullFrame = Time.frameCount;
                skullHits += amount > 90f ? 1.5f : 1f;
            }
            if (!blast) Bleeding.Of(this).Open(collider ? collider.transform : body.Chest, point, -direction, part == BodyPart.Head ? 1.6f : part == BodyPart.Torso ? 1f : 0.6f);
            if (IsOut)
            {
                if (part == BodyPart.Head && !blast && skullHits >= 3f) body.BurstHead(direction, point);
                body.Kick(collider, direction * 1.5f, point);
                return;
            }
            float raw = amount;
            if (part == BodyPart.Head && !blast) amount = maxHealth * 10f;
            else if (part == BodyPart.Torso) amount *= (1f - armour * (1f - pierce)) * (blast ? 1f : GameSettings.GuardVest);
            else amount *= 0.75f;
            if (State == GuardState.Patrol || State == GuardState.Investigate) amount *= 1.4f; // caught off guard
            if (State == GuardState.Sleep || rising >= 0f) amount = maxHealth * 10f; // an easy target

            bool heavyHit = raw > 90f && part != BodyPart.Head && !blast; // a rifle bullet that size takes any man off his feet
            health -= amount;
            if (health > 0f && heavyHit && Active && !holdPosition && type != GuardType.Heavy) { body.Flinch(); GoDown(direction); return; }
            if (health > 0f && State != GuardState.Downed)
            {
                body.Flinch();
                Sfx.Play(Sfx.Any("GuardHurt", 3), eye.position, 0.8f, 28f, 0.1f);
                if (State == GuardState.Sleep) WakeUp(transform.position - direction * 6f, true);
                if (Active && !blast && WantsToLive()) { PutHandsUp(); return; }
                if (State != GuardState.Runner && Active) Hurt(direction);
                return;
            }

            bool instant = part == BodyPart.Head || blast || State == GuardState.Downed || State == GuardState.Surrender || State == GuardState.Tied || type == GuardType.Heavy || State == GuardState.Sleep || rising >= 0f;
            if (!instant && !holdPosition && Random.value < (part == BodyPart.Limb ? 0.85f : 0.6f)) { GoDown(direction); return; } // a body shot often leaves him lying there
            Kill(direction * (blast ? 4f : part == BodyPart.Head ? 1.8f : 1.3f), true, !blast && part == BodyPart.Head);
            body.Kick(collider, direction * 2.5f, point);
        }

        /// A blast that did not kill him: he lies on the ground, badly hurt.
        public void KnockedOver()
        {
            if (Active && !holdPosition && type != GuardType.Heavy && State != GuardState.Sleep) GoDown();
        }


        /// Held by the player for a takedown.
        public void Grab()
        {
            if (State == GuardState.Sleep || rising >= 0f) body.Snap();
            rising = -1f;
            Enter(GuardState.Grabbed);
            Awareness = 0f;
            agent.enabled = false;
            body.aiming = false;
            body.sitting = false;
            body.speed = 0f;
            body.gripped = true;
            body.crawl = 0f;
            body.handsUp = 0f;
        }

        /// He tore himself loose: the knife is gone and he knows exactly where you are.
        public void BreakFree(Vector3 you, bool wasAsleep)
        {
            body.reaching = false;
            body.struggle = body.headTilt = body.bend = body.pain = body.shut = 0f;
            body.gripped = false;
            State = GuardState.Patrol;
            if (wasAsleep) { State = GuardState.Sleep; WakeUp(you, true, true); waitLeft = 0f; }
            else
            {
                Vector3 to = you - transform.position; to.y = 0f;
                transform.rotation = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? to : transform.forward);
                if (holdPosition) transform.position = waypoints[0];
                else
                {
                    if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) transform.position = hit.position;
                    seated = body.sitting = false;
                    StartWalking();
                }
            }
            memory.Saw(you, Vector3.zero);
            EnterCombat(true);
            reaction = 0.9f; // he has to bring his gun up first
        }

        public void Kill(Vector3 push, bool blood, bool silent = false)
        {
            if (IsOut) return;
            if (!silent) Sfx.Play(Sfx.Any("GuardDeath", 3), HeadPosition, 0.75f, 26f, 0.06f);
            MissionManager.Instance.kills++;
            Anger++;
            Finish(push);
            if (blood && Bleeding.Of(this).Holes == 0) Bleeding.Of(this).Open(body.Chest, body.Center, Vector3.down, 1.5f);
        }

        public void KnockOut(Vector3 push)
        {
            if (IsOut) return;
            Unconscious = true;
            MissionManager.Instance.knockouts++;
            Finish(push);
        }

        void Finish(Vector3 push)
        {
            rising = body.rise = -1f;
            LeaveCover();
            StopHabit();
            StopCalling();
            body.handsUp = body.nudge = 0f;
            State = GuardState.Out;
            outAt = Time.time;
            Awareness = 0f;
            body.climb = 0f;
            body.reaching = false;
            agent.enabled = false;
            body.Tag(false);
            body.GoLimp(push);
        }

        // ---------------------------------------------------------------- movement helpers

        /// Two men never stand in the same place. A man who has given up does not step aside, so the others walk round him.
        public static void KeepApart()
        {
            const float Room = 0.78f;
            for (int i = 0; i < All.Count; i++)
            {
                GuardAI a = All[i];
                if (!a.TakesRoom) continue;
                for (int j = i + 1; j < All.Count; j++)
                {
                    GuardAI b = All[j];
                    Vector3 d = b.transform.position - a.transform.position;
                    if (d.x > Room || d.x < -Room || d.z > Room || d.z < -Room || Mathf.Abs(d.y) > 1.2f || !b.TakesRoom) continue;
                    d.y = 0f;
                    float far = d.magnitude;
                    if (far >= Room) continue;
                    bool ma = a.StepsAside, mb = b.StepsAside;
                    if (!ma && !mb) continue;
                    Vector3 way = far > 0.01f ? d / far : Quaternion.Euler(0f, i * 37f, 0f) * Vector3.forward;
                    way = Quaternion.Euler(0f, 24f, 0f) * way; // a little sideways, so they slide past each other
                    float push = Mathf.Min(Room - far, 7f * Time.deltaTime);
                    if (ma) a.agent.Move(-way * (mb ? push * 0.5f : push));
                    if (mb) b.agent.Move(way * (ma ? push * 0.5f : push));
                }
            }
        }

        bool TakesRoom => !IsOut && State != GuardState.Downed && State != GuardState.Tied && State != GuardState.Sleep && State != GuardState.Grabbed && !seated && rising < 0f;
        bool StepsAside => Moving && !holdPosition && !paused && State != GuardState.Surrender && Habit != Pastime.Chat;

        bool Moving => agent.enabled && agent.isOnNavMesh;
        bool Arrived => !Moving || (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.15f);

        void Go(Vector3 point, float speed)
        {
            if (!Moving) return;
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas) && !NavMesh.SamplePosition(point, out hit, 14f, NavMesh.AllAreas)) return;
            agent.isStopped = false;
            agent.speed = speed;
            agent.SetDestination(hit.position);
        }

        void Stop() { if (Moving) agent.isStopped = true; }

        void Face(Vector3 point, float degreesPerSecond)
        {
            Vector3 to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.01f) return;
            // Eases in and out of the turn instead of snapping.
            float now = transform.eulerAngles.y, want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, Mathf.SmoothDampAngle(now, want, ref turnSpeed, 0.11f, degreesPerSecond), 0f);
        }

        static Vector3 Blur(float metres) { Vector2 r = Random.insideUnitCircle * metres; return new Vector3(r.x, 0f, r.y); }

        void LookAround() { transform.Rotate(0f, Mathf.Sin(Time.time * 1.5f) * 75f * Time.deltaTime, 0f); }
    }
}
