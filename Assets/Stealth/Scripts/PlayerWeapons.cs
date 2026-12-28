using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    public enum ReloadStyle { Magazine, Shells, Belt, Strike }

    [Serializable]
    public class Weapon
    {
        public string name;
        public bool owned;
        public bool automatic;
        public bool silenced;
        public bool scoped;
        public bool boltAction;
        public bool pump;
        public ReloadStyle reloadStyle;
        public string sound = "Rifle";
        public float damage = 40f;
        public int pellets = 1;
        [Range(0f, 1f), Tooltip("Share of armour ignored.")]
        public float pierce = 0f;
        public float fireInterval = 0.2f;
        public int magazineSize = 12;
        public int magazine = 12;
        public int reserve = 36;
        public int maxReserve = 60;
        public float noiseRadius = 7f;
        public float hipSpread = 1.5f;
        public float aimSpread = 0.2f;
        public float aimFov = 50f;
        public float reloadTime = 2f;
        [Tooltip("Degrees the view jumps up with each shot. Pistol lightest, sniper heaviest.")]
        public float recoil = 1.5f;
        [Tooltip("Degrees it may also pull to the side.")]
        public float recoilSide = 0.4f;
        [Tooltip("How far the gun slams back, in metres.")]
        public float kickBack = 0.04f;
        [Tooltip("How far the muzzle flips up, in degrees.")]
        public float kickUp = 5f;
        [Tooltip("How quickly the gun settles. Heavier guns take longer.")]
        public float settle = 14f;
        [Tooltip("1 = normal. Heavier guns come up more slowly.")]
        public float weight = 1f;
        public Vector3 hip = new Vector3(0.105f, -0.15f, 0.2f);
        public float eyeRelief = 0.2f;
        public GunModel model;
        [Header("With the silencer on")]
        public string quietSound = "Silenced";
        public float quietNoise = 14f;
        [Tooltip("The price: the bullet leaves slower.")]
        public float quietDamage = 0.72f;
        public float Damage => silenced ? damage * quietDamage : damage;
        public float NoiseNow => silenced ? quietNoise : noiseRadius;
        public string SoundNow => silenced ? quietSound : sound;
    }

    /// Shooting, reloading, switching and inspecting, plus the animation of the gun and both hands.
    [DefaultExecutionOrder(40)]
    public partial class PlayerWeapons : MonoBehaviour
    {
        public Weapon[] weapons;
        public PlayerArms arms;
        public Light muzzleLight;
        [Tooltip("What you take out of your pockets.")]
        public Transform binoculars, goggles, grenadeInHand, stoneInHand;
        public Transform syringe, plunger;
        [Header("Field surgery")]
        public Transform surgeryKnife;
        public Transform slug, bandageRoll, wound;
        public Transform[] wraps;
        [Tooltip("The shotgun shell your hand pushes in.")]
        public Transform shell;
        public float baseFov = 68f;

        public Weapon Current => weapons[index];
        public int Index => index;
        public bool Aiming { get; private set; }
        public bool Scoped { get; private set; }
        public bool Reloading => reload >= 0f;
        public bool Inspecting => inspect >= 0f;
        public bool Injecting => inject >= 0f || surgery >= 0f;
        public bool Operating => surgery >= 0f;
        public bool Busy => Reloading || switching > 0f || bolt >= 0f;
        public float ScopeZoom { get; private set; }
        public float AimShare => aim;
        public float CurrentSpread => Mathf.Lerp(Current.hipSpread, Current.aimSpread, aim) * (1f + Mathf.Clamp01(player.PlanarSpeed / 6f)) * Mathf.Lerp(1f, 0.35f, Rested);
        public float HitMarker { get; private set; }
        public bool HitWasHead { get; private set; }

        /// Set while dragging, looking through binoculars, at the map, or doing a takedown.
        [NonSerialized] public bool lowered;

        PlayerController player;
        PlayerTakedown takedown;
        PlayerClimb climb;
        [NonSerialized] public PlayerMount mount;
        float Rested => mount ? mount.Hold : 0f;
        int index, next;
        float cooldown, aim, kick, kickSide, switching, low, bob;
        float reload, bolt, inspect, throwing, whistle, inject, healing, surgery, magLands;
        Transform[] freshMag;
        bool[] gripMag; // the magazine goes into the grip: pistol and submachine gun
        Vector3 slugAt, slugSpeed;
        int beltStep;
        Vector3 recoilNow, recoilSpeed; // x = roll, y = muzzle up, z = back; 1 = full kick
        int burstCount;
        float sinceShot;
        bool deadHands;
        Vector3 plungerRest;
        HandPose deadRight, deadLeft;
        bool rack, played1, played2, played3, wasEmpty, dropped;
        Vector2 sway;
        Vector3[] magRest, slideRest;
        Quaternion[] slideRot;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            takedown = GetComponent<PlayerTakedown>();
            climb = GetComponent<PlayerClimb>();
            syringe.gameObject.SetActive(false);
            surgery = -1f;
            magLands = float.MaxValue;
            foreach (var x in new[] { surgeryKnife, slug, bandageRoll, wound }) x.gameObject.SetActive(false);
            foreach (var x in wraps) x.gameObject.SetActive(false);
            shell.gameObject.SetActive(false);
            plungerRest = plunger.localPosition;
            deadHands = false;
            beltStep = 0;
            index = next = 0;
            cooldown = aim = kick = kickSide = low = bob = HitMarker = 0f;
            switching = 0f;
            recoilNow = recoilSpeed = Vector3.zero;
            burstCount = 0;
            sinceShot = 9f;
            reload = bolt = inspect = throwing = whistle = inject = fitting = heldR = -1f;
            cooking = uncook = false; wallNow = 0f; armF = -1f;
            afterStow = null; reachFor = null; stowFor = useHand = closed = 0f; shellTilt = shellHand = 0f; pumpAfter = false; drawAt = -1f; busyHand = reloadLater = false; LetItGo();
            lowered = Aiming = Scoped = rack = wasEmpty = dropped = HitWasHead = false;
            ScopeZoom = 4f;
            sway = Vector2.zero;
            magRest = new Vector3[weapons.Length];
            slideRest = new Vector3[weapons.Length];
            slideRot = new Quaternion[weapons.Length];
            freshMag = new Transform[weapons.Length];
            gripMag = new bool[weapons.Length];
            gadget = -1f;
            foreach (var x in new[] { binoculars, goggles, grenadeInHand, stoneInHand, phone }) if (x) x.gameObject.SetActive(false);
            for (int i = 0; i < weapons.Length; i++)
            {
                var m = weapons[i].model;
                m.gameObject.SetActive(i == 0);
                m.Fit(weapons[i].silenced);
                magRest[i] = m.magazine ? m.magazine.localPosition : Vector3.zero;
                slideRest[i] = m.slide ? m.slide.localPosition : Vector3.zero;
                slideRot[i] = m.slide ? m.slide.localRotation : Quaternion.identity;
                gripMag[i] = m.pistol || weapons[i].reloadStyle == ReloadStyle.Magazine && m.magazine && Mathf.Abs(m.transform.InverseTransformPoint(m.magazine.position).z - m.transform.InverseTransformPoint(m.rightGrip.position).z) < 0.07f && !weapons[i].scoped;
                if (weapons[i].reloadStyle != ReloadStyle.Strike && !gripMag[i]) continue;
                freshMag[i] = Instantiate(m.magazine, m.transform);
                freshMag[i].name = "Fresh magazine";
                freshMag[i].gameObject.SetActive(false);
            }
            muzzleLight.enabled = false;
        }

        // ---------------------------------------------------------------- input and state

        void Update()
        {
            float dt = Time.deltaTime;
            HitMarker = Mathf.MoveTowards(HitMarker, 0f, dt * 4f);
            if (!MissionManager.Playing || player.Dead || BulletCam.On) { Scoped = false; return; }
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null || kb == null) return;
            bool run = player.Sprinting && !PlayerFocus.On; // in slow motion you can shoot on the run

            float own = PlayerFocus.HandTime; // the world is slow, your finger is not
            cooldown -= own;
            if (kick < 0.75f) muzzleLight.enabled = false;
            TickCook(dt);
            Advance(ref whistle, 1.1f, dt);
            Advance(ref inspect, InspectTime[index], dt);
            Advance(ref gadget, GadgetTimes[gadgetKind], dt);
            TickSwitch(dt);
            TickReload(dt);
            TickBolt(own);
            TickInject(dt);
            TickSurgery(dt);
            if (Time.time > magLands) { magLands = float.MaxValue; Sfx.Play("MagDrop", transform.position + transform.right * 0.6f, 0.5f, 14f, 0.08f); }

            if (takedown.Active || climb.Active || CctvComputer.Current)
            {
                Aiming = Scoped = false;
                aim = 0f;
                inspect = heldR = -1f;
                StopFit();
                afterStow = null; reachFor = null;
                return;
            }

            TickStow(dt);
            TickSilencer(kb, dt);
            bool hands = !lowered && throwing < 0f && switching <= 0f && inject < 0f && surgery < 0f && gadget < 0f && fitting < 0f;
            Aiming = hands && !run && !Inspecting && mouse.rightButton.isPressed;
            if (!hands || run && !Reloading) inspect = -1f;

            if (hands)
            {
                for (int i = 0; i < weapons.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) Equip(i);

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f)
                {
                    if (Scoped) ScopeZoom = Mathf.Clamp(ScopeZoom * (scroll > 0f ? 1.25f : 0.8f), 3f, 12f);
                    else Cycle(scroll > 0f ? -1 : 1);
                }
                // R: a tap reloads, held down for three seconds she takes a good look at the gun
                if (kb.rKey.wasPressedThisFrame) heldR = 0f;
                if (heldR >= 0f)
                {
                    if (kb.rKey.isPressed)
                    {
                        heldR += dt;
                        if (heldR >= InspectHold) { heldR = -1f; if (!Reloading && bolt < 0f) { inspect = 0f; inspectStep = 0; } }
                    }
                    else { heldR = -1f; StartReload(); }
                }

                bool trigger = Current.automatic ? mouse.leftButton.isPressed : mouse.leftButton.wasPressedThisFrame;
                if (trigger && Reloading && Current.reloadStyle == ReloadStyle.Shells && Current.magazine > 0) { reload = -1f; if (wasEmpty) pumpAfter = true; }
                if (trigger && cooldown <= 0f && !Reloading && bolt < 0f && !pumpAfter && !run) Fire();
            }
            else heldR = -1f;

            aim = Mathf.MoveTowards(aim, Aiming ? 1f : 0f, dt * 5f / Current.weight);
            Scoped = Current.scoped && Aiming && aim > 0.93f && bolt < 0f && !Reloading;
        }

        static void Advance(ref float t, float duration, float dt)
        {
            if (t < 0f) return;
            t += dt / duration;
            if (t >= 1f) t = -1f;
        }

        void Cycle(int step)
        {
            for (int k = 1; k < weapons.Length; k++)
            {
                int i = ((index + step * k) % weapons.Length + weapons.Length) % weapons.Length;
                if (weapons[i].owned) { Equip(i); return; }
            }
        }

        public void Equip(int i)
        {
            if (i < 0 || i >= weapons.Length || !weapons[i].owned || i == index || switching > 0f) return;
            CancelReload();
            inspect = bolt = heldR = -1f;
            pumpAfter = false;
            next = i;
            switching = 1f;
            Sfx.Play2D("Draw", 0.5f);
        }

        /// 1 to 0.5: the old gun goes down. 0.5 to 0: the new one comes up.
        void TickSwitch(float dt)
        {
            if (switching <= 0f) return;
            float before = switching;
            float duration = 0.55f * weapons[switching > 0.5f ? index : next].weight + 0.35f;
            switching -= dt / duration;
            if (before > 0.5f && switching <= 0.5f)
            {
                Current.model.gameObject.SetActive(false);
                index = next;
                Current.model.gameObject.SetActive(true);
                Sfx.Play2D("Draw", 0.4f, 0.12f);
            }
            if (switching <= 0f) switching = 0f;
        }

        public void StartReload()
        {
            Weapon w = Current;
            if (Reloading || bolt >= 0f || pumpAfter || switching > 0f || w.reserve <= 0 || w.magazine >= w.magazineSize) return;
            wasEmpty = w.magazine == 0;
            inspect = -1f;
            reload = 0f;
            played1 = played2 = played3 = false;
            beltStep = 0;
        }

        void CancelReload()
        {
            reload = -1f;
            beltStep = 0;
            var m = Current.model;
            if (m.magazine) { m.magazine.localPosition = magRest[index]; m.magazine.gameObject.SetActive(true); }
            if (freshMag[index]) freshMag[index].gameObject.SetActive(false);
            if (m.cover) m.cover.localRotation = Quaternion.identity;
            if (m.belt) m.belt.gameObject.SetActive(true);
        }

        void TickReload(float dt)
        {
            if (!Reloading) return;
            Weapon w = Current;
            if (w.reloadStyle == ReloadStyle.Belt) { TickBelt(w, dt); return; }
            if (w.reloadStyle == ReloadStyle.Strike) { TickStrike(w, dt); return; }
            if (w.reloadStyle == ReloadStyle.Shells)
            {
                reload += dt / 0.72f;
                if (!played1 && reload > 0.62f)
                {
                    played1 = true;
                    w.magazine++;
                    w.reserve--;
                    Sfx.Play2D("Shell", 0.6f, 0.08f);
                }
                if (reload < 1f) return;
                played1 = false;
                if (w.magazine < w.magazineSize && w.reserve > 0) reload = 0f;
                else
                {
                    reload = -1f;
                    if (wasEmpty) pumpAfter = true; // when her hand is back on the pump
                }
                return;
            }

            if (gripMag[index]) { TickPistol(w, dt); return; }
            reload += dt / w.reloadTime;
            if (!played1 && reload > 0.17f) { played1 = true; Sfx.Play2D("MagOut", 0.6f); }
            if (!played2 && reload > 0.57f)
            {
                played2 = true;
                Sfx.Play2D("MagIn", 0.7f);
                int take = Mathf.Min(w.magazineSize - w.magazine, w.reserve);
                w.magazine += take;
                w.reserve -= take;
            }
            if (!played3 && wasEmpty && reload > 0.76f) { played3 = true; Sfx.Play2D("Bolt", 0.6f); }
            if (reload >= 1f) CancelReload();
        }

        /// The way a pistol magazine slides: down, and a little back, along the grip.
        static readonly Vector3 PistolWell = new Vector3(0f, -0.955f, -0.297f), SmgWell = new Vector3(0f, -0.982f, -0.187f);
        Vector3 Well => Current.model.pistol ? PistolWell : SmgWell;

        /// Pistol: button, the empty magazine drops out, the hand brings a new one from the belt and slaps it home.
        void TickPistol(Weapon w, float dt)
        {
            float before = reload;
            reload += dt / w.reloadTime;
            bool At(float t) => before < t && reload >= t;
            if (At(0.16f)) Sfx.Play2D("MagOut", 0.7f);
            if (At(0.27f)) DropMagazine(w.model);
            if (At(0.33f)) Sfx.Play2D("Draw", 0.3f, 0.1f);
            if (At(0.635f))
            {
                Sfx.Play2D("MagIn", 0.8f);
                player.Shake(0.05f);
                int take = Mathf.Min(w.magazineSize - w.magazine, w.reserve);
                w.magazine += take;
                w.reserve -= take;
            }
            if (wasEmpty && At(0.80f)) Sfx.Play2D("Bolt", 0.6f);
            if (reload >= (wasEmpty ? 1f : 0.86f)) CancelReload();
        }

        /// AK: roll the gun over, knock the old magazine out with the new one, rock it in, pull the handle.
        void TickStrike(Weapon w, float dt)
        {
            float before = reload;
            reload += dt / w.reloadTime;
            bool At(float t) => before < t && reload >= t;
            if (At(0.05f)) Sfx.Play2D("Draw", 0.35f);
            if (At(0.20f)) Sfx.Play2D("Draw", 0.45f, 0.1f);
            if (At(0.345f))
            {
                Sfx.Play2D("MagStrike", 0.85f);
                player.Shake(0.10f);
                DropMagazine(w.model);
            }
            if (At(0.595f))
            {
                Sfx.Play2D("MagIn", 0.85f);
                int take = Mathf.Min(w.magazineSize - w.magazine, w.reserve);
                w.magazine += take;
                w.reserve -= take;
            }
            if (wasEmpty && At(0.755f)) Sfx.Play2D("Bolt", 0.75f);
            if (reload >= (wasEmpty ? 1f : 0.88f)) CancelReload();
        }

        /// The old magazine leaves the gun as a real object and tumbles to the ground.
        void DropMagazine(GunModel gun)
        {
            var m = Instantiate(gun.magazine, gun.magazine.position, gun.magazine.rotation).gameObject;
            m.name = "Dropped magazine";
            m.SetActive(true);
            foreach (var t in m.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Ragdoll;
            foreach (var r in m.GetComponentsInChildren<Renderer>()) { r.renderingLayerMask = 1u; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            var b = m.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            var c = m.AddComponent<BoxCollider>();
            c.center = b.center;
            c.size = b.size * 0.8f;
            var body = m.AddComponent<Rigidbody>();
            body.mass = 0.3f;
            Transform v = player.cam.transform;
            body.linearVelocity = v.right * 1.5f + v.forward * 1.1f + Vector3.up * 0.4f + player.PlanarSpeed * 0.8f * transform.forward;
            body.angularVelocity = v.forward * -9f + v.up * 5f;
            Litter.Keep(m, 30f);
            magLands = Time.time + 0.48f;
        }

        static readonly (float at, string sound, float volume)[] BeltCues =
        {
            (0.125f, "CoverOpen", 0.7f), (0.245f, "BeltLay", 0.5f), (0.335f, "MagOut", 0.7f), (0.575f, "MagIn", 0.8f),
            (0.655f, "BeltLay", 0.7f), (0.785f, "CoverClose", 0.85f), (0.865f, "Bolt", 0.7f)
        };

        /// Machine gun: open the cover, clear the old belt, swap the box, lay the new belt, close, cock.
        void TickBelt(Weapon w, float dt)
        {
            reload += dt / w.reloadTime;
            while (beltStep < BeltCues.Length && reload > BeltCues[beltStep].at)
            {
                Sfx.Play2D(BeltCues[beltStep].sound, BeltCues[beltStep].volume);
                if (beltStep == 1) for (int i = 0; i < 3; i++) Eject();
                if (beltStep == 5)
                {
                    int take = Mathf.Min(w.magazineSize - w.magazine, w.reserve);
                    w.magazine += take;
                    w.reserve -= take;
                    player.Shake(0.12f);
                }
                beltStep++;
            }
            if (reload >= 1f) CancelReload();
        }

        /// Left Ctrl: a shot in the arm. The health comes when the plunger goes down.
        public void PlayInject(float amount)
        {
            inject = 0f;
            healing = amount;
            inspect = -1f;
            Sfx.Play2D("Draw", 0.35f);
        }

        void PocketsShut(bool keepPhone = false) { DropCook(); gadget = throwing = -1f; if (!keepPhone) PhoneAway(); foreach (var x in new[] { binoculars, goggles, grenadeInHand, stoneInHand }) if (x.gameObject.activeSelf) x.gameObject.SetActive(false); }

        void TickInject(float dt)
        {
            if (inject < 0f) return;
            float before = inject;
            inject += dt / 2.6f;
            if (before < 0.36f && inject >= 0.36f) { Sfx.Play2D("Inject", 0.8f); player.Shake(0.10f); }
            if (inject > 0.42f && healing > 0f)
            {
                float give = Mathf.Min(healing, dt * 90f);
                healing -= give;
                player.Heal(give);
            }
            if (before < 0.86f && inject >= 0.86f) ThrowSyringe();
            if (inject >= 1f) { player.Heal(healing); healing = 0f; inject = -1f; }
        }

        /// Empty. A flick of the wrist and it lies on the ground.
        void ThrowSyringe()
        {
            var s = Instantiate(syringe, syringe.position, syringe.rotation).gameObject;
            s.name = "Used syringe";
            s.SetActive(true);
            foreach (var t in s.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Ragdoll;
            foreach (var r in s.GetComponentsInChildren<Renderer>()) { r.renderingLayerMask = 1u; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            var c = s.AddComponent<CapsuleCollider>(); c.direction = 2; c.radius = 0.013f; c.height = 0.16f;
            var b = s.AddComponent<Rigidbody>(); b.mass = 0.1f; b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Transform v = player.cam.transform;
            b.linearVelocity = v.right * 2.1f + v.forward * 1.5f + Vector3.up * 1.2f + transform.forward * player.PlanarSpeed * 0.7f;
            b.angularVelocity = v.forward * -14f + v.up * 8f;
            Litter.Keep(s, 22f);
            Sfx.Play2D("Throw", 0.25f, 0.2f);
        }

        // ---------------------------------------------------------------- field surgery

        const float SurgeryTime = 9.5f;

        /// No injections left: dig the bullet out with the knife and bandage the arm.
        public void PlaySurgery(float amount)
        {
            surgery = 0f;
            healing = amount;
            inspect = -1f;
            foreach (var x in wraps) x.gameObject.SetActive(false);
            wound.gameObject.SetActive(true);
            Sfx.Play2D("KnifeDraw", 0.5f);
        }

        void TickSurgery(float dt)
        {
            if (surgery < 0f) return;
            float before = surgery;
            surgery += dt / SurgeryTime;
            bool At(float t) => before < t && surgery >= t;
            Vector3 at = WoundPoint(out Vector3 outward);
            if (At(0.175f)) { Sfx.Play2D("KnifeSlash", 0.35f); Sfx.Play2D("PlayerHurt1", 0.6f); player.Shake(0.35f); Fx.Burst(at, outward, new Color(0.35f, 0.01f, 0.01f), 8, 0.7f, 0.010f, 0.5f, 1f); Noise.Emit(transform.position, 4f); }
            foreach (float t in new[] { 0.22f, 0.30f, 0.38f }) if (At(t)) { Sfx.Play2D("Squish", 0.6f, 0.12f); player.Shake(0.16f); Fx.Burst(at, outward, new Color(0.30f, 0.01f, 0.01f), 4, 0.45f, 0.008f, 0.5f, 1f); }
            foreach (float t in new[] { 0.12f, 0.24f, 0.35f, 0.44f, 0.54f }) if (At(t)) Sfx.Play2D("Heartbeat", 0.7f);
            if (At(0.34f)) Sfx.Play2D("PlayerHurt2", 0.5f);
            if (At(0.465f)) { Sfx.Play2D("Squish", 0.8f); Sfx.Play2D("PlayerHurt3", 0.6f); player.Shake(0.4f); Fx.Burst(at, outward, new Color(0.35f, 0.01f, 0.01f), 14, 0.9f, 0.012f, 0.6f, 1f); Noise.Emit(transform.position, 5f); }
            if (At(0.565f)) Sfx.Play2D("SlugDrop", 0.8f);
            foreach (float t in new[] { 0.655f, 0.725f, 0.795f }) if (At(t)) Sfx.Play2D("Wrap", 0.7f, 0.1f);
            for (int i = 0; i < wraps.Length; i++) if (At(0.675f + i * 0.045f)) wraps[i].gameObject.SetActive(true);
            if (At(0.74f)) wound.gameObject.SetActive(false);
            if (At(0.90f)) { Sfx.Play2D("Wrap", 0.9f, 0.05f); player.Shake(0.12f); }
            if (surgery > 0.66f && healing > 0f)
            {
                float give = Mathf.Min(healing, dt * 18f);
                healing -= give;
                player.Heal(give);
            }
            if (surgery >= 1f) { player.Heal(healing); healing = 0f; surgery = -1f; }
        }

        Vector3 WoundPoint(out Vector3 outward)
        {
            Bounds b = wound.GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds;
            Vector3 at = wound.TransformPoint(b.center);
            Transform fore = wound.parent;
            Vector3 along = (fore.GetChild(0).position - fore.position).normalized;
            outward = Vector3.ProjectOnPlane(at - fore.position, along).normalized;
            return at;
        }

        void StartBolt() { bolt = 0f; rack = false; }

        void TickBolt(float dt)
        {
            if (bolt < 0f) return;
            bolt += dt / (Current.boltAction ? 1.15f : 0.6f);
            if (!rack && bolt > (Current.boltAction ? 0.3f : 0.15f))
            {
                rack = true;
                Sfx.Play2D(Current.boltAction ? "Bolt" : "Pump", 0.65f);
                Eject();
            }
            if (bolt >= 1f) bolt = -1f;
        }

        void Eject()
        {
            Transform e = Current.model.eject;
            Fx.Casing(e.position, (e.right + e.up * UnityEngine.Random.Range(0.6f, 1.1f) + e.forward * UnityEngine.Random.Range(-0.35f, 0.1f)).normalized * UnityEngine.Random.Range(2.1f, 3.0f) + transform.forward * player.PlanarSpeed * 0.8f, Current.reloadStyle == ReloadStyle.Shells ? 1.9f : Current.boltAction ? 1.6f : Current.model.pistol || gripMag[index] ? 0.85f : 1.15f);
            Sfx.Play("Casing", transform.position + transform.right * 0.5f, 0.25f, 8f, 0.12f);
        }

        // ---------------------------------------------------------------- shooting

        void Fire()
        {
            Weapon w = Current;
            inspect = -1f;
            if (w.magazine <= 0)
            {
                cooldown = 0.3f;
                Sfx.Play2D("Empty", 0.5f);
                StartReload();
                return;
            }

            w.magazine--;
            cooldown = w.fireInterval;
            Transform c = player.cam.transform;
            kick = 1f;
            kickSide = UnityEngine.Random.Range(-1f, 1f);
            muzzleLight.transform.position = w.model.muzzle.position;
            muzzleLight.intensity = w.silenced ? 1.2f : 26f;
            muzzleLight.enabled = true;
            // The first shot of a burst kicks hardest, then you lean into it. Crouching and aiming help.
            burstCount = sinceShot < w.fireInterval * 1.8f ? burstCount + 1 : 0;
            sinceShot = 0f;
            float hold = (Aiming ? 0.78f : 1f) * (player.Prone ? 0.45f : player.Crouched ? 0.75f : 1f) * (player.PlanarSpeed > 1f ? 1.15f : 1f) * Mathf.Lerp(1f, 0.22f, Rested);
            float first = w.automatic ? (burstCount == 0 ? 1.35f : Mathf.Lerp(1f, 0.7f, burstCount / 12f)) : 1f;
            float pull = Mathf.Lerp(kickSide, Mathf.Sin(burstCount * 0.55f), w.automatic ? 0.6f : 0f);
            player.AddRecoil(w.recoil * hold * first, w.recoilSide * hold * pull, w.automatic ? 0.42f : 0.22f, Mathf.Lerp(9f, 3.6f, Mathf.InverseLerp(1f, 7f, w.recoil)));
            recoilSpeed += new Vector3(kickSide * 0.6f, 1f, 1f) * (w.settle * 2.6f * Mathf.Lerp(0.85f, 1f, hold));
            player.Shake(Mathf.InverseLerp(0.4f, 8f, w.recoil) * 0.42f + (w.silenced ? 0f : 0.06f));
            player.Expose(w.silenced ? 0.12f : 0.5f);
            if (!Scoped) Fx.MuzzleFlash(w.model.muzzle, w.silenced ? 0.10f : 0.36f);
            Sfx.Play2D(w.SoundNow, w.silenced ? 0.6f : 0.85f);
            if (!w.boltAction && !w.pump) Eject();
            else if (w.magazine > 0) StartBolt();

            Physics.SyncTransforms(); // hit people where you see them, not where they were a moment ago
            bool anyGuard = false;
            Vector3 mainEnd = c.position + c.forward * 60f;
            bool flying = false;
            for (int i = 0; i < w.pellets; i++)
            {
                Vector2 s = UnityEngine.Random.insideUnitCircle * (CurrentSpread + (w.pellets > 1 && i > 0 ? 1.7f : 0f)); // the first pellet goes where you aim
                Vector3 dir = c.rotation * Quaternion.Euler(s.y, s.x, 0f) * Vector3.forward;
                Vector3 end = c.position + dir * 400f;
                if (Surface.Shot(c.position, dir, 400f, Layers.PlayerShot, out RaycastHit hit))
                {
                    end = hit.point;
                    if (w.scoped) { flying = true; Vector3 eyeAt = c.position; LongShot(w, hit, dir, () => Heard(w, eyeAt, end)); mainEnd = end; continue; } // you may want to watch this one
                    var guard = hit.collider.GetComponentInParent<GuardAI>();
                    if (guard)
                    {
                        BodyPart part = GuardBody.PartOf(hit.collider);
                        bool alive = !guard.IsOut;
                        float wet = Bleeding.Of(guard).Left > 0f ? 1f : 0.15f;
                        guard.TakeHit(w.Damage, part, dir, hit.point, w.pierce, false, hit.collider);
                        Fx.Blood(hit.point, dir, (w.pellets > 1 ? 0.45f : part == BodyPart.Head ? 1.6f : 1f) * wet);
                        if (i == 0 || !anyGuard) Sfx.Play("ImpactFlesh", hit.point, 0.6f, 25f, 0.1f);
                        if (alive) { HitMarker = 1f; HitWasHead = part == BodyPart.Head; }
                        anyGuard = true;
                    }
                    else
                    {
                        SentryGun.Power = Mathf.Clamp(w.Damage / 40f, 0.3f, 6f);
                        hit.collider.GetComponentInParent<IShootable>()?.OnShot(hit.point);
                        SentryGun.Power = 1f;
                        Fx.Impact(hit, dir);
                        if (hit.rigidbody) hit.rigidbody.AddForceAtPosition(dir * 6f, hit.point, ForceMode.Impulse);
                    }
                }
                if (!w.silenced && !Scoped) Fx.Tracer(w.model.muzzle.position, end, new Color(1f, 0.85f, 0.5f));
                if (i == 0) mainEnd = end;
            }

            if (!flying) Heard(w, c.position, mainEnd);
        }

        void Heard(Weapon w, Vector3 from, Vector3 end)
        {
            Noise.Emit(transform.position, w.NoiseNow);
            if (!w.silenced) GuardAI.BaseHears(transform.position);
            GuardAI.BulletPassed(from, end, null);
            if (w.silenced) Noise.Emit(end, 4.5f); // the impact is still audible up close
        }

        /// Returns the seconds until it leaves the hand.
        public float PlayThrow(bool grenade) { throwing = 0f; inspect = -1f; throwGrenade = grenade; pinOut = false; cooking = grenade; uncook = false; return grenade ? 0.63f : 0.27f; }
        bool throwGrenade, pinOut;

        // ---------------------------------------------------------------- binoculars and night vision

        public enum Gadget { BinocularsUp, BinocularsDown, GogglesOn, GogglesOff, Phone }
        static readonly float[] GadgetTimes = { 0.50f, 0.34f, 0.46f, 0.38f, PhoneTime };
        /// Taking photographs: seconds in all, and when the three pictures are taken.
        public const float PhoneTime = 5.6f;
        public static readonly float[] PhoneShots = { 1.75f, 2.65f, 3.5f };
        public Transform phone;
        public Renderer phoneGlass;
        Camera lensEye;
        RenderTexture lensPicture;
        Material lensScreen;
        public void StopHandling() { gadget = -1f; PhoneAway(); }

        void PhoneAway()
        {
            if (phone && phone.gameObject.activeSelf) phone.gameObject.SetActive(false);
            if (lensEye) lensEye.enabled = false;
        }

        /// The glass shows what the phone really sees.
        void PhoneReady()
        {
            if (!lensEye)
            {
                lensPicture = new RenderTexture(640, 300, 16, RenderTextureFormat.ARGB32) { name = "Phone picture" };
                lensEye = new GameObject("Phone lens").AddComponent<Camera>();
                lensEye.transform.SetParent(phone, false);
                lensEye.transform.localPosition = new Vector3(0f, 0.05f, -0.02f);
                lensEye.transform.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.right); // held sideways
                lensEye.targetTexture = lensPicture; lensEye.fieldOfView = 34f; lensEye.nearClipPlane = 0.05f; lensEye.farClipPlane = 60f; lensEye.depth = -6;
                lensEye.cullingMask = player.cam.cullingMask & ~(1 << Layers.FirstPerson);
                lensScreen = new Material(phoneGlass.sharedMaterial);
                lensScreen.SetTexture("_BaseMap", null); lensScreen.SetColor("_BaseColor", Color.black);
                lensScreen.EnableKeyword("_EMISSION"); lensScreen.SetTexture("_EmissionMap", lensPicture);
                // the picture is turned a quarter, because the phone is
                var f = phoneGlass.GetComponent<MeshFilter>();
                var m = Instantiate(f.sharedMesh); var uv = m.uv;
                for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(uv[i].y, 1f - uv[i].x);
                m.uv = uv; f.sharedMesh = m;
                phoneGlass.sharedMaterial = lensScreen;
            }
        }

        /// Puts a picture on the glass of the phone in her hands: the hacked cameras and guns. Null: black.
        public Material PhoneShows(Texture what, float bright)
        {
            PhoneReady();
            lensEye.enabled = false;
            lensScreen.SetTexture("_EmissionMap", what);
            lensScreen.SetColor("_EmissionColor", Color.white * (what ? bright : 0f));
            return lensScreen;
        }

        void PhoneCamera()
        {
            PhoneReady();
            if (lensScreen.GetTexture("_EmissionMap") != lensPicture) lensScreen.SetTexture("_EmissionMap", lensPicture);
            float t = gadget * PhoneTime, white = 0f, still = 0f;
            foreach (float s in PhoneShots) { white = Mathf.Max(white, t >= s ? Mathf.Clamp01(1f - (t - s) / 0.16f) : 0f); if (t > s + 0.05f && t < s + 0.40f) still = 1f; }
            lensEye.enabled = t > 0.6f && t < PhoneTime - 1.1f && still < 0.5f; // the picture just taken stays for a moment
            lensScreen.SetColor("_EmissionColor", Color.white * Mathf.Lerp(0.9f, 6f, white));
        }
        float gadget = -1f;
        int gadgetKind;
        /// Your hands are busy taking something out or putting it away.
        public bool Handling => gadget >= 0f;

        /// Returns the seconds until it sits in front of your eyes (or is gone from them).
        public float Handle(Gadget what)
        {
            gadgetKind = (int)what;
            gadget = 0f;
            inspect = -1f;
            Sfx.Play2D("Draw", 0.35f, 0.1f);
            return GadgetTimes[gadgetKind] * (what == Gadget.BinocularsUp ? 0.86f : what == Gadget.GogglesOn ? 0.84f : 0f);
        }

        void GadgetPose(Transform view, ref HandPose r, ref HandPose l)
        {
            bool photo = gadget >= 0f && gadgetKind == 4, eyes = gadget >= 0f && gadgetKind < 2, lens = gadget >= 0f && gadgetKind >= 2 && !photo;
            if (photo) { PhotoPose(view, ref r, ref l); return; }
            PhoneAway();
            if (binoculars.gameObject.activeSelf != eyes) binoculars.gameObject.SetActive(eyes);
            if (lens && (gadgetKind == 2 ? gadget >= 0.84f : gadget <= 0.12f)) lens = false; // you look through them now
            if (goggles.gameObject.activeSelf != lens) goggles.gameObject.SetActive(lens);
            if (gadget < 0f) return;
            float t = gadgetKind % 2 == 0 ? gadget : 1f - gadget; // away is the same film backwards
            Vector3 x = view.right, u = view.up, f = view.forward;
            if (eyes)
            {
                // out of the chest pocket, both hands on the barrels, up to the eyes
                float a = Seg(t, 0f, 0.55f), b = Seg(t, 0.45f, 0.95f);
                Vector3 at = Vector3.Lerp(Vector3.Lerp(new Vector3(0.10f, -0.40f, 0.20f), new Vector3(0.01f, -0.115f, 0.33f), a), new Vector3(0f, -0.004f, 0.128f), b);
                binoculars.localPosition = at;
                binoculars.localRotation = Quaternion.Slerp(Quaternion.Euler(-68f, 24f, 18f), Quaternion.identity, Seg(t, 0.12f, 0.75f));
                foreach (float s in new[] { 1f, -1f })
                {
                    var h = Pose(0.62f, 0.50f, 0.35f);
                    Vector3 grip = binoculars.TransformPoint(new Vector3(0.060f * s, -0.004f, 0.010f));
                    h.forward = (f * 0.42f + u * 0.86f - x * (0.22f * s)).normalized;
                    h.palm = Vector3.ProjectOnPlane(-x * s - f * 0.25f, h.forward).normalized;
                    h.wrist = grip - h.forward * 0.088f - h.palm * 0.030f;
                    if (s > 0f) r = HandPose.Lerp(r, h, Seg(t, 0f, 0.25f)); else l = HandPose.Lerp(l, h, Seg(t, 0.15f, 0.45f));
                }
                return;
            }
            {
                // folded up on the cap; the hand reaches up and swings it down over the eyes
                float reach = Seg(t, 0f, 0.35f), fold = Seg(t, 0.34f, 0.90f), off = Seg(t, 0.92f, 1f);
                Vector3 hinge = new Vector3(0f, 0.118f, 0.060f);
                Quaternion turn = Quaternion.Euler(Mathf.Lerp(-104f, 0f, fold), 0f, 0f);
                goggles.localPosition = hinge + turn * new Vector3(0f, -0.118f, 0.034f);
                goggles.localRotation = turn;
                var h = Pose(0.55f, 0.42f, 0.55f);
                Vector3 grip = goggles.TransformPoint(new Vector3(0.050f, -0.004f, 0.012f));
                h.forward = (u * 0.70f - x * 0.45f + f * 0.35f).normalized;
                h.palm = Vector3.ProjectOnPlane(-x * 0.85f - f * 0.35f, h.forward).normalized;
                h.wrist = grip - h.forward * 0.120f - h.palm * 0.022f;
                r = HandPose.Lerp(r, h, reach * (1f - off));
            }
        }

        /// Out of the pocket, turned on its side, both hands on it; the right thumb presses.
        void PhotoPose(Transform view, ref HandPose r, ref HandPose l)
        {
            float t = gadget * PhoneTime, up = Seg(t, 0.55f, 1.35f) * (1f - Seg(t, PhoneTime - 1.45f, PhoneTime - 0.75f)), turn = Seg(t, 0.75f, 1.40f) * (1f - Seg(t, PhoneTime - 1.45f, PhoneTime - 1.0f)), both = Seg(t, 0.95f, 1.45f) * (1f - Seg(t, PhoneTime - 1.65f, PhoneTime - 1.25f));
            bool there = t > 0.5f && t < PhoneTime - 0.70f;
            if (phone.gameObject.activeSelf != there) phone.gameObject.SetActive(there);
            if (!there) { if (lensEye) lensEye.enabled = false; return; }
            PhoneCamera();
            Vector3 x = view.right, u = view.up, f = view.forward;
            float press = 0f; foreach (float s in PhoneShots) press = Mathf.Max(press, Bell(t, s - 0.16f, s, s + 0.05f, s + 0.2f));
            Vector3 local = Vector3.Lerp(new Vector3(0.17f, -0.42f, 0.20f), new Vector3(0.004f, -0.055f - 0.002f * press, 0.300f), up);
            Quaternion upright = Quaternion.LookRotation((-f + u * 0.10f).normalized, u), side = Quaternion.LookRotation((-f + u * 0.10f).normalized, -x);
            phone.SetPositionAndRotation(view.TransformPoint(local), Quaternion.Slerp(upright, side, turn));
            // right hand: fingers behind, thumb in front
            for (int k = 0; k < 2; k++)
            {
                float s = k == 0 ? 1f : -1f;
                Vector3 end = Vector3.Lerp(-u * 0.055f, x * (0.066f * s), turn);
                var h = Pose(0.42f, 0.36f, k == 0 ? Mathf.Lerp(0.30f, 0.62f, press) : 0.35f);
                h.forward = Vector3.Slerp((f * 0.45f + u * 0.85f - x * 0.20f * s).normalized, (f * 0.62f + u * 0.62f - x * (0.42f * s)).normalized, turn);
                h.palm = Vector3.ProjectOnPlane(-x * (0.80f * s) - f * 0.45f + u * 0.1f, h.forward).normalized;
                h.wrist = phone.position + end - h.forward * 0.098f - h.palm * 0.030f + f * 0.012f;
                if (k == 0) r = HandPose.Lerp(r, h, Seg(t, 0.45f, 0.75f) * (1f - Seg(t, PhoneTime - 0.80f, PhoneTime - 0.45f)));
                else l = HandPose.Lerp(l, h, both);
            }
        }

        // ---------------------------------------------------------------- grenade and stone in the hand

        void HeldPose(Transform view, ref HandPose r, ref HandPose l)
        {
            bool busy = throwing >= 0f;
            float pin = throwGrenade ? 0.37f : 0f, t = busy ? Mathf.Clamp01((throwing - pin) / (1f - pin)) : 0f;
            bool holds = busy && t < 0.40f;
            if (grenadeInHand.gameObject.activeSelf != (holds && throwGrenade)) grenadeInHand.gameObject.SetActive(holds && throwGrenade);
            if (stoneInHand.gameObject.activeSelf != (holds && !throwGrenade)) stoneInHand.gameObject.SetActive(holds && !throwGrenade);
            if (!busy) return;
            var toss = ThrowPose(view, t);
            if (throwGrenade)
            {
                // left hand holds it up, the right one hooks the ring and pulls
                var hold = Pose(0.72f, 0.66f, 0.55f);
                hold.forward = view.TransformDirection(new Vector3(0.62f, 0.62f, 0.48f)).normalized;
                hold.palm = Vector3.ProjectOnPlane(view.TransformDirection(new Vector3(0.72f, -0.30f, -0.62f)), hold.forward).normalized;
                hold.wrist = view.TransformPoint(new Vector3(-0.135f, -0.185f, 0.30f));
                l = HandPose.Lerp(HandPose.Lerp(l, hold, Seg(throwing, 0f, 0.13f)), toss, Seg(throwing, 0.34f, 0.44f));
                l = HandPose.Lerp(l, arms.Away(false), Seg(t, 0.62f, 1f));
                Vector3 ring = hold.wrist + hold.forward * 0.095f + hold.palm * 0.030f + view.up * 0.058f + view.right * 0.022f;
                float pull = Seg(throwing, 0.235f, 0.32f);
                var hook = Pose(0.85f, 0.45f, 0.5f);
                hook.forward = view.TransformDirection(new Vector3(-0.80f, 0.42f, 0.42f)).normalized;
                hook.palm = Vector3.ProjectOnPlane(view.TransformDirection(new Vector3(-0.25f, -0.55f, 0.80f)), hook.forward).normalized;
                hook.wrist = ring + view.right * (0.16f * pull) + view.up * (0.05f * pull) - hook.forward * 0.125f - hook.palm * 0.012f;
                r = HandPose.Lerp(r, hook, Bell(throwing, 0.06f, 0.19f, 0.36f, 0.50f));
                if (!pinOut && !uncook && throwing > 0.25f) { pinOut = true; Sfx.Play2D("Pin", 0.8f); Fx.Burst(ring, view.right, new Color(0.9f, 0.85f, 0.7f), 4, 1.2f, 0.006f, 0.4f, 1f, null, 40f, 1f, true); }
            }
            else l = HandPose.Lerp(l, toss, Bell(throwing, 0f, 0.12f, 0.75f, 1f));
            Transform thing = throwGrenade ? grenadeInHand : stoneInHand;
            if (holds) thing.SetPositionAndRotation(l.wrist + l.forward * 0.092f + l.palm * 0.036f, Quaternion.LookRotation(Vector3.Cross(l.forward, l.palm), (l.forward + view.up * (throwGrenade ? 1f : 0f)).normalized));
        }
        public void PlayWhistle() { whistle = 0f; }
        public bool HandsFree => !lowered && inject < 0f && surgery < 0f && throwing < 0f && switching <= 0f && !Reloading && whistle < 0f && gadget < 0f && fitting < 0f;

        /// Fills up every weapon you own.
        public void Resupply()
        {
            foreach (var w in weapons)
                if (w.owned) w.reserve = w.maxReserve;
        }

        public void AddAmmo(int weapon, int rounds) { var w = weapons[weapon]; w.reserve = Mathf.Min(w.maxReserve, w.reserve + rounds); }

        /// Returns true if this is a new weapon.
        public bool Give(int weapon)
        {
            if (weapons[weapon].owned) return false;
            weapons[weapon].owned = true;
            Equip(weapon);
            return true;
        }

        public void DropCurrent()
        {
            DropCook();
            dropped = true;
            Scoped = false;
            muzzleLight.enabled = false;
            arms.gameObject.SetActive(false);
            Current.model.transform.position = player.cam.transform.TransformPoint(0.12f, -0.2f, 0.45f);
            Current.model.Drop(player.cam.transform.forward * 0.7f + Vector3.up * 0.4f);
        }

        /// Your own arms on the ground in front of you, after you fall.
        public void DeadHands(HandPose right, HandPose left)
        {
            deadRight = right;
            deadLeft = left;
            deadHands = true;
            arms.gameObject.SetActive(true);
            arms.SetLayer(0);
        }

        public float DesiredFov => Scoped ? baseFov / ScopeZoom
            : Mathf.Lerp(baseFov, Current.scoped ? 45f : Current.aimFov, Mathf.SmoothStep(0f, 1f, aim)) + (player.Sprinting ? 4f : 0f);

        // ---------------------------------------------------------------- animation

        static float Seg(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        static float Bell(float t, float a, float b, float c, float d) => Seg(t, a, b) * (1f - Seg(t, c, d));

        void LateUpdate()
        {
            if (dropped) { if (deadHands) arms.Apply(deadRight, deadLeft); return; }
            float dt = Time.deltaTime;
            Transform view = arms.view;
            Weapon w = Current;
            GunModel gun = w.model;

            if (takedown && takedown.Active)
            {
                gun.gameObject.SetActive(false);
                PocketsShut(); low = 1f; useHand = 0f;
                takedown.Pose(arms, dt);
                return;
            }
            if (climb.Active)
            {
                gun.gameObject.SetActive(false);
                PocketsShut(); low = 1f; useHand = 0f;
                climb.Pose(arms);
                return;
            }
            if (CctvComputer.Current)
            {
                gun.gameObject.SetActive(false);
                shell.gameObject.SetActive(false);
                PocketsShut(CctvComputer.Current.OnPhone); low = 1f; useHand = 0f; // afterwards she draws it again
                CctvComputer.Current.Pose(arms);
                return;
            }
            if (!gun.gameObject.activeSelf) gun.gameObject.SetActive(true);

            float own = PlayerFocus.HandTime;
            kick = Mathf.Lerp(kick, 0f, own * 12f);
            sinceShot += own;
            // A damped spring: slams back, comes forward a touch past the start, settles.
            for (float left = Mathf.Min(own, 0.1f); left > 0f; left -= 0.004f)
            {
                float h = Mathf.Min(left, 0.004f);
                recoilSpeed += (-w.settle * w.settle * recoilNow - 1.35f * w.settle * recoilSpeed) * h;
                recoilNow += recoilSpeed * h;
            }
            low = Mathf.MoveTowards(low, lowered ? 1f : 0f, dt * (Stowing ? 7.5f : useHand > 0f ? 5.5f : 4.2f));
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(player.LookDelta, 4f), dt * 9f);
            float a = Mathf.SmoothStep(0f, 1f, aim);
            float steady = (1f - a * 0.98f) * Mathf.Lerp(1f, 0.3f, Rested); // sights stay on the bullet line while you aim
            float moving = Mathf.Clamp01(player.PlanarSpeed / 5f);
            bob += dt * Mathf.Lerp(1.3f, player.Sprinting ? 11f : 8f, moving);

            // Resting positions
            Vector3 sight = gun.transform.InverseTransformPoint(gun.sight.position);
            Vector3 aimPos = -sight + Vector3.forward * w.eyeRelief;
            aimPos.z = w.eyeRelief;
            Vector3 pos = Vector3.Lerp(w.hip, aimPos, a);
            Vector3 rot = Vector3.Lerp(new Vector3(0f, -2.5f, 0f), Vector3.zero, a);

            // Breathing, walking, mouse lag, recoil
            float walk = 0.009f * moving * steady, breathe = 0.0016f * steady;
            pos += new Vector3(Mathf.Sin(bob) * walk, -Mathf.Abs(Mathf.Cos(bob)) * walk + Mathf.Sin(Time.time * 1.4f) * breathe, 0f);
            pos += new Vector3(-sway.x, -sway.y, 0f) * (0.004f * steady);
            rot += new Vector3(sway.y * 0.7f, -sway.x * 0.9f, -sway.x * 0.8f) * steady;
            float flip = Mathf.Lerp(1f, 0.30f, a);
            pos += new Vector3(recoilNow.x * 0.006f * steady, recoilNow.y * 0.008f * steady, -recoilNow.z * w.kickBack * Mathf.Lerp(1f, w.scoped ? 0.35f : 0.65f, a));
            rot += new Vector3(-recoilNow.y * w.kickUp * flip, recoilNow.x * w.kickUp * 0.25f * flip, recoilNow.x * w.kickUp * 0.7f * flip);

            // Lying on a sill or a crate
            if (mount && mount.Lying > 0f)
            {
                pos = Vector3.Lerp(pos, new Vector3(0.055f, gun.pistol ? -0.125f : -0.155f, w.hip.z), mount.Lying * (1f - a));
                rot = Vector3.Lerp(rot, Vector3.zero, mount.Lying * (1f - a));
            }

            // Sprint, switch, lower
            float sprint = player.Sprinting && !PlayerFocus.On && !Reloading ? 1f : 0f;
            sprintBlend = Mathf.MoveTowards(sprintBlend, sprint, dt * 5f);
            float sp = Mathf.SmoothStep(0f, 1f, sprintBlend);
            SprintPose(gun, sp, ref pos, ref rot);
            WallPose(w, gun, view, sp, a, dt, ref pos, ref rot);
            float down = Mathf.Max(Mathf.SmoothStep(0f, 1f, low), switching > 0.5f ? Seg(1f - switching, 0f, 0.48f) : switching > 0f ? Seg(switching, 0f, 0.5f) : 0f);
            float toss = throwing >= 0f ? Bell(throwing, 0f, throwGrenade ? 0.12f : 0.2f, 0.65f, 1f) : 0f;
            down = Mathf.Max(down, toss * (throwGrenade ? 0.95f : 0.6f));
            if (gadget >= 0f) down = Mathf.Max(down, gadgetKind == 4 ? Bell(gadget, 0f, 0.10f, 0.88f, 1f) : Bell(gadget, 0f, 0.2f, 0.8f, 1f));
            float jab = inject >= 0f ? Bell(inject, 0f, 0.12f, 0.88f, 1f) : surgery >= 0f ? Bell(surgery, 0f, 0.06f, 0.95f, 1f) : 0f;
            down = Mathf.Max(down, jab);
            pos += new Vector3(0.03f, -0.36f, -0.05f) * down;
            rot += new Vector3(42f, 12f, -16f) * down;

            // Reload tilt
            Vector3 magMove = Vector3.zero;
            float toMag = 0f, toSlide = 0f, slideBack = 0f, coverOpen = 0f;
            if (Reloading && gripMag[index])
            {
                bool small = gun.pistol;
                // Gun up in front of your face, turned so you look at the bottom of the grip.
                float t = reload, end = wasEmpty ? 0.86f : 0.72f, up = Bell(t, 0f, 0.13f, end, end + 0.14f);
                pos = Vector3.Lerp(pos, Vector3.Lerp(small ? new Vector3(0.045f, 0.012f, 0.335f) : new Vector3(0.040f, 0.030f, 0.42f), small ? new Vector3(0.050f, -0.040f, 0.36f) : new Vector3(0.055f, -0.060f, 0.42f), a), up);
                rot += (small ? new Vector3(-34f, -30f, -34f) : new Vector3(-30f, -36f, -30f)) * (up * Mathf.Lerp(1f, 0.62f, a));
                float slap = Bell(t, 0.60f, 0.635f, 0.64f, 0.70f);
                pos += new Vector3(0f, 0.013f, 0f) * slap;
                rot.x -= 4f * slap;
                // the old one slides out until it falls free
                magMove = Well * ((small ? 0.115f : 0.185f) * Seg(t, 0.165f, 0.27f));
                if (wasEmpty)
                {
                    toSlide = Bell(t, 0.68f, 0.765f, 0.86f, 0.97f);
                    slideBack = Bell(t, 0.78f, 0.82f, 0.835f, 0.855f);
                    rot += new Vector3(14f, 14f, 40f) * Bell(t, 0.69f, 0.765f, 0.86f, 0.97f);
                }
            }
            else if (Reloading && w.reloadStyle == ReloadStyle.Magazine)
            {
                float t = reload;
                float tilt = Bell(t, 0f, 0.13f, 0.82f, 1f);
                Vector3 show = gun.pistol ? new Vector3(0.07f, -0.035f, 0.36f) : w.scoped ? new Vector3(0.10f, -0.10f, 0.30f) : new Vector3(0.10f, -0.07f, 0.30f);
                pos = Vector3.Lerp(pos, Vector3.Lerp(show, new Vector3(0.055f, -0.125f, 0.27f), a), tilt); // eye still behind the sights: she tips it only as far as she must
                rot += (gun.pistol ? new Vector3(-20f, -14f, -40f) : new Vector3(-20f, -13f, -44f)) * (tilt * Mathf.Lerp(1f, 0.58f, a));
                float bump = Bell(t, 0.55f, 0.585f, 0.59f, 0.66f);
                pos += Vector3.up * (0.016f * bump);
                rot.x -= 3f * bump;
                float outward = Seg(t, 0.15f, 0.34f) * (1f - Seg(t, 0.43f, 0.58f));
                magMove = new Vector3(-0.06f * outward, -0.12f * Seg(outward, 0f, 0.4f) - 0.30f * outward, -0.12f * outward);
                toMag = Bell(t, 0.02f, 0.14f, 0.62f, 0.70f);
                if (wasEmpty)
                {
                    toSlide = Bell(t, 0.62f, 0.72f, 0.86f, 0.97f);
                    slideBack = Bell(t, 0.74f, 0.79f, 0.82f, 0.845f);
                    rot += new Vector3(6f, 4f, 34f) * Bell(t, 0.64f, 0.72f, 0.84f, 0.95f); // roll the top towards you
                }
            }
            else if (Reloading && w.reloadStyle == ReloadStyle.Strike)
            {
                float t = reload, end = wasEmpty ? 0.86f : 0.72f;
                float over = Bell(t, 0f, 0.115f, end, end + 0.14f);
                pos = Vector3.Lerp(pos, Vector3.Lerp(new Vector3(-0.055f, -0.095f, 0.345f), new Vector3(-0.030f, -0.105f, 0.320f), a), over);
                rot += Vector3.Lerp(new Vector3(-23f, 7f, 79f), new Vector3(-11f, 3f, 52f), a) * over;
                float hit = Bell(t, 0.335f, 0.35f, 0.355f, 0.42f), seat = Bell(t, 0.575f, 0.597f, 0.603f, 0.66f), pull = wasEmpty ? Bell(t, 0.75f, 0.785f, 0.80f, 0.84f) : 0f;
                pos += new Vector3(-0.016f * hit - 0.014f * seat, 0.004f * hit, 0.008f * hit - 0.016f * pull);
                rot += new Vector3(2f * hit, 3f * hit, -5f * hit + 4f * seat + 5f * pull);
                slideBack = wasEmpty ? Bell(t, 0.752f, 0.785f, 0.805f, 0.82f) : 0f;
            }
            else if (Reloading && w.reloadStyle == ReloadStyle.Belt)
            {
                float t = reload, tilt = Bell(t, 0f, 0.06f, 0.93f, 1f), box = Bell(t, 0.27f, 0.33f, 0.56f, 0.62f);
                pos = Vector3.Lerp(pos, Vector3.Lerp(new Vector3(0.075f, -0.135f, 0.33f), new Vector3(0.10f, -0.085f, 0.32f), box) + new Vector3(-0.045f, -0.005f, 0f) * a, tilt);
                rot += Vector3.Lerp(new Vector3(-7f, -15f, -14f), new Vector3(-17f, -14f, -46f), box) * (tilt * Mathf.Lerp(1f, 0.62f, a));
                rot.x += 3.5f * Bell(t, 0.775f, 0.787f, 0.79f, 0.83f) - 3f * Bell(t, 0.565f, 0.578f, 0.582f, 0.62f);
                pos.y -= 0.012f * Bell(t, 0.775f, 0.787f, 0.79f, 0.83f);
                coverOpen = Seg(t, 0.11f, 0.165f) * (1f - Seg(t, 0.765f, 0.787f));
                float outward = Seg(t, 0.335f, 0.42f) * (1f - Seg(t, 0.49f, 0.575f));
                magMove = new Vector3(-0.10f * outward, -0.16f * Seg(outward, 0f, 0.4f) - 0.30f * outward, -0.12f * outward);
                slideBack = Bell(t, 0.862f, 0.885f, 0.893f, 0.905f);
                if (gun.belt) gun.belt.gameObject.SetActive(t < 0.245f || t > 0.66f);
            }
            // Shells: she tips the shotgun over for the first one, and after the last one it swings back into her hands.
            bool shells = w.reloadStyle == ReloadStyle.Shells, loading = shells && Reloading;
            if (!shells) shellTilt = shellHand = 0f;
            float hurry = Aiming || sinceShot < 0.4f || switching > 0f ? 2.2f : 1f;
            shellTilt = Mathf.MoveTowards(shellTilt, loading ? 1f : 0f, dt * (loading ? 4f : 2.5f * hurry));
            shellHand = Mathf.MoveTowards(shellHand, loading ? 1f : 0f, dt * (loading ? 5.5f : 3.1f * hurry));
            if (shellTilt > 0f)
            {
                float k = Mathf.SmoothStep(0f, 1f, shellTilt);
                pos = Vector3.Lerp(pos, Vector3.Lerp(new Vector3(0.10f, -0.07f, 0.31f), new Vector3(0.055f, -0.085f, 0.30f), a), k);
                if (loading) pos += Vector3.up * (0.008f * Bell(reload, 0.55f, 0.62f, 0.64f, 0.75f));
                rot += new Vector3(-19f, -13f, -52f) * (k * Mathf.Lerp(1f, 0.62f, a));
            }
            if (pumpAfter && !Reloading && shellHand <= 0.02f) { pumpAfter = false; if (shells && w.magazine > 0) StartBolt(); }

            // Bolt or pump
            float boltHand = 0f, boltTurn = 0f, boltPull = 0f;
            if (bolt >= 0f && w.boltAction)
            {
                boltHand = Bell(bolt, 0.02f, 0.2f, 0.78f, 0.98f);
                boltTurn = Bell(bolt, 0.2f, 0.3f, 0.68f, 0.78f);
                boltPull = Bell(bolt, 0.3f, 0.45f, 0.5f, 0.68f);
                rot += new Vector3(-3f, -2f, 11f) * boltHand;
                pos += new Vector3(0f, 0.01f, -0.015f * boltPull);
            }
            else if (bolt >= 0f)
            {
                slideBack = Bell(bolt, 0.05f, 0.35f, 0.42f, 0.8f);
                rot += new Vector3(-4f * slideBack, 0f, 6f * slideBack);
            }

            // Inspect: every gun has its own way of being looked at. Light ones in one hand, heavy ones in both.
            Look see = default;
            if (Inspecting) see = InspectPose(gun, inspect, dt, ref pos, ref rot, ref magMove, ref slideBack, ref coverOpen, ref boltHand, ref boltTurn, ref boltPull);
            if (fitting >= 0f) FitPose(gun, ref pos, ref rot);

            gun.transform.localPosition = pos;
            gun.transform.localRotation = Quaternion.Euler(rot);
            if (see.spin != 0f) gun.RightHand(out spinHand.wrist, out spinHand.forward, out spinHand.palm);
            if (see.spin != 0f) { Vector3 pin = gun.trigger ? gun.trigger.position : gun.rightGrip.position; gun.transform.RotateAround(pin, gun.transform.right, see.spin); }

            // Moving parts
            if (gun.magazine) gun.magazine.localPosition = magRest[index] + magMove;
            Transform fresh = freshMag[index];
            if (fresh)
            {
                if (gripMag[index])
                {
                    float t = reload;
                    gun.magazine.gameObject.SetActive(!Reloading || t < 0.27f || t >= 0.64f);
                    if (t >= 0.64f) gun.magazine.localPosition = magRest[index];
                    fresh.gameObject.SetActive(Reloading && t > 0.33f && t < 0.64f);
                    if (fresh.gameObject.activeSelf)
                    {
                        // up from the belt, in line with the grip, then straight in
                        Vector3 far = new Vector3(-0.13f, -0.30f, -0.16f), line = Well * (gun.pistol ? 0.135f : 0.205f) + new Vector3(-0.004f, 0f, 0f), off = Vector3.Lerp(Vector3.Lerp(far, line, Seg(t, 0.33f, 0.50f)), Vector3.zero, Seg(t, 0.53f, 0.635f));
                        fresh.localPosition = magRest[index] + off;
                        fresh.localRotation = Quaternion.Slerp(Quaternion.Euler(28f, 24f, 18f), Quaternion.identity, Seg(t, 0.36f, 0.50f));
                    }
                    goto parts;
                }
                bool swap = Reloading && w.reloadStyle == ReloadStyle.Strike;
                gun.magazine.gameObject.SetActive(!swap || reload < 0.345f || reload >= 0.60f);
                fresh.gameObject.SetActive(swap && reload > 0.17f && reload < 0.60f);
                if (fresh.gameObject.activeSelf) { FreshPath(reload, out Vector3 off, out float tip); fresh.localPosition = magRest[index] + off; fresh.localRotation = Quaternion.Euler(tip, 0f, 0f); }
            }
            parts:
            if (gun.cover) gun.cover.localRotation = Quaternion.Euler(80f * coverOpen, 0f, 0f);
            if (gun.trigger) gun.trigger.localRotation = Quaternion.Euler(kick > 0.5f ? 14f : 0f, 0f, 0f);
            if (gun.slide)
            {
                float cycle = w.boltAction || w.pump ? 0f : Mathf.Clamp01(kick * 1.6f - 0.6f);
                float travel = w.pump ? 0.1f : w.boltAction ? 0.09f : w.reloadStyle == ReloadStyle.Strike ? 0.075f : 0.045f;
                gun.slide.localPosition = slideRest[index] + Vector3.back * (travel * Mathf.Max(cycle, w.boltAction ? boltPull : slideBack));
                gun.slide.localRotation = slideRot[index] * Quaternion.Euler(0f, 0f, 58f * boltTurn);
            }

            // Hands
            HandPose r = Pose(0.88f, 0.42f, 0.75f), l = gun.pistol ? Pose(0.72f, 0.72f, 0.45f) : Pose(0.7f, 0.7f, 0.55f);
            gun.RightHand(out r.wrist, out r.forward, out r.palm);
            if (see.spin != 0f) { r = spinHand; r.curl = 0.42f; r.thumb = 0.25f; }
            r.index = kick > 0.5f ? 0.60f : Aiming || sinceShot < 0.5f ? 0.44f : 0.10f; // off the trigger until you need it
            gun.LeftHand(out l.wrist, out l.forward, out l.palm);

            if (boltHand > 0f)
            {
                HandPose b = Pose(0.6f, 0.55f, 0.6f);
                gun.RightHandOnBolt(gun.slide.TransformPoint(new Vector3(0.042f, -0.026f, -0.005f)), out b.wrist, out b.forward, out b.palm);
                r = HandPose.Lerp(r, b, boltHand);
            }
            if (Reloading && gripMag[index] && fresh)
            {
                // the left hand leaves the grip, dips to the belt and comes back with the magazine, palm under its foot
                float t = reload;
                l = HandPose.Lerp(l, arms.Away(false), Bell(t, 0.06f, 0.22f, 0.33f, 0.42f));
                HandPose m = Pose(0.62f, 0.50f, 0.45f);
                gun.LeftHandOnMagazine((t < 0.64f ? fresh : gun.magazine).TransformPoint(gun.pistol ? new Vector3(-0.004f, -0.062f, -0.012f) : new Vector3(-0.004f, -0.150f, -0.012f)), out m.wrist, out m.forward, out m.palm);
                l = HandPose.Lerp(l, m, Bell(t, 0.33f, 0.40f, 0.66f, wasEmpty ? 0.72f : 0.80f));
            }
            if (toMag > 0f)
            {
                HandPose m = Pose(0.6f, 0.55f, 0.5f);
                Vector3 at = gun.transform.TransformPoint(MagPoint(gun) + magMove);
                gun.LeftHandOnMagazine(at, out m.wrist, out m.forward, out m.palm);
                l = HandPose.Lerp(l, m, toMag);
            }
            if (toSlide > 0f)
            {
                HandPose s = Pose(0.65f, 0.6f, 0.6f);
                Vector3 at = gun.slide.TransformPoint(gun.pistol ? new Vector3(0f, 0.015f, -0.02f) : new Vector3(0f, 0.004f, 0f));
                gun.LeftHandOnSlide(at, out s.wrist, out s.forward, out s.palm);
                l = HandPose.Lerp(l, s, toSlide);
            }
            if (Reloading && w.reloadStyle == ReloadStyle.Shells)
            {
                // Up from the pouch, nose into the port, and a push along the tube.
                float t = reload, up = Seg(t, 0.10f, 0.42f), lift = Seg(t, 0.42f, 0.52f), push = Seg(t, 0.52f, 0.66f);
                Vector3 at = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(new Vector3(-0.10f, -0.26f, -0.03f), new Vector3(0f, -0.050f, 0.070f), up), new Vector3(0f, -0.018f, 0.082f), lift), new Vector3(0f, 0.006f, 0.170f), push);
                Quaternion tip = Quaternion.Euler(Mathf.Lerp(-34f, Mathf.Lerp(-14f, 0f, push), up), 0f, 0f);
                shell.gameObject.SetActive(t > 0.08f && t < 0.66f);
                shell.SetPositionAndRotation(gun.transform.TransformPoint(at), gun.transform.rotation * tip);
                HandPose s = Pose(0.62f, 0.38f, Mathf.Lerp(0.55f, 0.20f, push));
                gun.LeftHandOnShell(gun.transform.TransformPoint(at + new Vector3(-0.006f, -0.010f, -0.030f)), out s.wrist, out s.forward, out s.palm);
                l = HandPose.Lerp(l, HandPose.Lerp(arms.Away(false), s, Bell(reload, 0.06f, 0.36f, 0.74f, 1f)), Mathf.SmoothStep(0f, 1f, shellHand));
            }
            else if (shellHand > 0f)
            {
                // the empty hand comes up from the pouch, opens, and takes the fore-end again
                float k = Mathf.SmoothStep(0f, 1f, shellHand);
                var grip = l; grip.curl = Mathf.Lerp(l.curl, 0.15f, Bell(shellHand, 0f, 0.25f, 0.6f, 1f)); grip.index = Mathf.Lerp(l.index, 0.12f, Bell(shellHand, 0f, 0.25f, 0.6f, 1f));
                l = HandPose.Lerp(grip, arms.Away(false), k);
                l.wrist += view.TransformDirection(new Vector3(-0.045f, -0.015f, 0.02f)) * Mathf.Sin(k * Mathf.PI); // round the gun, not through it
            }
            if (shell.gameObject.activeSelf && (!Reloading || w.reloadStyle != ReloadStyle.Shells)) shell.gameObject.SetActive(false);
            if (Reloading && w.reloadStyle == ReloadStyle.Belt) l = BeltHand(gun, l, magMove);
            if (Reloading && w.reloadStyle == ReloadStyle.Strike && fresh)
            {
                float t = reload;
                r = HandPose.Lerp(r, arms.Away(true), Bell(t, 0.035f, 0.13f, 0.17f, 0.23f));
                float over = Bell(t, 0f, 0.115f, wasEmpty ? 0.86f : 0.72f, wasEmpty ? 1f : 0.86f);
                gun.LeftHandRolled(over, ref l.wrist, ref l.forward, ref l.palm);
                HandPose h = Pose(0.62f, 0.55f, 0.45f);
                Transform m = t < 0.60f ? fresh : gun.magazine;
                gun.RightHandOnMagazine(m.TransformPoint(new Vector3(0f, -0.105f, 0.045f)), out h.wrist, out h.forward, out h.palm);
                r = HandPose.Lerp(r, h, Bell(t, 0.16f, 0.225f, 0.63f, wasEmpty ? 0.70f : 0.80f));
                if (wasEmpty)
                {
                    HandPose k = Pose(0.72f, 0.66f, 0.3f);
                    gun.RightHandOnHandle(gun.slide.TransformPoint(new Vector3(0.034f, -0.007f, 0.175f)), out k.wrist, out k.forward, out k.palm);
                    r = HandPose.Lerp(r, k, Bell(t, 0.655f, 0.735f, 0.835f, 0.95f));
                }
            }
            if (Inspecting) InspectHands(gun, see, magMove, ref r, ref l);
            if (fitting >= 0f) FitHands(gun, view, ref r, ref l);
            HeldPose(view, ref r, ref l);
            if (whistle >= 0f) l = HandPose.Lerp(l, WhistlePose(view), Bell(whistle, 0f, 0.2f, 0.8f, 1f));

            if (surgery >= 0f) SurgeryPose(view, ref r, ref l, jab, dt);
            else if (surgeryKnife.gameObject.activeSelf || bandageRoll.gameObject.activeSelf || slug.gameObject.activeSelf) foreach (var x in new[] { surgeryKnife, bandageRoll, slug }) x.gameObject.SetActive(false);
            if (inject >= 0f) InjectPose(view, ref r, ref l, jab);
            else if (syringe.gameObject.activeSelf) syringe.gameObject.SetActive(false);

            GadgetPose(view, ref r, ref l);

            UseHands(gun, view, dt, ref r, ref l);
            arms.Apply(r, l);
        }

        float sprintBlend, shellTilt, shellHand;
        bool pumpAfter;

        /// How the gun is turned when nothing disturbs it. The laser is zeroed on this.
        public Quaternion RestTurn => Quaternion.Euler(0f, Mathf.Lerp(-2.5f, 0f, Mathf.SmoothStep(0f, 1f, aim)), 0f);

        /// Everything the left hand does while reloading the machine gun.
        HandPose BeltHand(GunModel gun, HandPose l, Vector3 magMove)
        {
            float t = reload;
            HandPose Over(Vector3 at)
            {
                HandPose h = Pose(0.55f, 0.45f, 0.5f);
                gun.LeftHandOnSlide(at, out h.wrist, out h.forward, out h.palm);
                return h;
            }
            HandPose Under(Vector3 at)
            {
                HandPose h = Pose(0.6f, 0.55f, 0.5f);
                gun.LeftHandOnMagazine(at, out h.wrist, out h.forward, out h.palm);
                return h;
            }
            Vector3 latch = gun.cover.TransformPoint(new Vector3(-0.012f, 0.020f, -0.235f));
            Vector3 feed = gun.transform.TransformPoint(new Vector3(-0.045f, 0.075f, 0.09f));
            Vector3 box = gun.transform.TransformPoint(MagPoint(gun) + magMove);
            Vector3 beltTop = gun.transform.TransformPoint(new Vector3(-0.055f, -0.01f, 0.10f));
            l = HandPose.Lerp(l, Over(latch), Bell(t, 0.04f, 0.10f, 0.17f, 0.20f));
            l = HandPose.Lerp(l, Over(feed + gun.transform.TransformDirection(new Vector3(-0.16f * Seg(t, 0.235f, 0.27f), -0.03f, 0f))), Bell(t, 0.185f, 0.22f, 0.262f, 0.29f));
            l = HandPose.Lerp(l, Under(box), Bell(t, 0.28f, 0.325f, 0.585f, 0.62f));
            l = HandPose.Lerp(l, Over(Vector3.Lerp(beltTop, feed, Seg(t, 0.645f, 0.70f))), Bell(t, 0.605f, 0.64f, 0.71f, 0.74f));
            l = HandPose.Lerp(l, Over(latch), Bell(t, 0.725f, 0.757f, 0.80f, 0.83f));
            l = HandPose.Lerp(l, Over(gun.slide.TransformPoint(new Vector3(0.03f, 0.012f, -0.01f))), Bell(t, 0.82f, 0.855f, 0.90f, 0.935f));
            return l;
        }

        /// Where the fresh magazine is during the reload, relative to where it ends up. In gun space: with the gun rolled over, -y is to your right.
        static void FreshPath(float t, out Vector3 off, out float tip)
        {
            Vector3 low = new Vector3(-0.20f, -0.34f, -0.16f), ready = new Vector3(-0.02f, -0.135f, -0.105f), through = new Vector3(0f, -0.125f, 0.035f), clear = new Vector3(0.01f, -0.185f, 0.055f), hook = new Vector3(0f, -0.030f, 0.012f);
            off = Vector3.Lerp(low, ready, Seg(t, 0.17f, 0.31f));
            off = Vector3.Lerp(off, through, Seg(t, 0.325f, 0.36f));
            off = Vector3.Lerp(off, clear, Seg(t, 0.365f, 0.44f));
            off = Vector3.Lerp(off, hook, Seg(t, 0.44f, 0.535f));
            off = Vector3.Lerp(off, Vector3.zero, Seg(t, 0.545f, 0.595f));
            tip = Mathf.Lerp(30f, 18f, Seg(t, 0.17f, 0.31f));
            tip = Mathf.Lerp(tip, -8f, Seg(t, 0.325f, 0.36f));
            tip = Mathf.Lerp(tip, -27f, Seg(t, 0.38f, 0.50f));
            tip = Mathf.Lerp(tip, 0f, Seg(t, 0.545f, 0.595f));
        }

        /// Left forearm out, knife in the right hand; then the bandage goes round.
        void SurgeryPose(Transform view, ref HandPose r, ref HandPose l, float show, float dt)
        {
            float t = surgery, pain = Bell(t, 0.16f, 0.20f, 0.46f, 0.55f), shiver = pain * 0.0022f;
            Vector3 shake = new Vector3(Mathf.PerlinNoise(Time.time * 19f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 21f) - 0.5f, 0f) * shiver * 2f;
            Vector3 wrist = view.TransformPoint(new Vector3(-0.030f, -0.075f, 0.44f) + shake), elbow = view.TransformPoint(new Vector3(-0.185f, -0.215f, 0.19f));
            Vector3 along = (wrist - elbow).normalized, skin = Vector3.ProjectOnPlane(view.up * 0.80f - view.forward * 0.45f + view.right * 0.30f, along).normalized;
            var arm = Pose(Mathf.Lerp(0.30f, 0.98f, pain), Mathf.Lerp(0.28f, 0.95f, pain), 0.5f);
            arm.wrist = wrist;
            arm.forward = (along + skin * 0.08f).normalized;
            arm.palm = skin;
            l = HandPose.Lerp(l, arm, show);

            Vector3 site = WoundPoint(out Vector3 n);
            Vector3 across = Vector3.Cross(along, n).normalized;

            // Knife: in, dig around, lever the bullet out, away.
            bool cutting = t > 0.03f && t < 0.62f;
            surgeryKnife.gameObject.SetActive(cutting);
            if (cutting)
            {
                float dig = Bell(t, 0.185f, 0.215f, 0.43f, 0.47f), lever = Bell(t, 0.435f, 0.465f, 0.50f, 0.53f);
                float gap = Mathf.Lerp(0.16f, 0.018f, Seg(t, 0.06f, 0.15f));
                gap = Mathf.Lerp(gap, -0.013f, Seg(t, 0.165f, 0.185f));
                gap = Mathf.Lerp(gap, 0.030f, Seg(t, 0.455f, 0.49f));
                gap = Mathf.Lerp(gap, 0.22f, Seg(t, 0.54f, 0.61f));
                Vector3 into = (-n * 0.80f - view.right * 0.50f + along * (0.10f - 0.35f * lever) + view.forward * 0.12f).normalized;
                Vector3 tip = site - into * gap + (along * Mathf.Sin(t * 118f) + across * Mathf.Cos(t * 87f)) * (0.0032f * dig);
                Vector3 handle = tip - into * 0.243f;
                Vector3 f = Vector3.ProjectOnPlane(view.forward * 0.75f + view.up * 0.55f - view.right * 0.15f, into).normalized;
                surgeryKnife.SetPositionAndRotation(handle, Quaternion.LookRotation(into, f));
                Vector3 palm = Vector3.Cross(f, into);
                var h = Pose(0.92f, 0.85f, 0.75f);
                h.forward = f;
                h.palm = palm;
                h.wrist = handle - f * 0.088f - palm * 0.030f;
                r = HandPose.Lerp(r, h, show * (1f - Seg(t, 0.57f, 0.62f)));

                // The bullet sits on the tip, then drops.
                if (t > 0.455f && t < 0.505f) { slugAt = tip + n * 0.004f; slugSpeed = view.right * 0.25f + Vector3.up * 0.35f; }
            }
            bool bullet = t > 0.455f && t < 0.60f;
            slug.gameObject.SetActive(bullet);
            if (bullet)
            {
                if (t >= 0.505f) { slugSpeed += Vector3.down * (9.8f * dt); slugAt += slugSpeed * dt; }
                slug.SetPositionAndRotation(slugAt, Quaternion.LookRotation(across, n) * Quaternion.Euler(t >= 0.505f ? t * 9000f : 0f, 0f, 0f));
            }

            // Bandage: the roll travels round the arm.
            bool wrapping = t > 0.60f && t < 0.955f;
            bandageRoll.gameObject.SetActive(wrapping && t < 0.94f);
            if (wrapping)
            {
                float go = Mathf.InverseLerp(0.655f, 0.885f, t), turn = go * 3f * 360f + 25f;
                Vector3 centre = site - n * 0.029f + along * Mathf.Lerp(0.022f, -0.026f, go);
                Vector3 around = Quaternion.AngleAxis(-turn, along) * n;
                float tight = Bell(t, 0.89f, 0.905f, 0.915f, 0.935f);
                Vector3 at = centre + around * (0.058f + 0.03f * tight);
                Vector3 far = view.TransformPoint(new Vector3(0.16f, -0.26f, 0.32f));
                at = Vector3.Lerp(far, at, Seg(t, 0.605f, 0.655f) * (1f - Seg(t, 0.925f, 0.955f)));
                bandageRoll.SetPositionAndRotation(at, Quaternion.LookRotation(along, around) * Quaternion.Euler(0f, 0f, turn * 1.6f));
                Vector3 f = Vector3.ProjectOnPlane(-view.right * 0.85f + view.forward * 0.45f + view.up * 0.2f, along).normalized;
                f = Vector3.Slerp(f, (f + along * 0.25f).normalized, 1f);
                Vector3 palm = Vector3.ProjectOnPlane(-Vector3.Slerp(around, view.up, 0.55f), f).normalized;
                var h = Pose(0.52f, 0.46f, 0.50f);
                h.forward = f;
                h.palm = palm;
                h.wrist = at - f * 0.112f - palm * 0.050f;
                r = HandPose.Lerp(r, h, show * Seg(t, 0.60f, 0.64f) * (1f - Seg(t, 0.94f, 0.99f)));
            }
        }

        /// Left forearm across the view, needle in from the right, plunger down.
        void InjectPose(Transform view, ref HandPose r, ref HandPose l, float show)
        {
            float t = inject;
            Vector3 wrist = view.TransformPoint(new Vector3(-0.045f, -0.085f, 0.45f)), elbow = view.TransformPoint(new Vector3(-0.17f, -0.235f, 0.17f));
            Vector3 along = (wrist - elbow).normalized, skin = Vector3.ProjectOnPlane(view.up * 0.75f - view.forward * 0.35f + view.right * 0.45f, along).normalized;
            var arm = Pose(0.55f, 0.5f, 0.4f);
            arm.curl = Mathf.Lerp(0.25f, 0.9f, Bell(t, 0.24f, 0.34f, 0.62f, 0.74f)); // fist while it goes in
            arm.index = arm.curl;
            arm.wrist = wrist;
            arm.forward = (along + skin * 0.10f).normalized;
            arm.palm = skin;
            l = HandPose.Lerp(l, arm, show);

            Vector3 site = wrist - along * 0.088f + skin * 0.030f;
            Vector3 needle = (-skin * 0.62f - view.right * 0.72f + along * 0.12f).normalized;
            float gap = Mathf.Lerp(0.15f, 0.035f, Seg(t, 0.14f, 0.30f));
            gap = Mathf.Lerp(gap, -0.022f, Seg(t, 0.335f, 0.365f));
            gap = Mathf.Lerp(gap, 0.10f, Seg(t, 0.68f, 0.76f));
            float fling = Seg(t, 0.78f, 0.86f);
            float push = Seg(t, 0.42f, 0.62f);
            syringe.gameObject.SetActive(t > 0.05f && t < 0.86f);
            syringe.SetPositionAndRotation(site - needle * (gap + 0.093f) + (view.right * 0.17f + view.up * 0.07f + view.forward * 0.05f) * fling, Quaternion.LookRotation(needle, view.up));
            plunger.localPosition = plungerRest + Vector3.forward * (0.044f * push);

            // Fingers under the barrel, thumb behind it.
            Vector3 f = Vector3.ProjectOnPlane(view.forward * 0.9f + view.up * 0.35f, needle).normalized;
            Vector3 palm = Vector3.Cross(f, -needle);
            var h = Pose(0.62f, 0.55f, Mathf.Lerp(0.05f, 0.55f, push));
            float open = Seg(t, 0.85f, 0.88f);
            h.curl = Mathf.Lerp(h.curl, 0.05f, open); h.index = Mathf.Lerp(h.index, 0.02f, open); h.thumb = Mathf.Lerp(h.thumb, 0.05f, open);
            h.forward = f;
            h.palm = palm;
            h.wrist = syringe.position - needle * 0.030f - f * 0.080f - palm * 0.030f;
            r = HandPose.Lerp(r, h, show);
        }

        static HandPose Pose(float curl, float index, float thumb) => new HandPose { curl = curl, index = index, thumb = thumb };

        Vector3 MagPoint(GunModel gun) => gun.magazine ? gun.transform.InverseTransformPoint(gun.magazine.position) + new Vector3(0f, gun.pistol ? -0.05f : -0.08f, 0f) - (gun.magazine.localPosition - magRest[index]) : Vector3.zero;

        HandPose ThrowPose(Transform view, float t)
        {
            Vector3 back = new Vector3(-0.22f, 0.06f, 0.12f), front = new Vector3(-0.06f, 0.0f, 0.62f);
            var p = Pose(Mathf.Lerp(0.6f, 0.05f, Seg(t, 0.34f, 0.45f)), 0.4f, 0.3f);
            p.wrist = view.TransformPoint(Vector3.Lerp(back, front, Seg(t, 0.22f, 0.45f)));
            p.forward = view.TransformDirection(Vector3.Slerp(new Vector3(0.1f, 1f, -0.4f), new Vector3(0.2f, -0.1f, 1f), Seg(t, 0.22f, 0.45f))).normalized;
            p.palm = view.TransformDirection(Vector3.Slerp(new Vector3(0.2f, 0.4f, 1f), new Vector3(0.1f, -1f, -0.1f), Seg(t, 0.22f, 0.45f))).normalized;
            return p;
        }

        HandPose WhistlePose(Transform view)
        {
            var p = Pose(0.75f, 0.1f, 0.2f);
            p.wrist = view.TransformPoint(new Vector3(-0.09f, -0.17f, 0.11f));
            p.forward = view.TransformDirection(new Vector3(0.45f, 0.75f, 0.1f)).normalized;
            p.palm = view.TransformDirection(new Vector3(0.3f, 0f, -1f)).normalized;
            return p;
        }
    }
}
