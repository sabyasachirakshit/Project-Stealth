using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace ProjectStealth
{
    public enum BodyPart { Head, Torso, Limb }

    [System.Serializable]
    public struct BodyPiece { public Mesh mesh; public Transform bone; public Material[] materials; }

    /// The guard's visible body: animation blending, aiming, holding the gun, and going limp.
    [DefaultExecutionOrder(50)]
    public partial class GuardBody : MonoBehaviour
    {
        public Animator animator;
        public Transform model;
        public GunModel gun;
        public SkinnedMeshRenderer skin, xray, heat, mask;
        public AnimationClip idle, look, walk, run, sit, wounded, sleep;
        [Tooltip("Talk, talk more, listen, laugh, stretch, wait, yawn (sitting).")]
        public AnimationClip[] acts;
        public const int Talk = 0, Talk2 = 1, Listen = 2, Laugh = 3, Stretch = 4, Wait = 5, Yawn = 6;
        const int Base = 7, All = 14;
        /// Which of the acts he is doing, -1 = none.
        [System.NonSerialized] public int act = -1;
        /// Gun on his back, hands free.
        [System.NonSerialized] public bool sling, smoking;
        /// The radio at his ear, and his thumb on the red button.
        [System.NonSerialized] public float radio;
        [System.NonSerialized] public bool pressing;
        public Transform handset;
        float radioNow, pressNow;
        public float walkPace = 1.3f, runPace = 3.6f; // speed of the feet in the clips
        public Rigidbody[] bones;

        [Tooltip("The body cut into pieces, for explosions, and the head into shards, for head shots. Made by CharacterFactory.")]
        public BodyPiece[] pieces, skull;
        public bool Headless { get; private set; }
        public bool InPieces { get; private set; }

        public Transform Head { get; private set; }
        public Transform Neck { get; private set; }
        public Transform Chest { get; private set; }
        public bool Limp { get; private set; }
        public Vector3 Center => bones != null && bones.Length > 0 && bones[0] ? bones[0].worldCenterOfMass : transform.position + Vector3.up;

        // What the body should be doing. GuardAI sets these.
        [System.NonSerialized] public float speed;
        [System.NonSerialized] public bool aiming, sitting, down, sleeping;
        [System.NonSerialized] public Vector3 aimPoint;
        /// Hands above the head; hands tied behind the back; flat on the belly.
        [System.NonSerialized] public float handsUp, tied;
        [System.NonSerialized] public bool prone;
        /// Hands over his head, chin on his chest.
        [System.NonSerialized] public float cower;
        /// Falling through the air, arms out; and hanging on the lines of a parachute.
        [System.NonSerialized] public float fly;
        [System.NonSerialized] public bool risers;
        /// The right boot goes out to a point on the ground.
        [System.NonSerialized] public float nudge;
        [System.NonSerialized] public Vector3 nudgeAt;
        float upNow, tiedNow, proneNow;
        /// Getting out of bed, 0..1. -1 = not doing that.
        [System.NonSerialized] public float rise = -1f;
        Vector3 riseHips, riseSeat;
        Quaternion riseTurn;

        /// He sits up, swings his legs over the end of the bed and stands. Call it while he still lies there.
        public void BeginRise(Vector3 edge)
        {
            riseHips = hips.position; riseTurn = model.rotation; riseSeat = edge; rise = 0f;
            sleeping = false;
        }

        /// Straight to his feet, without anything in between.
        public void Snap()
        {
            rise = -1f; sleeping = false;
            model.localPosition = modelPos; model.localRotation = modelRot;
            weights[6] = 0f;
        }

        void Rise()
        {
            if (rise < 0f) return;
            float turn = Mathf.SmoothStep(0f, 1f, (rise - 0.10f) / 0.36f), slide = Mathf.SmoothStep(0f, 1f, rise / 0.42f), stand = Mathf.SmoothStep(0f, 1f, (rise - 0.62f) / 0.36f);
            model.localPosition = modelPos;
            model.rotation = transform.rotation * modelRot;
            Vector3 feet = hips.position; // where his hips belong once he stands
            model.rotation = Quaternion.Slerp(riseTurn, transform.rotation * modelRot, turn);
            Vector3 want = Vector3.Lerp(Vector3.Lerp(riseHips, riseSeat, slide), feet, stand);
            model.position += want - hips.position;
        }
        /// 1 = flat on the belly, crawling on elbows and knees.
        [System.NonSerialized] public float belly;
        float bellyNow, crawled;
        [Tooltip("How far the eyelids hang at rest. 0 = wide open.")]
        public float restShut;
        [Tooltip("Her own face. The borrowed movements were made for another head: they push the eyes up under the lids.")]
        public bool steadyEyes;
        Transform[] features = new Transform[0];
        Vector3[] featureAt;
        Quaternion[] featureTurn;
        readonly Transform[] ball = new Transform[2];
        float glanceAt, glanceX, glanceY;

        /// Remembers how every small bone sat in the head when the figure was made: calm, looking straight ahead.
        void FindEyes()
        {
            ball[0] = ball[1] = null; glanceAt = glanceX = glanceY = 0f; features = new Transform[0];
            if (!steadyEyes || !skin) return;
            var bones = skin.bones; var bind = skin.sharedMesh.bindposes;
            var found = new System.Collections.Generic.List<Transform>(); var at = new System.Collections.Generic.List<Vector3>(); var turn = new System.Collections.Generic.List<Quaternion>();
            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i] || bones[i] == Head || !bones[i].IsChildOf(Head)) continue;
                int up = System.Array.IndexOf(bones, bones[i].parent);
                if (up < 0) continue;
                Matrix4x4 m = bind[up] * bind[i].inverse;
                found.Add(bones[i]); at.Add(m.GetColumn(3)); turn.Add(m.rotation);
            }
            features = found.ToArray(); featureAt = at.ToArray(); featureTurn = turn.ToArray();
            ball[0] = LimbIK.Find(model, "Bip01 LEye"); ball[1] = LimbIK.Find(model, "Bip01 REye");
            OwnFace();
        }

        void OwnFace() { for (int i = 0; i < features.Length; i++) { features[i].localPosition = featureAt[i]; features[i].localRotation = featureTurn[i]; } }

        /// The small quick jumps that living eyes make.
        void LiveEyes()
        {
            if (features.Length == 0) return;
            if (Time.time > glanceAt) { glanceAt = Time.time + Random.Range(0.7f, 2.6f); glanceX = Random.Range(-1.5f, 2.5f); glanceY = Random.Range(-5f, 5f); }
            foreach (var e in ball) if (e) e.rotation = Quaternion.AngleAxis(glanceY, transform.up) * Quaternion.AngleAxis(glanceX, transform.right) * e.rotation;
        }

        /// For the self-test.
        public string EyeReport()
        {
            string s = ""; var bones = skin.bones; var bind = skin.sharedMesh.bindposes;
            foreach (var n in new[] { "Bip01 LEye", "Bip01 REye" })
            {
                Transform e = LimbIK.Find(model, n); int a = System.Array.IndexOf(bones, e), h = System.Array.IndexOf(bones, Head);
                s += n + " bone " + a + ", parent " + (e ? e.parent.name : "none") + " " + (e ? System.Array.IndexOf(bones, e.parent) : -1) + ", head " + h;
                if (a >= 0 && h >= 0) { Matrix4x4 m = bind[h] * bind[a].inverse; s += ", off by " + Quaternion.Angle(m.rotation, Quaternion.Inverse(Head.rotation) * e.rotation).ToString("0.0") + " degrees and " + (Head.TransformVector((Vector3)m.GetColumn(3) - e.localPosition).magnitude * 1000f).ToString("0.0") + " mm"; }
                s += "; ";
            }
            return s;
        }

        GameObject rope;
        /// The gun is on his back and both hands are free.
        public bool HandsFree => !gun || slung > 0.98f;
        [System.NonSerialized] public bool gripped;
        [System.NonSerialized] public float headTilt;   // degrees back, for takedowns
        /// 0..1: a face in pain, and eyes that close.
        [System.NonSerialized] public float pain, shut, talk;
        /// The gun he let go of.
        public GunModel Dropped { get; private set; }
        GuardFace face;
        float painNow, shutNow;
        [System.NonSerialized] public float bend;       // degrees forward at the waist, for a stab in the belly
        [System.NonSerialized] public float struggle;   // hands go to the throat
        [System.NonSerialized] public Vector3 grabPoint;
        [System.NonSerialized] public float climb;      // metres up a ladder, 0 = not climbing
        [System.NonSerialized] public bool reaching;    // right hand goes to reachPoint
        [System.NonSerialized] public Vector3 reachPoint;
        /// Throwing with the left hand: 0 to 1, or -1.
        [System.NonSerialized] public float lob = -1f;
        /// On fire: he beats at himself.
        [System.NonSerialized] public float flail;
        public Transform LeftHand => left.hand;
        public Transform LeftElbow => left.fore;

        void ThrowArm(Vector3 shoulders, Vector3 f, Vector3 u, Vector3 r)
        {
            float t = lob;
            Vector3 low = shoulders - r * 0.20f - u * 0.30f + f * 0.24f, back = shoulders - r * 0.34f + u * 0.20f - f * 0.26f, front = shoulders - r * 0.08f + u * 0.30f + f * 0.52f, end = shoulders + r * 0.04f - u * 0.18f + f * 0.40f;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.10f, 0.44f, t)), b = Mathf.InverseLerp(0.46f, 0.58f, t), c = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 0.84f, t));
            b *= b;
            Vector3 at = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(low, back, a), front, b) + u * (0.10f * Mathf.Sin(b * Mathf.PI)), end, c);
            Vector3 way = Vector3.Slerp(Vector3.Slerp((f * 0.7f + r * 0.5f).normalized, (u * 0.8f - f * 0.6f).normalized, a), (f * 0.95f + u * 0.1f - u * 0.7f * c).normalized, b);
            left.Solve(at - way * 0.08f, way, Vector3.ProjectOnPlane(f * 0.6f + r * 0.5f - u * 0.3f, way).normalized, -r - u * 0.3f, Mathf.Clamp01(t * 9f) * Mathf.Clamp01((1f - t) * 6f));
            left.Fingers(b > 0.9f ? 0.12f : 0.62f, b > 0.9f ? 0.10f : 0.55f, 0.45f);
        }

        /// Arms that beat at the flames, wild and never the same.
        void Flail(Vector3 shoulders, Vector3 f, Vector3 u, Vector3 r)
        {
            float t = Time.time * 9f + lookSeed;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f, a = Mathf.Sin(t + i * 1.9f), b = Mathf.Sin(t * 0.63f + i * 2.7f);
                Vector3 at = shoulders + r * (s * (0.26f + 0.10f * b)) + u * (0.12f + 0.30f * a) + f * (0.30f + 0.12f * b);
                Vector3 way = (u * (0.7f + 0.4f * a) + f * 0.5f + r * (s * 0.3f)).normalized;
                (i == 0 ? right : left).Solve(at, way, Vector3.ProjectOnPlane(-r * s, way).normalized, r * s - u * 0.4f, flail);
                (i == 0 ? right : left).Fingers(0.15f, 0.1f, 0.2f);
            }
            Head.rotation = Quaternion.AngleAxis(-16f * flail + 9f * Mathf.Sin(t * 0.8f), r) * Quaternion.AngleAxis(16f * Mathf.Sin(t * 0.55f) * flail, u) * Head.rotation;
        }

        // ---------------------------------------------------------------- burnt

        float charred;
        Material[] own;
        Color[] tint;
        /// 0 = clean, 1 = black as coal. It never gets better.
        public float Charred => charred;
        public void Char(float k)
        {
            k = Mathf.Clamp01(k);
            if (k <= charred || !skin || InPieces) return;
            charred = k;
            if (own == null)
            {
                own = skin.materials;
                tint = new Color[own.Length];
                for (int i = 0; i < own.Length; i++) tint[i] = own[i].HasProperty("_BaseColor") ? own[i].GetColor("_BaseColor") : Color.white;
            }
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i].HasProperty("_BaseColor")) own[i].SetColor("_BaseColor", Color.Lerp(tint[i], new Color(0.030f, 0.026f, 0.024f, tint[i].a), Mathf.Pow(k, 0.7f)));
                if (own[i].HasProperty("_Smoothness")) own[i].SetFloat("_Smoothness", Mathf.Lerp(own[i].GetFloat("_Smoothness"), 0.22f, 0.1f));
                if (own[i].HasProperty("_ClearCoatMask")) own[i].SetFloat("_ClearCoatMask", 1f - k);
            }
        }
        void OnDestroy() { if (own != null) foreach (var m in own) if (m) Destroy(m); }

        /// He looks at whoever talks to him, not around the room.
        [System.NonSerialized] public bool attentive;
        [System.NonSerialized] public Vector3 velocity; // where the feet really go, so he can step sideways and back
        [System.NonSerialized] public float crouch;     // 0 standing, 1 right down
        [System.NonSerialized] public float reload;     // 0..1 while the left hand changes the magazine
        /// How far down he is at this moment.
        public float Crouched { get; private set; }

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] clips;
        readonly float[] weights = new float[All];
        float slung, smoke, puff, bankLean, lastYaw;
        Quaternion chestHome;
        bool chestKnown;
        GameObject cigarette;
        Light ember;
        LimbIK left, right;
        float aim, holding, flinch, recoil, lookSeed, reachBlend;
        LegIK leftLeg, rightLeg;
        Transform hips, waist;
        Vector3 hipsRest;
        bool hipsMoved, backwards;
        float legYaw, sink, lean;
        Vector3 modelPos;
        Quaternion modelRot;

        void Awake()
        {
            Headless = InPieces = false;
            Limp = aiming = sitting = down = sleeping = sling = smoking = chestKnown = false;
            act = -1;
            slung = smoke = puff = bankLean = 0f;
            lastYaw = transform.eulerAngles.y;
            climb = reachBlend = 0f;
            reaching = false; lob = -1f; flail = 0f; charred = 0f;
            speed = headTilt = struggle = aim = flinch = recoil = 0f;
            handsUp = tied = cower = nudge = upNow = tiedNow = proneNow = smokeFor = peeNow = 0f;
            prone = peeing = false;
            fallen = -1f; crawl = 0f; onBack = false;
            belly = bellyNow = crawled = 0f;
            holding = 1f;
            lookSeed = Random.value * 20f;
            modelPos = model.localPosition;
            modelRot = model.localRotation;
            Head = LimbIK.Find(model, "Bip01 Head");
            Neck = LimbIK.Find(model, "Bip01 Neck");
            Chest = LimbIK.Find(model, "Bip01 Spine2");
            left = new LimbIK(model, false);
            right = new LimbIK(model, true);
            FindEyes();
            face = new GuardFace(model, Head);
            pain = shut = painNow = shutNow = talk = 0f;
            Dropped = null;
            radio = radioNow = pressNow = 0f;
            pressing = false;
            leftLeg = new LegIK(model, false);
            rightLeg = new LegIK(model, true);
            hips = LimbIK.Find(model, "Bip01 Pelvis");
            waist = LimbIK.Find(model, "Bip01 Spine1");
            hipsMoved = backwards = false;
            legYaw = sink = lean = crouch = reload = Crouched = 0f;
            velocity = Vector3.zero;
            foreach (var b in bones) b.isKinematic = true;
            Tag(false);
            if (heat) heat.enabled = false;
        }

        void OnEnable()
        {
            if (Limp) return;
            graph = PlayableGraph.Create("Guard");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, All);
            var source = new AnimationClip[All];
            new[] { idle, look, walk, run, sit, wounded, sleep }.CopyTo(source, 0);
            acts.CopyTo(source, Base);
            clips = new AnimationClipPlayable[All];
            for (int i = 0; i < All; i++)
            {
                clips[i] = AnimationClipPlayable.Create(graph, source[i]);
                clips[i].SetApplyFootIK(false);
                clips[i].SetTime((200f + Random.value) * source[i].length); // far from zero, because walking backwards runs the clip backwards
                graph.Connect(clips[i], 0, mixer, i);
                weights[i] = i == 0 ? 1f : 0f;
                mixer.SetInputWeight(i, weights[i]);
            }
            var output = AnimationPlayableOutput.Create(graph, "Guard", animator);
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        void OnDisable() { if (graph.IsValid()) graph.Destroy(); }

        void Update()
        {
            if (Limp || !graph.IsValid()) return;
            float dt = Time.deltaTime;
            if (hipsMoved) { hips.localPosition = hipsRest; hipsMoved = false; }
            Steps(dt);
            float moving = climb > 0f ? 1f : Mathf.Clamp01(speed / 0.5f);
            float running = Mathf.InverseLerp(1.9f, 3.2f, speed);
            float glance = Mathf.Clamp01(Mathf.Sin(Time.time * 0.21f + lookSeed) * 3f - 1.2f);
            if (attentive || gripped || handsUp > 0f || tied > 0f || slung > 0f || nudge > 0f || peeing) glance = 0f; // he cannot look around while you hold him

            bool bed = rise >= 0f && rise < 0.16f, edge = rise >= 0.16f && rise < 0.64f;
            bellyNow = Mathf.MoveTowards(bellyNow, belly, dt * 1.7f);
            if (belly > 0f) crawled += speed * dt * 5.2f;
            Target(6, sleeping || prone || bed || down || belly > 0f ? 1f : 0f, dt * (rise >= 0f ? 0.7f : 1f));
            Target(5, 0f, dt); // nobody kneels when he is hurt
            Target(4, (sitting || edge) && !down ? 1f : 0f, dt * (rise >= 0f ? 0.7f : 1f));
            float free = sleeping || down || sitting || prone || bed || edge || belly > 0f ? 0f : 1f;
            bool acting = act >= 0 && (act == Yawn || HandsFree) && !down && !sleeping && (act == Yawn) == sitting && moving < 0.2f;
            for (int i = 0; i < All - Base; i++) Target(Base + i, acting && i == act ? 1f : 0f, dt * 0.55f);
            if (acting) { free = 0f; if (sitting) Target(4, 0f, dt); }
            Target(3, free * moving * running, dt);
            Target(2, free * moving * (1f - running), dt);
            Target(1, free * (1f - moving) * (aiming ? 0f : glance), dt);
            Target(0, free * (1f - moving) * (aiming ? 1f : 1f - glance), dt);

            float sum = 0f;
            for (int i = 0; i < All; i++) sum += weights[i];
            for (int i = 0; i < All; i++) mixer.SetInputWeight(i, sum > 0.001f ? weights[i] / sum : i == 0 ? 1f : 0f);
            float way = backwards ? -1f : 1f;
            clips[2].SetSpeed(Mathf.Clamp(speed / walkPace, 0.4f, 2f) * way);
            clips[3].SetSpeed(Mathf.Clamp(speed / runPace, 0.5f, 1.7f) * way);

            aim = Mathf.MoveTowards(aim, aiming ? 1f : 0f, dt * 4f);
            holding = Mathf.MoveTowards(holding, sleeping || down || struggle > 0.1f || climb > 0f || rise >= 0f && rise < 0.8f ? 0f : 1f, dt * 4f);
            if (radio > 0f && gun) slung = Mathf.MoveTowards(slung, 1f, dt * 6f);
            bool away = (sling || radio > 0f) && !aiming && gun;
            slung = Mathf.MoveTowards(slung, away ? 1f : 0f, dt * (aiming ? 3.4f : 0.72f)); // over the shoulder and back, in his hands all the way
            bool lit = smoking && HandsFree && moving < 0.3f;
            if (smoke > 0f && !lit && smokeFor > 3f) FlickAway();
            smokeFor = lit ? smokeFor + dt : 0f;
            smoke = Mathf.MoveTowards(smoke, lit ? 1f : 0f, dt * 1.6f);
            peeNow = Mathf.MoveTowards(peeNow, peeing && HandsFree ? 1f : 0f, dt * 1.7f);
            upNow = Mathf.MoveTowards(upNow, handsUp, dt * 2.6f);
            tiedNow = Mathf.MoveTowards(tiedNow, tied, dt * 1.6f);
            proneNow = Mathf.MoveTowards(proneNow, prone ? 1f : 0f, dt * 0.95f);
            reachBlend = Mathf.MoveTowards(reachBlend, reaching ? 1f : 0f, dt * 4f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 3.5f);
            recoil = Mathf.Lerp(recoil, 0f, dt * 14f);
            if (gun && gun.flash && gun.flash.enabled && recoil < 0.55f) gun.flash.enabled = false;

            if (sleeping)
            {
                // Flat on the back, head toward the pillow.
                model.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                model.localPosition = new Vector3(0f, 0.66f, -0.93f);
            }
            else if (rise >= 0f) { } // see Rise
            else if (down) Lie(dt);
            else if (bellyNow > 0f)
            {
                float k = bellyNow * bellyNow * (3f - 2f * bellyNow);
                model.localRotation = Quaternion.Slerp(modelRot, Quaternion.LookRotation(Vector3.down, Vector3.forward), k);
                model.localPosition = Vector3.Lerp(modelPos + Vector3.down * (0.30f * Mathf.Sin(k * Mathf.PI)), new Vector3(0f, 0.12f, -1.22f), k);
            }
            else if (proneNow > 0f)
            {
                // down on the knees, then forward onto the belly
                float k = proneNow * proneNow * (3f - 2f * proneNow);
                model.localRotation = Quaternion.Slerp(modelRot, Quaternion.LookRotation(Vector3.down, Vector3.forward), k);
                model.localPosition = Vector3.Lerp(modelPos + Vector3.down * (0.42f * Mathf.Sin(k * Mathf.PI)), new Vector3(0f, 0.13f, -0.80f), k);
            }
            else
            {
                model.localPosition = Vector3.Lerp(model.localPosition, modelPos, dt * 6f);
                model.localRotation = Quaternion.Slerp(model.localRotation, modelRot, dt * 6f);
            }
        }

        /// Works out which way the legs should point when he moves one way and looks another.
        void Steps(float dt)
        {
            float want = 0f;
            if (speed > 0.35f && velocity.sqrMagnitude > 0.1f && climb <= 0f)
            {
                Vector3 v = transform.InverseTransformDirection(velocity);
                want = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(want) > (backwards ? 85f : 105f)) { backwards = true; want -= Mathf.Sign(want) * 180f; }
                else backwards = false;
            }
            else backwards = false;
            legYaw = Mathf.MoveTowards(legYaw, Mathf.Clamp(want, -80f, 80f), dt * 320f);
            bool can = !sleeping && !down && !sitting && climb <= 0f && struggle < 0.1f;
            Crouched = Mathf.MoveTowards(Crouched, can ? crouch : 0f, dt * 2.8f);
        }

        /// Hips, spine and legs, after the animation and before the arms.
        void Legs()
        {
            if (sleeping || down || sitting || climb > 0f || proneNow > 0f || bellyNow > 0f || rise >= 0f) return;
            var eye = PlayerController.Instance;
            float away = eye ? Vector3.Distance(eye.transform.position, transform.position) : 99f;
            bool probe = away < 28f && weights[3] < 0.4f, bent = Crouched > 0.01f;
            Vector3 u = transform.up;
            if (Mathf.Abs(legYaw) > 1f)
            {
                Quaternion back = waist.rotation;
                hips.rotation = Quaternion.AngleAxis(legYaw, u) * hips.rotation;
                waist.rotation = back;
            }
            if (nudge > 0f)
            {
                Vector3 toe = Vector3.Lerp(rightLeg.Foot, nudgeAt + transform.up * 0.05f, nudge);
                rightLeg.Solve(toe, Quaternion.AngleAxis(-14f * nudge, transform.right) * rightLeg.Turn, transform.forward);
                return;
            }
            if (!probe && !bent) return;

            float dt = Time.deltaTime, ground = transform.position.y;
            Vector3 l = leftLeg.Foot, r = rightLeg.Foot;
            Quaternion lt = leftLeg.Turn, rt = rightLeg.Turn;
            float lf = leftLeg.Floor(ground, dt, probe), rf = rightLeg.Floor(ground, dt, probe);
            sink = Mathf.Lerp(sink, Mathf.Min(0f, Mathf.Min(lf, rf)), 1f - Mathf.Exp(-12f * dt));
            float k = Mathf.SmoothStep(0f, 1f, Crouched);
            hipsRest = hips.localPosition;
            hipsMoved = true;
            hips.position += u * (sink - 0.40f * k) - transform.forward * (0.10f * k);
            // Down on one knee, more or less: one foot forward, one back.
            Vector3 f = Quaternion.AngleAxis(legYaw, u) * transform.forward;
            float still = k * (1f - Mathf.Clamp01(speed / 0.6f));
            l += u * lf + f * (0.20f * still);
            r += u * rf - f * (0.26f * still);
            if (k > 0f) waist.rotation = Quaternion.AngleAxis(16f * k, transform.right) * waist.rotation;
            Vector3 side = Vector3.Cross(u, f);
            leftLeg.Solve(l, lt, f - side * (0.12f + 0.25f * k));
            rightLeg.Solve(r, rt, f + side * (0.12f + 0.25f * k));
        }

        /// Chest and head up, one knee after the other drawn up beside the body. Without a gun the hands pull as well.
        void Crawl(Vector3 f, Vector3 u, Vector3 r)
        {
            float k = Mathf.SmoothStep(0f, 1f, bellyNow), go = Mathf.Clamp01(speed / 0.4f);
            waist.rotation = Quaternion.AngleAxis(-13f * k, r) * waist.rotation;
            Neck.rotation = Quaternion.AngleAxis(-22f * k, r) * Neck.rotation;
            Head.rotation = Quaternion.AngleAxis(-34f * k, r) * Head.rotation;
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = s < 0 ? leftLeg : rightLeg;
                float a = Mathf.Lerp(s < 0 ? 0.55f : 0.08f, 0.5f + 0.5f * Mathf.Sin(crawled + (s < 0 ? Mathf.PI : 0f)), go);
                Vector3 foot = leg.Foot + f * (0.34f * a * k) + r * (s * (0.05f + 0.15f * a) * k);
                foot.y = Mathf.Max(foot.y, transform.position.y + 0.07f);
                leg.Solve(Vector3.Lerp(leg.Foot, foot, k), leg.Turn, r * s + f * 0.3f);
            }
            if (gun) return;
            Vector3 mid = (left.upper.position + right.upper.position) * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                float a = Mathf.Sin(crawled + (s < 0 ? 0f : Mathf.PI)) * go;
                Vector3 hand = mid + f * (0.32f + 0.12f * a) + r * (s * 0.17f);
                hand.y = transform.position.y + 0.05f + 0.05f * Mathf.Max(0f, Mathf.Cos(crawled + (s < 0 ? 0f : Mathf.PI)) * go);
                (s < 0 ? left : right).Solve(hand - f * 0.10f, f, -u, r * s - u * 0.4f, k);
                (s < 0 ? left : right).Fingers(0.2f, 0.15f, 0.3f);
            }
        }

        void Target(int i, float w, float dt) { weights[i] = Mathf.MoveTowards(weights[i], w, dt * 4.5f); }

        /// Lets go of the gun. It stays in the world until somebody takes it.
        public void DropGun(Vector3 velocity)
        {
            if (!gun) return;
            gun.Drop(velocity);
            Dropped = gun;
            gun = null;
        }

        void Face(float dt)
        {
            float blink = Mathf.Repeat(Time.time + lookSeed, 4.3f) < 0.13f && !Limp ? 1f : 0f;
            painNow = Mathf.MoveTowards(painNow, Limp ? 0f : Mathf.Max(pain, down ? 0.55f : 0f, flinch * 0.9f), dt * (Limp ? 0.7f : 6f));
            shutNow = Mathf.MoveTowards(shutNow, Limp || sleeping ? 1f : Mathf.Max(shut, blink, restShut), dt * (Limp ? 1.1f : 14f));
            if (!Headless && !InPieces) face.Set(shutNow, painNow, Limp ? 0f : talk);
        }

        void LateUpdate()
        {
            if (Limp) { if (shutNow < 1f || painNow > 0f) Face(Time.deltaTime); return; }
            Rise();
            OwnFace();
            Face(Time.deltaTime);
            LiveEyes();
            Vector3 f = transform.forward, u = transform.up, r = transform.right;

            Legs();
            if (bellyNow > 0f) Crawl(f, u, r);
            if (bend != 0f) waist.rotation = Quaternion.AngleAxis(bend, transform.right) * waist.rotation;
            if (flinch > 0f) Chest.rotation = Quaternion.AngleAxis(flinch * 22f, r) * Chest.rotation;

            // Look where the gun points, or tilt back during a takedown.
            if (headTilt > 0f) Head.rotation = Quaternion.AngleAxis(-headTilt, r) * Head.rotation;
            else if (aim > 0.01f)
            {
                Vector3 to = (aimPoint - Head.position).normalized;
                Quaternion turn = Quaternion.FromToRotation(f, to);
                Head.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.RotateTowards(Quaternion.identity, turn, 50f), aim) * Head.rotation;
            }

            Vector3 shoulders = (left.upper.position + right.upper.position) * 0.5f;
            // How far the chest has turned from its place: the gun goes along, instead of floating stiffly in front.
            float running = Mathf.Clamp01(weights[3]);
            if (!chestKnown) { chestKnown = true; chestHome = Quaternion.Inverse(transform.rotation) * Chest.rotation; }
            Quaternion swing = Chest.rotation * Quaternion.Inverse(transform.rotation * chestHome);
            swing = Quaternion.Slerp(Quaternion.identity, Quaternion.RotateTowards(Quaternion.identity, swing, 28f), (0.35f + 0.5f * running) * (1f - aim));
            float yawNow = transform.eulerAngles.y, bank = Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yawNow) / Mathf.Max(0.001f, Time.deltaTime) * 0.045f, -11f, 11f) * running;
            lastYaw = yawNow;
            bankLean = Mathf.Lerp(bankLean, bank, 1f - Mathf.Exp(-6f * Time.deltaTime));
            if (running > 0.02f && !Limp) waist.rotation = Quaternion.AngleAxis(-bankLean, f) * Quaternion.AngleAxis(5f * running * (1f - aim), r) * waist.rotation;
            if (lob >= 0f)
            {
                float wind = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.42f, lob)), go = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 0.62f, lob)), home = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, lob));
                waist.rotation = Quaternion.AngleAxis((-26f * wind + 46f * go) * (1f - home), u) * Quaternion.AngleAxis((-9f * wind + 24f * go) * (1f - home), r) * waist.rotation;
                shoulders = (left.upper.position + right.upper.position) * 0.5f;
            }
            Smoke(shoulders, f, u, r);
            Pee(shoulders, f, u, r);
            if (gun && (holding > 0f || slung > 0f))
            {
                Vector3 dir = (aimPoint - shoulders).normalized;
                if (dir.sqrMagnitude < 0.5f || Vector3.Dot(dir, f) < 0.1f) dir = f;
                float back = gun.pistol ? 0.42f : 0.20f;
                Vector3 aimPos = shoulders + r * (gun.pistol ? 0.03f : 0.12f) + u * (gun.pistol ? 0.08f : 0.03f) + dir * (back - recoil * 0.05f);
                Vector3 lowPos = shoulders + r * 0.11f - u * 0.25f + f * (gun.pistol ? 0.27f : 0.17f);
                Quaternion lowRot = Quaternion.LookRotation(f * 0.8f - r * 0.42f - u * 0.62f, u);
                if (running > 0f && !gun.pistol)
                {
                    // running: the gun held across the chest, muzzle up and to the left, jolting with every step
                    float step = (float)clips[3].GetTime() / Mathf.Max(0.1f, run.length) * Mathf.PI * 4f, k = Mathf.SmoothStep(0f, 1f, running);
                    lowPos = Vector3.Lerp(lowPos, shoulders + r * 0.13f - u * (0.27f + 0.018f * Mathf.Sin(step)) + f * 0.25f, k);
                    lowRot = Quaternion.Slerp(lowRot, Quaternion.LookRotation((-r * 0.66f + u * (0.42f + 0.05f * Mathf.Sin(step + 0.6f)) + f * 0.62f).normalized, (u + f * 0.35f).normalized), k);
                }
                lowPos = shoulders + swing * (lowPos - shoulders);
                lowRot = swing * lowRot;
                Quaternion aimRot = Quaternion.LookRotation(dir, u) * Quaternion.Euler(-recoil * 4f, 0f, 0f);
                float a = Mathf.SmoothStep(0f, 1f, aim) * (1f - 0.55f * Mathf.Clamp01(Mathf.Min(reload, 1f - reload) * 8f) * (reload > 0f ? 1f : 0f));
                Vector3 gunAt = Vector3.Lerp(lowPos, aimPos, a);
                Quaternion gunTurn = Quaternion.Slerp(lowRot, aimRot, a);
                float leftOff = 1f, rightOff = 1f;
                if (slung > 0f)
                {
                    // The left hand lets go, the right one swings the gun up past the shoulder and lays it on the back.
                    Vector3 backAt = Chest.position - f * (gun.pistol ? 0.02f : 0.20f) + (gun.pistol ? r * 0.20f - u * 0.42f : u * 0.02f + r * 0.03f);
                    Quaternion backTurn = swing * (gun.pistol ? Quaternion.LookRotation(-u, f) : Quaternion.LookRotation((-u * 0.80f + r * 0.60f).normalized, -f));
                    Vector3 mid = gun.pistol ? shoulders + r * 0.30f - u * 0.34f + f * 0.10f : shoulders + r * 0.27f + u * 0.10f + f * 0.02f;
                    Quaternion midTurn = gun.pistol ? Quaternion.LookRotation((-u + f * 0.5f).normalized, f) : Quaternion.LookRotation((u * 0.86f - r * 0.30f + f * 0.25f).normalized, -f);
                    float k = Mathf.SmoothStep(0f, 1f, slung / 0.86f);
                    gunAt = Vector3.Lerp(Vector3.Lerp(gunAt, mid, k), Vector3.Lerp(mid, backAt, k), k);
                    gunTurn = k < 0.55f ? Quaternion.Slerp(gunTurn, midTurn, k / 0.55f) : Quaternion.Slerp(midTurn, backTurn, (k - 0.55f) / 0.45f);
                    leftOff = 1f - Mathf.SmoothStep(0f, 1f, slung / 0.28f);
                    rightOff = 1f - Mathf.SmoothStep(0f, 1f, (slung - 0.78f) / 0.2f);
                }
                if (bellyNow > 0f)
                {
                    // propped up on the elbows, the gun just over the ground in front of her
                    float k = Mathf.SmoothStep(0f, 1f, bellyNow), sway = Mathf.Sin(crawled) * 0.05f * Mathf.Clamp01(speed / 0.4f);
                    Vector3 at = shoulders + f * (gun.pistol ? 0.40f : 0.24f) + r * (0.06f + sway);
                    at.y = Mathf.Max(at.y - 0.03f, transform.position.y + 0.16f);
                    gunAt = Vector3.Lerp(gunAt, at, k); gunTurn = Quaternion.Slerp(gunTurn, Quaternion.LookRotation(aim > 0.5f ? dir : f, u), k);
                }
                gun.transform.SetPositionAndRotation(gunAt, gunTurn);

                gun.RightHand(out var w, out var hf, out var hp);
                right.Solve(w, hf, hp, bellyNow > 0.5f ? r - u * 0.5f : -u + r * 0.55f - f * 0.25f, holding * rightOff);
                gun.LeftHand(out w, out hf, out hp);
                if (reload > 0f)
                {
                    // Down to the pouch, back up to the magazine, then on to the fore-end.
                    Vector3 pouch = shoulders - u * 0.44f - r * 0.17f + f * 0.13f;
                    Vector3 mag = gun.magazine ? gun.magazine.position - u * 0.07f : gun.transform.position - u * 0.1f + gun.transform.forward * 0.1f;
                    float down = Mathf.SmoothStep(0f, 1f, reload / 0.25f) * (1f - Mathf.SmoothStep(0f, 1f, (reload - 0.40f) / 0.2f));
                    float seat = Mathf.SmoothStep(0f, 1f, (reload - 0.35f) / 0.2f) * (1f - Mathf.SmoothStep(0f, 1f, (reload - 0.82f) / 0.15f));
                    w = Vector3.Lerp(Vector3.Lerp(w, mag, seat), pouch, down);
                    hf = Vector3.Slerp(hf, (f * 0.5f + u * 0.6f + r * 0.4f).normalized, Mathf.Max(down, seat));
                }
                left.Solve(w, hf, hp, bellyNow > 0.5f ? -r - u * 0.5f : -u - r * 0.35f, holding * leftOff);
                if (rightOff > 0.3f) right.Fingers(0.85f, 0.45f, 0.7f);
                if (leftOff > 0.3f) left.Fingers(0.75f, 0.75f, 0.6f);
            }

            if (lob >= 0f) ThrowArm(shoulders, f, u, r);
            if (flail > 0f) Flail(shoulders, f, u, r);
            if (climb > 0f)
            {
                float s = Mathf.Sin(climb * 5.6f) * 0.2f;
                Vector3 rung = shoulders + f * 0.36f + u * 0.22f;
                right.Solve(rung + r * 0.19f + u * s, (u + f * 0.3f).normalized, f, r - u, 1f);
                left.Solve(rung - r * 0.19f - u * s, (u + f * 0.3f).normalized, f, -r - u, 1f);
                right.Fingers(0.8f, 0.8f, 0.5f);
                left.Fingers(0.8f, 0.8f, 0.5f);
            }
            if (reachBlend > 0f)
            {
                Vector3 way = (reachPoint - right.upper.position).normalized;
                right.Solve(reachPoint - way * 0.12f, way, -u * 0.7f - r * 0.3f, r * 0.6f - u, Mathf.SmoothStep(0f, 1f, reachBlend));
                right.Fingers(0.15f, 0.1f, 0.2f);
            }

            radioNow = Mathf.MoveTowards(radioNow, radio, Time.deltaTime * 3.2f);
            if (handset)
            {
                if (radioNow > 0.02f)
                {
                    // walkie-talkie up to the mouth, the other hand comes over and presses the button
                    pressNow = Mathf.MoveTowards(pressNow, pressing ? 1f : 0f, Time.deltaTime * 4f);
                    talk = pressing ? 0f : 0.5f + 0.5f * Mathf.Sin(Time.time * 17f) * Mathf.Sin(Time.time * 7.3f);
                    float k = Mathf.SmoothStep(0f, 1f, radioNow);
                    Vector3 hip = shoulders - r * 0.22f - u * 0.50f + f * 0.05f, ear = Head.position + f * 0.13f - r * 0.085f + u * 0.005f;
                    Vector3 at = Vector3.Lerp(hip, Vector3.Lerp(ear, shoulders + f * 0.33f - r * 0.06f - u * 0.10f, pressNow), k);
                    Quaternion turn = Quaternion.LookRotation((f * 0.9f + r * 0.25f).normalized, (u + r * 0.18f).normalized);
                    handset.SetPositionAndRotation(at, turn);
                    Vector3 fw = (turn * new Vector3(0.75f, 0.45f, 0.25f)).normalized, pm = (turn * new Vector3(0.2f, -0.1f, -1f)).normalized;
                    left.Solve(at - fw * 0.085f - pm * 0.028f - u * 0.03f, fw, Vector3.ProjectOnPlane(-pm, fw).normalized, -u - r * 0.5f, k);
                    left.Fingers(0.75f, 0.7f, 0.5f);
                    if (pressNow > 0f)
                    {
                        Vector3 knob = at + turn * new Vector3(0f, 0.045f, 0.03f), way = (knob - right.upper.position).normalized;
                        right.Solve(knob - way * 0.165f, way, (-u * 0.6f - r * 0.5f).normalized, r * 0.6f - u, pressNow);
                        right.Fingers(0.8f, 0.05f, 0.6f);
                    }
                }
                else { talk = 0f; handset.SetPositionAndRotation(hips.position - r * 0.19f + u * 0.10f + f * 0.03f, transform.rotation * Quaternion.Euler(0f, -90f, 0f)); }
            }

            if (upNow > 0f)
            {
                // empty hands, where you can see them
                float k = Mathf.SmoothStep(0f, 1f, upNow), shiver = Mathf.Sin(Time.time * 23f) * 0.004f;
                right.Solve(shoulders + r * 0.36f + u * (0.36f + shiver) + f * 0.07f, (u - r * 0.10f).normalized, f, r - u * 0.35f, k);
                left.Solve(shoulders - r * 0.36f + u * (0.36f - shiver) + f * 0.07f, (u + r * 0.10f).normalized, f, -r - u * 0.35f, k);
                float fist = risers ? 0.85f : 0.05f;
                right.Fingers(Mathf.Max(0.10f, fist), fist, fist);
                left.Fingers(Mathf.Max(0.10f, fist), fist, fist);
            }
            if (fly > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, fly), wave = Mathf.Sin(Time.time * 7f) * 0.02f;
                right.Solve(shoulders + r * 0.52f + u * (0.16f + wave) - f * 0.10f, (r * 0.35f + u * 0.9f).normalized, f, r * 0.5f - u * 0.6f - f * 0.4f, k);
                left.Solve(shoulders - r * 0.52f + u * (0.16f - wave) - f * 0.10f, (-r * 0.35f + u * 0.9f).normalized, f, -r * 0.5f - u * 0.6f - f * 0.4f, k);
                right.Fingers(0.10f, 0.05f, 0.05f);
                left.Fingers(0.10f, 0.05f, 0.05f);
            }
            if (cower > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, cower);
                Vector3 top = Head.position + u * 0.13f - f * 0.02f;
                right.Solve(top + r * 0.10f + f * 0.02f, (-r * 0.85f + u * 0.2f - f * 0.3f).normalized, -u, r - u * 0.2f + f * 0.4f, k);
                left.Solve(top - r * 0.10f - f * 0.03f, (r * 0.85f + u * 0.2f - f * 0.3f).normalized, -u, -r - u * 0.2f + f * 0.4f, k);
                right.Fingers(0.35f, 0.3f, 0.3f);
                left.Fingers(0.35f, 0.3f, 0.3f);
            }
            if (tiedNow > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, tiedNow);
                // in the body's own directions, so it also works when he lies down
                Vector3 up = (Neck.position - hips.position).normalized, front = Vector3.ProjectOnPlane(proneNow > 0.02f ? -u * proneNow + f * (1f - proneNow) : f, up).normalized, side = Vector3.Cross(up, front);
                Vector3 knot = hips.position + up * 0.07f - front * 0.185f;
                right.Solve(knot + side * 0.05f + up * 0.05f, (-up * 0.55f - side * 0.85f).normalized, -front, side - front * 0.6f, k);
                left.Solve(knot - side * 0.05f + up * 0.02f, (-up * 0.55f + side * 0.85f).normalized, -front, -side - front * 0.6f, k);
                right.Fingers(0.45f, 0.4f, 0.4f);
                left.Fingers(0.45f, 0.4f, 0.4f);
                if (!rope && roped) rope = Rope();
                if (rope) rope.transform.SetPositionAndRotation((right.hand.position + left.hand.position) * 0.5f, Quaternion.LookRotation(up, -front));
            }

            Writhe();
            if (struggle > 0f)
            {
                Vector3 g = grabPoint;
                right.Solve(g + r * 0.10f - u * 0.08f + f * 0.04f, (-r * 0.7f + u * 0.7f).normalized, -f, r - u * 0.4f, struggle);
                left.Solve(g - r * 0.10f - u * 0.10f + f * 0.04f, (r * 0.7f + u * 0.7f).normalized, -f, -r - u * 0.4f, struggle);
                left.Fingers(0.6f, 0.6f, 0.4f);
                right.Fingers(0.6f, 0.6f, 0.4f);
            }
        }

        /// The knot is on. Before that his hands are only behind his back.
        [System.NonSerialized] public bool roped;

        /// Two turns of cord round the wrists.
        GameObject Rope()
        {
            const int Round = 26, Tube = 6;
            var v = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            for (int turn = 0; turn < 3; turn++)
            {
                int start = v.Count;
                for (int i = 0; i <= Round; i++)
                {
                    float a = i * Mathf.PI * 2f / Round;
                    Vector3 way = new Vector3(Mathf.Cos(a) * 0.070f, Mathf.Sin(a) * 0.036f, (turn - 1) * 0.013f + Mathf.Sin(a * 2f + turn) * 0.002f), dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    for (int j = 0; j < Tube; j++) { float b = j * Mathf.PI * 2f / Tube; v.Add(way + (dir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b)) * 0.0062f); }
                }
                for (int i = 0; i < Round; i++) for (int j = 0; j < Tube; j++)
                {
                    int p = start + i * Tube + j, q = start + i * Tube + (j + 1) % Tube, p2 = p + Tube, q2 = q + Tube;
                    t.Add(p); t.Add(q); t.Add(p2); t.Add(q); t.Add(q2); t.Add(p2);
                }
            }
            var m = new Mesh { name = "Cord" };
            m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
            var go = new GameObject("Cord");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = Fx.Lib.white;
            return go;
        }

        // ---------------------------------------------------------------- against the fence

        [System.NonSerialized] public bool peeing;
        float peeNow;

        /// He stands with his back to the world. Both hands are busy, and the rest is between him and the fence.
        void Pee(Vector3 shoulders, Vector3 f, Vector3 u, Vector3 r)
        {
            if (peeNow <= 0f) return;
            float k = Mathf.SmoothStep(0f, 1f, peeNow);
            Vector3 front = hips.position + f * 0.20f - u * 0.015f;
            right.Solve(front + r * 0.075f - f * 0.05f + u * 0.055f, (-r * 0.55f + f * 0.45f - u * 0.6f).normalized, (-r * 0.5f - f * 0.6f).normalized, r - u * 0.4f, k);
            left.Solve(front - r * 0.075f - f * 0.05f + u * 0.055f, (r * 0.55f + f * 0.45f - u * 0.6f).normalized, (r * 0.5f - f * 0.6f).normalized, -r - u * 0.4f, k);
            right.Fingers(0.55f, 0.5f, 0.5f);
            left.Fingers(0.55f, 0.5f, 0.5f);
            if (!stream || peeNow < 0.95f) return;
            // only drops
            float push = 0.8f + 0.2f * Mathf.Sin(Time.time * 3.1f);
            Fx.Drops(front + f * 0.05f, (f + u * 0.18f).normalized, 5, 2.3f * push, Time.deltaTime, new Color(0.95f, 0.86f, 0.45f, 0.55f));
        }
        [System.NonSerialized] public bool stream;

        // ---------------------------------------------------------------- the cigarette

        float smokeFor;

        /// The end of it, flicked away. It stays where it lands and glows a little longer.
        void FlickAway()
        {
            if (!cigarette || !cigarette.activeSelf) return;
            var butt = Instantiate(cigarette, cigarette.transform.position, cigarette.transform.rotation);
            butt.name = "Cigarette end";
            foreach (var t in butt.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Ragdoll;
            foreach (var l in butt.GetComponentsInChildren<Light>()) Destroy(l.gameObject, 4f);
            var c = butt.AddComponent<BoxCollider>(); c.size = new Vector3(0.012f, 0.012f, 0.07f);
            var b = butt.AddComponent<Rigidbody>(); b.mass = 0.02f; b.linearVelocity = transform.forward * 1.6f + transform.right * 0.7f + Vector3.up * 1.1f; b.angularVelocity = Random.insideUnitSphere * 20f;
            Litter.Keep(butt, 14f);
            cigarette.SetActive(false);
        }

        /// Hand to the mouth, a glow, a cloud, and down again.
        void Smoke(Vector3 shoulders, Vector3 f, Vector3 u, Vector3 r)
        {
            if (smoke <= 0f) { if (cigarette) cigarette.SetActive(false); return; }
            if (!cigarette)
            {
                cigarette = new GameObject("Cigarette");
                cigarette.transform.SetParent(transform, false);
                GameObject Part(Material m, float z, float long_, float thick)
                {
                    var g = new GameObject("Part");
                    g.transform.SetParent(cigarette.transform, false);
                    g.transform.localPosition = Vector3.forward * z;
                    g.transform.localScale = new Vector3(thick, thick, long_);
                    g.AddComponent<MeshFilter>().sharedMesh = Fx.Lib.lump;
                    g.AddComponent<MeshRenderer>().sharedMaterial = m;
                    return g;
                }
                Part(Fx.Lib.white, 0.012f, 0.052f, 0.010f);
                Part(Fx.Lib.ember, 0.040f, 0.012f, 0.011f);
                ember = new GameObject("Ember").AddComponent<Light>();
                ember.transform.SetParent(cigarette.transform, false);
                ember.transform.localPosition = Vector3.forward * 0.06f;
                ember.type = LightType.Point;
                ember.color = new Color(1f, 0.45f, 0.15f);
                ember.range = 1.1f;
            }
            if (smokeFor > 0f && smokeFor < 3.4f)
            {
                // Chest pocket, cigarette to the lips, the other hand brings the flame.
                float s = smokeFor, pocket = Mathf.SmoothStep(0f, 1f, s / 0.55f) * (1f - Mathf.SmoothStep(0f, 1f, (s - 0.9f) / 0.4f)), lips = Mathf.SmoothStep(0f, 1f, (s - 0.9f) / 0.5f), flame = Mathf.SmoothStep(0f, 1f, (s - 1.3f) / 0.4f) * (1f - Mathf.SmoothStep(0f, 1f, (s - 2.9f) / 0.4f));
                Vector3 chest = shoulders - r * 0.075f - u * 0.13f + f * 0.155f, side = shoulders + r * 0.30f - u * 0.40f + f * 0.12f, mouthAt = Head.position + u * 0.035f + f * 0.150f + r * 0.02f;
                Vector3 h = Vector3.Lerp(Vector3.Lerp(side, chest, pocket), mouthAt, lips);
                Vector3 w1 = Vector3.Slerp((-r * 0.9f + u * 0.2f).normalized, (u * 0.75f - r * 0.55f - f * 0.1f).normalized, lips);
                right.Solve(h - w1 * 0.15f, w1, -f, r * 0.8f - u, Mathf.Clamp01(s * 3f));
                right.Fingers(0.35f, 0.18f, 0.4f);
                if (flame > 0f)
                {
                    Vector3 l = Vector3.Lerp(shoulders - r * 0.28f - u * 0.42f + f * 0.1f, mouthAt + f * 0.055f - u * 0.055f - r * 0.01f, flame), w2 = (r * 0.62f + u * 0.70f + f * 0.1f).normalized;
                    left.Solve(l - w2 * 0.13f, w2, (r * 0.3f - f).normalized, -r * 0.8f - u, flame);
                    left.Fingers(0.80f, 0.55f, 0.1f);
                    if (s > 1.75f && s < 2.8f && Random.value < Time.deltaTime * 40f) Fx.Burst(l + u * 0.03f, u, new Color(1f, 0.72f, 0.30f, 0.45f), 1, 0.05f, 0.013f, 0.10f, -0.05f, Fx.Lib.flash, 4f, 0.7f);
                }
                cigarette.SetActive(s > 0.75f);
                cigarette.transform.SetPositionAndRotation(h, Quaternion.LookRotation(Vector3.Slerp((-r + f * 0.4f).normalized, f, lips), u));
                ember.intensity = s > 1.8f && s < 2.8f ? 0.9f : 0.03f;
                return;
            }
            cigarette.SetActive(smoke > 0.5f);
            float t = Mathf.Repeat(Time.time + lookSeed, 6.5f), up = Mathf.SmoothStep(0f, 1f, t / 0.9f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 2.2f) / 0.9f));
            Vector3 mouth = Head.position + u * 0.035f + f * 0.115f, low = shoulders + r * 0.30f - u * 0.34f + f * 0.24f;
            Vector3 fingers = Vector3.Lerp(low, mouth + f * 0.035f + r * 0.02f, up);
            Vector3 way = Vector3.Slerp((f * 0.8f + u * 0.15f - r * 0.4f).normalized, (u * 0.75f - r * 0.55f - f * 0.1f).normalized, up), palm = Vector3.Slerp((-r - u * 0.3f).normalized, -f, up);
            right.Solve(fingers - way * 0.15f, way, palm, r * 0.8f - u, Mathf.SmoothStep(0f, 1f, smoke));
            right.Fingers(0.30f, 0.12f, 0.35f);
            cigarette.transform.SetPositionAndRotation(fingers, Quaternion.LookRotation(Vector3.Slerp((f + r * 0.3f).normalized, f, up), u));
            float drag = Mathf.Clamp01(1f - Mathf.Abs(t - 1.5f) * 1.6f);
            ember.intensity = 0.05f + 0.55f * drag;
            if (t < puff && t < 1f) puff = 0f;
            if (t > 2.9f && puff < 1f) { puff = 7f; Fx.Burst(mouth + f * 0.03f, (f + u * 0.25f).normalized, new Color(0.8f, 0.82f, 0.85f, 0.20f), 7, 0.55f, 0.13f, 2.6f, -0.012f, Fx.Lib.smoke, 14f, 3f); }
            if (Random.value < Time.deltaTime * 5f) Fx.Burst(cigarette.transform.position + f * 0.04f, u, new Color(0.8f, 0.82f, 0.85f, 0.10f), 1, 0.16f, 0.04f, 1.8f, -0.02f, Fx.Lib.smoke, 6f, 3f);
        }

        public void Fired()
        {
            recoil = 1f;
            if (gun.flash) gun.flash.enabled = true;
            Fx.MuzzleFlash(gun.muzzle, 0.55f);
        }

        public void Flinch() { flinch = 1f; }

        public void Tag(bool on) { if (xray) xray.enabled = on; }
        /// Hides tag glow behind this guard and his gun.
        public void Mask()
        {
            if (!mask || mask.enabled || Limp) return;
            mask.enabled = true;
            if (!gun) return;
            foreach (var f in gun.GetComponentsInChildren<MeshFilter>())
            {
                var go = new GameObject("Mask") { layer = f.gameObject.layer };
                go.transform.SetParent(f.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var m = new Material[f.sharedMesh.subMeshCount];
                for (int i = 0; i < m.Length; i++) m[i] = mask.sharedMaterial;
                r.sharedMaterials = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---------------------------------------------------------------- ragdoll

        public void GoLimp(Vector3 velocity)
        {
            if (Limp) return;
            Limp = true;
            if (cigarette) cigarette.SetActive(false);
            if (graph.IsValid()) graph.Destroy();
            animator.enabled = false;
            foreach (var b in bones)
            {
                b.gameObject.layer = Layers.Ragdoll;
                b.isKinematic = false;
                b.maxDepenetrationVelocity = 0.9f; // he sits inside the chair a little: it lets him slide off, it does not throw him at the ceiling
                b.linearVelocity = velocity;
                b.angularVelocity = Random.insideUnitSphere * 1.5f;
            }
            if (sitting || down || Crouched > 0.4f || prone) StartCoroutine(Loosen());
            DropGun(velocity * 0.6f + transform.forward * 0.6f);
            if (rope) { rope.transform.SetParent(right.hand, true); }
            if (handset)
            {
                // the radio falls out of his hand, or stays on his belt
                if (radioNow > 0.25f)
                {
                    handset.SetParent(null, true);
                    foreach (var t in handset.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Ragdoll;
                    var box = handset.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(0.06f, 0.16f, 0.04f);
                    var drop = handset.gameObject.AddComponent<Rigidbody>(); drop.mass = 0.3f; drop.linearVelocity = velocity * 0.5f + Vector3.up * 0.8f; drop.angularVelocity = Random.insideUnitSphere * 8f;
                }
                else handset.SetParent(hips, true);
                handset = null;
            }
            StartCoroutine(Thud());
        }

        /// His joints first take the bend he has, and get their normal limits back little by little, as he slides down.
        IEnumerator Loosen()
        {
            var joints = new System.Collections.Generic.List<(CharacterJoint j, float low, float high, float one, float two)>();
            foreach (var b in bones) if (b && b.TryGetComponent<CharacterJoint>(out var j)) { joints.Add((j, j.lowTwistLimit.limit, j.highTwistLimit.limit, j.swing1Limit.limit, j.swing2Limit.limit)); j.enableProjection = false; }
            void Limits(float k)
            {
                foreach (var (j, low, high, one, two) in joints)
                {
                    if (!j) continue;
                    j.lowTwistLimit = new SoftJointLimit { limit = Mathf.Lerp(-170f, low, k) }; j.highTwistLimit = new SoftJointLimit { limit = Mathf.Lerp(170f, high, k) };
                    j.swing1Limit = new SoftJointLimit { limit = Mathf.Lerp(170f, one, k) }; j.swing2Limit = new SoftJointLimit { limit = Mathf.Lerp(170f, two, k) };
                }
            }
            Limits(0f);
            for (float t = 0f; t < 2.2f; t += Time.deltaTime) { yield return null; if (t > 0.35f) Limits(Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 1.8f)); }
            Limits(1f);
            foreach (var (j, _, _, _, _) in joints) if (j) j.enableProjection = true;
        }

        IEnumerator Thud()
        {
            float t = 0f;
            while (t < 1.6f && Center.y - transform.position.y > 0.45f) { t += Time.deltaTime; yield return null; }
            Sfx.Play("BodyFall", Center, 0.5f, 18f, 0.1f);
        }

        // ---------------------------------------------------------------- coming apart

        /// The skull bursts: shards of helmet and face fly on in the direction of the bullet.
        public void BurstHead(Vector3 direction, Vector3 point)
        {
            if (Headless || InPieces || !Limp || skull == null || skull.Length == 0) return;
            Headless = true;
            Vector3 middle = Head.position + Head.up * 0.02f, size = Head.lossyScale;
            var lib = Fx.Lib;
            Rigidbody Throw(BodyPiece q, Vector3 at, float scale, Vector3 v, float life)
            {
                var r = Fx.Chunk(q.mesh, q.materials, at, Random.rotation, Vector3.one * scale, v, life);
                if (r) { r.mass = 0.25f; r.angularDamping = 2.5f; r.gameObject.AddComponent<BloodyPiece>(); }
                return r;
            }
            Vector3 Fly(Vector3 at, float speed) => (at - point).normalized * speed * 0.6f + (at - middle).normalized * speed * 0.6f + direction * Random.Range(0.6f, 1.6f) * speed + Vector3.up * Random.Range(0.3f, 1.3f);
            // Skin and helmet tear off in a few heavy pieces with flesh still on them.
            int torn = 0;
            foreach (var s in skull.OrderByDescending(x => x.mesh.vertexCount))
            {
                if (torn++ >= 4) break;
                Vector3 at = Head.TransformPoint(s.mesh.bounds.center);
                var r = Fx.Chunk(s.mesh, s.materials, Head.position, Head.rotation, size, Fly(at, 1.7f), 30f);
                if (!r) continue;
                r.angularVelocity *= 0.45f;
                r.gameObject.AddComponent<BloodyPiece>();
                for (int i = 0; i < 3; i++)
                {
                    var q = lib.meat[Random.Range(0, lib.meat.Length)];
                    var g = new GameObject("Flesh") { layer = Layers.Ragdoll };
                    g.AddComponent<MeshFilter>().sharedMesh = q.mesh;
                    g.AddComponent<MeshRenderer>().sharedMaterials = q.materials;
                    g.transform.SetPositionAndRotation(Vector3.Lerp(at, middle, Random.Range(0.10f, 0.32f)) + Random.insideUnitSphere * 0.03f, Random.rotation);
                    g.transform.localScale = Vector3.one * Random.Range(0.9f, 1.5f);
                    g.transform.SetParent(r.transform, true);
                }
            }
            foreach (var q in lib.skullBones) for (int i = 0; i < 2; i++) { Vector3 at = middle + Random.onUnitSphere * 0.06f; Throw(q, at, Random.Range(0.65f, 1.05f), Fly(at, Random.Range(1.2f, 3f)), 40f); }
            foreach (var q in lib.meat) for (int i = 0; i < 2; i++) { Vector3 at = middle + Random.insideUnitSphere * 0.06f; Throw(q, at, Random.Range(0.6f, 1.2f), Fly(at, Random.Range(0.8f, 2.8f)), 40f); }
            foreach (var q in lib.brain) { Vector3 at = middle + Random.insideUnitSphere * 0.03f; Throw(q, at, Random.Range(0.55f, 0.85f), Fly(at, 1.1f), 40f); }
            foreach (var c in Head.GetComponents<Collider>()) c.enabled = false;
            Head.localScale = Vector3.one * 0.001f;
            // what is left on the neck: torn skin and the end of the spine
            Vector3 up = (Head.position - Neck.position).normalized;
            var stump = new GameObject("Stump") { layer = Layers.Ragdoll };
            stump.AddComponent<MeshFilter>().sharedMesh = lib.stump.mesh;
            stump.AddComponent<MeshRenderer>().sharedMaterials = lib.stump.materials;
            stump.transform.SetPositionAndRotation(Head.position - up * 0.005f, Quaternion.LookRotation(Vector3.ProjectOnPlane(Chest.forward, up).normalized, up));
            stump.transform.localScale = Vector3.one * 1.05f;
            stump.transform.SetParent(Neck, true);
            Color red = new Color(0.40f, 0.012f, 0.01f);
            Fx.Burst(middle, direction, new Color(0.40f, 0.015f, 0.012f, 0.75f), 9, 2.6f, 0.42f, 0.75f, 0.15f, Fx.Lib.smoke, 50f, 2.2f);
            Fx.Burst(middle, direction, red, 60, 7f, 0.06f, 0.8f, 1.2f, null, 40f, 1f, true);
            for (int i = 0; i < 4; i++) Fx.Splatter(middle, (direction + Random.insideUnitSphere * 0.7f + Vector3.down * 0.25f).normalized, 5f, Random.Range(0.35f, 1.1f));
            Sfx.Play("Squish", middle, 1f, 26f, 0.1f);
            StartCoroutine(Fountain());
        }

        IEnumerator Fountain()
        {
            for (float t = 0f; t < 2.6f; t += 0.07f)
            {
                float beat = Mathf.Max(0f, Mathf.Sin(t * 7f)) * (1f - t / 2.6f);
                if (InPieces) yield break;
                if (beat > 0.1f) Fx.Burst(Head.position, (Head.position - Neck.position).normalized, new Color(0.38f, 0.01f, 0.01f), (int)(1f + beat * 7f), 1f + beat * 2.4f, 0.035f, 0.6f, 1.4f, null, 14f, 1f, true);
                yield return new WaitForSeconds(0.07f);
            }
        }

        /// Too close to an explosion.
        public void BlowApart(Vector3 from, float force)
        {
            if (InPieces || pieces == null || pieces.Length == 0) return;
            if (!Limp) GoLimp(Vector3.zero);
            InPieces = true;
            var mats = new[] { Fx.Lib.gore };
            Vector3 middle = Center;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                if (Headless && p.bone == Head) continue;
                Vector3 at = p.bone.TransformPoint(p.mesh.bounds.center), way = (at - from).normalized;
                Vector3 v = (way + Random.insideUnitSphere * 0.55f) * Random.Range(force * 0.55f, force) + Vector3.up * Random.Range(2f, force * 0.65f);
                var b = Fx.Chunk(p.mesh, p.materials, p.bone.position, p.bone.rotation, p.bone.lossyScale, v, 60f);
                if (b) { b.mass = 5f; b.gameObject.AddComponent<BloodyPiece>(); }
            }
            for (int i = 0; i < 16; i++) Fx.Chunk(Fx.Lib.lump, mats, middle + Random.insideUnitSphere * 0.3f, Random.rotation, Vector3.one * Random.Range(0.03f, 0.10f), Random.onUnitSphere * Random.Range(2f, force) + Vector3.up * 4f, 18f);
            Fx.Burst(middle, Vector3.up, new Color(0.42f, 0.015f, 0.012f, 0.8f), 12, 4f, 1.0f, 1.0f, 0.2f, Fx.Lib.smoke, 85f, 2.2f);
            Fx.Burst(middle, Vector3.up, new Color(0.40f, 0.012f, 0.01f), 90, 9f, 0.07f, 1.1f, 1.3f, null, 85f, 1f, true);
            for (int i = 0; i < 8; i++) Fx.Splatter(middle, (Random.onUnitSphere + Vector3.down * 0.6f).normalized, 5f, Random.Range(0.6f, 1.5f));
            GrowingPool.Under(middle, 1.4f, 9f);
            Sfx.Play("Squish", middle, 1f, 30f, 0.1f);
            // the skeleton stays behind, unseen, so others can still find what happened here
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            foreach (var b in bones) { b.isKinematic = true; foreach (var c in b.GetComponents<Collider>()) c.enabled = false; }
        }

        public void Push(Vector3 velocity)
        {
            if (!Limp) return;
            if (InPieces) return;
            foreach (var b in bones) b.linearVelocity += velocity * Random.Range(0.7f, 1.2f);
        }

        /// Kick from a bullet, strongest on the part it hit.
        public void Kick(Collider part, Vector3 impulse, Vector3 point)
        {
            if (!Limp || InPieces) return;
            foreach (var b in bones) b.linearVelocity += impulse * 0.18f;
            if (part && part.attachedRigidbody) part.attachedRigidbody.AddForceAtPosition(impulse * 12f, point, ForceMode.Impulse);
        }

        public void DragTo(Vector3 target)
        {
            if (!Limp || InPieces) return;
            Rigidbody b = bones.Length > 1 ? bones[1] : bones[0];
            Vector3 v = Vector3.ClampMagnitude((target - b.worldCenterOfMass) * 7f, 3.4f);
            b.linearVelocity = v;
            bones[0].linearVelocity = Vector3.Lerp(bones[0].linearVelocity, v, 0.35f);
        }

        public static BodyPart PartOf(Collider c)
        {
            if (c.name.EndsWith("Head")) return BodyPart.Head;
            return c.name.Contains("Spine") || c.name.EndsWith("Neck") || c.name.EndsWith("Pelvis") ? BodyPart.Torso : BodyPart.Limb;
        }
    }
}
