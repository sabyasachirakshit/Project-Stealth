#if UNITY_EDITOR || STEALTH_TEST
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// The steps for the second base.
    public partial class SelfTest
    {
        IEnumerator South(string s)
        {
            switch (s)
            {
                case "south": return SouthTour(false);
                case "southday": return SouthTour(true);
                case "safe": return SafeTest();
                case "radar": return RadarTest();
                case "launcher": return LauncherTest();
                case "lost": return LostTasks();
                case "morning": return MorningTest();
                case "sleepers": return SleepShot();
                case "southspeed": return SouthSpeed();
                case "prone": return ProneTest();
                case "eyes": return EyesTest();
                case "monitors": return MonitorTest();
                case "whiteball": return WhiteBall();
                case "hotpixel": return HotPixel();
                case "shiny": return Shiny();
                case "sentrytv": return SentryTv();
                case "hidden": return HiddenTest();
                case "goggles": return GogglesTest();
            }
            return Evening(s);
        }

        bool DoneNow(ObjectiveId id) => MissionManager.Instance.objectives.First(x => x.id == id).done;
        bool LostNow(ObjectiveId id) => MissionManager.Instance.objectives.First(x => x.id == id).failed;

        IEnumerator SouthTour(bool day)
        {
            foreach (var x in GuardAI.All) x.paused = true;
            GuardAI.Blind = true; foreach (var x in SentryGun.All.ToArray()) x.enabled = false; foreach (var x in FindObjectsByType<SecurityCamera>()) x.enabled = false;
            if (day) DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour;
            string n = day ? "sd" : "sn"; int i = 0;
            foreach (var (a, b) in new[] {
                (new Vector3(3f, 0f, -170f), new Vector3(0f, 3f, -204f)), (new Vector3(0f, 0f, -198f), new Vector3(2f, 3f, -240f)), (new Vector3(1f, 0f, -234f), new Vector3(-24f, 2f, -228f)), (new Vector3(-1f, 0f, -236f), new Vector3(40f, 5f, -228f)),
                (new Vector3(2f, 0f, -249f), new Vector3(24f, 2f, -272f)), (new Vector3(22f, 0f, -285.5f), new Vector3(20f, 2.6f, -272f)), (new Vector3(8f, 0f, -262f), new Vector3(24f, 3f, -272f)), (new Vector3(-22f, 0f, -262f), new Vector3(-34f, 1.6f, -267f)),
                (new Vector3(-30f, 0f, -227f), new Vector3(-34.4f, 0.8f, -230.6f)), (new Vector3(-22f, 0f, -229f), new Vector3(-24f, 1f, -222f)), (new Vector3(24f, 0f, -229f), new Vector3(35f, 1.2f, -225f)), (new Vector3(-33f, 0f, -270f), new Vector3(-24f, 0.8f, -276f)),
                (new Vector3(-51f, 0f, -254f), new Vector3(-20f, 2f, -250f)), (new Vector3(34f, 0f, -247f), new Vector3(44f, 8f, -229f)), (new Vector3(-9f, 0f, -120f), new Vector3(-6f, 4f, -190f)), (new Vector3(-74f, 0f, -124f), new Vector3(20f, 6f, -230f)) })
            {
                Vector3 at = a; if (Mathf.Abs(a.x) > 50f || a.z > -196f) Ground(ref at); Put(at, new Vector3(b.x, b.y, b.z)); yield return W(1.1f); yield return Shot(n + (i++).ToString("00"));
            }
            yield return Shot(n + "_end");
        }

        IEnumerator SafeTest()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var s = FindAnyObjectByType<SafeBox>();
            Vector3 at = s.transform.position - s.transform.forward * 0.95f; at.y = 0.06f; Put(at, s.transform.position - Vector3.up * 0.05f); yield return W(0.8f); yield return Shot("sf0");
            log.AppendLine("prompt '" + hands.Prompt + "'");
            float d0 = s.dial.localEulerAngles.z, far = 0f; yield return Press(Key.E); float t0 = Time.time; int n = 0;
            while (!s.Open || SafeBox.Busy) { if (Time.time - t0 > 14f) break; far = Mathf.Max(far, Mathf.Abs(Mathf.DeltaAngle(d0, s.dial.localEulerAngles.z))); if (Time.time - t0 > n * 0.42f + 0.3f) yield return Shot("sf1_" + (n++).ToString("00")); yield return null; }
            log.AppendLine("open " + s.Open + " after " + (Time.time - t0).ToString("0.0") + " s, dial turned " + far.ToString("0") + " degrees"); yield return W(0.6f); yield return Shot("sf3_open"); log.AppendLine("prompt '" + hands.Prompt + "'");
            yield return Press(Key.E); yield return W(0.5f); yield return Shot("sf4_taken"); log.AppendLine("key done " + DoneNow(ObjectiveId.Key));
        }

        IEnumerator RadarTest()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            yield return Hack(HackJob.Radar, "ra0"); float t0 = Time.time; while (!DoneNow(ObjectiveId.Radar) && Time.time - t0 < 9f) yield return null;
            yield return OffPc(); yield return W(1.2f); log.AppendLine("radar done " + DoneNow(ObjectiveId.Radar) + ", dish off " + RadarDish.Instance.Off + ", left " + !CctvComputer.Current); Put(new Vector3(32f, 0f, -244f), RadarDish.Instance.transform.position + Vector3.up * 9f); yield return W(5f); yield return Shot("ra1_dish"); log.AppendLine("dish speed " + RadarDish.Instance.dish.speed.ToString("0.0"));
        }

        IEnumerator LauncherTest()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            var o = FindObjectsByType<ObjectiveInteractable>().First(x => x.objective == ObjectiveId.Launcher);
            yield return Reach(o); yield return Shot("la0"); log.AppendLine("prompt '" + hands.Prompt + "'"); yield return EnterCode(); log.AppendLine("done before the blast " + DoneNow(ObjectiveId.Launcher));
            Vector3 away = new Vector3(-4f, 0f, -247f); Put(away, o.transform.position + Vector3.up * 1.5f); yield return W(o.fuse + 0.25f); yield return Shot("la1"); yield return W(0.6f); yield return Shot("la2"); yield return W(1.2f); yield return Shot("la3"); yield return W(3f); yield return Shot("la4");
            log.AppendLine("launcher done " + DoneNow(ObjectiveId.Launcher)); Put(new Vector3(22f, 0f, -256f), o.transform.position + Vector3.up * 1.5f); yield return W(1f); yield return Shot("la5");
        }

        /// A grenade next to each of them: the objective must be lost, and the mission must go on.
        IEnumerator LostTasks()
        {
            foreach (var x in GuardAI.All) x.paused = true; GuardAI.Blind = true;
            foreach (var t in FindObjectsByType<BunkerTask>())
            {
                Vector3 at = t.transform.position; Vector3 stand = at - t.transform.forward * 4f; stand.y = MissionManager.Instance.objectives.First(x => x.id == t.objective).marker.position.y - 1.2f; Put(stand, at); yield return W(0.3f);
                Explosion.At(at + t.transform.forward * -0.8f - Vector3.up * 0.4f, 8f, 180f); yield return W(1f);
                log.AppendLine(t.objective + " after the grenade: failed " + LostNow(t.objective) + ", still offered " + t.Available + ", needs " + string.Join("/", t.needs.Select(n => n ? n.name + " " + n.Broken : "gone"))); yield return Shot("lo_" + t.objective); yield return W(4f);
            }
            var pc = FindObjectsByType<CctvComputer>().First(c => c.job == HackJob.Lights); Vector3 q = pc.transform.position; Vector3 w = q - pc.transform.forward * 3.5f; Ground(ref w); Put(w, q); yield return W(0.3f); Explosion.At(q - pc.transform.forward * 0.9f, 8f, 180f); yield return W(1f);
            log.AppendLine("Lamps after the grenade: failed " + LostNow(ObjectiveId.Lamps)); yield return Shot("lo_Lamps"); yield return W(3f); yield return Press(Key.M); yield return W(1f); yield return Shot("lo_map"); yield return Press(Key.M);
            log.AppendLine("state " + MissionManager.Instance.State + ", extras " + MissionManager.Instance.Extras.done + " of " + MissionManager.Instance.Extras.all);
            var r = FindObjectsByType<CctvComputer>().First(c => c.job == HackJob.Radar); Explosion.At(r.transform.position - r.transform.forward * 0.9f, 8f, 180f); yield return W(1f); log.AppendLine("radar blown up: done " + DoneNow(ObjectiveId.Radar) + ", dish off " + RadarDish.Instance.Off + ", state " + MissionManager.Instance.State);
        }

        IEnumerator MorningTest()
        {
            var men = GuardAI.All.Where(x => x.State == GuardState.Sleep).ToArray(); foreach (var x in GuardAI.All) x.paused = !men.Contains(x); GuardAI.Blind = true;
            log.AppendLine("asleep " + men.Length); var one = men.First(x => x.transform.position.z < -190f); Put(new Vector3(-33f, 0f, -269f), one.transform.position + Vector3.up); DayCycle.Instance.shift += 4.95f - DayCycle.Instance.Hour; int last = -1;
            for (int i = 0; i < 60; i++) { yield return W(1f); int up = men.Count(x => x.State != GuardState.Sleep); if (up != last) { last = up; log.AppendLine(DayCycle.Instance.Clock + "  up " + up + " of " + men.Length); yield return W(1.2f); yield return Shot("mo" + up); } }
            yield return W(12f); log.AppendLine(string.Join("\n", men.Select(x => x.name + " " + x.State + " " + x.transform.position + " waypoint " + (x.waypoints.Length > 0 ? Vector3.Distance(x.transform.position, x.bedside).ToString("0.0") + " m from bed" : ""))));
        }

        IEnumerator SleepShot()
        {
            foreach (var hard in new[] { Difficulty.Normal, Difficulty.Veteran })
            {
                var was = GameSettings.Difficulty; GameSettings.Difficulty = hard;
                var men = GuardAI.All.Where(x => x.State == GuardState.Sleep && x.transform.position.y > -3f && (hard == Difficulty.Normal) == (x.transform.position.z > -190f)).ToArray(); foreach (var x in GuardAI.All) x.paused = !men.Contains(x);
                Vector3 at = men[0].bedside + new Vector3(18f, 0f, 14f); Ground(ref at); Put(at, at + Vector3.forward); yield return W(0.5f); foreach (var x in GuardAI.All) x.Hear(at, 95f); GuardAI.BaseHears(at); yield return W(5f);
                log.AppendLine(hard + ": sleepers " + men.Length + ", " + string.Join(", ", men.Select(x => x.State + (x.Rising ? " getting up" : "") + " " + Vector3.Distance(x.transform.position, at).ToString("0") + " m"))); GameSettings.Difficulty = was;
            }
        }

        void Keep(params Key[] keys) { InputSystem.QueueStateEvent(Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys)); }

        IEnumerator ProneTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; var c = p.GetComponent<CharacterController>();
            Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f)); yield return W(1.5f); log.AppendLine("standing: high " + c.height.ToString("0.00") + ", seen " + p.Visibility.ToString("0.00"));
            yield return Press(Key.C); yield return W(1.5f); log.AppendLine("one press: crouched " + p.Crouched + ", prone " + p.Prone + ", seen " + p.Visibility.ToString("0.00"));
            yield return Press(Key.C); yield return W(1f); log.AppendLine("again: crouched " + p.Crouched);
            Keep(Key.C); yield return W(0.6f); Keep(); yield return W(1.5f); log.AppendLine("held: prone " + p.Prone + ", high " + c.height.ToString("0.00") + ", eyes " + (p.cam.transform.position.y - p.transform.position.y).ToString("0.00") + ", seen " + p.Visibility.ToString("0.00")); yield return Shot("pr0_own");
            var spy = new GameObject("Spy").AddComponent<Camera>(); spy.depth = 20; spy.fieldOfView = 45f; spy.cullingMask = ~(1 << Layers.FirstPerson); PlanarReflection.Viewer = spy; float day = DayCycle.Instance.shift; DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour;
            void Look(float a, float d, float h) { Vector3 her = p.transform.position; Vector3 at = her + Quaternion.Euler(0f, a, 0f) * p.transform.forward * d + Vector3.up * h; spy.transform.SetPositionAndRotation(at, Quaternion.LookRotation(her - p.transform.forward * 0.6f + Vector3.up * 0.2f - at)); }
            foreach (var (n, a) in new[] { ("side", 90f), ("front", 25f), ("back", 160f) }) { Look(a, 3f, 1.0f); yield return W(0.7f); yield return Shot("pr1_" + n); }
            Vector3 from = p.transform.position; Keep(Key.W); for (int i = 0; i < 4; i++) { yield return W(0.35f); Look(75f, 2.9f, 0.9f); yield return null; yield return Shot("pr2_crawl" + i); } yield return W(1f); Keep(); log.AppendLine("crawled " + Vector3.Distance(from, p.transform.position).ToString("0.0") + " m at " + p.PlanarSpeed.ToString("0.0"));
            guns.weapons[2].owned = true; guns.Equip(2); yield return W(1.6f); Look(70f, 2.6f, 0.8f); yield return null; yield return Shot("pr3_rifle"); PlanarReflection.Viewer = null; Destroy(spy.gameObject); yield return W(0.3f); yield return Shot("pr4_own_rifle");
            Keep(Key.LeftShift, Key.W); yield return W(1.2f); Keep(); log.AppendLine("run: prone " + p.Prone + ", crouched " + p.Crouched + ", high " + c.height.ToString("0.00")); yield return W(0.6f);
            Keep(Key.C); yield return W(0.6f); Keep(); yield return W(0.8f); yield return Press(Key.Space); yield return W(1.2f); log.AppendLine("space: prone " + p.Prone + ", crouched " + p.Crouched + ", high " + c.height.ToString("0.00")); DayCycle.Instance.shift = day; yield return W(1f);

            // how far does a man see you, standing in the open in front of him?
            var men = GuardAI.All.Where(x => x.type == GuardType.Rifleman && x.State == GuardState.Patrol && !x.seated && !x.asleep && !x.holdPosition && x.transform.position.y > -2f).Take(3).ToArray();
            foreach (int how in new[] { 0, 1, 2 })
            {
                var g = men[how]; Put(new Vector3(27f, 0f, 0f), new Vector3(40f, 1f, 0f)); yield return W(0.3f); if (p.Crouched) p.SetCrouch(false); yield return W(0.8f); if (how == 1) p.SetCrouch(true); if (how == 2) p.LieDown(); yield return W(1.6f);
                var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.enabled = true; a.Warp(new Vector3(14f, 0f, 0f)); g.waypoints = new[] { new Vector3(14f, 0f, 0f) }; g.waitAtPoint = 99f; g.transform.rotation = Quaternion.Euler(0f, 90f, 0f); g.paused = false;
                float t0 = Time.time; while (g.Awareness < 0.4f && Time.time - t0 < 12f) { g.transform.rotation = Quaternion.Euler(0f, 90f, 0f); yield return null; }
                log.AppendLine(new[] { "standing", "crouched", "prone" }[how] + " 13 m in front of a guard at night: " + (g.Awareness >= 0.4f ? "noticed after " + (Time.time - t0).ToString("0.0") + " s" : "not noticed in 12 s") + "  seen " + p.Visibility.ToString("0.00") + ", light " + p.LightLevel.ToString("0.00")); g.paused = true; a.Warp(new Vector3(60f, 0f, 30f));
            }
            p.SetCrouch(false);
            // through the hole in the fence on the belly
            Put(new Vector3(-51f, 0f, -226f), new Vector3(-40f, 0.3f, -226f)); yield return W(0.6f); p.LieDown(); yield return W(0.9f); yield return Shot("pr5_hole"); Keep(Key.W); for (int s = 0; s < 8; s++) { yield return W(1f); log.Append(p.transform.position.ToString("0.0") + " "); } Keep(); log.AppendLine("through the hole: x " + p.transform.position.x.ToString("0.0") + " prone " + p.Prone); p.SetCrouch(false);
        }

        IEnumerator EyesTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.62f, 0f)); DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; yield return W(1.5f);
            var spy = new GameObject("Spy").AddComponent<Camera>(); spy.depth = 20; spy.fieldOfView = 24f; spy.nearClipPlane = 0.05f; spy.cullingMask = ~(1 << Layers.FirstPerson); PlanarReflection.Viewer = spy; yield return W(0.3f);
            var her = FindAnyObjectByType<PlayerBody>().body; int i = 0; log.AppendLine("eyes held: " + her.steadyEyes + "; " + her.EyeReport());
            foreach (var (a, d) in new[] { (0f, 0.75f), (35f, 0.75f), (-50f, 0.75f), (20f, 1.8f) }) { Vector3 h = her.Head.position + Vector3.up * 0.06f, at = h + Quaternion.Euler(0f, a, 0f) * p.transform.forward * d + Vector3.up * 0.03f; spy.transform.SetPositionAndRotation(at, Quaternion.LookRotation(h - at)); yield return W(0.25f); yield return Shot("ey" + i++); }
            PlanarReflection.Viewer = null; Destroy(spy.gameObject);
        }

        void Bring(GuardAI g, Vector3 to, float yaw) { var a = g.GetComponent<UnityEngine.AI.NavMeshAgent>(); a.enabled = true; if (UnityEngine.AI.NavMesh.SamplePosition(to, out var h, 4f, UnityEngine.AI.NavMesh.AllAreas)) a.Warp(h.position); g.transform.rotation = Quaternion.Euler(0f, yaw, 0f); }
        GuardAI[] Free(int n) => GuardAI.All.Where(x => x.type == GuardType.Rifleman && x.Active && !x.seated && !x.asleep && !x.holdPosition && x.transform.position.y > -2f).Take(n).ToArray();

        IEnumerator WhiteBall()
        {
            DayCycle.Instance.shift += 6.9f - DayCycle.Instance.Hour; foreach (var x in GuardAI.All) x.paused = false;
            int rifle = System.Array.FindIndex(guns.weapons, w => w.name.Contains("niper")); if (rifle < 0) rifle = 3; guns.weapons[rifle].owned = true; guns.Equip(rifle); p.SetCrouch(true);
            Put(new Vector3(70.4f, 0f, 46f), new Vector3(66f, 0.9f, 90f)); yield return W(1.8f);
            for (int i = 0; i < 8; i++) { yield return Shot("wa" + i.ToString("00")); yield return W(0.2f); }
            SentryGun.TakeOver(); SentryGun.SetAutomatic(true); AlarmSystem.Instance.Raise(new Vector3(60f, 0f, 80f)); var men = Free(5); for (int i = 0; i < men.Length; i++) Bring(men[i], new Vector3(54f + i * 4f, 0f, 74f + i * 2f), 180f);
            for (int i = 0; i < 24; i++) { yield return Shot("wb" + i.ToString("00")); yield return W(0.15f); var s = SentryGun.All.OrderBy(q => Vector3.Distance(q.transform.position, p.transform.position)).First(); log.AppendLine(i + " " + s.name + " fired " + (Time.time - s.FiredAt).ToString("0.00") + ", points to you " + Vector3.Angle(s.tilt.forward, p.cam.transform.position - s.eye.position).ToString("0") + ", screen " + p.cam.WorldToViewportPoint(s.eye.position)); }
        }

        /// One pixel far brighter than the sun: does the glow around it fill the picture?
        IEnumerator HotPixel()
        {
            DayCycle.Instance.shift += 6.92f - DayCycle.Instance.Hour; foreach (var x in GuardAI.All) x.paused = true; Put(new Vector3(71.2f, 0f, 52f), new Vector3(68f, 1f, 90f)); p.SetCrouch(true); yield return W(1.5f);
            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(dot.GetComponent<Collider>()); var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); dot.GetComponent<Renderer>().material = m; dot.transform.position = p.cam.transform.position + p.cam.transform.forward * 9f - p.cam.transform.right * 0.6f; 
            UnityEngine.Rendering.Universal.Bloom bloom = null; foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>()) if (v.name == "Night look") v.profile.TryGet(out bloom); float was = bloom.clamp.value;
            foreach (float clamp in new[] { 65472f, 24f }) foreach (float size in new[] { 0.02f, 0.05f }) foreach (float hot in new[] { 500f, 60000f }) { bloom.clamp.Override(clamp); dot.transform.localScale = Vector3.one * size; m.SetColor("_BaseColor", new Color(hot, hot, hot, 1f)); yield return null; yield return null; yield return Shot("hp_" + (int)clamp + "_" + (int)(size * 100) + "_" + (int)hot); }
            bloom.clamp.Override(was); Destroy(dot); log.AppendLine("clamp in the game " + was + ", stop NaN " + UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(p.cam).stopNaN);
        }

        IEnumerator Shiny()
        {
            DayCycle.Instance.shift += 6.92f - DayCycle.Instance.Hour; foreach (var x in GuardAI.All) x.paused = true; p.SetCrouch(true); guns.Equip(0); 
            var types = GuardAI.All.Where(x => x.Active && !x.seated && !x.asleep && x.transform.position.y > -2f).GroupBy(x => x.type).Select(q => q.First()).Take(6).ToArray();
            Put(new Vector3(72f, 0f, 56f), new Vector3(68f, 1f, 90f)); yield return W(1f);
            for (int k = 0; k < 24; k++) { for (int i = 0; i < types.Length; i++) Bring(types[i], new Vector3(66f + i * 1.7f, 0f, 65f), k * 15f); yield return null; yield return null; yield return Shot("sh" + k.ToString("00")); }
            foreach (var x in types) Bring(x, new Vector3(20f, 0f, -60f), 0f);
            var s = SentryGun.All.OrderBy(q => Vector3.Distance(q.transform.position, p.transform.position)).First(); Put(s.transform.position + s.transform.forward * 14f, s.eye.position); p.SetCrouch(true);
            for (int k = 0; k < 8; k++) { yield return Shot("si" + k.ToString("00")); yield return W(0.12f); log.AppendLine(s.name + " aware " + s.Awareness.ToString("0.00") + " angle " + Vector3.Angle(s.tilt.forward, p.cam.transform.position - s.eye.position).ToString("0") + " screen " + p.cam.WorldToViewportPoint(s.eye.position)); }
        }

        IEnumerator SentryTv()
        {
            foreach (var x in GuardAI.All) x.paused = true; yield return Hack(HackJob.Sentry, null); yield return W(3.2f);
            var pc = FindObjectsByType<CctvComputer>().First(c => c.job == HackJob.Sentry); var ui = pc.GetComponentInChildren<HackScreen>(); ui.Choose(true); yield return W(0.4f); pc.Leave(); yield return OffPc(); yield return W(1f);
            Put(pc.desk.TransformPoint(new Vector3(0.6f, 0f, -4.2f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(1.5f); int a = ui.Sent; yield return Measure("monitor alive, quiet", null, null); log.AppendLine("quiet pictures " + (ui.Sent - a)); yield return Shot("tv0_quiet"); ui.Save("Logs/StealthReport/tv0");
            var gun = SentryGun.All[1]; var men = Free(3); for (int i = 0; i < men.Length; i++) { Bring(men[i], gun.transform.position + gun.transform.forward * (12f + i * 3f) + gun.transform.right * (i * 2f - 2f), 0f); men[i].paused = false; }
            a = ui.Sent; float t0 = Time.time; float wait = Time.time + 6f; while (!SentryGun.All.Any(s => s.Firing) && Time.time < wait) yield return null; log.AppendLine("firing after " + (Time.time - t0).ToString("0.0") + " s"); yield return W(0.3f);
            for (int i = 0; i < 4; i++) { yield return Shot("tv1_fire" + i); yield return W(0.25f); } yield return Measure("monitor alive, firing", null, null); log.AppendLine("pictures while firing " + (ui.Sent - a));
            Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.3f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(0.5f); yield return Shot("tv2_near"); ui.Save("Logs/StealthReport/tv2");
            Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.3f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, -5f))); yield return W(0.5f); a = ui.Sent; yield return W(1f); log.AppendLine("pictures with your back to it " + (ui.Sent - a));
        }

        /// Behind a wall, gun against it, everybody searching: no meter may show.
        IEnumerator HiddenTest()
        {
            DayCycle.Instance.shift += 10f - DayCycle.Instance.Hour; foreach (var x in GuardAI.All) x.paused = true; var men = Free(4);
            // inside the fire control building, looking at the wall, men right behind it
            Vector3 c = FindObjectsByType<CctvComputer>().First(q => q.job == HackJob.Sentry).transform.position; c = new Vector3(64f, 0f, 50f);
            foreach (var (n, d) in new[] { ("north", Vector3.forward), ("south", Vector3.back), ("west", Vector3.left), ("east", Vector3.right) })
            {
                Vector3 eye = c + Vector3.up * 1.4f; if (!Physics.Raycast(eye, d, out var hit, 12f, Layers.World, QueryTriggerInteraction.Ignore)) continue;
                Vector3 stand = hit.point - d * 0.42f; stand.y = 0.06f; Put(stand, hit.point); yield return W(0.5f);
                for (int i = 0; i < men.Length; i++) { Bring(men[i], hit.point + d * (5f + i * 2f) + Vector3.Cross(d, Vector3.up) * (i - 1.5f), 0f); men[i].paused = false; men[i].Alert(p.transform.position); }
                yield return W(0.3f); int shown = 0, wrong = 0, sees = 0, frames = 0, sniper = 0; float t0 = Time.time; while (Time.time - t0 < 1.2f) { foreach (var m in men) { Vector3 to = p.transform.position - m.transform.position; to.y = 0f; m.transform.rotation = Quaternion.LookRotation(to); if (m.Sees) { sees++; if (Physics.Linecast(m.eye.position, p.HeadPosition, Layers.World, QueryTriggerInteraction.Ignore) && Physics.Linecast(m.eye.position, p.ChestPosition, Layers.World, QueryTriggerInteraction.Ignore)) wrong++; } } if (Hud.MarksShown > 0) shown++; if (Hud.SniperShown) sniper++; frames++; yield return null; }
                log.AppendLine(n + ": gun through the wall " + Physics.Linecast(p.HeadPosition, p.GunPosition, Layers.World, QueryTriggerInteraction.Ignore) + ", seen in " + sees + " (without a clear line " + wrong + ")" + ", meter in " + shown + ", sniper meter in " + sniper + " of " + frames + " frames"); if (n == "north") yield return Shot("hi_" + n); foreach (var m in men) m.paused = true;
            }
            // and in the open it must still work
            Put(new Vector3(27f, 0f, 0f), new Vector3(14f, 1.4f, 0f)); Bring(men[0], new Vector3(14f, 0f, 0f), 90f); men[0].paused = false; bool ok = false; for (float t = 0f; t < 3f; t += Time.deltaTime) { ok |= Hud.MarksShown > 0; yield return null; } log.AppendLine("in the open: meter " + ok + ", sees " + men[0].Sees); yield return Shot("hi_open");
        }

        IEnumerator GogglesTest()
        {
            foreach (var x in GuardAI.All) x.paused = true; Put(new Vector3(20f, 0f, 0f), new Vector3(60f, 1.4f, 0f)); yield return W(0.5f); string S() => "binoculars " + hands.Binoculars + ", goggles " + hands.vision.Goggles + ", shown " + hands.vision.Shown;
            yield return Press(Key.B); yield return W(1f); log.AppendLine("B: " + S()); yield return Shot("go0"); yield return Press(Key.V); yield return W(0.2f); log.AppendLine("V, a moment later: " + S()); yield return W(1.6f); log.AppendLine("V: " + S()); yield return Shot("go1");
            yield return Press(Key.B); yield return W(1.2f); log.AppendLine("B: " + S()); yield return Shot("go2"); yield return Press(Key.T); yield return W(0.4f); log.AppendLine("T: " + S()); yield return Press(Key.V); yield return W(1.8f); log.AppendLine("V: " + S()); yield return Press(Key.V); yield return W(1f); log.AppendLine("V: " + S()); yield return Press(Key.B); yield return W(1f); yield return Press(Key.B); yield return W(1f); log.AppendLine("B B: " + S());
        }

        IEnumerator MonitorTest()
        {
            foreach (var x in GuardAI.All) x.paused = true;
            foreach (var job in new[] { HackJob.Radar, HackJob.Codes, HackJob.Cameras })
            {
                var pc = FindObjectsByType<CctvComputer>().First(c => c.job == job); Put(pc.desk.TransformPoint(new Vector3(0.1f, 0f, -1.15f)), pc.desk.TransformPoint(new Vector3(0.05f, 1.1f, 0.1f))); yield return W(1.4f); yield return Shot("mn_" + job + "0");
                pc.Use(p); float wait = Time.time + 9f; bool one = false; while (!HackScreen.Open && Time.time < wait) { if (!one && Time.time > wait - 9f + 4.1f) { one = true; yield return Shot("mn_" + job + "1"); } yield return null; }
                var ui = pc.GetComponentInChildren<HackScreen>(); string first = ui.Puzzle.lines[0].text + ui.Puzzle.lines.Count; yield return W(0.3f); yield return Shot("mn_" + job + "2"); pc.Leave(); yield return OffPc(); yield return W(0.9f); yield return Shot("mn_" + job + "3");
                pc.Use(p); wait = Time.time + 9f; while (!HackScreen.Open && Time.time < wait) yield return null; log.AppendLine(job + ": same program again " + (first == ui.Puzzle.lines[0].text + ui.Puzzle.lines.Count)); if (job == HackJob.Cameras) { for (int g = 0; g < 3; g++) { ui.PickLine(ui.Puzzle.LineOf(g)); yield return W(0.2f); ui.PickOption(ui.Puzzle.goals[g].right); yield return W(0.2f); } yield return W(3.4f); yield return Shot("mn_live"); } pc.Leave(); yield return OffPc(); yield return W(0.9f); if (job == HackJob.Cameras) yield return Shot("mn_live_left");
            }
        }

        IEnumerator SouthSpeed()
        {
            foreach (var (n, a, b) in new[] { ("gate", new Vector3(0f, 0f, -198f), new Vector3(2f, 3f, -240f)), ("yard", new Vector3(-2f, 0f, -249f), new Vector3(24f, 2f, -262f)), ("first base", new Vector3(20f, 0f, -2f), new Vector3(60f, 1.5f, 6f)) })
            { Put(a, b); yield return W(1.5f); yield return Measure(n, null, null); }
        }
    }
}
#endif
