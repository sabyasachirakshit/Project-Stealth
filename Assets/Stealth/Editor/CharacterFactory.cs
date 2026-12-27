#pragma warning disable UAL0013
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ProjectStealth.EditorTools
{
    /// Turns the Rocketbox soldiers into guard prefabs with hitboxes and ragdolls, and builds the first-person arms.
    public static class CharacterFactory
    {
        const string Dir = AssetFactory.Root + "/Characters/";
        const string Prefabs = AssetFactory.Root + "/Prefabs/";

        public static Vector3 SitOffset; // where the hips are, relative to the feet marker, when sitting

        // ================================================================ import

        public static AnimationClip Clip(string name)
        {
            string path = Dir + "Animations/" + name + ".fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!mi) throw new Exception("Missing animation " + path);
            if (mi.animationType != ModelImporterAnimationType.Generic || !mi.preserveHierarchy || mi.clipAnimations.Length == 0 || !mi.clipAnimations[0].loopTime)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.preserveHierarchy = true;
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.animationCompression = ModelImporterAnimationCompression.Optimal;
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips) { c.loopTime = true; c.name = name; }
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (!clip) throw new Exception("No clip inside " + path);
            return clip;
        }

        /// The clip with its forward travel taken out, so only the game moves the guard.
        /// pace = how fast the feet walk in the clip, in metres per second.
        static AnimationClip InPlace(AnimationClip clip, GameObject model, out float pace)
        {
            clip.SampleAnimation(model, 0f);
            Vector3 a = Bone(model.transform, "Pelvis").position;
            clip.SampleAnimation(model, clip.length);
            Vector3 travel = Bone(model.transform, "Pelvis").position - a;
            pace = new Vector2(travel.x, travel.z).magnitude / clip.length;

            string path = AssetFactory.Root + "/Generated/" + clip.name + " in place.anim";
            AssetDatabase.DeleteAsset(path);
            var copy = Object.Instantiate(clip);
            copy.name = clip.name + " in place";
            int changed = 0;
            foreach (var b in AnimationUtility.GetCurveBindings(copy))
            {
                if (!b.propertyName.StartsWith("m_LocalPosition")) continue;
                string bone = b.path.Substring(b.path.LastIndexOf('/') + 1);
                if (bone != "Bip01" && !bone.EndsWith("Pelvis")) continue;
                var curve = AnimationUtility.GetEditorCurve(copy, b);
                var keys = curve.keys;
                if (keys.Length < 2) continue;
                float t0 = keys[0].time, span = keys[keys.Length - 1].time - t0, slope = (keys[keys.Length - 1].value - keys[0].value) / Mathf.Max(0.001f, span);
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value -= slope * (keys[i].time - t0);
                    keys[i].inTangent -= slope;
                    keys[i].outTangent -= slope;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(copy, b, curve);
                changed++;
            }
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            AssetDatabase.CreateAsset(copy, path);

            copy.SampleAnimation(model, 0f);
            a = Bone(model.transform, "Pelvis").position;
            copy.SampleAnimation(model, copy.length);
            Debug.Log($"[Stealth] {clip.name}: pace {pace:0.00} m/s, travel {travel.magnitude:0.000} m before, {(Bone(model.transform, "Pelvis").position - a).magnitude:0.000} m after, curves {changed}");
            return copy;
        }

        static GameObject Model(string who)
        {
            string path = Dir + who + ".fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!mi) throw new Exception("Missing character " + path);
            if (mi.animationType != ModelImporterAnimationType.Generic || !mi.preserveHierarchy || !mi.isReadable || mi.importAnimation)
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.preserveHierarchy = true;
                mi.optimizeGameObjects = false;
                mi.importAnimation = false;
                mi.importBlendShapes = false;
                mi.isReadable = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
                mi.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static Transform Instance(string who, Transform parent)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Model(who));
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "Model";
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Transform Bone(Transform root, string name)
        {
            var t = LimbIK.Find(root, "Bip01 " + name);
            if (!t) throw new Exception("Bone not found: " + name);
            return t;
        }

        /// Turns the model to face +Z with its feet on the ground, using a sampled pose.
        static void Settle(Transform model, AnimationClip clip, float time)
        {
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            clip.SampleAnimation(model.gameObject, time);
            Vector3 across = Bone(model, "R UpperArm").position - Bone(model, "L UpperArm").position;
            across.y = 0f;
            Vector3 fwd = Vector3.Cross(across.normalized, Vector3.up);
            model.rotation = Quaternion.Inverse(Quaternion.LookRotation(fwd)) * model.rotation;
            Vector3 hips = Bone(model, "Pelvis").position;
            float feet = Mathf.Min(Bone(model, "L Toe0").position.y, Bone(model, "R Toe0").position.y) - 0.035f;
            model.position -= new Vector3(hips.x, feet, hips.z);
        }

        // ================================================================ guards

        class Spec
        {
            public GuardType type;
            public string model, gun, sound = "Rifle";
            public float health = 130f, armour = 0.45f, damage = 9f, spread, interval = 0.12f, pause = 1.1f, range = 20f, view = 32f, reaction = 0.6f, radio = 3.5f, walk = 1.2f, run = 4.9f;
            public int pellets = 1, burstMin = 3, burstMax = 6, ammo = 24, magazine = 30;
        }

        static readonly Spec[] Specs =
        {
            new Spec { type = GuardType.Rifleman, model = "Rifleman", gun = "Rifle" },
            new Spec { type = GuardType.Shotgunner, model = "Shotgunner", gun = "Shotgun", sound = "Shotgun", health = 140f, damage = 6f, pellets = 7, spread = 0.055f, interval = 0.95f, pause = 1.2f, burstMin = 1, burstMax = 2, range = 9f, ammo = 10, magazine = 6, run = 5.2f },
            new Spec { type = GuardType.Heavy, model = "Heavy", gun = "Lmg", sound = "Lmg", health = 330f, armour = 0.7f, damage = 8f, spread = 0.012f, interval = 0.085f, pause = 1.9f, burstMin = 12, burstMax = 20, range = 26f, ammo = 60, magazine = 100, walk = 1.0f, run = 3.9f, reaction = 0.9f },
            new Spec { type = GuardType.Sniper, model = "Sniper", gun = "Sniper", sound = "Sniper", health = 90f, armour = 0.1f, damage = 42f, interval = 1f, pause = 2.8f, burstMin = 1, burstMax = 1, range = 170f, view = 60f, ammo = 8, magazine = 5, reaction = 1.3f },
            new Spec { type = GuardType.Officer, model = "Officer", gun = "Pistol", sound = "Rifle", health = 100f, armour = 0.15f, damage = 13f, interval = 0.3f, pause = 0.9f, burstMin = 2, burstMax = 4, range = 16f, ammo = 18, magazine = 12, radio = 1.9f, reaction = 0.45f },
            // carries his own alarm button
            new Spec { type = GuardType.Signaller, model = "Shotgunner", gun = "Smg", sound = "Smg", health = 110f, armour = 0.25f, damage = 7f, spread = 0.02f, interval = 0.09f, pause = 1.0f, burstMin = 3, burstMax = 6, range = 13f, ammo = 48, magazine = 32, run = 5.0f, reaction = 0.5f },
        };

        public static string PrefabPath(GuardType t) => Prefabs + "Guard " + t + ".prefab";

        public static GuardAI Load(GuardType t)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(t));
            if (!p) throw new Exception("Guard prefab missing: " + t);
            return p.GetComponent<GuardAI>();
        }

        public static void MakeGuards()
        {
            AnimationClip idle = Clip("m_idle_neutral_01"), look = Clip("m_idle_look_around_01"), walk = Clip("m_walk_neutral_01"), run = Clip("m_run_fast_01"),
                          sit = Clip("m_sit_chair_idle_neutral_01"), wounded = Clip("m_crouch_idle"), sleep = Clip("m_idle_breathe_01");
            var acts = new[] { "m_gestic_talk_neutral_01", "m_gestic_talk_relaxed_01", "m_gestic_listen_accept_01", "m_gestic_laugh_low", "m_idle_stretch_arms_01", "m_idle_waiting_01", "m_sit_chair_idle_yawn" }.Select(Clip).ToArray();
            var dummy = new GameObject("Clip check");
            Transform probe = Instance("Rifleman", dummy.transform);
            walk = InPlace(walk, probe.gameObject, out float walkPace);
            run = InPlace(run, probe.gameObject, out float runPace);
            Object.DestroyImmediate(dummy);

            foreach (var s in Specs)
            {
                var root = new GameObject("Guard") { layer = Layers.Guard };
                Transform model = Instance(s.model, root.transform);
                Settle(model, idle, 0.5f);

                // Hips when sitting, so guards can be put on chairs.
                Vector3 pos = model.localPosition;
                sit.SampleAnimation(model.gameObject, 1f);
                SitOffset = root.transform.InverseTransformPoint(Bone(model, "Pelvis").position);
                idle.SampleAnimation(model.gameObject, 0.5f);

                var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(x => x.sharedMesh.vertexCount).First();
                foreach (var other in model.GetComponentsInChildren<SkinnedMeshRenderer>()) if (other != skin) Object.DestroyImmediate(other.gameObject);
                skin.sharedMaterials = skin.sharedMaterials.Select(m => MaterialFor(s.model, m ? m.name : "body")).ToArray();
                skin.updateWhenOffscreen = false;
                skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size * 1.4f);

                var body = root.AddComponent<GuardBody>();
                body.model = model;
                body.animator = model.GetComponent<Animator>() ? model.GetComponent<Animator>() : model.gameObject.AddComponent<Animator>();
                body.animator.applyRootMotion = false;
                body.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                body.skin = skin;
                body.xray = Overlay(skin, "Tagged outline", "XRay");
                body.mask = Overlay(skin, "Plain sight mask", "GuardMask");
                body.heat = Overlay(skin, "Body heat", "Heat");
                body.idle = idle; body.look = look; body.walk = walk; body.run = run; body.sit = sit; body.wounded = wounded; body.sleep = sleep; body.acts = acts;
                if (walkPace > 0.5f) body.walkPace = walkPace;
                if (runPace > 1.5f) body.runPace = runPace;
                body.bones = Ragdoll(model);
                HeadShape(model, skin, s.type.ToString());
                body.gun = Gun(s.gun, root.transform, true);
                if (s.type == GuardType.Signaller) body.handset = Handset(root.transform);
                CutUp(model, skin, s.type.ToString(), out body.pieces, out body.skull);

                var agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f;
                agent.height = 1.85f;
                agent.acceleration = 9f;
                agent.angularSpeed = 260f;
                agent.stoppingDistance = 0.3f;
                agent.enabled = false;

                var ai = root.AddComponent<GuardAI>();
                ai.type = s.type;
                ai.body = body;
                ai.eye = new GameObject("Eye").transform;
                ai.eye.SetParent(root.transform, false);
                ai.eye.localPosition = new Vector3(0f, 1.68f, 0.1f);
                ai.maxHealth = s.health; ai.armour = s.armour; ai.shotSound = s.sound; ai.shotDamage = s.damage; ai.pellets = s.pellets; ai.shotSpread = s.spread;
                ai.shotInterval = s.interval; ai.burstPause = s.pause; ai.burstMin = s.burstMin; ai.burstMax = s.burstMax; ai.preferredRange = s.range; ai.ammo = s.ammo; ai.magazine = s.magazine; ai.reloadTime = s.type == GuardType.Heavy ? 5f : 2.6f;
                ai.viewRange = s.view * 1.3f; ai.reactionTime = s.reaction; ai.patrolSpeed = s.walk; ai.runSpeed = s.run;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(s.type));
                Object.DestroyImmediate(root);
            }
        }

        // ================================================================ Aanya

        /// Her hips when she sits, against the marker between her feet.
        public static Vector3 AanyaSit;
        static Mesh herMesh;

        /// Aanya herself, made outside Unity (Models/Aanya.bytes): face, hair, clothes and gear, with the weights of every bone.
        /// The file knows a few thousand points of the plain body, so her copy can be laid exactly over the skeleton here.
        static Mesh Herself(SkinnedMeshRenderer skin, out Material[] mats)
        {
            using var r = new System.IO.BinaryReader(System.IO.File.OpenRead(AssetFactory.Root + "/Models/Aanya.bytes"));
            string Word() { int n = r.ReadInt32(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
            Vector3 V3() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (new string(r.ReadChars(4)) != "AAN1") throw new Exception("Aanya.bytes is not what it should be");
            var points = new Dictionary<Vector2Int, Vector3>();
            for (int n = r.ReadInt32(); n > 0; n--) { var k = new Vector2Int(Mathf.RoundToInt(r.ReadSingle() * 10000f), Mathf.RoundToInt(r.ReadSingle() * 10000f)); points[k] = V3(); }
            // the same point of the picture = the same point of the body
            Mesh old = skin.sharedMesh; var P = old.vertices; var U = old.uv;
            int part = Array.FindIndex(skin.sharedMaterials, m => m && m.name.ToLowerInvariant().Contains("body"));
            var pairs = new List<(Vector3 from, Vector3 to)>();
            foreach (int i in old.GetTriangles(Mathf.Max(0, part)).Distinct())
                if (points.TryGetValue(new Vector2Int(Mathf.RoundToInt(U[i].x * 10000f), Mathf.RoundToInt(U[i].y * 10000f)), out var q)) pairs.Add((q, P[i]));
            if (pairs.Count < 200) throw new Exception("Aanya does not fit her skeleton: only " + pairs.Count + " points found");
            Matrix4x4 fit = Fit(pairs);
            pairs = pairs.Where(x => Vector3.Distance(fit.MultiplyPoint3x4(x.from), x.to) < 0.02f * fit.GetColumn(0).magnitude).ToList();
            fit = Fit(pairs);
            float worst = pairs.Max(x => Vector3.Distance(fit.MultiplyPoint3x4(x.from), x.to)) / fit.GetColumn(0).magnitude;
            Debug.Log("Aanya: " + pairs.Count + " points, worst " + (worst * 1000f).ToString("0.00") + " mm");

            var bone = new int[r.ReadInt32()];
            for (int i = 0; i < bone.Length; i++) { string n = Word(); bone[i] = Mathf.Max(0, Array.FindIndex(skin.bones, y => y && y.name == n)); }
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var u = new List<Vector2>(); var w = new List<BoneWeight>(); var subs = new List<int[]>(); var ms = new List<Material>();
            for (int parts = r.ReadInt32(); parts > 0; parts--)
            {
                ms.Add(AssetFactory.Get(Word()));
                int count = r.ReadInt32(), corners = r.ReadInt32(), first = v.Count;
                for (int i = 0; i < count; i++) v.Add(fit.MultiplyPoint3x4(V3()));
                for (int i = 0; i < count; i++) nn.Add(fit.MultiplyVector(V3()).normalized);
                for (int i = 0; i < count; i++) u.Add(new Vector2(r.ReadSingle(), r.ReadSingle()));
                var b = new int[count * 4]; for (int i = 0; i < b.Length; i++) b[i] = bone[r.ReadInt32()];
                for (int i = 0; i < count; i++) w.Add(new BoneWeight { boneIndex0 = b[i * 4], boneIndex1 = b[i * 4 + 1], boneIndex2 = b[i * 4 + 2], boneIndex3 = b[i * 4 + 3], weight0 = r.ReadSingle(), weight1 = r.ReadSingle(), weight2 = r.ReadSingle(), weight3 = r.ReadSingle() });
                var t = new int[corners]; for (int i = 0; i < corners; i++) t[i] = first + r.ReadInt32();
                // which way round are the triangles in this space?
                float sum = 0f; for (int i = 0; i + 2 < corners; i += 9) sum += Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized, nn[t[i]]);
                if (sum < 0f) for (int i = 0; i < corners; i += 3) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                subs.Add(t);
            }
            var mesh = new Mesh { name = "Aanya" };
            mesh.SetVertices(v); mesh.SetNormals(nn); mesh.SetUVs(0, u); mesh.boneWeights = w.ToArray(); mesh.bindposes = old.bindposes; mesh.subMeshCount = subs.Count;
            for (int k = 0; k < subs.Count; k++) mesh.SetTriangles(subs[k], k);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            mats = ms.ToArray();
            return mesh;
        }

        /// The turn, stretch and shift that brings all "from" points closest to their "to" points.
        static Matrix4x4 Fit(List<(Vector3 from, Vector3 to)> pairs)
        {
            Vector3 a = Vector3.zero, b = Vector3.zero; foreach (var (f, t) in pairs) { a += f; b += t; } a /= pairs.Count; b /= pairs.Count;
            Matrix4x4 s = Matrix4x4.zero, m = Matrix4x4.zero; s.m33 = m.m33 = 1f;
            foreach (var (f, t) in pairs) for (int i = 0; i < 3; i++) for (int k = 0; k < 3; k++) { s[i, k] += (f - a)[i] * (f - a)[k]; m[i, k] += (t - b)[i] * (f - a)[k]; }
            Matrix4x4 c = m * s.inverse; Vector3 move = b - c.MultiplyVector(a);
            c.SetColumn(3, new Vector4(move.x, move.y, move.z, 1f)); c.SetRow(3, new Vector4(0f, 0f, 0f, 1f));
            return c;
        }

        /// An actress: she walks, sits and talks, but has no will of her own.
        /// Kabir, who comes to say goodbye. Only for the film: no mind, no bones that fall.
        public static GuardBody MakeKabir()
        {
            AnimationClip idle = Clip("m_idle_neutral_01");
            var source = Load(GuardType.Rifleman).body;
            var root = new GameObject("Kabir");
            Transform model = Instance("Kabir", root.transform);
            Settle(model, idle, 0.5f);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(x => x.sharedMesh.vertexCount).First();
            foreach (var x in model.GetComponentsInChildren<SkinnedMeshRenderer>()) if (x != skin) Object.DestroyImmediate(x.gameObject);
            skin.sharedMaterials = skin.sharedMaterials.Select(m => MaterialFor("Kabir", m ? m.name : "body")).ToArray();
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size * 1.6f);
            var body = root.AddComponent<GuardBody>();
            body.model = model;
            body.animator = model.GetComponent<Animator>() ? model.GetComponent<Animator>() : model.gameObject.AddComponent<Animator>();
            body.animator.applyRootMotion = false;
            body.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            body.skin = skin;
            body.idle = idle; body.look = source.look; body.walk = source.walk; body.run = source.run; body.sit = source.sit; body.wounded = source.wounded; body.sleep = source.sleep; body.acts = source.acts; body.walkPace = source.walkPace; body.runPace = source.runPace;
            body.bones = Array.Empty<Rigidbody>();
            return body;
        }

        public static GuardBody MakeAanya(bool gun)
        {
            AnimationClip idle = Clip("m_idle_neutral_01"), look = Clip("m_idle_look_around_01"), sit = Clip("m_sit_chair_idle_neutral_01"), wounded = Clip("m_crouch_idle"), sleep = Clip("m_idle_breathe_01");
            var source = Load(GuardType.Rifleman).body;
            var root = new GameObject("Aanya");
            Transform model = Instance("AanyaBody", root.transform);
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(x => x.sharedMesh.vertexCount).First();
            foreach (var x in model.GetComponentsInChildren<SkinnedMeshRenderer>()) if (x != skin) Object.DestroyImmediate(x.gameObject);
            var mesh = Herself(skin, out var mats);
            string path = AssetFactory.Root + "/Generated/Aanya.asset";
            if (!herMesh) { AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path); herMesh = mesh; } else { Object.DestroyImmediate(mesh); mesh = herMesh; }
            skin.sharedMesh = mesh; skin.sharedMaterials = mats;
            Settle(model, idle, 0.5f);
            sit.SampleAnimation(model.gameObject, 1f);
            AanyaSit = root.transform.InverseTransformPoint(Bone(model, "Pelvis").position);
            idle.SampleAnimation(model.gameObject, 0.5f);
            skin.updateWhenOffscreen = false;
            skin.localBounds = new Bounds(skin.localBounds.center, skin.localBounds.size * 1.6f);
            var body = root.AddComponent<GuardBody>();
            body.model = model;
            body.animator = model.GetComponent<Animator>() ? model.GetComponent<Animator>() : model.gameObject.AddComponent<Animator>();
            body.animator.applyRootMotion = false;
            body.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            body.skin = skin;
            body.idle = idle; body.look = look; body.walk = source.walk; body.run = source.run; body.sit = sit; body.wounded = wounded; body.sleep = sleep; body.acts = source.acts; body.walkPace = source.walkPace; body.runPace = source.runPace;
            body.bones = Array.Empty<Rigidbody>();
            body.restShut = 0.10f; body.steadyEyes = true; // calm eyes that look ahead
            if (gun) body.gun = Gun("Smg", root.transform, true);
            return body;
        }

        /// Where the chest is cut away you would look into her clothes. A dark, slightly domed cover closes shirt, vest and straps together.
        static void Lid(Mesh src, Mesh m, HashSet<int> off, SkinnedMeshRenderer skin)
        {
            var v = src.vertices; var w = src.boneWeights; var bind = src.bindposes;
            Vector3Int Key(int i) => Vector3Int.RoundToInt(v[i] * 20000f / Mathf.Max(1e-4f, src.bounds.size.magnitude));
            var gone = new HashSet<Vector3Int>(); var stay = new Dictionary<Vector3Int, int>();
            for (int k = 0; k < src.subMeshCount; k++)
            {
                var t = src.GetTriangles(k);
                for (int i = 0; i < t.Length; i += 3)
                {
                    bool cut = off.Contains(w[t[i]].boneIndex0) || off.Contains(w[t[i + 1]].boneIndex0) || off.Contains(w[t[i + 2]].boneIndex0);
                    for (int j = 0; j < 3; j++) if (cut) gone.Add(Key(t[i + j])); else stay[Key(t[i + j])] = t[i + j];
                }
            }
            int Bone(string n) => Array.FindIndex(skin.bones, b => b && b.name.EndsWith(n));
            Vector3 At(int b) => bind[b].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 low = At(Bone("Spine")), high = At(Bone("Spine2")), up = (high - low).normalized;
            float unit = Vector3.Distance(low, high) / 0.25f; // about a quarter of a metre lies between them
            var rim = stay.Where(x => gone.Contains(x.Key)).Select(x => x.Value).Where(i => Vector3.Dot(v[i] - low, up) > 0f && !off.Contains(w[i].boneIndex0)).ToList();
            if (rim.Count < 12) { Debug.LogWarning("Aanya: no edge to close, " + rim.Count); return; }
            Vector3 a = Vector3.ProjectOnPlane(Vector3.right, up).normalized, b2 = Vector3.Cross(up, a), mid = Vector3.zero; foreach (int i in rim) mid += v[i]; mid /= rim.Count;
            // the outermost point in every direction, seen from above
            const int N = 40;
            var all = v.ToList(); var nn = src.normals.ToList(); var uv = src.uv.ToList(); var ww = w.ToList(); var tan = src.tangents.ToList(); var tris = new List<int>(); int first = all.Count;
            void Put(Vector3 q, BoneWeight bw, Vector2 u) { all.Add(q); nn.Add(up); uv.Add(u); ww.Add(bw); tan.Add(new Vector4(a.x, a.y, a.z, 1f)); }
            var outer = new int[N];
            for (int k = 0; k < N; k++) { float g = k * Mathf.PI * 2f / N; Vector3 d = a * Mathf.Cos(g) + b2 * Mathf.Sin(g); outer[k] = rim.OrderByDescending(i => Vector3.Dot(v[i] - mid, d)).First(); }
            for (int k = 0; k < N; k++) { Vector3 q = v[outer[k]]; Put(q + (q - mid) * 0.012f, w[outer[k]], new Vector2(Vector3.Dot(q, a), Vector3.Dot(q, b2)) / unit * 11f); }
            for (int k = 0; k < N; k++) { Vector3 q = Vector3.Lerp(mid, v[outer[k]], 0.55f) + up * (0.028f * unit); Put(q, w[outer[k]], new Vector2(Vector3.Dot(q, a), Vector3.Dot(q, b2)) / unit * 11f); }
            Put(mid + up * (0.040f * unit), w[outer[0]], new Vector2(Vector3.Dot(mid, a), Vector3.Dot(mid, b2)) / unit * 11f);
            for (int k = 0; k < N; k++)
            {
                int q = (k + 1) % N;
                foreach (var t in new[] { new[] { first + k, first + q, first + N + k }, new[] { first + q, first + N + q, first + N + k }, new[] { first + N + k, first + N + q, first + 2 * N } })
                {
                    bool good = Vector3.Dot(Vector3.Cross(all[t[1]] - all[t[0]], all[t[2]] - all[t[0]]), up) > 0f;
                    tris.Add(t[0]); tris.Add(good ? t[1] : t[2]); tris.Add(good ? t[2] : t[1]);
                }
            }
            var old = Enumerable.Range(0, m.subMeshCount).Select(k => m.GetTriangles(k)).ToArray();
            m.SetVertices(all); m.SetNormals(nn); m.SetUVs(0, uv); m.SetTangents(tan); m.boneWeights = ww.ToArray(); m.bindposes = bind;
            m.subMeshCount = old.Length + 1;
            for (int k = 0; k < old.Length; k++) m.SetTriangles(old[k], k);
            m.SetTriangles(tris, old.Length);
            Debug.Log("Aanya: closed the chest with " + rim.Count + " points");
        }

        /// The part of her you see when you look down: everything below the chest.
        public static SkinnedMeshRenderer LegsOnly(GuardBody her)
        {
            var skin = her.skin; var src = skin.sharedMesh; var w = src.boneWeights;
            var off = new HashSet<int>();
            Transform chest = Bone(her.model, "Spine2");
            for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i] && skin.bones[i].IsChildOf(chest)) off.Add(i);
            var m = Object.Instantiate(src); m.name = "Aanya legs";
            for (int k = 0; k < src.subMeshCount; k++) { var t = src.GetTriangles(k); var keep = new List<int>(); for (int i = 0; i < t.Length; i += 3) if (!off.Contains(w[t[i]].boneIndex0) && !off.Contains(w[t[i + 1]].boneIndex0) && !off.Contains(w[t[i + 2]].boneIndex0)) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); } m.SetTriangles(keep, k); }
            Lid(src, m, off, skin);
            AssetDatabase.AddObjectToAsset(m, src);
            var go = new GameObject("Legs");
            go.transform.SetParent(skin.transform.parent, false);
            go.transform.localPosition = skin.transform.localPosition; go.transform.localRotation = skin.transform.localRotation; go.transform.localScale = skin.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = m; r.bones = skin.bones; r.rootBone = skin.rootBone; r.localBounds = skin.localBounds; r.sharedMaterials = skin.sharedMaterials.Append(AssetFactory.Get("Aanya_cap")).ToArray(); r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        /// A walkie-talkie with a red alarm button and a long aerial.
        static Transform Handset(Transform parent)
        {
            var t = new GameObject("Walkie-talkie").transform;
            t.SetParent(parent, false);
            void Part(PrimitiveType shape, Vector3 at, Vector3 size, string mat, Vector3 turn = default)
            {
                var g = GameObject.CreatePrimitive(shape);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(t, false);
                g.transform.localPosition = at; g.transform.localScale = size; g.transform.localEulerAngles = turn;
                g.GetComponent<Renderer>().sharedMaterial = AssetFactory.Get(mat);
            }
            Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0.062f, 0.145f, 0.036f), "PaintDark");
            Part(PrimitiveType.Cube, new Vector3(0f, -0.028f, 0.019f), new Vector3(0.046f, 0.055f, 0.004f), "Rubber");
            Part(PrimitiveType.Cube, new Vector3(-0.006f, 0.052f, 0.019f), new Vector3(0.034f, 0.018f, 0.004f), "ScreenGreen");
            Part(PrimitiveType.Cylinder, new Vector3(0.018f, 0.026f, 0.021f), new Vector3(0.020f, 0.005f, 0.020f), "GlowRed", new Vector3(90f, 0f, 0f));
            Part(PrimitiveType.Cylinder, new Vector3(-0.020f, 0.165f, 0f), new Vector3(0.010f, 0.095f, 0.010f), "Rubber");
            Part(PrimitiveType.Cylinder, new Vector3(0.016f, 0.080f, 0f), new Vector3(0.014f, 0.010f, 0.014f), "PaintGrey");
            return t;
        }

        static Material MaterialFor(string who, string slot)
        {
            slot = slot.ToLowerInvariant();
            foreach (var part in new[] { "helmet", "head", "equipment", "body" }) if (slot.Contains(part)) return AssetFactory.Get(who + "_" + part);
            if (slot.Contains("knife")) return AssetFactory.Get("Side_combat_knife");
            if (slot.Contains("pistol")) return AssetFactory.Get("Side_pistol");
            return AssetFactory.Get(who + "_body");
        }

        static SkinnedMeshRenderer Overlay(SkinnedMeshRenderer skin, string name, string material)
        {
            var go = new GameObject(name) { layer = Layers.Guard };
            go.transform.SetParent(skin.transform.parent, false);
            go.transform.localPosition = skin.transform.localPosition;
            go.transform.localRotation = skin.transform.localRotation;
            go.transform.localScale = skin.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = skin.sharedMesh;
            r.bones = skin.bones;
            r.rootBone = skin.rootBone;
            r.localBounds = skin.localBounds;
            r.sharedMaterials = Enumerable.Repeat(AssetFactory.Get(material), skin.sharedMesh.subMeshCount).ToArray();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        /// The head is hit exactly where you see it: a hull around the real head, helmet included.
        static void HeadShape(Transform model, SkinnedMeshRenderer skin, string who)
        {
            Transform head = Bone(model, "Head"), neck = Bone(model, "Neck");
            Mesh mesh = skin.sharedMesh;
            int bone = Array.IndexOf(skin.bones, head);
            var inHead = new HashSet<int>();
            for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i] && skin.bones[i].IsChildOf(head)) inHead.Add(i);
            Vector3[] v = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            Matrix4x4 toHead = mesh.bindposes[bone];
            var points = new List<Vector3>();
            for (int i = 0; i < v.Length; i++) if (inHead.Contains(w[i].boneIndex0) && w[i].weight0 > 0.5f) points.Add(toHead.MultiplyPoint3x4(v[i]));

            // Keep the outermost points only.
            var hull = new HashSet<Vector3>();
            for (int i = 0; i < 140; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / 140f, a = i * 2.39996f, q = Mathf.Sqrt(1f - y * y);
                Vector3 d = new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q), best = points[0];
                float far = float.MinValue;
                foreach (var p in points) { float s = Vector3.Dot(p, d); if (s > far) { far = s; best = p; } }
                hull.Add(best);
            }
            var list = hull.ToList();
            var tris = new List<int>();
            for (int i = 1; i + 1 < list.Count; i++) tris.AddRange(new[] { 0, i, i + 1 });
            string path = AssetFactory.Root + "/Generated/Head " + who + ".asset";
            AssetDatabase.DeleteAsset(path);
            var shape = new Mesh { name = "Head " + who };
            shape.SetVertices(list);
            shape.SetTriangles(tris, 0);
            shape.RecalculateBounds();
            AssetDatabase.CreateAsset(shape, path);

            Object.DestroyImmediate(head.GetComponent<SphereCollider>());
            var c = head.gameObject.AddComponent<MeshCollider>();
            c.convex = true;
            c.sharedMesh = shape;

            neck.gameObject.layer = Layers.Guard;
            var n = neck.gameObject.AddComponent<CapsuleCollider>();
            float k = 1f / Mathf.Max(0.0001f, neck.lossyScale.x);
            Vector3 up = neck.InverseTransformPoint(head.position);
            n.direction = Mathf.Abs(up.x) > Mathf.Abs(up.y) && Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2;
            n.radius = 0.065f * k;
            n.height = up.magnitude + 0.09f * k;
            n.center = up * 0.35f;
            float low = list.Min(p => head.TransformPoint(p).y), high = list.Max(p => head.TransformPoint(p).y);
            Debug.Log($"[Stealth] head of {who}: {low:0.00} to {high:0.00} m, bone at {head.position.y:0.00}, points {points.Count} -> {list.Count}");
        }

        /// Cuts the body into eleven pieces along the joints and the head into nine shards, and closes every cut with flesh.
        static void CutUp(Transform model, SkinnedMeshRenderer skin, string who, out BodyPiece[] pieces, out BodyPiece[] skull)
        {
            string path = AssetFactory.Root + "/Generated/Pieces " + who + ".asset";
            AssetDatabase.DeleteAsset(path);
            bool first = true;
            void Keep(Mesh m) { if (first) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path); first = false; }

            Mesh src = skin.sharedMesh;
            Vector3[] v = src.vertices, n = src.normals;
            Vector2[] uv = src.uv;
            BoneWeight[] w = src.boneWeights;
            Transform[] bones = skin.bones;
            string[] anchors = { "Head", "Spine2", "Pelvis", "L UpperArm", "L Forearm", "R UpperArm", "R Forearm", "L Thigh", "L Calf", "R Thigh", "R Calf" };
            Transform[] at = anchors.Select(a => Bone(model, a)).ToArray();
            int[] order = { 0, 4, 3, 6, 5, 8, 7, 10, 9, 1, 2 }; // the outer ones first, because they sit inside the others
            Transform chestFrom = Bone(model, "Spine1");
            var group = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                group[i] = 2;
                if (!bones[i]) continue;
                foreach (int g in order) if (g != 1 && g != 2 && bones[i].IsChildOf(at[g])) { group[i] = g; goto next; }
                if (bones[i].IsChildOf(chestFrom)) group[i] = 1;
                next: ;
            }
            int Of(int vertex) => group[w[vertex].boneIndex0];
            var weld = new Dictionary<Vector3Int, int>();
            var id = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 4000f);
                if (!weld.TryGetValue(key, out id[i])) weld[key] = id[i] = i;
            }
            var tris = new List<(int a, int b, int c, int sub, int g)>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    int a = Of(t[i]), b = Of(t[i + 1]), c = Of(t[i + 2]);
                    tris.Add((t[i], t[i + 1], t[i + 2], s, b == c ? b : a));
                }
            }
            (int, int) Edge(int a, int b) { a = id[a]; b = id[b]; return a < b ? (a, b) : (b, a); }
            var shared = new Dictionary<(int, int), int>();
            foreach (var t in tris) foreach (var e in new[] { Edge(t.a, t.b), Edge(t.b, t.c), Edge(t.c, t.a) }) { shared.TryGetValue(e, out int k); shared[e] = k + 1; }

            Matrix4x4[] bind = src.bindposes;
            Material gore = AssetFactory.Get("Gore");
            BodyPiece Make(string name, int g, List<(int a, int b, int c, int sub, int g)> own, bool shell)
            {
                Matrix4x4 local = bind[Array.IndexOf(bones, at[g])];
                var map = new Dictionary<int, int>();
                var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pu = new List<Vector2>();
                int V(int i) { if (!map.TryGetValue(i, out int k)) { map[i] = k = pv.Count; pv.Add(local.MultiplyPoint3x4(v[i])); pn.Add(local.MultiplyVector(n[i]).normalized); pu.Add(uv[i]); } return k; }
                var subs = own.Select(t => t.sub).Distinct().OrderBy(x => x).ToList();
                var lists = subs.Select(_ => new List<int>()).ToList();
                foreach (var t in own) lists[subs.IndexOf(t.sub)].AddRange(new[] { V(t.a), V(t.b), V(t.c) });
                var flesh = new List<int>();
                if (shell)
                {
                    // the inside of a shard: the same surface again, turned round and pulled in a little
                    float k = 1f / Mathf.Max(0.0001f, at[g].lossyScale.x);
                    int count = pv.Count;
                    for (int i = 0; i < count; i++) { pv.Add(pv[i] - pn[i] * (0.013f * k)); pn.Add(-pn[i]); pu.Add(pu[i] * 3f); }
                    foreach (var l in lists) for (int i = 0; i < l.Count; i += 3) flesh.AddRange(new[] { l[i] + count, l[i + 2] + count, l[i + 1] + count });
                }
                else
                {
                    // edges that were whole before the cut, sorted into rings, each closed with a fan
                    var mine = new Dictionary<(int, int), (int a, int b, int n)>();
                    foreach (var t in own) foreach (var (a, b) in new[] { (t.a, t.b), (t.b, t.c), (t.c, t.a) }) { var e = Edge(a, b); mine.TryGetValue(e, out var k); mine[e] = (a, b, k.n + 1); }
                    var open = mine.Where(e => e.Value.n == 1 && shared[e.Key] >= 2).Select(e => e.Value).ToList();
                    var parent = new Dictionary<int, int>();
                    int Root(int x) { while (parent[x] != x) x = parent[x]; return x; }
                    foreach (var e in open) { foreach (int x in new[] { id[e.a], id[e.b] }) if (!parent.ContainsKey(x)) parent[x] = x; parent[Root(id[e.a])] = Root(id[e.b]); }
                    foreach (var ring in open.GroupBy(e => Root(id[e.a])))
                    {
                        var points = ring.SelectMany(e => new[] { local.MultiplyPoint3x4(v[e.a]), local.MultiplyPoint3x4(v[e.b]) }).ToList();
                        if (ring.Count() < 5) continue;
                        Vector3 mid = points.Aggregate(Vector3.zero, (s, x) => s + x) / points.Count;
                        float radius = points.Average(x => (x - mid).magnitude);
                        Vector3 body = pv.Take(map.Count).Aggregate(Vector3.zero, (s, x) => s + x) / Mathf.Max(1, map.Count);
                        Vector3 face = (mid - body).normalized;
                        int centre = pv.Count;
                        pv.Add(mid + face * radius * 0.22f); pn.Add(face); pu.Add(Vector2.zero);
                        foreach (var e in ring)
                        {
                            int q = pv.Count;
                            foreach (int x in new[] { e.a, e.b }) { Vector3 at_ = local.MultiplyPoint3x4(v[x]); pv.Add(at_); pn.Add((face + (at_ - mid).normalized * 0.5f).normalized); pu.Add(new Vector2(at_.x + at_.y, at_.z) / Mathf.Max(0.0001f, radius)); }
                            flesh.AddRange(new[] { q + 1, q, centre });
                        }
                    }
                }
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(pv); m.SetNormals(pn); m.SetUVs(0, pu);
                m.subMeshCount = lists.Count + 1;
                for (int i = 0; i < lists.Count; i++) m.SetTriangles(lists[i], i);
                m.SetTriangles(flesh, lists.Count);
                m.RecalculateTangents();
                m.RecalculateBounds();
                Keep(m);
                return new BodyPiece { mesh = m, bone = at[g], materials = subs.Select(s => skin.sharedMaterials[s]).Append(gore).ToArray() };
            }

            var all = new List<BodyPiece>();
            for (int g = 0; g < anchors.Length; g++)
            {
                var own = tris.Where(t => t.g == g).ToList();
                if (own.Count > 20) all.Add(Make(who + " " + anchors[g], g, own, false));
            }
            pieces = all.ToArray();

            var head = tris.Where(t => t.g == 0).ToList();
            Vector3 Mid((int a, int b, int c, int sub, int g) t) => (v[t.a] + v[t.b] + v[t.c]) / 3f;
            var seeds = new List<Vector3> { Mid(head[0]) };
            while (seeds.Count < 9) seeds.Add(head.Select(Mid).OrderByDescending(c => seeds.Min(s => (s - c).sqrMagnitude)).First());
            skull = head.GroupBy(t => { Vector3 c = Mid(t); int best = 0; for (int i = 1; i < 9; i++) if ((seeds[i] - c).sqrMagnitude < (seeds[best] - c).sqrMagnitude) best = i; return best; })
                        .Where(g => g.Count() > 6).Select(g => Make(who + " shard " + g.Key, 0, g.ToList(), true)).ToArray();
            Debug.Log($"[Stealth] {who}: {pieces.Length} pieces, {skull.Length} shards");
        }

        static Rigidbody[] Ragdoll(Transform model)
        {
            var bodies = new List<Rigidbody>();
            Rigidbody Part(string bone, string toward, float radius, float mass, Rigidbody parent, float swing, float twist, bool sphere = false)
            {
                Transform t = Bone(model, bone);
                t.gameObject.layer = Layers.Guard;
                float k = 1f / Mathf.Max(0.0001f, t.lossyScale.x); // metres to the bone's own units
                Vector3 end = toward != null ? t.InverseTransformPoint(Bone(model, toward).position) : Vector3.zero;
                if (sphere)
                {
                    var c = t.gameObject.AddComponent<SphereCollider>();
                    c.radius = radius * k;
                    c.center = t.InverseTransformPoint(t.position + Vector3.up * 0.09f + model.parent.forward * 0.015f);
                }
                else
                {
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    Vector3 a = new Vector3(Mathf.Abs(end.x), Mathf.Abs(end.y), Mathf.Abs(end.z));
                    c.direction = a.x > a.y && a.x > a.z ? 0 : a.y > a.z ? 1 : 2;
                    c.radius = radius * k;
                    c.height = end.magnitude + radius * k * 1.4f;
                    c.center = end * 0.5f;
                }
                var b = t.gameObject.AddComponent<Rigidbody>();
                b.mass = mass;
                b.isKinematic = true;
                b.interpolation = RigidbodyInterpolation.None;
                b.linearDamping = 0.08f;
                b.angularDamping = 0.6f;
                if (parent)
                {
                    var j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = parent;
                    j.axis = end.sqrMagnitude > 0f ? end.normalized : t.InverseTransformDirection(Vector3.up);
                    Vector3 side = t.InverseTransformDirection(model.parent.right);
                    j.swingAxis = Vector3.Cross(j.axis, side).sqrMagnitude > 0.01f ? side : Vector3.up;
                    j.lowTwistLimit = new SoftJointLimit { limit = -twist };
                    j.highTwistLimit = new SoftJointLimit { limit = twist };
                    j.swing1Limit = new SoftJointLimit { limit = swing };
                    j.swing2Limit = new SoftJointLimit { limit = swing * 0.5f };
                    j.enableProjection = true;
                    j.enablePreprocessing = false;
                }
                bodies.Add(b);
                return b;
            }
            var pelvis = Part("Pelvis", "Spine1", 0.145f, 14f, null, 0f, 0f);
            var chest = Part("Spine2", "Neck", 0.165f, 20f, pelvis, 25f, 15f);
            Part("Head", null, 0.125f, 6f, chest, 38f, 30f, true);
            foreach (var s in new[] { "L ", "R " })
            {
                var up = Part(s + "UpperArm", s + "Forearm", 0.06f, 3.5f, chest, 75f, 35f);
                Part(s + "Forearm", s + "Hand", 0.048f, 2.5f, up, 70f, 25f);
                var th = Part(s + "Thigh", s + "Calf", 0.085f, 9f, pelvis, 48f, 15f);
                Part(s + "Calf", s + "Foot", 0.062f, 5f, th, 55f, 8f);
            }
            return bodies.ToArray();
        }

        // ================================================================ guns

        static readonly Dictionary<string, (Vector3 at, float roll)> LaserAt = new Dictionary<string, (Vector3, float)>
        {
            { "Pistol", (new Vector3(0f, -0.0350f, 0.104f), 0f) }, { "Rifle", (new Vector3(0.0250f, 0.040f, 0.418f), 90f) }, { "Smg", (new Vector3(0.0360f, 0.034f, 0.150f), 90f) },
            { "Shotgun", (new Vector3(0f, -0.0155f, 0.560f), 0f) }, { "Lmg", (new Vector3(0.0285f, 0.036f, 0.565f), 90f) }
        };

        /// A light gun for her shadow.
        public static GunModel HeldGun(string file, Transform parent)
        {
            file = file.Replace("(Clone)", "").Trim();
            var g = Gun(file, parent, true);
            var lod = g.GetComponent<LODGroup>();
            var light = lod.GetLODs()[1].renderers;
            Object.DestroyImmediate(lod);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) if (!light.Contains(r)) { var f = r.GetComponent<MeshFilter>(); Object.DestroyImmediate(r); if (f) Object.DestroyImmediate(f); }
            foreach (var l in g.GetComponentsInChildren<Light>()) l.enabled = false;
            foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            g.gameObject.SetActive(false);
            return g;
        }

        /// How thick and how long the silencer of each gun is, next to the pistol's own.
        static readonly Dictionary<string, (float wide, float tall)> SilencerSize = new Dictionary<string, (float, float)> { { "Sniper", (1.35f, 1.45f) }, { "Rifle", (1.18f, 1.22f) }, { "Shotgun", (1.42f, 1.30f) }, { "Lmg", (1.36f, 1.42f) }, { "Smg", (1.12f, 1.10f) } };

        static void Silencer(GunModel g, string file, Transform gun)
        {
            if (file == "Pistol")
            {
                g.silencer = gun.Find("Suppressor");
                g.capped = g.muzzle.localPosition; g.bare = new Vector3(0f, 0.028f, 0.158f);
                return;
            }
            var (wide, tall) = SilencerSize[file];
            const float Over = 0.030f; // it slips over the end of the barrel
            Vector3 end = g.muzzle.localPosition;
            Transform s = AssetFactory.Spawn("Pistol", gun, end - Vector3.forward * Over, 0f, AssetFactory.Solid.None, false, null, "Suppressor");
            s.name = "Silencer";
            s.GetChild(0).localPosition = new Vector3(0f, 0f, -0.010f);
            s.localScale = new Vector3(wide, wide, tall);
            g.silencer = s;
            g.bare = end; g.capped = end + Vector3.forward * (0.148f * tall - Over + 0.004f);
        }

        public static GunModel Gun(string file, Transform parent, bool world)
        {
            Transform t = AssetFactory.Spawn(file, parent, Vector3.zero);
            var g = t.gameObject.AddComponent<GunModel>();
            if (world)
            {
                // Soldiers carry the detailed gun too, but it swaps to the light one a few steps away.
                var near = t.GetComponentsInChildren<MeshRenderer>();
                var low = AssetFactory.Spawn(file + "Low", t, Vector3.zero);
                low.name = "Low detail";
                foreach (var a in low.GetComponentsInChildren<Transform>()) if (a != low && a.GetComponent<MeshRenderer>() == null) a.name = "low " + a.name;
                var lod = t.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.16f, near), new LOD(0.006f, low.GetComponentsInChildren<MeshRenderer>()) });
                lod.RecalculateBounds();
            }
            Transform F(string n) => t.Find(n);
            g.slide = F("Slide"); g.magazine = F("Magazine"); g.trigger = F("Trigger"); g.cover = F("Cover"); g.belt = F("Belt");
            g.muzzle = F("muzzle"); g.eject = F("eject"); g.sight = F("sight"); g.rightGrip = F("rhand"); g.leftGrip = F("lhand");
            g.pistol = file == "Pistol";
            if (file == "Shotgun") g.leftGrip.SetParent(g.slide, true); // the hand rides on the pump
            if (!world) Silencer(g, file, t);
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On; // your own gun and hands shade each other: see GunShade
                r.gameObject.layer = world ? 0 : Layers.FirstPerson;
            }
            // A laser under the barrel or on the right flank. The sniper has his scope.
            if (!world && LaserAt.TryGetValue(file, out var mount))
            {
                g.laser = AssetFactory.Spawn("Laser", t, mount.at);
                g.laser.localRotation = Quaternion.Euler(0f, 0f, mount.roll);
                g.laserLens = g.laser.Find("beam");
                foreach (var r in g.laser.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (!world) foreach (var x in t.GetComponentsInChildren<Transform>()) x.gameObject.layer = Layers.FirstPerson;
            if (world)
            {
                var l = g.muzzle.gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.75f, 0.4f);
                l.intensity = 22f;
                l.range = 10f;
                l.enabled = false;
                l.GetUniversalAdditionalLightData().renderingLayers = 3u; // the world and your own hands
                g.flash = l;
            }
            return g;
        }

        // ================================================================ first-person arms

        /// One arm from Models/Arm.bytes: bones, then a skinned mesh. The file holds the right arm; the left is its mirror image.
        static void Arm(Transform parent, bool right, string asset)
        {
            using var r = new BinaryReader(File.OpenRead(AssetFactory.Root + "/Models/Arm.bytes"));
            if (new string(r.ReadChars(4)) != "SKN1") throw new Exception("Bad arm file");
            float side = right ? 1f : -1f;
            Vector3 V3() { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x * side, y, z); }
            var shoulder = new GameObject(right ? "Right" : "Left").transform;
            shoulder.SetParent(parent, false);
            shoulder.localPosition = new Vector3(0.19f * side, 0f, 0f);
            int count = r.ReadInt32();
            var bones = new Transform[count];
            var at = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                string name = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                at[i] = V3();
                int up = r.ReadInt32();
                bones[i] = new GameObject("Bip01 " + (right ? "R " : "L ") + name).transform;
                bones[i].SetParent(up < 0 ? shoulder : bones[up], false);
                bones[i].localPosition = up < 0 ? at[i] : at[i] - at[up];
            }
            int nv = r.ReadInt32(), ni = r.ReadInt32();
            Vector3[] v = new Vector3[nv], n = new Vector3[nv];
            var uv = new Vector2[nv];
            var w = new BoneWeight[nv];
            for (int i = 0; i < nv; i++) v[i] = V3();
            for (int i = 0; i < nv; i++) n[i] = V3();
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < nv; i++) { w[i].boneIndex0 = r.ReadInt32(); w[i].boneIndex1 = r.ReadInt32(); w[i].boneIndex2 = r.ReadInt32(); w[i].boneIndex3 = r.ReadInt32(); }
            for (int i = 0; i < nv; i++) { w[i].weight0 = r.ReadSingle(); w[i].weight1 = r.ReadSingle(); w[i].weight2 = r.ReadSingle(); w[i].weight3 = r.ReadSingle(); }
            var t = new int[ni];
            for (int i = 0; i < ni; i++) t[i] = r.ReadInt32();
            for (int i = 0; i < ni; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            }
            var mesh = new Mesh { name = right ? "Right arm" : "Left arm" };
            mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.boneWeights = w; mesh.triangles = t;
            mesh.bindposes = at.Select(p => Matrix4x4.Translate(-p)).ToArray();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            if (right) AssetDatabase.CreateAsset(mesh, asset); else AssetDatabase.AddObjectToAsset(mesh, asset);
            var skin = new GameObject(mesh.name).AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(shoulder, false);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.sharedMaterial = AssetFactory.Get("Player_arms");
            skin.shadowCastingMode = ShadowCastingMode.On;
            skin.updateWhenOffscreen = true;
        }

        public static PlayerArms Arms(Transform camera)
        {
            var root = new GameObject("Arms").transform;
            root.SetParent(camera, false);
            Transform model = new GameObject("Skeleton").transform;
            model.SetParent(root, false);
            string path = AssetFactory.Root + "/Generated/PlayerArms.asset";
            AssetDatabase.DeleteAsset(path);
            Arm(model, true, path);
            Arm(model, false, path);

            var arms = root.gameObject.AddComponent<PlayerArms>();
            arms.skeleton = model;
            arms.view = camera;
            foreach (var x in root.GetComponentsInChildren<Transform>()) x.gameObject.layer = Layers.FirstPerson;
            return arms;
        }
    }
}
