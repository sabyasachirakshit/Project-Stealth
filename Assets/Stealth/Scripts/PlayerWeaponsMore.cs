using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectStealth
{
    /// The things she does with a gun besides shooting it: silencer on and off, a good look at it, keeping it out of walls;
    /// and a grenade that ticks in her hand.
    public partial class PlayerWeapons
    {
        // ================================================================ what a held key is doing, for the screen

        const float InspectHold = 2f, FitTime = 3.3f, FitDone = 0.82f;
        float heldR = -1f, armF = -1f;
        public float HoldShare => fitting >= 0f && !fitted ? Mathf.Clamp01(fitting / FitDone) : heldR > 0.45f ? Mathf.Clamp01(heldR / InspectHold) : 0f;
        public string HoldText => fitting >= 0f && !fitted ? (Current.silenced ? "Hold F  Take the silencer off" : "Hold F  Put the silencer on") : heldR > 0.45f ? "Hold R  Look at your weapon" : "";

        // ================================================================ silencer

        float fitting = -1f;
        bool fitted; // the thread has caught: from here on she finishes by herself
        public bool Fitting => fitting >= 0f;

        void StopFit() { armF = -1f; if (fitting < 0f) return; fitting = -1f; Current.model.Fit(Current.silenced); }

        void TickSilencer(Keyboard kb, float dt)
        {
            if (fitting >= 0f)
            {
                bool hold = fitted || kb.fKey.isPressed && !lowered && !player.Sprinting;
                float before = fitting;
                fitting += hold ? dt / FitTime : -dt * 1.1f; // let go too early and she puts it back
                if (fitting <= 0f) { fitting = -1f; Current.model.Fit(Current.silenced); return; }
                bool on = !Current.silenced;
                if (!fitted && hold)
                {
                    foreach (float s in new[] { 0.10f, 0.22f }) if (before < s && fitting >= s) Sfx.Play2D("Draw", 0.35f, 0.1f);
                    foreach (float s in on ? new[] { 0.46f, 0.57f, 0.68f } : new[] { 0.24f, 0.35f, 0.46f }) if (before < s && fitting >= s) Sfx.Play2D("Screw", 0.55f, 0.08f);
                    if (before < 0.40f && fitting >= 0.40f && on) Sfx.Play2D("MagIn", 0.25f, 0.1f);
                }
                if (!fitted && fitting >= FitDone)
                {
                    fitted = true;
                    Current.silenced = on;
                    if (on) Sfx.Play2D("MagIn", 0.45f, 0.05f);
                    Hud.Message(on ? "Silencer on: quiet, but the bullets are weaker" : "Silencer off: full power, and everybody hears it");
                }
                if (fitting >= 1f) { fitting = -1f; Current.model.Fit(Current.silenced); }
                return;
            }
            bool can = !lowered && throwing < 0f && switching <= 0f && inject < 0f && surgery < 0f && gadget < 0f && !Reloading && bolt < 0f && Current.model.silencer && !player.Sprinting && !(mount && mount.Lying > 0f);
            if (kb.fKey.wasPressedThisFrame && can && !takedown.Find(out _)) armF = 0f; // beside a guard F is the knife
            if (armF < 0f) return;
            if (!kb.fKey.isPressed || !can) { armF = -1f; return; }
            armF += dt;
            if (armF < 0.15f) return;
            armF = -1f; inspect = -1f; fitting = 0.001f; fitted = false;
        }

        /// The film runs forwards to screw it on and backwards to take it off. After the click only her hand goes home.
        float FitFilm => fitted ? (Current.silenced ? fitting : 1f - fitting) : Current.silenced ? 1f - fitting : fitting;

        void FitPose(GunModel gun, ref Vector3 pos, ref Vector3 rot)
        {
            float up = Bell(fitting, 0f, 0.15f, 0.86f, 1f), k = FitFilm;
            Vector3 tip = gun.bare;
            bool small = tip.z < 0.3f;
            // short guns stay in her fist and turn across; long ones stand up, held by the fore-end
            Vector3 turn = small ? new Vector3(-20f, -50f, 6f) : new Vector3(-50f, -27f, 4f);
            Vector3 at = small ? new Vector3(-0.045f, -0.060f, 0.40f) : new Vector3(-0.045f, -0.075f, 0.46f);
            float work = 0f; foreach (float c in new[] { 0.50f, 0.61f, 0.72f }) work += Bell(k, c - 0.05f, c - 0.01f, c + 0.01f, c + 0.05f);
            turn += new Vector3(1.2f, 0.8f, 3.2f) * work;
            pos = Vector3.Lerp(pos, at - Quaternion.Euler(turn) * tip, up);
            rot = Vector3.Lerp(rot, turn, up);
        }

        void FitHands(GunModel gun, Transform view, ref HandPose r, ref HandPose l)
        {
            float k = FitFilm, all = Bell(fitting, 0f, 0.14f, 0.88f, 1f);
            Transform s = gun.silencer, g = gun.transform;
            Vector3 home = gun.SilencerHome;
            bool there = k > 0.20f;
            if (s.gameObject.activeSelf != there) s.gameObject.SetActive(there);
            // out of the pouch, in line with the barrel, over the end, three turns
            Vector3 pouch = g.InverseTransformPoint(view.TransformPoint(new Vector3(-0.20f, -0.44f, 0.20f)));
            Vector3 off = Vector3.Lerp(Vector3.Lerp(pouch, home + new Vector3(0f, 0f, 0.085f), Seg(k, 0.20f, 0.36f)), home + new Vector3(0f, 0f, 0.016f), Seg(k, 0.36f, 0.44f));
            float turns = 0f, hand = 0f;
            for (int i = 0; i < 3; i++)
            {
                float a = 0.45f + i * 0.115f;
                float go = Seg(k, a, a + 0.070f), back = i < 2 ? Seg(k, a + 0.075f, a + 0.112f) : 0f;
                turns += go;
                hand += 78f * (go - back);
            }
            off = Vector3.Lerp(off, home, turns / 3f);
            s.localPosition = off;
            s.localRotation = Quaternion.Slerp(Quaternion.Euler(20f, -35f, 0f), Quaternion.identity, Seg(k, 0.22f, 0.34f)) * Quaternion.Euler(0f, 0f, 78f * turns);
            var h = Pose(0.60f, 0.52f, 0.55f);
            float mid = (gun.capped.z - gun.bare.z) * 0.62f;
            gun.LeftHandOnSilencer(s.position + g.forward * mid, 34f - hand, out h.wrist, out h.forward, out h.palm);
            HandPose w = HandPose.Lerp(arms.Away(false), h, Seg(k, 0.20f, 0.32f) * (1f - Seg(k, 0.83f, 0.93f)));
            // when it is taken off the film starts at its end: from the fore-end straight to the silencer
            HandPose empty = k > 0.8f ? HandPose.Lerp(l, h, 1f - Seg(k, 0.84f, 0.96f)) : w;
            l = HandPose.Lerp(l, empty, all);
            if (gun.bare.z > 0.3f)
            {
                var f = Pose(0.68f, 0.66f, 0.5f);
                float z = Mathf.Max(g.InverseTransformPoint(gun.leftGrip.position).z, gun.bare.z - 0.44f);
                gun.RightHandOnFore(g.TransformPoint(new Vector3(0f, gun.bare.y - 0.03f, z)), out f.wrist, out f.forward, out f.palm);
                r = HandPose.Lerp(r, f, Bell(fitting, 0.02f, 0.13f, 0.88f, 0.98f));
            }
        }

        // ================================================================ a good look

        struct Look { public float spin, leftAway, leftMag, leftSlide, leftCover, leftPat; }
        HandPose spinHand;
        int inspectStep;
        // pistol, sniper, AK, shotgun, machine gun, submachine gun
        static readonly float[] InspectTime = { 6.0f, 7.4f, 7.2f, 6.6f, 8.0f, 6.2f };

        // time, place, turn: in front of her eyes
        static readonly float[][] Looks =
        {
            // pistol: one flank, the other, two spins on the finger, chamber check
            new[] { 0f, .06f,-.06f,.32f, -12f,-52f,6f,  .10f, .070f,-.055f,.315f, -13f,-56f,8f,  .26f, .062f,-.050f,.310f, -19f,-64f,13f,  .37f, .020f,-.050f,.325f, -27f,-9f,72f,  .48f, .012f,-.046f,.320f, -31f,-3f,80f,
                    .55f, .045f,-.055f,.345f, -8f,-12f,0f,  .70f, .045f,-.055f,.345f, -8f,-14f,0f,  .77f, .030f,-.040f,.300f, -17f,-27f,-22f,  .88f, .028f,-.040f,.298f, -18f,-29f,-24f,  1f, .06f,-.10f,.33f, 0f,-6f,0f },
            // sniper rifle: slow and heavy; she opens the bolt and looks into the chamber
            new[] { 0f, .00f,-.13f,.34f, -10f,-40f,4f,  .10f, .010f,-.135f,.350f, -15f,-50f,7f,  .28f, .000f,-.125f,.350f, -21f,-58f,11f,  .40f, -.015f,-.115f,.345f, -16f,-22f,48f,  .50f, -.010f,-.110f,.320f, -13f,-17f,40f,
                    .72f, -.006f,-.108f,.315f, -14f,-19f,42f,  .82f, .030f,-.130f,.330f, -26f,-26f,6f,  .90f, .040f,-.135f,.320f, -22f,-20f,2f,  1f, .11f,-.16f,.24f, 0f,-4f,0f },
            // AK: left side, the magazine out for a look, right side
            new[] { 0f, .00f,-.10f,.33f, -8f,-40f,6f,  .10f, .010f,-.105f,.335f, -12f,-50f,10f,  .25f, .000f,-.095f,.330f, -18f,-58f,14f,  .34f, .040f,-.075f,.330f, -17f,-22f,-36f,  .58f, .038f,-.070f,.325f, -18f,-24f,-38f,
                    .67f, -.030f,-.080f,.345f, -20f,-6f,66f,  .84f, -.036f,-.074f,.340f, -25f,0f,74f,  .91f, .04f,-.11f,.30f, -14f,-14f,10f,  1f, .10f,-.15f,.22f, 0f,-4f,0f },
            // shotgun: a flick from side to side, the pump half open, and a hard clack
            new[] { 0f, .00f,-.10f,.34f, -8f,-40f,6f,  .10f, .010f,-.105f,.340f, -14f,-52f,10f,  .24f, .000f,-.095f,.335f, -20f,-60f,14f,  .34f, -.025f,-.075f,.340f, -18f,-6f,62f,  .62f, -.028f,-.070f,.335f, -20f,-3f,66f,
                    .70f, .020f,-.110f,.330f, -36f,-24f,8f,  .76f, .030f,-.125f,.310f, -22f,-20f,2f,  .88f, .032f,-.118f,.315f, -26f,-24f,4f,  1f, .10f,-.15f,.24f, 0f,-4f,0f },
            // machine gun: the cover up, the belt, the cover down, a pat on top
            new[] { 0f, .03f,-.15f,.34f, -6f,-32f,3f,  .10f, .030f,-.155f,.350f, -10f,-42f,5f,  .24f, .020f,-.145f,.350f, -14f,-50f,8f,  .34f, .070f,-.150f,.340f, -6f,-17f,-15f,  .62f, .068f,-.146f,.338f, -7f,-18f,-17f,
                    .72f, .060f,-.150f,.340f, -5f,-14f,-10f,  .80f, -.010f,-.130f,.350f, -13f,-10f,34f,  .90f, -.012f,-.126f,.348f, -15f,-7f,38f,  1f, .12f,-.18f,.22f, 0f,-4f,0f },
            // submachine gun: one hand, muzzle up, a slap on the magazine, the bolt back
            new[] { 0f, .05f,-.07f,.36f, -14f,-50f,6f,  .10f, .055f,-.070f,.360f, -16f,-56f,8f,  .24f, .048f,-.062f,.355f, -24f,-66f,14f,  .34f, .010f,-.060f,.360f, -26f,-8f,68f,  .44f, .004f,-.054f,.355f, -31f,-2f,76f,
                    .52f, .045f,-.030f,.390f, -42f,-26f,-14f,  .64f, .045f,-.030f,.390f, -40f,-26f,-14f,  .72f, .050f,-.075f,.380f, -12f,-24f,-10f,  .88f, .050f,-.075f,.380f, -13f,-25f,-11f,  1f, .09f,-.14f,.31f, 0f,-4f,0f },
        };

        static readonly (float at, string sound, float volume)[][] LookSounds =
        {
            new[] { (0.02f, "Draw", 0.35f), (0.30f, "Draw", 0.30f), (0.55f, "Draw", 0.35f), (0.625f, "Draw", 0.35f), (0.79f, "Bolt", 0.40f), (0.90f, "Draw", 0.3f) },
            new[] { (0.02f, "Draw", 0.45f), (0.33f, "Draw", 0.40f), (0.535f, "Bolt", 0.55f), (0.78f, "Draw", 0.4f), (0.94f, "Draw", 0.4f) },
            new[] { (0.02f, "Draw", 0.40f), (0.29f, "Draw", 0.35f), (0.385f, "MagOut", 0.55f), (0.555f, "MagIn", 0.65f), (0.63f, "Draw", 0.35f), (0.92f, "Draw", 0.35f) },
            new[] { (0.02f, "Draw", 0.40f), (0.29f, "Draw", 0.40f), (0.40f, "MagOut", 0.35f), (0.585f, "Pump", 0.65f), (0.66f, "Draw", 0.4f), (0.92f, "Draw", 0.35f) },
            new[] { (0.02f, "Draw", 0.45f), (0.385f, "CoverOpen", 0.60f), (0.48f, "BeltLay", 0.35f), (0.615f, "CoverClose", 0.75f), (0.69f, "Draw", 0.35f), (0.735f, "MagIn", 0.25f), (0.92f, "Draw", 0.4f) },
            new[] { (0.02f, "Draw", 0.35f), (0.29f, "Draw", 0.30f), (0.565f, "MagIn", 0.60f), (0.775f, "Bolt", 0.50f), (0.92f, "Draw", 0.3f) },
        };

        static void Along(float[] k, float t, out Vector3 pos, out Vector3 rot)
        {
            int n = k.Length / 7, i = 0;
            while (i < n - 2 && t > k[(i + 1) * 7]) i++;
            int a = i * 7, b = a + 7;
            float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(k[a], k[b], t));
            pos = Vector3.Lerp(new Vector3(k[a + 1], k[a + 2], k[a + 3]), new Vector3(k[b + 1], k[b + 2], k[b + 3]), s);
            rot = Vector3.Lerp(new Vector3(k[a + 4], k[a + 5], k[a + 6]), new Vector3(k[b + 4], k[b + 5], k[b + 6]), s);
        }

        Look InspectPose(GunModel gun, float t, float dt, ref Vector3 pos, ref Vector3 rot, ref Vector3 magMove, ref float slideBack, ref float coverOpen, ref float boltHand, ref float boltTurn, ref float boltPull)
        {
            var o = new Look();
            float all = Bell(t, 0f, 0.09f, 0.90f, 1f);
            Along(Looks[index], t, out Vector3 at, out Vector3 turn);
            // she breathes, and the weight pulls
            at += new Vector3(Mathf.Sin(Time.time * 1.3f) * 0.0018f, Mathf.Sin(Time.time * 1.9f) * 0.0022f, 0f);
            pos = Vector3.Lerp(pos, at, all);
            rot = Vector3.Lerp(rot, turn, all);
            var cues = LookSounds[index];
            while (inspectStep < cues.Length && t >= cues[inspectStep].at) { Sfx.Play2D(cues[inspectStep].sound, cues[inspectStep].volume, 0.05f); inspectStep++; }
            switch (index)
            {
                case 0:
                    o.leftAway = Bell(t, 0.02f, 0.12f, 0.86f, 0.98f);
                    o.spin = -720f * Seg(t, 0.545f, 0.705f);
                    if (o.spin <= -719.5f) o.spin = 0f;
                    o.leftSlide = Bell(t, 0.70f, 0.775f, 0.855f, 0.91f);
                    slideBack = Mathf.Max(slideBack, 0.62f * Bell(t, 0.785f, 0.805f, 0.84f, 0.853f));
                    break;
                case 1:
                    boltHand = Mathf.Max(boltHand, Bell(t, 0.44f, 0.51f, 0.70f, 0.77f));
                    boltTurn = Mathf.Max(boltTurn, Bell(t, 0.515f, 0.54f, 0.665f, 0.69f));
                    slideBack = Mathf.Max(slideBack, boltPull = Mathf.Max(boltPull, 0.95f * Bell(t, 0.54f, 0.58f, 0.63f, 0.665f)));
                    break;
                case 2:
                {
                    float far = Bell(t, 0.385f, 0.44f, 0.51f, 0.555f);
                    magMove = new Vector3(-0.055f * far, -0.115f * Seg(far, 0f, 0.45f) - 0.030f * far, 0.020f * far);
                    o.leftMag = Bell(t, 0.29f, 0.365f, 0.575f, 0.64f);
                    break;
                }
                case 3:
                    slideBack = Mathf.Max(slideBack, 0.62f * Bell(t, 0.39f, 0.45f, 0.575f, 0.59f));
                    rot += new Vector3(-5f, 0f, 4f) * Bell(t, 0.58f, 0.59f, 0.60f, 0.65f);
                    break;
                case 4:
                    coverOpen = Mathf.Max(coverOpen, Bell(t, 0.385f, 0.44f, 0.585f, 0.615f));
                    rot.x += 3f * Bell(t, 0.605f, 0.617f, 0.62f, 0.67f);
                    o.leftCover = Mathf.Max(Bell(t, 0.31f, 0.375f, 0.415f, 0.455f), Bell(t, 0.590f, 0.612f, 0.630f, 0.68f));
                    o.leftPat = Bell(t, 0.66f, 0.705f, 0.765f, 0.80f);
                    pos.y -= 0.007f * Bell(t, 0.725f, 0.737f, 0.742f, 0.775f);
                    break;
                default:
                    o.leftAway = Bell(t, 0.02f, 0.12f, 0.86f, 0.98f);
                    o.leftMag = Bell(t, 0.47f, 0.555f, 0.60f, 0.66f);
                    pos.y += 0.014f * Bell(t, 0.55f, 0.565f, 0.57f, 0.62f);
                    o.leftSlide = Bell(t, 0.68f, 0.755f, 0.84f, 0.90f);
                    slideBack = Mathf.Max(slideBack, Bell(t, 0.765f, 0.80f, 0.815f, 0.83f));
                    break;
            }
            return o;
        }

        void InspectHands(GunModel gun, Look o, Vector3 magMove, ref HandPose r, ref HandPose l)
        {
            if (o.leftAway > 0f) l = HandPose.Lerp(l, arms.Away(false), o.leftAway);
            HandPose H(float curl, float index, float thumb) => Pose(curl, index, thumb);
            if (o.leftMag > 0f)
            {
                var m = H(0.62f, 0.55f, 0.5f);
                Vector3 at = gun.transform.TransformPoint(MagPoint(gun) + (gripMag[index] ? new Vector3(0f, -0.09f, 0f) : Vector3.zero) + magMove);
                gun.LeftHandOnMagazine(at, out m.wrist, out m.forward, out m.palm);
                l = HandPose.Lerp(l, m, o.leftMag);
            }
            if (o.leftSlide > 0f)
            {
                var s = H(0.65f, 0.6f, 0.6f);
                gun.LeftHandOnSlide(gun.slide.TransformPoint(gun.pistol ? new Vector3(0f, 0.015f, -0.02f) : new Vector3(0f, 0.004f, 0f)), out s.wrist, out s.forward, out s.palm);
                l = HandPose.Lerp(l, s, o.leftSlide);
            }
            if (o.leftCover > 0f && gun.cover)
            {
                var c = H(0.55f, 0.45f, 0.5f);
                gun.LeftHandOnSlide(gun.cover.TransformPoint(new Vector3(-0.012f, 0.020f, -0.235f)), out c.wrist, out c.forward, out c.palm);
                l = HandPose.Lerp(l, c, o.leftCover);
            }
            if (o.leftPat > 0f && gun.cover)
            {
                var c = H(0.12f, 0.10f, 0.25f);
                gun.LeftHandOnSlide(gun.cover.TransformPoint(new Vector3(0f, 0.055f, -0.13f)), out c.wrist, out c.forward, out c.palm);
                l = HandPose.Lerp(l, c, o.leftPat);
            }
        }

        // ================================================================ running with it, and walls

        float wallNow, pullNow;
        /// 1 = the barrel is all the way up because something solid is in front of you.
        public float WallShare => wallNow;

        void SprintPose(GunModel gun, float sp, ref Vector3 pos, ref Vector3 rot)
        {
            if (sp <= 0f) return;
            // Looking down at yourself you see what you carry.
            float down = Mathf.InverseLerp(-0.35f, -0.92f, player.cam.transform.forward.y);
            bool small = gun.bare.z < 0.3f;
            Vector3 at = small ? new Vector3(0.050f, -0.150f, 0.315f) : new Vector3(-0.015f, -0.190f, 0.310f);
            Vector3 turn = small ? new Vector3(-24f, -30f, 10f) : new Vector3(-17f, -52f, 16f); // across the chest, muzzle up
            at += new Vector3(0f, 0.055f, 0.030f) * down;
            float step = Mathf.Sin(bob), bounce = Mathf.Abs(Mathf.Cos(bob));
            pos = Vector3.Lerp(pos, at, sp) + new Vector3(step * 0.017f, bounce * 0.016f, 0f) * sp;
            rot = Vector3.Lerp(rot, turn, sp) + new Vector3(bounce * 3f, step * 3.5f, step * 4f) * sp;
        }

        void WallPose(Weapon w, GunModel gun, Transform view, float sp, float aimed, float dt, ref Vector3 pos, ref Vector3 rot)
        {
            float tip = (w.silenced ? gun.capped : gun.bare).z, reach = Mathf.Lerp(w.hip.z, w.eyeRelief, aimed) + tip + 0.13f;
            float gap = 9f;
            bool free = mount && mount.Lying > 0f || switching > 0f || fitting >= 0f || Inspecting || lowered || player.Prone;
            if (!free && Physics.SphereCast(view.position - view.forward * 0.12f, 0.07f, view.forward, out RaycastHit hit, reach + 0.12f, Layers.World, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.normal.y) < 0.65f)
                gap = Mathf.Max(0.05f, hit.distance - 0.05f);
            float over = Mathf.Max(0f, reach - gap);
            // the more there is in the way, the steeper; with the finger on the trigger she pulls it in instead
            bool ready = Aiming || sinceShot < 0.5f;
            float lift = 0f;
            if (over > 0.02f) lift = Mathf.Clamp(Mathf.Acos(Mathf.Clamp((gap - w.hip.z - 0.04f) / Mathf.Max(0.1f, tip), 0.12f, 1f)) * Mathf.Rad2Deg, 20f, 76f) / 76f;
            wallNow = Mathf.MoveTowards(wallNow, ready ? 0f : lift, dt * 3.6f);
            pullNow = Mathf.MoveTowards(pullNow, ready ? Mathf.Min(over, 0.24f) : 0f, dt * 1.6f);
            float s = Mathf.SmoothStep(0f, 1f, wallNow) * (1f - sp * 0.7f);
            float small = Mathf.InverseLerp(0.7f, 0.2f, tip);
            rot += new Vector3(-76f, 8f, -7f) * s;
            pos += Vector3.Lerp(new Vector3(-0.012f, -0.115f, 0.045f), new Vector3(0.0f, -0.045f, -0.02f), small) * s;
            pos.z -= pullNow;
        }

        // ================================================================ grenade: cooking

        /// Seven ticks from the moment the pin is out.
        public const int Ticks = 7;
        public const float TickTime = 0.7f, Fuse = Ticks * TickTime;
        bool cooking, uncook;
        float cooked;
        /// The pin is out and it is still in her hand.
        public bool Cooking => throwing >= 0f && throwGrenade && pinOut && !uncook && throwing < 0.63f;
        /// She stands there with the arm back and waits for you to let go.
        public bool Aimed => Cooking && cooking;
        public float Cooked => cooked;
        /// True in the one frame in which it leaves the hand.
        public bool LetGo { get; private set; }
        /// It falls out of her hand, alive. The number is how long it has been ticking.
        [NonSerialized] public Action<float> Fumbled;

        public void ReleaseThrow() { cooking = false; }

        /// The pin goes back in.
        public bool Uncook()
        {
            if (!Aimed) return false;
            uncook = true; pinOut = false; cooked = 0f;
            Sfx.Play2D("Pin", 0.6f);
            return true;
        }

        public void StopThrow() { throwing = -1f; pinOut = cooking = uncook = false; cooked = 0f; }

        void DropCook()
        {
            if (!Cooking) return;
            float t = cooked;
            StopThrow();
            Fumbled?.Invoke(t);
        }

        void TickCook(float dt)
        {
            LetGo = false;
            if (throwing < 0f) { cooked = 0f; return; }
            if (uncook)
            {
                throwing -= dt * 0.9f;
                if (throwing <= 0f) StopThrow();
                return;
            }
            float before = throwing;
            throwing += dt / (throwGrenade ? 1.0f : 0.7f);
            if (throwGrenade)
            {
                if (cooking) throwing = Mathf.Min(throwing, 0.34f);
                if (pinOut)
                {
                    int was = (int)(cooked / TickTime);
                    cooked += dt;
                    int now = (int)(cooked / TickTime);
                    if (before < 0.63f && now != was && now < Ticks) TickSound(now);
                }
                if (before < 0.63f && throwing >= 0.63f) LetGo = true;
            }
            if (throwing >= 1f) StopThrow();
        }

        public static void TickSound(int n) => Sfx.Play2D(n >= Ticks - 2 ? "TickLast" : "Tick", 0.55f + n * 0.05f, 0f);

        // ================================================================ the long shot

        // ---------------------------------------------------------------- the gun goes away before she uses her hands

        Action afterStow;
        Transform reachFor;
        float stowFor, useHand, drawAt;
        bool busyHand, reloadLater;
        /// The gun is on its way down, or she is still busy with her hands.
        public bool Stowing => afterStow != null || Time.time < drawAt;

        /// What her hand does out there: takes hold of a handle, presses something, or picks something up.
        public enum Touch { Handle, Press, Take }
        Touch touch;
        float closed, sinceTake;
        Transform carried;
        Vector3 carryFrom;
        Quaternion carryTurn, carryHeld;

        /// Puts the gun away, does it, and takes the gun out again. at: what her hand goes to, or null.
        public void Stow(Action then, Transform at = null, Touch how = Touch.Handle)
        {
            if (afterStow != null) return;
            if (throwing >= 0f || inject >= 0f || surgery >= 0f || gadget >= 0f || fitting >= 0f) { then(); return; } // the gun is down already
            afterStow = then; stowFor = 0f; reachFor = at; busyHand = false; work = null; touch = how; closed = 0f;
            Down();
        }

        /// The thing itself comes along in her hand. Only its looks: the real one is already in her pocket.
        public void Carry(Transform thing)
        {
            LetItGo();
            carried = new GameObject("In her hand").transform;
            carried.SetPositionAndRotation(thing.position, thing.rotation);
            foreach (var m in thing.GetComponentsInChildren<MeshRenderer>())
            {
                var f = m.GetComponent<MeshFilter>();
                if (!m.enabled || !f || !f.sharedMesh) continue;
                var g = new GameObject("Part") { layer = Layers.FirstPerson };
                g.transform.SetPositionAndRotation(m.transform.position, m.transform.rotation);
                g.transform.localScale = m.transform.lossyScale;
                g.transform.SetParent(carried, true);
                g.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = m.sharedMaterials; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            carryFrom = thing.position; carryTurn = thing.rotation; carryHeld = Quaternion.identity; sinceTake = 0f;
        }
        void LetItGo() { if (carried) Destroy(carried.gameObject); carried = null; }

        /// As long as she holds the button. Call it every frame.
        public void KeepAway(Transform at, Touch how = Touch.Handle)
        {
            if (Time.time >= drawAt) Down();
            drawAt = Time.time + 0.12f; reachFor = at; busyHand = true; touch = how; work = null;
        }

        public delegate void HandWork(PlayerArms arms, ref HandPose r, ref HandPose l);
        HandWork work;
        /// The same, but the thing itself says where both hands go.
        public void Work(Transform at, HandWork how) { KeepAway(at); work = how; }

        void Down()
        {
            if (Reloading) { reloadLater = true; CancelReload(); }
            inspect = heldR = -1f;
            if (low < 0.5f) Sfx.Play2D("Draw", 0.22f, 0.1f);
        }

        void TickStow(float dt)
        {
            if (afterStow != null)
            {
                stowFor += dt;
                if (low > 0.95f && (!reachFor || useHand > 0.96f) || stowFor > 0.7f)
                {
                    var then = afterStow; afterStow = null;
                    drawAt = Time.time + (reachFor ? touch == Touch.Take ? 0.07f : 0.10f : 0.05f);
                    then();
                }
            }
            if (reloadLater && !Stowing && !lowered && low < 0.05f) { reloadLater = false; StartReload(); }
        }

        /// The empty hand goes to the door, the switch, the box, and does its work there.
        void UseHands(GunModel gun, Transform view, float dt, ref HandPose r, ref HandPose l)
        {
            bool want = reachFor && Stowing && low > 0.30f, out_ = want && afterStow != null || busyHand && want;
            useHand = Mathf.MoveTowards(useHand, want ? 1f : 0f, dt * (busyHand ? 4.5f : want ? 8.5f : 5.2f));
            closed = Mathf.MoveTowards(closed, busyHand && want && useHand < 0.80f || afterStow != null && useHand < 0.80f ? 0f : 1f, dt * 14f);
            if (low > 0.93f && (Stowing || useHand > 0f)) gun.gameObject.SetActive(false);
            if (useHand <= 0f) { if (carried) LetItGo(); return; }
            if (reachFor && (want || busyHand)) reachPoint = view.InverseTransformPoint(reachFor.position);
            bool gone = low > 0.93f;
            if (work != null)
            {
                HandPose a = arms.Away(true), b = arms.Away(false);
                work(arms, ref a, ref b);
                r = HandPose.Lerp(gone ? arms.Away(true) : r, a, useHand); l = HandPose.Lerp(gone ? arms.Away(false) : l, b, useHand);
                return;
            }
            // one quick move: out fast and a little round, soft at the end; the fingers open on the way and close on the thing
            float e = out_ ? 1f - (1f - useHand) * (1f - useHand) * (1f - useHand) : Mathf.SmoothStep(0f, 1f, useHand);
            bool take = touch == Touch.Take;
            Vector3 goal = Vector3.ClampMagnitude(new Vector3(Mathf.Clamp(reachPoint.x, -0.14f, 0.24f), Mathf.Clamp(reachPoint.y, -0.36f, 0.03f), Mathf.Max(0.34f, reachPoint.z)), take ? 0.60f : 0.56f);
            Vector3 start = out_ ? new Vector3(0.27f, -0.36f, 0.16f) : take ? new Vector3(0.14f, -0.50f, 0.20f) : new Vector3(0.26f, -0.46f, 0.12f);
            Vector3 at = Vector3.Lerp(start, goal, e) + new Vector3(0.045f, take ? 0.055f : 0.020f, 0f) * Mathf.Sin(e * Mathf.PI);
            Vector3 ahead = goal.normalized;
            var hand = touch == Touch.Press ? Pose(0.82f, Mathf.Lerp(0.30f, 0.03f, e), 0.75f)
                : take ? Pose(Mathf.Lerp(Mathf.Lerp(0.38f, 0.10f, e), 0.66f, closed), Mathf.Lerp(Mathf.Lerp(0.30f, 0.06f, e), 0.58f, closed), Mathf.Lerp(0.05f, 0.62f, closed))
                : Pose(Mathf.Lerp(0.16f, 0.62f, closed), Mathf.Lerp(0.10f, 0.56f, closed), Mathf.Lerp(0.10f, 0.50f, closed));
            Vector3 way = take ? Vector3.Slerp(new Vector3(-0.30f, 0.40f, 0.86f), ahead * 0.86f + new Vector3(-0.10f, -0.42f, 0.18f), e) : Vector3.Slerp(new Vector3(-0.25f, 0.45f, 0.85f), ahead + new Vector3(-0.16f, 0.12f, 0f), e);
            Vector3 palm = take ? Vector3.Slerp(new Vector3(-0.86f, -0.45f, 0.1f), new Vector3(-0.34f, -0.90f, -0.22f), e) : touch == Touch.Press ? new Vector3(-0.35f, -0.92f, 0f) : new Vector3(-0.90f, -0.30f, 0.25f);
            // busy for a while: two fingers and the thumb rub a little powder, or the thumb leans on the switch
            if (busyHand && touch == Touch.Handle) { hand = Pose(0.52f, 0.40f + 0.05f * Mathf.Sin(Time.time * 7f), 0.60f); way = ahead + new Vector3(-0.12f, 0.05f, 0f); palm = new Vector3(-0.35f, -0.92f, 0.15f); at.y += 0.05f * e; }
            hand.forward = view.TransformDirection(way).normalized;
            hand.palm = Vector3.ProjectOnPlane(view.TransformDirection(palm), hand.forward).normalized;
            hand.wrist = view.TransformPoint(at) - hand.forward * (touch == Touch.Press ? 0.17f : 0.115f) - hand.palm * (take ? 0.040f : 0.015f);
            r = hand;
            if (gone) l = arms.Away(false);
            if (!carried) return;
            // for a blink it still lies there, then it goes along in the closed hand
            sinceTake += dt;
            Quaternion turn = Quaternion.LookRotation(hand.forward, -hand.palm);
            if (sinceTake <= dt) carryHeld = Quaternion.Inverse(turn) * carryTurn;
            float k2 = Mathf.SmoothStep(0f, 1f, sinceTake / 0.07f);
            carried.SetPositionAndRotation(Vector3.Lerp(carryFrom, hand.wrist + hand.forward * 0.105f + hand.palm * 0.045f, k2), turn * carryHeld);
        }
        Vector3 reachPoint;

        /// Sniper rifle: the bullet needs a moment. Keep the finger down and you fly with it.
        /// heard: what everybody else notices of the shot. That comes after the bullet, or they would jump up before it is there.
        void LongShot(Weapon w, RaycastHit hit, Vector3 dir, Action heard) => StartCoroutine(Fly(w, hit, dir, heard));

        IEnumerator Fly(Weapon w, RaycastHit hit, Vector3 dir, Action heard)
        {
            var target = hit.collider.GetComponentInParent<GuardAI>();
            if (target) target.BulletComing = true;
            Collider on = hit.collider;
            Transform t = on.transform;
            Vector3 local = t.InverseTransformPoint(hit.point), normal = hit.normal;
            Vector3 from = player.cam.transform.position + player.cam.transform.forward * 1.35f - player.cam.transform.up * 0.08f;
            bool alive = on.GetComponentInParent<GuardAI>() is GuardAI g0 && !g0.IsOut;
            float damage = w.Damage, pierce = w.pierce;
            void Land() { if (target) target.BulletComing = false; Strike(); heard(); }
            void Strike()
            {
                if (!on) return;
                Vector3 at = t.TransformPoint(local);
                var guard = on.GetComponentInParent<GuardAI>();
                if (guard)
                {
                    BodyPart part = GuardBody.PartOf(on);
                    float wet = Bleeding.Of(guard).Left > 0f ? 1f : 0.15f;
                    guard.TakeHit(damage, part, dir, at, pierce, false, on);
                    Fx.Blood(at, dir, (part == BodyPart.Head ? 1.6f : 1f) * wet);
                    Sfx.Play("ImpactFlesh", at, 0.6f, 25f, 0.1f);
                    if (alive) { HitMarker = 1f; HitWasHead = part == BodyPart.Head; }
                }
                else
                {
                    SentryGun.Power = Mathf.Clamp(damage / 40f, 0.3f, 6f);
                    on.GetComponentInParent<IShootable>()?.OnShot(at);
                    SentryGun.Power = 1f;
                    if (on) Fx.Impact(hit, dir);
                    if (on && on.attachedRigidbody) on.attachedRigidbody.AddForceAtPosition(dir * 6f, at, ForceMode.Impulse);
                }
            }
            bool held = true;
            for (float k = 0f; k < 0.12f && held; k += Time.unscaledDeltaTime) { yield return null; held = Mouse.current != null && Mouse.current.leftButton.isPressed; }
            if (!held || !on || Vector3.Distance(from, hit.point) < 8f || !MissionManager.Playing || player.Dead || BulletCam.On) { Land(); yield break; }
            BulletCam.Follow(from, () => t ? t.TransformPoint(local) : hit.point, Land, false);
        }
    }
}
