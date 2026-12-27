using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// Badly hurt men never kneel. They fall, lie on the ground, writhe, and drag themselves away.
    public partial class GuardBody
    {
        /// 0 lies still, 1 drags himself forward on his elbows.
        [System.NonSerialized] public float crawl;
        /// On his belly or on his back. He rolls over when this changes.
        [System.NonSerialized] public bool onBack;
        /// +1: his head lies where he was looking. -1: he fell backwards.
        public float FallSide { get; private set; } = 1f;
        public bool Lying => down && fallen >= 1f;
        /// Where he pulls himself to.
        public Vector3 HeadWay => transform.forward * FallSide;
        /// 0..1: how hard he pulls at this moment.
        public float Pull { get; private set; }

        float fallen = -1f, roll, phase, crawlNow, baseY, tilt, baseWant, tiltWant, nextGround, hurtSeed;

        /// Hit so badly that his legs give way.
        public void Collapse(bool forward)
        {
            if (Limp || down) return;
            down = true;
            fallen = 0f;
            FallSide = forward ? 1f : -1f;
            onBack = !forward;
            roll = onBack ? 180f : 0f;
            crawl = crawlNow = phase = tilt = baseY = nextGround = 0f;
            hurtSeed = Random.value * 50f;
            sitting = sleeping = prone = false;
            handsUp = cower = nudge = fly = 0f;
        }

        void Lie(float dt)
        {
            if (fallen < 0f) fallen = 0f; // told to lie down without a fall
            bool was = fallen < 1f;
            fallen = Mathf.Min(1f, fallen + dt / 0.80f);
            if (was && fallen >= 1f) { Sfx.Play("BodyFall", Center, 0.6f, 20f, 0.1f); Fx.Burst(transform.position + Vector3.up * 0.1f, Vector3.up, new Color(0.5f, 0.46f, 0.4f, 0.25f), 5, 0.8f, 0.4f, 1.1f, 0f, Fx.Lib.smoke, 80f, 1.6f); }
            float k = fallen * fallen * (1.6f - 0.6f * fallen), t = Time.time + hurtSeed;
            float calm = gripped ? 0.1f : 1f;
            crawlNow = Mathf.MoveTowards(crawlNow, gripped || onBack || roll > 25f ? 0f : crawl, dt * 1.4f);

            // over onto the other side, and never quite still
            float rock = onBack ? 180f + (Mathf.Sin(t * 1.15f) * 15f + Mathf.Sin(t * 2.7f) * 5f) * calm : (Mathf.Sin(t * 0.9f) * 5f * (1f - crawlNow) + Mathf.Sin(phase * Mathf.PI * 2f) * 9f * crawlNow) * calm;
            roll = Mathf.MoveTowards(roll, rock, dt * (Mathf.Abs(roll - rock) > 40f ? 125f : 60f));

            Vector3 head = Vector3.forward * FallSide;
            if ((nextGround -= dt) < 0f)
            {
                nextGround = 0.2f;
                Vector3 h = transform.TransformDirection(head);
                float a = Ground(transform.position + h * 0.7f), b = Ground(transform.position - h * 0.7f), c = Ground(transform.position);
                baseWant = Mathf.Max((a + b) * 0.5f, c - 0.04f) - transform.position.y;
                tiltWant = Mathf.Clamp(Mathf.Atan2(a - b, 1.4f) * Mathf.Rad2Deg, -32f, 32f);
            }
            baseY = Mathf.Lerp(baseY, baseWant, 1f - Mathf.Exp(-9f * dt));
            tilt = Mathf.Lerp(tilt, tiltWant, 1f - Mathf.Exp(-9f * dt));
            Quaternion slope = Quaternion.AngleAxis(-tilt, Vector3.Cross(Vector3.up, head));
            Vector3 along = slope * head;
            Quaternion lying = Quaternion.AngleAxis(roll, along) * slope * Quaternion.LookRotation(Vector3.down, head);
            float high = Mathf.Lerp(0.135f, 0.215f, Mathf.Abs(Mathf.Sin(roll * Mathf.Deg2Rad)));
            model.localRotation = Quaternion.Slerp(modelRot, lying, k);
            model.localPosition = Vector3.Lerp(modelPos, Vector3.up * (high + baseY) - along * 0.90f, k) + Vector3.down * (0.34f * Mathf.Sin(k * Mathf.PI));
        }

        float Ground(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.9f, Vector3.down, out RaycastHit hit, 2.2f, Layers.World, QueryTriggerInteraction.Ignore) ? hit.point.y : transform.position.y;

        static float Soft(float x) => Mathf.SmoothStep(0f, 1f, x);

        /// Arms, legs and head of a man on the ground.
        void Writhe()
        {
            if (!down || fallen < 0f || struggle > 0f) return;
            float w = Soft((fallen - 0.35f) / 0.5f), dt = Time.deltaTime, t = Time.time + hurtSeed, calm = gripped ? 0.15f : 1f;
            // while he falls his arms go out in front of him
            Vector3 up = model.up, side = model.right, front = model.forward, n = Vector3.ProjectOnPlane(Vector3.up, up).normalized; // n: away from the ground under him
            Vector3 floor = new Vector3(transform.position.x, transform.position.y + baseY, transform.position.z);
            Vector3 F(Vector3 p, float above) => p + n * (above - Vector3.Dot(p - floor, n));
            float back = Mathf.InverseLerp(60f, 125f, Mathf.Abs(roll)), belly = 1f - back;

            phase = Mathf.Repeat(phase + dt * 0.46f * crawlNow, 1f);
            Pull = crawlNow * (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(phase * Mathf.PI * 2f)));

            // chest and head
            Vector3 lift = Vector3.Cross(front, up);
            if (belly > 0.01f)
            {
                waist.rotation = Quaternion.AngleAxis((5f + 9f * crawlNow) * belly * w, lift) * Quaternion.AngleAxis(Mathf.Sin(phase * Mathf.PI * 2f) * 8f * crawlNow * belly * w, front) * waist.rotation;
                Head.rotation = Quaternion.AngleAxis((10f + 26f * crawlNow + 5f * Mathf.Sin(t * 1.3f) * calm) * belly * w, lift) * Quaternion.AngleAxis(Mathf.Sin(t * 0.7f) * 16f * calm * w * belly, up) * Head.rotation;
            }
            if (back > 0.01f)
            {
                waist.rotation = Quaternion.AngleAxis((-7f + 7f * Mathf.Sin(t * 1.15f + 1f) * calm) * back * w, lift) * waist.rotation;
                Head.rotation = Quaternion.AngleAxis((-10f + 12f * Mathf.Sin(t * 0.8f) * calm) * back * w, lift) * Quaternion.AngleAxis(Mathf.Sin(t * 1.05f) * 30f * calm * back * w, up) * Head.rotation;
            }

            Vector3 hip = hips.position;
            // legs first: the hands end where the body has gone
            void Leg(LegIK leg, float s, float p)
            {
                float step = Soft(1f - Mathf.Abs(Mathf.Repeat(p, 1f) * 2f - 1f)) * crawlNow, draw = Soft(0.5f + 0.5f * Mathf.Sin(t * 0.85f + s * 1.7f)) * calm;
                Vector3 prone = F(hip - up * (0.87f - 0.34f * step - 0.05f * draw * (1f - crawlNow)) + side * s * (0.13f + 0.17f * step), 0.075f);
                Vector3 supine = F(hip - up * (0.88f - (s > 0f ? 0.46f : 0.22f) * draw) + side * s * (0.12f + 0.04f * draw), 0.075f);
                Quaternion point = Quaternion.AngleAxis(72f, Vector3.Cross(front, -up)) * leg.Turn, flat = Quaternion.AngleAxis(62f * draw * (s > 0f ? 1f : 0.5f), Vector3.Cross(front, -up)) * leg.Turn;
                Vector3 at = Vector3.Lerp(leg.Foot, Vector3.Lerp(prone, supine, back), w);
                Vector3 knee = Vector3.Slerp((side * s + n * 0.12f).normalized, (front + side * s * 0.25f).normalized, back);
                leg.Solve(at, Quaternion.Slerp(leg.Turn, Quaternion.Slerp(point, flat, back), w), knee);
            }
            Leg(rightLeg, 1f, phase + 0.5f);
            Leg(leftLeg, -1f, phase);

            void Arm(LimbIK arm, float s, float p)
            {
                p = Mathf.Repeat(p, 1f);
                Vector3 shoulder = arm.upper.position;
                // on his belly: one arm reaches, takes hold, and pulls the body past it
                float reach = p < 0.38f ? Soft(p / 0.38f) : 1f - (p - 0.38f) / 0.62f, raised = p < 0.38f ? Mathf.Sin(p / 0.38f * Mathf.PI) * 0.09f * crawlNow : 0f;
                float ahead = Mathf.Lerp(0.16f + 0.03f * Mathf.Sin(t * 1.7f + s) * calm, Mathf.Lerp(0.02f, 0.42f, reach), crawlNow);
                Vector3 grab = F(shoulder + up * ahead + side * s * Mathf.Lerp(0.16f, 0.10f, crawlNow), 0.062f + raised);
                // on his back: one hand presses the wound, the other one does not know where to go
                Vector3 press = hip + up * (0.24f + 0.012f * Mathf.Sin(t * 5f)) + front * 0.155f + side * s * 0.05f;
                float flail = s > 0f ? 0f : Soft(Mathf.Sin(t * 0.62f) * 1.6f) * calm;
                Vector3 ground = F(shoulder + side * s * 0.42f - up * (0.10f + 0.16f * Mathf.Sin(t * 1.9f)), 0.045f + 0.05f * Mathf.Max(0f, Mathf.Sin(t * 3.8f)));
                Vector3 hurt = Vector3.Lerp(press, ground, flail);
                Vector3 at = Vector3.Lerp(grab, hurt, back);
                Vector3 fingers = Vector3.Slerp((up - side * s * 0.18f).normalized, Vector3.Slerp((-side * s + up * 0.25f).normalized, (side * s * 0.9f - up * 0.35f).normalized, flail), back);
                Vector3 palm = Vector3.Slerp(-n, Vector3.Slerp(-front, -n, flail), back);
                Vector3 elbow = Vector3.Slerp((side * s + n * 0.10f).normalized, (side * s - front * 0.15f - up * 0.3f).normalized, back);
                arm.Solve(at, fingers, palm, elbow, w);
                float curl = Mathf.Lerp(0.18f + 0.5f * (p > 0.38f ? crawlNow : 0f), Mathf.Lerp(0.35f, 0.7f, flail), back);
                arm.Fingers(curl, curl, 0.4f);
            }
            Arm(right, 1f, phase);
            Arm(left, -1f, phase + 0.5f);
        }
    }

    public partial class GuardAI
    {
        float layTurn, nextMood, mood;

        /// Badly wounded and out of the fight. The player can finish him, knock him out, or leave him.
        void GoDown() => GoDown(Vector3.zero);

        /// way: where the bullet flew.
        void GoDown(Vector3 way)
        {
            float pace = body.speed;
            Vector3 going = body.velocity;
            Enter(GuardState.Downed);
            Awareness = 0f;
            agent.enabled = false;
            body.aiming = false;
            body.speed = 0f;
            body.velocity = Vector3.zero;
            body.reload = body.crouch = 0f;
            body.DropGun(transform.forward);
            way.y = 0f;
            // a runner goes down over his own feet, whatever hits him
            bool forward = pace > 3f || (way.sqrMagnitude > 0.01f ? Vector3.Dot(way.normalized, transform.forward) > -0.1f : Random.value < 0.5f);
            body.Collapse(forward);
            // he must not lie inside a wall: the nearest direction with room for all of him
            layTurn = 0f;
            foreach (float a in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 90f }) if (Room(Quaternion.Euler(0f, a, 0f) * transform.forward)) { layTurn = a; break; }
            slide = pace > 2f && NavMesh.SamplePosition(transform.position, out _, 0.8f, NavMesh.AllAreas) ? going * 0.55f : Vector3.zero;
            nextMood = Time.time + Random.Range(3.2f, 5.5f);
            mood = 0f;
            Sfx.Play(Sfx.Any("GuardHurt", 3), eye.position, 0.8f, 25f);
        }
        Vector3 slide;

        bool Room(Vector3 d)
        {
            Vector3 from = transform.position + Vector3.up * 0.32f;
            return !Physics.Raycast(from, d, 1.02f, Layers.World, QueryTriggerInteraction.Ignore) && !Physics.Raycast(from, -d, 1.02f, Layers.World, QueryTriggerInteraction.Ignore);
        }

        void Downed()
        {
            float dt = Time.deltaTime;
            moan -= dt;
            if (moan < 0f)
            {
                moan = Random.Range(2.6f, 5.5f);
                Sfx.Play(Sfx.Any("GuardHurt", 3), HeadPosition, 0.3f, 12f, 0.12f);
            }
            if (stateTime > 100f) { Kill(Vector3.zero, true, true); return; }

            if (Mathf.Abs(layTurn) > 0.1f && stateTime < 1.2f)
            {
                float step = Mathf.MoveTowards(0f, layTurn, 130f * dt);
                transform.Rotate(0f, step, 0f);
                layTurn -= step;
            }
            if (slide.sqrMagnitude > 0.02f) { Drag(slide * dt); slide = Vector3.MoveTowards(slide, Vector3.zero, dt * 4.5f); } // he was running
            if (!body.Lying) return;

            // he drags himself away, rests, rolls over in pain, and tries again; every time a little weaker
            if (Time.time > nextMood)
            {
                mood = mood == 1f ? Random.value < 0.35f ? 2f : 0f : 1f;
                nextMood = Time.time + (mood == 1f ? Random.Range(6f, 11f) : mood == 2f ? Random.Range(4f, 7f) : Random.Range(2.5f, 4.5f)) * (1f + stateTime * 0.008f * (mood == 1f ? -1f : 1f));
                if (mood == 1f) body.onBack = false;
                if (mood == 2f) body.onBack = true;
            }
            body.crawl = mood == 1f ? Mathf.Lerp(1f, 0.55f, stateTime / 90f) : 0f;
            if (body.Pull <= 0.01f) return;
            Vector3 head = body.HeadWay, want = transform.position - PlayerController.Instance.transform.position; // away from you
            want.y = 0f;
            if (want.sqrMagnitude > 400f) want = head;
            Vector3 low = transform.position + Vector3.up * 0.30f;
            bool blocked = Physics.Raycast(low, head, 1.25f, Layers.World, QueryTriggerInteraction.Ignore);
            float turn = Vector3.SignedAngle(head, want, Vector3.up);
            if (blocked) { bool l = Physics.Raycast(low, Quaternion.Euler(0f, -40f, 0f) * head, 1.4f, Layers.World, QueryTriggerInteraction.Ignore); turn = l ? 60f : -60f; }
            float by = Mathf.Clamp(turn, -16f, 16f) * dt * body.Pull;
            if (Mathf.Abs(turn) > 4f && Room(Quaternion.Euler(0f, by * 6f, 0f) * transform.forward) || blocked) transform.Rotate(0f, by, 0f);
            if (!blocked) Drag(head * (0.30f * body.Pull * dt));
        }

        /// Moves a man on the ground, but never off the ground he can walk on.
        void Drag(Vector3 by)
        {
            Vector3 at = transform.position, to = at + by;
            if (NavMesh.SamplePosition(at, out NavMeshHit here, 1f, NavMesh.AllAreas))
            {
                if (NavMesh.Raycast(here.position, to, out NavMeshHit edge, NavMesh.AllAreas)) return;
                if (NavMesh.SamplePosition(to, out NavMeshHit there, 0.8f, NavMesh.AllAreas)) to.y = Mathf.MoveTowards(at.y, there.position.y, Mathf.Max(0.002f, by.magnitude));
            }
            transform.position = to;
        }
    }
}
