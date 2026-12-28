using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// Everything on the letter keys: takedowns, using things, dragging, throwing, whistling, goggles, binoculars, map.
    public class PlayerInteractor : MonoBehaviour
    {
        public float reach = 2.3f;
        public VisionModes vision;
        public int maxGrenades = 4, maxRocks = 8, maxInjections = 5;

        public string Prompt { get; private set; }
        public float HoldProgress { get; private set; }
        public bool Binoculars { get; private set; }
        float swapAt = -1f;
        /// Nothing may sit in front of the eyes when the binoculars come up.
        void NoGoggles() { nightAt = swapAt = -1f; if (vision.Goggles != Vision.Normal) vision.Toggle(vision.Goggles); }
        float eyesAt = -1f, nightAt = -1f, upAt = -1f;
        int wantGun = -1;
        bool grenadeOut;
        public float BinocularZoom { get; private set; }
        public bool MapOpen { get; private set; }
        public float RangeFinder { get; private set; }
        public int Grenades { get; private set; }
        public int Rocks { get; private set; }
        public int Injections { get; private set; }
        public bool Dragging => dragged;

        const float Widest = 1.6f;
        PlayerController player;
        PlayerWeapons guns;
        PlayerTakedown takedown;
        PlayerClimb climb;
        PlayerMount mount;
        GuardAI dragged, spotted;
        Interactable holding;
        /// Is the button held down on this thing right now?
        public static bool Holding(Interactable what) => who && who.holding == what && who.held > 0f;
        static PlayerInteractor who;
        float held, whistleReady, spotTime, throwAt;
        bool throwGrenade;

        void Awake()
        {
            who = this;
            player = GetComponent<PlayerController>();
            guns = GetComponent<PlayerWeapons>();
            takedown = GetComponent<PlayerTakedown>();
            climb = GetComponent<PlayerClimb>();
            mount = GetComponent<PlayerMount>();
            if (!mount) mount = gameObject.AddComponent<PlayerMount>();
            guns.mount = mount;
            if (!GetComponent<PlayerFocus>()) gameObject.AddComponent<PlayerFocus>();
            if (!GetComponent<PlayerBurn>()) gameObject.AddComponent<PlayerBurn>();
            Prompt = "";
            HoldProgress = held = whistleReady = spotTime = RangeFinder = 0f;
            throwAt = -1f;
            Binoculars = MapOpen = false;
            BinocularZoom = Widest;
            dragged = spotted = null;
            holding = null;
            Grenades = 3;
            Rocks = 6;
            Injections = 2;
            wantGun = -1; upAt = -1f; grenadeOut = false;
            guns.Fumbled = t => { grenadeOut = false; Grenades--; Spawn(player.ChestPosition + transform.forward * 0.35f, transform.forward * 0.6f, t); };
        }

        public int AddInjections(int n)
        {
            int before = Injections;
            Injections = Mathf.Min(maxInjections, Injections + n);
            return Injections - before;
        }

        void Inject()
        {
            if (!guns.HandsFree || Binoculars || MapOpen || dragged) return;
            if (player.Health >= player.maxHealth) { Hud.Message("You are not hurt"); return; }
            if (Injections <= 0)
            {
                // Rougher and slower, and it cannot make you as good as new.
                if (player.Health >= 70f) { Hud.Message("No injections left, and this scratch is not worth the knife"); return; }
                Hud.Message("No injections left. Cutting the bullet out");
                guns.PlaySurgery(Mathf.Min(40f, 75f - player.Health));
                return;
            }
            Injections--;
            guns.PlayInject(50f);
        }

        public void RefillThrowables() { Grenades = maxGrenades; Rocks = maxRocks; }

        void Update()
        {
            Prompt = "";
            HoldProgress = 0f;
            if (upAt > 0f && (!MissionManager.Playing || CctvComputer.Current || takedown.Active || climb.Active)) upAt = -1f;
            if (!MissionManager.Playing || CctvComputer.Current || BombScreen.Open || takedown.Active || climb.Active) eyesAt = nightAt = -1f;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null || BulletCam.On) return;
            if (!MissionManager.Playing || player.Dead)
            {
                if (player.Dead) { player.cam.fieldOfView = guns.baseFov; player.lookMultiplier = 1f; } // never fall down with the scope still at your eye
                MapOpen = Binoculars = false;
                vision.Tick(false);
                return;
            }

            if (CctvComputer.Current)
            {
                Binoculars = MapOpen = false;
                guns.lowered = true;
                vision.Lift();
                return;
            }

            if (BombScreen.Open)
            {
                Binoculars = MapOpen = false;
                guns.lowered = true;
                player.controlsLocked = true;
                vision.Tick(false);
                return;
            }

            if (takedown.Active || climb.Active)
            {
                Binoculars = MapOpen = false;
                guns.lowered = true;
                vision.Tick(false);
                SetFov(guns.baseFov);
                return;
            }

            if (PlayerBurn.Burning)
            {
                // Nothing else matters now, and E is for the flames.
                Binoculars = MapOpen = false;
                vision.Tick(false);
                SetFov(guns.DesiredFov);
                player.weaponCamera.enabled = !guns.Scoped;
                guns.lowered = false;
                player.controlsLocked = false;
                player.speedMultiplier = 1f;
                Prompt = "Hammer  E  to put out the flames!";
                HoldProgress = 1f - PlayerBurn.Flames;
                return;
            }

            if (BunkerTask.Busy || SafeBox.Busy) { Binoculars = MapOpen = false; guns.lowered = SafeBox.Busy; player.controlsLocked = true; vision.Tick(false); SetFov(guns.baseFov); return; }

            if (kb.mKey.wasPressedThisFrame) { eyesAt = -1f; Binoculars = false; MapOpen = !MapOpen; }
            if (kb.bKey.wasPressedThisFrame && !MapOpen && !dragged) 
            {
                // out of the pocket first, then you see through them
                if (Binoculars) { Binoculars = false; guns.Handle(PlayerWeapons.Gadget.BinocularsDown); }
                else if (vision.Goggles != Vision.Normal && !guns.Handling)
                {
                    // the night vision goes up on her cap first, then she reaches for the binoculars
                    NoGoggles();
                    guns.Handle(PlayerWeapons.Gadget.GogglesOff);
                    upAt = Time.time + 0.40f;
                }
                else if (eyesAt < 0f && upAt < 0f && !guns.Handling) { nightAt = swapAt = -1f; eyesAt = Time.time + guns.Handle(PlayerWeapons.Gadget.BinocularsUp); vision.LensThermal = false; }
            }
            if (upAt > 0f && Time.time >= upAt && !guns.Handling) { upAt = -1f; eyesAt = Time.time + guns.Handle(PlayerWeapons.Gadget.BinocularsUp); vision.LensThermal = false; }
            // a weapon key: the binoculars go back into the pouch, then the gun comes up
            if (Binoculars) for (int i = 0; i < guns.weapons.Length; i++) if (kb[Key.Digit1 + i].wasPressedThisFrame && guns.weapons[i].owned) { Binoculars = false; vision.LensThermal = false; guns.Handle(PlayerWeapons.Gadget.BinocularsDown); wantGun = i; }
            if (wantGun >= 0 && !guns.Handling && !Binoculars) { guns.Equip(wantGun); wantGun = -1; }
            if (kb.leftAltKey.wasPressedThisFrame && !MapOpen && !dragged && !Binoculars && guns.HandsFree && !guns.Inspecting && !guns.Stowing && CctvComputer.PhoneOut(player, false)) guns.Stow(() => CctvComputer.PhoneOut(player, true));
            if (eyesAt > 0f && Time.time >= eyesAt) { eyesAt = -1f; Binoculars = true; BinocularZoom = Widest; }
            // T in the binoculars: heat. V: the binoculars go down and the night vision comes on. One or the other, never both.
            // Beside a guard, V knocks him out instead.
            if (Binoculars && kb.tKey.wasPressedThisFrame) { vision.LensThermal = !vision.LensThermal; Sfx.Play2D(vision.LensThermal ? "Goggles" : "GogglesOff", 0.5f); }
            if (kb.vKey.wasPressedThisFrame && !dragged && (Binoculars || !takedown.Find(out _)))
            {
                if (Binoculars) { Binoculars = false; vision.LensThermal = false; guns.Handle(PlayerWeapons.Gadget.BinocularsDown); swapAt = Time.time + 0.38f; }
                else if (vision.Goggles == Vision.Night) { vision.Toggle(Vision.Night); guns.Handle(PlayerWeapons.Gadget.GogglesOff); }
                else if (nightAt < 0f && !guns.Handling) nightAt = Time.time + guns.Handle(PlayerWeapons.Gadget.GogglesOn);
            }
            if (swapAt > 0f && Time.time >= swapAt && !guns.Handling) { swapAt = -1f; if (nightAt < 0f && !Binoculars) nightAt = Time.time + guns.Handle(PlayerWeapons.Gadget.GogglesOn); }
            if (nightAt > 0f && Time.time >= nightAt) { nightAt = -1f; if (vision.Goggles != Vision.Night) vision.Toggle(Vision.Night); }

            guns.lowered = Binoculars || MapOpen || dragged || upAt > 0f || swapAt > 0f || wantGun >= 0 || guns.Stowing;
            player.controlsLocked = MapOpen || BunkerTask.Busy || SafeBox.Busy;
            player.speedMultiplier = dragged ? 0.5f : guns.Operating ? 0.3f : guns.Stowing ? 0.35f : Binoculars ? 0.45f : guns.Aiming ? 0.6f : 1f;

            if (Binoculars)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.1f) BinocularZoom = Mathf.Clamp(BinocularZoom * (s > 0f ? 1.3f : 0.77f), Widest, 16f);
            }
            SetFov(Binoculars ? guns.baseFov / BinocularZoom : guns.DesiredFov);
            player.lookMultiplier = player.cam.fieldOfView / guns.baseFov;
            if (player.weaponCamera) player.weaponCamera.enabled = !guns.Scoped && !Binoculars;
            vision.Tick(Binoculars);
            TickThrow(kb, mouse);

            if (MapOpen) return;
            Range();
            if (Binoculars || guns.Aiming) Spot(Binoculars ? 26f / BinocularZoom : guns.Scoped ? 1.6f : 2.6f);
            else spotted = null;
            if (Binoculars) { Prompt = "Scroll  zoom     T  " + (vision.LensThermal ? "thermal off" : "thermal") + "     Guards you look at stay marked"; return; }

            if (kb.qKey.wasPressedThisFrame && Time.time > whistleReady) Whistle();
            if (kb.leftCtrlKey.wasPressedThisFrame) Inject();
            if (kb.gKey.wasPressedThisFrame) StartThrow(true);
            if (kb.tKey.wasPressedThisFrame) StartThrow(false);

            if (guns.Stowing && !kb.eKey.isPressed) held = 0f;
            if (dragged) { Drag(kb); return; }
            if (guns.HoldShare > 0f) { Prompt = guns.HoldText; HoldProgress = guns.HoldShare; return; }
            if (guns.Aimed) { Prompt = "Release G  throw     Middle mouse  pin back in"; return; }
            // A guard beside you must not stop you from using what is in front of you.
            bool guard = TryTakedown(kb);
            if (takedown.Active) return;
            string both = Prompt;
            bool use = TryUse(kb);
            if (guard && use) Prompt = both + "     " + Prompt;
            if (guard || use) return;
            string way = climb.Offer(false);
            if (way != null)
            {
                Prompt = way;
                if (climb.Can && kb.eKey.wasPressedThisFrame) guns.Stow(() => climb.Offer(true));
                return;
            }
            TryBody(kb);
        }

        void SetFov(float fov) { player.cam.fieldOfView = Mathf.Lerp(player.cam.fieldOfView, fov, 1f - Mathf.Exp(-14f * Time.deltaTime)); }

        // ---------------------------------------------------------------- distractions

        void Whistle()
        {
            whistleReady = Time.time + 2.2f;
            guns.PlayWhistle();
            Sfx.Play2D("Whistle", 0.6f);
            Noise.Emit(transform.position, 17f);
        }

        void StartThrow(bool grenade)
        {
            if (!guns.HandsFree || throwAt > 0f || grenadeOut) return;
            if (grenade ? Grenades <= 0 : Rocks <= 0) { Hud.Message(grenade ? "No grenades left" : "No rocks left"); return; }
            float t = guns.PlayThrow(grenade);
            if (grenade) { grenadeOut = true; return; } // it flies when the hand says so
            throwAt = Time.time + t;
            throwGrenade = false;
        }

        Vector3 ThrowFrom()
        {
            Transform c = player.cam.transform;
            Vector3 from = c.position + c.forward * 0.45f - c.right * 0.12f;
            return Physics.Linecast(c.position, from, Layers.Solid, QueryTriggerInteraction.Ignore) ? c.position : from;
        }
        Vector3 ThrowSpeed(bool grenade) => player.cam.transform.forward * (grenade ? 15f : 17f) + Vector3.up * 2.6f;

        void TickThrow(Keyboard kb, Mouse mouse)
        {
            if (grenadeOut)
            {
                if (!kb.gKey.isPressed) guns.ReleaseThrow();
                if (mouse.middleButton.wasPressedThisFrame && guns.Uncook()) { grenadeOut = false; Hud.Message("The pin is back in"); }
                else if (guns.Cooking && guns.Cooked >= PlayerWeapons.Fuse)
                {
                    // held too long
                    grenadeOut = false; Grenades--; guns.StopThrow();
                    Explosion.At(player.ChestPosition + transform.forward * 0.3f, 7.5f, 260f);
                    return;
                }
                else if (guns.LetGo)
                {
                    grenadeOut = false; Grenades--;
                    Spawn(ThrowFrom(), ThrowSpeed(true), guns.Cooked);
                    Sfx.Play2D("Throw", 0.5f);
                }
                else if (!guns.Cooking && guns.HandsFree) grenadeOut = false; // something came in between
                GrenadeArc.Show(guns.Aimed, ThrowFrom(), ThrowSpeed(true), 7.5f, player.cam);
            }
            else GrenadeArc.Hide();
            if (throwAt < 0f || Time.time < throwAt) return;
            throwAt = -1f;
            Rocks--;
            var go = Instantiate(Fx.Lib.rockPrefab, ThrowFrom(), Random.rotation);
            var body = go.GetComponent<Rigidbody>();
            body.linearVelocity = ThrowSpeed(false);
            body.angularVelocity = Random.insideUnitSphere * 12f;
            Sfx.Play2D("Throw", 0.5f);
        }

        void Spawn(Vector3 at, Vector3 speed, float ticked)
        {
            var go = Instantiate(Fx.Lib.grenadePrefab, at, Random.rotation);
            var body = go.GetComponent<Rigidbody>();
            body.linearVelocity = speed;
            body.angularVelocity = Random.insideUnitSphere * 12f;
            go.GetComponent<Throwable>().Ticking(ticked);
        }

        // ---------------------------------------------------------------- spotting

        void Range()
        {
            Transform c = player.cam.transform;
            RangeFinder = Physics.Raycast(c.position, c.forward, out RaycastHit hit, 900f, Layers.PlayerShot, QueryTriggerInteraction.Ignore) ? hit.distance : 0f;
        }

        /// Marks a guard after looking straight at him for a moment.
        void Spot(float cone)
        {
            Transform c = player.cam.transform;
            SpotGuns(cone);
            GuardAI best = null;
            float bestAngle = Mathf.Max(cone, 0.8f);
            foreach (var g in GuardAI.All)
            {
                if (g.IsOut || g.Tagged) continue;
                float angle = Vector3.Angle(c.forward, g.BodyPosition - c.position);
                float close = Mathf.Atan2(0.6f, Vector3.Distance(g.BodyPosition, c.position)) * Mathf.Rad2Deg;
                if (angle > Mathf.Max(bestAngle, close)) continue;
                if (Physics.Linecast(c.position, g.HeadPosition, Layers.World, QueryTriggerInteraction.Ignore) &&
                    Physics.Linecast(c.position, g.BodyPosition, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                best = g;
                bestAngle = angle;
            }
            if (best != spotted) { spotted = best; spotTime = 0f; }
            if (!best) return;
            spotTime += Time.deltaTime;
            if (spotTime > 0.18f) { best.Tag(); spotted = null; }
        }

        SentryGun spottedGun;
        float gunTime;

        /// The same for a sentry gun.
        void SpotGuns(float cone)
        {
            Transform c = player.cam.transform;
            SentryGun best = null;
            foreach (var s in SentryGun.All)
            {
                if (s.Broken || s.Tagged) continue;
                Vector3 to = s.tilt.position - c.position;
                if (Vector3.Angle(c.forward, to) > Mathf.Max(cone, Mathf.Atan2(0.6f, to.magnitude) * Mathf.Rad2Deg)) continue;
                if (Physics.Linecast(c.position, s.tilt.position, out RaycastHit hit, Layers.World, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(s.transform)) continue;
                best = s;
            }
            if (best != spottedGun) { spottedGun = best; gunTime = 0f; }
            if (!best) return;
            gunTime += Time.deltaTime;
            if (gunTime > 0.18f) { best.Tag(); spottedGun = null; }
        }

        // ---------------------------------------------------------------- hands-on

        bool TryTakedown(Keyboard kb)
        {
            GuardAI g = takedown.Find(out bool behind);
            if (!g) return false;
            bool ground = g.State == GuardState.Downed;
            if (g.HandsUp)
            {
                Prompt = "E  Tie his hands     " + (takedown.HasKnife ? "F  Kill him     " : "") + "V  Knock out";
                if (kb.eKey.wasPressedThisFrame) { guns.Stow(() => { if (g && g.HandsUp && !takedown.Active) takedown.Tie(g); }); return true; }
                if (kb.fKey.wasPressedThisFrame && takedown.HasKnife) takedown.Begin(g, true, behind);
                else if (kb.vKey.wasPressedThisFrame) takedown.Begin(g, false, behind);
                return true;
            }
            Prompt = !takedown.HasKnife ? "V  Knock out     (your knife is gone)" : g.State == GuardState.Sleep ? "F  Slit his throat     V  Knock out" : ground ? "F  End his suffering     V  Knock out" : "F  Knife     V  Knock out";
            if (kb.fKey.wasPressedThisFrame) { if (takedown.HasKnife) takedown.Begin(g, true, behind); else { Sfx.Play2D("Wrong", 0.4f); Hud.Message("No knife. Find the one he threw away"); } }
            else if (kb.vKey.wasPressedThisFrame) takedown.Begin(g, false, behind);
            return true;
        }

        bool TryUse(Keyboard kb)
        {
            Interactable best = null;
            float bestScore = 0.72f;
            Transform c = player.cam.transform;
            foreach (var i in Interactable.All)
            {
                if (!i.Available) continue;
                Vector3 to = i.transform.position - c.position;
                if (to.magnitude > reach + 0.4f) continue;
                bool knife = i is ThrownKnife; // small, and it can lie anywhere
                float score = Vector3.Dot(c.forward, to.normalized) + (knife ? 0.3f : 0f);
                if (score <= bestScore) continue;
                if (!knife && Physics.Linecast(c.position, i.transform.position, out RaycastHit hit, Layers.Solid, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(i.transform)
                    && Vector3.Distance(hit.point, i.transform.position) > 0.5f && !OnlyAir(c.position, i.transform.position)) continue;
                best = i;
                bestScore = score;
            }

            if (best != holding) { holding = best; held = 0f; }
            if (!best) return false;

            Prompt = (best.holdTime > 0f ? "Hold E  " : "E  ") + best.prompt;
            if (best.holdTime <= 0f)
            {
                if (kb.eKey.wasPressedThisFrame) { var it = best;
                    // a computer has its own scene: the gun goes down and that is all
                    bool screen = it is CctvComputer || it is ObjectiveInteractable || it is BunkerTask || it is SafeBox { Open: false };
                    bool take = it is SupplyPickup s0 && s0.kind != SupplyPickup.Kind.SupplyBox || it is ThrownKnife || it is SafeBox { Open: true };
                    Transform thing = it is SafeBox safe ? safe.key : it.transform;
                    if (take) Bow(thing.position);
                    guns.Stow(() =>
                    {
                        player.EyeHome();
                        if (!it || !it.isActiveAndEnabled || !it.Available) return;
                        if (take) guns.Carry(thing);
                        it.Use(player);
                    }, screen ? null : thing, take ? PlayerWeapons.Touch.Take : it is AlarmButton ? PlayerWeapons.Touch.Press : PlayerWeapons.Touch.Handle);
                }
                return true;
            }
            held = kb.eKey.isPressed ? held + Time.deltaTime : 0f;
            if (kb.eKey.isPressed) guns.KeepAway(best.transform, best is AlarmButton ? PlayerWeapons.Touch.Press : PlayerWeapons.Touch.Handle);
            HoldProgress = Mathf.Clamp01(held / best.holdTime);
            if (held >= best.holdTime) { held = 0f; best.Use(player); }
            return true;
        }

        /// Tables have a simple box around them that is higher than the top. What lies there is still in plain sight.
        static bool OnlyAir(Vector3 eye, Vector3 at)
        {
            Vector3 to = at + Vector3.up * 0.06f - eye;
            return !Surface.Ray(eye, to, Mathf.Max(0.05f, to.magnitude - 0.06f), out _, out _, out _);
        }

        bool TryBody(Keyboard kb)
        {
            GuardAI best = null;
            float bestDist = 2.2f;
            foreach (var g in GuardAI.All)
            {
                if (!g.IsOut) continue;
                float d = Vector3.Distance(g.BodyPosition, transform.position + Vector3.up * 0.4f);
                if (d < bestDist) { best = g; bestDist = d; }
            }
            if (!best) return false;

            int weapon = GunOf(best.type);
            Prompt = (best.ammo > 0 ? "E  Take " + (guns.weapons[weapon].owned ? "ammo" : guns.weapons[weapon].name.ToLower()) + "     " : "") + "X  Drag body";
            if (best.ammo > 0 && kb.eKey.wasPressedThisFrame) guns.Stow(() => { if (best && best.ammo > 0) Strip(best, weapon); }, best.body.Chest, PlayerWeapons.Touch.Take);
            if (kb.xKey.wasPressedThisFrame) { dragged = best; XTaken = Time.frameCount; }
            return true;
        }

        /// She bends a little towards what she takes.
        void Bow(Vector3 at)
        {
            Vector3 from = player.cam.transform.position, to = at - from;
            player.EyeAt(from + Vector3.ClampMagnitude(to, Mathf.Clamp(to.magnitude - 0.45f, 0f, 0.55f)));
        }

        void Strip(GuardAI best, int weapon)
        {
            {
                bool isNew = guns.Give(weapon);
                guns.AddAmmo(weapon, best.ammo);
                guns.AddAmmo(0, 6);
                Hud.Message(isNew ? "Picked up: " + guns.weapons[weapon].name : "+" + best.ammo + " " + guns.weapons[weapon].name + " rounds");
                best.ammo = 0;
                // What you carry cannot lie on the ground as well. A gun you already own stays: you only took the rounds.
                if (isNew && best.body.Dropped) { Destroy(best.body.Dropped.gameObject); }
                Sfx.Play2D("Pickup", 0.5f);
            }
        }

        static int GunOf(GuardType t)
        {
            switch (t)
            {
                case GuardType.Shotgunner: return 3;
                case GuardType.Heavy: return 4;
                case GuardType.Sniper: return 1;
                case GuardType.Officer: return 0;
                case GuardType.Signaller: return 5;
                default: return 2;
            }
        }

        /// The frame in which X was for a body, not for the laser.
        public static int XTaken { get; private set; } = -1;

        void Drag(Keyboard kb)
        {
            Prompt = "X  Drop body";
            Vector3 hands = transform.position + transform.forward * 0.95f + Vector3.up * 0.45f;
            dragged.body.DragTo(hands);
            if (kb.xKey.wasPressedThisFrame) XTaken = Time.frameCount;
            if (kb.xKey.wasPressedThisFrame || Vector3.Distance(dragged.BodyPosition, transform.position) > 3.5f) dragged = null;
        }
    }
}
