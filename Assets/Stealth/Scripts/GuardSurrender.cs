using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// Too badly hurt to go on, but still on his feet: he throws the gun away and puts his hands up.
    /// You can tie him, knock him out, finish him, or walk away. If you walk away he runs for help.
    public partial class GuardAI
    {
        /// He has no gun any more.
        public bool Unarmed { get; private set; }
        public bool HandsUp => State == GuardState.Surrender;
        public bool Tied => State == GuardState.Tied;
        float alone, plead;

        void ResetSurrender() { Unarmed = false; alone = plead = 0f; }

        bool WantsToLive()
        {
            if (type == GuardType.Heavy || holdPosition || State == GuardState.Sleep || State == GuardState.Runner || health > maxHealth * 0.5f) return false;
            var p = PlayerController.Instance;
            if (!p || Vector3.Distance(p.transform.position, transform.position) > 45f) return false;
            float will = mind.temper == Temper.Bold ? 0.15f : mind.temper == Temper.Steady ? 0.35f : 0.6f;
            return Random.value < will * (health < maxHealth * 0.25f ? 1.4f : 1f);
        }

        /// Hands up. Also used by the self-test.
        public void PutHandsUp()
        {
            if (!Active) return;
            Enter(GuardState.Surrender);
            Unarmed = true;
            Awareness = 0f;
            alone = 0f;
            plead = Time.time + 6f;
            foe = null;
            agent.enabled = false;
            body.aiming = false;
            body.speed = 0f;
            body.reload = 0f;
            body.velocity = Vector3.zero;
            body.DropGun(transform.forward * 1.4f + Vector3.up * 1.2f);
            ammo = Mathf.Max(ammo, 1);
            Sfx.Play(Sfx.Any("GuardHurt", 3), eye.position, 0.7f, 25f);
            if (Squad.Instance) Squad.Instance.Say(this, Random.value < 0.5f ? "Don't shoot! I give up!" : "Please! I have a family!");
        }

        void Surrendered()
        {
            var p = PlayerController.Instance;
            body.handsUp = 1f;
            body.crouch = Mathf.MoveTowards(body.crouch, stateTime > 1.6f ? 1f : 0f, Time.deltaTime * 0.9f); // down on his knee
            body.aiming = false;
            body.pain = 0.35f;
            if (p.Dead) { FleeForHelp(); return; }
            float d = Vector3.Distance(p.transform.position, transform.position);
            bool watched = d < 7f || d < 30f && !Physics.Linecast(p.HeadPosition, HeadPosition, Layers.World, QueryTriggerInteraction.Ignore);
            if (watched && stateTime < 2f || d < 9f) Face(p.transform.position, 120f);
            alone = watched ? 0f : alone + Time.deltaTime;
            if (d < 9f && Time.time > plead)
            {
                plead = Time.time + Random.Range(9f, 14f);
                string[] say = { "I won't tell anyone, I swear.", "Just tie me up. Please.", "I only work here!", "Don't do it. Don't do it." };
                if (Squad.Instance) Squad.Instance.Say(this, say[Random.Range(0, say.Length)]);
            }
            if (alone > 9f) FleeForHelp();
        }

        /// Nobody watches him any more.
        void FleeForHelp()
        {
            body.handsUp = 0f;
            body.crouch = 0f;
            body.pain = 0f;
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas)) transform.position = hit.position;
            StartWalking();
            State = GuardState.Patrol;
            var p = PlayerController.Instance;
            memory.Heard(p.transform.position, 0.9f);
            AlarmButton best = null;
            float near = 1e9f;
            foreach (var b in AlarmButton.Buttons) { float d = Vector3.Distance(b.stand.position, transform.position); if (!b.Broken && d < near) { near = d; best = b; } }
            if (best && !AlarmSystem.Instance.Offline && !AlarmSystem.Instance.Active && transform.position.y > -3f) { RunForAlarm(best, p.transform.position); Hud.Message("You let him go. He is running for the alarm!"); return; }
            Enter(GuardState.Search);
            Go(transform.position - (p.transform.position - transform.position).normalized * 20f, runSpeed);
        }

        /// His hands are tied and he lies on his belly. He is out of this for good, but alive.
        public void TieUp()
        {
            State = GuardState.Tied;
            Awareness = 0f;
            Unconscious = true;
            outAt = Time.time;
            agent.enabled = false;
            body.handsUp = 0f;
            body.crouch = 0f;
            body.tied = 1f;
            body.prone = true;
            body.gripped = false;
            body.pain = 0.15f;
            body.Tag(false);
            StopCalling();
            MissionManager.Instance.knockouts++;
        }

        void TiedUp()
        {
            body.prone = true;
            body.tied = 1f;
            moan -= Time.deltaTime;
            if (moan > 0f) return;
            moan = Random.Range(9f, 18f);
            Sfx.Play(Sfx.Any("GuardHurt", 3), HeadPosition, 0.10f, 7f, 0.15f);
        }
    }
}
