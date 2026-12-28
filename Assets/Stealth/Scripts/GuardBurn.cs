using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// Too close to a fire: his clothes catch, he screams, runs and beats at the flames. If it takes him, he burns black.
    public partial class GuardAI
    {
        /// 0 = not burning, 1 = ablaze.
        public float Flames { get; private set; }
        public bool OnFire => Flames > 0f;

        float inHeat, heatNow, nextHeat, nextLick, nextScream, burnPath, coal;
        Vector3 burnFrom;

        void ResetBurn() { Flames = inHeat = heatNow = nextHeat = nextLick = nextScream = burnPath = coal = 0f; }

        void LateUpdate()
        {
            if (Flames <= 0f && !FireSpot.Any || paused || !MissionManager.Running || body.InPieces) return;
            Burn(Time.deltaTime);
        }

        void Burn(float dt)
        {
            if (Time.time > nextHeat)
            {
                nextHeat = Time.time + 0.12f;
                Vector3 feet = IsOut ? body.Center - Vector3.up * 0.3f : transform.position;
                heatNow = FireSpot.HeatAt(feet, 0.35f);
                if (heatNow > 0f) burnFrom = FireSpot.Hottest;
            }
            inHeat = heatNow > 0f ? inHeat + dt * (0.5f + heatNow) : 0f;
            if (Flames <= 0f)
            {
                if (inHeat < 0.35f) return;
                Flames = 0.40f;
                if (!IsOut) Catch();
            }
            float rain = Weather.Instance ? Weather.Instance.Fall * 0.02f : 0f;
            Flames = Mathf.Clamp01(Flames + dt * (heatNow > 0f ? 0.60f : IsOut ? -0.075f : -0.065f - rain));
            if (Flames <= 0f) { body.flail = 0f; if (!IsOut) body.pain = 0f; if (blaze) blaze.enabled = false; return; }

            // the cloth goes dark at once, the rest only when he does not get up any more
            coal = Mathf.Min(1f, coal + dt * Flames * (IsOut ? 0.34f : 0.07f));
            body.Char(IsOut ? coal : Mathf.Min(coal, 0.45f));

            if (!IsOut)
            {
                health -= dt * Mathf.Lerp(8f, 26f, Flames);
                if (health <= 0f) { BurnToDeath(); }
                else if (Time.time > nextScream)
                {
                    nextScream = Time.time + Random.Range(1.0f, 1.8f);
                    Sfx.Play(Sfx.Any("GuardHurt", 3), HeadPosition, 1f, 45f, 0.12f);
                    Noise.Emit(transform.position, 13f);
                }
            }
            Lick();
            Shine();
        }

        Light blaze;

        /// He lights up what is around him.
        void Shine()
        {
            if (!blaze)
            {
                blaze = new GameObject("Burning man").AddComponent<Light>();
                blaze.type = LightType.Point; blaze.color = new Color(1f, 0.52f, 0.20f); blaze.range = 9f; blaze.shadows = LightShadows.None;
                blaze.transform.SetParent(transform, false);
            }
            blaze.enabled = true;
            blaze.transform.position = body.Center + Vector3.up * 0.7f;
            blaze.intensity = (IsOut ? 4f : 13f) * Flames * (0.72f + 0.5f * Mathf.PerlinNoise(Time.time * 9f, bodyCheck * 40f));
        }

        /// The moment his clothes catch.
        void Catch()
        {
            nextScream = 0f;
            burnPath = 0f;
            if (Squad.Instance && Active) Squad.Instance.Say(this, "I'm burning! Help me!");
            if (State == GuardState.Sleep) WakeUp(burnFrom, true);
            else if (Active && State != GuardState.Combat) Alert(burnFrom);
        }

        void BurnToDeath()
        {
            body.flail = 0f;
            Vector3 way = Moving ? agent.velocity * 0.4f : transform.forward * 0.5f;
            Kill(way, false);
            Flames = Mathf.Max(Flames, 0.95f); // it goes on for a while
        }

        /// True while he thinks of nothing but the flames.
        bool Panics()
        {
            if (Flames <= 0f || !Active || rising >= 0f || State == GuardState.Sleep) { body.flail = 0f; return false; }
            DropBomb();
            StopHabit();
            LeaveCover();
            if (body.gun && !holdPosition) body.DropGun(transform.forward + Vector3.up);
            body.flail = Mathf.MoveTowards(body.flail, body.gun ? 0f : 1f, Time.deltaTime * 6f);
            body.aiming = false;
            body.pain = 1f;
            body.crouch = body.cower = 0f;
            if (!holdPosition && agent.enabled)
            {
                agent.updateRotation = true;
                if (Time.time > burnPath)
                {
                    burnPath = Time.time + (heatNow > 0f ? 0.5f : Random.Range(0.8f, 1.4f));
                    Vector3 away = Vector3.ProjectOnPlane(transform.position - burnFrom, Vector3.up).normalized;
                    if (away == Vector3.zero) away = -transform.forward;
                    if (heatNow <= 0f) away = Quaternion.Euler(0f, Random.Range(-85f, 85f), 0f) * away;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 to = transform.position + Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * i * 24f, 0f) * away * 6.5f;
                        if (NavMesh.SamplePosition(to, out var hit, 1.6f, NavMesh.AllAreas) && FireSpot.HeatAt(hit.position, 0.5f) <= 0f) { Go(hit.position, runSpeed * 1.2f); break; }
                    }
                }
            }
            body.speed = Moving ? agent.velocity.magnitude : 0f;
            body.velocity = Moving ? agent.velocity : Vector3.zero;
            return true;
        }

        /// Flames and smoke that rise from him.
        void Lick()
        {
            if (Time.time < nextLick) return;
            var p = PlayerController.Instance;
            float far = p ? Vector3.Distance(p.cam.transform.position, body.Center) : 0f;
            if (far > 90f) { nextLick = Time.time + 0.4f; return; }
            nextLick = Time.time + (far > 35f ? 0.08f : 0.04f);
            for (int i = 0; i < 3; i++)
            {
                Transform t = Random.value < 0.35f ? body.Head : Random.value < 0.5f ? body.Chest : body.bones.Length > 0 ? body.bones[Random.Range(0, body.bones.Length)].transform : body.Chest;
                if (!t) continue;
                Fx.Burst(t.position + Random.insideUnitSphere * 0.13f + Vector3.up * 0.05f, Vector3.up, new Color(1f, 1f, 1f, 0.75f + 0.25f * Flames), 1, 0.9f, Mathf.Lerp(0.45f, 1.05f, Flames) * Random.Range(0.8f, 1.2f), 0.62f, -0.25f, Fx.Lib.flame, 16f, 0.7f);
            }
            if (Random.value < 0.30f) Fx.Burst(body.Center + Vector3.up * 0.6f, Vector3.up, new Color(1f, 1f, 1f, 0.32f * Flames), 1, 1.3f, 0.55f, 2.6f, -0.10f, Fx.Lib.heavySmoke, 18f, 2.5f);
            if (Random.value < 0.18f) Fx.Burst(body.Center, Vector3.up, new Color(1f, 0.55f, 0.18f), 1, 2.4f, 0.025f, 1.2f, -0.15f, null, 40f);
        }
    }
}
