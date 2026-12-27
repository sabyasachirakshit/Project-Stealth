#if UNITY_EDITOR || STEALTH_TEST
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// The steps for the list of 27 December, evening.
    public partial class SelfTest
    {
        IEnumerator Evening(string s)
        {
            switch (s)
            {
                case "aims": return AimTest();
                case "lookdown": return LookDown();
                case "leaves": return Leaves();
                case "down": return StraightDown();
                case "silencers": return Silencers();
                case "looks": return LookTest();
                case "aimreload": return AimReloads();
                case "wallgun": return WallGun();
                case "cook": return Cook();
                case "bulletcam": return BulletCamTest();
                case "fate": return Fate();
                case "killcam": return KillCam();
                case "stow": return StowTest();
                case "kabir": return KabirScene();
                case "wreck": return WreckTest();
                case "towerlamp": return TowerLamp();
                case "resume": return ResumeHack();
                case "phone": return PhoneTest();
                case "slides": return Slides(false);
                case "cutfence": return Slides(true);
                case "corner": return Corner();
                case "bino2": return Bino2();
                case "capshow": return CapShow();
            }
            return null;
        }

        void Calm() { foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; foreach (var x in SentryGun.All.ToArray()) x.enabled = false; foreach (var x in FindObjectsByType<SecurityCamera>()) x.enabled = false; }
        void Clock(float hour) { DayCycle.Instance.shift += hour - DayCycle.Instance.Hour; }
        void Keys(params Key[] keys) => InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));

        IEnumerator AimTest()
        {
            Calm(); Clock(10f); bool was = GameSettings.Laser; GameSettings.Laser = true; Put(new Vector3(27f, 0f, 0f), new Vector3(0f, 1.5f, 0f)); foreach (var w in guns.weapons) w.owned = true;
            for (int i = 0; i < guns.weapons.Length; i++) { guns.Equip(i); yield return W(2f); yield return Shot("aim" + i + "h"); Buttons(false, true); yield return W(1f); yield return Shot("aim" + i + "a"); Buttons(false, false); yield return W(0.5f); }
            GameSettings.Laser = was;
        }

        IEnumerator LookDown()
        {
            Calm(); Clock(10f); foreach (var w in guns.weapons) w.owned = true;
            foreach (int i in new[] { 0, 2, 1 })
            {
                guns.Equip(i); Put(new Vector3(40f, 0f, 0f), new Vector3(38.9f, 0f, 0f)); yield return W(2f); yield return Shot("ld" + i + "_stand"); p.SetCrouch(true); yield return W(0.8f); yield return Shot("ld" + i + "_crouch"); p.SetCrouch(false); yield return W(0.8f);
                Keys(Key.W, Key.LeftShift); yield return null; yield return null; Keys(Key.W); yield return W(0.7f); yield return Shot("ld" + i + "_run0"); yield return W(0.12f); yield return Shot("ld" + i + "_run1"); yield return W(0.12f); yield return Shot("ld" + i + "_run2"); log.AppendLine("sprinting " + p.Sprinting + " " + p.PlanarSpeed); Keys(); yield return W(0.5f);
            }
        }

        IEnumerator StraightDown()
        {
            Calm(); Clock(10f); foreach (var w in guns.weapons) w.owned = true; guns.Equip(2); Put(new Vector3(40f, 0f, 0f), new Vector3(20f, 1.6f, 0f)); yield return W(2f);
            foreach (float a in new[] { 60f, 75f, 85f }) { p.Face(270f, a); yield return W(0.5f); yield return Shot("dn_s" + a); }
            p.SetCrouch(true); yield return W(0.8f); p.Face(270f, 80f); yield return W(0.2f); yield return Shot("dn_c"); p.SetCrouch(false); yield return W(0.8f);
            foreach (int i in new[] { 2, 0, 3 }) { guns.Equip(i); p.Face(270f, 60f); yield return W(1.8f); Keys(Key.W, Key.LeftShift); yield return null; yield return null; Keys(Key.W); yield return W(0.8f); p.Face(270f, 0f); yield return W(0.2f); yield return Shot("dn_r" + i + "_0"); p.Face(270f, 62f); yield return W(0.25f); yield return Shot("dn_r" + i + "_60"); p.Face(270f, 80f); yield return W(0.25f); yield return Shot("dn_r" + i + "_80"); Keys(); yield return W(0.4f); Put(new Vector3(40f, 0f, 0f), new Vector3(20f, 1.6f, 0f)); }
        }

        IEnumerator Silencers()
        {
            Calm(); Clock(10f); foreach (var w in guns.weapons) { w.owned = true; } Put(new Vector3(40f, 0f, 0f), new Vector3(20f, 1.6f, 0f)); yield return W(0.5f);
            for (int i = 0; i < guns.weapons.Length; i++)
            {
                guns.Equip(i); yield return W(2f); bool was = guns.Current.silenced; Keys(Key.F); float t0 = Time.time; int n = 0;
                while (Time.time - t0 < 3.9f) { float at = Time.time - t0; if (at > 0.45f + n * 0.42f && n < 7) { yield return Shot("si" + i + "_" + n); n++; } else yield return null; }
                Keys(); yield return W(0.6f); yield return Shot("si" + i + "_7"); var w = guns.Current; log.AppendLine(w.name + ": silencer " + was + " -> " + w.silenced + ", damage " + w.Damage.ToString("0.0") + ", noise " + w.NoiseNow + ", sound " + w.SoundNow + ", muzzle " + w.model.muzzle.localPosition.z.ToString("0.000") + ", clip " + (Resources.Load<AudioClip>("Sounds/" + w.SoundNow) != null));
            }
            // let go too early: nothing changes
            bool s0 = guns.Current.silenced; Keys(Key.F); yield return W(1.4f); Keys(); yield return W(2f); log.AppendLine("let go early: unchanged " + (guns.Current.silenced == s0) + ", hands free " + guns.HandsFree);
            // one shot in the head, every gun, both ways, the toughest man
            GuardAI.Blind = true; int k = 0;
            foreach (var w in guns.weapons) foreach (bool quiet in new[] { false, true })
            {
                var g = GuardAI.All.Where(x => x.Active && !x.seated && x.type == GuardType.Heavy).Skip(k % 3).FirstOrDefault(); if (!g) g = GuardAI.All.First(x => x.Active && !x.seated); k++;
                w.silenced = quiet; float h = g.maxHealth; g.TakeHit(w.Damage, BodyPart.Head, Vector3.forward, g.HeadPosition, w.pierce); log.AppendLine("   head shot " + w.name + (quiet ? " quiet " : " loud ") + g.type + " " + h + " hp: dead " + g.IsOut); yield return null;
            }
        }

        IEnumerator LookTest()
        {
            Calm(); Clock(10f); foreach (var w in guns.weapons) w.owned = true; Put(new Vector3(40f, 0f, 0f), new Vector3(20f, 1.6f, 0f)); yield return W(0.5f);
            for (int i = 0; i < guns.weapons.Length; i++)
            {
                guns.Equip(i); yield return W(2f); Keys(Key.R); yield return W(1.5f); if (i == 0) yield return Shot("lk_hold"); yield return W(1.65f); Keys(); log.AppendLine(guns.Current.name + " inspecting " + guns.Inspecting); float t0 = Time.time; int n = 0; float len = new[] { 6.0f, 7.4f, 7.2f, 6.6f, 8.0f, 6.2f }[i];
                while (Time.time - t0 < len) { if (Time.time - t0 > len * (0.06f + n * 0.1f) && n < 10) { yield return Shot("lk" + i + "_" + n); n++; } else yield return null; }
                yield return W(0.4f);
            }
            guns.Equip(0); yield return W(1.6f); guns.Current.magazine = 4; Keys(Key.R); yield return W(0.15f); Keys(); yield return W(0.4f); log.AppendLine("tap R reloads " + guns.Reloading);
        }

        IEnumerator AimReloads()
        {
            Calm(); Clock(10f); foreach (var w in guns.weapons) w.owned = true; Put(new Vector3(40f, 0f, 0f), new Vector3(20f, 1.6f, 0f)); yield return W(0.5f);
            for (int i = 0; i < guns.weapons.Length; i++)
            {
                guns.Equip(i); yield return W(2f); Buttons(false, true); yield return W(1f); yield return Shot("ar" + i + "_a"); guns.Current.magazine = i == 3 ? 4 : 0; guns.Current.reserve = 60; Keys(Key.R); yield return null; yield return null; Keys(); yield return null; yield return null;
                float len = guns.Current.reloadStyle == ReloadStyle.Shells ? 2.1f : guns.Current.reloadTime, t0 = Time.time; int n = 0; while (Time.time - t0 < len) { if (Time.time - t0 > len * (0.12f + n * 0.17f) && n < 5) { yield return Shot("ar" + i + "_" + n); n++; } else yield return null; }
                yield return W(0.5f); log.AppendLine(guns.Current.name + " still aiming " + guns.Aiming + " " + guns.AimShare.ToString("0.00") + ", magazine " + guns.Current.magazine); Buttons(false, false); yield return W(0.6f);
            }
        }

        IEnumerator WallGun()
        {
            Calm(); Clock(10f); foreach (var w in guns.weapons) w.owned = true;
            Vector3 c = new Vector3(68f, 0f, 50f); Physics.Raycast(new Vector3(82f, 1.4f, 50f), Vector3.left, out var hit, 20f, Layers.World); Vector3 n = hit.normal, wall = hit.point; log.AppendLine("wall " + wall + " " + n);
            for (int i = 0; i < guns.weapons.Length; i++)
            {
                guns.Equip(i); Vector3 at = wall + n * 2.6f; at.y = 0f; Put(at, wall); yield return W(1.8f); yield return Shot("wg" + i + "_far"); at = wall + n * 0.55f; at.y = 0f; Put(at, wall); yield return W(0.7f); yield return Shot("wg" + i + "_near"); float up = guns.WallShare; Buttons(false, true); yield return W(0.8f); if (i == 2) yield return Shot("wg" + i + "_aim"); Buttons(false, false); log.AppendLine(guns.Current.name + " raised " + up.ToString("0.00") + ", while aiming " + guns.WallShare.ToString("0.00")); yield return W(0.4f);
            }
        }

        IEnumerator Cook()
        {
            Calm(); Clock(10f); Vector3 at = new Vector3(20f, 0f, 0f); var g = Man(); Wake(g, at + new Vector3(-16f, 0f, 2f), 90f); g.paused = true; Put(new Vector3(27f, 0f, 0f), new Vector3(8f, 2.6f, 0f)); yield return W(1f);
            // the pin goes back in
            int have = hands.Grenades; Keys(Key.G); yield return W(1.6f); yield return Shot("ck0"); log.AppendLine("cooking " + guns.Aimed + " " + guns.Cooked.ToString("0.0") + " s, path " + GrenadeArc.Shown + ", marked " + GrenadeArc.Marked + ", landing " + GrenadeArc.Landing);
            InputSystem.QueueStateEvent(Mouse.current, new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Middle)); yield return null; yield return null; Buttons(false, false); yield return W(0.15f); yield return Shot("ck1_back"); yield return W(0.8f); log.AppendLine("pin back: grenades " + hands.Grenades + " of " + have + ", path " + GrenadeArc.Shown + ", hands free " + guns.HandsFree); Keys(); yield return W(0.3f);
            // cooked for four ticks, then thrown: does it land in the circle?
            foreach (float pitch in new[] { 2.6f, 6f, 0.6f })
            {
                Put(new Vector3(27f, 0f, 0f), new Vector3(8f, pitch, 0f)); yield return W(0.5f); Keys(Key.G); yield return W(2.2f); Vector3 mark = GrenadeArc.Landing; yield return Shot("ck2_" + pitch); Keys(); float t0 = Time.time; Throwable th = null; while (!th && Time.time - t0 < 1.5f) { th = FindObjectsByType<Throwable>().FirstOrDefault(x => x.explosive); yield return null; }
                float left = 0f; Vector3 last = Vector3.zero; if (th) { t0 = Time.time; yield return W(0.5f); yield return Shot("ck3_" + pitch); while (th) { last = th.transform.position; yield return null; } left = Time.time - t0; }
                log.AppendLine("thrown after 2.2 s: flew " + left.ToString("0.0") + " s, blew up " + Vector3.Distance(last, mark).ToString("0.0") + " m from the mark"); yield return W(1.2f); hands.RefillThrowables();
            }
            // beside barrels and crates
            { var b = FindObjectsByType<ExplosiveBarrel>().OrderBy(x => Vector3.Distance(x.transform.position, new Vector3(20f, 0f, 0f))).First().transform.position; Vector3 q = b + new Vector3(0f, 0f, -11f); foreach (float a in new[] { 0f, 60f, 120f, 180f, 240f, 300f }) { Vector3 c = b + Quaternion.Euler(0f, a, 0f) * Vector3.forward * 11f; Ground(ref c); if (!Physics.CheckCapsule(c + Vector3.up * 0.5f, c + Vector3.up * 1.6f, 0.4f, Layers.Solid) && !Physics.Linecast(c + Vector3.up * 1.6f, b + Vector3.up * 1.1f, Layers.World)) { q = c; break; } } Put(q, b + Vector3.up * 1.2f); yield return W(0.5f); Keys(Key.G); yield return W(1.4f); yield return Shot("ck6"); log.AppendLine("at the barrels: marked " + GrenadeArc.Marked); InputSystem.QueueStateEvent(Mouse.current, new UnityEngine.InputSystem.LowLevel.MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Middle)); yield return null; yield return null; Buttons(false, false); Keys(); yield return W(1f); }
            // held too long
            Put(new Vector3(27f, 0f, 6f), new Vector3(8f, 1.6f, 6f)); float hit0 = MissionManager.Absorbed; have = hands.Grenades; yield return W(0.3f); Keys(Key.G); yield return W(4.3f); yield return Shot("ck4"); yield return W(1.4f); Keys(); log.AppendLine("held too long: damage " + (MissionManager.Absorbed - hit0).ToString("0") + ", grenades " + hands.Grenades + " of " + have + ", free " + guns.HandsFree); yield return Shot("ck5");
        }

        IEnumerator BulletCamTest()
        {
            Calm(); Clock(10f); guns.weapons[1].owned = true; guns.Equip(1); var g = Man(); Wake(g, new Vector3(-30f, 0f, 0f), 90f); g.paused = true; g.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = true; Put(new Vector3(27f, 0f, 0f), g.HeadPosition); yield return W(2f);
            Buttons(false, true); yield return W(1.2f); Vector3 to = g.HeadPosition - p.cam.transform.position; p.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg); yield return W(0.1f); Buttons(true, true); float t0 = Time.realtimeSinceStartup; int n = 0;
            while (Time.realtimeSinceStartup - t0 < 4.2f) { if (n < 16 && Time.realtimeSinceStartup - t0 > 0.18f + n * 0.21f) { yield return Shot("bc" + n.ToString("00")); n++; } else yield return null; if (n == 3) log.AppendLine("flying " + BulletCam.On + ", time " + Time.timeScale); }
            Buttons(false, false); yield return W(0.5f); log.AppendLine("hit: dead " + g.IsOut + ", camera back " + p.cam.enabled + ", time " + Time.timeScale + ", step " + Time.fixedDeltaTime + ", marker head " + guns.HitWasHead); yield return Shot("bc_end");
            // a short press must not start it
            var h = Man(); Wake(h, new Vector3(-20f, 0f, 1f), 90f); h.paused = true; yield return W(1.5f); to = h.HeadPosition - p.cam.transform.position; p.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg); Buttons(false, true); yield return W(1.2f); to = h.HeadPosition - p.cam.transform.position; p.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg); yield return null; yield return Click(true); bool on = false; for (int i = 0; i < 30; i++) { on |= BulletCam.On; yield return null; } Buttons(false, false); log.AppendLine("short press: camera " + on + ", dead " + h.IsOut);
        }

        /// Snipes a man who sits and a sniper in his tower, and writes down how they hold themselves until the bullet is there.
        IEnumerator KillCam()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; MissionManager.Invincible = true; Clock(16f); guns.weapons[1].owned = true; guns.Equip(1); yield return W(1.6f);
            var list = GuardAI.All.Where(x => x.Active && x.body.sitting).Take(2).Select(x => (x, "sits")).Concat(GuardAI.All.Where(x => x.Active && x.type == GuardType.Sniper && x.holdPosition).Take(3).Select(x => (x, "tower"))).ToList();
            int k0 = 0;
            foreach (var (g, what) in list)
            {
                if (g.IsOut) continue;
                Vector3 at = Vector3.zero; bool found = false; float r0 = 0f;
                foreach (float r in what == "sits" ? new[] { 26f, 20f, 15f, 11f, 9f } : new[] { 60f, 45f, 32f, 80f, 24f }) { for (int k = 0; k < 90 && !found; k++) { Vector3 q = g.transform.position + Quaternion.Euler(0f, g.transform.eulerAngles.y + (k % 2 == 0 ? 1 : -1) * k * 2f, 0f) * Vector3.forward * r; Ground(ref q); if (q.y < g.transform.position.y + 1f && !Physics.CheckCapsule(q + Vector3.up * 0.5f, q + Vector3.up * 1.5f, 0.35f, Layers.Solid) && Surface.Shot(q + Vector3.up * 1.62f, (g.HeadPosition - q - Vector3.up * 1.62f).normalized, 200f, Layers.PlayerShot, out RaycastHit look) && look.collider.GetComponentInParent<GuardAI>() == g) { at = q; found = true; r0 = r; } } if (found) break; }
                log.AppendLine("--- " + what + " " + g.name + " " + g.State + ", place " + found + " " + r0 + " m"); if (!found) continue;
                Put(at, g.HeadPosition); g.paused = false; Buttons(false, true); yield return W(1.5f);
                for (int i = 0; i < 3; i++) { Vector3 to = g.HeadPosition - p.cam.transform.position; p.Face(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg); yield return null; }
                void Say(string when) { Vector3 h = g.HeadPosition; Transform gun = g.body.gun ? g.body.gun.transform : null; log.AppendLine("  " + when + ": " + g.State + " sitting " + g.body.sitting + " head height " + (h.y - g.transform.position.y).ToString("0.00") + " gun up " + (gun ? (Mathf.Asin(gun.forward.y) * Mathf.Rad2Deg).ToString("0") : "-") + " gun side " + (gun ? Vector3.SignedAngle(g.transform.forward, Vector3.ProjectOnPlane(gun.forward, Vector3.up), Vector3.up).ToString("0") : "-") + " nod " + (Mathf.Asin(Mathf.Clamp((g.body.Head.rotation * Quaternion.Inverse(g.transform.rotation) * g.transform.forward).y, -1f, 1f)) * Mathf.Rad2Deg).ToString("0") + " out " + g.IsOut); }
                Say("before"); Buttons(true, true); float t0 = Time.realtimeSinceStartup; int n = 0;
                while (Time.realtimeSinceStartup - t0 < 4.0f) { float now = Time.realtimeSinceStartup - t0; if (n < 12 && now > 0.2f + n * 0.3f) { Say(now.ToString("0.00") + (BulletCam.On ? " fly" : "")); yield return Shot("kc" + k0 + "_" + n.ToString("00")); n++; } else yield return null; }
                Buttons(false, false); g.paused = true; k0++; yield return W(2.2f);
            }
        }

        /// Only the second half of the opening: Kabir and the phone.
        IEnumerator KabirScene()
        {
            var m = MissionManager.Instance; m.PlayOpening(); var c = m.opening; yield return new WaitForSecondsRealtime(2f); c.Jump(14); yield return null; float t0 = Time.realtimeSinceStartup, next = 0f; int last = -1, n = 0;
            while (m.State == MissionState.Cutscene && Time.realtimeSinceStartup - t0 < 120f) { if (c.At != last) { last = c.At; next = Time.realtimeSinceStartup + (last == 15 ? 1.3f : 0.7f); n = 0; log.AppendLine("line " + last + " at " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s, " + (1f / Mathf.Max(0.001f, Time.smoothDeltaTime)).ToString("0") + " fps"); } if (Time.realtimeSinceStartup > next && n < 4) { yield return Shot("kb" + last + "_" + n++); next = Time.realtimeSinceStartup + 1.7f; } yield return null; }
            log.AppendLine("finished after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s, state " + m.State + ", your eyes back " + p.cam.enabled); yield return W(0.5f); yield return Shot("kb_back");
            m.PlayOpening(); yield return new WaitForSecondsRealtime(2.2f); yield return Shot("kb_again"); yield return Press(Key.Space); yield return new WaitForSecondsRealtime(1.5f); log.AppendLine("Space skips: state " + m.State);
        }

        IEnumerator Series(string name, int n, float gap) { for (int i = 0; i < n; i++) { yield return Shot(name + i.ToString("00")); yield return W(gap); } }

        /// The gun goes away, she does it, the gun comes back.
        IEnumerator StowTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; Clock(12f); guns.weapons[2].owned = true; guns.Equip(2); yield return W(1.5f); var climb = p.GetComponent<PlayerClimb>();
            var door = Interactable.All.OfType<SlidingDoor>().First(d => !d.Open && d.Available); bool was = door.Open; Vector3 at = door.transform.position; foreach (float s in new[] { 1f, -1f }) { Vector3 q = at + door.transform.forward * s * 1.3f; Ground(ref q); Put(q, at); yield return W(0.5f); if (hands.Prompt.StartsWith("E")) break; }
            log.AppendLine("door prompt '" + hands.Prompt + "'"); float t0 = Time.time; yield return Press(Key.E); int n = 0; bool hid = false; float opened = -1f; while (Time.time - t0 < 1.3f) { hid |= !guns.Current.model.gameObject.activeSelf; if (opened < 0f && door.Open != was) opened = Time.time - t0; if (n < 9 && Time.time - t0 > 0.08f + n * 0.13f) { yield return Shot("st_door" + n); n++; } else yield return null; }
            log.AppendLine("door open after " + opened.ToString("0.00") + " s, gun was away " + hid + ", back " + guns.HandsFree + " " + guns.Current.model.gameObject.activeSelf);
            var l = Ladder.All[0]; Put(l.bottom.position, l.exit.position); yield return W(0.7f); log.AppendLine("ladder prompt '" + hands.Prompt + "'"); t0 = Time.time; yield return Press(Key.E); float began = -1f; for (n = 0; n < 6;) { if (began < 0f && climb.Active) began = Time.time - t0; if (Time.time - t0 > 0.06f + n * 0.12f) { yield return Shot("st_ladder" + n); n++; } else yield return null; }
            if (began < 0f && climb.Active) began = 9f; log.AppendLine("climbs after " + began.ToString("0.00") + " s"); while (climb.Active) yield return null; for (int i = 0; i < 5; i++) { yield return Shot("st_top" + i); yield return W(0.08f); } yield return W(0.4f); log.AppendLine("up, gun back " + guns.HandsFree);
            var f = FindObjectsByType<ClimbFence>().First(x => !x.razor); bool ok = false; foreach (var fx in FindObjectsByType<ClimbFence>().Where(x => !x.razor)) { var b = fx.GetComponent<Collider>().bounds; foreach (float s in new[] { 1f, -1f }) { Vector3 q = b.center + (b.size.x > b.size.z ? Vector3.forward : Vector3.right) * s * 1.0f; Ground(ref q); Put(q, new Vector3(b.center.x, q.y + 1.6f, b.center.z)); yield return W(0.4f); if (climb.Can) { ok = true; break; } } if (ok) break; }
            log.AppendLine("fence prompt '" + hands.Prompt + "'"); guns.weapons[2].magazine = 5; yield return Press(Key.R); yield return W(0.4f); log.AppendLine("reloading " + guns.Reloading); t0 = Time.time; yield return Press(Key.E); for (n = 0; n < 4;) { if (Time.time - t0 > 0.06f + n * 0.13f) { yield return Shot("st_fence" + n); n++; } else yield return null; }
            log.AppendLine("on the fence " + climb.Active); while (climb.Active) yield return null; yield return W(0.5f); log.AppendLine("down, gun back, goes on reloading " + guns.Reloading); yield return Shot("st_over");
            yield return W(3f); var hold = Interactable.All.FirstOrDefault(x => x.holdTime > 0.9f && x.Available); if (hold) { Vector3 q = hold.transform.position; foreach (var d in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right }) { Vector3 a = q + d * 1.1f; Ground(ref a); Put(a, q); yield return W(0.4f); if (hands.Prompt.StartsWith("Hold E")) break; } log.AppendLine("hold prompt '" + hands.Prompt + "'"); Keys(Key.E); yield return Series("st_hold", 6, 0.14f); Keys(); yield return W(0.8f); log.AppendLine("gun back " + guns.HandsFree); }
        }

        /// Hacked, then blown up: the mission goes on, and so does the phone.
        IEnumerator WreckTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; foreach (var x in FindObjectsByType<SecurityCamera>()) x.enabled = true; yield return W(0.3f);
            var cam = FindObjectsByType<CctvComputer>().First(c => c.desk && c.alarmToo); var fire = FindObjectsByType<CctvComputer>().First(c => c.desk && c.sentry);
            SentryGun.TakeOver(); SentryGun.SetAutomatic(false); AlarmSystem.Instance.HackCameras(); AlarmSystem.Instance.ShutDownAlarm(); yield return W(0.3f); log.AppendLine("finished: cameras " + cam.Finished + ", guns " + fire.Finished + ", objective " + DoneNow(ObjectiveId.Security));
            foreach (var c in new[] { cam, fire }) { var b = c.GetComponentInParent<Breakable>(); log.AppendLine(b.name + " counts for the mission " + b.mission); b.Hurt(9999f, c.transform.position + Vector3.up, 5.5f); }
            yield return W(4f); log.AppendLine("after the blast: " + MissionManager.Instance.State + ", objective " + DoneNow(ObjectiveId.Security));
            Put(new Vector3(27f, 0f, 0f), new Vector3(8f, 1.6f, 0f)); yield return W(0.6f); yield return Press(Key.LeftAlt); yield return W(1.3f); bool g0 = CctvComputer.Current && CctvComputer.Current.sentry; log.AppendLine("phone open " + (CctvComputer.Current && CctvComputer.Current.OnPhone) + ", guns " + g0); yield return Shot("wr0");
            yield return Press(Key.D); yield return W(0.5f); yield return Shot("wr1"); yield return Press(Key.F); yield return W(0.9f); log.AppendLine("F: now " + (CctvComputer.Current && CctvComputer.Current.sentry ? "guns" : "cameras")); yield return Shot("wr2"); yield return Press(Key.D); yield return W(0.8f); yield return Shot("wr3");
            foreach (var k in new[] { Key.E, Key.Q, Key.Escape, Key.Tab }) { yield return Press(k); yield return W(0.5f); log.AppendLine(k + ": still open " + (CctvComputer.Current && HackScreen.Open) + ", " + MissionManager.Instance.State); }
            yield return Press(Key.LeftAlt); yield return W(1.2f); log.AppendLine("Left Alt: away " + !CctvComputer.Current + ", gun back " + guns.HandsFree);
        }

        IEnumerator TowerLamp()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; int n = 0;
            foreach (float h in new[] { 11f, 22f })
            {
                Clock(h); yield return W(1f); var s = FindObjectsByType<Sweep>().First(x => x.name == "Searchlight"); Transform t = s.transform.parent;
                p.cam.fieldOfView = 60f; var l = Ladder.All.First(x => x.transform.parent == t); Put(l.exit.position + t.forward * 0.3f + t.right * 1.15f, s.transform.position - Vector3.up * 0.15f); foreach (var x in GuardAI.All.ToList()) if (Vector3.Distance(x.transform.position, l.exit.position) < 4f) x.gameObject.SetActive(false); yield return W(0.8f); yield return Shot("tl" + n++); yield return W(1.2f); yield return Shot("tl" + n++);
                Vector3 q = t.position + t.forward * 5f + t.right * 5f; Ground(ref q); Put(q, s.transform.position); yield return W(0.6f); Buttons(false, true); yield return W(1f); yield return Shot("tl" + n++); Buttons(false, false); yield return W(0.4f);
            }
        }

        IEnumerator Fate()
        {
            Calm(); Clock(10f); GuardAI.FateChance = 1f; var s = GuardAI.All.First(x => x.type == GuardType.Sniper && x.Active && x.holdPosition); Vector3 f = s.transform.forward; f.y = 0f; f.Normalize(); Vector3 at = Vector3.zero; bool found = false;
            for (int k = 0; k < 72 && !found; k++) { Vector3 q = s.transform.position + Quaternion.Euler(0f, k * 5f, 0f) * f * 48f; Ground(ref q); if (!Physics.Linecast(s.eye.position, q + Vector3.up * 1.6f, Layers.World)) { at = q; found = true; } }
            GuardAI.Blind = false; Put(at, s.eye.position); s.paused = false; MissionManager.Invincible = false; s.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(at - s.transform.position, Vector3.up)); s.Alert(at); float t0 = Time.realtimeSinceStartup; while (!BulletCam.On && !p.Dead && Time.realtimeSinceStartup - t0 < 25f) yield return null; log.AppendLine("found a place " + found + ", bullet camera " + BulletCam.On + " after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s"); int n = 0; t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 4f) { if (n < 12 && Time.realtimeSinceStartup - t0 > n * 0.24f) { yield return Shot("ft" + n.ToString("00")); n++; } else yield return null; } log.AppendLine("dead " + p.Dead + ", eyes " + p.cam.enabled + ", time " + Time.timeScale);
        }

        IEnumerator Pc(HackJob job, System.Action<CctvComputer> got)
        {
            var pc = FindObjectsByType<CctvComputer>().First(c => c.desk && c.job == job); got(pc); Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(0.7f);
        }

        IEnumerator ResumeHack()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; CctvComputer pc = null; yield return Pc(HackJob.Sentry, c => pc = c); log.AppendLine("prompt " + hands.Prompt); pc.Use(p); float t0 = Time.time; while (!HackScreen.Open && Time.time - t0 < 9f) yield return null; log.AppendLine("first time: code after " + (Time.time - t0).ToString("0.0") + " s"); var ui = pc.GetComponentInChildren<HackScreen>(); yield return W(0.5f);
            ui.PickLine(ui.Puzzle.LineOf(0)); yield return W(0.2f); ui.PickOption(ui.Puzzle.goals[0].right); yield return W(1.5f); float trace = ui.Trace; int step = ui.Puzzle.step; yield return Shot("rs0");
            // somebody shoots
            MissionManager.Invincible = false; p.TakeDamage(12f, p.transform.position + p.transform.forward * 4f); MissionManager.Invincible = true; yield return W(1.1f); log.AppendLine("after the hit: away from the desk " + !CctvComputer.Current); yield return Shot("rs1_table"); Put(pc.desk.TransformPoint(new Vector3(0.4f, 0f, -2.2f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.0f, 0.1f))); yield return W(3f); yield return Shot("rs2_far");
            yield return Press(Key.LeftAlt); yield return W(0.3f); log.AppendLine("phone while plugged in: " + CctvComputer.Current);
            yield return Pc(HackJob.Sentry, c => pc = c); log.AppendLine("prompt " + hands.Prompt); pc.Use(p); t0 = Time.time; while (!HackScreen.Open && Time.time - t0 < 9f) yield return null; log.AppendLine("second time: code after " + (Time.time - t0).ToString("0.0") + " s, step " + ui.Puzzle.step + " (was " + step + "), trace " + ui.Trace.ToString("0.00") + " (was " + trace.ToString("0.00") + ")"); yield return W(0.4f); yield return Shot("rs3_on");
            for (int g = 1; g < 3; g++) { ui.PickLine(ui.Puzzle.LineOf(g)); yield return W(0.2f); ui.PickOption(ui.Puzzle.goals[g].right); yield return W(0.2f); } t0 = Time.time; while (!SentryGun.Yours && Time.time - t0 < 6f) yield return null; yield return W(0.8f); ui.Choose(false); yield return W(0.5f); yield return Shot("rs4_live"); pc.Leave();
            for (int i = 0; i < 9; i++) { yield return W(0.33f); yield return Shot("rs5_" + i); } yield return W(1f); log.AppendLine("packed: phone on a table " + (CctvComputer.PhoneAt != null) + ", away " + !CctvComputer.Current + ", fov " + p.weaponCamera.fieldOfView); yield return Shot("rs6");
        }

        IEnumerator PhoneTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; foreach (var x in FindObjectsByType<SecurityCamera>()) x.enabled = true; Clock(10f); yield return Press(Key.LeftAlt); yield return W(0.4f); log.AppendLine("nothing hacked: phone " + CctvComputer.Current); SentryGun.TakeOver(); SentryGun.SetAutomatic(false); Put(new Vector3(27f, 0f, 0f), new Vector3(8f, 1.6f, 0f)); yield return W(0.5f); foreach (var s in SentryGun.All) s.enabled = true;
            yield return Press(Key.LeftAlt); for (int i = 0; i < 4; i++) { yield return Shot("ph0_" + i); yield return W(0.1f); } yield return W(0.6f); yield return Shot("ph1_guns"); log.AppendLine("guns on the phone " + (CctvComputer.Current && CctvComputer.Current.OnPhone) + ", open " + HackScreen.Open); yield return Measure("phone, guns", null, null);
            Buttons(true, false); yield return W(0.4f); yield return Shot("ph2_fire"); Buttons(false, false); log.AppendLine("fired " + SentryGun.All.Any(s => s.Firing)); SentryGun.All[1].OnShot(SentryGun.All[1].transform.position + Vector3.up); yield return W(0.2f);
            yield return Press(Key.F); yield return W(0.3f); log.AppendLine("F without cameras: still guns " + CctvComputer.Current.sentry); AlarmSystem.Instance.HackCameras(); yield return Press(Key.F); yield return W(0.9f); yield return Shot("ph3_cams"); log.AppendLine("F: cameras " + (CctvComputer.Current && !CctvComputer.Current.sentry)); yield return Press(Key.F); yield return W(0.8f); yield return Shot("ph4_guns");
            yield return Press(Key.LeftAlt); yield return W(0.2f); yield return Shot("ph5_down"); yield return W(0.8f); log.AppendLine("put away " + !CctvComputer.Current + ", fov " + p.weaponCamera.fieldOfView + ", mask " + p.cam.cullingMask + ", locked " + p.controlsLocked); yield return Shot("ph6_after");
        }

        IEnumerator Slides(bool short0)
        {
            Calm(); foreach (var w in guns.weapons) w.owned = true; int ok = 0, all = 0; var bad = new System.Text.StringBuilder(); float worst = 99f;
            IEnumerator One(Vector3 from, Vector3 dir, string name, bool pic)
            {
                dir.y = 0f; dir.Normalize(); Put(from, from + dir * 10f + Vector3.up * 1.66f); yield return W(0.15f); Keys(Key.W, Key.LeftShift); yield return null; yield return null; Keys(Key.W); float t0 = Time.time; while (p.PlanarSpeed < 5.5f && Time.time - t0 < 0.7f) yield return null;
                Vector3 a = p.transform.position; Keys(Key.W, Key.C); yield return null; yield return null; Keys(Key.W); bool began = p.Sliding; t0 = Time.time; float slow = 0f; Vector3 prev = p.transform.position; bool shot = false;
                while (p.Sliding && Time.time - t0 < 3f) { yield return null; if (Time.deltaTime > 0f) { float v = Vector3.ProjectOnPlane(p.transform.position - prev, Vector3.up).magnitude / Time.deltaTime; slow = v < 1.2f ? slow + Time.deltaTime : 0f; prev = p.transform.position; if (slow > 0.12f && !shot && pic) { shot = true; yield return Shot("sl_stuck" + all); } } }
                float went = Vector3.ProjectOnPlane(p.transform.position - a, Vector3.up).magnitude; all++; bool good = began && went > 5f; if (good) ok++; else bad.AppendLine("   " + name + " began " + began + " went " + went.ToString("0.0") + " m from " + a + " to " + p.transform.position); worst = Mathf.Min(worst, went); Keys(); yield return null; p.SetCrouch(false);
            }
            foreach (var (c0, f, nm) in short0 ? new[] { (new Vector3(-112f, 0f, 21.2f), Vector3.right, "cut fence") } : new[] { (new Vector3(-70f, 0f, 166f), Vector3.forward, "north"), (new Vector3(132f, 0f, 64f), Vector3.right, "east"), (new Vector3(60f, 0f, -68f), Vector3.forward, "south"), (new Vector3(-48f, 0f, -226f), Vector3.right, "base2 west"), (new Vector3(52f, 0f, -269f), Vector3.right, "base2 east"), (new Vector3(-112f, 0f, 21.2f), Vector3.right, "cut fence") })
            {
                int a0 = all, k0 = ok, through = 0;
                foreach (float side in new[] { 1f, -1f }) foreach (float off in new[] { 0f, 0.25f, -0.25f, 0.45f, -0.45f }) foreach (float yaw in new[] { 0f, 13f })
                {
                    Vector3 d = Quaternion.Euler(0f, yaw, 0f) * f * side, x = Vector3.Cross(Vector3.up, f), start = c0 + x * off - d * 5.4f; Ground(ref start); if (Physics.CheckCapsule(start + Vector3.up * 0.5f, start + Vector3.up * 1.5f, 0.3f, Layers.Solid)) continue;
                    yield return One(start, d, nm + " side " + side + " off " + off + " yaw " + yaw, true); if (Vector3.Dot(p.transform.position - c0, f * side) > 0.3f) through++;
                    if (off == 0f && yaw == 0f) yield return Shot("sl_" + nm.Replace(" ", "") + (side > 0f ? "a" : "b"));
                }
                log.AppendLine(nm + ": slid " + (ok - k0) + " of " + (all - a0) + ", came out on the other side " + through + ", freed " + p.Freed);
            }
            int n0 = all, o0 = ok; log.AppendLine("through holes: " + ok + " of " + all + ", shortest " + worst.ToString("0.0") + " m, freed " + p.Freed); worst = 99f;
            Random.InitState(5); int tries = 0; while (all - n0 < (short0 ? 4 : 45) && tries++ < 900) { Vector3 q = new Vector3(Random.Range(-105f, 112f), 0f, Random.Range(-105f, 100f)); float y = Random.Range(0f, 360f); Vector3 d = Quaternion.Euler(0f, y, 0f) * Vector3.forward; Ground(ref q); if (q.y > 6f || Physics.CheckCapsule(q + Vector3.up * 0.5f, q + Vector3.up * 1.5f, 0.35f, Layers.Solid) || Physics.CapsuleCast(q + Vector3.up * 0.55f, q + Vector3.up * 1.3f, 0.4f, d, 13f, Layers.Solid)) continue; yield return One(q, d, "open", false); }
            log.AppendLine("in the open: " + (ok - o0) + " of " + (all - n0) + ", shortest " + worst.ToString("0.0") + " m, freed " + p.Freed); log.Append(bad);
        }

        IEnumerator Corner()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Anger = 9; Vector3 at = Vector3.zero; bool found = false;
            foreach (var pc in FindObjectsByType<CctvComputer>()) { if (found) break; Vector3 o = pc.desk.TransformPoint(new Vector3(0f, 1.2f, -2f)); if (o.y < 0f || o.y > 3f) continue; for (int k = 0; k < 4 && !found; k++) { Vector3 a = Quaternion.Euler(0f, k * 90f, 0f) * pc.desk.forward, b = Quaternion.Euler(0f, 90f, 0f) * a; if (Physics.Raycast(o, a, out var h1, 9f, Layers.World) && Physics.Raycast(h1.point - a * 0.45f, b, out var h2, 9f, Layers.World)) { Vector3 q = h2.point - b * 0.42f; q.y -= 1.2f; if (!Physics.CheckCapsule(q + Vector3.up * 0.4f, q + Vector3.up * 1.5f, 0.3f, Layers.Solid) && UnityEngine.AI.NavMesh.SamplePosition(q, out var nh, 1f, UnityEngine.AI.NavMesh.AllAreas) && nh.position.y < 1f) { at = q; found = true; } } } }
            log.AppendLine("corner " + found + " " + at); var men = new[] { Man(), Man(GuardType.Shotgunner) }; Vector3 mid = at; UnityEngine.AI.NavMesh.SamplePosition(at + (new Vector3(68f, 0f, 40f) - at).normalized * 6f, out var place, 8f, UnityEngine.AI.NavMesh.AllAreas); Wake(men[0], place.position, 0f); Wake(men[1], place.position + Vector3.right * 1.5f, 0f);
            Put(at, at + Vector3.forward * 3f + Vector3.up * 1.6f); yield return W(0.5f); MissionManager.Invincible = false; p.TakeDamage(500f, place.position); var m = MissionManager.Instance; float t0 = Time.time; int n = 0; while (!m.Black && Time.time - t0 < 45f) { if (Time.time - t0 > n * 2f && n < 14) { yield return Shot("co" + n.ToString("00")); n++; } else yield return null; } log.AppendLine("finished " + m.Black + " after " + (Time.time - t0).ToString("0.0") + " s, avenger " + (GuardAI.Avenger ? GuardAI.Avenger.name : "none"));
        }

        IEnumerator Bino2()
        {
            Calm(); foreach (var w in guns.weapons) w.owned = true; Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f)); yield return W(0.5f); string S() => "binoculars " + hands.Binoculars + ", goggles " + hands.vision.Goggles + ", shown " + hands.vision.Shown + ", gun " + guns.Current.name + ", handling " + guns.Handling;
            yield return Press(Key.V); yield return W(1.2f); log.AppendLine("V: " + S()); yield return Press(Key.B); for (int i = 0; i < 9; i++) { yield return Shot("b2_" + i); log.AppendLine("   " + S()); yield return W(0.08f); } yield return W(0.8f); log.AppendLine("B: " + S());
            yield return Press(Key.Digit3); yield return W(0.2f); log.AppendLine("3, a moment later: " + S()); yield return W(1.8f); log.AppendLine("3: " + S()); yield return Shot("b2_gun"); yield return Press(Key.B); yield return W(1f); yield return Press(Key.Digit3); yield return W(1f); log.AppendLine("B, 3 again: " + S());
        }

        IEnumerator CapShow()
        {
            Calm(); Clock(10f); Put(new Vector3(27f, 0f, 0f), new Vector3(8f, 1.6f, 0f)); yield return W(1f); var spy = new GameObject("Spy").AddComponent<Camera>(); spy.depth = 20; spy.fieldOfView = 26f; spy.nearClipPlane = 0.05f; spy.cullingMask = ~(1 << Layers.FirstPerson); PlanarReflection.Viewer = spy; yield return W(0.4f);
            var head = FindAnyObjectByType<PlayerBody>().body.Neck; Vector3 h = head.position + Vector3.up * 0.14f; int n = 0; foreach (float a in new[] { 0f, 40f, 90f, 180f }) { spy.transform.position = h + Quaternion.Euler(0f, a, 0f) * p.transform.forward * 1.15f + Vector3.up * 0.12f; spy.transform.LookAt(h + Vector3.up * 0.04f); yield return W(0.2f); yield return Shot("cp" + n++); } PlanarReflection.Viewer = null; Destroy(spy.gameObject);
        }

        IEnumerator Leaves()
        {
            Calm(); Clock(11.6f); int k = 0;
            foreach (var (a, b) in new[] { (new Vector3(150f, 0f, 20f), new Vector3(165f, 9f, 24f)), (new Vector3(150f, 0f, 20f), new Vector3(170f, 3f, 5f)), (new Vector3(3f, 0f, -120f), new Vector3(20f, 8f, -128f)), (new Vector3(-9f, 0f, -120f), new Vector3(-6f, 4f, -190f)) })
            { Vector3 at = a; Ground(ref at); Put(at, b + Vector3.up * at.y); yield return W(1.6f); yield return Shot("lv" + k++); }
            // under the nearest tree
            yield return Measure("forest", null, null);
        }
    }
}
#endif
