using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Solid = ProjectStealth.EditorTools.AssetFactory.Solid;

namespace ProjectStealth.EditorTools
{
    /// The second base: a radar station at the end of the south road. It guards the sky for the first base.
    static partial class MissionBuilder
    {
        const float SX0 = -48f, SX1 = 52f, SZ0 = -290f, SZ1 = -204f;
        static readonly Vector3 LauncherPad = new Vector3(22f, 0f, -272f);
        static Vector3 bossSeat;
        static readonly List<(Vector3 at, float yaw)> southBunks = new List<(Vector3, float)>();
        static readonly List<(Vector3, float)> southBeacons = new List<(Vector3, float)> { (new Vector3(-18.9f, 2.9f, -230f), 90f), (new Vector3(20.9f, 3.1f, -223f), 270f), (new Vector3(-28f, 2.7f, -266.9f), 0f) };

        /// Metres outside the fence of the second base.
        static float OutsideSouth(float x, float z)
        {
            float dx = Mathf.Max(SX0 - x, x - SX1), dz = Mathf.Max(SZ0 - z, z - SZ1);
            return dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz);
        }

        /// Metres beside the road that joins the two bases. It runs through a shallow cutting.
        static float OutsideRoad(float x, float z) => Mathf.Max(Mathf.Abs(x + 1f) - 10.5f, Mathf.Max(-206f - z, z + 66f));

        static void SouthFence(Transform f)
        {
            Vector3 V(float x, float z) => new Vector3(x, 0f, z);
            FenceLine(f, V(SX0, SZ1), V(-5f, SZ1), true); FenceLine(f, V(5f, SZ1), V(SX1, SZ1), true);
            FenceLine(f, V(SX0, SZ0), V(SX1, SZ0), true);
            FenceLine(f, V(SX0, SZ0), V(SX0, -262f), true); FenceLine(f, V(SX0, -262f), V(SX0, -246f), false); FenceLine(f, V(SX0, -246f), V(SX0, SZ1), true, Holes[3].y + 246f);
            FenceLine(f, V(SX1, SZ0), V(SX1, -250f), true, Holes[4].y - SZ0); FenceLine(f, V(SX1, -250f), V(SX1, -236f), false); FenceLine(f, V(SX1, -236f), V(SX1, SZ1), true);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Gate post", new Vector3(s * 5.4f, 1.9f, SZ1), new Vector3(0.9f, 3.8f, 0.9f), "Concrete", f);
                Box("Gate stripe", new Vector3(s * 5.4f, 3.3f, SZ1), new Vector3(0.94f, 0.3f, 0.94f), "PaintYellow", f, false);
                AssetFactory.Spawn("Barrier", f, new Vector3(s * 3.4f, 0f, SZ1 + 9f), s * 8f, Solid.Mesh);
                AssetFactory.Spawn("Barrier", f, new Vector3(s * 6.6f, 0f, SZ1 + 5f), s * 14f, Solid.Mesh);
            }
            Tower(V(-41f, -283f), 225f);
            Tower(V(45f, -211f), 45f);
        }

        /// Poles with a power line along the road: what hangs these two places together.
        static void PowerLine(Transform root)
        {
            var at = new List<Vector3>();
            for (int i = 0; i < 7; i++) at.Add(On(-9.5f, -78f - i * 20.5f));
            at.Add(new Vector3(-9.5f, 0f, -214f));
            const float High = 7.2f;
            for (int i = 0; i < at.Count; i++)
            {
                Transform p = Group("Power pole", at[i], root);
                AssetPrimitive(PrimitiveType.Cylinder, "Pole", new Vector3(0f, High * 0.5f, 0f), new Vector3(0.24f, High * 0.5f, 0.24f), "CrateWood", p);
                Box("Arm", new Vector3(0f, High - 0.5f, 0f), new Vector3(2f, 0.12f, 0.12f), "CrateWood", p, false);
                foreach (float s in new[] { -0.85f, 0f, 0.85f }) AssetPrimitive(PrimitiveType.Cylinder, "Insulator", new Vector3(s, High - 0.34f, 0f), new Vector3(0.09f, 0.09f, 0.09f), "PaintWhite", p);
                footprints.Add(new Rect(at[i].x - 0.6f, at[i].z - 0.6f, 1.2f, 1.2f));
                if (i == 0) continue;
                foreach (float s in new[] { -0.85f, 0f, 0.85f })
                {
                    Vector3 a = at[i - 1] + new Vector3(s, High - 0.26f, 0f), b = at[i] + new Vector3(s, High - 0.26f, 0f);
                    for (int k = 0; k < 7; k++)
                    {
                        Vector3 W(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (4f * t * (1f - t) * 0.75f);
                        Vector3 p0 = W(k / 7f), p1 = W((k + 1) / 7f);
                        var w = Box("Wire", (p0 + p1) * 0.5f, new Vector3(0.022f, 0.022f, Vector3.Distance(p0, p1) + 0.01f), "Rubber", root, false);
                        w.transform.localRotation = Quaternion.LookRotation(p1 - p0);
                    }
                }
            }
        }

        static void SouthBase()
        {
            southBunks.Clear();
            Transform root = Group("Second base", Vector3.zero);
            Transform P(string m, Transform b, float x, float y, float z, float yaw = 0f, Solid s = Solid.Box) => AssetFactory.Spawn(m, b, new Vector3(x, y, z), yaw, s);
            Vector3 V(float x, float z, float y = 0f) => new Vector3(x, y, z);

            // 1. The command post, with the commander's office and the safe in the west
            Transform com = Building("Command post", V(-27f, -226f), 16f, 11f, 3.4f, "PlasterGreen", "Tiles", "MetalRoof",
                east: new[] { Door(-2.5f, 1.8f), Window(2f) }, south: new[] { Window(-4.8f), Door(3.5f) }, north: new[] { Window(-4.5f), Window(3.5f, 2.2f) }, west: new[] { Window(-2f) });
            Wall(com, new Vector3(-1.4f, 0f, 0f), false, 10.4f, 3.4f, "PlasterCream", false, 1f, Door(-2.4f), Window(2.6f, 1.6f));
            Box("Carpet", new Vector3(-4.6f, 0.062f, 0.4f), new Vector3(4.2f, 0.012f, 5f), "Blanket", com, false);
            P("Desk", com, -4.4f, 0f, 1.6f, 180f); ChairAt(com, new Vector3(-4.4f, 0f, 2.5f), 180f, true); bossSeat = chairs[chairs.Count - 1].at;
            P("Shelf", com, -2.2f, 0f, 4.9f); P("Locker", com, -6.9f, 0f, 4.9f); P("Locker", com, -6.0f, 0f, 4.9f);
            Box("Wall map frame", new Vector3(-7.62f, 1.75f, 2.2f), new Vector3(0.05f, 1.3f, 2.0f), "PaintDark", com, false); Box("Wall map", new Vector3(-7.59f, 1.75f, 2.2f), new Vector3(0.02f, 1.15f, 1.85f), "ScreenCctv", com, false);
            Safe(com, new Vector3(-7.2f, 0f, -4.4f), -90f);
            P("Desk", com, 7.2f, 0f, 3.6f, 90f); ChairAt(com, new Vector3(6.3f, 0f, 3.6f), 90f, true);
            P("Table", com, 2.6f, 0f, 1.4f); ChairAt(com, new Vector3(2.0f, 0f, 2.4f), 180f); ChairAt(com, new Vector3(3.3f, 0f, 0.4f), 0f);
            P("ServerRack", com, -0.6f, 0f, 4.9f); P("Bench", com, 1.0f, 0f, -4.7f);
            CeilingLamp(com, -4.6f, 3.4f, 0f, 9f); CeilingLamp(com, 3.4f, 3.4f, 0f, 10f);
            Med(-24.4f, 0.83f, -224.6f); AmmoAt(-23.9f, 0.83f, -224.7f);
            RoofLadder(com, 16f, 3.4f, 3.2f);
            CrateAt(com, new Vector3(-3f, 3.6f, 3f), 1f, 14f); CrateAt(com, new Vector3(4f, 3.6f, -3.4f), 1f, 50f);
            Supply(V(-25.5f, -223.2f, 3.65f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 20f);
            spots.Add(("Command post", V(-27f, -226f)));

            // 2. Barracks
            Transform bar = Building("South barracks", V(-28f, -272f), 18f, 10f, 3.1f, "PlasterCream", "Planks", "MetalRoof",
                north: new[] { Door(-5f), Window(0f), Window(5f) }, east: new[] { Window(0f) }, south: new[] { Window(7.6f, 1.2f) }, pitched: true);
            for (int i = 0; i < 5; i++) { float x = -7.4f + i * 2.9f; P("Bunk", bar, x, 0f, -3.6f, 180f); if (i < 4) P("Locker", bar, x + 1.45f, 0f, -4.4f, 180f); if (i % 2 == 0) southBunks.Add((V(-28f + x, -275.6f), 180f)); }
            P("Table", bar, 3f, 0f, 2.6f); ChairAt(bar, new Vector3(2.4f, 0f, 3.6f), 180f); ChairAt(bar, new Vector3(3.8f, 0f, 1.6f), 0f);
            P("Shelf", bar, -1.8f, 0f, 4.3f); P("Fridge", bar, 8.2f, 0f, 3.2f, 90f);
            CeilingLamp(bar, -4f, 3.1f, 0f, 9f, 0.8f); CeilingLamp(bar, 4f, 3.1f, 0f, 9f, 0.8f);
            Med(-25.2f, 0.83f, -269.2f, 2);
            spots.Add(("Barracks", V(-28f, -272f)));

            // 3. The radar station
            Transform rad = Building("Radar station", V(29f, -226f), 16f, 12f, 3.6f, "Concrete", "Tiles", "MetalRoof",
                west: new[] { Door(-2.5f, 1.8f), Window(2.6f) }, south: new[] { Door(4f), Window(-3f, 2.2f) }, north: new[] { Window(-3f, 2.2f), Window(4f) });
            var pc = Cctv(rad, new Vector3(7.1f, 0f, 1.2f), 90f, false).GetComponent<CctvComputer>();
            pc.job = HackJob.Radar; pc.objective = ObjectiveId.Radar; pc.desk.name = "Radar computer"; markers[ObjectiveId.Radar] = pc.transform;
            ChairAt(rad, new Vector3(5.9f, 0f, 0.4f), 60f);
            P("Desk", rad, 7.2f, 0f, -2.2f, 90f); P("Desk", rad, 7.2f, 0f, 4f, 90f);
            for (int i = 0; i < 4; i++) P("ServerRack", rad, -1.6f + i * 1.1f, 0f, 5.3f);
            for (int i = 0; i < 3; i++) P("ServerRack", rad, -1.4f + i * 1.1f, 0f, 0.6f);
            P("Table", rad, -5f, 0f, 2f); ChairAt(rad, new Vector3(-5.4f, 0f, 3f), 180f); P("Locker", rad, -7.3f, 0f, 5.2f); P("Bench", rad, -2f, 0f, -5.2f);
            Box("Screen wall", new Vector3(-7.62f, 1.9f, 0f), new Vector3(0.06f, 1.2f, 1.9f), "PaintDark", rad, false); Box("Wall screen", new Vector3(-7.58f, 1.9f, 0f), new Vector3(0.03f, 1.05f, 1.75f), "Screen", rad, false);
            CeilingLamp(rad, -4f, 3.6f, -1f, 10f); CeilingLamp(rad, 4f, 3.6f, 0f, 10f);
            Med(24.2f, 0.83f, -223.8f); AmmoAt(23.6f, 0.83f, -224.2f);
            spots.Add(("Radar station", V(29f, -226f)));
            BigDish(root, V(45f, -228f));

            // 4. The launchers on their slab, nose to the sky
            Transform pad = Group("Launcher pad", LauncherPad, root);
            Box("Slab", new Vector3(0f, 0.02f, 0f), new Vector3(28f, 0.06f, 22f), "Concrete", pad);
            foreach (float x in new[] { -13.6f, 13.6f }) Box("Edge line", new Vector3(x, 0.054f, 0f), new Vector3(0.18f, 0.01f, 21.4f), "PaintYellow", pad, false);
            foreach (float z in new[] { -10.6f, 10.6f }) Box("Edge line", new Vector3(0f, 0.054f, z), new Vector3(27.4f, 0.01f, 0.18f), "PaintYellow", pad, false);
            var burn = new List<Renderer>();
            foreach (var (x, yaw) in new[] { (-5.4f, 14f), (5.4f, -10f) }) burn.AddRange(AssetFactory.Spawn("Launcher", pad, new Vector3(x, 0.05f, 0f), yaw, Solid.Mesh, true).GetComponentsInChildren<Renderer>());
            Transform rack = Group("Missile rack", new Vector3(0f, 0.05f, -1.4f), pad);
            foreach (float z in new[] { -1.5f, 1.5f }) { Box("Rack foot", new Vector3(0f, 0.16f, z), new Vector3(1.9f, 0.3f, 0.2f), "PaintDark", rack); foreach (float s in new[] { -0.92f, 0.92f }) Box("Rack post", new Vector3(s, 0.6f, z), new Vector3(0.08f, 1.1f, 0.14f), "PaintDark", rack); }
            foreach (var (x, y) in new[] { (-0.44f, 0.72f), (0.44f, 0.72f) })
            {
                var box = Box("Missile box", new Vector3(x, y, 0f), new Vector3(0.80f, 0.78f, 4.5f), "PaintGreen", rack, true, 0, 0f, true); burn.Add(box.GetComponent<Renderer>());
                foreach (float z in new[] { -1.8f, -0.6f, 0.6f, 1.8f }) Box("Band", new Vector3(x, y, z), new Vector3(0.84f, 0.82f, 0.09f), "PaintDark", rack, false);
                Box("Lid", new Vector3(x, y, -2.27f), new Vector3(0.70f, 0.68f, 0.05f), "PaintRed", rack, false);
                Box("Label", new Vector3(x, y + 0.392f, 1.2f), new Vector3(0.4f, 0.006f, 0.7f), "PaintYellow", rack, false);
            }
            Transform plant = Group("Plant the launcher charge here", new Vector3(0f, 0.95f, -3.78f), pad);
            var bomb = plant.gameObject.AddComponent<ObjectiveInteractable>();
            bomb.objective = ObjectiveId.Launcher; bomb.prompt = "Plant explosive charge"; bomb.holdTime = 0f; bomb.blastRadius = 14f;
            bomb.burnable = burn.ToArray(); bomb.burntMaterial = AssetFactory.Get("Burnt");
            Transform charge = Group("Charge", Vector3.zero, plant);
            Box("Block", Vector3.zero, new Vector3(0.32f, 0.22f, 0.12f), "PolymerTan", charge, false); Box("Tape", Vector3.zero, new Vector3(0.05f, 0.23f, 0.125f), "Rubber", charge, false); Box("Timer", new Vector3(0.06f, 0.02f, -0.065f), new Vector3(0.13f, 0.07f, 0.02f), "GlowRed", charge, false);
            bomb.charge = charge.gameObject;
            var fire = Group("Fire light", new Vector3(0f, 3.5f, 2f), plant).gameObject;
            var fl = fire.AddComponent<Light>(); fl.type = LightType.Point; fl.color = new Color(1f, 0.5f, 0.18f); fl.range = 42f; fl.intensity = 90f; fl.enabled = false;
            bomb.fire = fl; bomb.fireSound = Loop(fire.transform, "Fire", 0.8f, 45f); bomb.fireSound.playOnAwake = false;
            markers[ObjectiveId.Launcher] = plant;
            foreach (float s in new[] { -1f, 1f }) { Lamp("Flood", pad, new Vector3(s * 12.4f, 0.6f, 9f), Quaternion.LookRotation(new Vector3(-s * 6f, 3.4f, -9f)).eulerAngles, new Color(0.9f, 0.95f, 1f), 240f, 22f, 55f, s < 0f); Box("Flood housing", new Vector3(s * 12.6f, 0.35f, 9.2f), new Vector3(0.5f, 0.5f, 0.4f), "PaintDark", pad); }
            foreach (var (x, z, yaw) in new[] { (-9.5f, 8.8f, 0f), (9.5f, 8.8f, 0f), (-12.4f, -2f, 90f), (12.4f, -3f, 90f) }) AssetFactory.Spawn("Sandbags", pad, new Vector3(x, 0.05f, z), yaw, Solid.Box);
            spots.Add(("Missile launchers", LauncherPad));

            // 5. The yard: something to hide behind everywhere
            Container(root, -12f, -240f, 90f, "ContainerRed"); Container(root, -12.4f, -243f, 88f, "ContainerGreen"); Container(root, 12f, -219f, 0f, "ContainerBlue"); Container(root, -42f, -246f, 4f, "ContainerGreen");
            Container(root, 44f, -262f, 0f, "ContainerRed"); Container(root, 47f, -262.5f, 2f, "ContainerBlue"); Container(root, -8f, -266f, 0f, "ContainerBlue"); Container(root, 14f, -238f, 90f, "ContainerGreen");
            void Car(string m, float x, float z, float yaw) => AssetFactory.Spawn(m, root, V(x, z), yaw, Solid.Mesh, true);
            Car("Truck", -31f, -242f, 90f); Car("Jeep", -12f, -211f, 20f); Car("Jeep", 32f, -241f, 100f); Car("Truck", -3f, -276f, 5f);
            foreach (var (x, z, s) in new[] { (-6f, -222f, 1.3f), (-7.3f, -221.6f, 1.1f), (9f, -230f, 1.2f), (-38f, -233f, 1.3f), (-39.2f, -234f, 1.1f), (-16f, -258f, 1.3f), (-17.3f, -257.6f, 1.1f), (4f, -262f, 1.2f), (40f, -248f, 1.3f), (41.3f, -247.6f, 1.1f), (-44f, -266f, 1.2f), (24f, -236f, 1.2f), (46f, -276f, 1.3f), (-10f, -285f, 1.3f), (-11.2f, -284.6f, 1.1f), (38f, -286f, 1.2f), (-40f, -214f, 1.3f), (18f, -209f, 1.2f), (36f, -212f, 1.2f), (-22f, -212f, 1.1f) })
                CrateAt(root, V(x, z), s, x * 13f + z);
            CrateAt(root, V(-6.4f, -221.9f, 1.3f), 0.9f, 25f); CrateAt(root, V(40.5f, -247.9f, 1.3f), 0.9f, 60f);
            foreach (var (x, z, yaw) in new[] { (-7.5f, -209f, 0f), (7.5f, -209f, 0f), (-5f, -244f, 0f), (8f, -246f, 90f), (-20f, -262f, 0f), (18f, -231f, 90f) }) AssetFactory.Spawn("Sandbags", root, V(x, z), yaw, Solid.Box);
            foreach (var (x, z, n) in new[] { (-14f, -248f, 3), (37f, -257f, 3), (-37f, -264f, 2), (10f, -214f, 2), (39f, -276f, 3), (-44f, -222f, 2) }) BarrelRow(root, V(x, z), n, true);
            var gen = AssetFactory.Spawn("Generator", root, V(39f, -236f), 0f, Solid.Box, true); Loop(Group("Hum", Vector3.up, gen), "Generator", 0.45f, 22f);
            Supply(V(-19f, -216f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 90f); Supply(V(34f, -249f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", -30f);
            // a sign at the gate
            Box("Sign", new Vector3(5.4f, 2.4f, SZ1 + 0.48f), new Vector3(0.8f, 0.5f, 0.04f), "PaintRed", root, false);
            PowerLine(root);

            // 6. Alarm, guns, cameras, lamps
            AlarmTower("South", V(-6f, -241.6f), 270f); spots.Add(("South alarm tower", V(-6f, -241.6f)));
            foreach (var (n, at, yaw) in new[] { ("Radar base gate", V(9.5f, -224.5f), 340f), ("Launchers", V(6f, -258f), 20f) }) { Sentry(n, at, yaw); footprints.Add(new Rect(at.x - 1.5f, at.z - 1.5f, 3f, 3f)); }
            CameraUnit(V(-18.95f, -222f, 2.95f), 90f); CameraUnit(V(20.95f, -230.6f, 3.1f), 270f); CameraUnit(V(-20f, -266.95f, 2.75f), 0f); CameraUnit(V(34f, -232.05f, 3.1f), 180f);
            foreach (var (x, z, yaw) in new[] { (-8f, -207f, 90f), (8f, -207f, -90f), (-6.2f, -233f, 90f), (6.2f, -246f, -90f), (-20f, -256f, 0f), (26f, -245f, 180f), (36f, -259f, 180f), (-6.5f, -168f, 90f), (-6.5f, -96f, 90f) }) LampPost(x, z, yaw);
            WallLamp(V(-19f, -227f, 3.05f), 90f); WallLamp(V(21f, -227f, 3.2f), 270f); WallLamp(V(-33f, -267f, 2.8f), 0f);
            spots.Add(("Hole", V(SX0, Holes[3].y))); spots.Add(("Hole", V(SX1, Holes[4].y))); spots.Add(("Climb", V(SX0, -254f))); spots.Add(("Climb", V(SX1, -243f))); spots.Add(("Radar base gate", V(0f, SZ1)));
            footprints.AddRange(new[] { new Rect(-4.5f, -254f, 9f, 60f), new Rect(-39f, -254f, 84f, 8f), new Rect(LauncherPad.x - 14.5f, LauncherPad.z - 11.5f, 29f, 23f), new Rect(41f, -232f, 8f, 8f) });
            Physics.SyncTransforms();
        }

        /// A steel box on the floor. The door hangs on the left.
        static void Safe(Transform b, Vector3 pos, float yaw)
        {
            Transform t = Group("Safe", pos, b, yaw);
            const float W = 0.72f, H = 1.02f, D = 0.62f, T = 0.06f;
            Box("Plinth", new Vector3(0f, 0.09f, 0f), new Vector3(W + 0.1f, 0.12f, D + 0.06f), "Concrete", t);
            Transform s = Group("Body", new Vector3(0f, 0.15f, 0f), t);
            Box("Back", new Vector3(0f, H / 2, D / 2 - T / 2), new Vector3(W, H, T), "PaintGrey", s); Box("Top", new Vector3(0f, H - T / 2, 0f), new Vector3(W, T, D), "PaintGrey", s); Box("Bottom", new Vector3(0f, T / 2, 0f), new Vector3(W, T, D), "PaintGrey", s);
            foreach (float q in new[] { -1f, 1f }) Box("Side", new Vector3(q * (W - T) / 2, H / 2, 0f), new Vector3(T, H, D), "PaintGrey", s);
            Box("Shelf board", new Vector3(0f, 0.52f, 0.03f), new Vector3(W - T * 2, 0.02f, D - T * 2), "Steel", s, false);
            for (int i = 0; i < 4; i++) Box("Folder", new Vector3(-0.16f + i * 0.09f, 0.22f, 0.06f), new Vector3(0.05f, 0.30f, 0.34f), i % 2 == 0 ? "Cardboard" : "PaintBlue", s, false, 0, i * 3f);
            Transform door = Group("Door", new Vector3(-W / 2 + 0.01f, H / 2, -D / 2 - 0.035f), s);
            Box("Plate", new Vector3(W / 2 - 0.01f, 0f, 0f), new Vector3(W - 0.01f, H - 0.01f, 0.07f), "PaintGrey", door); Box("Inner plate", new Vector3(W / 2 - 0.01f, 0f, 0.045f), new Vector3(W - 0.16f, H - 0.16f, 0.03f), "PaintDark", door, false);
            Box("Rim", new Vector3(W / 2 - 0.01f, 0f, -0.037f), new Vector3(W - 0.12f, H - 0.12f, 0.008f), "PaintDark", door, false); Box("Panel", new Vector3(W / 2 - 0.01f, 0f, -0.043f), new Vector3(W - 0.15f, H - 0.15f, 0.008f), "PaintGrey", door, false);
            foreach (float y in new[] { -0.36f, 0.36f }) AssetPrimitive(PrimitiveType.Cylinder, "Hinge", new Vector3(-0.005f, y, -0.02f), new Vector3(0.045f, 0.07f, 0.045f), "Steel", door);
            Transform dial = Group("Dial", new Vector3(W / 2 - 0.01f, 0.16f, -0.055f), door);
            AssetPrimitive(PrimitiveType.Cylinder, "Disc", Vector3.zero, new Vector3(0.15f, 0.014f, 0.15f), "PaintDark", dial).localRotation = Quaternion.Euler(90f, 0f, 0f);
            AssetPrimitive(PrimitiveType.Cylinder, "Knob", new Vector3(0f, 0f, -0.025f), new Vector3(0.07f, 0.02f, 0.07f), "Steel", dial).localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < 12; i++) { float a = i * 30f * Mathf.Deg2Rad; Box("Mark", new Vector3(Mathf.Sin(a) * 0.062f, Mathf.Cos(a) * 0.062f, -0.0155f), new Vector3(i == 0 ? 0.012f : 0.005f, 0.014f, 0.002f), i == 0 ? "PaintRed" : "PaintWhite", dial, false).transform.localRotation = Quaternion.Euler(0f, 0f, -i * 30f); }
            Transform wheel = Group("Handle", new Vector3(W / 2 - 0.01f, -0.10f, -0.075f), door);
            for (int i = 0; i < 3; i++) Box("Spoke", Vector3.zero, new Vector3(0.26f, 0.022f, 0.022f), "Steel", wheel, false).transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
            AssetPrimitive(PrimitiveType.Cylinder, "Hub", new Vector3(0f, 0f, 0.01f), new Vector3(0.06f, 0.03f, 0.06f), "Steel", wheel).localRotation = Quaternion.Euler(90f, 0f, 0f);

            // the launch key on its red block
            Transform key = Group("Launch key", new Vector3(0f, 0.56f, -0.06f), s);
            Box("Tag", new Vector3(0.09f, 0.012f, 0f), new Vector3(0.12f, 0.018f, 0.07f), "PaintRed", key, false); Box("Tag line", new Vector3(0.09f, 0.0225f, 0f), new Vector3(0.09f, 0.002f, 0.02f), "PaintWhite", key, false);
            var bow = AssetPrimitive(PrimitiveType.Cylinder, "Bow", new Vector3(0f, 0.012f, 0f), new Vector3(0.055f, 0.005f, 0.055f), "Brass", key);
            Box("Shank", new Vector3(-0.065f, 0.012f, 0f), new Vector3(0.085f, 0.009f, 0.012f), "Brass", key, false); foreach (float x in new[] { -0.075f, -0.092f, -0.103f }) Box("Bit", new Vector3(x, 0.012f, 0.011f), new Vector3(0.007f, 0.008f, 0.014f), "Brass", key, false);

            Transform use = Group("Use point", new Vector3(0f, 0.78f, -D / 2 - 0.12f), t);
            var box = use.gameObject.AddComponent<SafeBox>();
            box.door = door; box.dial = dial; box.key = key; box.prompt = "Crack the safe"; box.holdTime = 0f;
            box.glow = Lamp("Safe light", s, new Vector3(0f, 0.86f, -0.12f), Vector3.zero, new Color(1f, 0.82f, 0.55f), 0.7f, 1.6f, 0f); box.glow.enabled = false;
            markers[ObjectiveId.Key] = use;
        }

        /// You see it from the hills: a steel mast, and a dish as wide as a house on top.
        static void BigDish(Transform root, Vector3 at)
        {
            Transform t = Group("Big radar", at, root);
            const float High = 6f;
            Box("Foundation", new Vector3(0f, 0.25f, 0f), new Vector3(6.4f, 0.5f, 6.4f), "Concrete", t);
            Vector3 Leg(int i, float y) { float w = Mathf.Lerp(2.5f, 1.5f, (y - 0.5f) / (High - 0.5f)); return new Vector3(i == 0 || i == 3 ? -w : w, y, i < 2 ? -w : w); }
            void Bar(Vector3 a, Vector3 b, float thick, bool solid) { var g = Box("Bar", (a + b) * 0.5f, new Vector3(thick, thick, Vector3.Distance(a, b)), "PaintGrey", t, solid, 0, 0f, true); g.transform.localRotation = Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.99f ? Vector3.forward : Vector3.up); }
            for (int i = 0; i < 4; i++) { Bar(Leg(i, 0.5f), Leg(i, High), 0.22f, true); int j = (i + 1) % 4; foreach (float y in new[] { 2.2f, 4.1f }) Bar(Leg(i, y), Leg(j, y), 0.11f, false); Bar(Leg(i, 0.5f), Leg(j, 2.2f), 0.08f, false); Bar(Leg(j, 2.2f), Leg(i, 4.1f), 0.08f, false); Bar(Leg(i, 4.1f), Leg(j, High), 0.08f, false); }
            Box("Platform", new Vector3(0f, High + 0.08f, 0f), new Vector3(4.6f, 0.16f, 4.6f), "PaintDark", t);
            for (int i = 0; i < 4; i++) { float a = i * 90f; Quaternion q = Quaternion.Euler(0f, a, 0f); foreach (float y in new[] { 0.55f, 1.05f }) Box("Handrail", q * new Vector3(0f, High + y, 2.24f), new Vector3(4.5f, 0.05f, 0.05f), "PaintYellow", t, false, 0, a); foreach (float x in new[] { -2.2f, 0f, 2.2f }) Box("Rail post", q * new Vector3(x, High + 0.6f, 2.24f), new Vector3(0.05f, 1.1f, 0.05f), "PaintYellow", t, false, 0, a); }
            Box("Cable duct", new Vector3(-2.6f, 0.3f, -0.4f), new Vector3(8f, 0.16f, 0.3f), "PaintDark", t, false);
            var dish = AssetFactory.Spawn("Radar", t, new Vector3(0f, High + 0.16f, 0f), 0f, Solid.Mesh, true, new Dictionary<string, string> { { "PaintWhite", "PaintGrey" } }, null, 2.6f);
            dish.name = "Radar head"; // too big for a grenade
            var spin = dish.Find("Dish").gameObject.AddComponent<Sweep>(); spin.speed = 24f;
            var r = t.gameObject.AddComponent<RadarDish>();
            r.dish = spin; r.green = AssetFactory.Get("GlowGreen");
            var lamps = new List<Renderer>(); var glows = new List<Light>();
            foreach (var (x, z) in new[] { (-2.2f, -2.2f), (2.2f, 2.2f) })
            {
                lamps.Add(AssetPrimitive(PrimitiveType.Cylinder, "Warning lamp", new Vector3(x, High + 1.28f, z), new Vector3(0.2f, 0.12f, 0.2f), "GlowRed", t).GetComponent<Renderer>());
                glows.Add(Lamp("Warning light", t, new Vector3(x, High + 1.6f, z), Vector3.zero, new Color(1f, 0.12f, 0.06f), 14f, 11f, 0f));
            }
            r.lamps = lamps.ToArray(); r.glows = glows.ToArray();
            r.hum = Loop(Group("Radar hum", new Vector3(0f, High, 0f), t), "Generator", 0.5f, 34f); r.hum.pitch = 0.62f;
        }

        /// Trees and rocks round the second base, where the forest used to end.
        static void SouthForest(System.Random rng, GameObject[] prefabs, Transform forest, List<Vector2> used)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            TerrainData d = terrain.terrainData; int n = 0;
            for (int i = 0; i < 6000 && n < 230; i++)
            {
                float x = R(-190f, 226f), z = R(-326f, -196f), dist = OutsideSouth(x, z);
                if (dist < 11f || Mathf.Abs(x) < 13f && z > SZ1) continue;
                if (Mathf.PerlinNoise(x * 0.028f + 10f, z * 0.028f + 30f) < 0.33f + (dist < 24f ? 0.10f : 0f) + Mathf.Clamp01((dist - 70f) / 140f) * 0.3f) continue;
                if (d.GetSteepness((x + TerrainSize / 2f) / TerrainSize, (z + TerrainSize / 2f) / TerrainSize) > 36f) continue;
                int kind = rng.NextDouble() < 0.24 ? rng.Next(6, 8) : rng.Next(0, 6);
                float gap = kind >= 6 ? 2.2f : 4.1f; var p = new Vector2(x, z);
                if (used.Any(u => (u - p).sqrMagnitude < gap * gap)) continue;
                used.Add(p);
                var t = ((GameObject)PrefabUtility.InstantiatePrefab(prefabs[kind], forest)).transform;
                t.SetPositionAndRotation(On(x, z, -0.08f), Quaternion.Euler(R(-2f, 2f), R(0f, 360f), R(-2f, 2f)));
                t.localScale = Vector3.one * R(0.82f, 1.22f);
                n++;
            }
            Transform rocks = Group("Rocks in the south", Vector3.zero);
            string[] small = { "RockA", "RockB", "StoneA", "StoneB" }, big = { "BoulderA", "BoulderB" };
            for (int i = 0; i < 110; i++)
            {
                float x = R(-150f, 160f), z = R(-304f, -186f); bool large = i % 4 == 0;
                if (OutsideSouth(x, z) < (large ? 8f : 3f) || Mathf.Abs(x) < 10f) continue;
                Rock(rocks, large ? big[rng.Next(2)] : small[rng.Next(4)], x, z, R(0f, 360f), large ? R(0.7f, 1.4f) : R(0.6f, 1.6f));
            }
            report.AppendLine("trees in the south: " + n);
        }

        static void SouthGuards(System.Func<GuardType, string, float, float, Vector3[], GuardAI> add, System.Func<Vector3, float, (Vector3 at, float yaw)> bed)
        {
            GuardAI Add(GuardType type, string name, float wait, float yaw, params Vector3[] route) => add(type, name, wait, yaw, route);
            Vector3 V(float x, float z, float y = 0f) => new Vector3(x, y, z);
            Add(GuardType.Rifleman, "south gate", 4f, 0f, V(-3f, -199f), V(2.4f, -212f));
            Add(GuardType.Rifleman, "road between the bases", 5f, 0f, V(-2f, -188f), V(2f, -146f), V(-1.6f, -96f));
            Add(GuardType.Shotgunner, "south yard", 3f, 90f, V(-2f, -232f), V(-24f, -250f), V(2f, -250f), V(16f, -250f));
            Add(GuardType.Signaller, "radar station", 4f, 270f, V(18f, -226f), V(20f, -241f), V(36f, -245f), V(33f, -234.5f));
            Add(GuardType.Heavy, "launchers", 5f, 0f, V(12f, -258f), V(34f, -258f));
            Add(GuardType.Rifleman, "south fence", 3.5f, 90f, V(-20f, -282f), V(4f, -286f), V(44f, -285f), V(40f, -268f));
            Add(GuardType.Rifleman, "west side", 4f, 0f, V(-42f, -240f), V(-42f, -212f), V(-30f, -214f), V(-36f, -236f));
            foreach (var (x, z, yaw) in new[] { (-41f, -283f, 225f), (45f, -211f, 45f) }) Add(GuardType.Sniper, "south tower", 3f, yaw, V(x, z, 8.29f)).holdPosition = true;
            foreach (var plan in southBunks.ToArray())
            {
                var (at, yaw) = bed(plan.at, plan.yaw);
                var ai = Add(GuardType.Rifleman, "asleep in the south", 3f, yaw, at);
                ai.asleep = true;
                ai.bedside = at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-0.2f, 0f, -1.75f);
                ai.waypoints = new[] { ai.bedside, V(-33f, -268.4f), V(-33f, -260f), V(-10f, -259f) };
            }
        }
    }
}
