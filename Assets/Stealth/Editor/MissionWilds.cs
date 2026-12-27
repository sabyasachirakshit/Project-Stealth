using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Solid = ProjectStealth.EditorTools.AssetFactory.Solid;

namespace ProjectStealth.EditorTools
{
    /// Everything outside the wire: the cemetery, the trail into the jungle, the clearing where the helicopter comes down,
    /// the pad where the first film starts, and Aanya herself.
    public static partial class MissionBuilder
    {
        // ================================================================ where things are

        static readonly Vector2[] Trail = { new Vector2(184f, -2f), new Vector2(212f, -8f), new Vector2(244f, -27f), new Vector2(280f, -24f), new Vector2(316f, -44f), new Vector2(350f, -56f) };
        static readonly Vector2 Clearing = new Vector2(368f, -62f), HomeAt = new Vector2(-440f, -350f), Yard_ = new Vector2(178f, 33f);
        const float GraveWide = 30f, GraveDeep = 23f;

        static float FromTrail(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 0; i + 1 < Trail.Length; i++)
            {
                Vector2 a = Trail[i], d = Trail[i + 1] - a;
                best = Mathf.Min(best, (p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude)).magnitude);
            }
            return best;
        }

        /// Metres outside the trail, the clearing, the cemetery and the home pad.
        static float OutsideWilds(float x, float z)
        {
            float wob = (Mathf.PerlinNoise(x * 0.06f + 3f, z * 0.06f + 8f) - 0.5f) * 2.4f;
            float trail = FromTrail(x, z) - 3.4f + wob, open = (new Vector2(x, z) - Clearing).magnitude - 19f + wob, pad = (new Vector2(x, z) - HomeAt).magnitude - 30f;
            float dx = Mathf.Abs(x - Yard_.x) - GraveWide * 0.5f - 1f, dz = Mathf.Abs(z - Yard_.y) - GraveDeep * 0.5f - 1f;
            float yard = dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz);
            return Mathf.Min(Mathf.Min(trail, open), Mathf.Min(yard, pad));
        }

        /// Walls you cannot see: round the known part of the map, and along the trail.
        static void Edges()
        {
            void Wall(Vector3 at, Vector3 size, float yaw = 0f)
            {
                var g = new GameObject("Mission edge") { layer = Layers.SeeThrough };
                g.transform.SetParent(level, false);
                g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                g.AddComponent<BoxCollider>().size = size;
            }
            Wall(new Vector3(24, 20, 206), new Vector3(410, 60, 1)); Wall(new Vector3(24, 20, -304), new Vector3(410, 60, 1)); Wall(new Vector3(-176, 20, -49), new Vector3(1, 60, 512));
            const float gap = 25f; float mid = -14f;
            Wall(new Vector3(222, 20, (206f + mid + gap) * 0.5f), new Vector3(1, 60, 206f - mid - gap)); Wall(new Vector3(222, 20, (-304f + mid - gap) * 0.5f), new Vector3(1, 60, mid - gap + 304f));
            for (int i = 1; i + 1 < Trail.Length; i++)
            {
                Vector2 a = i == 1 ? new Vector2(222f, mid) : Trail[i], b = Trail[i + 1], d = (b - a).normalized, n = new Vector2(-d.y, d.x), c = (a + b) * 0.5f;
                float yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                foreach (float s in new[] { -1f, 1f }) { Vector2 q = c + n * (s * gap); Wall(new Vector3(q.x, 20f, q.y), new Vector3(1f, 60f, (b - a).magnitude + (i == 1 ? 2f : 9f)), yaw); }
            }
            for (int i = 0; i < 20; i++)
            {
                float a = i * 18f; Vector2 q = Clearing + new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * 31f;
                if (FromTrail(q.x, q.y) < gap - 1f) continue;
                Wall(new Vector3(q.x, 20f, q.y), new Vector3(10.5f, 60f, 1f), a);
            }
        }

        /// Close trees along the trail: it must feel like walking into something dark.
        static int Jungle(System.Random rng, GameObject[] prefabs, Transform forest, List<Vector2> used)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            int n = 0;
            for (int i = 0; i < 9000 && n < 470; i++)
            {
                float x = R(196f, 414f), z = R(-116f, 38f), far = OutsideWilds(x, z);
                if (x < 236f && far > 40f || far < 2.2f || far > 44f || R(0f, 1f) < (far - 14f) / 60f) continue;
                if (terrain.terrainData.GetSteepness((x + TerrainSize / 2f) / TerrainSize, (z + TerrainSize / 2f) / TerrainSize) > 42f) continue;
                int kind = rng.NextDouble() < 0.34 ? rng.Next(6, 8) : rng.Next(0, 6);
                float gap = kind >= 6 ? 1.7f : 3.0f;
                var p = new Vector2(x, z);
                if (used.Any(u => (u - p).sqrMagnitude < gap * gap)) continue;
                used.Add(p);
                var t = ((GameObject)PrefabUtility.InstantiatePrefab(prefabs[kind], forest)).transform;
                t.SetPositionAndRotation(On(x, z, -0.08f), Quaternion.Euler(R(-4f, 4f), R(0f, 360f), R(-4f, 4f)));
                t.localScale = Vector3.one * R(0.85f, 1.35f);
                n++;
            }
            return n;
        }

        static void WildRocks(System.Random rng, Transform rocks)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            string[] all = { "RockA", "RockB", "StoneA", "StoneB", "Log", "Stump", "BoulderA", "Log" };
            for (int i = 0, n = 0; i < 1500 && n < 120; i++)
            {
                float x = R(200f, 400f), z = R(-104f, 24f), far = OutsideWilds(x, z);
                string what = all[rng.Next(all.Length)];
                if (far < (what == "BoulderA" ? 2.5f : what == "Log" ? 1.6f : 0.4f) || far > 16f) continue;
                Rock(rocks, what, x, z, R(0f, 360f), R(0.7f, 1.5f)); n++;
            }
            // a tree has come down across the path: over it or round it
            Rock(rocks, "Log", 262f, -26f, 100f, 1.25f);
        }

        // ================================================================ the cemetery

        static void Cemetery()
        {
            var rng = new System.Random(77);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Transform yard = Group("Cemetery", new Vector3(Yard_.x, 0f, Yard_.y));
            Transform G(string piece, Vector3 at, float yaw, Vector3 box, Vector3 centre = default, float scale = 1f)
            {
                Transform t = AssetFactory.Spawn("Graves", yard, at, yaw, Solid.None, false, null, piece, scale);
                t.name = piece == "Rail" ? "Iron fence" : piece == "Crypt" ? "Crypt" : "Grave " + piece;
                if (box != Vector3.zero) { var c = t.gameObject.AddComponent<BoxCollider>(); c.size = box; c.center = centre == default ? Vector3.up * box.y * 0.5f : centre; }
                return t;
            }
            float w = GraveWide * 0.5f, d = GraveDeep * 0.5f;
            // iron fence with stone posts; the gate looks at the helipad, and one corner has fallen down long ago
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2; float half = alongX ? w : d; int n = Mathf.RoundToInt(half);
                for (int i = 0; i < n; i++)
                {
                    float at = -half + (i + 0.5f) * (half * 2f / n);
                    if (side == 0 && Mathf.Abs(at) < 1.5f) continue;
                    if (side == 1 && at > half - 4.5f) continue;
                    Vector3 p = alongX ? new Vector3(at, 0f, side == 0 ? -d : d) : new Vector3(side == 2 ? -w : w, 0f, at);
                    G("Rail", p, (alongX ? 0f : 90f) + R(-0.6f, 0.6f), new Vector3(2f, 1.4f, 0.08f)).localRotation *= Quaternion.Euler(R(-2f, 2f), 0f, R(-0.8f, 0.8f));
                }
                for (float at = -half; at <= half + 0.1f; at += half * 0.5f) { if (side == 0 && Mathf.Abs(at) < 2f || !alongX && Mathf.Abs(at) > half - 0.1f) continue; G("Post", alongX ? new Vector3(at, 0f, side == 0 ? -d : d) : new Vector3(side == 2 ? -w : w, 0f, at), 0f, new Vector3(0.36f, 1.7f, 0.36f)); }
            }
            foreach (float s in new[] { -1f, 1f }) G("Post", new Vector3(s * 1.5f, 0f, -d), 0f, new Vector3(0.36f, 1.7f, 0.36f));
            G("Arch", new Vector3(0f, 0f, -d), 0f, Vector3.zero);
            for (int i = 0; i < 2; i++) { var fallen = G("Rail", new Vector3(w - 3f + i * 1.4f, 0.08f, d - 0.6f - i * 0.5f), 12f + i * 25f, Vector3.zero); fallen.localRotation *= Quaternion.Euler(84f, 0f, 0f); }

            // the path, and the crypt at its end
            for (int i = 0; i < 13; i++) Box("Slab", new Vector3(R(-0.12f, 0.12f), 0.012f, -d + 0.8f + i * 1.28f), new Vector3(R(1.1f, 1.45f), 0.05f, 1.12f), "GraveStone", yard, false, 0, R(-4f, 4f), true);
            var crypt = G("Crypt", new Vector3(0f, 0f, d - 4.3f), 0f, Vector3.zero);
            foreach (var (c, s) in new[] { (new Vector3(0f, 1.8f, 1.6f), new Vector3(3.5f, 3.6f, 0.7f)), (new Vector3(-1.5f, 1.8f, 0f), new Vector3(0.6f, 3.6f, 4f)), (new Vector3(1.5f, 1.8f, 0f), new Vector3(0.6f, 3.6f, 4f)), (new Vector3(0f, 1.8f, -1.5f), new Vector3(3f, 3.6f, 0.4f)), (new Vector3(0f, 0.14f, 0f), new Vector3(4f, 0.28f, 4.6f)), (new Vector3(0f, 3.5f, 0f), new Vector3(3.9f, 0.6f, 4.5f)) }) { var b = crypt.gameObject.AddComponent<BoxCollider>(); b.center = c; b.size = s; }

            string[] stones = { "RoundStone", "Cross", "Tall", "RoundStone", "Broken", "Cross" };
            foreach (float side in new[] { -1f, 1f })
                for (int row = 0; row < 5; row++)
                    for (int k = 0; k < 4; k++)
                    {
                        float x = side * (2.9f + k * 3.0f) + R(-0.25f, 0.25f), z = -d + 3.6f + row * 4.0f + R(-0.2f, 0.2f);
                        if (rng.NextDouble() < 0.10) continue;
                        if (rng.NextDouble() < 0.10) { G("Tomb", new Vector3(x, 0f, z - 0.6f), R(-3f, 3f), new Vector3(1.3f, 0.8f, 2.4f)); continue; }
                        string s = stones[rng.Next(stones.Length)];
                        var g = G(s, new Vector3(x, -0.03f, z), R(-7f, 7f), new Vector3(0.8f, s == "Broken" ? 0.55f : 1.2f, 0.36f), default, R(0.9f, 1.12f));
                        g.localRotation *= Quaternion.Euler(R(-5f, 5f), 0f, R(-4f, 4f));
                        G("Mound", new Vector3(x, 0f, z - 1.35f), R(-4f, 4f), Vector3.zero);
                        if (rng.NextDouble() < 0.34) G("Flowers", new Vector3(x + R(-0.2f, 0.2f), 0.05f, z - 0.45f), R(0f, 360f), Vector3.zero);
                    }
            // a few lights that somebody still comes to light
            foreach (var p in new[] { new Vector3(-1.9f, 0f, -d + 0.9f), new Vector3(1.35f, 0.45f, d - 6.35f), new Vector3(-8.7f, 0f, -1.2f), new Vector3(9.3f, 0f, 3.1f) })
            {
                G("Lantern", p, R(0f, 90f), Vector3.zero);
                Lamp("Candle", yard, p + Vector3.up * 0.32f, Vector3.zero, new Color(1f, 0.62f, 0.26f), 2.4f, 5.5f, 0f);
            }
            Supply(new Vector3(Yard_.x - 1.4f, 0.30f, Yard_.y + d - 6.0f), SupplyPickup.Kind.Injection, 2, "Take the injections", 20f);
            footprints.Add(new Rect(Yard_.x - 1f, Yard_.y - d, 2f, GraveDeep - 6f));
        }

        // ================================================================ the helicopter

        /// The machine with lamps, blades and engine. Its wheels stand on the zero of the parent.
        static HeliRig Machine(Transform parent, bool real)
        {
            Transform t = AssetFactory.Spawn("Helicopter", parent, Vector3.zero);
            t.name = "Helicopter";
            var rig = t.gameObject.AddComponent<HeliRig>();
            rig.rotor = t.Find("Rotor"); rig.tail = t.Find("TailRotor");
            Light L(string n, Vector3 at, Color c, float power, float range) { var l = Lamp(n, t, at, Vector3.zero, c, power, range, 0f); l.renderMode = LightRenderMode.ForcePixel; return l; }
            Color red = new Color(1f, 0.10f, 0.06f), green = new Color(0.12f, 1f, 0.30f);
            rig.red = new[] { L("Red lamp", new Vector3(-1.6f, 1.36f, 3.05f), red, 6f, 5f), L("Red beacon", new Vector3(0f, 3.75f, -1.75f), red, 11f, 10f), L("Belly lamp", new Vector3(0f, 0.35f, -0.6f), red, 6f, 6f) };
            rig.green = new[] { L("Green lamp", new Vector3(1.6f, 1.36f, 3.05f), green, 6f, 5f), L("Tail lamp", new Vector3(0f, 5.3f, -11.05f), green, 11f, 10f) };
            rig.cabin = L("Cabin lamp", new Vector3(0f, 2.55f, -0.6f), new Color(1f, 0.30f, 0.18f), 9f, 5.5f);
            if (real) rig.door = L("Door lamp", new Vector3(1.9f, 2.9f, -0.45f), new Color(1f, 0.90f, 0.74f), 13f, 9f);
            var s = Lamp("Landing light", t, new Vector3(0f, 0.68f, 4.1f), new Vector3(38f, 0f, 0f), new Color(1f, 0.96f, 0.86f), 190f, 42f, 62f);
            rig.landing = s;
            rig.engine = Loop(t, "HeliLoop", 0.85f, 130f);
            // glowing glass on the lamps themselves is part of the model; the crew
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                Transform man = Group("Pilot", new Vector3(x, 1.18f, 2.42f), t);
                Box("Body", new Vector3(0f, 0.38f, 0f), new Vector3(0.40f, 0.55f, 0.26f), "Canvas", man, false); Box("Lap", new Vector3(0f, 0.10f, 0.22f), new Vector3(0.36f, 0.16f, 0.46f), "Canvas", man, false);
                var helmet = AssetPrimitive(PrimitiveType.Sphere, "Helmet", new Vector3(0f, 0.80f, 0.02f), new Vector3(0.27f, 0.30f, 0.30f), "PaintDark", man); var visor = AssetPrimitive(PrimitiveType.Sphere, "Visor", new Vector3(0f, 0.79f, 0.075f), new Vector3(0.22f, 0.15f, 0.22f), "Lens", man);
                foreach (var c in new[] { helmet, visor }) { var col = c.GetComponent<Collider>(); if (col) Object.DestroyImmediate(col); }
            }
            if (!real) return rig;
            var hull = t.Find("Body").gameObject.AddComponent<MeshCollider>();
            hull.sharedMesh = t.Find("Body").GetComponent<MeshFilter>().sharedMesh;
            hull.sharedMaterial = AssetFactory.MetalPhysics;
            return rig;
        }

        static ExtractionHeli wayOut;

        static void Extraction()
        {
            // The pad beside the base stays, but nobody lands there tonight.
            Transform pad = Group("Helipad", new Vector3(172f, 0f, 0f));
            Box("Pad", new Vector3(0f, 0.03f, 0f), new Vector3(20f, 0.08f, 20f), "Asphalt", pad);
            foreach (float s in new[] { -1f, 1f }) Box("H", new Vector3(s * 2f, 0.08f, 0f), new Vector3(0.7f, 0.02f, 6f), "PaintWhite", pad, false);
            Box("H", new Vector3(0f, 0.08f, 0f), new Vector3(3.4f, 0.02f, 0.7f), "PaintWhite", pad, false);
            foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f }) Box("Pad lamp", new Vector3(a * 9.4f, 0.14f, b * 9.4f), new Vector3(0.2f, 0.14f, 0.2f), "PaintGrey", pad, false);
            foreach (var (x, z, yaw) in new[] { (-8.4f, -8.2f, 12f), (-7.2f, -8.6f, 40f), (8.2f, -8.4f, 5f) }) AssetFactory.Spawn("WoodCrate", pad, new Vector3(x, 0.07f, z), yaw, Solid.Box);
            MissionBuilder.BarrelRow(pad, new Vector3(-8.6f, 0.07f, 7.2f), 2, true); // red means fuel, here too
            // a sign at the start of the trail
            Transform sign = Group("Sign", On(193.5f, 2.2f), null, -70f);
            Box("Post", new Vector3(0f, 0.7f, 0f), new Vector3(0.09f, 1.4f, 0.09f), "Timber", sign); Box("Board", new Vector3(0.12f, 1.22f, 0.06f), new Vector3(0.9f, 0.24f, 0.03f), "Timber", sign, false); Box("Arrow", new Vector3(0.20f, 1.22f, 0.08f), new Vector3(0.5f, 0.05f, 0.01f), "PaintWhite", sign, false);

            // the clearing
            Transform root = Group("Extraction", Vector3.zero);
            Vector3 at = On(Clearing.x, Clearing.y, 0.02f);
            Transform body = Group("Body", at, root, 205f);
            var rig = Machine(body, true);
            wayOut = root.gameObject.AddComponent<ExtractionHeli>();
            wayOut.body = body; wayOut.rig = rig; wayOut.burnt = AssetFactory.Get("Burnt");
            body.gameObject.AddComponent<ShotRelay>().target = wayOut;
            var disc = Group("Blade circle", new Vector3(0f, 3.95f, -0.35f), rig.transform);
            for (int i = 0; i < 3; i++) { var c = Group("Part", Vector3.zero, disc, i * 30f).gameObject.AddComponent<BoxCollider>(); c.size = new Vector3(13f, 0.10f, 13f); }
            disc.gameObject.AddComponent<RotorHit>().heli = wayOut;
            var door = Group("Door", new Vector3(1.45f, 1.35f, -0.45f), rig.transform).gameObject.AddComponent<HeliDoor>();
            door.heli = wayOut;
            markers[ObjectiveId.Extract] = Group("Extraction point", On(Clearing.x, Clearing.y, 0.2f) + Quaternion.Euler(0f, 205f, 0f) * new Vector3(3.2f, 0f, -0.45f), root);
            // chemlights in the grass that show the pilot where to come down
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad; Vector3 p = On(Clearing.x + Mathf.Sin(a) * 11f, Clearing.y + Mathf.Cos(a) * 11f, 0.05f);
                Box("Signal light", p, new Vector3(0.03f, 0.03f, 0.18f), i % 2 == 0 ? "GlowRed" : "GlowGreen", root, false, 0, i * 47f);
                if (i % 2 == 0) Lamp("Signal glow", root, p + Vector3.up * 0.25f, Vector3.zero, new Color(1f, 0.15f, 0.10f), 3.2f, 5.5f, 0f);
            }
        }

        // ================================================================ films and welcome screen

        static GuardBody Actress(Transform parent, bool gun)
        {
            var a = CharacterFactory.MakeAanya(gun);
            a.transform.SetParent(parent, false);
            return a;
        }

        static Film Films(Vector3 start)
        {
            var go = new GameObject("Films");
            var film = go.AddComponent<Film>();
            var cam = new GameObject("Film camera").AddComponent<Camera>();
            cam.transform.SetParent(go.transform, false);
            cam.nearClipPlane = 0.06f; cam.farClipPlane = 1200f; cam.depth = 5; cam.enabled = false; cam.cullingMask = ~(1 << Layers.FirstPerson);
            var ex = cam.GetUniversalAdditionalCameraData(); ex.renderPostProcessing = true; ex.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            film.eye = cam;
            film.key = Lamp("Key light", go.transform, Vector3.zero, Vector3.zero, Color.white, 5f, 12f, 0f);
            film.key.enabled = false;
            film.aanya = Actress(go.transform, false);
            film.sitHips = CharacterFactory.AanyaSit;
            var chest = LimbIK.Find(film.aanya.model, "Bip01 Spine2");
            var bag = Group("Parachute bag", Vector3.zero, go.transform);
            foreach (var b in new[] { new Vector3(0.27f, 0.45f, 0.125f), new Vector3(0.295f, 0.425f, 0.115f), new Vector3(0.275f, 0.43f, 0.145f), new Vector3(0.31f, 0.40f, 0.095f) }) Box("Pack", Vector3.zero, b, "Aanya_gear", bag, false);
            foreach (var b in new[] { new Vector3(0.215f, 0.235f, 0.03f), new Vector3(0.235f, 0.215f, 0.022f) }) Box("Flap", new Vector3(0f, 0.055f, -0.082f), b, "Aanya_pouch", bag, false);
            Box("Lower pocket", new Vector3(0f, -0.135f, -0.082f), new Vector3(0.20f, 0.10f, 0.035f), "Aanya_pouch", bag, false);
            foreach (float s in new[] { -1f, 1f }) { Box("Webbing", new Vector3(s * 0.065f, 0f, -0.078f), new Vector3(0.022f, 0.432f, 0.046f), "Aanya_strap", bag, false); Box("Buckle", new Vector3(s * 0.065f, -0.062f, -0.104f), new Vector3(0.030f, 0.026f, 0.010f), "PaintDark", bag, false); }
            Box("Handle", new Vector3(0f, 0.232f, -0.01f), new Vector3(0.09f, 0.016f, 0.024f), "Aanya_strap", bag, false);
            foreach (float s in new[] { -1f, 1f }) { Box("Strap", new Vector3(s * 0.105f, 0.065f, 0.268f), new Vector3(0.042f, 0.36f, 0.010f), "Aanya_strap", bag, false); Box("Strap", new Vector3(s * 0.105f, 0.240f, 0.12f), new Vector3(0.042f, 0.010f, 0.305f), "Aanya_strap", bag, false); }
            bag.position = chest.position - film.aanya.transform.forward * 0.185f + Vector3.down * 0.06f; bag.rotation = film.aanya.transform.rotation;
            bag.SetParent(chest, true);
            film.backpack = bag.gameObject;
            film.chute = AssetFactory.Spawn("Parachute", go.transform, Vector3.zero);
            var rigHolder = Group("Film helicopter", Vector3.zero, go.transform);
            film.heli = rigHolder.gameObject.AddComponent<HeliRig>();
            var inner = Machine(rigHolder, false);
            EditorUtility.CopySerialized(inner, film.heli); Object.DestroyImmediate(inner);

            // home: a small pad somewhere else entirely
            Vector3 h = On(HomeAt.x, HomeAt.y);
            Transform set = Group("Home pad", h, go.transform);
            film.homeSet = set.gameObject;
            film.home = Group("Home spot", h + Vector3.up * 0.06f, go.transform, 20f);
            Box("Pad", new Vector3(0f, 0.01f, 0f), new Vector3(34f, 0.08f, 34f), "Asphalt", set, true, 0, 20f);
            for (int i = 0; i < 24; i++) { float a = i * 15f * Mathf.Deg2Rad; Box("Ring", new Vector3(Mathf.Sin(a) * 9f, 0.056f, Mathf.Cos(a) * 9f), new Vector3(1.6f, 0.01f, 0.25f), "PaintWhite", set, false, 0, i * 15f); }
            foreach (var (x, z, yaw) in new[] { (-13f, 9f, 70f), (-13.5f, 5f, 70f), (12f, 14f, -40f) }) AssetFactory.Spawn("Container", set, new Vector3(x, 0.05f, z), yaw, Solid.None, false, new Dictionary<string, string> { { "Container", "PaintGreen" } });
            AssetFactory.Spawn("Truck", set, new Vector3(-10f, 0.05f, -11f), 35f); AssetFactory.Spawn("Jeep", set, new Vector3(15f, 0.05f, -9f), -120f);
            foreach (var (x, z) in new[] { (4f, 12.5f), (5.2f, 12.8f), (4.6f, 13.6f), (-6f, 13f) }) AssetFactory.Spawn("SupplyBox", set, new Vector3(x, 0.05f, z), x * 40f);
            foreach (var (x, z, yaw) in new[] { (-15f, -2f, 90f), (14f, 4f, -90f), (2f, 16f, 180f) }) { var post = AssetFactory.Spawn("LampPost", set, new Vector3(x, 0f, z), yaw); Lamp("Flood", set, new Vector3(x * 0.88f, 5.6f, z * 0.88f), new Vector3(90f, 0f, 0f), new Color(1f, 0.82f, 0.58f), 260f, 24f, 118f); }
            foreach (var (x, z, yaw, type) in new[] { (7.5f, 8.5f, 200f, GuardType.Officer), (-8.5f, 1f, 80f, GuardType.Rifleman), (11f, -3f, -80f, GuardType.Rifleman) })
            {
                var man = Extra(type, set); man.transform.localPosition = new Vector3(x, 0.05f, z); man.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            film.landing = Group("Landing", start, go.transform, Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(-10f, 0f, 20f) - start, Vector3.up)).eulerAngles.y);
            film.ride = wayOut;
            set.gameObject.SetActive(false); rigHolder.gameObject.SetActive(false); film.chute.gameObject.SetActive(false);
            go.SetActive(false);
            return film;
        }

        /// A soldier who only stands there.
        static GuardBody Extra(GuardType type, Transform parent)
        {
            var man = (GameObject)Object.Instantiate(CharacterFactory.Load(type).gameObject, parent);
            man.name = "Soldier of ours";
            Object.DestroyImmediate(man.GetComponent<GuardAI>()); Object.DestroyImmediate(man.GetComponent<UnityEngine.AI.NavMeshAgent>());
            foreach (var j in man.GetComponentsInChildren<Joint>()) Object.DestroyImmediate(j);
            foreach (var c in man.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var x in man.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(x);
            var body = man.GetComponent<GuardBody>();
            body.bones = Array.Empty<Rigidbody>();
            return body;
        }

        /// From the hill where you start, over the fence into the base. Aanya stands in front of it.
        static MainMenu Welcome(Vector3 start)
        {
            var go = new GameObject("Main menu");
            var menu = go.AddComponent<MainMenu>();
            var set = Group("Menu picture", Vector3.zero);
            var cam = new GameObject("Menu camera").AddComponent<Camera>();
            cam.transform.SetParent(set, false);
            cam.nearClipPlane = 0.08f; cam.farClipPlane = 900f; cam.depth = 4; cam.enabled = false; cam.cullingMask = ~(1 << Layers.FirstPerson); cam.fieldOfView = 40f;
            var ex = cam.GetUniversalAdditionalCameraData(); ex.renderPostProcessing = true; ex.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            Vector3 way = Vector3.ProjectOnPlane(new Vector3(-22f, 0f, 8f) - start, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, way);
            Vector3 her = On(start.x + way.x * 1.5f + right.x * 2.2f, start.z + way.z * 1.5f + right.z * 2.2f);
            var a = Actress(set, true);
            a.transform.position = her;
            a.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(-156f, Vector3.up) * way);
            menu.view = cam;
            menu.from = Group("Menu from", her - way * 2.15f - right * 1.02f + Vector3.up * 1.56f, set); menu.to = Group("Menu to", her - way * 1.95f - right * 0.84f + Vector3.up * 1.62f, set); menu.lookAt = Group("Menu look", her + way * 12f + right * 0.45f + Vector3.up * 1.35f, set);
            menu.set = set.gameObject;
            Lamp("Menu key", set, her - way * 1.7f - right * 1.6f + Vector3.up * 2.2f, Vector3.zero, new Color(1f, 0.86f, 0.70f), 3.0f, 5f, 0f); Lamp("Menu rim", set, her + way * 1.6f + right * 0.8f + Vector3.up * 2.3f, Vector3.zero, new Color(0.45f, 0.66f, 1f), 4f, 3.4f, 0f);
            set.gameObject.SetActive(false);
            return menu;
        }

        static void HerBody(GameObject player)
        {
            var a = CharacterFactory.MakeAanya(false);
            a.name = "Aanya";
            var pb = a.gameObject.AddComponent<PlayerBody>();
            pb.body = a;
            pb.legs = CharacterFactory.LegsOnly(a);
            pb.rest = a.model.GetComponentsInChildren<MeshRenderer>();
            // the same guns as in your hands, light ones, only for the shadow and the cameras
            var mine = player.GetComponent<PlayerWeapons>().weapons;
            pb.held = mine.Select(w => CharacterFactory.HeldGun(w.model.name, a.transform)).ToArray();
            a.transform.position = player.transform.position;
        }
    }
}
