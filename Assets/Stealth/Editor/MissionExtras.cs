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
    /// The northern part of the base, the bunker under it, and the briefing room.
    public static partial class MissionBuilder
    {
        static Transform Put(string m, Transform b, float x, float y, float z, float yaw = 0f, Solid s = Solid.Box) => AssetFactory.Spawn(m, b, new Vector3(x, y, z), yaw, s);

        // ================================================================ toilets

        /// A row of cubicles wall to wall, with a wash stand at the end.
        static void ToiletBlock(Vector3 pos, float yaw, int n, Transform parent = null, bool stand = true)
        {
            Transform row = Group("Toilets", pos, parent, yaw);
            const float Wide = 1.26f;
            for (int i = 0; i < n; i++)
            {
                Transform t = AssetFactory.Spawn("Latrine", row, new Vector3((i - (n - 1) * 0.5f) * Wide, 0f, 0f), 0f);
                t.name = "Field toilet";
                void Solid_(Vector3 at, Vector3 size) { var g = new GameObject("Wall"); g.transform.SetParent(t, false); g.transform.localPosition = at; g.AddComponent<BoxCollider>().size = size; }
                Solid_(new Vector3(0f, 0.05f, 0f), new Vector3(1.24f, 0.10f, 1.36f));
                Solid_(new Vector3(0f, 1.2f, 0.64f), new Vector3(1.24f, 2.3f, 0.06f));
                foreach (float s in new[] { -1f, 1f }) { Solid_(new Vector3(s * 0.60f, 1.2f, 0f), new Vector3(0.05f, 2.3f, 1.3f)); Solid_(new Vector3(s * 0.55f, 1.2f, -0.63f), new Vector3(0.13f, 2.3f, 0.08f)); }
                Solid_(new Vector3(0f, 2.36f, 0f), new Vector3(1.3f, 0.14f, 1.5f));
                Solid_(new Vector3(0f, 0.37f, 0.37f), new Vector3(1.12f, 0.54f, 0.52f));
                Transform door = t.Find("Door");
                var leaf = new GameObject("Leaf");
                leaf.transform.SetParent(door, false);
                leaf.transform.localPosition = new Vector3(0.475f, 0.96f, 0f);
                leaf.AddComponent<BoxCollider>().size = new Vector3(0.94f, 1.92f, 0.05f);
                leaf.AddComponent<NavIgnore>();
                var l = t.gameObject.AddComponent<Latrine>();
                l.door = door;
                l.front = Group("Front", new Vector3(0f, 0f, -1.35f), t);
                Vector3 hips = CharacterFactory.SitOffset;
                l.seat = Group("Seat", new Vector3(0f, 0.80f - hips.y, 0.25f) + Quaternion.Euler(0f, 180f, 0f) * new Vector3(-hips.x, 0f, -hips.z), t, 180f);
                if (i % 2 == 0 && parent == null) Lamp("Cubicle lamp", t, new Vector3(0f, 2.1f, 0.05f), Vector3.zero, new Color(1f, 0.90f, 0.72f), 1.1f, 1.9f, 0f);
            }
            if (!stand) return;
            Transform wash = Put("WashStand", row, n * Wide * 0.5f + 1.45f, 0f, 0.25f);
            wash.name = "Wash stand";
            if (parent == null)
            {
                spots.Add(("Toilets", pos));
                // duckboards to stand on, because the ground here is always wet
                for (int i = 0; i < Mathf.CeilToInt(n * Wide / 0.2f); i++) Box("Board", new Vector3((i + 0.5f) * 0.2f - n * Wide * 0.5f, 0.03f, -1.25f), new Vector3(0.15f, 0.04f, 0.95f), "Timber", row, false);
                Vector3 mid = pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(1.05f, 0f, -0.3f);
                bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 1f;
                float fw = n * Wide + 2.6f, fd = 2.6f;
                footprints.Add(turned ? new Rect(mid.x - fd * 0.5f, mid.z - fw * 0.5f, fd, fw) : new Rect(mid.x - fw * 0.5f, mid.z - fd * 0.5f, fw, fd));
            }
        }

        // ================================================================ the north

        static void NorthBase()
        {
            Box("Far road", new Vector3(10f, 0.0215f, 131f), new Vector3(204f, 0.03f, 6f), "Asphalt");
            Box("North link", new Vector3(-40f, 0.0205f, 101.7f), new Vector3(5f, 0.03f, 52.6f), "Asphalt");

            // 17. Motor pool: the trucks are looked after here
            Transform mp = Building("Motor pool", new Vector3(-66f, 0f, 148f), 30f, 18f, 6f, "MetalSheet", "Concrete", "MetalRoof",
                south: new[] { Door(-8.5f, 5.2f, 4.4f), Door(1f, 5.2f, 4.4f), Door(9.5f, 1.4f) }, east: new[] { Door(-4f) }, north: new[] { new Hole(-6f, 6f, 3.8f, 5f), new Hole(6f, 6f, 3.8f, 5f) }, pitched: true);
            AssetFactory.Spawn("Truck", mp, new Vector3(-8.5f, 0.05f, 1.5f), 180f, Solid.Mesh, true);
            AssetFactory.Spawn("Jeep", mp, new Vector3(1f, 0.05f, 1.6f), 176f, Solid.Mesh, true);
            for (int i = 0; i < 3; i++) Put("Shelf", mp, 6.4f + i * 3.1f, 0f, 7.9f);
            Put("Table", mp, 12.8f, 0f, 2f, 90f); Put("Table", mp, 12.8f, 0f, 4.4f, 90f); Put("Locker", mp, 14.2f, 0f, -1.4f, 90f); Put("Locker", mp, 14.2f, 0f, -2.6f, 90f);
            BarrelRow(mp, new Vector3(-13.6f, 0f, 6.6f), 5, false); BarrelRow(mp, new Vector3(5.6f, 0f, -6.8f), 3, true);
            // an inspection pit, a hoist and a chain with a hook
            foreach (float s in new[] { -1f, 1f }) Box("Gantry leg", new Vector3(-3.7f, 2.3f, 1.5f + s * 3f), new Vector3(0.22f, 4.6f, 0.22f), "PaintYellow", mp, true, 0, 0f, true);
            Box("Gantry beam", new Vector3(-3.7f, 4.7f, 1.5f), new Vector3(0.26f, 0.34f, 6.6f), "PaintYellow", mp, false); Box("Hoist", new Vector3(-3.7f, 4.36f, 2.2f), new Vector3(0.36f, 0.34f, 0.5f), "PaintDark", mp, false); Box("Chain", new Vector3(-3.7f, 3.3f, 2.2f), new Vector3(0.03f, 1.8f, 0.03f), "Steel", mp, false); Box("Hook", new Vector3(-3.7f, 2.35f, 2.2f), new Vector3(0.12f, 0.2f, 0.06f), "PaintRed", mp, false);
            CeilingLamp(mp, -8f, 6f, 0f, 12f); CeilingLamp(mp, 2f, 6f, 0f, 12f); CeilingLamp(mp, 11f, 6f, 1f, 10f, 0.8f);
            AmmoAt(-53.2f, 0.83f, 150f); Med(-53.2f, 0.83f, 152.6f, 2);

            // 18. Second barracks, in brick
            Transform bb = Building("North barracks", new Vector3(-16f, 0f, 148f), 26f, 12f, 3.3f, "Brick", "Planks", "MetalRoof",
                south: new[] { Door(-3f, 1.7f), Window(-10f), Window(-6.5f), Window(3f), Window(8f) }, north: new[] { Window(-9f), Window(-3f), Window(3f), Window(9f) }, east: new[] { Door(0f) }, pitched: true);
            Wall(bb, new Vector3(5f, 0f, 0f), false, 11.4f, 3.3f, "PlasterCream", false, 1f, Door(-2f));
            for (int i = 0; i < 4; i++) { float x = -11.6f + i * 3.8f; Put("Bunk", bb, x, 0f, 4.6f); Put("Locker", bb, x + 1.75f, 0f, 5.4f); }
            foreach (float x in new[] { -11.6f, -8f }) Put("Bunk", bb, x, 0f, -4.6f, 180f);
            northBeds.Clear(); northBeds.Add((new Vector3(-16f - 7.8f, 0f, 152.6f), 0f));
            Put("Table", bb, 8.6f, 0f, 1.4f); ChairAt(bb, new Vector3(8f, 0f, 2.3f), 180f, true); ChairAt(bb, new Vector3(9.4f, 0f, 0.5f), 0f); Put("Shelf", bb, 11f, 0f, 5.3f); Put("Desk", bb, 12.2f, 0f, -3.4f, 90f);
            Box("Pin board", new Vector3(5.18f, 1.7f, 2.4f), new Vector3(0.03f, 0.9f, 1.5f), "Cardboard", bb, false); foreach (var (dy, dz) in new[] { (0.15f, -0.4f), (-0.1f, 0.1f), (0.2f, 0.45f) }) Box("Note", new Vector3(5.2f, 1.7f + dy, 2.4f + dz), new Vector3(0.01f, 0.26f, 0.2f), "PaintWhite", bb, false);
            CeilingLamp(bb, -8f, 3.3f, 0f, 10f, 0.6f); CeilingLamp(bb, 0f, 3.3f, 0f, 9f, 0.6f); CeilingLamp(bb, 9f, 3.3f, 0f, 9f);
            Med(-7.6f, 0.83f, 149.4f);

            // 19. Radio station: a tall mast you can see from everywhere
            Transform rs = Building("Radio station", new Vector3(30f, 0f, 148f), 14f, 10f, 3.4f, "Concrete", "Tiles", "MetalRoof",
                south: new[] { Door(-3.5f), Window(2.5f, 2.2f) }, west: new[] { Window(1f) }, east: new[] { Window(-1f) }, north: new[] { Window(0f) });
            for (int i = 0; i < 3; i++) Put("Desk", rs, -4.4f + i * 2.6f, 0f, 4.1f); for (int i = 0; i < 3; i++) Put("ServerRack", rs, 3.6f + i * 1.1f, 0f, 4.1f);
            ChairAt(rs, new Vector3(-1.8f, 0f, 3.1f), 0f, true); Put("Table", rs, 4.8f, 0f, -1.8f, 90f); Put("Locker", rs, -6.4f, 0f, 1f, -90f);
            CeilingLamp(rs, -2.5f, 3.4f, 0f, 9f); CeilingLamp(rs, 3.5f, 3.4f, 0f, 9f);
            AssetFactory.Spawn("Radar", rs, new Vector3(0.4f, 3.6f, 2.6f), 140f);
            RoofLadder(rs, 14f, 3.4f, -2.4f);
            CrateAt(rs, new Vector3(-3.4f, 3.6f, 2f), 1f, 12f);
            Transform mast = Group("Radio mast", new Vector3(43.5f, 0f, 150f));
            Box("Foot", new Vector3(0f, 0.2f, 0f), new Vector3(2.4f, 0.4f, 2.4f), "Concrete", mast);
            const float Tall = 34f;
            Vector3 L(int i, float y) { float w = Mathf.Lerp(0.85f, 0.22f, y / Tall); return new Vector3(i == 0 || i == 3 ? -w : w, y, i < 2 ? -w : w); }
            void Strut(Vector3 a, Vector3 b, float thick, string mat, bool solid = false) { var g = Box("Strut", (a + b) * 0.5f, new Vector3(thick, thick, Vector3.Distance(a, b)), mat, mast, solid, 0, 0f, true); g.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up); }
            for (int s = 0; s < 12; s++)
            {
                float y0 = 0.4f + s * 2.8f, y1 = Mathf.Min(Tall, y0 + 2.8f);
                string mat = s / 2 % 2 == 0 ? "PaintRed" : "PaintWhite";
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Strut(L(i, y0), L(i, y1), 0.10f, mat, s < 2); Strut(L(i, y1), L(j, y1), 0.05f, mat); Strut(L(s % 2 == 0 ? i : j, y0), L(s % 2 == 0 ? j : i, y1), 0.045f, mat); }
            }
            foreach (var (y, a) in new[] { (30f, 20f), (26f, 140f), (22f, 260f) }) { var d = AssetPrimitive(PrimitiveType.Cylinder, "Dish", Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.6f) + Vector3.up * y, new Vector3(1.2f, 0.10f, 1.2f), "PaintWhite", mast); d.localRotation = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(90f, 0f, 0f); }
            foreach (float y in new[] { 17f, 34.3f }) { Box("Warning lamp", new Vector3(0f, y, 0f), Vector3.one * 0.22f, "GlowRed", mast, false); Lamp("Warning light", mast, new Vector3(0f, y, 0f), Vector3.zero, new Color(1f, 0.12f, 0.06f), 14f, 9f, 0f); }
            footprints.Add(new Rect(41.8f, 148.3f, 3.4f, 3.4f));

            // 20. Water works: tanks, pumps and pipes
            Transform ww = Building("Water works", new Vector3(76f, 0f, 149f), 20f, 13f, 4.6f, "BrickPale", "Concrete", "MetalRoof",
                south: new[] { Door(-5f, 3f, 3f), Window(4f, 2.4f) }, west: new[] { Door(1f) }, north: new[] { new Hole(0f, 6f, 2.8f, 3.8f) }, pitched: true);
            foreach (float x in new[] { -1f, 3f, 7f })
            {
                AssetPrimitive(PrimitiveType.Cylinder, "Tank", new Vector3(x, 1.5f, 2.6f), new Vector3(2.6f, 1.4f, 2.6f), "TankWhite", ww).gameObject.AddComponent<MeshCollider>();
                for (int k = 0; k < 3; k++) AssetPrimitive(PrimitiveType.Cylinder, "Hoop", new Vector3(x, 0.6f + k * 0.9f, 2.6f), new Vector3(2.66f, 0.04f, 2.66f), "Steel", ww);
                var up = AssetPrimitive(PrimitiveType.Cylinder, "Pipe", new Vector3(x, 3.4f, 2.6f), new Vector3(0.22f, 0.6f, 0.22f), "PaintBlue", ww);
                var wheel = AssetPrimitive(PrimitiveType.Cylinder, "Valve", new Vector3(x, 1.2f, 1.10f), new Vector3(0.42f, 0.03f, 0.42f), "PaintRed", ww); wheel.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var main = AssetPrimitive(PrimitiveType.Cylinder, "Main pipe", new Vector3(3f, 3.95f, 2.6f), new Vector3(0.30f, 5.4f, 0.30f), "PaintBlue", ww); main.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Loop(Group("Hum", Vector3.up, Put("Generator", ww, -7.4f, 0.05f, 3.2f, 90f)), "Generator", 0.25f, 16f);
            Put("Shelf", ww, 6.5f, 0f, -5.6f); Put("Table", ww, 1.8f, 0f, -4.6f); Put("Locker", ww, 9.4f, 0f, -3f, 90f);
            CeilingLamp(ww, -5f, 4.6f, -1f, 10f); CeilingLamp(ww, 4f, 4.6f, -1.5f, 10f);
            Med(77.8f, 0.83f, 144.4f);
            var silo = AssetFactory.Spawn("FuelTank", level, new Vector3(92f, 0f, 148f), 20f, Solid.Mesh, true); silo.name = "Water tank";
            footprints.Add(new Rect(88.5f, 144.5f, 7f, 7f));

            // Shooting range: men of straw against a wall of earth and sandbags
            Transform range = Group("Shooting range", new Vector3(-100f, 0f, 146f));
            for (int i = 0; i < 4; i++)
            {
                float x = -5f + i * 3.4f;
                Box("Post", new Vector3(x, 0.8f, 10.5f), new Vector3(0.09f, 1.6f, 0.09f), "Timber", range); Box("Target", new Vector3(x, 1.45f, 10.42f), new Vector3(0.62f, 0.95f, 0.05f), "Cardboard", range);
                foreach (var (r, m) in new[] { (0.44f, "PaintWhite"), (0.30f, "PaintRed"), (0.15f, "PaintWhite") }) AssetPrimitive(PrimitiveType.Cylinder, "Ring", new Vector3(x, 1.48f, 10.385f - (0.45f - r) * 0.02f), new Vector3(r, 0.003f, r), m, range).localRotation = Quaternion.Euler(90f, 0f, 0f);
                Put("Table", range, x, 0f, -4.4f);
            }
            for (int i = 0; i < 5; i++) for (int k = 0; k < 2; k++) AssetFactory.Spawn("Sandbags", range, new Vector3(-6f + i * 2.9f + k * 0.8f, k * 0.72f, 12.2f), 0f, Solid.Box);
            footprints.Add(new Rect(-109f, 139.5f, 19f, 21f));

            Transform y2 = Group("North yard", Vector3.zero);
            Container(y2, -92f, 137.6f, 90f, "ContainerBlue"); Container(y2, 58f, 141f, 0f, "ContainerRed"); Container(y2, 61f, 141.3f, 2f, "ContainerGreen"); Container(y2, 108f, 144f, 90f, "ContainerBlue"); Container(y2, 108f, 147f, 88f, "ContainerRed"); Container(y2, 12f, 160f, 90f, "ContainerGreen");
            foreach (var (m, x, z, yaw) in new[] { ("Truck", -44f, 139f, 4f), ("Jeep", 12f, 138.5f, 60f), ("Truck", 100f, 137.5f, 92f), ("Jeep", 50f, 137f, 200f) }) AssetFactory.Spawn(m, y2, new Vector3(x, 0f, z), yaw, Solid.Mesh, true);
            foreach (var (x, z, s) in new[] { (-48f, 146f, 1.3f), (-47f, 158f, 1.2f), (4f, 141f, 1.2f), (20f, 158f, 1.3f), (52f, 157f, 1.2f), (64f, 158f, 1.3f), (100f, 156f, 1.3f), (101.4f, 156.6f, 1.1f), (118f, 140f, 1.2f), (-86f, 158f, 1.2f), (62f, 136.6f, 1.2f) }) CrateAt(y2, new Vector3(x, 0f, z), s, x * 11f + z);
            foreach (var (x, z, yaw) in new[] { (-30f, 137f, 0f), (18f, 137f, 0f), (86f, 137f, 0f), (-37f, 122f, 90f), (112f, 134.6f, 0f) }) AssetFactory.Spawn("Sandbags", y2, new Vector3(x, 0f, z), yaw, Solid.Box);
            BarrelRow(y2, new Vector3(-50f, 0f, 141f), 3, true); BarrelRow(y2, new Vector3(56f, 0f, 146f), 3, true); BarrelRow(y2, new Vector3(103f, 0f, 141f), 3, true); BarrelRow(y2, new Vector3(-3f, 0f, 138.5f), 2, true);
            foreach (var (x, z, yaw) in new[] { (-76f, 126.6f, 0f), (-37f, 112f, 90f), (-20f, 135.4f, 180f), (16f, 126.6f, 0f), (46f, 135.4f, 180f), (84f, 126.6f, 0f), (104f, 135.4f, 180f) }) LampPost(x, z, yaw);
            WallLamp(new Vector3(-61f, 5.2f, 139f), 180f); WallLamp(new Vector3(-19f, 2.8f, 142f), 180f); WallLamp(new Vector3(26.5f, 3f, 143f), 180f); WallLamp(new Vector3(71f, 4f, 142.5f), 180f);
            CameraUnit(new Vector3(30f, 3.1f, 142.95f), 180f); CameraUnit(new Vector3(-55f, 5f, 138.95f), 180f);
            Supply(new Vector3(66f, 0f, 146f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 90f);
            foreach (var (n, x, z) in new[] { ("Motor pool", -66f, 148f), ("North barracks", -16f, 148f), ("Radio station", 30f, 148f), ("Water works", 76f, 149f), ("Shooting range", -100f, 148f) }) spots.Add((n, new Vector3(x, 0f, z)));

            // Small guard huts at both gates
            foreach (var (near, yaw, n) in new[] { (new Vector3(10f, 0f, -58f), 0f, "Gate hut"), (new Vector3(121f, 0f, 10f), 0f, "East hut") })
            {
                Vector3 at = FreePlace(near, 4.6f, 4.6f, 0.8f);
                Transform hut = Building(n, at, 4.2f, 3.8f, 2.7f, "PlasterGreen", "Planks", "MetalRoof", south: new[] { Window(0f, 2f) }, west: new[] { Door(0.4f, 1.2f, 2.1f) }, east: new[] { Window(0f, 1.6f) });
                Put("Desk", hut, 0.5f, 0f, -1.2f, 180f); ChairAt(hut, new Vector3(0.5f, 0f, -0.3f), 180f); Put("Locker", hut, 1.6f, 0f, 1.4f);
                CeilingLamp(hut, 0f, 2.7f, 0f, 6f, 0.8f);
            }
        }

        static readonly List<(Vector3 at, float yaw)> northBeds = new List<(Vector3, float)>();

        // ================================================================ the bunker

        const float Deep = -7f, Room = 2.8f, Long = 46f;
        static Vector3 bunkerAt;
        static Transform bunker;
        static readonly List<(Vector3 at, float yaw)> bunkerSeats = new List<(Vector3, float)>();
        static (Vector3 at, float yaw) bunkerBed;
        static Transform plansMarker, soupMarker;

        /// Two free spots, 46 m apart, that sit exactly on a cell of the ground, so a hole can be cut there.
        static Vector3 ManholePair()
        {
            Physics.SyncTransforms();
            const float Cell = TerrainSize / (HeightRes - 1f);
            float Snap(float v) => (Mathf.Floor((v + TerrainSize / 2f) / Cell) + 0.5f) * Cell - TerrainSize / 2f;
            bool Free(float x, float z)
            {
                if (Physics.CheckBox(new Vector3(x, 2.4f, z), new Vector3(1.9f, 2.1f, 1.9f), Quaternion.identity, Layers.Solid, QueryTriggerInteraction.Ignore)) return false;
                var area = new Rect(x - 1.6f, z - 1.6f, 3.2f, 3.2f);
                return !Roads.Any(q => area.Overlaps(new Rect(q.x0, q.z0, q.x1 - q.x0, q.z1 - q.z0))) && !RoutePoints.Any(q => area.Contains(q)) && !footprints.Any(q => q.Overlaps(area));
            }
            Vector3 best = Vector3.zero;
            float cost = float.MaxValue;
            for (float x = West + 14f; x < East - 14f - Long; x += 1.5f)
                for (float z = South + 16f; z < North - 16f; z += 1.5f)
                {
                    float sx = Snap(x), sz = Snap(z), c = new Vector2(sx + 34f, sz - 58f).sqrMagnitude, ex = Snap(sx + Long);
                    if (c >= cost || !Free(sx, sz) || !Free(ex, sz)) continue;
                    cost = c; best = new Vector3(sx, 0f, sz);
                }
            if (cost == float.MaxValue) report.AppendLine("FAIL no place for the manholes");
            return best;
        }

        static void Bunker()
        {
            const float Cell = TerrainSize / (HeightRes - 1f);
            bunkerAt = ManholePair();
            float far = Mathf.Round(Long / Cell) * Cell; // the second hole sits on a cell as well
            var td = terrain.terrainData;
            Transform root = bunker = Group("Bunker", new Vector3(bunkerAt.x, Deep, bunkerAt.z));
            var ways = new List<Transform>();
            void Way(float x, string name)
            {
                Vector3 top = new Vector3(bunkerAt.x + x, 0f, bunkerAt.z);
                int ix = Mathf.FloorToInt((top.x + TerrainSize / 2f) / Cell), iz = Mathf.FloorToInt((top.z + TerrainSize / 2f) / Cell);
                td.SetHoles(ix, iz, new[,] { { false } });
                Transform t = Group("Manhole", top);
                // the slab round the hole
                foreach (float s in new[] { -1f, 1f }) { Box("Slab", new Vector3(s * 0.70f, -0.06f, 0f), new Vector3(0.50f, 0.20f, 1.9f), "Concrete", t); Box("Slab", new Vector3(0f, -0.06f, s * 0.70f), new Vector3(0.90f, 0.20f, 0.50f), "Concrete", t); }
                Transform m = AssetFactory.Spawn("Manhole", t, new Vector3(0f, 0.035f, 0f), 180f); // the hinge is behind you when you climb out
                Transform lid = m.Find("Lid");
                var c = lid.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0f, -0.42f); c.size = new Vector3(0.86f, 0.05f, 0.86f);
                // the shaft
                float depth = -Deep - Room - 0.2f;
                foreach (float s in new[] { -1f, 1f }) { Box("Shaft", new Vector3(s * 0.56f, -0.16f - depth * 0.5f, 0f), new Vector3(0.16f, depth, 1.28f), "ConcreteDark", t); Box("Shaft", new Vector3(0f, -0.16f - depth * 0.5f, s * 0.56f), new Vector3(0.96f, depth, 0.16f), "ConcreteDark", t); }
                Transform lt = Group("Shaft ladder", Vector3.zero, t);
                foreach (float s in new[] { -0.21f, 0.21f }) Box("Rail", new Vector3(s, Deep * 0.5f - 0.15f, 0.40f), new Vector3(0.045f, -Deep - 0.3f, 0.045f), "PaintYellow", lt, false, 0, 0f, true);
                for (float y = Deep + 0.3f; y < -0.35f; y += 0.3f) Box("Rung", new Vector3(0f, y, 0.40f), new Vector3(0.42f, 0.03f, 0.03f), "PaintGrey", lt, false);
                var l = lt.gameObject.AddComponent<Ladder>();
                l.bottom = Group("Bottom", new Vector3(0f, Deep + 0.05f, 0.02f), lt);
                l.top = Group("Top", new Vector3(0f, -1.25f, 0.02f), lt);
                l.exit = Group("Exit", new Vector3(0f, 0.08f, 1.12f), lt);
                l.around = true; l.downText = "E  Go down the manhole"; l.upText = "E  Climb up to the surface";
                var hole = t.gameObject.AddComponent<Manhole>();
                hole.lid = lid; hole.ladder = l;
                ways.Add(t);
                Lamp("Shaft light", t, new Vector3(0f, -2.4f, -0.25f), Vector3.zero, new Color(1f, 0.72f, 0.42f), 1.6f, 3.2f, 0f);
                footprints.Add(new Rect(top.x - 1.5f, top.z - 1.5f, 3f, 3.6f));
                spots.Add((name, top));
            }
            Way(0f, "Manhole"); Way(far, "Manhole");

            // ---- shell
            float x0 = -1.7f, x1 = far + 1.7f, mid = (x0 + x1) * 0.5f, wide = x1 - x0;
            const float Half = 1.35f, Depth = 8f, Out = Half + Depth;
            Box("Floor", new Vector3(mid, -0.1f, 0f), new Vector3(wide + 0.6f, 0.2f, Out * 2f + 0.6f), "Concrete", root);
            foreach (float s in new[] { -1f, 1f }) Box("Ceiling", new Vector3(mid, Room + 0.1f, s * (Out + 0.3f + 0.64f) * 0.5f), new Vector3(wide + 0.6f, 0.2f, Out + 0.3f - 0.64f), "ConcreteDark", root);
            Box("Ceiling", new Vector3(far * 0.5f, Room + 0.1f, 0f), new Vector3(far - 1.28f, 0.2f, 1.28f), "ConcreteDark", root);
            foreach (float e in new[] { x0 - 0.3f, far + 0.64f }) Box("Ceiling", new Vector3(e + 0.68f, Room + 0.1f, 0f), new Vector3(1.36f, 0.2f, 1.28f), "ConcreteDark", root);
            void W(Vector3 at, bool alongX, float length, string mat, params Hole[] holes) => Wall(root, at, alongX, length, Room, mat, false, 1f, holes);
            float C(float x) => x - mid;
            W(new Vector3(mid, 0f, Out), true, wide, "Concrete"); W(new Vector3(mid, 0f, -Out), true, wide, "Concrete");
            W(new Vector3(x0, 0f, 0f), false, Out * 2f, "Concrete"); W(new Vector3(x1, 0f, 0f), false, Out * 2f, "Concrete");
            W(new Vector3(mid, 0f, Half + 0.15f), true, wide, "PlasterGrey", Door(C(5f), 1.7f, 2.2f), Door(C(19f), 1.3f, 2.2f), Door(C(27f), 1.4f, 2.2f), Door(C(41f), 1.5f, 2.2f));
            W(new Vector3(mid, 0f, -Half - 0.15f), true, wide, "PlasterGrey", Door(C(4f), 1.3f, 2.2f), Door(C(13f), 1.3f, 2.2f), Door(C(21f), 1.6f, 2.2f), Door(C(31f), 1.5f, 2.2f), Door(C(41f), 1.6f, 2.2f));
            float N = Half + 0.15f + (Depth - 0.15f) * 0.5f;
            foreach (var (x, side, m, d) in new[] { (15f, 1f, "PlasterCream", 1f), (23.5f, 1f, "PlasterCream", 0f), (37f, 1f, "PlasterGreen", 0f), (9f, -1f, "PlasterCream", 0f), (17f, -1f, "PlasterCream", 0f), (26.5f, -1f, "Brick", 0f), (36f, -1f, "Brick", 0f) })
                W(new Vector3(x, 0f, side * N), false, Depth - 0.15f, m, d > 0f ? new[] { Door(1.6f, 1.2f, 2.2f) } : Array.Empty<Hole>());
            // painted band and pipes along the corridor
            foreach (float s in new[] { -1f, 1f }) foreach (var (a, b) in Gaps(x0 + 0.2f, x1 - 0.2f, s > 0f ? new[] { (5f, 1.7f), (19f, 1.3f), (27f, 1.4f), (41f, 1.5f) } : new[] { (4f, 1.3f), (13f, 1.3f), (21f, 1.6f), (31f, 1.5f), (41f, 1.6f) }))
            { Box("Band", new Vector3((a + b) * 0.5f, 0.55f, s * (Half - 0.006f)), new Vector3(b - a, 1.1f, 0.012f), "PaintGreen", root, false); Box("Line", new Vector3((a + b) * 0.5f, 1.12f, s * (Half - 0.008f)), new Vector3(b - a, 0.04f, 0.014f), "PaintYellow", root, false); }
            void PipeX(float a, float b, float y, float z, float thick, string mat) => AssetPrimitive(PrimitiveType.Cylinder, "Pipe", new Vector3((a + b) * 0.5f, y, z), new Vector3(thick, (b - a) * 0.5f, thick), mat, root).localRotation = Quaternion.Euler(0f, 0f, 90f);
            PipeX(1f, far - 1f, 2.60f, 1.12f, 0.16f, "PaintRed"); PipeX(1f, far - 1f, 2.62f, 0.90f, 0.10f, "PaintGrey"); PipeX(1f, far - 1f, 2.58f, -1.10f, 0.20f, "Rust"); PipeX(1f, far - 1f, 2.64f, -0.86f, 0.07f, "PaintBlue");
            for (float x = 3f; x < far - 1f; x += 4f) { Box("Bracket", new Vector3(x, 2.66f, 1.02f), new Vector3(0.05f, 0.26f, 0.42f), "PaintDark", root, false); Box("Bracket", new Vector3(x, 2.66f, -1.0f), new Vector3(0.05f, 0.26f, 0.46f), "PaintDark", root, false); }

            void Lampe(float x, float z, float strength = 0.9f, bool warm = false)
            {
                Transform t = Group("Bunker lamp", new Vector3(x, Room - 0.06f, z), root);
                Box("Housing", new Vector3(0f, 0.03f, 0f), new Vector3(1.0f, 0.06f, 0.22f), "PaintGrey", t);
                var tube = Box("Tube", new Vector3(0f, -0.02f, 0f), new Vector3(0.9f, 0.05f, 0.12f), warm ? "Bulb" : "BulbCool", t, false);
                for (int i = 0; i < 5; i++) Box("Cage", new Vector3(-0.4f + i * 0.2f, -0.03f, 0f), new Vector3(0.012f, 0.08f, 0.17f), "PaintDark", t, false);
                var l = Lamp("Light", t, new Vector3(0f, -0.1f, 0f), new Vector3(90f, 0f, 0f), warm ? new Color(1f, 0.80f, 0.55f) : new Color(0.93f, 0.98f, 0.95f), 22f, 9f, 158f, true);
                Reveal(t.gameObject, l, tube.GetComponent<Renderer>(), strength);
                Target(t, new Vector3(0f, -0.02f, 0f), new Vector3(1.04f, 0.16f, 0.26f));
                t.GetComponent<StealthLight>().bounce = Lamp("Bounce", t, new Vector3(0f, -1.6f, 0f), Vector3.zero, warm ? new Color(1f, 0.84f, 0.66f) : new Color(0.82f, 0.90f, 0.88f), 8f, 7.5f, 0f);
            }
            for (int i = 0; i < 5; i++) Lampe(5f + i * 9.3f, 0f, 0.6f);
            Lampe(3.4f, 5.6f); Lampe(10.6f, 5.6f); Lampe(19.3f, 5.6f); Lampe(27f, 5.6f, 0.45f, true); Lampe(33.5f, 5.6f, 0.45f, true); Lampe(42f, 5.6f);
            Lampe(3.8f, -5.4f); Lampe(13f, -5.4f); Lampe(21.7f, -5.4f, 0.7f); Lampe(31.2f, -5.4f, 0.6f, true); Lampe(41.5f, -5.4f, 0.8f, true);

            Transform P(string m, float x, float z, float yaw = 0f, float y = 0f, Solid s = Solid.Box) => Put(m, root, x, y, z, yaw, s);
            bunkerSeats.Clear();
            void Seat(float x, float z, float yaw, bool taken = false)
            {
                var t = AssetFactory.Spawn("Chair", root, new Vector3(x, 0f, z), yaw + 180f);
                if (taken) bunkerSeats.Add((t.position, t.eulerAngles.y + 180f));
            }
            // ---- mess hall
            Box("Mess floor", new Vector3(6.6f, 0.006f, 5.35f), new Vector3(16.3f, 0.012f, 7.7f), "Tiles", root, false);
            for (int i = 0; i < 3; i++) { float x = 1.4f + i * 4.6f; P("Table", x, 6.0f, 90f); Seat(x - 0.95f, 5.4f, 90f, i == 1); Seat(x + 0.95f, 6.3f, 270f, i == 1); Seat(x - 0.95f, 6.8f, 90f); Seat(x + 0.95f, 5.1f, 270f); }
            Box("Serving hatch", new Vector3(14.2f, 0.5f, 4.0f), new Vector3(0.7f, 1.0f, 2.2f), "PaintGrey", root); Box("Hatch top", new Vector3(14.2f, 1.02f, 4.0f), new Vector3(0.84f, 0.04f, 2.3f), "Steel", root, false);
            for (int i = 0; i < 3; i++) Box("Tray", new Vector3(14.2f, 1.05f + i * 0.02f, 3.5f), new Vector3(0.36f, 0.015f, 0.5f), "PaintBlue", root, false, 0, i * 4f);
            Box("Notice board", new Vector3(6f, 1.6f, Out - 0.17f), new Vector3(2.4f, 1.1f, 0.04f), "Cardboard", root, false);
            // ---- kitchen
            Box("Kitchen floor", new Vector3(19.25f, 0.008f, 5.35f), new Vector3(8.2f, 0.012f, 7.7f), "TilesWhite", root, false);
            Box("Wall tiles", new Vector3(19.25f, 1.0f, Out - 0.16f), new Vector3(8.2f, 2.0f, 0.02f), "TilesWhite", root, false); Box("Wall tiles", new Vector3(23.34f, 1.0f, 5.35f), new Vector3(0.02f, 2.0f, 7.7f), "TilesWhite", root, false);
            P("Stove", 18.4f, 8.62f); Transform pot = P("Pot", 18.4f, 8.42f, 20f, 0.965f); pot.name = "Soup pot"; P("Pot", 19.0f, 8.72f, 70f, 0.965f);
            P("Fridge", 16.4f, 8.75f); P("Counter", 21.2f, 8.75f); P("Counter", 22.9f, 5.4f, 90f); P("Shelf", 16.9f, 2.0f, 180f);
            for (int i = 0; i < 6; i++) AssetPrimitive(PrimitiveType.Cylinder, "Pan", new Vector3(20.6f + i * 0.26f, 2.0f, Out - 0.24f), new Vector3(0.20f + 0.02f * (i % 3), 0.02f, 0.20f + 0.02f * (i % 3)), "Steel", root).localRotation = Quaternion.Euler(90f, 0f, 0f);
            var soup = Group("Put sleeping powder in the soup", new Vector3(18.4f, 1.24f, 8.38f), root);
            var st = soup.gameObject.AddComponent<BunkerTask>(); st.objective = ObjectiveId.Soup; st.prompt = "Put sleeping powder in the soup"; st.holdTime = 1.6f; soupMarker = soup;
            var steam = Lamp("Stove glow", root, new Vector3(18.4f, 1.75f, 8.1f), Vector3.zero, new Color(1f, 0.85f, 0.65f), 1.6f, 2.6f, 0f);
            // ---- guard quarters
            Box("Quarter floor", new Vector3(30.25f, 0.006f, 5.35f), new Vector3(13.2f, 0.012f, 7.7f), "Planks", root, false);
            for (int i = 0; i < 4; i++) { float x = 24.9f + i * 3.2f; P("Bunk", x, 7.9f); P("Locker", x + 1.6f, 8.8f); }
            P("Bunk", 32.6f, 2.8f, 180f); P("Bunk", 35.6f, 2.8f, 180f); P("Table", 29.4f, 4.4f); Seat(28.8f, 5.3f, 180f); Seat(30.1f, 3.5f, 0f);
            bunkerBed = (root.TransformPoint(new Vector3(28.1f, 0f, 7.9f)), 0f);
            Box("Rug", new Vector3(29.4f, 0.016f, 4.6f), new Vector3(3.4f, 0.012f, 2.4f), "Blanket", root, false);
            // ---- control room with the plans
            Box("Control floor", new Vector3(42.4f, 0.006f, 5.35f), new Vector3(10.5f, 0.012f, 7.7f), "Tiles", root, false);
            for (int i = 0; i < 4; i++) P("ServerRack", 38.4f + i * 1.1f, 8.75f);
            for (int i = 0; i < 2; i++) { P("Desk", 46.9f, 6.6f - i * 2.5f, 90f); Seat(45.9f, 6.6f - i * 2.5f, 90f); }
            Box("Wall map frame", new Vector3(44.6f, 1.65f, Out - 0.17f), new Vector3(3.4f, 1.7f, 0.05f), "PaintDark", root, false); Box("Wall map", new Vector3(44.6f, 1.65f, Out - 0.20f), new Vector3(3.2f, 1.5f, 0.02f), "ScreenCctv", root, false);
            P("Table", 42.2f, 4.6f); Box("Missile plans", new Vector3(42.2f, 0.815f, 4.6f), new Vector3(1.15f, 0.006f, 0.66f), "PaintBlue", root, false);
            for (int i = 0; i < 9; i++) Box("Drawing", new Vector3(41.8f + i % 3 * 0.38f, 0.82f, 4.42f + i / 3 * 0.17f), new Vector3(i % 2 == 0 ? 0.26f : 0.10f, 0.002f, 0.012f), "PaintWhite", root, false, 0, i * 23f);
            var plans = Group("Photograph the missile plans", new Vector3(42.2f, 0.9f, 4.6f), root);
            var pt = plans.gameObject.AddComponent<BunkerTask>(); pt.objective = ObjectiveId.Plans; pt.prompt = "Photograph the missile plans"; pt.holdTime = 0.35f; plansMarker = plans;
            pt.flash = Lamp("Camera flash", plans, new Vector3(0f, 0.7f, -0.3f), Vector3.zero, new Color(0.9f, 0.95f, 1f), 9f, 6f, 0f); pt.flash.enabled = false;
            // ---- showers
            Box("Shower floor", new Vector3(3.7f, 0.008f, -5.35f), new Vector3(10.4f, 0.012f, 7.7f), "TilesWhite", root, false); Box("Wall tiles", new Vector3(3.7f, 1.15f, -Out + 0.16f), new Vector3(10.4f, 2.3f, 0.02f), "TilesWhite", root, false); Box("Wall tiles", new Vector3(8.84f, 1.15f, -5.35f), new Vector3(0.02f, 2.3f, 7.7f), "TilesWhite", root, false);
            for (int i = 0; i < 6; i++) P("Shower", 0.4f + i * 1.02f, -8.62f, 180f, 0f, Solid.Mesh);
            P("Bench", 1.8f, -4.6f); P("Bench", 5.4f, -4.6f); for (int i = 0; i < 3; i++) P("Locker", -0.9f, -3.2f - i * 1.05f, -90f);
            for (int i = 0; i < 4; i++) Box("Towel", new Vector3(2.4f + i * 0.9f, 1.35f, -1.68f), new Vector3(0.42f, 0.7f, 0.03f), i % 2 == 0 ? "Pillow" : "PaintBlue", root, false);
            // ---- toilets
            Box("Toilet floor", new Vector3(13f, 0.008f, -5.35f), new Vector3(7.7f, 0.012f, 7.7f), "Tiles", root, false);
            ToiletBlock(new Vector3(12.2f, 0f, -8.45f), 180f, 4, root, false); P("WashStand", 16.3f, -4.4f, 90f);
            // ---- store room
            for (int i = 0; i < 3; i++) P("Shelf", 18.9f + i * 3f, -8.7f, 180f); CrateAt(root, new Vector3(18.2f, 0f, -3.0f), 1.1f, 8f); CrateAt(root, new Vector3(18.3f, 1.1f, -3.0f), 0.9f, 30f); CrateAt(root, new Vector3(25.4f, 0f, -5.4f), 1.2f, 15f); P("Table", 24.8f, -2.4f, 0f);
            Vector3 G(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));
            Supply(G(22.2f, 0.02f, -5.2f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 20f); Supply(G(24.4f, 0.83f, -2.4f), SupplyPickup.Kind.Injection, 2, "Take 2 injections"); Supply(G(25.2f, 0.83f, -2.5f), SupplyPickup.Kind.Weapon, 64, "Take submachine gun", 80f, 5);
            // ---- boiler room
            foreach (float x in new[] { 28.4f, 31.2f, 34f }) { AssetPrimitive(PrimitiveType.Cylinder, "Boiler", new Vector3(x, 1.15f, -7.6f), new Vector3(1.7f, 1.05f, 1.7f), "Rust", root).gameObject.AddComponent<MeshCollider>(); for (int k = 0; k < 3; k++) AssetPrimitive(PrimitiveType.Cylinder, "Hoop", new Vector3(x, 0.5f + k * 0.65f, -7.6f), new Vector3(1.75f, 0.03f, 1.75f), "PaintDark", root); AssetPrimitive(PrimitiveType.Cylinder, "Flue", new Vector3(x, 2.5f, -7.6f), new Vector3(0.3f, 0.35f, 0.3f), "PaintDark", root); Box("Fire door", new Vector3(x, 0.7f, -6.73f), new Vector3(0.5f, 0.4f, 0.06f), "PaintDark", root, false); Box("Fire", new Vector3(x, 0.7f, -6.695f), new Vector3(0.34f, 0.05f, 0.02f), "GlowRed", root, false); }
            Lamp("Boiler glow", root, new Vector3(31.2f, 0.8f, -6.2f), Vector3.zero, new Color(1f, 0.42f, 0.14f), 5f, 4.5f, 0f);
            Loop(Group("Hum", Vector3.up, P("Generator", 28.2f, -3.4f, 90f)), "Generator", 0.3f, 13f); BarrelRow(root, new Vector3(34.4f, 0f, -4.2f), 3, false);
            // ---- common room: cards, a screen, two soft benches
            Box("Common floor", new Vector3(41.8f, 0.006f, -5.35f), new Vector3(11.4f, 0.012f, 7.7f), "Planks", root, false);
            P("Table", 41.6f, -4.8f); Seat(41.0f, -3.9f, 180f, true); Seat(42.3f, -5.7f, 0f, true); Seat(40.6f, -5.7f, 0f);
            for (int i = 0; i < 9; i++) Box("Card", new Vector3(41.2f + i * 0.1f, 0.813f, -4.9f + i % 3 * 0.12f), new Vector3(0.06f, 0.002f, 0.09f), i % 3 == 0 ? "PaintRed" : "PaintWhite", root, false, 0, i * 31f);
            Box("Television", new Vector3(41.6f, 1.55f, -Out + 0.24f), new Vector3(1.5f, 0.86f, 0.09f), "PaintDark", root, false); Box("Picture", new Vector3(41.6f, 1.55f, -Out + 0.29f), new Vector3(1.4f, 0.78f, 0.01f), "Screen", root, false); Lamp("Television glow", root, new Vector3(41.6f, 1.5f, -Out + 1f), Vector3.zero, new Color(0.35f, 0.6f, 1f), 1.6f, 3.4f, 0f);
            foreach (float x in new[] { 38.2f, 45.6f }) { Box("Sofa", new Vector3(x, 0.20f, -7.6f), new Vector3(0.9f, 0.26f, 2.2f), "Fabric", root); foreach (float z in new[] { -0.56f, 0.56f }) Box("Cushion", new Vector3(x + (x < 40f ? 0.06f : -0.06f), 0.38f, -7.6f + z), new Vector3(0.72f, 0.13f, 1.04f), "Blanket", root, false); foreach (float z in new[] { -1.16f, 1.16f }) Box("Arm rest", new Vector3(x, 0.36f, -7.6f + z), new Vector3(0.9f, 0.56f, 0.16f), "Fabric", root); Box("Sofa back", new Vector3(x + (x < 40f ? -0.36f : 0.36f), 0.62f, -7.6f), new Vector3(0.2f, 0.5f, 2.2f), "Fabric", root); }
            P("Shelf", 46.4f, -2.3f, 90f);
            // signs over the doors
            foreach (var (x, side) in new[] { (5f, 1f), (19f, 1f), (27f, 1f), (41f, 1f), (4f, -1f), (13f, -1f), (21f, -1f), (31f, -1f), (41f, -1f) }) Box("Sign", new Vector3(x, 2.36f, side * (Half - 0.02f)), new Vector3(0.7f, 0.16f, 0.03f), x == 41f && side > 0f ? "PaintRed" : "PaintYellow", root, false);
            foreach (var (a, b, c, d) in new[] { (-1.55f, 15f, 1.5f, Out), (15f, 23.5f, 1.5f, Out), (23.5f, 37f, 1.5f, Out), (37f, 47.6f, 1.5f, Out), (-1.55f, 9f, -Out, -1.5f), (9f, 17f, -Out, -1.5f), (26.5f, 36f, -Out, -1.5f), (36f, 47.6f, -Out, -1.5f), (-1.7f, far + 1.7f, -Half, Half) })
                rooms.Add(new Bounds(root.TransformPoint(new Vector3((a + b) * 0.5f, Room * 0.5f, (c + d) * 0.5f)), new Vector3(b - a - 0.3f, Room, d - c - 0.2f)));

            var under = root.gameObject.AddComponent<UnderGround>();
            under.things = root.GetComponentsInChildren<Renderer>(true); under.lamps = root.GetComponentsInChildren<Light>(true); under.ways = ways.ToArray();
            report.AppendLine("bunker under " + bunkerAt.x.ToString("0.0") + ", " + bunkerAt.z.ToString("0.0") + ", second manhole at " + (bunkerAt.x + far).ToString("0.0"));
        }

        /// The pieces of wall between doors.
        static IEnumerable<(float, float)> Gaps(float a, float b, (float at, float wide)[] doors)
        {
            float x = a;
            foreach (var d in doors.OrderBy(q => q.at)) { float e = d.at - d.wide * 0.5f - 0.06f; if (e - x > 0.05f) yield return (x, e); x = d.at + d.wide * 0.5f + 0.06f; }
            if (b - x > 0.05f) yield return (x, b);
        }

        // ================================================================ the briefing

        static Cutscene Headquarters()
        {
            Transform r = Group("Briefing room", new Vector3(0f, -60f, 0f));
            const float H = 3.2f;
            void Side(Vector3 at, Vector3 size, string mat) => Box("Wall", at, size, mat, r, false);
            Box("Floor", new Vector3(0f, -0.05f, 0f), new Vector3(9f, 0.1f, 7f), "Planks", r, false); Box("Ceiling", new Vector3(0f, H + 0.05f, 0f), new Vector3(9f, 0.1f, 7f), "ConcreteDark", r, false);
            Side(new Vector3(0f, H / 2, 3.5f), new Vector3(9f, H, 0.2f), "Brick"); Side(new Vector3(0f, H / 2, -3.5f), new Vector3(9f, H, 0.2f), "Concrete"); Side(new Vector3(4.5f, H / 2, 0f), new Vector3(0.2f, H, 7f), "Concrete"); Side(new Vector3(-4.5f, H / 2, 0f), new Vector3(0.2f, H, 7f), "Concrete");
            for (int i = 0; i < 4; i++) Box("Beam", new Vector3(0f, H - 0.12f, -2.7f + i * 1.8f), new Vector3(9f, 0.24f, 0.18f), "PaintDark", r, false);
            foreach (float x in new[] { -4.36f, 4.36f }) Box("Skirting", new Vector3(x, 0.08f, 0f), new Vector3(0.04f, 0.16f, 6.8f), "PaintDark", r, false);
            // the wall screen
            Box("Screen case", new Vector3(-0.2f, 1.75f, 3.33f), new Vector3(4.6f, 2.6f, 0.14f), "PaintDark", r, false);
            Transform screen = Group("Wall screen", new Vector3(-0.2f, 1.75f, 3.25f), r);
            // the table and what lies on it
            Box("Table top", new Vector3(-0.5f, 0.78f, 0.1f), new Vector3(3.2f, 0.06f, 1.5f), "Wood", r, false); foreach (float x in new[] { -1.9f, 0.9f }) Box("Table leg", new Vector3(x, 0.38f, 0.1f), new Vector3(0.12f, 0.76f, 1.2f), "PaintDark", r, false);
            foreach (var (x, z, yaw, m) in new[] { (-1.2f, 0.2f, 12f, "PaintWhite"), (-0.9f, -0.1f, -18f, "PaintWhite"), (-0.2f, 0.25f, 4f, "Cardboard"), (0.4f, -0.05f, 31f, "PaintWhite"), (-1.7f, -0.2f, 60f, "Cardboard") }) Box("Paper", new Vector3(x, 0.815f, z), new Vector3(0.30f, 0.004f, 0.42f), m, r, false, 0, yaw);
            Box("Map on the table", new Vector3(-0.35f, 0.813f, 0.1f), new Vector3(1.2f, 0.003f, 0.8f), "PaintGreen", r, false, 0, -6f);
            AssetPrimitive(PrimitiveType.Cylinder, "Mug", new Vector3(0.78f, 0.86f, 0.35f), new Vector3(0.085f, 0.05f, 0.085f), "PaintRed", r); AssetPrimitive(PrimitiveType.Cylinder, "Coffee", new Vector3(0.78f, 0.911f, 0.35f), new Vector3(0.072f, 0.001f, 0.072f), "PaintDark", r);
            var gun = AssetFactory.Spawn("PistolLow", r, new Vector3(0.45f, 0.85f, 0.45f), 40f); gun.localRotation = Quaternion.Euler(0f, 40f, 90f);
            foreach (var (x, z, yaw) in new[] { (-1.4f, -1.15f, 0f), (-0.1f, -1.2f, 8f), (-2.6f, 0.4f, 90f) }) AssetFactory.Spawn("Chair", r, new Vector3(x, 0f, z), yaw + 180f);
            Put("Locker", r, -4.1f, 0f, 2.4f, -90f, Solid.None); Put("Locker", r, -4.1f, 0f, 1.4f, -90f, Solid.None); Put("Shelf", r, 3.2f, 0f, -3.1f, 180f, Solid.None); Put("ServerRack", r, 3.9f, 0f, 2.7f, 90f, Solid.None); Put("ServerRack", r, 3.9f, 0f, 1.6f, 90f, Solid.None); Put("Desk", r, 3.9f, 0f, -0.4f, 90f, Solid.None);
            foreach (var (x, y, m) in new[] { (3.0f, 2.1f, "Cardboard"), (3.5f, 1.7f, "PaintWhite"), (3.0f, 1.5f, "PaintWhite"), (3.6f, 2.3f, "Cardboard") }) Box("Photo", new Vector3(x, y, 3.385f), new Vector3(0.32f, 0.24f, 0.01f), m, r, false);
            Light Glow(string n, Vector3 at, Vector3 turn, Color c, float power, float range, float angle, bool shade) => Lamp(n, r, at, turn, c, power, range, angle, shade);
            Box("Hanging lamp", new Vector3(-0.4f, 2.35f, 0.1f), new Vector3(1.5f, 0.08f, 0.32f), "PaintDark", r, false); Box("Lamp tube", new Vector3(-0.4f, 2.30f, 0.1f), new Vector3(1.4f, 0.03f, 0.18f), "Bulb", r, false); foreach (float x in new[] { -1f, 0.2f }) Box("Cord", new Vector3(x, 2.8f, 0.1f), new Vector3(0.012f, 0.85f, 0.012f), "PaintDark", r, false);
            Glow("Table light", new Vector3(-0.4f, 2.22f, 0.1f), new Vector3(90f, 0f, 0f), new Color(1f, 0.80f, 0.55f), 17f, 7f, 130f, true); Glow("Table bounce", new Vector3(-0.4f, 1.2f, 0.1f), Vector3.zero, new Color(1f, 0.78f, 0.55f), 2.6f, 5f, 0f, false);
            Glow("Screen light", new Vector3(-0.2f, 1.8f, 2.5f), Vector3.zero, new Color(0.45f, 0.85f, 0.82f), 3.6f, 5f, 0f, false); Glow("Face light", new Vector3(0.1f, 2.1f, 0.7f), new Vector3(12f, 48f, 0f), new Color(1f, 0.86f, 0.70f), 14f, 5f, 60f, true); Glow("Rim", new Vector3(3.2f, 2.5f, 3.0f), Vector3.zero, new Color(0.5f, 0.75f, 1f), 3f, 4.5f, 0f, false);

            // the colonel: the officer's body without a mind of its own
            var man = (GameObject)Object.Instantiate(CharacterFactory.Load(GuardType.Officer).gameObject, r);
            man.name = "Colonel Hale";
            Object.DestroyImmediate(man.GetComponent<GuardAI>()); Object.DestroyImmediate(man.GetComponent<UnityEngine.AI.NavMeshAgent>());
            var body = man.GetComponent<GuardBody>();
            if (body.gun) Object.DestroyImmediate(body.gun.gameObject);
            body.gun = null;
            foreach (var j in man.GetComponentsInChildren<Joint>()) Object.DestroyImmediate(j);
            foreach (var c in man.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var x in man.GetComponentsInChildren<Rigidbody>()) Object.DestroyImmediate(x);
            body.bones = Array.Empty<Rigidbody>();
            man.transform.localPosition = new Vector3(1.75f, 0f, 1.95f);
            man.transform.localRotation = Quaternion.Euler(0f, 216f, 0f);

            var cs = r.gameObject.AddComponent<Cutscene>();
            var cam = new GameObject("Cutscene camera").AddComponent<Camera>();
            cam.transform.SetParent(r, false);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f; cam.depth = 5; cam.enabled = false; cam.cullingMask = ~(1 << Layers.FirstPerson);
            var ex = cam.GetUniversalAdditionalCameraData(); ex.renderPostProcessing = true; ex.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cs.eye = cam; cs.chief = body; cs.wallScreen = screen; cs.ring = AssetFactory.Sprite("Ring"); cs.dot = AssetFactory.Sprite("Circle");
            Vector3 M(ObjectiveId id) => markers[id].position;
            Cutscene.Line Say(string clip, Cutscene.Shot shot, string text, string title, float metres = 420f, Vector3? at = null, params Vector3[] marks) => new Cutscene.Line { clip = clip, shot = shot, text = text, title = title, metres = metres, place = at ?? Vector3.zero, marks = marks.Length > 0 ? marks : at.HasValue ? new[] { at.Value } : Array.Empty<Vector3>() };
            Cutscene.Line Him(string clip, Cutscene.Shot shot, string text, int hand, int live, float after = 0f) => new Cutscene.Line { clip = clip, shot = shot, text = text, friend = true, hand = hand, live = live, after = after, title = live == 1 ? "LIVE: THE CAMERAS" : live == 2 ? "LIVE: THE SENTRY GUNS" : "OPERATION COLD WIRE", metres = 420f };
            Cutscene.Line Hers(string clip, string text, int hand, float after = 0f) => new Cutscene.Line { clip = clip, shot = Cutscene.Shot.Hers, text = text, agent = true, hand = hand, after = after, title = "OPERATION COLD WIRE", metres = 420f };
            cs.lines = new[]
            {
                Say("Brief01", Cutscene.Shot.Room, "Come in, Aanya. Close the door. We don't have much time.", "OPERATION COLD WIRE"),
                Say("Brief02", Cutscene.Shot.Chief, "Six hours ago, a rogue unit took over this missile base in the mountains. They want to launch at dawn.", "OPERATION COLD WIRE"),
                Say("Brief03", Cutscene.Shot.Screen, "Your first job is their eyes. Hack the cameras in the security hut, and shut down the alarm.", "1   CAMERAS AND ALARM", 90f, M(ObjectiveId.Security)),
                Say("Brief11", Cutscene.Shot.Screen, "Once the cameras are blind, go to the fire control building, and hack the sentry guns. They are deadly. They do not sleep, and they do not miss.", "FIRE CONTROL: SENTRY GUNS", 90f, GameObject.Find("Fire control").transform.position),
                Say("Brief04", Cutscene.Shot.Screen, "Then get into their headquarters. The launch codes are on a computer there. Take them, and send them to us.", "2   LAUNCH CODES", 90f, M(ObjectiveId.Intel)),
                Say("Brief05", Cutscene.Shot.Screen, "After that, plant a charge at the fuel depot. No fuel, no launch.", "3   FUEL DEPOT", 80f, M(ObjectiveId.Charge)),
                Say("Brief13", Cutscene.Shot.Screen, "There is more. At the end of the south road, they have a second base. It guards the sky, with a radar and two missile launchers.", "THE SOUTH BASE", 215f, new Vector3(2f, 0f, -232f), new Vector3(2f, 0f, -247f)),
                Say("Brief14", Cutscene.Shot.Screen, "Get into the command post there. The launch key is in the commander's safe. Take it, and they cannot fire by hand.", "4   LAUNCH KEY", 90f, M(ObjectiveId.Key)),
                Say("Brief15", Cutscene.Shot.Screen, "Then switch off the radar, and blow up the launchers. If you don't, they will shoot your helicopter out of the sky.", "5  6   RADAR AND LAUNCHERS", 145f, new Vector3(26f, 0f, -244f), M(ObjectiveId.Radar), M(ObjectiveId.Launcher)),
                Say("Brief06", Cutscene.Shot.Screen, "There is also a bunker under the base. If you find the missile plans down there, I want them.", "BUNKER   (optional)", 110f, bunkerAt + new Vector3(Long * 0.5f, 0f, 0f), bunkerAt, bunkerAt + new Vector3(Long, 0f, 0f)),
                Say("Brief07", Cutscene.Shot.Screen, "Be careful. Snipers watch from the towers. And some guards carry their own alarm. If one of them sees you, you have five seconds.", "SNIPERS", 420f, new Vector3(24f, 0f, 46f), new Vector3(-104f, 0f, -60f), new Vector3(124f, 0f, NorthTower), new Vector3(-104f, 0f, NorthTower), new Vector3(124f, 0f, -60f)),
                Say("Brief12", Cutscene.Shot.Chief, "And remember. Stealth is mandatory. You cannot afford to be spotted, not even once. If they see you, they will launch early.", "OPERATION COLD WIRE"),
                Say("Brief08", Cutscene.Shot.Agent, "When it is done, go east, into the jungle. A helicopter will pick you up there. Take good care of it. It is your only way out.", "WAY OUT", 240f, M(ObjectiveId.Extract)),
                Say("Brief09", Cutscene.Shot.Her, "Understood. They won't even hear me breathe.", "OPERATION COLD WIRE"),
                Say("Brief10", Cutscene.Shot.Chief, "Good luck, Ghost.", "OPERATION COLD WIRE"),
                Him("Kabir01", Cutscene.Shot.Enter, "Aanya, wait. You were really going to leave without saying goodbye?", 0, 0),
                Hers("Kabir02", "Kabir. You know I hate goodbyes.", 0),
                Him("Kabir03", Cutscene.Shot.Both, "Then take this instead. I built it for you. It looks like a phone, but it is a key to their whole network.", 1, 0, 0.7f),
                Say("Kabir04", Cutscene.Shot.Screen, "Every camera in that base reports to one computer, in the security hut. Plug the phone in there once, and it leaves a back door behind.", "THE CAMERA NETWORK", 90f, M(ObjectiveId.Security)),
                Him("Kabir05", Cutscene.Shot.Phone, "From then on, the cameras work for you. They stop seeing you, and you see everything they see. Live, from anywhere on the base.", 2, 1),
                Him("Kabir06", Cutscene.Shot.Phone, "The sentry guns are the same. Break into the fire control computer, and they take their orders from you. Let them hunt on their own, or aim and fire them yourself.", 2, 2),
                Him("Kabir07", Cutscene.Shot.Him, "So use it. Look around a corner before you walk around it. Mark every guard. And let their own guns make the noise, while you are somewhere else.", 3, 0),
                Hers("Kabir08", "And if they smash the computer?", 3),
                Him("Kabir09", Cutscene.Shot.Him, "Too late. The back door sits in the cameras and the guns themselves. Once you are in, nobody can throw you out.", 3, 0),
                Hers("Kabir10", "Other men bring flowers.", 3),
                Him("Kabir11", Cutscene.Shot.Both, "Flowers don't open doors. Come back to me, Aanya.", 3, 0, 0.3f),
                Hers("Kabir12", "I always do.", 3, 0.8f),
            };
            cs.lines[18].friend = true;
            cs.lines[13].agent = true;
            cs.aanya = Actress(r, false);
            cs.aanya.transform.localPosition = new Vector3(-0.55f, 0f, -1.75f);
            cs.aanya.transform.localRotation = Quaternion.Euler(0f, 32f, 0f);
            Glow("Her light", new Vector3(-0.1f, 2.0f, -0.5f), Vector3.zero, new Color(1f, 0.84f, 0.66f), 2.6f, 3.2f, 0f, false);
            // the door he comes through, open, with the light of the corridor behind it
            Box("Doorway", new Vector3(-4.385f, 1.05f, -1.92f), new Vector3(0.02f, 2.10f, 1.00f), "PaintDark", r, false);
            foreach (float z in new[] { -2.46f, -1.38f }) Box("Door post", new Vector3(-4.36f, 1.07f, z), new Vector3(0.10f, 2.14f, 0.08f), "PaintGrey", r, false);
            Box("Door head", new Vector3(-4.36f, 2.15f, -1.92f), new Vector3(0.10f, 0.08f, 1.16f), "PaintGrey", r, false);
            Box("Door leaf", new Vector3(-3.90f, 1.03f, -1.36f), new Vector3(0.94f, 2.04f, 0.045f), "PaintGreen", r, false, 0, 14f);
            var knobAt = AssetPrimitive(PrimitiveType.Cylinder, "Door knob", new Vector3(-3.53f, 1.02f, -1.50f), new Vector3(0.05f, 0.03f, 0.05f), "Steel", r); knobAt.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Kabir, and his present
            cs.kabir = CharacterFactory.MakeKabir(); cs.kabir.transform.SetParent(r, false);
            cs.kabirLight = Glow("Kabir light", new Vector3(-1.35f, 1.95f, -2.75f), Vector3.zero, new Color(1f, 0.84f, 0.68f), 2.4f, 3.4f, 0f, false);
            cs.phone = AssetFactory.Spawn("Phone", r, new Vector3(-1f, 1f, -1.9f));
            var pane = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(pane.GetComponent<Collider>()); pane.name = "Glass";
            pane.transform.SetParent(cs.phone, false); pane.transform.localPosition = new Vector3(0f, 0f, 0.0048f); pane.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); pane.transform.localScale = new Vector3(0.0690f, 0.1520f, 1f);
            cs.phoneGlass = pane.GetComponent<Renderer>(); cs.phoneGlass.sharedMaterial = AssetFactory.Get("PhoneScreen"); cs.phoneGlass.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cs.phoneLight = Glow("Phone light", new Vector3(-1f, 1f, -1.9f), Vector3.zero, new Color(0.60f, 0.95f, 0.88f), 0.10f, 1.1f, 0f, false);
            cs.kabir.gameObject.SetActive(false); cs.phone.gameObject.SetActive(false); cs.kabirLight.enabled = cs.phoneLight.enabled = false;
            r.gameObject.SetActive(false);
            return cs;
        }

        /// Nobody puts a locker in front of a window: you want to look and shoot out of it.
        static void FreeWindows()
        {
            var tall = new HashSet<string> { "Locker", "Bunk", "Shelf", "ServerRack", "WoodCrate", "Crate" };
            Physics.SyncTransforms();
            int moved = 0, gone = 0;
            foreach (var w in Object.FindObjectsByType<WindowOpening>())
                foreach (float side in new[] { 1f, -1f })
                {
                    Vector3 mid = w.transform.position + w.transform.forward * side * 0.85f + Vector3.up * (w.sill + 0.55f);
                    if (!Physics.Raycast(mid, Vector3.up, 9f, Layers.World)) continue; // outside
                    Vector3 half = new Vector3(w.width * 0.5f - 0.04f, 0.42f, 0.62f);
                    foreach (var c in Physics.OverlapBox(mid, half, w.transform.rotation, Layers.World, QueryTriggerInteraction.Ignore))
                    {
                        Transform t = c.transform;
                        while (t && !tall.Contains(t.name)) t = t.parent;
                        if (!t) continue;
                        Vector3 was = t.position;
                        var mine = t.GetComponentsInChildren<Collider>();
                        Bounds b = mine[0].bounds; foreach (var x in mine) b.Encapsulate(x.bounds);
                        bool ok = false;
                        for (int i = 2; i < 26 && !ok; i++)
                        {
                            Vector3 go = w.transform.right * ((i % 2 == 0 ? 1f : -1f) * (i / 2) * 0.25f), at = b.center + go;
                            bool room = true;
                            foreach (var o in Physics.OverlapBox(at + Vector3.up * 0.04f, b.extents - new Vector3(0.02f, 0.08f, 0.02f), Quaternion.identity, Layers.World, QueryTriggerInteraction.Ignore)) if (!o.transform.IsChildOf(t)) { room = false; break; }
                            if (!room) continue;
                            foreach (var v in Object.FindObjectsByType<WindowOpening>())
                            {
                                Vector3 q = v.transform.InverseTransformPoint(at); float wide = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(v.transform.right.x), 0f, Mathf.Abs(v.transform.right.z))));
                                if (Mathf.Abs(q.z) < 1.6f && Mathf.Abs(q.x) < v.width * 0.5f + wide) { room = false; break; }
                            }
                            // still inside, and not in a doorway
                            if (!room || !Physics.Raycast(at, Vector3.up, 9f, Layers.World)) continue;
                            foreach (var d in Object.FindObjectsByType<SlidingDoor>()) if (Vector2.Distance(new Vector2(d.transform.position.x, d.transform.position.z), new Vector2(at.x, at.z)) < 1.7f) { room = false; break; }
                            if (!room) continue;
                            t.position += go; ok = true; moved++;
                            Physics.SyncTransforms();
                        }
                        if (!ok) { Object.DestroyImmediate(t.gameObject); gone++; Physics.SyncTransforms(); }
                        break;
                    }
                }
            report.AppendLine("windows freed: " + moved + " things moved, " + gone + " taken away");
        }

        // ================================================================ things that break

        static void Breakables()
        {
            var kinds = new Dictionary<string, (Stuff stuff, float strength, bool bullets, float weight, bool wet)>
            {
                { "Desk", (Stuff.Electronics, 42f, false, 70f, false) }, { "Terminal", (Stuff.Electronics, 42f, false, 70f, false) }, { "Computer", (Stuff.Electronics, 42f, false, 70f, false) }, { "CCTV computer", (Stuff.Electronics, 42f, false, 70f, false) },
                { "Launch code computer", (Stuff.Electronics, 42f, false, 70f, false) }, { "Power computer", (Stuff.Electronics, 42f, false, 70f, false) }, { "Radar computer", (Stuff.Electronics, 42f, false, 70f, false) }, { "Fire control computer", (Stuff.Electronics, 42f, false, 70f, false) }, { "ServerRack", (Stuff.Electronics, 50f, false, 180f, false) },
                { "Radar", (Stuff.Electronics, 58f, false, 900f, false) }, { "Television", (Stuff.Electronics, 24f, false, 12f, false) }, { "Wall screen", (Stuff.Electronics, 40f, false, 300f, false) }, { "AirCon", (Stuff.Metal, 40f, true, 90f, false) },
                { "Chair", (Stuff.Wood, 22f, true, 8f, false) }, { "Table", (Stuff.Wood, 34f, false, 38f, false) }, { "Bench", (Stuff.Wood, 28f, true, 20f, false) }, { "Shelf", (Stuff.Metal, 38f, false, 90f, false) },
                { "Locker", (Stuff.Metal, 48f, false, 70f, false) }, { "Bunk", (Stuff.Metal, 45f, false, 110f, false) }, { "WoodCrate", (Stuff.Wood, 36f, true, 300f, false) }, { "Stove", (Stuff.Metal, 60f, false, 400f, false) },
                { "Fridge", (Stuff.Metal, 52f, false, 110f, false) }, { "Counter", (Stuff.Metal, 42f, false, 400f, false) }, { "WashStand", (Stuff.Metal, 42f, false, 400f, true) }, { "Wash stand", (Stuff.Metal, 42f, false, 400f, true) },
                { "Shower", (Stuff.Metal, 45f, false, 400f, true) }, { "Pot", (Stuff.Metal, 12f, true, 4f, false) }, { "Soup pot", (Stuff.Metal, 12f, true, 4f, false) }, { "Barrier", (Stuff.Stone, 74f, false, 900f, false) },
                { "Sandbags", (Stuff.Sand, 62f, false, 900f, false) }, { "Pump", (Stuff.Metal, 80f, false, 900f, false) }, { "Generator", (Stuff.Metal, 78f, false, 900f, false) }, { "Medkit", (Stuff.Plastic, 12f, true, 3f, false) },
                { "LampPost", (Stuff.Post, 58f, false, 400f, false) }, { "Sliding door", (Stuff.Metal, 66f, false, 90f, false) }, { "Grave RoundStone", (Stuff.Stone, 34f, false, 900f, false) }, { "Grave Cross", (Stuff.Stone, 34f, false, 900f, false) },
                { "Grave Tall", (Stuff.Stone, 34f, false, 900f, false) }, { "Grave Broken", (Stuff.Stone, 34f, false, 900f, false) }, { "Grave Post", (Stuff.Stone, 34f, false, 900f, false) }, { "Grave Tomb", (Stuff.Stone, 60f, false, 900f, false) },
                { "Grave Arch", (Stuff.Metal, 60f, false, 900f, false) }, { "Iron fence", (Stuff.Metal, 34f, false, 300f, false) }, { "Grave Lantern", (Stuff.Metal, 10f, true, 2f, false) }, { "Grave Flowers", (Stuff.Cloth, 8f, true, 0.3f, false) },
                { "Empty drum", (Stuff.Metal, 34f, true, 18f, false) }, { "Barrel", (Stuff.Metal, 30f, true, 20f, false) }, { "SupplyBox", (Stuff.Metal, 60f, false, 60f, false) }, { "Field toilet", (Stuff.Plastic, 40f, false, 900f, true) },
                { "Tray", (Stuff.Metal, 8f, true, 0.6f, false) }, { "Notice board", (Stuff.Wood, 18f, false, 6f, false) }, { "Pin board", (Stuff.Wood, 18f, false, 6f, false) }, { "Wall map", (Stuff.Wood, 18f, false, 6f, false) },
                { "Wall map frame", (Stuff.Wood, 18f, false, 6f, false) }, { "Paper", (Stuff.Cloth, 6f, false, 0.2f, false) }, { "Note", (Stuff.Cloth, 6f, false, 0.2f, false) }, { "Card", (Stuff.Cloth, 6f, false, 0.2f, false) },
                { "Drawing", (Stuff.Cloth, 6f, false, 0.2f, false) }, { "Photo", (Stuff.Cloth, 6f, false, 0.2f, false) }, { "Picture", (Stuff.Cloth, 6f, false, 0.2f, false) }, { "Sign", (Stuff.Metal, 14f, true, 3f, false) },
                { "Cushion", (Stuff.Cloth, 14f, true, 2f, false) }, { "Arm rest", (Stuff.Cloth, 34f, false, 10f, false) }, { "Sofa back", (Stuff.Cloth, 34f, false, 10f, false) }, { "Sofa", (Stuff.Cloth, 44f, false, 26f, false) },
                { "Towel", (Stuff.Cloth, 8f, false, 0.4f, false) }, { "Target", (Stuff.Wood, 20f, true, 5f, false) }, { "Board", (Stuff.Wood, 24f, false, 3f, false) }, { "Valve", (Stuff.Metal, 30f, false, 300f, true) },
                { "Container", (Stuff.Metal, 9999f, false, 9000f, false) }, { "FuelTank", (Stuff.Metal, 9999f, false, 9000f, false) }, { "Missile", (Stuff.Metal, 9999f, false, 9000f, false) }, { "Watchtower", (Stuff.Metal, 9999f, false, 9000f, false) },
                { "Crypt", (Stuff.Metal, 9999f, false, 9000f, false) }, { "Grave Crypt", (Stuff.Metal, 9999f, false, 9000f, false) }, { "Tank", (Stuff.Metal, 9999f, false, 9000f, false) }, { "Main pipe", (Stuff.Metal, 9999f, false, 9000f, false) },
                { "Gantry leg", (Stuff.Metal, 9999f, false, 9000f, false) }, { "Boiler", (Stuff.Metal, 80f, false, 900f, true) }, { "Flue", (Stuff.Metal, 40f, false, 400f, false) }, { "Serving hatch", (Stuff.Metal, 40f, false, 400f, false) },
                { "Hatch top", (Stuff.Metal, 24f, false, 14f, false) }, { "Pan", (Stuff.Metal, 10f, true, 1f, false) }, { "Road barrier", (Stuff.Metal, 50f, false, 300f, false) }, { "Horn", (Stuff.Metal, 40f, false, 12f, false) },
            };
            int Deep(Transform t) { int d = 0; for (; t.parent; t = t.parent) d++; return d; }
            int n = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).OrderBy(Deep)) // the whole thing first, then its parts
            {
                string name = t.name; int cut = name.IndexOf(':'); if (cut > 0) name = name.Substring(0, cut);
                if (!kinds.TryGetValue(name, out var k) || t.position.y < -30f || t.GetComponentInParent<PlayerController>() || t.GetComponentInParent<GuardAI>() || t.GetComponentInParent<Breakable>() || t.GetComponentInChildren<MeshRenderer>() == null || t.GetComponentInParent<SupplyPickup>() || t.GetComponentInParent<Film>(true) || t.GetComponentInParent<ExplosiveBarrel>() || t.GetComponentInParent<SentryGun>() || t.GetComponentInParent<HeliRig>(true)) continue;
                if (t.GetComponentInChildren<ObjectiveInteractable>() is ObjectiveInteractable o && o.objective == ObjectiveId.Charge) continue; // the pump goes with the charge
                var b = t.gameObject.AddComponent<Breakable>();
                b.stuff = k.stuff; b.strength = k.strength; b.bullets = k.bullets; b.weight = k.weight; b.wet = k.wet;
                var c = t.GetComponentInChildren<CctvComputer>();
                b.mission = c && (c.alarmToo || c.job == HackJob.Codes);
                n++;
            }
            foreach (var task in Object.FindObjectsByType<BunkerTask>())
            {
                // the soup needs its pot and the stove under it, the plans need their table
                var want = task.objective == ObjectiveId.Soup ? new[] { "Soup pot", "Stove" } : new[] { "Table" };
                task.needs = want.Select(w => Object.FindObjectsByType<Breakable>().Where(b => b.name == w).OrderBy(b => Vector3.Distance(b.transform.position, task.transform.position)).First()).ToArray();
                report.AppendLine("task " + task.objective + " needs " + string.Join(", ", task.needs.Select(b => b.name + " at " + Vector3.Distance(b.transform.position, task.transform.position).ToString("0.0") + " m")));
            }
            report.AppendLine("things that break: " + n + ", of the mission: " + Object.FindObjectsByType<Breakable>().Count(b => b.mission));
        }

        // ================================================================ speed

        /// Small things far away are not worth drawing. Things inside houses disappear sooner than things in the yard.
        static void HideSmallThings()
        {
            int n = 0;
            foreach (var f in Object.FindObjectsByType<MeshFilter>())
            {
                Transform t = f.transform;
                if (t.GetComponentInParent<LODGroup>() || t.gameObject.layer == Layers.FirstPerson || t.GetComponentInParent<PlayerController>() || t.GetComponentInParent<GuardAI>() || t.GetComponentInParent<Cutscene>(true) || t.GetComponentInParent<Film>(true) || t.GetComponentInParent<GuardBody>(true) || t.GetComponentInParent<HeliRig>(true)) continue;
                var r = f.GetComponent<Renderer>();
                if (!r || !f.sharedMesh || r.bounds.size.magnitude > 4.2f) continue;
                Vector3 c = r.bounds.center;
                bool inside = rooms.Any(q => q.Contains(c));
                var g = f.gameObject.AddComponent<LODGroup>();
                g.SetLODs(new[] { new LOD(inside ? 0.030f : 0.013f, new[] { r }) });
                g.RecalculateBounds();
                n++;
            }
            report.AppendLine("small things that hide far away: " + n);
        }
    }
}
