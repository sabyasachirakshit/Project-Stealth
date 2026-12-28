#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// A gun on a tripod that watches by itself. It locks on fast and kills in two or three hits.
    /// Stay out of its light, stay in the dark, shoot it to pieces, or take it over at the fire control computer.
    public class SentryGun : MonoBehaviour, IShootable
    {
        public static readonly List<SentryGun> All = new List<SentryGun>();
        /// The guns listen to you now and shoot at guards.
        public static bool Yours { get; set; }
        /// Once they are yours: true = they fire on their own, false = only when you pull the trigger.
        public static bool Automatic { get; private set; } = true;
        /// You have said how they should work.
        public static bool Chosen { get; private set; }
        /// Until you choose they hold their fire.
        public static void Wait() { if (!Chosen) { SetAutomatic(false); Chosen = false; } }
        public static void SetAutomatic(bool on) { Automatic = on; Chosen = true; foreach (var s in All) { s.prey = null; s.Awareness = 0f; s.sees = false; } }

        public Transform yaw, tilt, muzzle, eye;
        public Light beam, flash;
        public Renderer lens;
        public Material hostile, friendly, dead;
        public float range = 38f, arc = 62f;
        [Tooltip("Rifle bullets it can take.")]
        public float toughness = 45f;

        public bool Broken { get; private set; }
        /// For the self-test.
        public string Report => $"aware {Awareness:0.00} sees {sees} shots {shots} hits {hits} last hit {struck} off {Vector3.Angle(tilt.forward, aim - tilt.position):0}";
        int shots, hits;
        string struck = "";
        /// 0 = nothing, 1 = locked on.
        public float Awareness { get; private set; }
        [System.NonSerialized] public bool byHand;
        /// It has you in its picture right now.
        public bool SeesYou => sees && !Yours;
        /// When it fired last.
        public float FiredAt { get; private set; } = -99f;
        public bool Firing => !Broken && Time.time - FiredAt < 1.4f;

        float turn, pitch, sweep, nextShot, nextLook, nextBeep, lost, flashUntil, damage, recoil;
        bool sees, told;
        GuardAI prey;
        Vector3 aim;
        Vector3 tiltHome;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { All.Clear(); Forget(); }
        public static void Forget() { Yours = Chosen = false; Automatic = true; driven = null; drivenAt = -99f; }
        static SentryGun driven;
        static float drivenAt = -99f;
        /// The gun you fire with your own hand. For the guards that is the one somebody has hacked.
        public static SentryGun Driven => driven && !driven.Broken && Time.time - drivenAt < 25f ? driven : null;

        /// 1 = like new, 0 = scrap.
        public float Health => Mathf.Clamp01(1f - damage / toughness);
        /// When it was last hit, for the bar above it.
        public float HitAt { get; private set; }
        public bool Tagged { get; private set; }
        public void Tag() { if (Tagged || Broken) return; Tagged = true; Sfx.Play2D("Tag", 0.5f); }
        /// How hard the next bullet hits. 1 = a rifle.
        public static float Power = 1f;
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Awake()
        {
            Broken = byHand = sees = told = Tagged = false;
            HitAt = -99f;
            Awareness = turn = pitch = nextShot = nextLook = nextBeep = lost = damage = recoil = 0f;
            flashUntil = -1f;
            FiredAt = -99f;
            sweep = Random.value * 10f;
            prey = null;
            tiltHome = tilt.localPosition;
            if (flash) flash.enabled = false;
        }

        public static void TakeOver()
        {
            Yours = true;
            foreach (var s in All)
            {
                if (s.Broken) continue;
                s.Awareness = 0f; s.told = false; s.sees = false;
                s.lens.sharedMaterial = s.friendly;
                s.beam.color = new Color(0.25f, 1f, 0.45f);
            }
        }

        public void OnShot(Vector3 point)
        {
            if (Broken) return;
            Sfx.Play("ImpactMetal", point, 0.6f, 30f);
            Fx.Burst(point, Vector3.up, new Color(1f, 0.8f, 0.35f), 14, 4f, 0.02f, 0.5f, 1f, null, 70f, 1f, true);
            Hurt(Power, point);
            if (Broken) return;
            // It turns to whoever shoots at it.
            if (!Yours && PlayerController.Instance && Vector3.Distance(point, PlayerController.Instance.transform.position) < range) { aim = PlayerController.Instance.ChestPosition; lost = Time.time + 2.5f; }
        }

        public void Hurt(float amount, Vector3 point)
        {
            if (Broken) return;
            float before = Health;
            damage += amount;
            HitAt = Time.time;
            if (amount < 5f) Fx.Burst(point, Vector3.up, new Color(1f, 0.8f, 0.35f), 5, 4f, 0.02f, 0.4f, 1f, null, 70f, 1f, true);
            if (before > 0.45f && Health <= 0.45f || before > 0.2f && Health <= 0.2f) { Sfx.Play("Glass", yaw.position, 0.7f, 30f); Fx.Burst(yaw.position, Vector3.up, new Color(1f, 0.8f, 0.4f), 40, 5f, 0.025f, 0.8f, 1f, null, 80f, 1f, true); }
            if (damage >= toughness) Wreck();
        }

        public void Wreck()
        {
            if (Broken) return;
            Broken = true;
            Awareness = 0f;
            beam.enabled = flash.enabled = false;
            lens.sharedMaterial = dead;
            Sfx.Play("PowerDown", transform.position, 0.8f, 40f);
            Fx.Burst(yaw.position, Vector3.up, new Color(1f, 0.75f, 0.3f), 80, 6f, 0.03f, 1.1f, 1f, null, 80f, 1f, true);
            Fx.Burst(yaw.position, Vector3.up, Color.white, 5, 1.4f, 1.1f, 0.6f, -0.1f, Fx.Lib.fire, 60f, 1.7f);
            Fx.Burst(yaw.position, Vector3.up, new Color(1f, 1f, 1f, 0.8f), 12, 1f, 1.0f, 5f, -0.06f, Fx.Lib.heavySmoke, 25f, 2.6f);
            Noise.Emit(transform.position, 18f);
        }

        void Update()
        {
            if (Broken)
            {
                pitch = Mathf.MoveTowards(pitch, 24f, Time.deltaTime * 60f);
                tilt.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                return;
            }
            if (!MissionManager.Running) return;
            if (Health < 0.45f && Random.value < Time.deltaTime * Mathf.Lerp(9f, 3f, Health * 2f)) Fx.Burst(yaw.position + Vector3.up * 0.1f, Vector3.up, new Color(1f, 1f, 1f, 0.35f), 1, 0.9f, 0.45f, 2.4f, -0.07f, Fx.Lib.heavySmoke, 16f, 2.4f);
            if (Health < 0.2f && Random.value < Time.deltaTime * 4f) { Fx.Burst(yaw.position, Vector3.up, new Color(0.8f, 0.9f, 1f), 12, 4f, 0.02f, 0.4f, 1f, null, 80f, 1f, true); Sfx.Play("Casing", yaw.position, 0.4f, 18f, 0.3f); }
            if (flash.enabled && Time.time > flashUntil) flash.enabled = false;
            recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 0.6f);
            tilt.localPosition = tiltHome - Vector3.forward * recoil * 0.5f;
            beam.enabled = !byHand;
            if (byHand) return;

            if (Time.time > nextLook)
            {
                nextLook = Time.time + 0.07f;
                if (Yours) LookForGuards(); else LookForYou();
            }
            if (Awareness > 0.05f || Time.time < lost) Track(); else Scan();
        }

        void Scan()
        {
            sweep += Time.deltaTime * 0.55f;
            Turn(Mathf.Sin(sweep) * arc, 3f, 40f);
        }

        void Turn(float toYaw, float toPitch, float speed)
        {
            turn = Mathf.MoveTowardsAngle(turn, toYaw, Time.deltaTime * speed);
            pitch = Mathf.MoveTowards(pitch, toPitch, Time.deltaTime * speed);
            yaw.localRotation = Quaternion.Euler(0f, turn, 0f);
            tilt.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Track()
        {
            Vector3 d = transform.InverseTransformDirection(aim - tilt.position);
            Turn(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -40f, 35f), 260f);
            float off = Vector3.Angle(tilt.forward, aim - tilt.position);
            if (Awareness < 1f)
            {
                if (Awareness > 0.05f && Time.time > nextBeep) { nextBeep = Time.time + Mathf.Lerp(0.22f, 0.07f, Awareness); Sfx.Play("Beep", tilt.position, 0.8f, 45f, 0f); }
                return;
            }
            if (off > 6f || Time.time < nextShot || !sees) return;
            nextShot = Time.time + 0.13f;
            if (Yours) { ShootGuard(); if (++burst % 4 == 0) nextShot = Time.time + 0.75f; } // short bursts, so the barrel stays cool
            else ShootYou();
        }

        /// Can this place be seen from the gun?
        public bool Clear(Vector3 at)
        {
            Vector3 from = eye.position;
            return !Physics.Linecast(from + (at - from).normalized * 0.25f, at, Layers.World, QueryTriggerInteraction.Ignore);
        }

        void LookForYou()
        {
            var p = PlayerController.Instance;
            sees = false;
            if (p && !p.Dead && MissionManager.Playing)
            {
                Vector3 to = p.ChestPosition - eye.position;
                bool locked = Awareness >= 1f || Time.time < lost;
                float reach = locked ? range * 1.15f : Mathf.Max(p.Prone ? 4f : 7f, range * Mathf.Clamp01(p.Visibility * 1.25f));
                // At night it finds you with its beam. In daylight its eye sees the whole field in front of it, and anyone close by.
                float day = StealthLight.Daylight, cone = locked ? 80f : Mathf.Max(Mathf.Lerp(26f, 70f, day), to.magnitude < 9f ? Mathf.Lerp(45f, 100f, day) : 0f);
                if (!locked) reach = Mathf.Max(reach, range * 1.2f * Mathf.Clamp01(day * 1.4f) * (p.Prone ? 0.4f : p.Crouched ? 0.75f : 1f));
                if (to.magnitude < reach && Vector3.Angle(tilt.forward, to) < cone && (Clear(p.HeadPosition) || Clear(p.ChestPosition)))
                {
                    sees = true;
                    aim = Clear(p.HeadPosition) ? p.HeadPosition : p.ChestPosition;
                    lost = Time.time + 2.2f;
                    Awareness = Mathf.Min(1f, Awareness + 0.07f / Mathf.Lerp(0.40f, 0.95f, to.magnitude / range));
                }
            }
            if (!sees && Time.time > lost + (Awareness >= 1f ? -1.4f : 4f)) Awareness = Mathf.Max(0f, Awareness - 0.07f / 1.2f);
            if (Awareness >= 1f && !told)
            {
                told = true;
                Sfx.Play("Detected", tilt.position, 0.8f, 60f);
                Hud.Message("SENTRY GUN! Get behind something solid");
                MissionManager.Instance.Spotted();
                foreach (var g in GuardAI.All) if (g.Active && Vector3.Distance(g.transform.position, transform.position) < 45f) g.Alert(p.transform.position);
            }
            if (Awareness <= 0f) told = false;
        }

        void ShootYou()
        {
            var p = PlayerController.Instance;
            bool hit = Random.value < Mathf.Lerp(0.62f, 0.34f, Vector3.Distance(p.transform.position, transform.position) / range);
            Vector3 at = aim + (hit ? Vector3.zero : Random.onUnitSphere * Random.Range(0.35f, 0.8f));
            // The body you can hit is a little shorter than the head, so a good shot is counted here.
            if (hit) { hits++; p.TakeDamage(40f, transform.position); at = p.ChestPosition; }
            Shot((at - eye.position).normalized, false, hit ? 0f : 40f);
        }

        void LookForGuards()
        {
            sees = false;
            if (!Automatic) { prey = null; Awareness = 0f; return; }
            if (prey && (!prey.Active || !Clear(prey.HeadPosition) && !Clear(prey.BodyPosition))) prey = null;
            if (!prey)
            {
                float near = range * 1.1f;
                foreach (var g in GuardAI.All)
                {
                    if (!g.Active) continue;
                    float d = Vector3.Distance(g.transform.position, transform.position);
                    if (d < near && (Clear(g.HeadPosition) || Clear(g.BodyPosition))) { near = d; prey = g; }
                }
                if (prey) Awareness = 0.1f;
            }
            if (prey) { sees = true; aim = Clear(prey.BodyPosition) ? prey.BodyPosition : prey.HeadPosition; lost = Time.time + 0.5f; Awareness = Mathf.Min(1f, Awareness + 0.07f / 0.35f); }
            else Awareness = Mathf.Max(0f, Awareness - 0.1f);
        }

        int burst;
        void ShootGuard() { Shot((aim + Random.insideUnitSphere * 0.30f - eye.position).normalized, true, 65f); }

        /// From the computer: point it and pull the trigger.
        public void Steer(float dx, float dy)
        {
            turn = Mathf.Repeat(turn + dx + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch + dy, -40f, 35f);
            yaw.localRotation = Quaternion.Euler(0f, turn, 0f);
            tilt.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        /// Returns the guard it hit, if any.
        public GuardAI Trigger()
        {
            if (Broken || Time.time < nextShot) return null;
            nextShot = Time.time + 0.10f;
            return Shot((tilt.forward + Random.insideUnitSphere * 0.005f).normalized, true, 65f);
        }

        GuardAI Shot(Vector3 dir, bool atGuards, float power)
        {
            // The bullet starts at the eye, so whatever it sees it can hit.
            Vector3 from = muzzle.position, end = from + dir * 120f;
            GuardAI g = null;
            if (atGuards && byHand) { driven = this; drivenAt = Time.time; }
            if (atGuards && (byHand || !Driven)) foreach (var man in GuardAI.All) if (Vector3.Distance(man.transform.position, transform.position) < (byHand ? 60f : 42f)) man.Betrayed(this); // they can see whose side it is on
            Vector3 start = eye.position + dir * 0.3f;
            if (Physics.Raycast(start, dir, out RaycastHit hit, 160f, atGuards ? Layers.PlayerShot : Layers.GuardShot, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                g = hit.collider.GetComponentInParent<GuardAI>();
                var you = hit.collider.GetComponentInParent<PlayerController>();
                shots++; struck = hit.collider.name; if (you && power > 0f) hits++;
                if (g) { g.TakeHit(atGuards && !byHand ? power * 0.45f : power, atGuards && !byHand ? BodyPart.Torso : GuardBody.PartOf(hit.collider), dir, hit.point, 0.8f, false, hit.collider); Fx.Blood(hit.point, dir, 1f); Sfx.Play("ImpactFlesh", hit.point, 0.6f, 25f, 0.1f); }
                else if (you) { if (power > 0f) you.TakeDamage(power, transform.position); }
                else { if (atGuards) hit.collider.GetComponentInParent<IShootable>()?.OnShot(hit.point); else Breakable.EnemyShot(hit); Fx.Impact(hit, dir); }
            }
            Fx.Tracer(from, end, new Color(1f, 0.82f, 0.45f, 0.9f));
            Fx.MuzzleFlash(muzzle, 0.42f);
            flash.enabled = true;
            flashUntil = Time.time + 0.04f;
            FiredAt = Time.time;
            recoil = 0.07f;
            Sfx.Play("Lmg", from, 0.9f, 130f, 0.03f);
            Noise.Emit(from, 45f);
            return g;
        }
    }
}
