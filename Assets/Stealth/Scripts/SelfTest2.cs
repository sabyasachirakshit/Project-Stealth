#if UNITY_EDITOR || STEALTH_TEST
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// The steps for the changes of 27 December.
    public partial class SelfTest
    {
        IEnumerator More(string s)
        {
            switch (s)
            {
                case "die": return Dies(false);
                case "execute": return Dies(true);
                case "surrender": return Surrender();
                case "holster": return Holster();
                case "cctv": return Cctv();
                case "sentryhp": return SentryHealth();
                case "window": return WindowShot();
                case "hud": return HudPictures();
                case "focus": return FocusTest();
                case "gadgets": return Gadgets();
                case "usb": return Usb();
                case "destroy": return Destroying();
                case "languages": return Languages();
                case "arrive": return Films(true);
                case "leave": return Films(false);
                case "wilds": return Wilds();
                case "heli": return HeliLost();
                case "herself": return Herself();
                case "supplies": return Supplies();
                case "everything": return Everything();
                case "bullets": return Bullets();
                case "apart": return Apart();
                case "letters": return Letters();
                case "table": return AtTable();
                case "barrels": return Barrels();
                case "bengali": GameSettings.Language = Language.Bengali; GameSettings.Save(); log.AppendLine("language " + GameSettings.Language + ", difficulty " + GameSettings.Difficulty); return null;
                case "wounded": return Wounded();
                case "doorfall": return DoorFall();
                case "tough": return Tough();
                case "loudn": return Loud(Difficulty.Normal);
                case "loudh": return Loud(Difficulty.Hard);
                case "suspect": return Suspicion();
                case "tower": return TowerTime();
                case "gunshade": return GunShadeTest();
                case "shadeprobe": return ShadeProbe();
                case "rise": return RiseTest();
                case "stare": return Stare();
                case "marks": return MarksTest();
                case "rain": return RainTest();
                case "photo": return PhotoTest();
                case "mapkey": return MapKey();
                case "manual": return Manual();
                case "pool": return PoolTest();
                case "brawl": return Brawl();
            }
            if (South(s) is IEnumerator third) return third;
            log.AppendLine("no such step: " + s);
            return null;
        }

        void Wake(GuardAI g, Vector3 at, float yaw)
        {
            var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.enabled = true;
            UnityEngine.AI.NavMesh.SamplePosition(at, out var h, 3f, UnityEngine.AI.NavMesh.AllAreas); a.Warp(h.position);
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f); g.waypoints = new[] { h.position }; g.paused = false;
        }

        GuardAI Man(GuardType t = GuardType.Rifleman) => GuardAI.All.First(x => x.type == t && x.Active && !x.holdPosition && !x.seated && !x.asleep && x.transform.position.y > -3f && used.Add(x));

        IEnumerator Dies(bool angry)
        {
            foreach (var x in GuardAI.All) x.paused = true;
            GuardAI.Anger = angry ? 9 : 0;
            Vector3 at = new Vector3(20f, 0f, -4f);
            var a = Man(); var b = Man(GuardType.Shotgunner); var c = Man();
            Wake(a, at + new Vector3(8f, 0f, 9f), 200f); Wake(b, at + new Vector3(-12f, 0f, 6f), 120f); Wake(c, at + new Vector3(4f, 0f, 20f), 180f);
            Put(at, at + new Vector3(3f, 1.4f, 9f)); yield return W(0.4f);
            MissionManager.Invincible = false; p.TakeDamage(500f, at + Vector3.forward * 5f);
            string n = angry ? "dx" : "dn"; var m = MissionManager.Instance; float t0 = Time.time;
            for (int i = 0; i < (angry ? 40 : 14); i++) { yield return W(angry ? 0.45f : 0.9f); yield return Shot(n + i.ToString("00")); if (m.Black) { log.AppendLine("executed after " + (Time.time - t0).ToString("0.0") + " s"); yield return W(0.5f); yield return Shot(n + "_black"); break; } }
            log.AppendLine("state " + m.State + ", prompt " + m.DeathPrompt + ", avenger " + (GuardAI.Avenger ? GuardAI.Avenger.name : "none") + ", black " + m.Black);
        }

        IEnumerator Surrender()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            foreach (bool leave in new[] { false, true })
            {
                var g = Man(); Wake(g, Stage + Vector3.forward * 2f, 180f); Put(Stage, Stage + new Vector3(0f, 1.2f, 2f)); yield return W(0.3f);
                g.PutHandsUp(); string n = leave ? "u1_" : "u0_";
                for (int i = 0; i < 5; i++) { yield return W(0.55f); yield return Shot(n + "hands" + i); }
                log.AppendLine("state " + g.State + ", prompt '" + hands.Prompt + "'");
                if (leave) { Put(Stage + new Vector3(-60f, 0f, -20f), Vector3.zero); yield return W(11.5f); log.AppendLine("left alone: " + g.State + ", moved " + Vector3.Distance(g.transform.position, Stage + Vector3.forward * 2f).ToString("0") + " m"); g.paused = true; continue; }
                Put(g.transform.position + g.transform.forward * 1.3f, g.HeadPosition); yield return W(0.3f); log.AppendLine("prompt '" + hands.Prompt + "'"); yield return Press(Key.E);
                for (int i = 0; i < 12; i++) { yield return W(0.40f); yield return Shot(n + "tie" + i.ToString("00")); }
                yield return W(1f); log.AppendLine("tied: " + g.State + ", unconscious " + g.Unconscious + ", hands " + !takedown.Active); Vector3 b = g.body.Center; Put(b + new Vector3(1.5f, 0f, -1.2f) - Vector3.up * b.y, b); yield return W(0.4f); yield return Shot(n + "tied");
            }
        }

        IEnumerator Holster()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; GuardAI.HabitsInTests = true; foreach (var x in SentryGun.All.ToArray()) x.enabled = false; foreach (var x in FindObjectsByType<SecurityCamera>()) x.enabled = false;
            DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour;
            var g = Man(); Wake(g, Stage + Vector3.forward * 2f, 180f); yield return W(0.3f);
            log.AppendLine("stretch " + g.Begin(GuardAI.Pastime.Stretch));
            for (int i = 0; i < 18; i++) { Put(g.transform.position + g.transform.forward * 2.3f + g.transform.right * 1.0f, g.transform.position + Vector3.up * 1.2f); yield return W(i < 9 ? 0.12f : 0.6f); yield return Shot("hs" + i.ToString("00")); }
            g.StopHabit(); for (int i = 0; i < 6; i++) { Put(g.transform.position + g.transform.forward * 2.3f + g.transform.right * 1.0f, g.transform.position + Vector3.up * 1.2f); yield return W(0.2f); yield return Shot("hb" + i); }
            yield return W(1f); log.AppendLine("smoke " + g.Begin(GuardAI.Pastime.Smoke));
            for (int i = 0; i < 16; i++) { yield return W(0.42f); Put(g.transform.position + g.transform.forward * 1.6f + g.transform.right * 0.5f, g.transform.position + Vector3.up * 1.4f); yield return null; yield return Shot("hc" + i.ToString("00")); }
            g.StopHabit(); g.paused = true;
            var q = Man(); Wake(q, new Vector3(-106f, 0f, 30f), 270f); yield return W(0.4f); log.AppendLine("pee " + q.Begin(GuardAI.Pastime.Pee)); Put(new Vector3(-90f, 0f, 30f), q.transform.position); float t0 = Time.time; while (q.Habit == GuardAI.Pastime.Pee && q.HabitStage == 0 && Time.time - t0 < 20f) yield return null; log.AppendLine("at the fence after " + (Time.time - t0).ToString("0.0") + " s, " + q.Habit);
            for (int i = 0; i < 10; i++) { yield return W(0.9f); Put(q.transform.position - q.transform.forward * (i < 5 ? 1.7f : 0.4f) + q.transform.right * (i < 5 ? 1.0f : 1.7f), q.transform.position + q.transform.forward * 0.4f + Vector3.up * 0.9f); yield return null; yield return Shot("hp" + i); }
        }

        IEnumerator Cctv()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var m = MissionManager.Instance; int tried = 0;
            foreach (var c in FindObjectsByType<SecurityCamera>())
            {
                Vector3 way = Vector3.ProjectOnPlane(c.lens.forward, Vector3.up).normalized; Vector3 at = c.lens.position + way * 9f; Ground(ref at);
                if (Physics.Linecast(c.lens.position, at + Vector3.up * 1.4f, Layers.World) || Physics.CheckCapsule(at + Vector3.up * 0.5f, at + Vector3.up * 1.6f, 0.35f, Layers.Solid)) continue;
                Put(at, c.lens.position); float t0 = Time.time; while (c.Countdown < 0f && Time.time - t0 < 15f) yield return null; float seen = Time.time - t0;
                if (seen > 14f) continue;
                log.AppendLine("spotted after " + seen.ToString("0.0") + " s, countdown " + c.Countdown.ToString("0.0")); yield return W(1.5f); yield return Shot("cc_" + tried);
                if (tried == 0) { Put(new Vector3(-74f, 0f, -124f), Vector3.zero); yield return W(2f); log.AppendLine("hidden: countdown " + c.Countdown.ToString("0.0") + ", alarm " + AlarmSystem.Instance.Active); tried++; continue; }
                t0 = Time.time; while (!AlarmSystem.Instance.Active && Time.time - t0 < 20f) yield return null; log.AppendLine("alarm " + AlarmSystem.Instance.Active + " " + (Time.time - t0 + 1.5f).ToString("0.0") + " s after being spotted"); break;
            }
        }

        IEnumerator SentryHealth()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var s = SentryGun.All.First(x => x.Clear(x.transform.position + x.transform.forward * 9f + Vector3.up * 1.4f)); guns.weapons[2].owned = true; guns.AddAmmo(2, 90); guns.Equip(2); yield return W(1.6f);
            Vector3 at = s.transform.position - s.transform.forward * 9f; if (Physics.Linecast(at + Vector3.up * 1.6f, s.tilt.position, Layers.World)) at = s.transform.position + s.transform.forward * 9f; at.y = 0f;
            Buttons(false, true); Put(at, s.tilt.position); yield return W(1.2f); log.AppendLine("tagged by looking " + s.Tagged); yield return Shot("sh0_tag");
            int hits = 0; float t0 = Time.time; while (!s.Broken && Time.time - t0 < 40f) { Buttons(true, true); float d = s.Health; Put(at, s.tilt.position); yield return null; if (s.Health < d) hits++; if (hits == 12 && d != s.Health) yield return Shot("sh1_hurt"); if (guns.Current.magazine == 0) { Buttons(false, true); yield return null; guns.Current.magazine = 30; } }
            Buttons(false, false); log.AppendLine("broken after " + hits + " rifle hits"); yield return W(0.5f); yield return Shot("sh2_broken");
            // on your side now: the guards must fight it
            SentryGun.Yours = true; var g2 = SentryGun.All.Where(x => !x.Broken).OrderBy(x => (x.transform.position - Stage).sqrMagnitude).First(); Put(new Vector3(-74f, 0f, -124f), Vector3.zero); var men = new[] { Man(), Man(), Man(GuardType.Heavy) };
            Vector3 f = g2.transform.position + g2.transform.forward * 12f; for (int i = 0; i < 3; i++) Wake(men[i], f + g2.transform.right * (i - 1) * 5f, g2.transform.eulerAngles.y); GuardAI.Blind = true; g2.Tag();
            for (int i = 0; i < 24 && !g2.Broken && men.Any(x => x.Active); i++) { yield return W(1f); if (i % 3 == 1) { Put(g2.transform.position - g2.transform.forward * 4f + g2.transform.right * 3f - Vector3.up * g2.transform.position.y, f + Vector3.up * 1.2f); yield return W(0.2f); yield return Shot("sh3_fight" + i.ToString("00")); } log.AppendLine("   gun " + g2.Health.ToString("0.00") + "  men " + string.Join(", ", men.Select(x => x.State + (x.FightsGun ? "*" : "")))); }
            SentryGun.Yours = false; GuardAI.Blind = false;
        }

        IEnumerator WindowShot()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            int tested = 0, before = 0, now = 0; Vector3 bestEye = default, bestAim = default; bool have = false;
            var names = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var w in FindObjectsByType<WindowOpening>())
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 inward = w.transform.forward * side; if (!Physics.Raycast(w.transform.position + inward * 1.6f + Vector3.up * 1.2f, Vector3.up, 9f, Layers.World) || Physics.Raycast(w.transform.position - inward * 1.6f + Vector3.up * 1.2f, Vector3.up, 9f, Layers.World)) continue;
                    foreach (float back in new[] { 0.7f, 1.2f, 1.9f }) foreach (float off in new[] { -0.4f, 0f, 0.4f }) foreach (float high in new[] { 1.05f, 1.62f }) foreach (float hole in new[] { 0.25f, 0.6f })
                    {
                        Vector3 eye = w.transform.position + inward * back + w.transform.right * off + Vector3.up * high, through = w.transform.position + Vector3.up * (w.sill + hole), dir = (through - eye).normalized; float d = Vector3.Distance(eye, through) + 0.1f; tested++;
                        bool x = Physics.Raycast(eye, dir, out RaycastHit h1, d, Layers.PlayerShot, QueryTriggerInteraction.Ignore), y = Surface.Shot(eye, dir, d, Layers.PlayerShot, out RaycastHit h2);
                        if (x) before++; if (y) { now++; string k = h2.collider.name + " / " + (h2.collider.transform.parent ? h2.collider.transform.parent.name : ""); names.TryGetValue(k, out int c); names[k] = c + 1; }
                        if (x && !y && !have && high > 1.5f) { have = true; bestEye = eye; bestAim = eye + dir * 9f; log.AppendLine("   freed: " + h1.collider.name + " / " + (h1.collider.transform.parent ? h1.collider.transform.parent.name : "")); }
                    }
                }
            log.AppendLine("still in the way: " + string.Join(", ", names.OrderByDescending(k => k.Value).Take(12).Select(k => k.Key + " " + k.Value)));
            log.AppendLine("lines through windows " + tested + ", blocked before " + before + ", blocked now " + now);
            if (!have) yield break;
            guns.weapons[1].owned = true; guns.Equip(1); yield return W(1.8f); Put(bestEye - Vector3.up * 1.66f, bestAim); yield return W(0.4f); yield return Shot("ws0"); var g = Freeze(GuardType.Rifleman, bestEye + (bestAim - bestEye).normalized * 5f - Vector3.up * 1.3f, 0f); float hp = g.Life; Buttons(false, true); yield return W(1f); Put(bestEye - Vector3.up * 1.66f, g.BodyPosition); yield return W(0.3f); yield return Shot("ws1_scope"); yield return Click(true); yield return W(0.3f); log.AppendLine("sniper shot over the desk: guard out " + g.IsOut + ", health " + hp + " -> " + g.Life); Buttons(false, false);
        }

        IEnumerator HudPictures()
        {
            foreach (var x in GuardAI.All) x.paused = true; for (int i = 0; i < 6; i++) guns.weapons[i].owned = true;
            foreach (float hour in new[] { 2f, 11f })
            {
                DayCycle.Instance.shift += hour - DayCycle.Instance.Hour; Put(new Vector3(-24f, 0f, 2f), new Vector3(20f, 6f, 30f)); yield return W(2f);
                for (int i = 0; i < 6; i++) { guns.Equip(i); yield return W(1.6f); guns.Current.magazine = Mathf.Max(0, guns.Current.magazine * (6 - i) / 6); Hud.Message("Ammo picked up"); yield return W(0.1f); yield return Shot("hud" + hour + "_" + i); }
                MissionManager.Invincible = false; p.TakeDamage(68f, Vector3.zero); MissionManager.Invincible = true; yield return W(1.2f); yield return Shot("hud" + hour + "_heal"); p.Heal(100f);
            }
            guns.Equip(0); yield return W(1f);
        }

        IEnumerator Film(string name, int n, float every) { for (int i = 0; i < n; i++) { yield return Shot(name + i.ToString("00")); yield return W(every); } }

        IEnumerator Gadgets()
        {
            foreach (var x in GuardAI.All) x.paused = true; DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; foreach (var x in SentryGun.All.ToArray()) x.enabled = false;
            Put(new Vector3(20f, 0f, -2f), new Vector3(60f, 1.5f, 0f)); yield return W(1.5f);
            yield return Press(Key.B); yield return Film("ga_b", 7, 0.05f); log.AppendLine("binoculars " + hands.Binoculars); yield return W(0.4f); yield return Shot("ga_b_in"); yield return Press(Key.B); yield return Film("ga_c", 4, 0.05f);
            yield return W(0.6f); yield return Press(Key.V); yield return Film("ga_n", 7, 0.045f); yield return W(0.4f); log.AppendLine("night vision " + hands.vision.Shown); yield return Press(Key.V); yield return Film("ga_o", 4, 0.05f); yield return W(0.6f); log.AppendLine("off " + hands.vision.Shown);
            MissionManager.Invincible = false; p.TakeDamage(60f, Vector3.zero); MissionManager.Invincible = true; yield return Press(Key.LeftCtrl); yield return W(1.8f); yield return Film("ga_i", 8, 0.07f); log.AppendLine("health " + p.Health + ", litter " + Litter.Count); yield return W(0.9f); p.Face(p.transform.eulerAngles.y + 30f, 55f); yield return W(0.4f); yield return Shot("ga_i_floor"); p.Face(90f, 0f);
            yield return Press(Key.G); yield return Film("ga_g", 12, 0.05f); yield return W(3f); yield return Shot("ga_g_after"); yield return W(1f); yield return Press(Key.T); yield return Film("ga_t", 5, 0.05f); yield return W(1f);
            guns.weapons[5].owned = true; guns.AddAmmo(5, 64); guns.Equip(5); yield return W(1.8f); foreach (int left in new[] { 0, 9 }) { guns.Current.magazine = left; guns.StartReload(); yield return Film("ga_u" + left + "_", 16, 0.11f); yield return W(1.6f); }
            for (int i = 0; i < 12; i++) { yield return Click(false); yield return W(0.1f); } p.Face(p.transform.eulerAngles.y + 40f, 50f); yield return W(1.2f); yield return Shot("ga_shells"); log.AppendLine("litter " + Litter.Count); guns.Equip(0); yield return W(1f);
        }

        IEnumerator Usb()
        {
            foreach (var x in GuardAI.All) x.paused = true; var c = FindObjectsByType<CctvComputer>().First(x => x.alarmToo); Vector3 at = c.desk.TransformPoint(new Vector3(0.1f, 0f, -0.95f)); Put(at, c.transform.position); yield return W(0.8f); log.AppendLine("prompt " + hands.Prompt); yield return Press(Key.E); yield return W(1.7f); yield return Film("us_", 16, 0.08f);
            float w0 = Time.time; while (!HackScreen.Open && Time.time - w0 < 8f) yield return null; yield return W(0.6f); var ui = c.GetComponentInChildren<HackScreen>(); yield return Shot("us_code"); int n = 0; log.AppendLine("chances " + ui.Left); for (int i = 0; i < ui.Puzzle.lines.Count && ui.Left > 0; i++) if (ui.Puzzle.lines[i].goal < 0 && ui.Puzzle.lines[i].text.Length > 0) { ui.PickLine(i); n++; yield return W(0.15f); if (n == 3) yield return Shot("us_chances"); }
            yield return W(1.2f); log.AppendLine("after " + n + " mistakes: alarm " + AlarmSystem.Instance.Active + ", at the computer " + (bool)CctvComputer.Current); yield return Shot("us_alarm");
        }

        IEnumerator Destroying()
        {
            foreach (var x in GuardAI.All) x.paused = true; foreach (var x in SentryGun.All.ToArray()) x.enabled = false; DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; yield return W(1f);
            log.AppendLine("breakables " + Breakable.All.Count + ", fps " + (1f / Time.smoothDeltaTime).ToString("0"));
            // yard: a crate, a lamp post, a fence
            foreach (var (name, n) in new[] { ("WoodCrate", 0), ("LampPost", 1), ("Barrier", 2), ("Sandbags", 3), ("Generator", 4) })
            {
                var b = Breakable.All.Where(x => x.name == name && x.transform.position.y > -2f).OrderBy(x => (x.transform.position - Stage).sqrMagnitude).FirstOrDefault(x => !Physics.Raycast(x.transform.position + Vector3.up * 2f, Vector3.up, 8f, Layers.World)); if (!b) { log.AppendLine("no " + name); continue; }
                Vector3 c = b.transform.position, side = Quaternion.Euler(0f, 40f, 0f) * Vector3.forward; Put(c - side * 7f, c + Vector3.up * 0.6f); yield return W(0.6f); yield return Shot("de" + n + "_0"); Explosion.At(c - side * 1.0f + Vector3.up * 0.3f, 7.5f, 260f, false); float worst = 0f; for (float t = 0f; t < 0.6f; t += Time.unscaledDeltaTime) { worst = Mathf.Max(worst, Time.unscaledDeltaTime); yield return null; } yield return Shot("de" + n + "_1"); yield return W(4f); yield return Shot("de" + n + "_2"); log.AppendLine(name + " broken " + (!b || b.Broken) + ", slowest frame " + (worst * 1000f).ToString("0") + " ms, litter " + Litter.Count);
            }
            Vector3 f = new Vector3(-111.2f, 0f, 30f); Put(f + new Vector3(8f, 0f, 1f), f + Vector3.up * 1.5f); yield return W(0.5f); int fences = FindObjectsByType<ClimbFence>().Length; Explosion.At(f + new Vector3(0.6f, 0.3f, 0f), 7.5f, 260f, false); yield return W(5f); yield return Shot("de_fence"); log.AppendLine("fences " + fences + " -> " + FindObjectsByType<ClimbFence>().Length + ", way through " + !Physics.CheckCapsule(new Vector3(-112f, 0.6f, 30f), new Vector3(-112f, 1.6f, 30f), 0.35f, Layers.Solid));
            // an office
            var pc = Breakable.All.First(x => x.mission && x.GetComponentInChildren<CctvComputer>().alarmToo); Vector3 d = pc.transform.position, front = -pc.transform.forward; Put(d + front * 2.4f - pc.transform.right * 0.4f, d + Vector3.up * 0.9f); yield return W(0.8f); yield return Shot("de_pc0"); MissionManager.LastRuin = null; Explosion.At(d + front * 0.7f + Vector3.up * 0.3f, 7.5f, 260f, false); yield return W(0.35f); yield return Shot("de_pc1"); yield return W(4.5f); yield return Shot("de_pc2"); log.AppendLine("mission computer: broken " + pc.Broken + ", verdict: " + MissionManager.LastRuin + ", fps " + (1f / Time.smoothDeltaTime).ToString("0"));
            var other = Breakable.All.First(x => !x.Broken && x.GetComponentInChildren<CctvComputer>() && !x.mission); d = other.transform.position; front = -other.transform.forward; Put(d + front * 2f, d + Vector3.up * 1.1f); yield return W(0.6f); int shots = 0; while (!other.Broken && shots < 40) { other.OnShot(d + Vector3.up * 1.1f); shots++; yield return W(0.1f); } yield return W(1.5f); yield return Shot("de_shot"); log.AppendLine("other computer shot to pieces after " + shots + " bullets"); log.AppendLine("slowest to cut up " + Breakable.Slowest.ToString("0.0") + " ms, litter " + Litter.Count + ", fps " + (1f / Time.smoothDeltaTime).ToString("0"));
        }

        IEnumerator Languages()
        {
            var old = GameSettings.Language; foreach (var x in GuardAI.All) x.paused = true; var m = MissionManager.Instance; var menu = MainMenu.Instance;
            foreach (var l in new[] { Language.Hindi, Language.Bengali })
            {
                string n = l == Language.Hindi ? "hi" : "bn"; GameSettings.Language = l; Loc.Use(l); DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; Put(new Vector3(-24f, 0f, 2f), new Vector3(20f, 6f, 30f)); yield return W(1f);
                Hud.Message("A guard found a body!"); Hud.Message("Guard: \"She was just here! Check every corner!\""); Hud.Message("Charge armed: 25 seconds. Get clear!"); Hud.Message("CCTV has spotted you. Get out of its picture!"); yield return W(0.3f); yield return Shot("la_" + n + "_play");
                var g = Man(); Wake(g, new Vector3(-23f, 0f, 3.8f), 200f); yield return W(0.2f); g.PutHandsUp(); yield return W(0.5f); Put(g.transform.position + g.transform.forward * 1.4f, g.HeadPosition); yield return W(0.5f); yield return Shot("la_" + n + "_prompt"); g.transform.position += Vector3.right * 90f;
                yield return Press(Key.M); yield return W(0.4f); yield return Shot("la_" + n + "_map"); yield return Press(Key.M); yield return W(0.2f);
                yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("la_" + n + "_pause"); menu.Read(true); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("la_" + n + "_keys"); menu.Read(false); yield return new WaitForSecondsRealtime(0.3f); m.Resume(); yield return W(0.3f);
                var c = FindObjectsByType<CctvComputer>().First(x => x.alarmToo); Put(c.desk.TransformPoint(new Vector3(0.1f, 0f, -0.95f)), c.transform.position); yield return W(0.8f); yield return Press(Key.E); float w0 = Time.time; while (!HackScreen.Open && Time.time - w0 < 9f) yield return null; yield return W(1f); yield return Shot("la_" + n + "_hack"); c.Leave(); yield return OffPc(); yield return W(1.5f);
                foreach (var x in FindObjectsByType<Interactable>()) { _ = x.Available; Loc.T(x.prompt); } foreach (var o in m.objectives) Loc.T(o.text); foreach (var q in FindAnyObjectByType<Hud>().places) Loc.T(q.name); foreach (var q in m.opening.lines) { Loc.T(q.text); Loc.T(q.title); }
                foreach (HackJob j in System.Enum.GetValues(typeof(HackJob))) foreach (var q in new HackPuzzle(3, j).goals) { Loc.T(q.name); Loc.T(q.find); }
            }
            log.AppendLine("no translation: " + string.Join(" | ", Loc.Missing)); GameSettings.Language = old; Loc.Use(old);
        }

        IEnumerator Films(bool arrive)
        {
            var m = MissionManager.Instance; foreach (var x in GuardAI.All) x.paused = true; if (arrive) m.PlayArrival(); else { foreach (var o in m.objectives) o.done = true; m.Board(); }
            float t0 = Time.realtimeSinceStartup; int n = 0; string name = arrive ? "fa" : "fl"; int last = -9; while (m.State == MissionState.Cutscene && Time.realtimeSinceStartup - t0 < 90f) { if (m.film.At != last) { last = m.film.At; log.AppendLine("shot " + last + " at " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s, picture " + n); } yield return Shot(name + (n++).ToString("00")); yield return new WaitForSecondsRealtime(1.0f); }
            log.AppendLine("state " + m.State + " after " + (Time.realtimeSinceStartup - t0).ToString("0") + " s, eyes " + p.cam.enabled + ", fps " + (1f / Time.smoothDeltaTime).ToString("0")); yield return new WaitForSecondsRealtime(0.8f); yield return Shot(name + "_end");
        }

        IEnumerator Wilds()
        {
            foreach (var x in GuardAI.All) x.paused = true; int n = 0;
            foreach (float h in new[] { 10f, 2f }) { DayCycle.Instance.shift += h - DayCycle.Instance.Hour; yield return W(2f); foreach (var (x, z, lx, ly, lz) in new[] { (165f, 6f, 180f, 1.5f, 34f), (178f, 19f, 178f, 1.4f, 40f), (171f, 29f, 188f, 0.8f, 36f), (184f, 2f, 214f, 2f, -10f), (214f, -9f, 246f, 1f, -28f), (246f, -26f, 270f, 1f, -25f), (300f, -35f, 330f, 2f, -50f), (346f, -54f, 372f, 3f, -64f), (380f, -50f, 360f, 3f, -66f) }) { Vector3 at = new Vector3(x, 0f, z); if (Physics.Raycast(at + Vector3.up * 60f, Vector3.down, out RaycastHit q, 120f, 1 << 0)) at = q.point; Put(at, new Vector3(lx, at.y + ly, lz)); yield return W(0.9f); yield return Shot("wi" + (n++).ToString("00")); } log.AppendLine("fps " + (1f / Time.smoothDeltaTime).ToString("0")); }
            // walk the whole trail
            Put(new Vector3(186f, 0.2f, -2f), new Vector3(212f, 1.5f, -8f)); float t0 = Time.time; var way = new[] { new Vector2(212f, -8f), new Vector2(244f, -27f), new Vector2(280f, -24f), new Vector2(316f, -44f), new Vector2(350f, -56f), new Vector2(368f, -62f) }; int i = 0; InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.W, Key.LeftShift)); yield return null; yield return null; InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.W));
            while (i < way.Length && Time.time - t0 < 75f) { Vector3 to = new Vector3(way[i].x, p.transform.position.y, way[i].y) - p.transform.position; if (to.magnitude < 3f) { i++; log.AppendLine("   point " + i + " after " + (Time.time - t0).ToString("0") + " s"); continue; } p.Face(Quaternion.LookRotation(to).eulerAngles.y, 0f); yield return null; }
            InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState()); log.AppendLine("trail walked: " + i + " of " + way.Length + " in " + (Time.time - t0).ToString("0") + " s, at " + p.transform.position);
        }

        IEnumerator HeliLost()
        {
            var m = MissionManager.Instance; foreach (var x in GuardAI.All) x.paused = true; foreach (var o in m.objectives) if (o.id != ObjectiveId.Extract) o.done = true; Vector3 at = m.objectives.First(x => x.id == ObjectiveId.Extract).marker.position + new Vector3(-16f, 0f, 6f); at.y = Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out RaycastHit q, 90f, Layers.World) ? q.point.y : 0f; Put(at, at + Vector3.forward); var h = ExtractionHeli.Instance; float t0 = Time.time; while (!h.Ready && Time.time - t0 < 25f) yield return null; Put(at, h.body.position + Vector3.up * 1.5f); yield return W(0.5f); yield return Shot("hl0");
            guns.weapons[2].owned = true; guns.Equip(2); yield return W(1.6f); guns.Current.magazine = 30; Buttons(false, true); yield return W(0.7f); for (int i = 0; i < 40; i++) { Buttons(true, true); Put(at, h.body.TransformPoint(new Vector3(0.6f, 3.15f, -0.8f))); yield return null; } Buttons(false, true); yield return W(0.3f); { bool any = Surface.Shot(p.cam.transform.position, p.cam.transform.forward, 200f, Layers.PlayerShot, out RaycastHit z); log.AppendLine("bullet meets " + (any ? z.collider.name + " at " + z.distance.ToString("0.0") + " m, layer " + z.collider.gameObject.layer : "nothing") + ", rounds left " + guns.Current.magazine); } log.AppendLine("a few rifle bullets: health " + h.Health.ToString("0.00")); Buttons(false, false);
            for (int i = 0; i < 5; i++) h.HitBlades(h.body.position + Vector3.up * 4f); log.AppendLine("5 in the blades, lost " + h.Lost); MissionManager.LastRuin = null; Explosion.At(h.body.position + new Vector3(3f, 0.5f, 0f), 7.5f, 260f, true); yield return W(0.4f); yield return Shot("hl1"); yield return W(1f); yield return Shot("hl2"); yield return W(3f); yield return Shot("hl3"); log.AppendLine("grenade: lost " + h.Lost + ", verdict " + MissionManager.LastRuin);
        }

/// A grenade beside one of every kind of thing.
        IEnumerator Everything()
        {
            GuardAI.Blind = true; foreach (var g in GuardAI.All) g.paused = true;
            DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; yield return W(1f);
            string Kind(Breakable b) { string s = b.name; int c = s.IndexOf(':'); return c > 0 ? s.Substring(0, c) : s; }
            var names = Breakable.All.Select(Kind).Distinct().OrderBy(x => x).ToArray(); var bad = new System.Collections.Generic.List<string>(); int shot = 0; float worst = 0f;
            foreach (string n in names)
            {
                var b = Breakable.All.FirstOrDefault(x => Kind(x) == n && !x.Touched && !x.Broken); if (!b) { log.AppendLine("   " + n + ": all of them already hit"); continue; }
                var skins = b.GetComponentsInChildren<MeshRenderer>(); if (skins.Length == 0) continue; Bounds box = skins[0].bounds; foreach (var r in skins) box.Encapsulate(r.bounds);
                // a free place to stand and a free place for the grenade
                Vector3 side = Vector3.forward, eye = box.center; float best = -1f;
                for (int a = 0; a < 16; a++) { Vector3 d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; Vector3 from = box.center + Vector3.up * 0.2f; float free = 7f; foreach (var h in Physics.RaycastAll(from, d, 7f, Layers.Solid, QueryTriggerInteraction.Ignore)) if (!h.collider.transform.IsChildOf(b.transform)) free = Mathf.Min(free, h.distance); if (free > best) { best = free; side = d; } }
                float reach = Vector3.Dot(box.extents, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z)));
                eye = box.center + side * Mathf.Max(reach + 1f, Mathf.Min(best - 0.5f, reach + 3.2f)); eye.y = box.min.y; if (Physics.Raycast(eye + Vector3.up * 0.8f, Vector3.down, out var g0, 6f, Layers.Solid)) eye.y = g0.point.y;
                Vector3 bomb = box.center + side * (reach + 0.45f); bomb.y = box.min.y + 0.25f;
                Put(eye, box.center); yield return W(0.25f); int litter = Litter.Count; Breakable.Slowest = 0f;
                Explosion.At(bomb, 7.5f, 0f, false); float slow = 0f; for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime) { slow = Mathf.Max(slow, Time.unscaledDeltaTime); yield return null; }
                yield return W(2.2f); Put(eye, box.center); yield return W(0.1f); yield return Shot("ev" + shot++.ToString("00"));
                worst = Mathf.Max(worst, slow); bool touched = !b || b.Touched; if (!touched) bad.Add(n);
                log.AppendLine((shot - 1).ToString("00") + " " + n + ": " + (!b || b.Broken ? "broken" : touched ? "damaged" : "NOTHING") + ", new pieces " + (Litter.Count - litter) + ", frame " + (slow * 1000f).ToString("0") + " ms, cutting " + Breakable.Slowest.ToString("0") + " ms");
                foreach (var f in FindObjectsByType<FireSpot>()) Destroy(f.gameObject);
                if (Time.realtimeSinceStartup - began > 395f) { log.AppendLine("no time for the rest"); break; }
            }
            log.AppendLine("kinds " + names.Length + ", not touched: " + (bad.Count == 0 ? "none" : string.Join(", ", bad)) + ", slowest frame " + (worst * 1000f).ToString("0") + " ms");
        }

/// Six men who all want to stand on one spot, and one of them gives up.
        IEnumerator Apart()
        {
            GuardAI.Blind = true; foreach (var x in GuardAI.All) x.paused = true; var men = Enumerable.Range(0, 6).Select(_ => Man()).ToArray(); DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; Vector3 at = new Vector3(20f, 0f, 1f); Put(at + new Vector3(0f, 0f, -9f), at + Vector3.up);
            for (int i = 0; i < 6; i++) Wake(men[i], at + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 5f, 0f); men[0].PutHandsUp(); men[0].GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; men[0].transform.position = at; foreach (var g in men) g.Alert(at);
            float t0 = Time.time, together = 0f, closest = 9f; while (Time.time - t0 < 14f) { yield return null; if (Time.time - t0 < 1.5f) continue; float near = 9f; for (int i = 0; i < 6; i++) for (int j = i + 1; j < 6; j++) near = Mathf.Min(near, Vector3.Distance(men[i].transform.position, men[j].transform.position)); closest = Mathf.Min(closest, near); if (near < 0.5f) together += Time.deltaTime; if (Time.time - t0 > 5f && men[1]) { } }
            yield return Shot("ap_0"); log.AppendLine("closest two men " + closest.ToString("0.00") + " m, inside each other for " + together.ToString("0.0") + " s of 12, states " + string.Join(" ", men.Select(m => m.State)));
        }

        /// The screens in Bengali and Hindi, and the objectives folded with Tab.
        /// Men shot in the back while they run, and in the chest while they stand. Nobody may kneel.
        IEnumerator Wounded()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; MissionManager.Invincible = true; DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour;
            Vector3 at = new Vector3(20f, 0f, 1f);
            for (int n = 0; n < 4; n++)
            {
                var g = Man(); bool run = n == 0, front = n == 1; Wake(g, at + Vector3.right * (run ? -5f : 0f), run ? 90f : front ? 180f : 0f); g.waypoints = new[] { at + Vector3.right * 40f };
                Put(at + new Vector3(1.4f, 0f, -3.4f), at + Vector3.up * 0.7f); yield return W(0.3f);
                if (run) { var ag = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); ag.speed = 5f; ag.SetDestination(at + Vector3.right * 40f); g.patrolSpeed = 5f; yield return W(1.1f); }
                Vector3 way = run ? g.transform.forward : front ? -g.transform.forward : n == 2 ? g.transform.forward : -g.transform.right;
                for (int k = 0; k < 6 && g.State != GuardState.Downed && !g.IsOut; k++) { float hp = g.maxHealth; g.TakeHit(n == 3 ? 60f : 150f, n == 3 ? BodyPart.Limb : BodyPart.Torso, way, g.body.Chest.position - way * 0.15f); yield return W(0.05f); if (g.IsOut) break; }
                log.AppendLine("man " + n + ": " + g.State + ", falls " + (g.body.FallSide > 0f ? "forward" : "back")); if (g.State != GuardState.Downed) continue;
                float t0 = Time.time, kneel = 0f, moved = 0f; Vector3 last = g.transform.position; int pic = 0; float[] when = { 0.15f, 0.45f, 0.9f, 3f, 6.5f, 8f, 9.5f, 13f };
                while (Time.time - t0 < 14f && g.State == GuardState.Downed)
                {
                    float t = Time.time - t0; float hips = g.body.Center.y - g.transform.position.y; if (t > 1f && hips > 0.42f) kneel += Time.deltaTime; moved += Vector3.Distance(last, g.transform.position); last = g.transform.position;
                    if (pic < when.Length && t > when[pic]) { Put(g.transform.position + new Vector3(0.9f, 0f, -2.3f), g.transform.position + Vector3.up * 0.2f); yield return null; yield return null; yield return Shot("wd" + n + "_" + pic++); }
                    yield return null;
                }
                Put(g.BodyPosition - Vector3.forward * 1.1f - Vector3.up * g.BodyPosition.y + Vector3.up * g.transform.position.y, g.BodyPosition); yield return W(0.2f); log.AppendLine("   above the ground " + kneel.ToString("0.0") + " s, dragged himself " + moved.ToString("0.0") + " m, prompt '" + hands.Prompt + "'");
                if (n == 0) { takedown.Begin(g, true, false); yield return W(0.7f); yield return Shot("wd_knife"); yield return W(1.6f); log.AppendLine("   end his suffering: out " + g.IsOut); }
            }
        }

        /// Doors blown off by grenades and barrels, from both sides, open and shut.
        IEnumerator DoorFall()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; MissionManager.Invincible = true; DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour;
            var doors = FindObjectsByType<SlidingDoor>().Where(d => d.transform.position.y > -1f).OrderBy(d => d.transform.position.x).ToArray(); int flat = 0, n = 0;
            foreach (var d in doors)
            {
                bool open = n % 3 == 2; if (open) { d.Set(true); yield return W(0.8f); }
                Vector3 mid = d.panel.GetComponent<Renderer>().bounds.center, side = Vector3.Cross(Vector3.up, d.transform.TransformDirection(d.travel).normalized) * (n % 2 == 0 ? 1f : -1f); float off = new[] { 1f, 2f, 3.2f, 4.4f }[n % 4];
                bool pic = n < 6; if (pic) { Vector3 eye = mid + side * 3.6f + d.transform.TransformDirection(d.travel).normalized * 1.5f; eye.y = 0.1f; if (Physics.CheckCapsule(eye + Vector3.up * 0.4f, eye + Vector3.up * 1.6f, 0.3f, Layers.World)) { eye = mid - side * 3.6f; eye.y = 0.1f; } Put(eye, mid); yield return null; }
                Explosion.At(new Vector3(mid.x, 0.4f, mid.z) + side * off, 7.5f, 260f); yield return W(0.35f); if (pic) yield return Shot("df" + n + "_0"); yield return W(1.6f);
                var rest = GameObject.Find("Rest of Sliding door"); float high = -1f; if (rest) { var b = rest.GetComponent<MeshRenderer>().bounds; high = b.size.y; if (high < 0.5f) flat++; rest.name = "seen"; }
                if (pic) yield return Shot("df" + n + "_1"); log.AppendLine("door " + n + (open ? " open" : " shut") + ", blast at " + off.ToString("0.0") + " m: broken " + d.GetComponent<Breakable>().Broken + ", lies " + high.ToString("0.00") + " m high"); n++; if (n >= 14) break;
            }
            log.AppendLine("flat on the ground: " + flat + " of " + n);
        }

        string States() => string.Join(", ", GuardAI.All.Where(x => !x.IsOut).GroupBy(x => x.State).Select(x => x.Key + " " + x.Count()));

        /// One rifle shot in the middle of nowhere, on a quiet night. Must be the first step.
        IEnumerator Loud(Difficulty d)
        {
            MissionManager.Invincible = true; GameSettings.Difficulty = d; guns.weapons[2].owned = true; guns.Equip(2); Vector3 at = new Vector3(-74f, 0f, -124f), hide = new Vector3(-74f, 0f, -170f); Put(at, at + Vector3.up * 1.6f + Vector3.forward); foreach (var g in GuardAI.All) { g.paused = false; g.body.speed = 0f; var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (a.enabled && a.isOnNavMesh) a.isStopped = false; } yield return W(1.8f);
            log.AppendLine(d + " before: " + States()); at = p.transform.position; yield return Click(false); yield return W(0.4f); Put(hide, at); yield return W(0.6f); yield return Shot("lo_" + d);
            for (int i = 0; i < 6; i++) { yield return W(i == 0 ? 3f : 6f); log.AppendLine("   " + (4 + i * 6) + " s after the shot: " + States() + ", within 40 m of it " + GuardAI.All.Count(x => x.Active && Vector3.Distance(x.transform.position, at) < 40f) + ", nearest " + GuardAI.All.Where(x => x.Active).Min(x => Vector3.Distance(x.transform.position, at)).ToString("0") + " m, fps " + (1f / Time.smoothDeltaTime).ToString("0")); }
            GameSettings.Difficulty = Difficulty.Normal;
        }

        /// A whistle behind a guard: what does the base make of it?
        IEnumerator Suspicion()
        {
            MissionManager.Invincible = true; foreach (var g in GuardAI.All) { g.paused = false; var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (a.enabled && a.isOnNavMesh) a.isStopped = false; }
            Put(new Vector3(-74f, 0f, -170f), Vector3.zero);
            foreach (Difficulty d in new[] { Difficulty.Normal, Difficulty.Veteran })
            {
                GameSettings.Difficulty = d; var g = Man(); while (g.State != GuardState.Patrol) g = Man(); Vector3 at = g.transform.position + g.transform.right * 7f; g.Hear(at, 17f); float t0 = Time.time; string line = ""; log.AppendLine(g.name + " at " + g.transform.position + ", others within 48 m: " + GuardAI.All.Count(x => x != g && x.State == GuardState.Patrol && !x.holdPosition && !x.seated && x.transform.position.y > -3f && Vector3.Distance(x.transform.position, at) < 48f)); for (int q = 0; q < 12; q++) { yield return W(0.5f); line += g.State.ToString()[0] + "" + GuardAI.All.Count(x => x.State == GuardState.Search) + " "; } line += "|";
                for (int i = 0; i < 9; i++) { yield return W(5f); line += " " + g.State + "/" + GuardAI.All.Count(x => x.State == GuardState.Search || x.State == GuardState.Investigate); }
                log.AppendLine(d + ", every 5 s, him / how many search:" + line); foreach (var x in GuardAI.All) if (x.State == GuardState.Search) x.CheckOn(x.transform.position); yield return W(1f);
            }
            GameSettings.Difficulty = Difficulty.Normal;
        }

        IEnumerator TowerTime()
        {
            GuardAI.Blind = false; MissionManager.Invincible = true; foreach (var x in GuardAI.All) x.paused = true; DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; int n = 0;
            foreach (Difficulty d in new[] { Difficulty.Normal, Difficulty.Hard, Difficulty.Veteran })
            {
                GameSettings.Difficulty = d; var s = GuardAI.All.Where(x => x.type == GuardType.Sniper && x.holdPosition).ElementAt(n++); Vector3 at = default;
                for (int a = 0; a < 72; a++) { at = s.transform.position + Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward * 45f; if (!Physics.Raycast(new Vector3(at.x, 40f, at.z), Vector3.down, out var h, 60f, Layers.World) || h.point.y > 0.6f || Physics.Linecast(s.eye.position, h.point + Vector3.up * 1.5f, Layers.World)) continue; at = h.point; break; }
                Put(at, s.transform.position); s.paused = false; while (s.Awareness < 0.02f) yield return null; float t0 = Time.time; while (s.State != GuardState.Combat && Time.time - t0 < 20f) yield return null; float t1 = Time.time; MissionManager.Absorbed = 0f; while (MissionManager.Absorbed <= 0f && Time.time - t1 < 20f) yield return null;
                log.AppendLine(d + ": sniper sure after " + (t1 - t0).ToString("0.0") + " s, bullet " + (Time.time - t1).ToString("0.0") + " s later"); s.paused = true;
            }
            GameSettings.Difficulty = Difficulty.Normal;
        }

        IEnumerator Tough()
        {
            MissionManager.Invincible = true; foreach (var g in GuardAI.All) g.paused = true;
            foreach (Difficulty d in new[] { Difficulty.Normal, Difficulty.Hard, Difficulty.Veteran })
            {
                GameSettings.Difficulty = d; GuardAI.Blind = true;
                var men = Enumerable.Range(0, 3).Select(_ => Man()).ToArray(); var shots = new int[3];
                for (int i = 0; i < 3; i++) { float dmg = i == 0 ? 46f : i == 1 ? 42f : 46f, pierce = i == 0 ? 0.3f : 0f; men[i].paused = false; while (men[i].Active && shots[i] < 40) { men[i].TakeHit(dmg, i == 2 ? BodyPart.Head : BodyPart.Torso, men[i].transform.forward, men[i].body.Chest.position, pierce); shots[i]++; } }
                log.AppendLine(d + ": AK in the vest " + shots[0] + ", pistol in the vest " + shots[1] + ", in the head " + shots[2] + " (" + men[2].State + ")");
            }
            GuardAI.Blind = false;
            // the camera
            foreach (Difficulty d in new[] { Difficulty.Normal, Difficulty.Veteran })
            {
                GameSettings.Difficulty = d; var cam = SecurityCamera.All.FirstOrDefault(c => !c.Broken && c.lens.position.y < 8f); if (!cam) break; float seen = 0f, report = 0f, t0 = Time.time; int al = 0;
                while (Time.time - t0 < 14f) { Vector3 at = cam.lens.position + Vector3.ProjectOnPlane(cam.lens.forward, Vector3.up).normalized * 6f; at.y = 0.05f; Put(at, cam.lens.position); yield return null; if (cam.Awareness > 0.02f && seen == 0f) seen = Time.time; if (cam.Countdown > 0f && report == 0f) report = Time.time; if (report > 0f && cam.Countdown < 0f) { al = 1; break; } }
                log.AppendLine("camera on " + d + ": spotted after " + (report - seen).ToString("0.0") + " s, alarm " + (al == 1 ? (Time.time - report).ToString("0.0") + " s later" : "never")); Put(new Vector3(-74f, 0f, -170f), Vector3.zero); AlarmSystem.Instance.StopAllCoroutines(); yield return W(3f);
            }
            // veteran bullets
            GameSettings.Difficulty = Difficulty.Veteran; DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; { var g = Man(); Vector3 at = new Vector3(20f, 0f, 1f); Put(at, at + Vector3.forward * 9f); Wake(g, at + Vector3.forward * 9f, 180f); MissionManager.Absorbed = 0f; float t0 = Time.time, was = 0f, first = 0f; string all = ""; int hits = 0; while (Time.time - t0 < 12f && MissionManager.Absorbed < 100f) { yield return null; if (MissionManager.Absorbed > was) { if (first == 0f) first = Time.time; hits++; all += " " + (MissionManager.Absorbed - was).ToString("0"); was = MissionManager.Absorbed; } } log.AppendLine("Veteran, one rifleman at 9 m: dead after " + hits + " hits (" + all + "), " + (Time.time - t0).ToString("0.0") + " s after he saw you, " + (Time.time - first).ToString("0.0") + " s after the first hit"); g.paused = true; g.Kill(Vector3.zero, false, true); }
            // the shot that everyone hears
            foreach (Difficulty d in new[] { Difficulty.Normal, Difficulty.Hard })
            {
                GameSettings.Difficulty = d; Vector3 at = new Vector3(-40f, 0f, -120f); GuardAI.Blind = false; Put(at, at + Vector3.forward * 10f); foreach (var g in GuardAI.All) g.paused = false; yield return W(1f);
                guns.weapons[2].owned = true; guns.Equip(2); yield return W(1.6f); string S() => string.Join(", ", GuardAI.All.Where(x => !x.IsOut).GroupBy(x => x.State).Select(x => x.Key + " " + x.Count())); log.AppendLine(d + " before: " + S()); yield return Click(false); yield return W(0.8f); yield return Shot("to_" + d); yield return W(4.2f); log.AppendLine("   5 s after one AK shot: " + S());
                Put(new Vector3(-74f, 0f, -170f), at); yield return W(24f); int close = GuardAI.All.Count(x => x.Active && Vector3.Distance(x.transform.position, at) < 35f); log.AppendLine("   29 s after: " + S() + ", within 35 m of the place: " + close + ", fps " + (1f / Time.smoothDeltaTime).ToString("0"));
            }
            GameSettings.Difficulty = Difficulty.Normal;
        }

        IEnumerator ShadeProbe()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; DayCycle.Instance.shift += 12.5f - DayCycle.Instance.Hour; guns.weapons[2].owned = true; guns.Equip(2); yield return W(2f);
            Vector3 sun = RenderSettings.sun.transform.forward, flat = new Vector3(sun.x, 0f, sun.z).normalized; Vector3 at = new Vector3(20f, 0f, 1f); Put(at, at + Quaternion.Euler(0f, 70f, 0f) * flat * 6f + Vector3.up); yield return W(0.6f);
            var gs = p.weaponCamera.GetComponent<GunShade>(); yield return Shot("sp_on"); gs.enabled = false; yield return W(0.2f); yield return Shot("sp_off"); gs.enabled = true;
            int n = 0; foreach (var (f, s) in new[] { (0.25f, 1.3f), (0.4f, 1.6f) }) { GunShade.Fill = f; GunShade.Sun = s; yield return W(0.2f); yield return Shot("sp_v" + n++); } GunShade.Fill = 0.2f; GunShade.Sun = 1.5f;
            Put(at, at - flat * 6f + Vector3.up); yield return W(0.4f); yield return Shot("sp_face"); guns.Equip(1); yield return W(1.8f); Put(at, at + Quaternion.Euler(0f, -60f, 0f) * flat * 6f + Vector3.up); yield return W(0.4f); yield return Shot("sp_sn");
        }

        IEnumerator GunShadeTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true; MissionManager.Invincible = true; Vector3 at = new Vector3(20f, 0f, 1f);
            foreach (float hour in new[] { 12.5f, 2.2f })
            {
                DayCycle.Instance.shift += hour - DayCycle.Instance.Hour; yield return W(1f); Vector3 sun = RenderSettings.sun ? RenderSettings.sun.transform.forward : Vector3.forward; sun.y = 0f; sun.Normalize();
                for (int i = 0; i < 6; i++) { guns.weapons[i].owned = true; guns.Equip(i); yield return W(1.7f); Put(at, at + sun * 4f - Vector3.up * 0.6f); yield return W(0.4f); yield return Shot("gs" + (hour < 5f ? "n" : "d") + i); if (i == 2) { Put(at, at + Quaternion.Euler(0f, 90f, 0f) * sun * 6f + Vector3.up * 1.5f); yield return W(0.3f); yield return Shot("gs" + (hour < 5f ? "n" : "d") + "_side"); } }
                if (hour > 5f)
                {
                    // seen from the side: she holds the gun, and so does her shadow
                    var man = Man(); Wake(man, at + sun * 1.5f + Quaternion.Euler(0f, 90f, 0f) * sun * 2.2f, Quaternion.LookRotation(sun).eulerAngles.y + 40f); man.paused = true;
                    foreach (int i in new[] { 0, 2, 1, 4 })
                    {
                        guns.Equip(i); yield return W(1.7f); Put(at, at + sun * 10f); Buttons(false, i == 2); yield return W(0.8f); if (i == 0) { Put(at, at + sun * 1.8f); yield return W(0.2f); yield return Shot("gs_own"); Put(at, at + sun * 10f); yield return W(0.2f); }
                        var spy = new GameObject("Spy").AddComponent<Camera>(); spy.depth = 20; spy.cullingMask = ~(1 << Layers.FirstPerson); PlanarReflection.Viewer = spy; spy.transform.position = at + Quaternion.Euler(0f, -90f, 0f) * sun * 2.8f + sun * 0.4f + Vector3.up * 2.3f; spy.transform.LookAt(at + sun * 0.7f + Vector3.up * 0.55f); yield return W(0.3f); yield return Shot("gs_spy" + i); PlanarReflection.Viewer = null; Destroy(spy.gameObject); yield return null;
                    }
                    Buttons(false, false); guns.Equip(2); yield return W(1.7f); Put(at, at + sun * 2.4f); yield return W(0.3f); yield return Shot("gs_own2");
                }
                log.AppendLine(hour + ": fps " + (1f / Time.smoothDeltaTime).ToString("0"));
            }
        }

        /// Everything that looks like a fuel barrel must be one. Then a real shot at the ones by the helipad, and the whole row goes.
        IEnumerator Barrels()
        {
            GuardAI.Blind = true; foreach (var x in GuardAI.All) x.paused = true; MissionManager.Invincible = true; DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour;
            var red = FindObjectsByType<MeshRenderer>().Where(r => r.sharedMaterials.Any(m => m && m.name.StartsWith("BarrelRed"))).ToArray(); var fake = red.Where(r => !r.GetComponentInParent<ExplosiveBarrel>()).ToArray();
            log.AppendLine("red barrels " + red.Length + ", that cannot explode " + fake.Length + " " + string.Join(" ", fake.Select(r => r.name + r.transform.position.ToString("0"))));
            guns.weapons[1].owned = true; Vector3 pad = new Vector3(163.4f, 0f, 7.2f); int n = 0;
            foreach (var b in FindObjectsByType<ExplosiveBarrel>().OrderBy(b => Vector3.Distance(b.transform.position, pad)).ToArray())
            {
                if (!b) continue; Vector3 at = b.transform.position + Vector3.up * 0.5f; var row = FindObjectsByType<ExplosiveBarrel>().Where(o => Vector3.Distance(o.transform.position, b.transform.position) < 3f).ToArray(); bool got = false;
                for (int a = 0; a < 36 && !got; a++) { Vector3 from = at + Quaternion.Euler(0f, a * 10f, 0f) * Vector3.forward * 11f; if (!Physics.Raycast(from + Vector3.up * 5f, Vector3.down, out var g, 9f, Layers.World) || Physics.Linecast(g.point + Vector3.up * 1.66f, at, out var hit, Layers.World) && hit.collider.GetComponentInParent<ExplosiveBarrel>() != b) continue; got = true; Put(g.point, at); }
                if (!got) { log.AppendLine("no clear shot at " + at.ToString("0")); if (++n >= 9) break; continue; }
                yield return W(0.4f); if (n == 0) yield return Shot("ba_0"); yield return Click(false); yield return W(0.45f); if (n == 0) yield return Shot("ba_1"); yield return W(1.6f); log.AppendLine("barrels at " + at.ToString("0") + ": " + row.Length + ", left after one bullet " + row.Count(o => o)); if (++n >= 9) break;
            }
        }

        /// A real grenade between men who sit, at every place where men sit.
        IEnumerator AtTable()
        {
            GuardAI.Blind = true; int n = 0; var left = GuardAI.All.Where(x => x.seated && x.Active).ToList();
            while (left.Count > 0 && n < 8 )
            {
                var a = left[0]; var near = left.Where(x => Vector3.Distance(x.transform.position, a.transform.position) < 6f).ToArray(); left.RemoveAll(x => near.Contains(x));
                Vector3 mid = near.Aggregate(Vector3.zero, (s, x) => s + x.transform.position) / near.Length; if (near.Length == 1) mid += a.transform.forward * 1.2f;
                Vector3 see = mid + new Vector3(2.6f, 0f, 2.6f); Put(see, mid + Vector3.up * 0.7f); p.Heal(999f); yield return W(0.6f); yield return Shot("tb" + n + "_0");
                var was = near.Select(x => x.type + " " + Vector3.Distance(x.BodyPosition, mid + Vector3.up * 0.3f).ToString("0.0") + " m").ToArray();
                Put(mid + new Vector3(0f, 0f, 40f), mid); yield return null;
                // a real one, on the floor a few metres away
                Vector3 floor = near.Average(x => x.transform.position.y) * Vector3.up, lie = mid; float off = 1f + n * 1.15f;
                for (int k = 0; k < 24; k++) { Vector3 to = mid + Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward * off; to.y = floor.y + 0.25f; if (!Physics.CheckSphere(to, 0.12f, Layers.World) && !Physics.Linecast(to + Vector3.up, a.HeadPosition, Layers.World)) { lie = to; break; } }
                var bomb = Instantiate(Fx.Lib.grenadePrefab, lie + Vector3.up * 0.5f, Quaternion.identity); string during = ""; float t0 = Time.time;
                while (bomb) { yield return W(0.5f); during += " " + near[0].State + (near[0].seated ? "(sits)" : ""); if (Time.time - t0 > 6f) break; }
                was[0] += " off " + off.ToString("0.0") + during; yield return W(1.2f); Put(see, mid + Vector3.up * 0.7f); yield return W(0.8f); yield return Shot("tb" + n + "_1");
                log.AppendLine("table " + n + " at " + mid.ToString("0") + ": " + string.Join(", ", near.Select((x, i) => was[i] + " " + x.State + (x.body.InPieces ? " in pieces" : ""))));
                n++;
            }
        }

        IEnumerator Letters()
        {
            foreach (var x in GuardAI.All) x.paused = true; var was = Loc.Current; int k = 0;
            foreach (var l in new[] { Language.Bengali, Language.Hindi, Language.English }) { Loc.Use(l); Hud.Message("A guard is running for an alarm tower. Stop him!"); yield return W(0.5f); yield return Shot("le" + k + "_play"); yield return Press(Key.M); yield return W(0.4f); yield return Shot("le" + k + "_map"); yield return Press(Key.M); yield return W(0.3f); yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.4f); yield return Shot("le" + k + "_pause"); yield return Press(Key.Escape); yield return new WaitForSecondsRealtime(0.3f); k++; }
            yield return Press(Key.Tab); yield return W(0.3f); yield return Shot("le_tab"); log.AppendLine("folded " + Hud.GoalsHidden); yield return Press(Key.Tab); yield return W(0.3f); log.AppendLine("folded " + Hud.GoalsHidden); Loc.Use(was);
            Vector3 stood = p.transform.position; Put(stood + Vector3.down * 30f, stood); yield return W(4f); log.AppendLine("under the ground: back up after a fall " + (Vector3.Distance(p.transform.position, stood) < 2f) + "  health " + p.Health.ToString("0")); 
        }

        /// Real shots with the sniper rifle at computers and lamps.
        IEnumerator Bullets()
        {
            GuardAI.Blind = true; foreach (var g in GuardAI.All) g.paused = true; MissionManager.LastRuin = null;
            guns.weapons[1].owned = true; guns.Equip(1); yield return W(2f);
            IEnumerator Fire(Vector3 at) { guns.Current.magazine = 5; Buttons(false, true); yield return W(0.7f); p.Face(Quaternion.LookRotation(at - p.cam.transform.position).eulerAngles.y, Mathf.DeltaAngle(0f, Quaternion.LookRotation(at - p.cam.transform.position).eulerAngles.x)); yield return W(0.15f); yield return Click(true); yield return W(0.25f); Buttons(false, false); yield return W(1.9f); }
            var desks = Breakable.All.Where(x => x.stuff == Stuff.Electronics && x.name == "Desk" && x.transform.position.y > -1f).ToArray(); int n = 0;
            foreach (var d in desks)
            {
                Vector3 stand = d.transform.TransformPoint(new Vector3(0.1f, 0f, -1.9f)); if (Physics.CheckCapsule(stand + Vector3.up * 0.5f, stand + Vector3.up * 1.6f, 0.3f, Layers.Solid)) continue;
                Vector3 look = d.transform.TransformPoint(n == 0 ? new Vector3(0.12f, 1.12f, 0.1f) : new Vector3(0.69f, 0.98f, 0f)); Put(stand, look); yield return W(0.4f); yield return Shot("bu" + n + "_0"); yield return Fire(look); yield return Fire(look + d.transform.right * 0.08f); Put(d.transform.TransformPoint(new Vector3(0.1f, 0f, -1.35f)), d.transform.TransformPoint(new Vector3(0.2f, 1f, 0.1f))); yield return W(0.5f); yield return Shot("bu" + n + "_1");
                log.AppendLine((n == 0 ? "screen" : "case") + " shot: dead " + d.Dead + ", broken " + d.Broken + ", desk still drawn " + d.GetComponentInChildren<MeshRenderer>().enabled); if (++n == 2) break;
            }
            var pc = Breakable.All.First(x => x.mission); Vector3 s2 = pc.transform.TransformPoint(new Vector3(0.1f, 0f, -1.7f)); Vector3 l2 = pc.transform.TransformPoint(new Vector3(0.05f, 1.12f, 0.1f)); Put(s2, l2); yield return W(0.3f); yield return Fire(l2); log.AppendLine("mission computer, first bullet: dead " + pc.Dead + ", verdict " + MissionManager.LastRuin); yield return Fire(l2 + pc.transform.right * 0.1f); yield return W(2.5f); yield return Shot("bu2_1"); log.AppendLine("second bullet: dead " + pc.Dead + ", verdict " + MissionManager.LastRuin);
            foreach (string kind in new[] { "Wall lamp", "Ceiling lamp", "Bunker lamp", "LampPost" })
            {
                int hit = 0, tried = 0;
                foreach (var l in StealthLight.All.Where(x => x.name == kind || x.transform.parent && x.transform.parent.name == kind).ToArray())
                {
                    if (tried >= 6) break; Vector3 at = l.bulb ? l.bulb.bounds.center : l.transform.position; bool got = false;
                    for (int a = 0; a < 24 && !got; a++) { Vector3 from = at + Quaternion.Euler(0f, a * 15f, 0f) * Vector3.forward * (kind == "Wall lamp" || kind == "LampPost" ? 22f : 3f); from.y = at.y - 1.4f; if (Physics.Raycast(from + Vector3.up * 2f, Vector3.down, out var gr, 60f, Layers.Solid)) from.y = gr.point.y; if (Physics.Linecast(from + Vector3.up * 1.7f, at + (from - at).normalized * 0.5f, Layers.World)) continue; got = true; Put(from, at); }
                    if (!got) continue; tried++; yield return W(0.4f); yield return Fire(at); if (l.Shot) hit++; if (tried == 1) yield return Shot("bu_" + kind.Replace(" ", ""));
                }
                log.AppendLine(kind + ": broken " + hit + " of " + tried);
            }
        }

        IEnumerator RiseTest()
        {
            var g = GuardAI.All.Where(x => x.asleep && x.transform.position.y > -3f).OrderByDescending(x => x.transform.position.x).First(); foreach (var x in GuardAI.All) x.paused = x != g; Vector3 bed = g.transform.position, side = g.bedside;
            Vector3 eye = bed + (side - bed).normalized * 2.6f + Vector3.Cross(Vector3.up, side - bed).normalized * 1.6f; Put(eye, bed + Vector3.up * 0.9f); GuardAI.Blind = true; yield return W(0.6f); yield return Shot("ri_00");
            g.Hear(g.transform.position + (side - bed).normalized * 6f, 20f); float t0 = Time.time, low = 9f, high = 0f; int i = 1; Vector3 last = g.body.Center; float jump = 0f;
            while (Time.time - t0 < 3.4f) { yield return null; Vector3 c = g.body.Center; if (Time.time - t0 > 0.1f) jump = Mathf.Max(jump, Vector3.Distance(c, last)); last = c; low = Mathf.Min(low, c.y); high = Mathf.Max(high, c.y); if (Time.time - t0 > i * 0.28f && i < 12) yield return Shot("ri_" + i++.ToString("00")); }
            log.AppendLine("got up " + !g.Rising + ", state " + g.State + ", hips between " + low.ToString("0.00") + " and " + high.ToString("0.00") + " m, biggest step in a frame " + (jump * 100f).ToString("0") + " cm");
        }

        /// The sniper notices you and you vanish: his eyes must stay where you were.
        IEnumerator Stare()
        {
            GuardAI.Blind = false; foreach (var x in GuardAI.All) x.paused = true; var s = GuardAI.All.First(x => x.type == GuardType.Sniper && x.holdPosition); DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; s.paused = false;
            Vector3 at = default; for (int a = 0; a < 72; a++) { at = s.transform.position + Quaternion.Euler(0f, a * 5f, 0f) * Vector3.forward * 45f; if (!Physics.Raycast(new Vector3(at.x, 40f, at.z), Vector3.down, out var h, 60f, Layers.World) || h.point.y > 0.6f || Physics.Linecast(s.eye.position, h.point + Vector3.up * 1.5f, Layers.World)) continue; at = h.point; break; }
            Put(at, s.transform.position); float w = Time.time; while (s.Awareness < 0.35f && Time.time - w < 40f) yield return null; log.AppendLine("noticed " + s.Awareness.ToString("0.00") + " after " + (Time.time - w).ToString("0.0") + " s"); Vector3 dir = at - s.transform.position; dir.y = 0f;
            Put(new Vector3(-74f, 0f, -170f), s.transform.position); float gone = Time.time, off = 0f, zero = -1f; float next = 1f;
            while (Time.time - gone < 45f) { yield return null; float t = Time.time - gone; if (zero < 0f && t > 1.5f) off = Mathf.Max(off, Vector3.Angle(s.transform.forward, dir)); if (t > next) { next += 4f; log.AppendLine("   " + t.ToString("0") + " s: meter " + s.Awareness.ToString("0.00") + ", " + s.State + ", looks " + Vector3.Angle(s.transform.forward, dir).ToString("0") + " degrees away"); } if (zero < 0f && s.Awareness <= 0.02f) { zero = t; next = t + 3f; } if (zero > 0f && t > zero + 9f) break; }
            log.AppendLine("meter at zero after " + zero.ToString("0") + " s, until then he looked at most " + off.ToString("0") + " degrees away");
        }

        IEnumerator MarksTest()
        {
            GuardAI.Blind = false; foreach (var x in GuardAI.All) x.paused = true; var men = Enumerable.Range(0, 3).Select(_ => Man()).ToArray(); DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour;
            Vector3 at = new Vector3(20f, 0f, 1f); Put(at, at + Vector3.forward * 10f); for (int i = 0; i < 3; i++) Wake(men[i], at + Quaternion.Euler(0f, -40f + i * 40f, 0f) * Vector3.forward * 16f, 180f);
            float t0 = Time.time, shown = 0f; int most = 0; bool pic = false; while (Time.time - t0 < 11f) { yield return null; if (Hud.MarksShown > 0) { shown += Time.deltaTime; most = Mathf.Max(most, Hud.MarksShown); if (!pic && Time.time - t0 > 0.8f) { pic = true; yield return Shot("mk_0"); } } }
            yield return Shot("mk_1"); log.AppendLine("marks on the screen for " + shown.ToString("0.0") + " s of 11, at most " + most + " at once, states " + string.Join(" ", men.Select(m => m.State)) + ", now " + Hud.MarksShown);
        }

        IEnumerator RainTest()
        {
            foreach (var g in GuardAI.All) g.paused = true; var w = Weather.Instance; var pc = FindObjectsByType<CctvComputer>().First(c => c.job == HackJob.Cameras);
            Put(new Vector3(0f, 0f, -90f), Vector3.zero); yield return W(1.5f); float open = w.RainHeard; Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(1.5f); float inside = w.RainHeard;
            yield return Hack(HackJob.Cameras, null); float t = Time.time + 5f; while (!pc.GetComponentInChildren<HackScreen>().Live && Time.time < t) yield return null; float loud = 0f; for (int i = 0; i < 6; i++) { FindAnyObjectByType<HackScreen>().Show(i); yield return W(0.8f); loud = Mathf.Max(loud, w.RainHeard); }
            log.AppendLine("live " + pc.GetComponentInChildren<HackScreen>().Live); pc.Leave(); yield return OffPc(); yield return W(1f); log.AppendLine("rain outside " + open.ToString("0.000") + ", inside " + inside.ToString("0.000") + ", loudest while watching the cameras " + loud.ToString("0.000"));
        }

        IEnumerator PhotoTest()
        {
            foreach (var g in GuardAI.All) g.paused = true; var t = FindObjectsByType<BunkerTask>().First(x => x.objective == ObjectiveId.Plans); Vector3 at = t.transform.position + t.transform.forward * -1.2f; at.y = t.transform.position.y - 0.9f; Put(at, t.transform.position); yield return W(1.2f); log.AppendLine("prompt " + hands.Prompt);
            t.Use(p); for (int i = 0; i < 16; i++) { yield return Shot("ph" + i.ToString("00")); yield return W(0.33f); } yield return W(0.8f);
            log.AppendLine("plans done " + MissionManager.Instance.objectives.First(x => x.id == ObjectiveId.Plans).done + ", busy " + BunkerTask.Busy + ", gun back " + guns.Current.model.gameObject.activeSelf + ", phone away " + !guns.phone.gameObject.activeSelf);
        }

        IEnumerator MapKey()
        {
            foreach (var g in GuardAI.All) g.paused = true; yield return Shot("mp_play"); yield return Press(Key.M); yield return W(0.6f); yield return Shot("mp_0"); for (int i = 0; i < 6; i++) { Buttons(false, false, -120f); yield return null; Buttons(false, false); yield return null; } yield return W(0.3f); yield return Shot("mp_1");
            foreach (var l in new[] { Language.Hindi, Language.Bengali }) { Loc.Use(l); yield return W(0.4f); yield return Shot("mp_" + l); } Loc.Use(Language.English); yield return Press(Key.M);
        }

        IEnumerator Manual()
        {
            foreach (var g in GuardAI.All) g.paused = true; var pc = FindObjectsByType<CctvComputer>().First(c => c.sentry); Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(0.6f);
            pc.Use(p); float w = Time.time + 9f; while (!HackScreen.Open && Time.time < w) yield return null; yield return W(0.5f); var ui = pc.GetComponentInChildren<HackScreen>(); for (int g = 0; g < 3; g++) { ui.PickLine(ui.Puzzle.LineOf(g)); yield return W(0.2f); ui.PickOption(ui.Puzzle.goals[g].right); yield return W(0.2f); }
            w = Time.time + 6f; while (!pc.GetComponentInChildren<HackScreen>().Live && Time.time < w) yield return null; yield return W(0.8f); yield return Shot("mn_ask"); log.AppendLine("chosen " + SentryGun.Chosen + ", fires by itself " + SentryGun.Automatic);
            yield return Press(Key.Digit2); yield return W(0.4f); yield return Shot("mn_manual"); log.AppendLine("after 2: chosen " + SentryGun.Chosen + ", automatic " + SentryGun.Automatic);
            var s = SentryGun.All.First(x => !x.Broken && x != ui.Gun); var man = Man(); Wake(man, s.transform.position + s.transform.forward * 12f, 0f); man.paused = true; float hp = man.Life; yield return W(5f); log.AppendLine("manual, a guard 12 m in front for 5 s: health " + hp + " -> " + man.Life);
            yield return Press(Key.Digit1); yield return W(0.4f); yield return Shot("mn_auto"); yield return W(5f); pc.Leave(); yield return OffPc(); yield return W(0.8f); log.AppendLine("automatic " + SentryGun.Automatic + ": health " + man.Life + ", state " + man.State);
        }

        /// A dead man on the tiled bunker floor, filmed while the pool grows.
        IEnumerator PoolTest()
        {
            foreach (var g in GuardAI.All) g.paused = true; var m = GuardAI.All.First(x => x.transform.position.y < -3f && x.Active && !x.asleep && !x.seated); var plans = FindObjectsByType<BunkerTask>().First(x => x.objective == ObjectiveId.Plans).transform;
            Vector3 at = plans.position + plans.right * -2.6f; at.y = plans.position.y - 0.9f; var a = m.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.enabled = false; m.transform.position = at; Put(at + plans.forward * -1.9f, at + Vector3.up * 0.3f); yield return W(0.5f);
            m.TakeHit(500f, BodyPart.Torso, plans.forward, m.body.Center, 0f); m.TakeHit(500f, BodyPart.Torso, plans.forward, m.body.Center + Vector3.up * 0.1f, 0f);
            for (int i = 0; i < 9; i++) { yield return W(i < 3 ? 1.2f : 3f); yield return Shot("pb" + i); if (i > 4) { Put(at + plans.forward * -1.9f + plans.right * (0.03f * i), at + Vector3.up * 0.1f); } } log.AppendLine("pools " + FindObjectsByType<GrowingPool>().Length + ", state " + m.State);
        }

        /// Six men against you in the open: how long does anybody crouch without doing something?
        IEnumerator Brawl()
        {
            GuardAI.Blind = false; foreach (var x in GuardAI.All) x.paused = true; var men = Enumerable.Range(0, 6).Select(_ => Man()).ToArray(); DayCycle.Instance.shift += 11f - DayCycle.Instance.Hour; Vector3 at = new Vector3(20f, 0f, 1f); Put(at, at + Vector3.forward * 10f);
            for (int i = 0; i < 6; i++) Wake(men[i], at + Quaternion.Euler(0f, -75f + i * 30f, 0f) * Vector3.forward * 17f, 180f); var low = new float[6]; var longest = new float[6]; int hurt = 0; float t0 = Time.time, nextHit = 6f; int pic = 0; var ends = new System.Collections.Generic.List<string>();
            while (Time.time - t0 < 60f)
            {
                yield return null; float t = Time.time - t0;
                for (int i = 0; i < 6; i++) { var g = men[i]; bool idle = g.Active && g.body.Crouched > 0.5f; low[i] = idle ? low[i] + Time.deltaTime : 0f; if (low[i] > longest[i]) longest[i] = low[i]; }
                if (t > nextHit) { nextHit += 3.5f; var g = men.FirstOrDefault(x => x.Active); if (g) { g.TakeHit(70f, hurt % 2 == 0 ? BodyPart.Limb : BodyPart.Torso, (g.transform.position - p.transform.position).normalized, g.body.Center); hurt++; ends.Add(g.State.ToString()); } }
                if (t > pic * 8f + 4f) yield return Shot("fg" + pic++);
            }
            log.AppendLine("longest time low while still fighting: " + string.Join(", ", longest.Select(x => x.ToString("0.0"))) + " s"); log.AppendLine("after each hit: " + string.Join(", ", ends)); log.AppendLine("at the end: " + string.Join(", ", men.Select(m => m.State)));
        }

/// Walks up to everything that can be picked up.
        IEnumerator Supplies()
        {
            foreach (var g in GuardAI.All) g.paused = true;
            var all = FindObjectsByType<SupplyPickup>(); int fine = 0, pic = 0;
            foreach (var x in all)
            {
                if (!x || !x.Available) continue;
                Vector3 at = x.transform.position; bool got = false; string saw = "";
                for (int k = 0; k < 16 && !got; k++)
                {
                    Vector3 spot = at + Quaternion.Euler(0f, k * 45f, 0f) * -x.transform.forward * (k < 8 ? 1.1f : 0.9f); if (k < 8) Ground(ref spot); else { spot.y = at.y + 0.3f; if (Physics.Raycast(spot, Vector3.down, out RaycastHit under, 3f, Layers.World)) spot = under.point; }
                    Put(spot, at); yield return W(0.12f); got = hands.Prompt.Contains(x.prompt); if (hands.Prompt.Length > 0) saw = hands.Prompt;
                }
                if (got) { fine++; continue; }
                log.AppendLine("cannot take " + x.name + " / " + x.prompt + " at " + at + ", saw '" + saw + "'"); if (pic < 6) yield return Shot("su" + pic++);
            }
            log.AppendLine("supplies " + all.Length + ", can be taken " + fine);
        }

        IEnumerator Herself()
        {
            foreach (var x in GuardAI.All) x.paused = true; foreach (float hour in new[] { 10f, 2f }) { DayCycle.Instance.shift += hour - DayCycle.Instance.Hour; Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f)); yield return W(2f); foreach (float down in new[] { 25f, 50f, 78f }) { p.Face(100f, down); yield return W(0.4f); yield return Shot("me" + hour + "_" + down); } }
            p.Face(100f, 60f); InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.W)); yield return W(1f); yield return Shot("me_walk"); InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState()); yield return Press(Key.C); yield return W(0.8f); yield return Shot("me_crouch"); yield return Press(Key.C); yield return W(0.8f);
            var spy = new GameObject("Spy").AddComponent<Camera>(); spy.depth = 20; spy.cullingMask = ~(1 << Layers.FirstPerson); PlanarReflection.Viewer = spy; Vector3 her = p.transform.position; foreach (var (a, d, h) in new[] { (100f, 2.6f, 1.4f), (60f, 1.0f, 1.62f), (280f, 2.6f, 1.5f) }) { Vector3 at = her + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d + Vector3.up * h; spy.transform.SetPositionAndRotation(at, Quaternion.LookRotation(her + Vector3.up * (d < 1.5f ? 1.55f : 1.0f) - at)); spy.fieldOfView = d < 1.5f ? 34f : 50f; yield return W(0.3f); yield return Shot("me_spy" + a); } PlanarReflection.Viewer = null; Destroy(spy.gameObject);
        }

        IEnumerator FocusTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; guns.weapons[2].owned = true; guns.Equip(2); yield return W(1.6f); Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f));
            foreach (bool slow in new[] { false, true })
            {
                if (slow) { yield return Press(Key.CapsLock); yield return new WaitForSecondsRealtime(0.5f); }
                guns.Current.magazine = 30; float t0 = Time.realtimeSinceStartup; Buttons(true, false); yield return new WaitForSecondsRealtime(1.5f); Buttons(false, false); log.AppendLine((slow ? "focus" : "normal") + ": time " + Time.timeScale.ToString("0.00") + ", " + (30 - guns.Current.magazine) + " shots in " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s"); yield return new WaitForSecondsRealtime(0.4f);
            }
            yield return Press(Key.CapsLock); yield return new WaitForSecondsRealtime(1f); log.AppendLine("time " + Time.timeScale);
        }
    }
}
#endif
