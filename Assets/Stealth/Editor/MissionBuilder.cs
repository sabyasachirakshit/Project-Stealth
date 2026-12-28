#pragma warning disable UAL0013
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Solid = ProjectStealth.EditorTools.AssetFactory.Solid;

namespace ProjectStealth.EditorTools
{
    /// Builds Mission 01. Runs once by itself when there is no scene yet, or from the Project Stealth menu.
    /// Afterwards the scene is yours to edit; rebuilding replaces it.
    [InitializeOnLoad]
    public static partial class MissionBuilder
    {
        const string Root = AssetFactory.Root;
        public const string ScenePath = Root + "/Scenes/Mission01.unity";
        public const string ReportDir = "Logs/StealthReport";
        const string TriedKey = "ProjectStealth.AutoBuildTried.3";
        const float MapWidth = 600f;
        /// The fence line of the base.
        const float West = -112f, East = 132f, South = -68f, North = 166f, NorthTower = 158f;
        /// Places where someone has dug under the fence.
        static readonly Vector2[] Holes = { new Vector2(-70f, North), new Vector2(East, 64f), new Vector2(60f, South), new Vector2(SX0, -226f), new Vector2(SX1, -269f) };
        static readonly Vector2 MapCentre = new Vector2(116f, -18f);

        static MissionBuilder()
        {
            if (!File.Exists(ScenePath) && !SessionState.GetBool(TriedKey, false)) EditorApplication.update += WaitThenBuild;
        }

        static double readyAt;

        static void WaitThenBuild()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) { readyAt = 0; return; }
            if (readyAt == 0) { readyAt = EditorApplication.timeSinceStartup + 2; return; }
            if (EditorApplication.timeSinceStartup < readyAt) return;
            EditorApplication.update -= WaitThenBuild;
            SessionState.SetBool(TriedKey, true);
            if (!File.Exists(ScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        [MenuItem("Project Stealth/Open Mission 01", priority = 0)]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Project Stealth/Rebuild Mission 01", priority = 20)]
        static void Rebuild()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Mission 01?",
                    "This replaces the Mission 01 scene and the guard prefabs. Any changes you made to them will be lost.", "Rebuild", "Cancel")) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
        }

        [MenuItem("Project Stealth/Rebuild without asking", priority = 21)]
        static void RebuildNow() { Build(); }

        // ================================================================ build

        static readonly StringBuilder report = new StringBuilder();
        static Transform level;
        static Light moonlight;
        static readonly List<Bounds> rooms = new List<Bounds>();
        static Terrain terrain;

        static void Step(string name, float progress, Action work)
        {
            EditorUtility.DisplayProgressBar("Building Mission 01", name, progress);
            var w = System.Diagnostics.Stopwatch.StartNew();
            work();
            report.AppendLine($"step  {name}  {w.ElapsedMilliseconds} ms");
        }

        static void Build()
        {
            report.Clear();
            Directory.CreateDirectory(ReportDir);
            try
            {
                foreach (var f in new[] { "Scenes", "Prefabs", "Materials", "Settings", "Generated" }) Directory.CreateDirectory(Root + "/" + f);
                AssetDatabase.Refresh();
                AssetFactory.ClearModels();
                Step("Project settings", 0.02f, () => { NameLayers(); Quality(); });
                Step("Materials and textures", 0.05f, AssetFactory.MakeMaterials);

                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Step("Soldiers", 0.2f, CharacterFactory.MakeGuards);
                level = new GameObject("Level").transform;
                Step("Sky and light", 0.35f, Atmosphere);
                Step("Mountains and ground", 0.4f, Ground);
                Step("Forest", 0.5f, Forest);
                Step("Fences and towers", 0.6f, Perimeter);
                Step("Buildings", 0.65f, Buildings);
                Step("Yard", 0.75f, Yard);
                Step("Lamps", 0.8f, Lamps);
                Step("Alarm towers and new buildings", 0.81f, Additions);
                Step("Second base", 0.813f, SouthBase);
                Step("Free windows", 0.815f, FreeWindows);
                Step("Helicopter", 0.82f, Extraction);
                Step("Cemetery", 0.825f, Cemetery);
                Step("Rain and puddles", 0.83f, Rain);
                Step("Marks, drips and leaves", 0.835f, Marks);
                Step("Mission", 0.84f, Systems);
                Step("Guards", 0.86f, Guards);
                Step("Player", 0.88f, Player);
                Step("Room reflections", 0.885f, Reflections);
                Step("Light layers", 0.89f, LightLayers);
                Step("Supplies on their tables", 0.8905f, SettleSupplies);
                Step("Small things", 0.891f, HideSmallThings);
                Step("Things that break", 0.8915f, Breakables);
                Step("Lamp shadows", 0.892f, () => new GameObject("Lamp shadows").AddComponent<LampShadows>().lamps = Object.FindObjectsByType<Light>().Where(l => l.type != LightType.Directional && l.shadows != LightShadows.None).ToArray());
                Step("Hiding places", 0.895f, Cover);
                Step("Map picture", 0.9f, MapPicture);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Could not save the scene");
                AddToBuildSettings();
                AssetDatabase.SaveAssets();
                Step("Checking", 0.95f, Validate);
                Step("Pictures", 0.97f, Screenshots);
                report.AppendLine("BUILD OK");
                Debug.Log("Project Stealth: Mission 01 is ready. Press Play.");
            }
            catch (Exception e)
            {
                report.AppendLine("BUILD FAILED\n" + e);
                Debug.LogException(e);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                File.WriteAllText(ReportDir + "/report.txt", DateTime.Now + "\n" + report);
            }
        }

        static void NameLayers()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = so.FindProperty("layers");
            void Set(int i, string n) { var p = layers.GetArrayElementAtIndex(i); if (string.IsNullOrEmpty(p.stringValue)) p.stringValue = n; }
            Set(Layers.Player, "Player"); Set(Layers.Guard, "Guard"); Set(Layers.SeeThrough, "See Through"); Set(Layers.Ragdoll, "Ragdoll"); Set(Layers.FirstPerson, "First Person");
            so.ApplyModifiedPropertiesWithoutUndo();

            for (int i = 0; i < 32; i++)
            {
                // Bodies only touch the world, fences and each other.
                Physics.IgnoreLayerCollision(Layers.Ragdoll, i, i != 0 && i != Layers.SeeThrough && i != Layers.Ragdoll);
                Physics.IgnoreLayerCollision(Layers.FirstPerson, i, true);
            }
            Physics.IgnoreLayerCollision(Layers.Guard, Layers.Guard, true);
            Physics.IgnoreLayerCollision(Layers.Guard, 0, true);
            Physics.IgnoreLayerCollision(Layers.Guard, Layers.SeeThrough, true);
        }

        /// Unity's GPU Resident Drawer was tried here: fewer triangles, but 47 instead of 55 frames a second in the yard, because the graphics card is the limit and lamps with shadows cost the most.
        const bool GpuDrawer = false;

        static void Quality()
        {
            foreach (var rp in new[] { GraphicsSettings.defaultRenderPipeline, QualitySettings.renderPipeline })
            {
                if (!rp) continue;
                var so = new SerializedObject(rp);
                void F(string n, float v) { var p = so.FindProperty(n); if (p != null) { if (p.propertyType == SerializedPropertyType.Float) p.floatValue = v; else p.intValue = (int)v; } }
                F("m_ShadowDistance", 95f);
                F("m_AdditionalLightsShadowmapResolution", 4096);
                F("m_MainLightShadowmapResolution", 4096);
                F("m_AdditionalLightsShadowResolutionTierLow", 256);
                F("m_AdditionalLightsShadowResolutionTierMedium", 512);
                F("m_AdditionalLightsShadowResolutionTierHigh", 512);
                so.ApplyModifiedPropertiesWithoutUndo();
                Renderers(rp as UniversalRenderPipelineAsset);
            }
            QualitySettings.lodBias = 1.6f;
        }

        /// Fog and reflections on the main renderer, a bare one for mirrors, and a slightly smaller picture sharpened back up (FSR).
        static void Renderers(UniversalRenderPipelineAsset asset)
        {
            if (!asset) return;
            asset.renderScale = 0.8f;
            asset.upscalingFilter = UpscalingFilterSelection.FSR;
            // Unity draws and hides objects on the graphics card itself: far fewer draw calls, nothing to bake.
            var drawer = new SerializedObject(asset);
            void Set(string n, int v) { var p = drawer.FindProperty(n); if (p == null) report.AppendLine("WARN no " + n); else if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v > 0; else p.intValue = v; }
            Set("m_GPUResidentDrawerMode", GpuDrawer ? 1 : 0);
            Set("m_GPUResidentDrawerEnableOcclusionCullingInCameras", GpuDrawer ? 1 : 0);
            drawer.ApplyModifiedPropertiesWithoutUndo();
            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var keep = graphics.FindProperty("m_BrgStripping");
            if (keep != null) { keep.intValue = GpuDrawer ? 2 : 0; graphics.ApplyModifiedPropertiesWithoutUndo(); }
            var so = new SerializedObject(asset);
            var list = so.FindProperty("m_RendererDataList");
            var main = list.GetArrayElementAtIndex(0).objectReferenceValue as ScriptableRendererData;
            if (!main) return;
            Feature<ScreenSpaceReflectionRendererFeature>(main, "Screen Space Reflection");
            var fog = Feature<VolumetricFogFeature>(main, "Volumetric fog");
            fog.shader = Shader.Find("Hidden/Stealth/VolumetricFog");
            fog.shrink = 3; fog.density = 0.018f; fog.groundHeight = 1.5f; fog.falloff = 9f; fog.reach = 85f;
            fog.moon = 0.22f; fog.lamps = 0.30f; fog.sky = 0.42f; fog.indoors = 0.22f;
            EditorUtility.SetDirty(fog);

            string path = Root + "/Settings/Mirror_Renderer.asset";
            var plain = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            if (!plain)
            {
                AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(main), path);
                plain = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                foreach (var f in AssetDatabase.LoadAllAssetsAtPath(path)) if (f is ScriptableRendererFeature) Object.DestroyImmediate(f, true);
                var ps = new SerializedObject(plain);
                ps.FindProperty("m_RendererFeatures").ClearArray();
                ps.FindProperty("m_RendererFeatureMap").ClearArray();
                ps.ApplyModifiedPropertiesWithoutUndo();
            }
            var glow = Feature<VolumetricFogFeature>(plain, "Mirror fog");
            glow.shader = fog.shader;
            glow.shrink = 3; glow.density = fog.density; glow.groundHeight = fog.groundHeight; glow.falloff = fog.falloff; glow.reach = 60f;
            glow.moon = fog.moon; glow.lamps = fog.lamps; glow.sky = fog.sky; glow.indoors = fog.indoors;
            EditorUtility.SetDirty(glow);
            if (list.arraySize < 2) list.arraySize = 2;
            list.GetArrayElementAtIndex(1).objectReferenceValue = plain;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        static T Feature<T>(ScriptableRendererData data, string name) where T : ScriptableRendererFeature
        {
            foreach (var f in data.rendererFeatures) if (f is T found) return found;
            var made = ScriptableObject.CreateInstance<T>();
            made.name = name;
            AssetDatabase.AddObjectToAsset(made, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(made, out string _, out long id);
            var so = new SerializedObject(data);
            SerializedProperty list = so.FindProperty("m_RendererFeatures"), map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = made;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return made;
        }

        static void AddToBuildSettings()
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ================================================================ helpers

        static Transform Group(string name, Vector3 pos, Transform parent = null, float yaw = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent ? parent : level, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        /// A box whose texture keeps its real-world scale. Position is local to the parent.
        static Transform AssetPrimitive(PrimitiveType type, string name, Vector3 pos, Vector3 scale, string mat, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = AssetFactory.Get(mat);
            return go.transform;
        }

        static GameObject Box(string name, Vector3 center, Vector3 size, string mat, Transform parent = null, bool collide = true, int layer = 0, float yaw = 0f, bool metal = false)
        {
            if (name.EndsWith(" floor") || name == "Rug") collide = true; // blood and marks must lie on it, not inside it
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent ? parent : level, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetFactory.Get(mat);
            if (collide)
            {
                var c = go.AddComponent<BoxCollider>();
                c.size = size;
                if (metal) c.sharedMaterial = AssetFactory.MetalPhysics;
            }
            return go;
        }

        static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        static Mesh BoxMesh(Vector3 s)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (Vector3 d in Normals)
            {
                Vector3 up = Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up;
                Vector3 right = Vector3.Cross(up, d);
                float w = Mathf.Abs(Vector3.Dot(right, s)), h = Mathf.Abs(Vector3.Dot(up, s)), depth = Mathf.Abs(Vector3.Dot(d, s));
                int b = v.Count;
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 1 || i == 2 ? 0.5f : -0.5f, y = i >= 2 ? 0.5f : -0.5f;
                    v.Add(d * (depth * 0.5f) + right * (x * w) + up * (y * h));
                    n.Add(d);
                    uv.Add(new Vector2((x + 0.5f) * w, (y + 0.5f) * h));
                }
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var m = new Mesh { name = "Box" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static Light Lamp(string name, Transform parent, Vector3 pos, Vector3 euler, Color color, float intensity, float range, float angle, bool shadows = false)
        {
            var t = Group(name, pos, parent);
            t.localRotation = Quaternion.Euler(euler);
            var l = t.gameObject.AddComponent<Light>();
            l.type = angle > 0f ? LightType.Spot : LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            if (angle > 0f) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.5f; }
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        static void Reveal(GameObject go, Light l, Renderer bulb, float strength, bool outdoor = false)
        {
            var s = go.AddComponent<StealthLight>();
            s.outdoor = outdoor;
            s.source = l;
            s.bulb = bulb;
            s.offMaterial = AssetFactory.Get("BulbOff");
            s.strength = strength;
        }

        static AudioSource Loop(Transform at, string clip, float volume, float range)
        {
            var s = at.gameObject.AddComponent<AudioSource>();
            s.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Resources/Sounds/" + clip + ".wav");
            s.loop = true;
            s.playOnAwake = true;
            s.volume = volume;
            s.spatialBlend = range > 0f ? 1f : 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            if (range > 0f) s.maxDistance = range;
            s.dopplerLevel = 0f;
            return s;
        }

        static float Y(float x, float z) => terrain ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;
        static Vector3 On(float x, float z, float up = 0f) => new Vector3(x, Y(x, z) + up, z);

        // ================================================================ environment

        static void Atmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.40f, 0.46f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.31f, 0.35f, 0.42f);
            RenderSettings.ambientGroundColor = new Color(0.21f, 0.215f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0030f;
            RenderSettings.fogColor = new Color(0.075f, 0.098f, 0.135f);
            Material Box3(string n) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Skyboxes/" + n + ".mat");
            var sky = Box3("SkyNight");
            if (sky && Box3("SkyDay") && Box3("SkySunset"))
            {
                string path = Root + "/Materials/Sky.mat";
                AssetDatabase.DeleteAsset(path);
                var all = new Material(Shader.Find("Stealth/Sky"));
                all.SetTexture("_Night", sky.GetTexture("_Tex")); all.SetTexture("_Dusk", Box3("SkySunset").GetTexture("_Tex")); all.SetTexture("_Day", Box3("SkyDay").GetTexture("_Tex"));
                AssetDatabase.CreateAsset(all, path);
                RenderSettings.skybox = all;
            }
            else if (sky)
            {
                string path = Root + "/Materials/ColdSky.mat";
                AssetDatabase.DeleteAsset(path);
                var cold = new Material(sky);
                cold.SetColor("_Tint", new Color(0.40f, 0.52f, 0.50f, 0.5f));
                cold.SetFloat("_Exposure", 0.5f); // rain clouds: hardly any stars
                AssetDatabase.CreateAsset(cold, path);
                RenderSettings.skybox = cold;
            }
            RenderSettings.reflectionIntensity = 0.7f;

            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.80f, 0.88f, 1f);
            moon.intensity = 0.95f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.88f;
            moon.transform.rotation = Quaternion.Euler(38f, -48f, 0f);
            RenderSettings.sun = moon;
            moon.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
            moonlight = moon;

            string p = Root + "/Settings/NightLook.asset";
            AssetDatabase.DeleteAsset(p);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, p);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.05f); bloom.intensity.Override(0.55f); bloom.scatter.Override(0.62f);
            bloom.clamp.Override(24f); // one broken or far too bright pixel must never grow into a white ball
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var grade = profile.Add<ColorAdjustments>();
            grade.postExposure.Override(0.8f); grade.contrast.Override(6f); grade.saturation.Override(-12f);
            profile.Add<Vignette>().intensity.Override(0.24f);
            var ao = profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>();
            ao.SetAllOverridesTo(true);
            ao.mode = ScreenSpaceAmbientOcclusionMode.GTAO;
            ao.quality = ScreenSpaceAmbientOcclusionQuality.Medium;
            ao.intensity = 1.15f;
            ao.radius = 0.9f;
            ao.directLightingStrength = 0.30f;
            var ssr = profile.Add<ScreenSpaceReflectionVolumeSettings>();
            ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            ssr.resolution.Override(ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            ssr.reflectionStrength.Override(1f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            var volume = new GameObject("Night look").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            var day = new GameObject("Day cycle").AddComponent<DayCycle>();
            day.sun = moon;
            day.look = volume;
        }

        const int HeightRes = 1025, SplatRes = 1024;
        const float TerrainSize = 1200f, TerrainHeight = 240f, TerrainBase = 6f;

        static void Ground()
        {
            string path = Root + "/Generated/Terrain.asset";
            AssetDatabase.DeleteAsset(path);
            var d = new TerrainData { heightmapResolution = HeightRes, alphamapResolution = SplatRes, baseMapResolution = 1024 };
            d.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            AssetDatabase.CreateAsset(d, path);

            byte[] h = File.ReadAllBytes(Root + "/Models/Height.bytes");
            var heights = new float[HeightRes, HeightRes];
            for (int z = 0; z < HeightRes; z++)
                for (int x = 0; x < HeightRes; x++)
                    heights[z, x] = BitConverter.ToUInt16(h, (z * HeightRes + x) * 2) / 65535f;
            // Level ground for the whole base and the helipad, easing into the hills, with dips under the fence.
            for (int z = 0; z < HeightRes; z++)
                for (int x = 0; x < HeightRes; x++)
                {
                    float wx = (x / (HeightRes - 1f) - 0.5f) * TerrainSize, wz = (z / (HeightRes - 1f) - 0.5f) * TerrainSize;
                    float t = Mathf.Min(Mathf.SmoothStep(0f, 1f, (OutsideBase(wx, wz) - 4f) / 44f), Mathf.SmoothStep(0f, 1f, (OutsideRoad(wx, wz) - 1f) / 20f));
                    float y = Mathf.Lerp(TerrainBase, heights[z, x] * TerrainHeight, t);
                    foreach (var o in Holes) y -= 0.62f * Mathf.SmoothStep(1f, 0f, (new Vector2(wx - o.x, wz - o.y).magnitude - 1.35f) / 1.9f);
                    heights[z, x] = y / TerrainHeight;
                }
            d.SetHeights(0, 0, heights);

            TerrainLayer Layer(string name, string tex, float tile, Color tint, float smooth, float bump)
            {
                string lp = Root + "/Generated/Layer " + name + ".terrainlayer";
                AssetDatabase.DeleteAsset(lp);
                var l = new TerrainLayer { diffuseTexture = AssetFactory.Tex(tex), normalMapTexture = AssetFactory.Tex(tex + "_N", true), tileSize = Vector2.one * tile, smoothness = smooth, metallic = 0f, normalScale = bump };
                l.diffuseRemapMin = Vector4.zero;
                l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
                AssetDatabase.CreateAsset(l, lp);
                return l;
            }
            d.terrainLayers = new[]
            {
                Layer("Grass", "T_Grass", 3.2f, new Color(0.60f, 0.66f, 0.52f), 0.22f, 0.8f),
                Layer("Forest floor", "T_Forest", 3.6f, new Color(0.86f, 0.83f, 0.77f), 0.20f, 1f),
                Layer("Dirt", "T_Dirt", 3.4f, new Color(0.60f, 0.58f, 0.55f), 0.44f, 1f),
                Layer("Rock", "T_Rock", 22f, new Color(0.72f, 0.73f, 0.77f), 0.36f, 1.5f),
                Layer("Snow", "T_Snow", 14f, new Color(0.74f, 0.78f, 0.84f), 0.25f, 0.7f),
            };
            byte[] s = File.ReadAllBytes(Root + "/Models/Splat.bytes");
            var maps = new float[SplatRes, SplatRes, 5];
            for (int z = 0; z < SplatRes; z++)
                for (int x = 0; x < SplatRes; x++)
                {
                    int i = (z * SplatRes + x) * 5;
                    float sum = 0f;
                    for (int k = 0; k < 5; k++) sum += s[i + k];
                    for (int k = 0; k < 5; k++) maps[z, x, k] = s[i + k] / Mathf.Max(1f, sum);
                    // The new part of the base: worn grass and dirt instead of forest floor.
                    float wx = ((x + 0.5f) / SplatRes - 0.5f) * TerrainSize, wz = ((z + 0.5f) / SplatRes - 0.5f) * TerrainSize;
                    if (Mathf.Abs(wx) < 84f && Mathf.Abs(wz) < 66f) continue;
                    float edge = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, OutsideBase(wx, wz) / 14f), 1f - Mathf.SmoothStep(0f, 1f, OutsideRoad(wx, wz) / 5f));
                    if (edge <= 0f) continue;
                    float n = Mathf.PerlinNoise(wx * 0.055f + 40f, wz * 0.055f + 70f) * 0.62f + Mathf.PerlinNoise(wx * 0.19f + 9f, wz * 0.19f + 5f) * 0.38f;
                    float dirt = Mathf.SmoothStep(0f, 0.85f, (n - 0.46f) / 0.2f);
                    foreach (var o in Holes) dirt = Mathf.Max(dirt, 1f - Mathf.Clamp01((new Vector2(wx - o.x, wz - o.y).magnitude - 1.6f) / 2.2f));
                    for (int k = 0; k < 5; k++) maps[z, x, k] = Mathf.Lerp(maps[z, x, k], k == 0 ? 1f - dirt : k == 2 ? dirt : 0f, edge);
                }
            d.SetAlphamaps(0, 0, maps);

            GameObject go = Terrain.CreateTerrainGameObject(d);
            go.name = "Terrain";
            go.transform.SetParent(level, false);
            go.transform.position = new Vector3(-TerrainSize / 2f, -TerrainBase, -TerrainSize / 2f);
            terrain = go.GetComponent<Terrain>();
            terrain.materialTemplate = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { name = "Terrain" };
            AssetDatabase.AddObjectToAsset(terrain.materialTemplate, d);
            terrain.heightmapPixelError = 4f;
            terrain.basemapDistance = 260f;
            terrain.drawInstanced = true;
            terrain.shadowCastingMode = ShadowCastingMode.On;

            Box("South road", new Vector3(0f, 0.02f, -159f), new Vector3(7f, 0.03f, 182f), "Asphalt");
            Box("South yard road", new Vector3(3f, 0.021f, -250f), new Vector3(84f, 0.03f, 7f), "Asphalt");
            Box("Command post apron", new Vector3(-11f, 0.018f, -228.5f), new Vector3(16f, 0.03f, 6f), "Asphalt"); Box("Radar apron", new Vector3(12.2f, 0.018f, -228.5f), new Vector3(17.5f, 0.03f, 6f), "Asphalt");
            Box("Gate road", new Vector3(0f, 0.022f, -36f), new Vector3(8f, 0.03f, 64f), "Asphalt");
            Box("Main road", new Vector3(50f, 0.02f, 0f), new Vector3(224f, 0.03f, 8f), "Asphalt");
            Box("North road", new Vector3(-3f, 0.021f, 72f), new Vector3(190f, 0.03f, 7f), "Asphalt");
            Box("East road", new Vector3(92f, 0.019f, 38f), new Vector3(7f, 0.03f, 74f), "Asphalt");
            Box("West road", new Vector3(-86f, 0.019f, 34f), new Vector3(6f, 0.03f, 76f), "Asphalt");
            Box("Link road", new Vector3(-73f, 0.018f, 0f), new Vector3(26f, 0.03f, 6f), "Asphalt");
            Box("Guard house apron", new Vector3(-15.5f, 0.018f, 80.5f), new Vector3(9f, 0.03f, 11f), "Asphalt");
            Box("Hard standing", new Vector3(46f, 0.018f, -16f), new Vector3(44f, 0.03f, 14f), "Asphalt");
            for (int i = 0; i < 42; i++) Box("Road line", new Vector3(0f, 0.04f, -242.4f + i * 4.2f), new Vector3(0.14f, 0.012f, 2f), "PaintWhite", null, false);

            Edges();
        }

        /// Metres outside the fence or the helipad; below zero inside.
        static float OutsideBase(float x, float z)
        {
            float Rect(float x0, float x1, float z0, float z1)
            {
                float dx = Mathf.Max(x0 - x, x - x1), dz = Mathf.Max(z0 - z, z - z1);
                return dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz);
            }
            return Mathf.Min(Mathf.Min(Rect(West, East, South, North), Rect(East - 4f, 190f, -15f, 15f)), Mathf.Min(OutsideWilds(x, z), OutsideSouth(x, z)));
        }

        static bool Clear(float x, float z, float margin)
        {
            if (x > West - margin && x < East + margin && z > South - margin && z < North + margin) return false; // base
            if (Mathf.Abs(x) < 7f + margin * 0.5f && z < -60f) return false;                        // south road
            if (x > East - 6f && x < 196f && Mathf.Abs(z) < 19f) return false;                            // helicopter
            if (Mathf.Abs(x) < 24f && Mathf.Abs(z + 132f) < 17f) return false;                      // checkpoint
            if (new Vector2(x + 74f, z + 124f).magnitude < 6f) return false;                        // player start
            if (OutsideWilds(x, z) < 1.5f + margin * 0.12f) return false;                           // trail, cemetery
            return true;
        }

        static GameObject MakeTree(string name)
        {
            var root = new GameObject(name);
            var lods = new LOD[3];
            for (int i = 0; i < 3; i++)
            {
                var t = AssetFactory.Spawn("Trees", root.transform, Vector3.zero, 0f, Solid.None, false, null, name + "_LOD" + i);
                t.name = "LOD" + i;
                var r = t.GetComponentsInChildren<Renderer>();
                if (i == 2) foreach (var x in r) x.shadowCastingMode = ShadowCastingMode.Off;
                lods[i] = new LOD(i == 0 ? 0.42f : i == 1 ? 0.17f : 0.012f, r);
            }
            var g = root.AddComponent<LODGroup>();
            g.SetLODs(lods);
            g.RecalculateBounds();
            bool sapling = name.StartsWith("Sapling");
            var c = root.AddComponent<CapsuleCollider>();
            c.radius = sapling ? 0.12f : 0.26f;
            c.height = sapling ? 2.4f : 7f;
            c.center = Vector3.up * c.height * 0.5f;
            var p = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return p;
        }

        static void Forest()
        {
            var rng = new System.Random(11);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            string[] names = { "SpruceA", "SpruceB", "SpruceC", "PineA", "PineB", "PineC", "SaplingA", "SaplingB" };
            var prefabs = names.Select(MakeTree).ToArray();
            Transform forest = Group("Forest", Vector3.zero);
            TerrainData d = terrain.terrainData;
            var used = new List<Vector2>();
            int placed = 0;
            for (int i = 0; i < 12000 && placed < 800; i++)
            {
                float x = R(-215f, 235f), z = R(-250f, 215f);
                if (!Clear(x, z, 11f)) continue;
                float dist = OutsideBase(x, z);
                float clump = Mathf.PerlinNoise(x * 0.028f + 10f, z * 0.028f + 30f);
                if (clump < 0.36f + (dist < 26f ? 0.12f : 0f)) continue;
                if (d.GetSteepness((x + TerrainSize / 2f) / TerrainSize, (z + TerrainSize / 2f) / TerrainSize) > 33f) continue;
                var p2 = new Vector2(x, z);
                int kind = rng.NextDouble() < 0.24 ? rng.Next(6, 8) : clump > 0.58f ? rng.Next(0, 3) : rng.Next(0, 6);
                float gap = kind >= 6 ? 2.2f : 4.1f;
                if (used.Any(u => (u - p2).sqrMagnitude < gap * gap)) continue;
                used.Add(p2);
                if (OutsideSouth(x, z) < 11f || Mathf.Abs(x) < 13f && z > SZ0 && z < -60f) { for (int k = 0; k < 4; k++) R(0f, 1f); placed++; continue; } // the second base stands here: same dice, no tree
                var t = ((GameObject)PrefabUtility.InstantiatePrefab(prefabs[kind], forest)).transform;
                t.SetPositionAndRotation(On(x, z, -0.08f), Quaternion.Euler(R(-2f, 2f), R(0f, 360f), R(-2f, 2f)));
                t.localScale = Vector3.one * R(0.82f, 1.22f);
                placed++;
            }

            report.AppendLine("jungle trees: " + Jungle(rng, prefabs, forest, used));
            SouthForest(new System.Random(23), prefabs, forest, used);

            // Far hillsides: thousands of flat trees merged into a few meshes.
            var src = names.Take(6).Select(n => AssetFactory.Model("Trees").First(p => p.name == n + "_LOD2").mesh).ToArray();
            string holder = Root + "/Generated/FarForest.asset";
            AssetDatabase.DeleteAsset(holder);
            Transform far = Group("Far forest", Vector3.zero);
            bool first = true;
            for (int chunk = 0; chunk < 12; chunk++)
            {
                var parts = new List<CombineInstance>();
                float a0 = chunk * 30f;
                for (int i = 0; i < 4200 && parts.Count < 520; i++)
                {
                    float a = (a0 + R(0f, 30f)) * Mathf.Deg2Rad, r = R(205f, 540f);
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    if (x > -215f && x < 235f && z > -250f && z < 215f || OutsideWilds(x, z) < 40f) continue;
                    if (Mathf.PerlinNoise(x * 0.012f + 50f, z * 0.012f + 20f) < 0.36f) continue;
                    float y = Y(x, z);
                    if (y > 82f + R(-14f, 14f)) continue;
                    if (d.GetSteepness((x + 600f) / 1200f, (z + 600f) / 1200f) > 36f) continue;
                    parts.Add(new CombineInstance { mesh = src[rng.Next(src.Length)], transform = Matrix4x4.TRS(new Vector3(x, y - 0.6f, z), Quaternion.Euler(0f, R(0f, 180f), 0f), Vector3.one * R(0.8f, 1.35f)) });
                }
                parts.RemoveAll(q => { Vector4 at = q.transform.GetColumn(3); return at.x > -195f && at.x < 232f && at.z > -328f && at.z < 215f; }); // real trees stand there
                if (parts.Count == 0) continue;
                var m = new Mesh { name = "Far trees " + chunk };
                m.CombineMeshes(parts.ToArray(), true, true);
                if (first) AssetDatabase.CreateAsset(m, holder); else AssetDatabase.AddObjectToAsset(m, holder);
                first = false;
                var go = Group("Far trees", Vector3.zero, far).gameObject;
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AssetFactory.Get("TreeFar");
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // Rocks, logs, stumps
            Transform rocks = Group("Rocks and logs", Vector3.zero);
            string[] small = { "RockA", "RockB", "StoneA", "StoneB" }, big = { "BoulderA", "BoulderB" };
            for (int i = 0; i < 420; i++)
            {
                float x = R(-172f, 218f), z = R(-184f, 196f);
                bool large = i % 5 == 0;
                if (!Clear(x, z, large ? 9f : 3f)) continue;
                Rock(rocks, large ? big[rng.Next(2)] : small[rng.Next(4)], x, z, R(0f, 360f), large ? R(0.7f, 1.5f) : R(0.6f, 1.7f));
            }
            for (int i = 0; i < 46; i++)
            {
                float x = R(-165f, 210f), z = R(-175f, 185f);
                if (!Clear(x, z, 9f)) continue;
                Rock(rocks, i % 2 == 0 ? "Log" : "Stump", x, z, R(0f, 360f), R(0.8f, 1.2f));
            }
            WildRocks(rng, rocks);
            // Cover on the way in, and old ruins to scout from.
            foreach (var p in new[] { new Vector2(-66, -112), new Vector2(-84, -104), new Vector2(-102, -92), new Vector2(-122, -76), new Vector2(-127, -52), new Vector2(-123, -28), new Vector2(-128, -4), new Vector2(-122, 12) })
                Rock(rocks, big[rng.Next(2)], p.x, p.y, R(0f, 360f), R(0.8f, 1.15f));
            foreach (var (n, x, z, yaw) in new[] { ("RuinB", -148f, -58f, 40f), ("RuinC", 158f, 66f, 200f) })
            {
                var t = Nature(n, rocks, On(x, z, -1.6f), yaw, 1f, Solid.Mesh);
                t.name = "Ruins";
            }
        }

        static Transform Nature(string piece, Transform parent, Vector3 pos, float yaw, float scale, Solid solid) =>
            AssetFactory.Spawn("Nature", parent, pos, yaw, solid, false, null, piece, scale);

        static void Rock(Transform parent, string piece, float x, float z, float yaw, float scale)
        {
            bool tiny = piece.StartsWith("Stone");
            var t = Nature(piece, parent, On(x, z, piece == "Log" ? 0.05f : -0.12f * scale), yaw, scale, tiny ? Solid.None : Solid.Mesh);
            t.name = piece;
            Vector3 n = terrain.terrainData.GetInterpolatedNormal((x + 600f) / 1200f, (z + 600f) / 1200f);
            t.rotation = Quaternion.FromToRotation(Vector3.up, n) * t.rotation;
        }

        // ================================================================ base

        static void Perimeter()
        {
            Transform f = Group("Perimeter", Vector3.zero);
            Vector3 V(float x, float z) => new Vector3(x, 0f, z);
            // Razor wire = no way over. Plain fence = climb it. Some places have a hole underneath.
            FenceLine(f, V(West, South), V(-84f, South), true);
            FenceLine(f, V(-84f, South), V(-56f, South), false);
            FenceLine(f, V(-56f, South), V(-5f, South), true);
            FenceLine(f, V(5f, South), V(East, South), true, Holes[2].x - 5f);
            FenceLine(f, V(West, North), V(0f, North), true, Holes[0].x - West);
            FenceLine(f, V(0f, North), V(44f, North), false);
            FenceLine(f, V(44f, North), V(East, North), true);
            FenceLine(f, V(West, South), V(West, -46f), true);
            FenceLine(f, V(West, -46f), V(West, -16f), false);
            FenceLine(f, V(West, -16f), V(West, 20f), true);
            FenceLine(f, V(West, 22.4f), V(West, North), true); // cut open between 20 and 22.4
            FenceLine(f, V(East, South), V(East, -52f), true);
            FenceLine(f, V(East, -52f), V(East, -24f), false);
            FenceLine(f, V(East, -24f), V(East, -5f), true);
            FenceLine(f, V(East, 5f), V(East, North), true, Holes[1].y - 5f);
            // around the missile
            FenceLine(f, V(59f, 86f), V(69f, 86f), false); FenceLine(f, V(75f, 86f), V(85f, 86f), false);
            FenceLine(f, V(59f, 114f), V(85f, 114f), false); FenceLine(f, V(59f, 86f), V(59f, 114f), false); FenceLine(f, V(85f, 86f), V(85f, 114f), false);

            var flap = Box("Cut fence flap", new Vector3(West - 0.7f, 0.62f, 22.9f), new Vector3(0.03f, 1.25f, 1.7f), "Fence", f, false);
            flap.transform.localRotation = Quaternion.Euler(0f, 50f, 18f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Gate post", new Vector3(s * 5.4f, 1.9f, South), new Vector3(0.9f, 3.8f, 0.9f), "Concrete", f);
                Box("Gate post", new Vector3(East, 1.9f, s * 5.4f), new Vector3(0.9f, 3.8f, 0.9f), "Concrete", f);
                AssetFactory.Spawn("Barrier", f, new Vector3(s * 6.5f, 0f, South - 7f), s * 12f, Solid.Mesh);
                AssetFactory.Spawn("Barrier", f, new Vector3(s * 3.4f, 0f, South - 14f), 0f, Solid.Mesh);
            }
            // Road barrier: a motor box at the kerb, the arm hinged on it and raised, a weight on the short end, a rest on the other side.
            Transform gate = Group("Road barrier", new Vector3(-4.35f, 0f, South - 1.4f), f);
            Box("Base", new Vector3(0f, 0.06f, 0f), new Vector3(0.62f, 0.12f, 0.62f), "Concrete", gate);
            Box("Motor box", new Vector3(0f, 0.62f, 0f), new Vector3(0.36f, 1.0f, 0.42f), "PaintYellow", gate);
            Box("Lid", new Vector3(0f, 1.14f, 0f), new Vector3(0.42f, 0.05f, 0.48f), "PaintDark", gate);
            var axle = AssetPrimitive(PrimitiveType.Cylinder, "Axle", new Vector3(0f, 0.98f, -0.27f), new Vector3(0.16f, 0.09f, 0.16f), "Steel", gate);
            axle.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Transform arm = Group("Arm", new Vector3(0f, 0.98f, -0.34f), gate);
            arm.localRotation = Quaternion.Euler(0f, 0f, 66f);
            for (int i = 0; i < 10; i++) Box("Stripe", new Vector3(0.35f + i * 0.74f, 0f, 0f), new Vector3(0.74f, 0.13f, 0.06f), i % 2 == 0 ? "PaintRed" : "PaintWhite", arm, true, 0, 0f, true);
            Box("Clamp", new Vector3(0f, 0f, 0.03f), new Vector3(0.34f, 0.2f, 0.1f), "Steel", arm, false);
            Box("Counterweight", new Vector3(-0.55f, 0f, 0f), new Vector3(0.6f, 0.3f, 0.16f), "PaintDark", arm);
            Box("Tip lamp", new Vector3(7.42f, 0.09f, 0f), new Vector3(0.07f, 0.07f, 0.07f), "GlowRed", arm, false);
            Transform rest = Group("Arm rest", new Vector3(3.6f, 0f, South - 1.74f), f);
            Box("Post", new Vector3(0f, 0.45f, 0f), new Vector3(0.1f, 0.9f, 0.1f), "PaintDark", rest);
            foreach (float s in new[] { -1f, 1f }) Box("Fork", new Vector3(0f, 0.98f, s * 0.07f), new Vector3(0.1f, 0.18f, 0.03f), "PaintDark", rest, false);

            towers.Clear();
            SouthFence(f);
            Tower(new Vector3(-104f, 0f, -60f), 225f);
            Tower(new Vector3(124f, 0f, NorthTower), 45f);
            Tower(new Vector3(-104f, 0f, NorthTower), 315f);
            Tower(new Vector3(124f, 0f, -60f), 135f);
            Tower(new Vector3(16f, 0f, 84f), 180f, false);
        }

        static void FenceLine(Transform parent, Vector3 a, Vector3 b, bool razor, params float[] holes)
        {
            Vector3 d = (b - a).normalized;
            float at = 0f;
            foreach (float h in holes)
            {
                FenceRun(parent, a + d * at, a + d * (h - 1f), razor);
                FenceRun(parent, a + d * (h - 1f), a + d * (h + 1f), razor, 0.82f);
                at = h + 1f;
            }
            FenceRun(parent, a + d * at, b, razor);
        }

        /// As high as the buildings.
        const float FenceHigh = 4.4f;

        /// gap: how far the mesh hangs above the ground (a hole to crawl through).
        static void FenceRun(Transform parent, Vector3 a, Vector3 b, bool razor, float gap = 0f)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            bool alongX = Mathf.Abs(d.x) > Mathf.Abs(d.z);
            Vector3 mid = (a + b) * 0.5f;
            Vector3 S(float y, float thick) => alongX ? new Vector3(len, y, thick) : new Vector3(thick, y, len);
            var mesh = Box("Fence", mid + Vector3.up * (gap + FenceHigh) * 0.5f, S(FenceHigh - gap, 0.025f), "Fence", parent, true, Layers.SeeThrough, 0f, true);
            var climb = mesh.AddComponent<ClimbFence>();
            climb.razor = razor;
            climb.foot = 0f;
            climb.height = FenceHigh;
            if (gap <= 0f) Box("Kerb", mid + Vector3.up * 0.08f, S(0.16f, 0.22f), "Concrete", parent, false);
            else
                foreach (float s in new[] { -1f, 1f })
                {
                    // torn mesh bent up at both sides of the hole
                    var bent = Box("Torn mesh", mid + (alongX ? Vector3.right : Vector3.forward) * (s * 0.86f) + Vector3.up * 0.52f, alongX ? new Vector3(0.5f, 0.5f, 0.02f) : new Vector3(0.02f, 0.5f, 0.5f), "Fence", parent, false);
                    bent.transform.localRotation = alongX ? Quaternion.Euler(38f, 0f, s * 14f) : Quaternion.Euler(s * 14f, 0f, 38f);
                }
            if (razor)
            {
                for (int k = 0; k < 2; k++) Box("Barbed wire", mid + Vector3.up * (FenceHigh + 0.08f + k * 0.30f), S(0.018f, 0.018f), "Steel", parent, false);
                var coil = new GameObject("Razor wire");
                coil.transform.SetParent(parent, false);
                coil.transform.localPosition = a + Vector3.up * (FenceHigh + 0.24f);
                coil.transform.localRotation = Quaternion.LookRotation(d.normalized);
                coil.AddComponent<MeshFilter>().sharedMesh = Coil(len);
                var r = coil.AddComponent<MeshRenderer>();
                r.sharedMaterial = AssetFactory.Get("Steel");
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            else Box("Top rail", mid + Vector3.up * (FenceHigh + 0.02f), S(0.06f, 0.06f), "PaintGrey", parent, false);
            Box("Middle rail", mid + Vector3.up * (FenceHigh * 0.55f), S(0.05f, 0.05f), "PaintGrey", parent, false);
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / 4.5f));
            for (int i = 0; i <= posts; i++)
                Box("Post", Vector3.Lerp(a, b, i / (float)posts) + Vector3.up * (razor ? FenceHigh * 0.5f + 0.25f : FenceHigh * 0.5f + 0.03f), new Vector3(0.08f, razor ? FenceHigh + 0.5f : FenceHigh + 0.06f, 0.08f), "PaintGrey", parent, false);
        }

        /// A spiral of flat wire along +Z.
        static Mesh Coil(float length)
        {
            const float radius = 0.22f, turns = 2f;
            const int perTurn = 9;
            int n = Mathf.CeilToInt(length * turns * perTurn);
            var v = new List<Vector3>(); var nm = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / perTurn, z = length * i / n;
                Vector3 o = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int s = 0; s < 2; s++)
                {
                    v.Add(o * radius + Vector3.forward * (z - 0.013f)); v.Add(o * radius + Vector3.forward * (z + 0.013f));
                    nm.Add(s == 0 ? o : -o); nm.Add(s == 0 ? o : -o);
                    uv.Add(new Vector2(z, 0f)); uv.Add(new Vector2(z, 0.03f));
                }
                if (i == n) break;
                int b = i * 4;
                tris.AddRange(new[] { b, b + 1, b + 4, b + 1, b + 5, b + 4, b + 2, b + 6, b + 3, b + 3, b + 6, b + 7 });
            }
            var m = new Mesh { name = "Razor wire" };
            m.SetVertices(v); m.SetNormals(nm); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static readonly List<Ladder> towers = new List<Ladder>();

        static void Tower(Vector3 pos, float yaw, bool searchlight = true)
        {
            Transform t = AssetFactory.Spawn("Watchtower", level, pos, yaw, Solid.Mesh);
            var ladder = Group("Ladder", Vector3.zero, t).gameObject.AddComponent<Ladder>();
            ladder.bottom = Group("Bottom", new Vector3(0f, 0f, -3.11f), ladder.transform);
            ladder.top = Group("Top", new Vector3(0f, 8.2f, -2.10f), ladder.transform);
            ladder.exit = Group("Exit", new Vector3(0f, 8.29f, -1.0f), ladder.transform);

            towers.Add(ladder);
            if (!searchlight) return;
            // bolted to the top rail: a clamp, a post, a turntable, and the lamp in a yoke
            const float Rail = 1.62f, LampY = 9.68f;
            Box("Lamp clamp", new Vector3(0f, 9.19f, Rail), new Vector3(0.26f, 0.13f, 0.10f), "PaintDark", t, false);
            Box("Lamp plate", new Vector3(0f, 9.26f, Rail), new Vector3(0.24f, 0.02f, 0.18f), "PaintDark", t, false);
            foreach (float x in new[] { -0.085f, 0.085f }) Box("Lamp bolt", new Vector3(x, 9.278f, Rail), new Vector3(0.024f, 0.018f, 0.024f), "Steel", t, false);
            AssetPrimitive(PrimitiveType.Cylinder, "Lamp post", new Vector3(0f, 9.30f, Rail), new Vector3(0.075f, 0.045f, 0.075f), "PaintGrey", t);
            AssetPrimitive(PrimitiveType.Cylinder, "Turntable", new Vector3(0f, 9.355f, Rail), new Vector3(0.19f, 0.014f, 0.19f), "PaintDark", t);
            Box("Lamp cable", new Vector3(0.13f, 8.76f, Rail - 0.045f), new Vector3(0.020f, 0.92f, 0.020f), "PaintDark", t, false);
            Transform mount = Group("Searchlight", new Vector3(0f, LampY, Rail), t);
            Box("Yoke foot", new Vector3(0f, -0.297f, 0f), new Vector3(0.52f, 0.030f, 0.07f), "PaintGrey", mount, false);
            foreach (float x in new[] { -0.245f, 0.245f })
            {
                Box("Yoke arm", new Vector3(x, -0.135f, 0f), new Vector3(0.022f, 0.35f, 0.07f), "PaintGrey", mount, false);
                var knob = AssetPrimitive(PrimitiveType.Cylinder, "Yoke knob", new Vector3(x * 1.07f, 0f, 0f), new Vector3(0.085f, 0.018f, 0.085f), "PaintDark", mount); knob.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            var sweep = mount.gameObject.AddComponent<Sweep>();
            sweep.arc = 48f;
            sweep.speed = 24f;
            Transform tilt = Group("Tilt", Vector3.zero, mount);
            tilt.localRotation = Quaternion.Euler(20f, 0f, 0f);
            Box("Housing", new Vector3(0f, 0f, -0.05f), new Vector3(0.42f, 0.42f, 0.36f), "PaintDark", tilt);
            var lens = AssetPrimitive(PrimitiveType.Cylinder, "Lens", new Vector3(0f, 0f, 0.14f), new Vector3(0.36f, 0.015f, 0.36f), "BulbCool", tilt).gameObject;
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = Lamp("Beam", tilt, new Vector3(0f, 0f, 0.3f), Vector3.zero, new Color(0.9f, 0.95f, 1f), 2900f, 66f, 17f, true);
            l.innerSpotAngle = 13f; // a crisp pool of light on the ground
            Reveal(mount.gameObject, l, lens.GetComponent<Renderer>(), 2.2f, true);
        }

        /// A lattice mast with sirens and a beacon on top, and the switch in a cabinet at its foot.
        static void AlarmTower(string name, Vector3 pos, float yaw)
        {
            Transform t = Group("Alarm tower: " + name, pos, null, yaw);
            const float High = 9.6f;
            Box("Slab", new Vector3(0f, 0.1f, 0f), new Vector3(2.4f, 0.2f, 2.4f), "Concrete", t);
            Vector3 Leg(int i, float y) { float w = Mathf.Lerp(0.72f, 0.26f, y / High); return new Vector3(i == 0 || i == 3 ? -w : w, y, i < 2 ? -w : w); }
            void Bar(Vector3 a, Vector3 b, float thick, bool solid = false)
            {
                var g = Box("Bar", (a + b) * 0.5f, new Vector3(thick, thick, Vector3.Distance(a, b)), "PaintGrey", t, solid, 0, 0f, true);
                g.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up);
            }
            for (int i = 0; i < 4; i++) Bar(Leg(i, 0.2f), Leg(i, High), 0.09f, true);
            for (int s = 0; s < 7; s++)
            {
                float y0 = 0.3f + s * 1.32f, y1 = y0 + 1.32f;
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    Bar(Leg(i, y1), Leg(j, y1), 0.045f);
                    Bar(Leg(s % 2 == 0 ? i : j, y0), Leg(s % 2 == 0 ? j : i, y1), 0.035f);
                }
            }
            Transform top = Group("Head", new Vector3(0f, High, 0f), t);
            Box("Plate", Vector3.zero, new Vector3(0.9f, 0.07f, 0.9f), "PaintDark", top);
            for (int i = 0; i < 4; i++)
            {
                Transform horn = Group("Horn", Quaternion.Euler(0f, i * 90f + 45f, 0f) * new Vector3(0f, 0.32f, 0.34f), top, i * 90f + 45f);
                var throat = AssetPrimitive(PrimitiveType.Cylinder, "Throat", Vector3.zero, new Vector3(0.16f, 0.14f, 0.16f), "PaintGrey", horn); throat.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var bell = AssetPrimitive(PrimitiveType.Cylinder, "Bell", new Vector3(0f, 0f, 0.20f), new Vector3(0.36f, 0.07f, 0.36f), "PaintGrey", horn); bell.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var mouth = AssetPrimitive(PrimitiveType.Cylinder, "Mouth", new Vector3(0f, 0f, 0.275f), new Vector3(0.30f, 0.004f, 0.30f), "PaintDark", horn); mouth.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            var bulb = AssetPrimitive(PrimitiveType.Cylinder, "Beacon", new Vector3(0f, 0.70f, 0f), new Vector3(0.26f, 0.16f, 0.26f), "GlowRed", top);
            Box("Beacon foot", new Vector3(0f, 0.28f, 0f), new Vector3(0.2f, 0.5f, 0.2f), "PaintDark", top);
            var hit = top.gameObject.AddComponent<BoxCollider>(); hit.center = new Vector3(0f, 0.42f, 0f); hit.size = new Vector3(1.1f, 0.95f, 1.1f);

            // The cabinet
            Transform cab = Group("Cabinet", new Vector3(0f, 0.2f, -1.02f), t);
            Box("Body", new Vector3(0f, 0.66f, 0.10f), new Vector3(0.62f, 1.32f, 0.36f), "PaintYellow", cab);
            Box("Hood", new Vector3(0f, 1.38f, 0.02f), new Vector3(0.74f, 0.05f, 0.62f), "PaintDark", cab, false);
            Box("Panel", new Vector3(0f, 0.98f, -0.085f), new Vector3(0.48f, 0.52f, 0.02f), "PaintDark", cab, false);
            Box("Cable", new Vector3(0.2f, 0.7f, 0.33f), new Vector3(0.06f, 1.4f, 0.06f), "Rubber", cab, false);
            Transform box = AssetFactory.Spawn("AlarmButton", cab, new Vector3(0f, 1.0f, -0.10f), 0f);
            var strip = Box("Light strip", new Vector3(0f, 1.315f, -0.10f), new Vector3(0.52f, 0.05f, 0.04f), "GlowRed", cab, false);
            var a = box.gameObject.AddComponent<AlarmButton>();
            a.prompt = "Switch this alarm tower off";
            a.holdTime = 1.2f;
            a.knob = box.Find("Knob");
            a.lamps = new[] { box.Find("Lamp").GetComponent<Renderer>(), strip.GetComponent<Renderer>(), bulb.GetComponent<Renderer>(), a.knob.GetComponent<Renderer>() };
            a.red = AssetFactory.Get("GlowRed"); a.green = AssetFactory.Get("GlowGreen"); a.dark = AssetFactory.Get("PaintDark");
            a.stand = Group("Stand", new Vector3(0f, 0f, -1.95f), t);
            a.glow = Lamp("Glow", cab, new Vector3(0f, 1.1f, -0.42f), Vector3.zero, new Color(1f, 0.12f, 0.06f), 3.4f, 5.5f, 0f);
            a.beacon = Lamp("Beacon light", top, new Vector3(0f, 1.1f, 0f), Vector3.zero, new Color(1f, 0.12f, 0.06f), 17f, 13f, 0f);
            cab.gameObject.AddComponent<ShotRelay>().target = a;
            top.gameObject.AddComponent<ShotRelay>().target = a;
            footprints.Add(new Rect(pos.x - 1.8f, pos.z - 2.6f, 3.6f, 4.4f));
        }

        static Vector3 toiletsAt;

        static readonly List<(string name, Vector3 at)> spots = new List<(string, Vector3)>();

        /// A ladder up the west wall, and a gap in the parapet to step through.
        static void RoofLadder(Transform b, float w, float h, float z)
        {
            foreach (Transform c in b.Cast<Transform>().ToArray())
            {
                if (c.name != "Parapet" && c.name != "Cap" || Mathf.Abs(c.localPosition.x + w * 0.5f + 0.03f) > 0.05f) continue;
                bool cap = c.name == "Cap";
                float d = c.GetComponent<MeshFilter>().sharedMesh.bounds.size.z, y = c.localPosition.y;
                string mat = c.GetComponent<Renderer>().sharedMaterial.name;
                Object.DestroyImmediate(c.gameObject);
                foreach (var (a, e) in new[] { (-d * 0.5f, z - 0.45f), (z + 0.45f, d * 0.5f) })
                    Box(cap ? "Cap" : "Parapet", new Vector3(-w * 0.5f - 0.03f, y, (a + e) * 0.5f), cap ? new Vector3(0.3f, 0.06f, e - a) : new Vector3(0.2f, 0.5f, e - a), mat, b, !cap);
            }
            Transform t = Group("Roof ladder", new Vector3(-w * 0.5f - 0.24f, 0f, z), b);
            float top = h + 1.25f;
            foreach (float s in new[] { -0.24f, 0.24f }) { Box("Rail", new Vector3(0f, top * 0.5f, s), new Vector3(0.05f, top, 0.05f), "PaintYellow", t, false, 0, 0f, true); foreach (float y in new[] { 0.6f, h * 0.5f, h - 0.2f }) Box("Bracket", new Vector3(0.1f, y, s), new Vector3(0.2f, 0.04f, 0.04f), "PaintDark", t, false); }
            for (float y = 0.3f; y < h + 0.25f; y += 0.3f) Box("Rung", new Vector3(0f, y, 0f), new Vector3(0.035f, 0.035f, 0.48f), "PaintGrey", t, false);
            var l = t.gameObject.AddComponent<Ladder>();
            l.bottom = Group("Bottom", new Vector3(-0.42f, 0f, 0f), t);
            l.top = Group("Top", new Vector3(-0.42f, h + 0.1f, 0f), t);
            l.exit = Group("Exit", new Vector3(1.05f, h + 0.22f, 0f), t);
            roofs.Add(l);
        }
        static readonly List<Ladder> roofs = new List<Ladder>();

        /// Two barrels on a tripod with a red eye.
        static void Sentry(string name, Vector3 pos, float yaw)
        {
            Transform t = Group("Sentry gun: " + name, pos, null, yaw);
            var g = t.gameObject.AddComponent<SentryGun>();
            Box("Base", new Vector3(0f, 0.04f, 0f), new Vector3(1.5f, 0.08f, 1.5f), "Concrete", t);
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0f, i * 120f + 60f, 0f);
                Vector3 a = new Vector3(0f, 0.86f, 0f), b = q * new Vector3(0f, 0.08f, 0.62f);
                var leg = Box("Leg", (a + b) * 0.5f, new Vector3(0.075f, 0.075f, Vector3.Distance(a, b)), "PaintDark", t, true, 0, 0f, true);
                leg.transform.localRotation = Quaternion.LookRotation(b - a);
                Box("Foot", b + Vector3.up * 0.02f, new Vector3(0.2f, 0.05f, 0.2f), "PaintDark", t, false, 0, i * 120f);
            }
            AssetPrimitive(PrimitiveType.Cylinder, "Post", new Vector3(0f, 0.86f, 0f), new Vector3(0.17f, 0.16f, 0.17f), "PaintGrey", t);
            Transform y = Group("Yaw", new Vector3(0f, 1.02f, 0f), t);
            AssetPrimitive(PrimitiveType.Cylinder, "Ring", new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.03f, 0.34f), "PaintDark", y);
            foreach (float s in new[] { -1f, 1f }) Box("Fork", new Vector3(s * 0.205f, 0.19f, 0f), new Vector3(0.05f, 0.34f, 0.18f), "PaintGreen", y, false);
            Transform k = Group("Tilt", new Vector3(0f, 0.28f, 0f), y);
            Box("Body", new Vector3(0f, 0f, 0f), new Vector3(0.34f, 0.24f, 0.62f), "PaintGreen", k, true, 0, 0f, true);
            Box("Top plate", new Vector3(0f, 0.135f, -0.02f), new Vector3(0.27f, 0.035f, 0.52f), "PaintDark", k, false);
            Box("Back plate", new Vector3(0f, 0f, -0.325f), new Vector3(0.28f, 0.18f, 0.03f), "PaintDark", k, false);
            Box("Ammo box", new Vector3(-0.29f, -0.04f, -0.04f), new Vector3(0.20f, 0.26f, 0.38f), "PaintDark", k, true, 0, 0f, true);
            Box("Belt", new Vector3(-0.18f, 0.06f, 0.05f), new Vector3(0.06f, 0.05f, 0.12f), "Brass", k, false);
            Box("Warning", new Vector3(0.172f, 0.02f, -0.12f), new Vector3(0.004f, 0.09f, 0.2f), "PaintYellow", k, false);
            foreach (float s in new[] { -0.075f, 0.075f })
            {
                void Tube(string n, float z, float thick, float half, string mat) { AssetPrimitive(PrimitiveType.Cylinder, n, new Vector3(s, -0.035f, z), new Vector3(thick, half, thick), mat, k).localRotation = Quaternion.Euler(90f, 0f, 0f); }
                Tube("Jacket", 0.46f, 0.075f, 0.17f, "PaintDark"); Tube("Barrel", 0.72f, 0.038f, 0.20f, "PaintGrey"); Tube("Brake", 0.92f, 0.06f, 0.045f, "PaintDark");
            }
            Box("Eye box", new Vector3(0f, 0.215f, 0.12f), new Vector3(0.20f, 0.13f, 0.24f), "PaintDark", k, false);
            var lens = AssetPrimitive(PrimitiveType.Cylinder, "Lens", new Vector3(0f, 0.215f, 0.245f), new Vector3(0.085f, 0.008f, 0.085f), "GlowRed", k); lens.localRotation = Quaternion.Euler(90f, 0f, 0f);
            g.yaw = y; g.tilt = k; g.lens = lens.GetComponent<Renderer>();
            g.eye = Group("Eye", new Vector3(0f, 0.215f, 0.30f), k);
            g.muzzle = Group("Muzzle", new Vector3(0f, -0.035f, 0.98f), k);
            g.beam = Lamp("Beam", k, new Vector3(0f, 0.215f, 0.30f), Vector3.zero, new Color(1f, 0.10f, 0.06f), 260f, 26f, 16f);
            g.flash = Lamp("Flash", k, new Vector3(0f, 0f, 1.15f), Vector3.zero, new Color(1f, 0.75f, 0.4f), 30f, 14f, 0f);
            g.flash.enabled = false;
            g.hostile = AssetFactory.Get("GlowRed"); g.friendly = AssetFactory.Get("GlowGreen"); g.dead = AssetFactory.Get("PaintDark");
        }

        /// The clear place nearest to where something should stand. Keeps away from roads, patrol routes and everything already built.
        static Vector3 FreePlace(Vector3 near, float w, float d, float room = 2f)
        {
            Physics.SyncTransforms();
            Vector3 best = near;
            float cost = float.MaxValue;
            for (float x = West + 8f; x < East - 8f; x += 2f)
                for (float z = South + 8f; z < North - 8f; z += 2f)
                {
                    float c = new Vector2(x - near.x, z - near.z).sqrMagnitude;
                    if (c >= cost) continue;
                    if (Physics.CheckBox(new Vector3(x, 3.4f, z), new Vector3(w * 0.5f + room, 3.1f, d * 0.5f + room), Quaternion.identity, Layers.Solid, QueryTriggerInteraction.Ignore)) continue;
                    var area = new Rect(x - w / 2f - 1.5f, z - d / 2f - 1.5f, w + 3f, d + 3f);
                    if (Roads.Any(q => area.Overlaps(new Rect(q.x0, q.z0, q.x1 - q.x0, q.z1 - q.z0)))) continue;
                    if (RoutePoints.Any(q => area.Contains(q))) continue;
                    if (footprints.Any(q => q.Overlaps(area))) continue;
                    cost = c; best = new Vector3(x, 0f, z);
                }
            if (cost == float.MaxValue) report.AppendLine("FAIL no free place near " + near);
            return best;
        }

        // Where patrols stop. Nothing new may be built on these.
        static readonly Vector2[] RoutePoints = new[] { (-36, -14), (-36, -40), (-62, -30), (-62, -8), (-107, -40), (-107, 60), (-80, 72), (84, 72), (-20, 3), (20, 3), (24, -8), (-12, -7), (28, 25), (48, 24), (34, -34), (34, -56), (70, -56), (70, -28), (98, -28), (-7, 33), (15, 33), (16, 50), (-7, 50), (127, -3), (127, 12), (96, 20), (34, 84), (56, 84), (57, 104), (31, 104), (-22, 83), (-4, 79), (98, 86), (98, 108), (104, 76), (102, 66), (-4, -60), (-4, -30), (-66, 136), (-44, 135), (-16, 138), (24, 139), (40, 138), (68, 139), (88, 138), (-54, 120) }.Select(q => new Vector2(q.Item1, q.Item2)).ToArray();

        static void Additions()
        {
            spots.Clear(); roofs.Clear();
            NorthBase();
            foreach (var (n, near, yaw) in new[] { ("West", new Vector3(-52f, 0f, 18f), 180f), ("East", new Vector3(84f, 0f, 22f), 90f), ("North", new Vector3(4f, 0f, 90f), 180f) })
            {
                Vector3 at = FreePlace(near, 4.4f, 5.4f, 1f);
                AlarmTower(n, at, yaw);
                spots.Add((n + " alarm tower", at));
                report.AppendLine("alarm tower " + n + " at " + at.x + ", " + at.z);
            }

            // Two flat roofs you can climb. The first building holds the computer behind the sentry guns.
            Vector3 fp = FreePlace(new Vector3(66f, 0f, 48f), 13f, 11f, 1f);
            Transform fire = Building("Fire control", fp, 10f, 8f, 3.4f, "Concrete", "Concrete", "MetalRoof", south: new[] { Door(-2.5f), Window(1.8f) }, north: new[] { Window(-2f) }, west: new[] { Window(-1f) });
            var pc = Cctv(fire, new Vector3(1.2f, 0f, 3.35f), 0f, false).GetComponent<CctvComputer>();
            pc.job = HackJob.Sentry;
            pc.desk.name = "Fire control computer";
            ChairAt(fire, new Vector3(2.4f, 0f, 2.3f), 30f);
            AssetFactory.Spawn("ServerRack", fire, new Vector3(3.6f, 0f, 3.3f), 0f, Solid.Box); AssetFactory.Spawn("Locker", fire, new Vector3(-4.4f, 0f, 2.6f), -90f, Solid.Box); AssetFactory.Spawn("Table", fire, new Vector3(3.6f, 0f, -1.6f), 90f, Solid.Box);
            Box("Sign", new Vector3(-0.4f, 2.75f, -4.03f), new Vector3(1.7f, 0.3f, 0.03f), "PaintRed", fire, false);
            CeilingLamp(fire, 0f, 3.4f, 0f, 9f, 0.9f);
            RoofLadder(fire, 10f, 3.4f, 2f);
            CrateAt(fire, new Vector3(-2.6f, 3.6f, -2.7f), 1f, 8f); CrateAt(fire, new Vector3(3.2f, 3.6f, 2.4f), 1f, 40f);
            AmmoAt(fp.x + 3.2f, 4.64f, fp.z + 2.4f); Med(fp.x + 3.6f, 0.83f, fp.z - 1.6f);
            spots.Add(("Fire control", fp));

            Vector3 sp = FreePlace(new Vector3(-30f, 0f, 22f), 12f, 10f, 1f);
            Transform store = Building("Storehouse", sp, 9f, 7f, 3.2f, "PlasterCream", "Planks", "MetalRoof", south: new[] { Door(1.8f), Window(-2f) }, north: new[] { Window(0f) }, west: new[] { Window(-1.4f, 1.4f) });
            AssetFactory.Spawn("Shelf", store, new Vector3(-2.9f, 0f, 2.7f), 0f, Solid.Box); AssetFactory.Spawn("Bunk", store, new Vector3(3.5f, 0f, 1.6f), 0f, Solid.Box);
            CrateAt(store, new Vector3(-3.6f, 0f, -0.4f), 1.1f, 12f); CrateAt(store, new Vector3(-3.5f, 1.1f, -0.4f), 0.9f, 30f);
            CeilingLamp(store, 0f, 3.2f, 0f, 9f, 0.7f);
            RoofLadder(store, 9f, 3.2f, 1.6f);
            Supply(sp + new Vector3(2.6f, 3.45f, 1.4f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 180f);
            CrateAt(store, new Vector3(-3.2f, 3.4f, -2.4f), 1f, 20f); CrateAt(store, new Vector3(0.6f, 3.4f, -2.4f), 1f, 5f);
            spots.Add(("Storehouse", sp));
            foreach (var (near, yaw) in new[] { (new Vector3(-40f, 0f, 38f), 0f), (new Vector3(20f, 0f, 48f), 90f), (new Vector3(58f, 0f, -22f), 180f), (new Vector3(20f, 0f, 92f), 0f) })
            {
                bool turned = yaw == 90f;
                Vector3 at = FreePlace(near, turned ? 4.4f : 7.6f, turned ? 7.6f : 4.4f, 0.4f);
                ToiletBlock(at - Quaternion.Euler(0f, yaw, 0f) * new Vector3(1.05f, 0f, 0f), yaw, 3);
                if (yaw == 0f) toiletsAt = at;
                report.AppendLine("toilet at " + at.x + ", " + at.z);
            }
            report.AppendLine("Fire control at " + fp + ", Storehouse at " + sp);

            foreach (var (n, near, yaw) in new[] { ("Headquarters", new Vector3(20f, 0f, 21f), 200f), ("Missile pad", new Vector3(62f, 0f, 78f), 200f), ("East gate", new Vector3(116f, 0f, -7f), 280f), ("Warehouse yard", new Vector3(30f, 0f, -24f), 230f) })
            {
                Vector3 at = FreePlace(near, 2.4f, 2.4f, 2.2f);
                Sentry(n, at, yaw);
                footprints.Add(new Rect(at.x - 1.5f, at.z - 1.5f, 3f, 3f));
                report.AppendLine("sentry gun " + n + " at " + at.x + ", " + at.z);
            }
            Bunker();
        }

        struct Hole
        {
            public float at, width, bottom, top;
            public Hole(float at, float width, float bottom, float top) { this.at = at; this.width = width; this.bottom = bottom; this.top = top; }
        }

        static Hole Door(float at, float width = 1.5f, float height = 2.3f) => new Hole(at, width, 0f, height);
        static Hole Window(float at, float width = 1.6f) => new Hole(at, width, 1.1f, 2.2f);

        static void Wall(Transform parent, Vector3 baseCenter, bool alongX, float length, float height, string mat, bool outer, float outside, params Hole[] holes)
        {
            const float t = 0.3f;
            Vector3 P(float along, float y, float off = 0f) => baseCenter + new Vector3(alongX ? along : off, y, alongX ? off : along);
            Vector3 S(float along, float y, float thick) => alongX ? new Vector3(along, y, thick) : new Vector3(thick, y, along);
            void Piece(float from, float to, float y0, float y1)
            {
                if (to - from < 0.01f || y1 - y0 < 0.01f) return;
                Box("Wall", P((from + to) * 0.5f, (y0 + y1) * 0.5f), S(to - from, y1 - y0, t), mat, parent);
                if (outer && y0 <= 0.01f) Box("Plinth", P((from + to) * 0.5f, 0.27f, outside * (t * 0.5f + 0.02f)), S(to - from, Mathf.Min(0.54f, y1), 0.05f), "Plinth", parent, false);
            }
            float cursor = -length * 0.5f;
            foreach (var h in holes.OrderBy(h => h.at))
            {
                float a = h.at - h.width * 0.5f, b = h.at + h.width * 0.5f;
                Piece(cursor, a, 0f, height);
                Piece(a, b, 0f, h.bottom);
                Piece(a, b, h.top, height);
                cursor = b;
                // frame
                foreach (float x in new[] { a, b }) Box("Frame", P(x, (h.bottom + h.top) * 0.5f), S(0.09f, h.top - h.bottom, t + 0.08f), "PaintGrey", parent, false);
                Box("Frame", P(h.at, h.top), S(h.width + 0.09f, 0.09f, t + 0.08f), "PaintGrey", parent, false);
                if (h.bottom > 0f)
                {
                    Box("Sill", P(h.at, h.bottom - 0.02f, outside * 0.05f), S(h.width + 0.2f, 0.07f, t + 0.2f), "Concrete", parent, false);
                    if (h.bottom < 1.3f)
                    {
                        var open = Group("Window opening", P(h.at, 0f), parent, alongX ? 0f : 90f).gameObject.AddComponent<WindowOpening>();
                        open.width = h.width; open.sill = h.bottom;
                    }
                    else Box("Mullion", P(h.at, (h.bottom + h.top) * 0.5f), S(0.04f, h.top - h.bottom, 0.05f), "PaintGrey", parent, false);
                }
                else if (h.width < 2f && outer)
                {
                    // A steel door on a rail. It slides to the side with the most free wall.
                    float left = length * 0.5f + a, right = length * 0.5f - b;
                    foreach (var o in holes) { if (o.at < h.at) left = Mathf.Min(left, a - o.at - o.width * 0.5f); if (o.at > h.at) right = Mathf.Min(right, o.at - o.width * 0.5f - b); }
                    float way2 = right >= left ? 1f : -1f, off = outside * (t * 0.5f + 0.105f), wide = h.width + 0.14f, tall = h.top - 0.04f;
                    Transform dr = Group("Sliding door", P(h.at, 1.15f, off), parent);
                    var leaf = Box("Door leaf", Vector3.zero, S(wide, tall, 0.055f), "PaintGreen", dr, true, 0, 0f, true);
                    leaf.transform.localPosition = new Vector3(0f, tall * 0.5f + 0.07f - 1.15f, 0f);
                    leaf.AddComponent<NavIgnore>();
                    Vector3 Q(float along, float y, float o) => alongX ? new Vector3(along, y, o) : new Vector3(o, y, along);
                    float face = outside * 0.036f;
                    foreach (float s in new[] { -1f, 1f }) Box("Edge", Q(s * (wide * 0.5f - 0.05f), 0f, face), S(0.09f, tall, 0.02f), "PaintDark", leaf.transform, false);
                    foreach (float s in new[] { -0.97f, -0.1f, 0.97f }) Box("Rib", Q(0f, s * (tall * 0.5f - 0.03f), face), S(wide, 0.08f, 0.02f), "PaintDark", leaf.transform, false);
                    Box("Stripe", Q(0f, tall * 0.18f, face), S(wide - 0.2f, 0.10f, 0.012f), "PaintYellow", leaf.transform, false);
                    foreach (float f in new[] { 1f, -1f }) Box("Handle", Q(-way2 * (wide * 0.5f - 0.17f), -0.12f, face * 1.9f * f), S(0.035f, 0.34f, 0.045f), "PaintGrey", leaf.transform, false);
                    foreach (float s in new[] { -1f, 1f }) Box("Roller", Q(s * wide * 0.32f, tall * 0.5f + 0.06f, 0f), S(0.06f, 0.14f, 0.05f), "PaintDark", leaf.transform, false);
                    Box("Rail", P(h.at + way2 * (h.width + 0.1f) * 0.5f, h.top + 0.12f, off), S(h.width * 2f + 0.5f, 0.07f, 0.07f), "PaintDark", parent, false);
                    var door = dr.gameObject.AddComponent<SlidingDoor>();
                    door.panel = leaf.transform;
                    door.travel = Q(way2 * (h.width + 0.05f), 0f, 0f);
                    Box("Step", P(h.at, 0.03f, outside * 0.55f), S(h.width + 0.5f, 0.06f, 0.9f), "Concrete", parent, false);
                }
            }
            Piece(cursor, length * 0.5f, 0f, height);
        }

        static readonly List<Rect> footprints = new List<Rect>();

        static Transform Building(string name, Vector3 pos, float w, float d, float h, string wall, string floor, string roof,
                                  Hole[] south = null, Hole[] north = null, Hole[] west = null, Hole[] east = null, bool pitched = false)
        {
            Hole[] none = Array.Empty<Hole>();
            Transform b = Group(name, pos);
            rooms.Add(new Bounds(pos + Vector3.up * (h * 0.5f), new Vector3(w - 0.4f, h, d - 0.4f)));
            footprints.Add(new Rect(pos.x - w / 2f - 1f, pos.z - d / 2f - 1f, w + 2f, d + 2f));
            Wall(b, new Vector3(0f, 0f, -d / 2 + 0.15f), true, w, h, wall, true, -1f, south ?? none);
            Wall(b, new Vector3(0f, 0f, d / 2 - 0.15f), true, w, h, wall, true, 1f, north ?? none);
            Wall(b, new Vector3(-w / 2 + 0.15f, 0f, 0f), false, d - 0.6f, h, wall, true, -1f, west ?? none);
            Wall(b, new Vector3(w / 2 - 0.15f, 0f, 0f), false, d - 0.6f, h, wall, true, 1f, east ?? none);
            Box("Floor", new Vector3(0f, 0.03f, 0f), new Vector3(w - 0.3f, 0.05f, d - 0.3f), floor, b); // solid, so blood and bullet marks lie on it
            Box("Roof slab", new Vector3(0f, h + 0.1f, 0f), new Vector3(w + 0.3f, 0.2f, d + 0.3f), "ConcreteDark", b);
            if (pitched)
            {
                float rise = d * 0.16f, half = d * 0.5f + 0.55f, slope = Mathf.Sqrt(half * half + rise * rise), a = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                foreach (float s in new[] { -1f, 1f })
                {
                    var r = Box("Roof", new Vector3(0f, h + 0.2f + rise * 0.5f, s * half * 0.5f), new Vector3(w + 1f, 0.07f, slope), roof, b, true, 0, 0f, true);
                    r.transform.localRotation = Quaternion.Euler(s * a, 0f, 0f);
                    Box("Gutter", new Vector3(0f, h + 0.16f, s * half), new Vector3(w + 1f, 0.12f, 0.12f), "PaintDark", b, false);
                }
                Box("Ridge", new Vector3(0f, h + 0.24f + rise, 0f), new Vector3(w + 1f, 0.08f, 0.34f), roof, b, false);
                // gable ends in steps
                for (int i = 0; i < 6; i++)
                {
                    float y = rise * (i + 0.5f) / 6f, dz = d * (1f - (i + 1f) / 6f);
                    foreach (float s in new[] { -1f, 1f }) if (dz > 0.1f) Box("Gable", new Vector3(s * (w / 2 - 0.02f), h + 0.2f + y, 0f), new Vector3(0.24f, rise / 6f, dz), wall, b, false);
                }
            }
            else
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Box("Parapet", new Vector3(0f, h + 0.42f, s * (d / 2 + 0.03f)), new Vector3(w + 0.36f, 0.5f, 0.2f), wall, b);
                    Box("Parapet", new Vector3(s * (w / 2 + 0.03f), h + 0.42f, 0f), new Vector3(0.2f, 0.5f, d), wall, b);
                    Box("Cap", new Vector3(0f, h + 0.69f, s * (d / 2 + 0.03f)), new Vector3(w + 0.46f, 0.06f, 0.3f), "ConcreteDark", b, false);
                    Box("Cap", new Vector3(s * (w / 2 + 0.03f), h + 0.69f, 0f), new Vector3(0.3f, 0.06f, d), "ConcreteDark", b, false);
                }
                AssetFactory.Spawn("AirCon", b, new Vector3(w * 0.22f, h + 0.2f, d * 0.12f), 180f);
                AssetFactory.Spawn("AirCon", b, new Vector3(-w * 0.28f, h + 0.2f, -d * 0.18f), 90f);
            }
            foreach (float s in new[] { -1f, 1f }) Box("Drainpipe", new Vector3(s * (w / 2 - 0.4f), h * 0.5f, -d / 2 - 0.07f), new Vector3(0.09f, h, 0.09f), "PaintDark", b, false);
            return b;
        }

        static void CeilingLamp(Transform b, float x, float h, float z, float range = 9f, float strength = 1.1f)
        {
            Transform t = Group("Ceiling lamp", new Vector3(x, h - 0.07f, z), b);
            Box("Housing", new Vector3(0f, 0.03f, 0f), new Vector3(1.3f, 0.06f, 0.26f), "PaintWhite", t);
            var bulb = Box("Tube", new Vector3(0f, -0.02f, 0f), new Vector3(1.2f, 0.05f, 0.14f), "BulbCool", t, false);
            var l = Lamp("Light", t, new Vector3(0f, -0.1f, 0f), new Vector3(90f, 0f, 0f), new Color(0.95f, 0.97f, 1f), 46f, range * 1.25f, 158f, true);
            Reveal(t.gameObject, l, bulb.GetComponent<Renderer>(), strength);
            Target(t, new Vector3(0f, -0.02f, 0f), new Vector3(1.34f, 0.16f, 0.32f));
            // soft light that bounces back up to the ceiling and walls
            t.GetComponent<StealthLight>().bounce = Lamp("Bounce", t, new Vector3(0f, -1.3f, 0f), Vector3.zero, new Color(0.86f, 0.90f, 0.92f), 7f * Mathf.Clamp(range / 9f, 0.7f, 1.3f), range * 0.95f, 0f);
        }

        /// The glass itself has no collider, so the lamp gets a box a bullet can find.
        static void Target(Transform t, Vector3 at, Vector3 size)
        {
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = at; c.size = size;
            foreach (var x in t.GetComponentsInChildren<Collider>()) if (x != c) Object.DestroyImmediate(x);
        }

        static void WallLamp(Vector3 pos, float yaw)
        {
            Transform t = Group("Wall lamp", pos, null, yaw);
            Box("Housing", new Vector3(0f, 0.06f, 0.14f), new Vector3(0.36f, 0.08f, 0.3f), "PaintDark", t);
            var bulb = Box("Bulb", new Vector3(0f, 0f, 0.15f), new Vector3(0.28f, 0.06f, 0.22f), "Bulb", t, false);
            var l = Lamp("Light", t, new Vector3(0f, -0.08f, 0.3f), new Vector3(68f, 0f, 0f), new Color(1f, 0.8f, 0.52f), 40f, 10f, 118f);
            Reveal(t.gameObject, l, bulb.GetComponent<Renderer>(), 1.2f, true);
            Target(t, new Vector3(0f, 0.02f, 0.15f), new Vector3(0.44f, 0.20f, 0.36f));
        }

        static void CameraUnit(Vector3 pos, float yaw)
        {
            Transform t = AssetFactory.Spawn("SecurityCamera", level, pos, yaw, Solid.None, true);
            Transform head = t.Find("Head");
            Transform pivot = Group("Pivot", head.localPosition, t);
            var sweep = pivot.gameObject.AddComponent<Sweep>();
            sweep.arc = 42f;
            sweep.speed = 38f;
            Transform tilt = Group("Tilt", Vector3.zero, pivot);
            tilt.localRotation = Quaternion.Euler(24f, 0f, 0f);
            head.SetParent(tilt, false);
            head.localPosition = Vector3.zero;
            var c = head.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, 0f, 0.08f);
            c.size = new Vector3(0.18f, 0.2f, 0.46f);
            Transform lens = Group("Lens", new Vector3(0f, 0f, 0.34f), tilt);
            var beam = Lamp("Beam", tilt, new Vector3(0f, 0f, 0.34f), Vector3.zero, new Color(0.35f, 1f, 0.45f), 60f, 19f, 50f);
            var cam = t.gameObject.AddComponent<SecurityCamera>();
            cam.lens = lens;
            cam.beam = beam;
            cam.sweep = sweep;
            cam.range = 19f;
        }

        static readonly Dictionary<ObjectiveId, Transform> markers = new Dictionary<ObjectiveId, Transform>();

        /// The computer behind the cameras, with your phone and cable waiting to be used on it.
        static Transform Cctv(Transform b, Vector3 pos, float yaw, bool alarmToo)
        {
            Transform t = AssetFactory.Spawn("Desk", b, pos, yaw, Solid.Box, false, new Dictionary<string, string> { { "Screen", "ScreenCctv" } });
            t.name = "CCTV computer";
            // the desk model's screen has no picture coordinates, so it gets its own flat one
            Object.DestroyImmediate(t.Find("Screen").gameObject);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Screen";
            q.transform.SetParent(t, false);
            q.transform.localPosition = new Vector3(0.05f, 1.10f, 0.109f);
            q.transform.localScale = new Vector3(0.61f, 0.35f, 1f);
            q.GetComponent<Renderer>().sharedMaterial = AssetFactory.Get("ScreenCctv");
            q.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Transform use = Group("Use point", new Vector3(0f, 1.05f, -0.15f), t);
            var c = use.gameObject.AddComponent<CctvComputer>();
            c.desk = t;
            c.alarmToo = alarmToo;
            c.screen = q.GetComponent<Renderer>();
            c.lockedPicture = AssetFactory.Get("ScreenCctv"); c.hackedPicture = AssetFactory.Get("ScreenHacked");
            c.phoneOn = AssetFactory.Get("PhoneScreen"); c.phoneOff = AssetFactory.Get("PhoneOff"); c.cable = AssetFactory.Get("Cable");
            c.phone = AssetFactory.Spawn("Phone", t, Vector3.zero);
            c.plug = AssetFactory.Spawn("Plug", t, Vector3.zero);
            // the lit glass of the phone is its own flat piece as well
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.name = "Glass";
            glass.transform.SetParent(c.phone, false);
            glass.transform.localPosition = new Vector3(0f, 0f, 0.0048f);
            glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            glass.transform.localScale = new Vector3(0.0690f, 0.1520f, 1f);
            c.phoneScreen = glass.GetComponent<Renderer>();
            c.phoneScreen.sharedMaterial = c.phoneOff;
            foreach (var r in c.phone.GetComponentsInChildren<Renderer>().Concat(c.plug.GetComponentsInChildren<Renderer>())) r.renderingLayerMask = 3u;
            Lamp("Screen glow", t, new Vector3(0.05f, 1.15f, -0.35f), Vector3.zero, new Color(0.55f, 0.72f, 0.90f), 0.8f, 2.4f, 0f);
            return use;
        }

        static void Supply(Vector3 pos, SupplyPickup.Kind kind, int amount, string prompt, float yaw = 0f, int weapon = 0)
        {
            string model = kind == SupplyPickup.Kind.Injection ? "Injections" : kind == SupplyPickup.Kind.Ammo ? "AmmoBox" : kind == SupplyPickup.Kind.SupplyBox ? "SupplyBox"
                : new[] { "Pistol", "Sniper", "Rifle", "Shotgun", "Lmg", "Smg" }[weapon];
            Transform t = AssetFactory.Spawn(model, level, pos, yaw);
            t.name = "Supply: " + kind;
            if (kind == SupplyPickup.Kind.Weapon) t.rotation = Quaternion.Euler(0f, yaw, 90f);
            Transform use = Group("Use point", new Vector3(0f, kind == SupplyPickup.Kind.SupplyBox ? 0.55f : 0.12f, 0f), t);
            var s = (kind == SupplyPickup.Kind.SupplyBox ? use : t).gameObject.AddComponent<SupplyPickup>();
            s.kind = kind;
            s.amount = amount;
            s.prompt = prompt;
            s.weapon = weapon;
            if (kind == SupplyPickup.Kind.SupplyBox)
            {
                s.lid = t.Find("Lid");
                var c = t.gameObject.AddComponent<BoxCollider>();
                c.center = new Vector3(0f, 0.33f, 0f);
                c.size = new Vector3(1.2f, 0.66f, 0.66f);
            }
        }

        /// Nothing hangs in the air: what has no table or shelf right under it is put on the nearest one.
        static void SettleSupplies()
        {
            Physics.SyncTransforms();
            int moved = 0, bad = 0;
            foreach (var s in Object.FindObjectsByType<SupplyPickup>())
            {
                if (s.kind == SupplyPickup.Kind.SupplyBox) continue;
                Vector3 at = s.transform.position;
                bool Under(Vector3 q, out Vector3 h) => Surface.Ray(q + Vector3.up * 0.20f, Vector3.down, 0.50f, out h, out Vector3 up, out _) && up.y > 0.9f; // the real shape, not the box around it
                bool Firm(Vector3 q, out Vector3 h) => Under(q, out h) && Under(q + new Vector3(0.10f, 0f, 0.07f), out var a) && Under(q - new Vector3(0.10f, 0f, 0.07f), out var b) && Mathf.Abs(a.y - h.y) < 0.03f && Mathf.Abs(b.y - h.y) < 0.03f;
                if (!(s.kind == SupplyPickup.Kind.Weapon ? Under(at, out Vector3 hit) : Firm(at, out hit)))
                {
                    float best = 9f; Vector3 to = at;
                    for (float r = 0.08f; r < 2.2f; r += 0.08f) for (int k = 0; k < 24; k++) { Vector3 q = at + Quaternion.Euler(0f, k * 15f, 0f) * Vector3.forward * r; if (r < best && Firm(q, out var h) && h.y > 0.3f) { best = r; to = h; } }
                    if (best > 8f) { bad++; report.AppendLine("SUPPLY WITHOUT A PLACE: " + s.name + " " + s.prompt + " " + at.ToString("0.00")); Surface.Ray(at + Vector3.up * 0.1f, Vector3.down, 9f, out to, out _, out _); }
                    else report.AppendLine("supply was in the air, moved " + best.ToString("0.00") + " m: " + s.prompt + " " + at.ToString("0.00") + " -> " + to.ToString("0.00"));
                    s.transform.position = to; moved++;
                }
                else if (Mathf.Abs(hit.y - at.y) > 0.012f && s.kind != SupplyPickup.Kind.Weapon) { s.transform.position = new Vector3(at.x, hit.y, at.z); moved++; }
            }
            report.AppendLine("supplies put down: " + moved + ", without a place: " + bad);
        }

        static void Med(float x, float y, float z, int n = 1) => Supply(new Vector3(x, y, z), SupplyPickup.Kind.Injection, n, n > 1 ? "Take " + n + " injections" : "Take injection");
        static void AmmoAt(float x, float y, float z) => Supply(new Vector3(x, y, z), SupplyPickup.Kind.Ammo, 0, "Take ammo");

        static Transform shutter;
        static readonly List<Transform> force = new List<Transform>();
        static readonly List<(Vector3 at, float yaw)> bunks = new List<(Vector3, float)>();
        static readonly List<(Vector3 at, float yaw)> chairs = new List<(Vector3, float)>();

        static void ChairAt(Transform b, Vector3 local, float yaw, bool taken = false)
        {
            // The chair model's back is toward +Z, so the person faces -Z of the model.
            var t = AssetFactory.Spawn("Chair", b, local, yaw + 180f);
            if (taken) chairs.Add((t.position, t.eulerAngles.y + 180f));
        }

        static void Buildings()
        {
            markers.Clear(); bunks.Clear(); chairs.Clear(); footprints.Clear(); rooms.Clear();
            Transform P(string m, Transform b, float x, float y, float z, float yaw = 0f, Solid s = Solid.Box) => AssetFactory.Spawn(m, b, new Vector3(x, y, z), yaw, s);

            // 1. Security hut
            Transform hut = Building("Security hut", new Vector3(-50f, 0f, -42f), 12f, 9f, 3.1f, "PlasterCream", "Tiles", "MetalRoof",
                south: new[] { Window(-1.5f), Window(2.5f) }, east: new[] { Door(-2f), Window(1.7f, 1.4f) }, north: new[] { Window(2f) }, pitched: true);
            markers[ObjectiveId.Security] = Cctv(hut, new Vector3(-5.2f, 0f, 0f), -90f, true);
            ChairAt(hut, new Vector3(-4.35f, 0f, 0f), -90f, true);
            P("Desk", hut, -5.2f, 0f, 2.6f, -90f);
            P("Locker", hut, 1.4f, 0f, 4.0f);
            P("Table", hut, 1.2f, 0f, -0.4f, 90f);
            CeilingLamp(hut, -1f, 3.1f, 0f);
            Med(-48.8f, 0.78f, -41.6f);
            AmmoAt(-48.7f, 0.78f, -43.2f);

            // 2. Headquarters: lobby, briefing room, codes at the back
            Transform hq = Building("Headquarters", new Vector3(38f, 0f, 36f), 28f, 18f, 3.7f, "PlasterGrey", "Tiles", "MetalRoof",
                south: new[] { Door(-8f, 1.8f), Window(-3f), Window(3f, 2.2f), Window(9.5f, 2.2f) }, north: new[] { Window(-8f), Window(0f), Window(8f) }, west: new[] { Door(4f), Window(-3f) }, east: new[] { Window(3f) });
            Wall(hq, new Vector3(-1f, 0f, 0f), false, 17.4f, 3.7f, "PlasterCream", false, 1f, Door(5f), Window(-3.5f, 2f));
            Wall(hq, new Vector3(6.5f, 0f, 1f), true, 14.7f, 3.7f, "PlasterCream", false, 1f, Door(-4.5f));
            var vault = Cctv(hq, new Vector3(13.1f, 0f, 5f), 90f, false).GetComponent<CctvComputer>();
            vault.job = HackJob.Codes; vault.objective = ObjectiveId.Intel; vault.desk.name = "Launch code computer"; markers[ObjectiveId.Intel] = vault.transform;
            ChairAt(hq, new Vector3(11.9f, 0f, 4.2f), 60f);
            for (int i = 0; i < 3; i++) { P("Desk", hq, 1.5f + i * 3.2f, 0f, 8.1f, 0f); }
            P("Locker", hq, -12.9f, 0f, -5f, -90f); P("Locker", hq, -12.9f, 0f, -3.6f, -90f);
            P("Table", hq, 5.5f, 0f, -4f); P("Table", hq, 8.1f, 0f, -4f);
            foreach (float x in new[] { 4.8f, 6.4f, 8f }) { ChairAt(hq, new Vector3(x, 0f, -5f), 0f); ChairAt(hq, new Vector3(x, 0f, -3f), 180f, x == 6.4f); }
            P("Desk", hq, -5f, 0f, -2f, 180f); ChairAt(hq, new Vector3(-5f, 0f, -1.1f), 180f, true);
            Box("Screen wall", new Vector3(13.65f, 1.8f, -4f), new Vector3(0.06f, 1.4f, 2.6f), "PaintDark", hq, false); Box("Wall screen", new Vector3(13.6f, 1.8f, -4f), new Vector3(0.03f, 1.25f, 2.4f), "Screen", hq, false);
            CeilingLamp(hq, -7f, 3.7f, -3f, 11f); CeilingLamp(hq, -7f, 3.7f, 5f, 10f); CeilingLamp(hq, 6.5f, 3.7f, -4f, 11f); CeilingLamp(hq, 7f, 3.7f, 5f, 10f);
            AssetFactory.Spawn("Radar", hq, new Vector3(9f, 3.9f, 4f), 200f);
            Box("Mast", new Vector3(-9f, 8f, 5f), new Vector3(0.16f, 8.2f, 0.16f), "PaintGrey", hq, false); Box("Mast light", new Vector3(-9f, 12.2f, 5f), Vector3.one * 0.16f, "GlowRed", hq, false);
            Med(26.4f, 1.93f, 32.3f);

            // 3. Barracks: sleeping quarters
            Transform bar = Building("Barracks", new Vector3(-54f, 0f, 46f), 24f, 10f, 3.1f, "PlasterGreen", "Planks", "MetalRoof",
                south: new[] { Door(0f, 1.7f), Window(-8f), Window(-4f), Window(4.5f), Window(8.5f) }, north: new[] { Window(-9f), Window(-3f), Window(3f), Window(9f) }, east: new[] { Door(0f) }, pitched: true);
            for (int i = 0; i < 6; i++)
            {
                float x = -10.6f + i * 3.7f;
                P("Bunk", bar, x, 0f, 3.6f);
                if (i != 1) bunks.Add((new Vector3(-54f + x, 0f, 49.6f), 0f));
                P("Locker", bar, x + 1.75f, 0f, 4.5f);
            }
            P("Bunk", bar, -10.6f, 0f, -3.6f, 180f); P("Bunk", bar, -7f, 0f, -3.6f, 180f); bunks.Add((new Vector3(-61f, 0f, 42.4f), 180f));
            P("Table", bar, 6f, 0f, -2.6f); ChairAt(bar, new Vector3(5.4f, 0f, -1.7f), 180f); ChairAt(bar, new Vector3(6.8f, 0f, -3.5f), 0f);
            CeilingLamp(bar, -6f, 3.1f, 0f, 9f, 0.45f); CeilingLamp(bar, 7f, 3.1f, 0f, 9f, 0.6f);
            Med(-47.4f, 0.8f, 43.5f);

            // 4. Mess hall: off-duty guards at the tables
            Transform mess = Building("Mess hall", new Vector3(-20f, 0f, 49f), 20f, 11f, 3.2f, "PlasterCream", "Tiles", "MetalRoof",
                south: new[] { Door(-4f, 1.8f), Window(1f, 2.2f), Window(6f, 2.2f) }, north: new[] { Window(-6f), Window(0f), Window(6f) }, west: new[] { Door(0f) }, pitched: true);
            for (int i = 0; i < 3; i++)
            {
                float x = -3f + i * 4f;
                P("Table", mess, x, 0f, 1.6f, 90f);
                ChairAt(mess, new Vector3(x - 0.95f, 0f, 1.1f), 90f, i == 0 || i == 2);
                ChairAt(mess, new Vector3(x + 0.95f, 0f, 1.7f), 270f, i == 0);
                ChairAt(mess, new Vector3(x - 0.95f, 0f, 2.3f), 90f);
            }
            P("Shelf", mess, 7.6f, 0f, -4.4f); P("Desk", mess, 9.2f, 0f, 1f, 90f); P("Locker", mess, -9.4f, 0f, -4f, -90f);
            CeilingLamp(mess, -4f, 3.2f, 0f, 10f); CeilingLamp(mess, 5f, 3.2f, 0f, 10f);
            Med(-11.3f, 0.86f, 50.4f); AmmoAt(-13f, 1.0f, 44.6f);

            // 5. Warehouse
            Transform wh = Building("Warehouse", new Vector3(52f, 0f, -42f), 30f, 20f, 6f, "MetalSheet", "Concrete", "MetalRoof",
                west: new[] { Door(0f, 4.4f, 4.2f) }, north: new[] { Door(7f, 4f, 4f), new Hole(-6f, 5f, 3.8f, 5f) }, south: new[] { Door(-10f), new Hole(3f, 6f, 3.8f, 5f) }, pitched: true);
            for (int i = 0; i < 4; i++) { P("Shelf", wh, -6f + i * 5.4f, 0f, -6.2f); if (i > 0) P("Shelf", wh, -6f + i * 5.4f, 0f, -1.4f); }
            foreach (var c in new[] { new Vector3(-9f, 0, 6.2f), new Vector3(-7.7f, 0, 6.5f), new Vector3(-8.4f, 1.22f, 6.3f), new Vector3(1f, 0, 5f), new Vector3(1.2f, 0, 6.5f), new Vector3(12f, 0, 3f), new Vector3(12.2f, 1.2f, 3.1f), new Vector3(-11f, 0, -5f) }) CrateAt(wh, c, 1.2f, c.x * 7f);
            AssetFactory.Spawn("Jeep", wh, new Vector3(6f, 0.05f, 5.4f), 200f, Solid.Mesh, true);
            P("Table", wh, 13.4f, 0f, -5f, 90f);
            Supply(new Vector3(65.4f, 0.83f, -46.8f), SupplyPickup.Kind.Weapon, 40, "Take AK-47", 70f, 2);
            Supply(new Vector3(54f, 0.05f, -35f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 180f);
            CeilingLamp(wh, -7f, 6f, 2f, 11f); CeilingLamp(wh, 6f, 6f, 2f, 11f); CeilingLamp(wh, 0f, 6f, -4f, 11f);

            // 6. Garage
            Transform gar = Building("Garage", new Vector3(18f, 0f, -48f), 20f, 13f, 4.8f, "MetalSheet", "Concrete", "MetalRoof",
                north: new[] { Door(-5f, 5f, 3.9f), Door(4.5f, 5f, 3.9f) }, east: new[] { Door(2f) }, west: new[] { Window(0f, 2.4f) }, pitched: true);
            AssetFactory.Spawn("Truck", gar, new Vector3(-5f, 0.05f, 0.4f), 0f, Solid.Mesh, true);
            P("Shelf", gar, 5.6f, 0f, -5.7f); P("Table", gar, 1.6f, 0f, -5.5f); BarrelRow(gar, new Vector3(8.8f, 0f, -4.4f), 3, false);
            Supply(new Vector3(19.6f, 0.83f, -53.4f), SupplyPickup.Kind.Weapon, 16, "Take shotgun", 80f, 3);
            CeilingLamp(gar, -5f, 4.8f, 0f, 10f); CeilingLamp(gar, 5f, 4.8f, 0f, 10f);

            // 7. Infirmary, by the hole in the fence
            Transform inf = Building("Infirmary", new Vector3(-62f, 0f, 6f), 12f, 8f, 3f, "PlasterCream", "Tiles", "MetalRoof",
                south: new[] { Door(2f), Window(-3f) }, north: new[] { Window(-2f), Window(3f) }, east: new[] { Window(0f) }, pitched: true);
            P("Bunk", inf, -4.7f, 0f, 2.2f); P("Bunk", inf, -2.4f, 0f, 2.2f); P("Locker", inf, 1f, 0f, 3.5f); P("Desk", inf, 4.8f, 0f, 0.5f, 90f); ChairAt(inf, new Vector3(3.9f, 0f, 0.5f), 90f);
            CeilingLamp(inf, 0f, 3f, 0f, 9f, 0.8f);
            Med(-57.3f, 0.84f, 5.8f, 2); Med(-57.2f, 0.84f, 7.1f); AmmoAt(-62f, 1.92f, 9.5f);

            // 8. Communications
            Transform com = Building("Communications", new Vector3(64f, 0f, 18f), 11f, 9f, 3.2f, "Concrete", "Tiles", "MetalRoof",
                south: new[] { Door(-2.5f), Window(2.5f) }, west: new[] { Window(0f) }, north: new[] { Window(2f) });
            for (int i = 1; i < 3; i++) P("Desk", com, 5f, 0f, -2.6f + i * 2.4f, 90f);
            var siren = Cctv(com, new Vector3(5f, 0f, -2.6f), 90f, false).GetComponent<CctvComputer>(); siren.job = HackJob.Alarm; siren.desk.name = "Alarm computer";
            ChairAt(com, new Vector3(4f, 0f, -0.2f), 90f, true);
            CeilingLamp(com, 0f, 3.2f, 0f, 9f);
            Med(67.4f, 0.84f, 20.6f);
            var dish = AssetFactory.Spawn("Radar", level, new Vector3(74f, 0f, 24f), 30f, Solid.Mesh, true, null, null, 1.7f);
            var spin = dish.Find("Dish").gameObject.AddComponent<Sweep>(); spin.speed = 16f;

            // 9. Fuel depot: the demolition target
            Transform fuel = Group("Fuel depot", new Vector3(4f, 0f, 40f));
            Box("Pad", new Vector3(0f, 0.05f, 0f), new Vector3(18f, 0.1f, 10f), "Concrete", fuel);
            var burn = new List<Renderer>();
            foreach (float x in new[] { -5.4f, 0f, 5.4f }) burn.AddRange(AssetFactory.Spawn("FuelTank", fuel, new Vector3(x, 0.1f, 1f), x * 12f, Solid.Mesh, true).GetComponentsInChildren<Renderer>());
            AssetFactory.Spawn("Pump", fuel, new Vector3(0f, 0.1f, -3f), 0f, Solid.Box, true);
            Transform plant = Group("Plant charge here", new Vector3(-0.1f, 1.0f, -3.42f), fuel);
            var bomb = plant.gameObject.AddComponent<ObjectiveInteractable>();
            bomb.objective = ObjectiveId.Charge;
            bomb.prompt = "Plant explosive charge";
            bomb.holdTime = 0f;
            bomb.blastRadius = 13f;
            bomb.burnable = burn.ToArray();
            bomb.burntMaterial = AssetFactory.Get("Burnt");
            Transform charge = Group("Charge", Vector3.zero, plant);
            Box("Block", Vector3.zero, new Vector3(0.32f, 0.22f, 0.12f), "PolymerTan", charge, false);
            Box("Tape", Vector3.zero, new Vector3(0.05f, 0.23f, 0.125f), "Rubber", charge, false);
            Box("Timer", new Vector3(0.06f, 0.02f, -0.065f), new Vector3(0.13f, 0.07f, 0.02f), "GlowRed", charge, false);
            bomb.charge = charge.gameObject;
            var fire = Group("Fire light", new Vector3(0f, 3.5f, 0f), plant).gameObject;
            var fl = fire.AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(1f, 0.5f, 0.18f); fl.range = 42f; fl.intensity = 90f; fl.enabled = false;
            bomb.fire = fl;
            bomb.fireSound = Loop(fire.transform, "Fire", 0.8f, 45f);
            bomb.fireSound.playOnAwake = false;
            markers[ObjectiveId.Charge] = plant;

            // 10. Guard house. The east room is shut: the reaction force waits there and comes out through the shutter.
            Transform gh = Building("Guard house", new Vector3(-20f, 0f, 92f), 18f, 12f, 3.4f, "PlasterGreen", "Concrete", "MetalRoof",
                south: new[] { Door(-6f, 1.6f), Window(-2.6f, 1.8f), Door(4.5f, 3.4f, 2.7f) }, north: new[] { Window(-5f) }, west: new[] { Window(1f) });
            Wall(gh, new Vector3(0f, 0f, 0f), false, 11.4f, 3.4f, "PlasterCream", false, 1f);
            var shut = Box("Shutter", new Vector3(4.5f, 1.35f, -5.85f), new Vector3(3.4f, 2.7f, 0.08f), "MetalSheet", gh, true, 0, 0f, true);
            shut.AddComponent<NavIgnore>();
            shutter = shut.transform;
            Box("Shutter box", new Vector3(4.5f, 2.86f, -6.16f), new Vector3(3.7f, 0.34f, 0.34f), "PaintDark", gh, false);
            Box("Shutter sign", new Vector3(4.5f, 3.2f, -6.02f), new Vector3(2.2f, 0.26f, 0.04f), "PaintYellow", gh, false);
            force.Clear();
            foreach (var (x, z) in new[] { (3.6f, -2.2f), (5.6f, -1.2f), (3.4f, 0.6f), (5.8f, 1.8f) }) force.Add(Group("Reaction force", new Vector3(x, 0.05f, z), gh, 180f));
            P("Locker", gh, 2f, 0f, 5.4f); P("Locker", gh, 4f, 0f, 5.4f); P("Bunk", gh, -7.6f, 0f, 3.6f); P("Bunk", gh, -5.2f, 0f, 3.6f); P("Table", gh, -4f, 0f, -1.6f);
            ChairAt(gh, new Vector3(-4.6f, 0f, -0.7f), 180f); ChairAt(gh, new Vector3(-3.2f, 0f, -2.5f), 0f);
            CeilingLamp(gh, -4.5f, 3.4f, 0f, 10f); CeilingLamp(gh, 4.5f, 3.4f, 0f, 9f);
            Med(-24.4f, 0.8f, 90.6f); AmmoAt(-23.4f, 0.8f, 90.3f);

            // 11. Data centre: CCTV runs from here
            Transform dc = Building("Data centre", new Vector3(44f, 0f, 94f), 22f, 14f, 3.6f, "PlasterGrey", "Tiles", "MetalRoof",
                south: new[] { Door(-6f, 1.8f), Window(1.5f), Window(7f) }, west: new[] { Door(2f) }, north: new[] { Window(-7f), Window(6f) });
            for (int i = 0; i < 7; i++) { P("ServerRack", dc, -2.4f + i * 1.15f, 0f, 4.6f); P("ServerRack", dc, -2.4f + i * 1.15f, 0f, 1.4f, 180f); }
            Cctv(dc, new Vector3(10.1f, 0f, -3.6f), 90f, false);
            ChairAt(dc, new Vector3(9.1f, 0f, -3.6f), 90f);
            P("Desk", dc, 3f, 0f, -6f, 180f); P("Desk", dc, -9.9f, 0f, -3f, -90f); P("Locker", dc, -8f, 0f, 6.4f);
            CeilingLamp(dc, -6f, 3.6f, 0f, 11f); CeilingLamp(dc, 5f, 3.6f, -3f, 11f); CeilingLamp(dc, 2f, 3.6f, 3f, 9f);
            Loop(Group("Server hum", new Vector3(1f, 1f, 3f), dc), "Generator", 0.16f, 12f);
            Med(34.3f, 0.84f, 90.2f);

            // 12. Power station: cut the lights
            Transform pw = Building("Power station", new Vector3(112f, 0f, 60f), 14f, 12f, 4.4f, "MetalSheet", "Concrete", "MetalRoof",
                west: new[] { Door(1f, 3.4f, 3.2f) }, south: new[] { Door(-4f), Window(2f) }, pitched: true);
            foreach (float z in new[] { -2.6f, 0.6f, 3.8f }) Loop(Group("Hum", Vector3.up, AssetFactory.Spawn("Generator", pw, new Vector3(1.2f, 0.05f, z), 90f, Solid.Box, true)), "Generator", 0.3f, 20f);
            var grid = Cctv(pw, new Vector3(6.2f, 0f, 3.2f), 90f, false).GetComponent<CctvComputer>();
            grid.job = HackJob.Lights; grid.desk.name = "Power computer"; markers[ObjectiveId.Lamps] = grid.transform;
            P("Shelf", pw, 4.6f, 0f, -5.2f); BarrelRow(pw, new Vector3(-5.8f, 0f, 4.4f), 4, false);
            CeilingLamp(pw, -3f, 4.4f, 0f, 10f); CeilingLamp(pw, 4f, 4.4f, 1f, 10f);

            // 13. Armoury: machine gun and ammunition
            Transform arm = Building("Armoury", new Vector3(110f, 0f, -38f), 16f, 12f, 3.4f, "Concrete", "Concrete", "MetalRoof",
                west: new[] { Door(0f, 1.8f) }, north: new[] { Door(4f) });
            P("Shelf", arm, -2f, 0f, -5.2f); P("Shelf", arm, 2f, 0f, -5.2f); P("Table", arm, 6.6f, 0f, -1f, 90f); P("Table", arm, 0f, 0f, 0.6f);
            foreach (var c in new[] { new Vector3(-6.4f, 0f, 4.6f), new Vector3(-5f, 0f, 4.8f), new Vector3(-6.2f, 1.1f, 4.7f) }) CrateAt(arm, c, 1.1f, c.x * 9f);
            Supply(new Vector3(116.6f, 0.83f, -39.2f), SupplyPickup.Kind.Weapon, 100, "Take machine gun", 80f, 4);
            Supply(new Vector3(116.6f, 0.83f, -40.4f), SupplyPickup.Kind.Weapon, 64, "Take submachine gun", 80f, 5);
            Supply(new Vector3(113.6f, 0.05f, -34f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 180f);
            AmmoAt(110.4f, 0.83f, -37.4f); Med(109.5f, 0.83f, -37.4f, 2);
            CeilingLamp(arm, -4f, 3.4f, 0f, 9f); CeilingLamp(arm, 4f, 3.4f, 0f, 9f);

            // 14. Officers' quarters
            Transform off = Building("Officers' quarters", new Vector3(-62f, 0f, 95f), 18f, 10f, 3.1f, "PlasterCream", "Planks", "MetalRoof",
                south: new[] { Door(0f, 1.6f), Window(-5.5f), Window(5.5f) }, north: new[] { Window(-5f), Window(5f) }, east: new[] { Door(-1f) }, pitched: true);
            Wall(off, new Vector3(0f, 0f, 1.4f), true, 17.4f, 3.1f, "PlasterCream", false, 1f, Door(-5f), Door(5f));
            P("Bunk", off, -7.6f, 0f, 3.2f); P("Bunk", off, 7.6f, 0f, 3.2f); P("Desk", off, -2.4f, 0f, 4.2f); P("Desk", off, 2.4f, 0f, 4.2f); P("Locker", off, -8.3f, 0f, -2f, -90f); P("Table", off, 5f, 0f, -1.6f);
            ChairAt(off, new Vector3(4.4f, 0f, -0.7f), 180f); ChairAt(off, new Vector3(5.8f, 0f, -2.5f), 0f); ChairAt(off, new Vector3(-2.4f, 0f, 3.2f), 0f);
            CeilingLamp(off, -4f, 3.1f, -1.6f, 9f); CeilingLamp(off, 5f, 3.1f, -1.6f, 9f); CeilingLamp(off, 0f, 3.1f, 3.4f, 8f, 0.7f);
            Med(-56.6f, 0.8f, 93.4f); AmmoAt(-64.9f, 0.82f, 99.1f);

            // 15. Laboratory: guard tracking computer
            Transform lab = Building("Laboratory", new Vector3(110f, 0f, 98f), 18f, 14f, 3.5f, "PlasterGrey", "Tiles", "MetalRoof",
                west: new[] { Door(-2f, 1.8f), Window(3.5f) }, south: new[] { Window(-4f, 2.2f), Window(4f, 2.2f) }, north: new[] { Window(0f, 2.2f) }, east: new[] { Window(-3f) });
            foreach (float x in new[] { -3.4f, 1.6f }) foreach (float z in new[] { -2.6f, 2.4f }) P("Table", lab, x, 0f, z);
            for (int i = 0; i < 3; i++) P("ServerRack", lab, 3.4f + i * 1.1f, 0f, 6.1f);
            var radios = Cctv(lab, new Vector3(8.1f, 0f, 1f), 90f, false).GetComponent<CctvComputer>(); radios.job = HackJob.Tracker; radios.desk.name = "Guard tracker computer";
            ChairAt(lab, new Vector3(7.0f, 0f, 2.35f), 60f); P("Locker", lab, -8.4f, 0f, 5f, -90f); P("Shelf", lab, -3f, 0f, 6.3f);
            CeilingLamp(lab, -4f, 3.5f, 0f, 11f); CeilingLamp(lab, 5f, 3.5f, 0f, 11f);
            Med(111.8f, 0.83f, 100.4f, 2);

            // 16. Storage hall in the west
            Transform st = Building("Storage hall", new Vector3(-97f, 0f, -30f), 14f, 18f, 5f, "MetalSheet", "Concrete", "MetalRoof",
                east: new[] { Door(1f, 4f, 3.6f) }, south: new[] { Door(-3f) }, north: new[] { new Hole(0f, 4f, 3.2f, 4.2f) }, pitched: true);
            for (int i = 0; i < 3; i++) P("Shelf", st, -6.2f, 0f, -5.4f + i * 4.6f, 90f);
            foreach (var c in new[] { new Vector3(-1f, 0f, 6.4f), new Vector3(0.4f, 0f, 6.7f), new Vector3(-0.4f, 1.2f, 6.5f), new Vector3(2f, 0f, -6f), new Vector3(3.4f, 0f, -5.8f), new Vector3(-2f, 0f, -1f) }) CrateAt(st, c, 1.2f, c.x * 11f);
            CeilingLamp(st, -1f, 5f, -4f, 11f); CeilingLamp(st, -1f, 5f, 4f, 11f);
            AmmoAt(-99f, 1.22f, -31f); Med(-97.4f, 2.42f, -23.5f);

            // The missile
            Transform pad = Group("Missile pad", new Vector3(72f, 0f, 100f));
            AssetFactory.Spawn("Missile", pad, new Vector3(0f, 0.02f, 0f), 180f, Solid.Mesh, true);
            Box("Pad", new Vector3(0f, 0.03f, 0f), new Vector3(12f, 0.06f, 12f), "Concrete", pad);
            foreach (float s in new[] { -1f, 1f }) Lamp("Flood", pad, new Vector3(s * 5.4f, 0.6f, -5.4f), Quaternion.LookRotation(new Vector3(-s * 5.4f, 6.4f, 5.4f)).eulerAngles, new Color(0.9f, 0.95f, 1f), 260f, 22f, 55f, s < 0f);
            foreach (float s in new[] { -1f, 1f }) Box("Flood housing", new Vector3(s * 5.6f, 0.35f, -5.6f), new Vector3(0.5f, 0.5f, 0.4f), "PaintDark", pad);

            // Security cameras
            CameraUnit(new Vector3(40.5f, 3.1f, 86.95f), 180f);
            CameraUnit(new Vector3(101.95f, 2.9f, -35.2f), 270f);
            CameraUnit(new Vector3(-17.6f, 3f, 85.95f), 180f);
            CameraUnit(new Vector3(32.5f, 3.2f, 26.95f), 180f);
            CameraUnit(new Vector3(36.95f, 4.6f, -37.4f), 270f);
            CameraUnit(new Vector3(-43.95f, 2.75f, -40.2f), 90f);
            CameraUnit(new Vector3(-20.5f, 2.9f, 43.45f), 180f);
        }

        static void CrateAt(Transform parent, Vector3 basePos, float size, float yaw = 0f) => AssetFactory.Spawn("WoodCrate", parent, basePos, yaw, Solid.Box, false, null, null, size);

        static void Container(Transform parent, float x, float z, float yaw, string color, float y = 0f) =>
            AssetFactory.Spawn("Container", parent, new Vector3(x, y, z), yaw, Solid.Box, true, new Dictionary<string, string> { { "Container", color } });

        static void BarrelRow(Transform parent, Vector3 at, int count, bool explosive)
        {
            var rng = new System.Random((int)(at.x * 31 + at.z * 7));
            for (int i = 0; i < count; i++)
            {
                Vector3 p = at + new Vector3((i % 2) * 0.68f, 0f, (i / 2) * 0.68f + (i % 2) * 0.2f);
                var t = AssetFactory.Spawn("ExplosiveBarrel", parent, p, rng.Next(360), Solid.None, true, explosive ? null : new Dictionary<string, string> { { "BarrelRed", "PaintBlue" }, { "PaintYellow", "PaintGrey" } });
                var c = t.gameObject.AddComponent<CapsuleCollider>();
                c.radius = 0.29f; c.height = 0.9f; c.center = Vector3.up * 0.44f; c.sharedMaterial = AssetFactory.MetalPhysics;
                if (explosive) t.gameObject.AddComponent<ExplosiveBarrel>();
                else t.name = "Barrel";
            }
        }

        static void Yard()
        {
            Transform y = Group("Yard", Vector3.zero);
            Container(y, -14f, -18f, 0f, "ContainerRed"); Container(y, -17f, -18f, 0f, "ContainerBlue"); Container(y, -15.4f, -18.3f, 3f, "ContainerGreen", 2.6f);
            Container(y, -22f, -27f, 90f, "ContainerGreen"); Container(y, 13f, -20f, 90f, "ContainerBlue"); Container(y, 13f, -23f, 88f, "ContainerRed");
            Container(y, -34f, 14f, 20f, "ContainerBlue"); Container(y, 14f, 14f, 90f, "ContainerGreen"); Container(y, 21f, 14.4f, 90f, "ContainerRed");
            Container(y, 74f, -22f, 0f, "ContainerRed"); Container(y, -70f, -26f, 90f, "ContainerGreen");
            void V(string m, float x, float z, float yaw) => AssetFactory.Spawn(m, y, new Vector3(x, 0f, z), yaw, Solid.Mesh, true);
            V("Truck", -28f, -52f, 90f); V("Truck", 33f, -16f, 180f); V("Truck", 39f, -16f, 176f); V("Jeep", 45f, -15f, 185f); V("Truck", 72f, 40f, 15f);
            V("Jeep", -34f, 38f, 100f); V("Jeep", 14f, 28f, 40f); V("Jeep", 9f, -134f, -30f);
            Container(y, -96f, 14f, 8f, "ContainerRed"); Container(y, -99f, 40f, 90f, "ContainerBlue"); Container(y, -92f, 92f, 0f, "ContainerGreen"); Container(y, 28f, 116f, 90f, "ContainerRed"); Container(y, 35f, 116.4f, 90f, "ContainerBlue");
            Container(y, 104f, 24f, 0f, "ContainerGreen"); Container(y, 107f, 24.5f, 2f, "ContainerRed"); Container(y, 118f, -18f, 90f, "ContainerBlue"); Container(y, 98f, 118f, 90f, "ContainerGreen"); Container(y, 60f, 66f, 90f, "ContainerBlue");
            V("Truck", -8f, 81f, 0f); V("Jeep", -28f, 80f, 70f); V("Truck", 102f, 44f, 90f); V("Jeep", 100f, -28f, 20f); V("Jeep", -76f, 86f, 130f); V("Truck", 26f, 100f, 175f); V("Jeep", 114f, 14f, 200f);
            foreach (var (x, z, s) in new[] { (-104f, 25f, 1.3f), (-102.6f, 25.6f, 1.1f), (-98f, 2f, 1.3f), (-92f, 60f, 1.2f), (-76f, 118f, 1.3f), (-74.6f, 118.5f, 1.1f), (-64f, 116f, 1.2f), (-44f, 104f, 1.3f), (-34f, 116f, 1.2f), (4f, 108f, 1.3f), (5.4f, 108.4f, 1.1f), (20f, 122f, 1.2f), (54f, 118f, 1.3f), (90f, 92f, 1.2f), (122f, 58f, 1.3f), (123f, 70f, 1.2f), (124f, 86f, 1.3f), (100f, 8f, 1.2f), (64f, -61f, 1.3f), (56f, -62f, 1.1f), (118f, -52f, 1.2f), (96f, -50f, 1.3f), (-2f, 92f, 1.2f), (62f, 80f, 1.2f), (30f, 76f, 1.2f), (-46f, 80f, 1.2f),
                                              (-72f, 25f, 1.3f), (-70.4f, 25.6f, 1.1f), (-66f, 18f, 1.2f), (-44f, 20f, 1.3f), (-42.6f, 20.4f, 1.1f), (-46f, -20f, 1.3f), (-44f, -5f, 1.2f), (-30f, -8f, 1.3f), (-28.6f, -8.5f, 1.2f),
                                              (6f, -9f, 1.3f), (7.4f, -9.2f, 1.1f), (-7f, 12f, 1.3f), (26f, 20f, 1.2f), (56f, -14f, 1.3f), (57.4f, -14.4f, 1.1f), (-62f, -20f, 1.2f), (-10f, 30f, 1.3f), (50f, 12f, 1.2f), (28f, -28f, 1.3f), (-38f, 58f, 1.2f), (20f, 58f, 1.3f), (-14f, -46f, 1.3f), (-12.6f, -46.4f, 1.2f) })
                CrateAt(y, new Vector3(x, 0f, z), s, x * 13f + z);
            CrateAt(y, new Vector3(-30f, 1.3f, -8f), 1f, 40f); CrateAt(y, new Vector3(-71.6f, 1.3f, 25.1f), 0.9f, 10f);
            void Bags(float x, float z, float yaw) => AssetFactory.Spawn("Sandbags", y, new Vector3(x, 0f, z), yaw, Solid.Box);
            Bags(-8f, -62f, 0f); Bags(8f, -62f, 0f); Bags(78f, -8f, 90f); Bags(78f, 8f, 90f); Bags(-6f, -4.8f, 15f); Bags(20f, 5.6f, 0f); Bags(28f, 22f, 0f); Bags(-52f, 34f, 0f); Bags(-40f, -30f, 90f); Bags(-5f, -124f, 0f); Bags(6f, -140f, 0f); Bags(40f, 8f, 20f); Bags(126f, -8f, 90f); Bags(126f, 8f, 90f); Bags(-24f, 80f, 0f); Bags(40f, 84f, 0f); Bags(98f, 52f, 90f); Bags(72f, 83f, 0f); Bags(-68f, 87f, 0f); Bags(-90f, -14f, 90f); Bags(100f, -45f, 90f);
            void Red(float x, float z, int n) => BarrelRow(y, new Vector3(x, 0f, z), n, true);
            Red(-19.6f, -13f, 4); Red(30.8f, -21f, 3); Red(-5.6f, 34f, 3); Red(13f, 36f, 4); Red(35f, -30f, 3); Red(-33f, -48f, 2); Red(48f, 9f, 2); Red(-42f, 33f, 2); Red(70f, 32f, 2); Red(5.6f, -127f, 2); Red(26f, -36.5f, 3); Red(-90f, 24f, 3); Red(-6f, 98f, 3); Red(104f, 52f, 3); Red(56f, 108f, 2); Red(119f, -30f, 2); Red(-52f, 88f, 2); Red(98f, 90f, 2); Red(-80f, 74.6f, 2); Red(-9f, -64.4f, 1);
            BarrelRow(y, new Vector3(-66f, 0f, -38f), 4, false); BarrelRow(y, new Vector3(60f, 0f, 6.4f), 3, false);
            foreach (var (x, z, yaw) in new[] { (-32f, 8f, 90f), (56f, 28f, 0f) })
            {
                var g = AssetFactory.Spawn("Generator", y, new Vector3(x, 0f, z), yaw, Solid.Box, true);
                Loop(Group("Hum", Vector3.up, g), "Generator", 0.45f, 22f);
            }
            Supply(new Vector3(-26f, 0f, -33f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 30f);
            Supply(new Vector3(26f, 0f, 24.6f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", -20f);
            Supply(On(-79f, -118f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 110f);

            Supply(new Vector3(-94f, 0f, 78f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 90f);
            Supply(new Vector3(88f, 0f, 78f), SupplyPickup.Kind.SupplyBox, 0, "Refill all ammo", 0f);
            // A few old trees left standing inside the fence
            foreach (var (x, z, n, s) in new[] { (-98f, 72f, "SpruceA", 0.9f), (-92f, 108f, "PineA", 1f), (-82f, 122f, "SpruceB", 0.95f), (-48f, 122f, "PineB", 0.9f), (-12f, 118f, "SpruceC", 0.9f), (8f, 120f, "PineC", 1f), (108f, 78f, "PineA", 0.9f), (122f, 34f, "SpruceA", 0.85f), (120f, 108f, "SpruceB", 0.9f), (-100f, 100f, "SaplingA", 1f), (-60f, 78.5f, "SaplingB", 1f), (104f, 80f, "SaplingA", 1f), (-78f, -52f, "SpruceC", 0.9f), (-94f, -8f, "PineB", 0.9f), (112f, -10f, "SaplingB", 1f) })
            {
                var tree = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/" + n + ".prefab"), y)).transform;
                tree.SetPositionAndRotation(new Vector3(x, -0.08f, z), Quaternion.Euler(0f, x * 17f, 0f));
                tree.localScale = Vector3.one * s;
            }

            // Checkpoint on the south road
            Transform hut = Building("Checkpoint", new Vector3(12f, 0f, -130f), 6f, 5f, 2.8f, "PlasterGreen", "Concrete", "MetalRoof", west: new[] { Door(-1f), Window(1.2f, 1.2f) }, south: new[] { Window(0f, 2f) }, north: new[] { Window(0f, 2f) }, pitched: true);
            AssetFactory.Spawn("Desk", hut, new Vector3(2.3f, 0f, 0f), 90f, Solid.Box);
            CeilingLamp(hut, 0f, 2.8f, 0f, 7f);
            Med(14.3f, 0.84f, -129f);
            AssetFactory.Spawn("Barrier", y, new Vector3(-2.6f, 0f, -133f), 0f, Solid.Mesh); AssetFactory.Spawn("Barrier", y, new Vector3(2.6f, 0f, -126f), 0f, Solid.Mesh);
        }

        static void LampPost(float x, float z, float yaw)
        {
            Transform t = AssetFactory.Spawn("LampPost", level, On(x, z), yaw);
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            c.radius = 0.09f; c.height = 5.6f; c.center = Vector3.up * 2.8f; c.sharedMaterial = AssetFactory.MetalPhysics;
            Transform bulb = t.Find("Bulb");
            var head = Group("Lamp head", bulb.localPosition, t);
            bulb.SetParent(head, true);
            var bc = head.gameObject.AddComponent<BoxCollider>();
            bc.center = Vector3.up * 0.07f;
            bc.size = new Vector3(0.32f, 0.2f, 0.72f);
            var l = Lamp("Light", head, new Vector3(0f, -0.1f, 0f), new Vector3(90f, 0f, 0f), new Color(1f, 0.79f, 0.5f), 135f, 17f, 118f, true);
            Reveal(head.gameObject, l, bulb.GetComponent<Renderer>(), 1.5f, true);
        }

        static void Lamps()
        {
            foreach (var (x, z, yaw) in new[] { (-8f, -65f, 90f), (8f, -65f, -90f), (-6f, -34f, 90f), (-6f, -6f, 0f), (22f, -6f, 0f), (36f, -6f, 0f), (50f, -6f, 0f), (79f, -7f, 0f), (-26f, 30f, 180f), (-54f, 36f, 180f), (12f, 30f, 0f), (28f, 23f, 0f), (-36f, -36f, 90f), (6.5f, -124f, -90f), (64f, 9f, 180f), (-70f, 67.5f, 0f), (-36f, 67.5f, 0f), (0f, 76.5f, 180f), (44f, 76.5f, 180f), (78f, 67.5f, 0f), (87.5f, 30f, 90f), (97f, 58f, -90f), (110f, -6f, 0f), (128f, -7f, 0f), (-82f, 14f, 90f), (-10.5f, 84f, 180f), (98f, -34f, -90f) })
                LampPost(x, z, yaw);
            WallLamp(new Vector3(30f, 2.95f, 27f), 180f);
            WallLamp(new Vector3(-54f, 2.75f, 41f), 180f);
            WallLamp(new Vector3(-24f, 2.8f, 43.5f), 180f);
            WallLamp(new Vector3(-44f, 2.7f, -44f), 90f);
            WallLamp(new Vector3(37f, 4.8f, -42f), 270f);
            WallLamp(new Vector3(61.5f, 2.8f, 13.5f), 180f);
            WallLamp(new Vector3(13f, 4.4f, -41.5f), 0f);
            WallLamp(new Vector3(-26f, 3f, 86f), 180f);
            WallLamp(new Vector3(38f, 3.1f, 87f), 180f);
            WallLamp(new Vector3(105f, 3.9f, 61f), 270f);
            WallLamp(new Vector3(102f, 2.9f, -38f), 270f);
            WallLamp(new Vector3(-62f, 2.75f, 90f), 180f);
            WallLamp(new Vector3(101f, 3f, 96f), 270f);
            WallLamp(new Vector3(-90f, 4.4f, -29f), 90f);
        }

        // ================================================================ weather

        static readonly (float x0, float x1, float z0, float z1)[] Roads =
        {
            (-3.2f, 3.2f, -246f, -70f), (-38f, 44f, -253f, -247f), (-3.6f, 3.6f, -66f, -6f), (-60f, 160f, -3.6f, 3.6f), (-96f, 90f, 69f, 75f), (89f, 95f, 3f, 73f), (-88.5f, -83.5f, -2f, 70f), (26f, 66f, -22f, -10f), (-92f, 112f, 128f, 134f), (-42.5f, -37.5f, 75f, 128f)
        };

        static void Rain()
        {
            Physics.SyncTransforms();
            var go = new GameObject("Weather");
            go.transform.SetParent(level, false);
            var w = go.AddComponent<Weather>();
            w.streaks = AssetFactory.Get("Rain");
            w.splashes = AssetFactory.Get("Splash");
            w.moon = moonlight;
            AudioClip S(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Resources/Sounds/" + n + ".wav");
            w.rainOutside = S("RainOutside"); w.rainOnRoof = S("RainRoof"); w.thunder = S("Thunder");

            var gun = new GameObject("Moonlight on your gun").AddComponent<Light>();
            gun.transform.SetParent(go.transform, false);
            gun.type = LightType.Directional;
            gun.transform.rotation = moonlight.transform.rotation;
            gun.color = moonlight.color;
            gun.intensity = 0.7f;
            gun.shadows = LightShadows.None;
            w.gunMoon = gun;

            // Where does the rain stop? Measured from above, once.
            const int Res = 2048;
            const float X = -180f, Z = -310f, Size = 524f;
            var data = new ushort[Res * Res];
            roofHeights = new float[Res * Res];
            for (int z = 0; z < Res; z++)
                for (int x = 0; x < Res; x++)
                {
                    float y = 0f;
                    if (Physics.Raycast(new Vector3(X + (x + 0.5f) / Res * Size, 120f, Z + (z + 0.5f) / Res * Size), Vector3.down, out RaycastHit hit, 200f, Layers.Solid, QueryTriggerInteraction.Ignore)) y = hit.point.y;
                    data[z * Res + x] = Mathf.FloatToHalf(y);
                    roofHeights[z * Res + x] = y;
                }
            var tex = new Texture2D(Res, Res, TextureFormat.RHalf, false, true) { name = "Roof height", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixelData(data, 0);
            tex.Apply(false, false);
            string path = Root + "/Generated/RoofHeight.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            w.roofs = tex;
            w.roofArea = new Vector4(X, Z, Size, Size);
            w.Publish();

            // Puddles: on the roads, near lamps where they catch the light, and in the dirt.
            var rng = new System.Random(77);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var spots = new List<Vector4>();
            bool Try(float x, float z, float r)
            {
                if (!Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out RaycastHit hit, 100f, Layers.Solid, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y) > 0.12f) return false;
                foreach (var h in Holes) if (new Vector2(x - h.x, z - h.y).magnitude < 4f) return false;
                foreach (var o in spots) if (new Vector2(x - o.x, z - o.z).magnitude < r + o.w + 0.4f) return false;
                bool road = false;
                foreach (var q in Roads)
                {
                    bool inside = x > q.x0 && x < q.x1 && z > q.z0 && z < q.z1;
                    if (inside) road = true;
                    if (!inside && x > q.x0 - r && x < q.x1 + r && z > q.z0 - r && z < q.z1 + r) return false; // not across a kerb
                }
                if (road) foreach (var q in Roads) if (x > q.x0 && x < q.x1 && z > q.z0 && z < q.z1) r = Mathf.Min(r, x - q.x0 + 0.4f, q.x1 - x + 0.4f, z - q.z0 + 0.4f, q.z1 - z + 0.4f);
                if (r < 0.5f) return false;
                spots.Add(new Vector4(x, road ? 0.046f : Y(x, z) + 0.022f, z, r));
                return true;
            }
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (l.type != LightType.Spot || l.name != "Light" || l.transform.position.y < 2f) continue;
                Vector3 c = l.transform.position;
                for (int i = 0, made = 0; i < 14 && made < 2; i++) { float a = R(0f, 6.28f), d = R(1.8f, 6.5f); if (Try(c.x + Mathf.Cos(a) * d, c.z + Mathf.Sin(a) * d, R(0.9f, 2.1f))) made++; }
            }
            foreach (var q in Roads)
            {
                int n = Mathf.RoundToInt((q.x1 - q.x0) * (q.z1 - q.z0) / 46f);
                for (int i = 0; i < n; i++) Try(R(q.x0 + 0.7f, q.x1 - 0.7f), R(q.z0 + 0.7f, q.z1 - 0.7f), R(0.8f, 2.4f));
            }
            for (int i = 0; i < 150; i++) Try(R(West + 4f, East - 4f), R(South + 4f, North - 4f), R(0.7f, 1.9f));
            for (int i = 0; i < 40; i++) Try(R(SX0 + 4f, SX1 - 4f), R(SZ0 + 4f, SZ1 - 4f), R(0.7f, 1.9f));

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var info = new List<Vector2>(); var t = new List<int>();
            foreach (var s in spots)
            {
                float yaw = R(0f, 6.28f), seed = R(0f, 60f);
                Vector3 a = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * s.w, b = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)) * s.w;
                int k = v.Count;
                foreach (var (i, j) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) }) { v.Add(new Vector3(s.x, s.y, s.z) + (a * i + b * j) * 1.25f); uv.Add(new Vector2(i, j) * 1.25f); info.Add(new Vector2(seed, s.w)); }
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = "Puddles" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, info); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            string mp = Root + "/Generated/Puddles.asset";
            AssetDatabase.DeleteAsset(mp);
            AssetDatabase.CreateAsset(mesh, mp);
            var water = new GameObject("Puddles");
            water.transform.SetParent(level, false);
            water.layer = 1;
            water.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = water.AddComponent<MeshRenderer>();
            mr.sharedMaterial = AssetFactory.Get("Puddle");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var mirror = water.AddComponent<PlanarReflection>();
            mirror.water = mr;
            mirror.puddles = spots.ToArray();
            report.AppendLine("puddles: " + spots.Count);
        }

        static float[] roofHeights;

        /// Life on the surfaces: tyre tracks, cracks, oil, mud from the wheels, old paint, water stains on walls,
        /// drops off the roof edges, smoke from stove pipes and a few leaves in the wind.
        static void Marks()
        {
            Physics.SyncTransforms();
            var rng = new System.Random(303);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var k = new List<Vector2>(); var t = new List<int>();
            const float Road = 0.0415f;
            // cell: number in the 4 x 4 picture, counted from the top left
            void Quad(Vector3 at, Vector3 right, Vector3 up, int cell, float strength)
            {
                int n = v.Count;
                float u0 = (cell % 4) * 0.25f, v0 = 0.75f - (cell / 4) * 0.25f;
                foreach (var (i, j) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                {
                    v.Add(at + right * i + up * j);
                    uv.Add(new Vector2(u0 + (0.004f + 0.242f * (i * 0.5f + 0.5f)), v0 + (0.004f + 0.242f * (j * 0.5f + 0.5f))));
                    k.Add(new Vector2(strength, 0f));
                }
                t.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
            }
            void Floor(float x, float z, float size, float yaw, int cell, float strength, float y = Road)
            {
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                Quad(new Vector3(x, y, z), q * Vector3.right * size, q * Vector3.forward * size, cell, strength);
            }
            bool Open(float x, float z) => Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out RaycastHit hit, 100f, Layers.Solid, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y) < 0.12f;

            foreach (var q in Roads)
            {
                float w = q.x1 - q.x0, d = q.z1 - q.z0, area = w * d;
                for (int i = 0; i < area / 34f; i++) { float x = R(q.x0 + 1f, q.x1 - 1f), z = R(q.z0 + 1f, q.z1 - 1f); if (Open(x, z)) Floor(x, z, R(0.9f, 1.9f), R(0f, 360f), rng.Next(0, 4), R(0.55f, 0.95f)); }
                for (int i = 0; i < area / 120f; i++) { float x = R(q.x0 + 1f, q.x1 - 1f), z = R(q.z0 + 1f, q.z1 - 1f); if (Open(x, z)) Floor(x, z, R(0.4f, 1.1f), R(0f, 360f), rng.Next(4, 7), R(0.4f, 0.85f)); }
                for (int i = 0; i < area / 170f; i++) { float x = R(q.x0 + 1f, q.x1 - 1f), z = R(q.z0 + 1f, q.z1 - 1f); if (Open(x, z)) Floor(x, z, R(1f, 1.6f), R(0f, 360f), 15, 0.8f); }
                // Mud carried over the edges hides the straight line where the asphalt stops.
                bool along = d > w;
                float length = along ? d : w;
                for (float s = 1f; s < length - 1f; s += R(1.7f, 4.2f))
                    for (int side = 0; side < 2; side++)
                    {
                        if (rng.NextDouble() < 0.25) continue;
                        float x = along ? (side == 0 ? q.x0 : q.x1) : q.x0 + s, z = along ? q.z0 + s : (side == 0 ? q.z0 : q.z1);
                        bool joins = false;
                        foreach (var o in Roads) if (o != q && x > o.x0 - 1f && x < o.x1 + 1f && z > o.z0 - 1f && z < o.z1 + 1f) joins = true;
                        if (joins || !Open(x, z)) continue;
                        Floor(x, z, R(0.8f, 1.9f), R(0f, 360f), rng.Next(8, 10), R(0.45f, 0.9f), 0.045f);
                    }
            }
            foreach (var (x, z, yaw, cell) in new[] { (-1.7f, -76f, 0f, 11), (1.7f, -56f, 180f, 10), (-1.9f, -14f, 0f, 11), (-14f, -1.8f, 90f, 10), (24f, 1.8f, 270f, 10), (84f, -1.8f, 90f, 11), (92f + 1.6f, 12f, 0f, 10) })
                if (Open(x, z)) Floor(x, z, 1.35f, yaw, cell, 0.8f);
            // Oil under the vehicles, leaves under the trees by the fence, soot by the barrels.
            foreach (Transform c in level.GetComponentsInChildren<Transform>())
            {
                if (c.name != "Truck" && c.name != "Jeep") continue;
                var car = c.gameObject.AddComponent<Vehicle>();
                car.burnt = AssetFactory.Get("Burnt");
                car.engine = c.name == "Truck" ? new Vector3(0f, 1.5f, 2.9f) : new Vector3(0f, 1.0f, 1.2f);
                car.radius = c.name == "Truck" ? 9f : 7.5f;
                car.hitsToBurn = c.name == "Truck" ? 7 : 5;
                Vector3 at = c.position;
                if (Mathf.Abs(at.y) > 0.2f) continue;
                Floor(at.x + R(-0.5f, 0.5f), at.z + R(-0.5f, 0.5f), R(0.7f, 1.2f), R(0f, 360f), rng.Next(4, 7), 0.9f, at.y + Road + 0.016f);
            }
            for (int i = 0; i < 130; i++) { float x = R(West + 3f, East - 3f), z = R(South + 3f, North - 3f); if (Open(x, z)) Floor(x, z, R(0.9f, 1.7f), R(0f, 360f), 15, 0.75f, Y(x, z) + 0.03f); }
            for (int i = 0; i < 34; i++) { float x = R(SX0 + 3f, SX1 - 3f), z = R(SZ0 + 3f, SZ1 - 3f); if (Open(x, z)) Floor(x, z, R(0.9f, 1.7f), R(0f, 360f), 15, 0.75f, Y(x, z) + 0.03f); }

            // Walls: a flat patch is found by feeling its four corners.
            int walls = 0;
            var done = new List<Vector3>();
            for (int i = 0; i < 11500 && walls < 400; i++)
            {
                float x = R(West, East), z = R(South, North), high = R(1.5f, 2.7f);
                if (i % 5 == 0) { x = R(SX0, SX1); z = R(SZ0, SZ1); }
                Vector3 from = new Vector3(x, high, z), dir = Quaternion.Euler(0f, rng.Next(0, 4) * 90f, 0f) * Vector3.forward;
                if (Physics.CheckSphere(from, 0.2f, Layers.World)) continue;
                if (!Physics.Raycast(from, dir, out RaycastHit hit, 9f, Layers.World, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.03f || hit.collider is TerrainCollider || hit.collider is CapsuleCollider) continue;
                Vector3 n = hit.normal, right = Vector3.Cross(Vector3.up, n);
                bool low = rng.NextDouble() < 0.33;
                float hw = R(0.7f, 1.5f), hh = low ? R(0.35f, 0.6f) : R(0.6f, 1.05f);
                Vector3 c = low ? new Vector3(hit.point.x, hh + 0.02f, hit.point.z) : hit.point;
                bool flat = true;
                foreach (var (a, b) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f), (0f, 0f) })
                {
                    Vector3 o = c + right * (a * hw) + Vector3.up * (b * hh * 0.96f) + n * 0.4f;
                    if (!Physics.Raycast(o, -n, out RaycastHit h2, 0.7f, Layers.World, QueryTriggerInteraction.Ignore) || Mathf.Abs(h2.distance - 0.4f) > 0.05f) { flat = false; break; }
                }
                if (!flat) continue;
                foreach (var o in done) if ((o - c).sqrMagnitude < 5.5f) { flat = false; break; }
                if (!flat) continue;
                done.Add(c);
                bool metal = hit.collider.GetComponentInParent<Transform>().name.Contains("ontainer") || hit.collider.name.Contains("ontainer");
                Quad(c + n * 0.016f, right * -hw, Vector3.up * hh, low ? 14 : metal || rng.NextDouble() < 0.22 ? 13 : 12, R(0.55f, 0.95f));
                walls++;
            }
            Mesh Save(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, k); m.SetTriangles(t, 0); m.RecalculateBounds();
                string path = Root + "/Generated/" + name + ".asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(m, path);
                v.Clear(); uv.Clear(); k.Clear(); t.Clear();
                return m;
            }
            void Show(string name, Mesh m, string material)
            {
                var go = new GameObject(name) { layer = 1 };
                go.transform.SetParent(level, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = AssetFactory.Get(material);
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            int quads = v.Count / 4;
            Show("Marks", Save("Marks"), "Marks");

            // Tyre tracks: ribbons that follow the roads and curve into the yards.
            void Track(params Vector2[] path)
            {
                var line = new List<Vector2>();
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    Vector2 a = path[Mathf.Max(0, i - 1)], b = path[i], c = path[i + 1], d = path[Mathf.Min(path.Length - 1, i + 2)];
                    int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(b, c) / 0.8f));
                    for (int s = 0; s < steps; s++)
                    {
                        float f = s / (float)steps;
                        line.Add(0.5f * (2f * b + (c - a) * f + (2f * a - 5f * b + 4f * c - d) * f * f + (3f * b - a - 3f * c + d) * f * f * f));
                    }
                }
                float run = 0f;
                for (int i = 0; i < line.Count; i++)
                {
                    Vector2 way = (line[Mathf.Min(line.Count - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized, side = new Vector2(way.y, -way.x) * 1.12f;
                    if (i > 0) run += Vector2.Distance(line[i], line[i - 1]);
                    float fade = Mathf.Clamp01(i / 5f) * Mathf.Clamp01((line.Count - 1 - i) / 5f) * 0.85f;
                    bool road = Roads.Any(q => line[i].x > q.x0 - 0.3f && line[i].x < q.x1 + 0.3f && line[i].y > q.z0 - 0.3f && line[i].y < q.z1 + 0.3f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector2 o = line[i] + side * s;
                        v.Add(new Vector3(o.x, road ? 0.0405f : Y(o.x, o.y) + 0.026f, o.y));
                        uv.Add(new Vector2(s * 0.5f + 0.5f, run / 4.6f));
                        k.Add(new Vector2(road ? fade * 0.7f : fade, 0f));
                    }
                    if (i > 0) { int n = v.Count - 4; t.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 }); }
                }
            }
            Vector2 G(float x, float z) => new Vector2(x, z);
            Track(G(30f, -251.4f), G(12f, -251.2f), G(3f, -247f), G(1.6f, -236f), G(1.7f, -210f), G(1.5f, -188f), G(1.4f, -150f), G(1.7f, -100f), G(1.5f, -66f), G(1.7f, -30f), G(1.5f, -8f), G(6f, 0.8f), G(18f, 1.7f), G(40f, 1.5f), G(80f, 1.8f), G(120f, 1.6f));
            Track(G(-34f, -248.4f), G(-14f, -248.7f), G(-4f, -245f), G(-1.7f, -234f), G(-1.6f, -186f), G(-1.8f, -120f), G(-1.5f, -60f), G(-1.8f, -20f), G(-5f, -3f), G(-16f, -1.6f), G(-40f, -1.8f), G(-58f, -1.5f));
            Track(G(30f, -3f), G(34f, -8f), G(36f, -14f), G(36f, -20f));
            Track(G(44f, -2f), G(49f, -8f), G(50f, -13f), G(50f, -21f));
            Track(G(20f, -2f), G(21f, -14f), G(19f, -28f), G(18f, -40f));
            Track(G(56f, -4f), G(60f, -12f), G(58f, -24f), G(55f, -31f));
            Track(G(91f, 4f), G(91.4f, 30f), G(90.8f, 60f), G(86f, 70f), G(70f, 71.5f), G(30f, 72.6f), G(-30f, 71.4f), G(-80f, 72f));
            Track(G(-86f, 4f), G(-86.6f, 34f), G(-85.6f, 66f));
            Track(G(-12f, 70f), G(-14f, 76f), G(-16f, 84f));
            Track(G(-24f, 1f), G(-30f, 12f), G(-33f, 26f), G(-34f, 37f));
            Track(G(8f, 2f), G(12f, 12f), G(14f, 27f));
            Track(G(4f, -250f), G(14f, -252f), G(17f, -258f), G(16.6f, -264f)); Track(G(10f, -249f), G(24f, -251f), G(27.4f, -257f), G(27.2f, -264f));
            int ribbon = t.Count / 6;
            Show("Tyre tracks", Save("Tyre tracks"), "Tracks");

            // Washed-out dirt over the edges of the asphalt, so no road ends in a ruler line.
            // These are the asphalt slabs themselves; "Roads" is a little smaller.
            var slabs = new[] { (x0: -3.5f, x1: 3.5f, z0: -250f, z1: -68f), (x0: -39f, x1: 45f, z0: -253.5f, z1: -246.5f), (x0: -19f, x1: -3f, z0: -231.5f, z1: -225.5f), (x0: 3.45f, x1: 20.95f, z0: -231.5f, z1: -225.5f), (x0: -4f, x1: 4f, z0: -68f, z1: -4f), (x0: -62f, x1: 162f, z0: -4f, z1: 4f), (x0: -98f, x1: 92f, z0: 68.5f, z1: 75.5f), (x0: 88.5f, x1: 95.5f, z0: 1f, z1: 75f), (x0: -89f, x1: -83f, z0: -4f, z1: 72f), (x0: -86f, x1: -60f, z0: -3f, z1: 3f), (x0: -20f, x1: -11f, z0: 75f, z1: 86f), (x0: 24f, x1: 68f, z0: -23f, z1: -9f) };
            foreach (var q in slabs)
                foreach (var (from, to) in new[] { (G(q.x0, q.z0), G(q.x0, q.z1)), (G(q.x1, q.z1), G(q.x1, q.z0)), (G(q.x0, q.z1), G(q.x1, q.z1)), (G(q.x1, q.z0), G(q.x0, q.z0)) })
                {
                    float length = Vector2.Distance(from, to), shift = R(0f, 6f);
                    Vector2 way = (to - from) / length, inward = new Vector2(way.y, -way.x);
                    bool open = false;
                    int parts = Mathf.CeilToInt(length / 0.85f);
                    for (int i = 0; i <= parts; i++)
                    {
                        float s = length * i / parts;
                        Vector2 c = from + way * s;
                        bool ok = Open(c.x - inward.x * 0.3f, c.y - inward.y * 0.3f);
                        foreach (var o in slabs) if (o != q && c.x > o.x0 - 0.1f && c.x < o.x1 + 0.1f && c.y > o.z0 - 0.1f && c.y < o.z1 + 0.1f) ok = false;
                        if (!ok) { open = false; continue; }
                        // four points across: outside, the kerb line twice, inside
                        foreach (var (off, h, across) in new[] { (-0.80f, -1f, 0.05f), (-0.05f, 0.047f, 0.46f), (0.86f, 0.041f, 0.97f) })
                        {
                            Vector2 at = c + inward * (off + (across > 0.4f && across < 0.5f ? 0f : Mathf.PerlinNoise(s * 0.19f + shift, 3f + shift) * 0.6f - 0.3f)); // the middle row stays on the kerb
                            v.Add(new Vector3(at.x, h < 0f ? Y(at.x, at.y) + 0.016f : h, at.y));
                            uv.Add(new Vector2(s / 6.8f + shift, across));
                            k.Add(Vector2.one);
                        }
                        if (open) for (int j = 0; j < 2; j++) { int n = v.Count - 6 + j; t.AddRange(new[] { n, n + 3, n + 1, n + 1, n + 3, n + 4 }); }
                        open = true;
                    }
                }
            int edges = t.Count / 12;
            Mesh dirt = Save("Road edges");
            dirt.RecalculateNormals(); dirt.RecalculateTangents();
            Show("Road edges", dirt, "RoadEdge");

            // Water off the roof edges.
            const int Res = 2048; const float X0 = -180f, Z0 = -310f, Cell = 524f / Res;
            int drips = 0;
            float H(int x, int z) => roofHeights[Mathf.Clamp(z, 0, Res - 1) * Res + Mathf.Clamp(x, 0, Res - 1)];
            for (int z = 3; z < Res - 3; z += 2)
                for (int x = 3; x < Res - 3; x += 2)
                {
                    float wx = X0 + (x + 0.5f) * Cell, wz = Z0 + (z + 0.5f) * Cell, top = H(x, z);
                    if (top < 2.1f || top > 9f || (wx < West || wx > East || wz < South || wz > North) && OutsideSouth(wx, wz) > 0f) continue;
                    foreach (var (dx, dz) in new[] { (2, 0), (-2, 0), (0, 2), (0, -2) })
                    {
                        float low = H(x + dx, z + dz);
                        if (top - low < 1.8f || rng.NextDouble() > 0.95) continue;
                        Vector3 at = new Vector3(wx + dx * Cell * 0.42f, top - 0.06f, wz + dz * Cell * 0.42f);
                        float seed = R(0f, 1f);
                        int n = v.Count;
                        foreach (var (i, j) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f) }) { v.Add(at); uv.Add(new Vector2(i, j)); k.Add(new Vector2(seed, top - low)); }
                        t.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
                        drips++;
                        break;
                    }
                }
            Mesh rain = Save("Roof drips");
            rain.bounds = new Bounds(new Vector3(20f, 4f, -50f), new Vector3(420f, 24f, 540f));
            Show("Roof drips", rain, "Drip");

            // Stove pipes with smoke that leans with the wind.
            var pipes = new List<string>();
            foreach (var (x, z, much) in new[] { (-63.5f, 48f, 1f), (-13f, 51f, 1.3f), (-26f, 94.5f, 0.8f), (-68f, 97f, 0.8f), (106f, 62.5f, 1.4f), (-65f, 7.5f, 0.6f) })
            {
                if (!Physics.Raycast(new Vector3(x, 40f, z), Vector3.down, out RaycastHit hit, 60f, Layers.Solid, QueryTriggerInteraction.Ignore) || hit.point.y < 2.2f) continue;
                var pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = "Stove pipe";
                Object.DestroyImmediate(pipe.GetComponent<Collider>());
                pipe.transform.SetParent(level, false);
                pipe.transform.position = hit.point + Vector3.up * 0.42f;
                pipe.transform.localScale = new Vector3(0.24f, 0.5f, 0.24f);
                pipe.GetComponent<Renderer>().sharedMaterial = AssetFactory.Get("Rust");
                var cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cap.name = "Cap";
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(level, false);
                cap.transform.position = hit.point + Vector3.up * 1.02f;
                cap.transform.localScale = new Vector3(0.40f, 0.02f, 0.40f);
                cap.GetComponent<Renderer>().sharedMaterial = AssetFactory.Get("Rust");
                var ps = Group("Chimney smoke", hit.point + Vector3.up * 1.0f, level).gameObject.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
                main.startSpeed = 0.9f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startColor = new Color(0.21f, 0.22f, 0.24f, 0.5f * Mathf.Min(1f, much));
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 60;
                main.prewarm = true;
                var em = ps.emission; em.rateOverTime = 4.5f * much;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.06f; sh.rotation = new Vector3(-90f, 0f, 0f);
                var ve = ps.velocityOverLifetime; ve.enabled = true; ve.space = ParticleSystemSimulationSpace.World;
                ve.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.2f, 1f, 1.5f)); ve.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 0.1f)); ve.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.1f, 1f, 0.6f));
                var si = ps.sizeOverLifetime; si.enabled = true; si.size = new ParticleSystem.MinMaxCurve(4.5f, AnimationCurve.EaseInOut(0f, 0.22f, 1f, 1f));
                var co = ps.colorOverLifetime; co.enabled = true;
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.35f, 0.55f), new GradientAlphaKey(0f, 1f) });
                co.color = g;
                var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                var pr = ps.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = AssetFactory.Get("SmokeFx"); pr.shadowCastingMode = ShadowCastingMode.Off;
                pipes.Add(x + " " + z);
            }

            // Leaves
            {
                var go = Group("Blown leaves", Vector3.zero, level).gameObject;
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
                main.startRotation3D = true;
                main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.gravityModifier = 0.035f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = 70;
                var em = ps.emission; em.rateOverTime = 5f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(22f, 4.5f, 22f);
                var ve = ps.velocityOverLifetime; ve.enabled = true; ve.space = ParticleSystemSimulationSpace.World;
                ve.x = new ParticleSystem.MinMaxCurve(1.6f, 3.4f); ve.y = new ParticleSystem.MinMaxCurve(-0.35f, 0.15f); ve.z = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
                var no = ps.noise; no.enabled = true; no.strength = 0.8f; no.frequency = 0.45f; no.scrollSpeed = 0.3f;
                var ro = ps.rotationOverLifetime; ro.enabled = true; ro.separateAxes = true; ro.x = new ParticleSystem.MinMaxCurve(-4f, 4f); ro.y = new ParticleSystem.MinMaxCurve(-4f, 4f); ro.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
                var cl = ps.collision; cl.enabled = true; cl.type = ParticleSystemCollisionType.World; cl.mode = ParticleSystemCollisionMode.Collision3D; cl.collidesWith = Layers.World; cl.dampen = 0.95f; cl.bounce = 0f; cl.lifetimeLoss = 0.25f; cl.quality = ParticleSystemCollisionQuality.High; cl.radiusScale = 0.3f;
                var pr = ps.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = AssetFactory.Get("LeafFx"); pr.alignment = ParticleSystemRenderSpace.World; pr.shadowCastingMode = ShadowCastingMode.Off;
                go.AddComponent<BlownLeaves>().leaves = ps;
            }
            report.AppendLine("marks: " + quads + " (" + walls + " on walls), track pieces " + ribbon + ", roof drips " + drips + "," + " road edge pieces " + edges + ", stove pipes " + pipes.Count);
        }

        /// One reflection photo per room, plus a few outdoors.
        static void Reflections()
        {
            var root = Group("Reflection probes", Vector3.zero);
            var all = new List<ReflectionProbe>();
            void Add(Vector3 at, Vector3 size, bool box, int res, int importance)
            {
                var p = Group("Probe", at, root).gameObject.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Realtime;
                p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                p.size = size;
                p.boxProjection = box;
                p.resolution = res;
                p.importance = importance;
                p.nearClipPlane = 0.1f;
                p.farClipPlane = 160f;
                p.shadowDistance = 0f;
                p.hdr = true;
                p.cullingMask = ~(1 << Layers.FirstPerson | 1 << Layers.Player | 1 << 1);
                p.blendDistance = box ? 0.3f : 6f;
                all.Add(p);
            }
            foreach (var r in rooms) Add(new Vector3(r.center.x, r.min.y + Mathf.Min(1.7f, r.size.y * 0.55f), r.center.z), r.size, true, 128, 10);
            foreach (var (x, z) in new[] { (0f, -40f), (30f, -5f), (-45f, 0f), (-20f, 72f), (60f, 72f), (92f, 30f), (0f, -128f), (172f, -6f), (-50f, 134f), (20f, 134f), (84f, 134f), (-10f, -232f), (20f, -262f) }) Add(new Vector3(x, 2.2f, z), new Vector3(78f, 26f, 78f), false, 128, 1);
            root.gameObject.AddComponent<ReflectionProbes>().probes = all.ToArray();
        }

        /// The moon lights the world, a copy of it lights your gun, and every lamp lights both.
        static void LightLayers()
        {
            const uint World = 1u, Hands = 2u;
            var w = Object.FindAnyObjectByType<Weather>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
                l.GetUniversalAdditionalLightData().renderingLayers = l == moonlight ? World : l == w.gunMoon ? Hands : World | Hands;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                if (r.gameObject.layer == Layers.FirstPerson) r.renderingLayerMask = Hands;
        }

        // ================================================================ mission

        static void Systems()
        {
            var go = new GameObject("Mission");
            var nav = go.AddComponent<RuntimeNavMesh>();
            nav.center = new Vector3(24f, 8f, -52f);
            nav.size = new Vector3(396f, 40f, 502f);

            go.AddComponent<CoverMap>();
            go.AddComponent<Squad>();
            var fx = go.AddComponent<EffectsLibrary>();
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fx.quad = q.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(q);
            Material M(string n) => AssetFactory.Get(n);
            fx.particle = M("Particle"); fx.smoke = M("SmokeFx"); fx.flash = M("FlashFx"); fx.bulletHole = M("BulletHoleFx"); fx.bloodPool = M("BloodPoolFx"); fx.scorch = M("ScorchFx"); fx.glassCrack = M("GlassCrackFx"); fx.deadScreen = M("DeadScreen"); fx.highlight = M("Highlight"); fx.xray = M("XRay"); fx.heat = M("Heat");
            fx.fire = M("FireFx"); fx.flame = M("FlameFx"); fx.heavySmoke = M("HeavySmokeFx"); fx.gore = M("Gore"); fx.bolt = M("BoltFx"); fx.rubble = M("RockA"); fx.scorchSolid = M("Burnt"); fx.white = M("PaintWhite"); fx.ember = M("GlowRed"); fx.brass = M("Brass");
            fx.lump = AssetFactory.Model("Nature").First(x => x.name == "StoneA").mesh;
            BodyPiece Bit(string n) { var q = AssetFactory.Model("Gore").First(x => x.name == n); return new BodyPiece { mesh = q.mesh, materials = q.materials.Select(M).ToArray() }; }
            fx.skullBones = Enumerable.Range(0, 4).Select(i => Bit("Bone" + i)).ToArray();
            fx.meat = Enumerable.Range(0, 5).Select(i => Bit("Meat" + i)).ToArray();
            fx.brain = new[] { Bit("Brain0"), Bit("Brain1") };
            fx.stump = Bit("Stump");
            fx.bloodSplats = Enumerable.Range(0, 4).Select(i => M("BloodSplat" + i)).ToArray();
            fx.rockPrefab = Projectile("Thrown rock", false);
            fx.grenadePrefab = Projectile("Thrown grenade", true);

            var m = go.AddComponent<MissionManager>();
            m.extractRadius = 7f;
            m.briefing =
                "A rogue unit has taken over a remote missile base and is hours from launch.\n" +
                "Get in at night, take their launch codes, destroy their fuel, and get out.\n" +
                "South of it, at the end of the road, a second base guards the sky with radar and missiles. It must go blind, or no helicopter can fetch you.\n\n" +
                "The west fence has been cut for you. Plain fences can be climbed, razor wire cannot, and some fences have a hole underneath.\n" +
                "Four alarm towers stand in the two bases, each with a red switch at its foot. If you are seen, stop the man who runs for one.\n" +
                "Sentry guns kill in two or three hits. Stay in the dark, or hack them at the fire control building.\n" +
                "Switch a tower off and its lamp turns green, which guards may notice. Or shoot it.\n" +
                "One minute here is one hour. The sun rises at 05:00, and then there is nowhere left to hide.\n" +
                "The security hut and the data centre run the cameras. Plug in your phone and make them work for you.\n" +
                "The power computer can cut the lamps only, or everything: computers and sentry guns too.\n" +
                "Two manholes lead down to a bunker under the base. Snipers sit in the corner towers and see very far.\n" +
                "Some guards carry a radio with an alarm button. When one sees you, you have five seconds.";
            markers[ObjectiveId.Plans] = plansMarker; markers[ObjectiveId.Soup] = soupMarker;
            Objective O(ObjectiveId id, string text, bool extra = false) => new Objective { id = id, text = text, marker = markers[id], optional = extra };
            m.objectives = new[] { O(ObjectiveId.Security, "Hack the cameras and shut down the alarm"), O(ObjectiveId.Intel, "Send the launch codes from HQ to your team"), O(ObjectiveId.Charge, "Plant a charge at the fuel depot"), O(ObjectiveId.Key, "Take the launch key from the commander's safe"), O(ObjectiveId.Radar, "Switch off the radar in the south base"), O(ObjectiveId.Launcher, "Blow up the missile launchers"), O(ObjectiveId.Extract, "Reach the helicopter in the eastern jungle"),
                O(ObjectiveId.Lamps, "Cut the power to the lamps only", true), O(ObjectiveId.Plans, "Photograph the missile plans in the bunker", true), O(ObjectiveId.Soup, "Put sleeping powder in the bunker soup", true) };
            m.opening = Headquarters();


            // Rotating beacons, bolted to the walls
            var warn = new List<Light>();
            foreach (var (p, yaw) in new[] { (new Vector3(34f, 3.2f, 26.9f), 180f), (new Vector3(-58f, 2.6f, 40.9f), 180f), (new Vector3(-43.9f, 2.6f, -44.6f), 90f), (new Vector3(36.9f, 4.9f, -39f), 270f), (new Vector3(-10f, 2.7f, 43.4f), 180f), (new Vector3(-12.2f, 3f, 85.9f), 180f), (new Vector3(35f, 3.2f, 86.9f), 180f), (new Vector3(101.9f, 3f, -41f), 270f), (new Vector3(104.9f, 4f, 57f), 270f), (new Vector3(-56f, 2.7f, 89.9f), 180f) }.Concat(southBeacons))
            {
                Transform b = Group("Alarm beacon", p, null, yaw);
                Box("Bracket", new Vector3(0f, -0.07f, 0.1f), new Vector3(0.16f, 0.04f, 0.24f), "PaintDark", b, false);
                Box("Lamp", new Vector3(0f, 0.02f, 0.13f), new Vector3(0.13f, 0.15f, 0.13f), "PaintRed", b, false);
                var l = Lamp("Glow", b, new Vector3(0f, 0.1f, 0.5f), Vector3.zero, new Color(1f, 0.1f, 0.06f), 60f, 24f, 0f);
                l.enabled = false;
                warn.Add(l);
            }
            var alarm = go.AddComponent<AlarmSystem>();
            alarm.guardPrefabs = new[] { GuardType.Rifleman, GuardType.Shotgunner, GuardType.Rifleman, GuardType.Heavy }.Select(CharacterFactory.Load).ToArray();
            alarm.warningLights = warn.ToArray();
            alarm.rally = new[] { new Vector3(-15.5f, 0f, 76f), new Vector3(-6f, 0f, 12f) };
            alarm.spawnPoints = force.ToArray();
            alarm.shutter = shutter;
            Transform horn = Group("Siren", new Vector3(4f, 9f, 4f));
            alarm.siren = horn.gameObject.AddComponent<AudioSource>();
            alarm.siren.playOnAwake = false;
            alarm.siren.volume = 0.42f;
            alarm.siren.spatialBlend = 0.55f;
            alarm.siren.minDistance = 45f;
            alarm.siren.maxDistance = 420f;
            alarm.siren.dopplerLevel = 0f;

            Loop(new GameObject("Night ambience").transform, "Night", 0.38f, 0f);

            var hud = go.AddComponent<Hud>();
            hud.mapArea = new Vector3(MapCentre.x, MapCentre.y, MapWidth);
            Sprite S(string n) => AssetFactory.Sprite(n);
            hud.circle = S("Circle"); hud.ring = S("Ring"); hud.playerIcon = S("IconPlayer"); hud.guardIcon = S("IconGuard"); hud.objectiveIcon = S("IconObjective");
            hud.binocularMask = S("BinocularMask"); hud.scopeMask = S("ScopeMask"); hud.goggleMask = S("GoggleMask"); hud.binocularReticle = S("ReticleBinocular"); hud.scopeReticle = S("ReticleScope"); hud.screenBlood = S("ScreenBlood"); hud.detectArc = S("DetectArc"); hud.detectTip = S("DetectTip");
            hud.typeIcons = new[] { "Rifleman", "Shotgunner", "Heavy", "Sniper", "Officer", "Signaller" }.Select(x => S("Icon_" + x)).ToArray(); hud.bellIcon = S("Icon_Bell"); hud.knifeIcon = S("Icon_Knife");
            hud.gunIcons = new[] { "Pistol", "Sniper", "Rifle", "Shotgun", "Lmg", "Smg" }.Select(x => S("Gun_Icon_" + x)).ToArray(); hud.grenadeIcon = S("Gun_Icon_Grenade"); hud.rockIcon = S("Gun_Icon_Rock"); hud.syringeIcon = S("Gun_Icon_Syringe"); hud.magazineIcon = S("Gun_Icon_Mag"); hud.bulletIcon = S("Gun_Icon_Bullet");
            hud.numbers = Enumerable.Range(1, 10).Select(i => S("Icon_Num_" + i)).ToArray();
            hud.heartIcon = S("Icon_Hud_Heart"); hud.eyeIcon = S("Icon_Hud_Eye"); hud.focusIcon = S("Icon_Hud_Focus"); hud.markerIcon = S("Icon_Map_Marker");
            hud.stances = new[] { "Stand", "Crouch", "Run", "Slide", "Prone" }.Select(x => S("Icon_Hud_" + x)).ToArray();
            var kinds = new List<Hud.MapKind>();
            int Kind(string n)
            {
                (string icon, string label) = n.EndsWith("alarm tower") ? ("Bell", "Alarm tower") : n switch
                {
                    "Manhole" => ("Manhole", "Manhole"), "Climb" => ("Climb", "Climb here"), "Hole" or "Cut fence" => ("Hole", "Hole in the fence"), "Guard tower" => ("Tower", "Guard tower"), "Fire control" => ("Sentry", "Fire control"),
                    "Storehouse" or "Warehouse" or "Storage hall" => ("Box", "Storage"), "Motor pool" or "Garage" => ("Wrench", "Garage"), "North barracks" or "South barracks" or "Barracks" => ("Bed", "Barracks"), "Officers" => ("Officer", "Officers"),
                    "Radio station" or "Communications" => ("Radio", "Radio"), "Water works" => ("Water", "Water works"), "Shooting range" => ("Target", "Shooting range"), "Gate hut" or "East hut" or "Guard house" => ("Guardhouse", "Guard house"),
                    "Security hut" => ("Camera", "CCTV room"), "Command post" => ("Officer", "Officers"), "Radar station" => ("Radio", "Radio"), "Missile launchers" => ("Missile", "Missile"), "Headquarters" => ("HQ", "Headquarters"), "Mess hall" => ("Food", "Mess hall"), "Infirmary" => ("Medic", "Infirmary"), "Fuel depot" => ("Fuel", "Fuel depot"),
                    "Main gate" or "East gate" or "Radar base gate" => ("Gate", "Gate"), "Checkpoint" => ("Barrier", "Checkpoint"), "Helipad" => ("Heli", "Helipad"), "Cemetery" => ("Grave", "Cemetery"), "Jungle clearing" => ("Tree", "Jungle clearing"),
                    "Data centre" => ("Data", "Data centre"), "Power station" => ("Power", "Power station"), "Armoury" => ("Gun", "Armoury"), "Laboratory" => ("Lab", "Laboratory"), "Missile" => ("Missile", "Missile"), "Toilets" => ("Toilet", "Toilets"), _ => ("Box", "Storage")
                };
                int at = kinds.FindIndex(k => k.label == label);
                if (at < 0) { at = kinds.Count; kinds.Add(new Hud.MapKind { label = label, icon = S("Icon_Map_" + icon) }); }
                return at;
            }
            foreach (var first in new[] { "Manhole", "Climb", "Hole", "Guard tower", "x alarm tower", "Fire control" }) Kind(first); // what matters most comes first
            spots.AddRange(Object.FindObjectsByType<Transform>().Where(t => t.name == "Watchtower").Select(t => ("Guard tower", t.position)));
            Hud.MapPlace L(string n, float x, float z) => new Hud.MapPlace { name = n, position = new Vector3(x, 0f, z), kind = Kind(n) };
            hud.places = spots.Select(s => L(s.name, s.at.x, s.at.z)).Concat(new[] { L("Security hut", -50, -42), L("Headquarters", 38, 36), L("Barracks", -54, 46), L("Mess hall", -20, 49), L("Warehouse", 52, -42), L("Garage", 18, -48), L("Infirmary", -62, 6), L("Communications", 64, 18), L("Fuel depot", 4, 41), L("Main gate", 0, -68), L("East gate", 132, 5), L("Cut fence", -112, 21), L("Checkpoint", 10, -130), L("Helipad", 172, 6), L("Cemetery", 178, 33), L("Jungle clearing", 368, -62),
                L("Guard house", -20, 92), L("Data centre", 44, 94), L("Power station", 112, 60), L("Armoury", 110, -38), L("Officers", -62, 95), L("Laboratory", 110, 98), L("Storage hall", -97, -30), L("Missile", 72, 103), L("Hole", -70, North), L("Hole", 132, 64), L("Hole", 60, -68), L("Climb", -112, -31), L("Climb", 22, North), L("Climb", -70, -68), L("Climb", 132, -38) }).Concat(roofs.Select(r => L("Climb", r.bottom.position.x, r.bottom.position.z))).ToArray();
            hud.legend = kinds.ToArray();

            // Grass
            var grass = go.AddComponent<GrassField>();
            grass.terrain = terrain;
            grass.more = new[] { new Rect(160f, -110f, 250f, 160f), new Rect(-130f, -306f, 290f, 116f) };
            GrassField.Kind G(string piece, string mat, float density, int layer, float dist, float a, float b) => new GrassField.Kind { mesh = AssetFactory.Model("Nature").First(p => p.name == piece).mesh, material = M(mat), density = density, layer = layer, drawDistance = dist, minSize = a, maxSize = b };
            grass.kinds = new[] { G("GrassA", "Grass", 0.5f, 0, 48f, 0.8f, 1.7f), G("GrassB", "Grass", 0.35f, 0, 42f, 0.8f, 1.7f), G("GrassC", "Grass", 0.35f, 0, 42f, 0.8f, 1.6f), G("FernA", "Fern", 0.13f, 1, 60f, 0.7f, 1.4f), G("FernB", "Fern", 0.10f, 1, 60f, 0.7f, 1.4f) };
            Rect At(float x, float z, float w, float d) => new Rect(x - w / 2f, z - d / 2f, w, d);
            footprints.AddRange(new[] { At(0, -125, 9, 250), At(50, 0, 226, 9), At(46, -16, 45, 15), At(4, 40, 19, 11), At(172, 0, 22, 22), At(-3, 72, 191, 8), At(10, 131, 206, 7), At(-40, 101, 6, 54), At(92, 38, 8, 74), At(-86, 34, 7, 76), At(-73, 0, 26, 7), At(-15.5f, 80.5f, 10, 12), At(72, 100, 13, 13) });
            grass.clear = footprints.ToArray();
            grass.pools = Object.FindAnyObjectByType<PlanarReflection>().puddles;
        }

        static GameObject Projectile(string name, bool grenade)
        {
            Transform t = grenade ? AssetFactory.Spawn("Grenade", null, Vector3.zero) : AssetFactory.Spawn("Nature", null, Vector3.zero, 0f, Solid.None, false, null, "StoneA", 0.2f);
            var root = new GameObject(name) { layer = Layers.Ragdoll };
            t.SetParent(root.transform, false);
            foreach (var x in root.GetComponentsInChildren<Transform>()) x.gameObject.layer = Layers.Ragdoll;
            var c = root.AddComponent<SphereCollider>();
            c.radius = grenade ? 0.035f : 0.045f;
            var b = root.AddComponent<Rigidbody>();
            b.mass = 0.4f;
            b.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            b.angularDamping = 1.6f;
            root.AddComponent<Throwable>().explosive = grenade;
            var p = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return p;
        }

        // ================================================================ guards

        static readonly List<GuardAI> placed = new List<GuardAI>();

        static void Guards()
        {
            placed.Clear();
            Transform g = new GameObject("Guards").transform;
            GuardAI Add(GuardType type, string name, float wait, float yaw, params Vector3[] route)
            {
                var ai = ((GameObject)PrefabUtility.InstantiatePrefab(CharacterFactory.Load(type).gameObject, g)).GetComponent<GuardAI>();
                ai.name = type + " - " + name;
                for (int i = 0; i < route.Length; i++) if (route[i].y == 0f && Clear(route[i].x, route[i].z, 0f)) route[i] = On(route[i].x, route[i].z);
                ai.transform.SetPositionAndRotation(route[0], Quaternion.Euler(0f, yaw, 0f));
                ai.waypoints = route;
                ai.waitAtPoint = wait;
                // Tempers and skill, the same in every build so the base has a character of its own.
                var tempers = new[] { Temper.Steady, Temper.Bold, Temper.Careful, Temper.Rookie, Temper.Steady, Temper.Bold, Temper.Rookie, Temper.Careful };
                var skills = new[] { 0.55f, 0.6f, 0.5f, 0.15f, 0.7f, 0.45f, 0.25f, 0.65f };
                int k = placed.Count % 8;
                ai.mind = type == GuardType.Officer ? new GuardMind { temper = Temper.Steady, skill = 0.8f }
                    : type == GuardType.Heavy ? new GuardMind { temper = Temper.Bold, skill = 0.5f }
                    : type == GuardType.Sniper ? new GuardMind { temper = Temper.Careful, skill = 0.9f }
                    : new GuardMind { temper = tempers[k], skill = skills[k] };
                placed.Add(ai);
                return ai;
            }
            Vector3 V(float x, float z, float y = 0f) => new Vector3(x, y, z);
            const GuardType R = GuardType.Rifleman, S = GuardType.Shotgunner, H = GuardType.Heavy, N = GuardType.Sniper, O = GuardType.Officer, W = GuardType.Signaller;

            Add(R, "checkpoint", 4f, 180f, V(-3, -137), V(5, -122));
            Add(R, "main gate", 4f, 180f, V(-7, -71), V(4, -60), V(-4, -30));
            Add(S, "west yard", 3f, 90f, V(-36, -14), V(-36, -40), V(-62, -30), V(-62, -8));
            Add(R, "west fence", 3.5f, 0f, V(-107, -40), V(-107, 60));
            Add(R, "north road", 3.5f, 90f, V(-80, 72), V(-10, 73), V(84, 72));
            Add(W, "crossroads", 3f, 90f, V(-20, 3), V(20, 3), V(24, -8), V(-12, -7));
            Add(H, "HQ front", 5f, 180f, V(28, 25), V(48, 24));
            Add(O, "HQ codes", 6f, 90f, V(41, 41), V(48, 40), V(30, 31));
            Add(S, "warehouse yard", 3f, 270f, V(34, -34), V(34, -56), V(70, -56), V(70, -28), V(98, -28));
            Add(R, "fuel depot", 4f, 90f, V(-7, 33), V(15, 33), V(16, 50), V(-7, 50));
            Add(S, "east gate", 4f, 90f, V(127, -3), V(127, 12), V(96, 20));
            Add(R, "data centre", 4f, 180f, V(34, 84), V(56, 84), V(57, 104), V(31, 104));
            Add(H, "guard house", 5f, 180f, V(-22, 83), V(-4, 79));
            Add(W, "laboratory", 4f, 180f, V(98, 86), V(98, 108), V(104, 76), V(102, 66));
            Add(R, "helipad", 4f, 270f, V(154, 8), V(156, -9));

            Add(R, "far road", 3.5f, 90f, V(-84, 131), V(12, 131), V(106, 131));
            Add(W, "motor pool", 4f, 180f, V(-66, 136), V(-44, 135), V(-54, 120));
            Add(S, "radio station", 4f, 180f, V(24, 139), V(40, 138), V(-16, 138));
            Add(R, "water works", 4f, 180f, V(68, 139), V(88, 138));

            foreach (var (x, z, yaw, t) in new[] { (-104f, -60f, 225f, N), (124f, NorthTower, 45f, N), (-104f, NorthTower, 315f, N), (124f, -60f, 135f, N), (16f, 84f, 180f, R) })
            {
                var ai = Add(t, "tower", 3f, yaw, V(x, z, 8.29f));
                ai.holdPosition = true;
                if (t == R) ai.viewRange = 54f;
            }
            int n = 0;
            foreach (var (at, yaw) in chairs.Where((c, i) => i == 0 || i == 3 || i == 4 || c.at.z > 128f || c.at.z < -190f).Concat(bunkerSeats.Take(3)).ToArray())
            {
                // Line his hips up with the seat.
                Vector3 off = Quaternion.Euler(0f, yaw, 0f) * new Vector3(CharacterFactory.SitOffset.x, 0f, CharacterFactory.SitOffset.z);
                var ai = Add(at == bossSeat || n % 3 == 1 && at.z > -190f ? O : R, "seated", 3f, yaw, at - off);
                ai.seated = true;
                n++;
            }
            // Beds may have been moved since they were planned (away from windows), so everybody looks for a real one.
            var free = Object.FindObjectsByType<Transform>().Where(t => t.name == "Bunk" && t.position.y > -50f).ToList();
            (Vector3 at, float yaw) RealBed(Vector3 at, float yaw)
            {
                bool Room(Transform t) { Vector3 foot = t.position + t.rotation * new Vector3(-0.2f, 0f, -1.75f); return !Physics.CheckCapsule(foot + Vector3.up * 0.45f, foot + Vector3.up * 1.6f, 0.26f, Layers.World, QueryTriggerInteraction.Ignore); }
                var bed = free.Where(t => Mathf.Abs(t.position.y - at.y) < 1f && Room(t)).OrderBy(t => Vector3.Distance(t.position, at)).First();
                free.Remove(bed);
                report.AppendLine("bed of a sleeper: " + bed.position + ", planned " + at);
                return (bed.position, bed.eulerAngles.y);
            }
            Physics.SyncTransforms();
            foreach (var plan in bunks.Take(2).ToArray())
            {
                var (at, yaw) = RealBed(plan.at, plan.yaw);
                var ai = Add(n++ % 3 == 0 ? S : R, "asleep", 3f, yaw, at);
                ai.asleep = true;
                ai.bedside = at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(-0.2f, 0f, -1.75f);
                ai.waypoints = new[] { ai.bedside, new Vector3(-54f, 0f, 38f), new Vector3(-66f, 0f, 35f), new Vector3(-44f, 0f, 34f) };
            }
            SouthGuards(Add, RealBed);
            {
                Vector3 D(float x, float z) => bunkerAt + new Vector3(x, Deep, z);
                bunkerBed = RealBed(bunkerBed.at, bunkerBed.yaw);
                Add(S, "bunker", 4f, 90f, D(6f, 0f), D(41f, 0.2f), D(41f, 3.2f), D(27f, 0f), D(21f, -3.4f), D(5f, 3.2f));
                var ai = Add(R, "asleep below", 3f, bunkerBed.yaw, bunkerBed.at);
                ai.asleep = true;
                ai.bedside = bunkerBed.at + Quaternion.Euler(0f, bunkerBed.yaw, 0f) * new Vector3(-0.2f, 0f, -1.75f);
                ai.waypoints = new[] { ai.bedside, D(27f, 0f) };
            }
        }

        // ================================================================ player

        static void Player()
        {
            var go = new GameObject("Player") { layer = Layers.Player, tag = "Player" };
            go.transform.SetPositionAndRotation(On(-74f, -124f, 0.1f), Quaternion.Euler(0f, 24f, 0f));
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.32f; cc.center = Vector3.up * 0.9f; cc.stepOffset = 0.35f; cc.slopeLimit = 48f;

            Transform head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.localPosition = new Vector3(0f, 1.66f, 0f);
            var cam = new GameObject("Player camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.transform.SetParent(head, false);
            cam.nearClipPlane = 0.04f; cam.farClipPlane = 1100f; cam.fieldOfView = 68f;
            cam.cullingMask = ~(1 << Layers.FirstPerson);
            cam.gameObject.AddComponent<AudioListener>();
            var extra = cam.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true; extra.stopNaN = true;
            extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            extra.antialiasingQuality = AntialiasingQuality.High;

            // Your own gun and arms are drawn by a second camera, so they never poke through walls.
            var wcam = new GameObject("Weapon camera").AddComponent<Camera>();
            wcam.transform.SetParent(cam.transform, false);
            wcam.nearClipPlane = 0.01f; wcam.farClipPlane = 6f; wcam.fieldOfView = 54f;
            wcam.cullingMask = 1 << Layers.FirstPerson;
            var we = wcam.GetUniversalAdditionalCameraData();
            we.renderType = CameraRenderType.Overlay;
            we.renderPostProcessing = true;
            extra.cameraStack.Add(wcam);

            var pc = go.AddComponent<PlayerController>();
            pc.head = head; pc.cam = cam; pc.weaponCamera = wcam;
            wcam.gameObject.AddComponent<GunShade>();
            we.renderShadows = true;

            PlayerArms arms = CharacterFactory.Arms(cam.transform);
            var takedown = go.AddComponent<PlayerTakedown>();
            takedown.arms = arms;
            takedown.knife = AssetFactory.Spawn("Knife", cam.transform, Vector3.zero);
            foreach (var r in takedown.knife.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            takedown.knife.gameObject.SetActive(false);

            go.AddComponent<PlayerClimb>();
            var guns = go.AddComponent<PlayerWeapons>();
            guns.arms = arms;
            Transform hold = new GameObject("Weapons").transform;
            hold.SetParent(cam.transform, false);
            guns.muzzleLight = Lamp("Muzzle light", null, Vector3.zero, Vector3.zero, new Color(1f, 0.78f, 0.45f), 10f, 14f, 0f);
            guns.muzzleLight.transform.SetParent(hold, false);
            guns.muzzleLight.enabled = false;
            Weapon W(string model, string name, bool owned) => new Weapon { name = name, owned = owned, model = CharacterFactory.Gun(model, hold, false) };

            var pistol = W("Pistol", "PISTOL", true);
            pistol.silenced = true; pistol.sound = "Pistol"; pistol.damage = 56f; pistol.quietDamage = 0.75f; pistol.quietNoise = 8f; pistol.fireInterval = 0.17f; pistol.magazineSize = pistol.magazine = 12; pistol.reserve = 36; pistol.maxReserve = 72; pistol.noiseRadius = 44f;
            pistol.hipSpread = 1.2f; pistol.aimSpread = 0.05f; pistol.aimFov = 52f; pistol.reloadTime = 2.4f; pistol.recoil = 1.3f; pistol.recoilSide = 0.30f; pistol.kickBack = 0.030f; pistol.kickUp = 6.5f; pistol.settle = 20f; pistol.weight = 0.8f; pistol.hip = new Vector3(0.075f, -0.125f, 0.33f); pistol.eyeRelief = 0.40f;

            var sniper = W("Sniper", "SNIPER RIFLE", true);
            sniper.scoped = sniper.silenced = true; sniper.sound = "SniperLoud"; sniper.quietSound = "Sniper"; sniper.damage = 260f; sniper.quietDamage = 0.72f; sniper.quietNoise = 20f; sniper.pierce = 0.7f; sniper.fireInterval = 0.9f; sniper.magazineSize = sniper.magazine = 5; sniper.reserve = 15; sniper.maxReserve = 30; sniper.noiseRadius = 75f;
            sniper.hipSpread = 4f; sniper.aimSpread = 0.01f; sniper.reloadTime = 3.1f; sniper.recoil = 7.5f; sniper.recoilSide = 1.0f; sniper.kickBack = 0.11f; sniper.kickUp = 8.5f; sniper.settle = 9f; sniper.weight = 1.5f; sniper.hip = new Vector3(0.115f, -0.165f, 0.23f); sniper.eyeRelief = 0.07f;

            var rifle = W("Rifle", "AK-47 ASSAULT RIFLE", false);
            rifle.reloadStyle = ReloadStyle.Strike; rifle.sound = "Ak"; rifle.quietSound = "AkQuiet"; rifle.quietNoise = 17f;
            rifle.automatic = true; rifle.damage = 46f; rifle.pierce = 0.30f; rifle.fireInterval = 0.100f; rifle.magazineSize = rifle.magazine = 30; rifle.reserve = 60; rifle.maxReserve = 180; rifle.noiseRadius = 52f;
            rifle.hipSpread = 2.2f; rifle.aimSpread = 0.12f; rifle.aimFov = 42f; rifle.reloadTime = 3.2f; rifle.recoil = 1.25f; rifle.recoilSide = 0.55f; rifle.kickBack = 0.040f; rifle.kickUp = 3.0f; rifle.settle = 21f; rifle.weight = 1.15f; rifle.hip = new Vector3(0.105f, -0.15f, 0.21f); rifle.eyeRelief = 0.19f;

            var shotgun = W("Shotgun", "SHOTGUN", false);
            shotgun.pump = true; shotgun.reloadStyle = ReloadStyle.Shells; shotgun.sound = "Shotgun"; shotgun.quietSound = "ShotgunQuiet"; shotgun.quietNoise = 22f; shotgun.damage = 28f; shotgun.pellets = 7; shotgun.fireInterval = 0.75f; shotgun.magazineSize = shotgun.magazine = 7; shotgun.reserve = 21; shotgun.maxReserve = 42; shotgun.noiseRadius = 58f;
            shotgun.hipSpread = 1.4f; shotgun.aimSpread = 0.15f; shotgun.aimFov = 54f; shotgun.recoil = 5.4f; shotgun.recoilSide = 1.2f; shotgun.kickBack = 0.090f; shotgun.kickUp = 8f; shotgun.settle = 11f; shotgun.weight = 1.2f; shotgun.hip = new Vector3(0.105f, -0.15f, 0.24f); shotgun.eyeRelief = 0.13f;

            var lmg = W("Lmg", "MACHINE GUN", false);
            lmg.automatic = true; lmg.reloadStyle = ReloadStyle.Belt; lmg.sound = "Lmg"; lmg.quietSound = "LmgQuiet"; lmg.quietNoise = 24f; lmg.damage = 44f; lmg.pierce = 0.4f; lmg.fireInterval = 0.082f; lmg.magazineSize = lmg.magazine = 100; lmg.reserve = 100; lmg.maxReserve = 300; lmg.noiseRadius = 62f;
            lmg.hipSpread = 3f; lmg.aimSpread = 0.22f; lmg.aimFov = 48f; lmg.reloadTime = 8.2f; lmg.recoil = 1.45f; lmg.recoilSide = 0.70f; lmg.kickBack = 0.042f; lmg.kickUp = 2.8f; lmg.settle = 18f; lmg.weight = 1.8f; lmg.hip = new Vector3(0.12f, -0.185f, 0.21f); lmg.eyeRelief = 0.27f;

            var smg = W("Smg", "SUBMACHINE GUN", false);
            smg.automatic = true; smg.sound = "Smg"; smg.quietSound = "SmgQuiet"; smg.quietNoise = 12f; smg.quietDamage = 0.76f; smg.damage = 27f; smg.pierce = 0.05f; smg.fireInterval = 0.078f; smg.magazineSize = smg.magazine = 32; smg.reserve = 64; smg.maxReserve = 192; smg.noiseRadius = 40f;
            smg.hipSpread = 1.7f; smg.aimSpread = 0.30f; smg.aimFov = 50f; smg.reloadTime = 2.7f; smg.recoil = 0.72f; smg.recoilSide = 0.34f; smg.kickBack = 0.026f; smg.kickUp = 2.2f; smg.settle = 23f; smg.weight = 0.9f; smg.hip = new Vector3(0.095f, -0.145f, 0.31f); smg.eyeRelief = 0.40f;

            guns.weapons = new[] { pistol, sniper, rifle, shotgun, lmg, smg };
            foreach (var w in guns.weapons) w.model.transform.localPosition = w.hip;
            for (int i = 1; i < guns.weapons.Length; i++) guns.weapons[i].model.gameObject.SetActive(false);
            guns.syringe = AssetFactory.Spawn("Syringe", cam.transform, Vector3.zero);
            guns.plunger = guns.syringe.Find("Plunger");
            foreach (var x in guns.syringe.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = Layers.FirstPerson;
            foreach (var r in guns.syringe.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            guns.syringe.gameObject.SetActive(false);

            // Field surgery: knife, bullet, bandage, and the wound that sits on the left forearm
            Transform Tool(string n)
            {
                Transform t = AssetFactory.Spawn(n, cam.transform, Vector3.zero);
                foreach (var x in t.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = Layers.FirstPerson;
                foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return t;
            }
            guns.surgeryKnife = Tool("Knife"); guns.slug = Tool("Slug"); guns.bandageRoll = Tool("Roll"); guns.shell = Tool("Shell"); guns.binoculars = Tool("Binoculars"); guns.goggles = Tool("Goggles"); guns.grenadeInHand = Tool("Grenade"); guns.phone = Tool("Phone");
            {
                var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(glass.GetComponent<Collider>());
                glass.name = "Glass"; glass.layer = Layers.FirstPerson;
                glass.transform.SetParent(guns.phone, false);
                glass.transform.localPosition = new Vector3(0f, 0f, 0.0048f);
                glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                glass.transform.localScale = new Vector3(0.0690f, 0.1520f, 1f);
                guns.phoneGlass = glass.GetComponent<Renderer>();
                guns.phoneGlass.sharedMaterial = AssetFactory.Get("PhoneScreen");
                guns.phoneGlass.shadowCastingMode = ShadowCastingMode.Off;
            }
            {
                Transform stone = AssetFactory.Spawn("Nature", cam.transform, Vector3.zero, 0f, Solid.None, false, null, "StoneA", 0.2f);
                foreach (var x in stone.GetComponentsInChildren<Transform>(true)) x.gameObject.layer = Layers.FirstPerson;
                guns.stoneInHand = stone;
            }
            Transform dressing = Tool("Bandage");
            var pieces = new List<Transform>();
            foreach (Transform x in dressing) pieces.Add(x);
            foreach (var x in pieces)
            {
                x.SetParent(LimbIK.Find(arms.skeleton, "Bip01 L Forearm"), false);
                x.localPosition = Vector3.zero;
                x.localRotation = Quaternion.identity;
                x.localScale = new Vector3(-1f, 1f, 1f); // made on the right arm
            }
            guns.wound = pieces.First(x => x.name == "Wound");
            guns.wraps = pieces.Where(x => x.name.StartsWith("Wrap")).OrderBy(x => x.name).ToArray();
            Object.DestroyImmediate(dressing.gameObject);

            go.AddComponent<LaserSight>().material = AssetFactory.Get("Laser");
            new GameObject("Pause menu").AddComponent<PauseMenu>();
            var mission = Object.FindAnyObjectByType<MissionManager>();
            Vector3 at = go.transform.position;
            mission.welcome = Welcome(at);
            mission.film = Films(at);
            HerBody(go);

            var vision = go.AddComponent<VisionModes>();
            vision.infrared = Lamp("Infrared", null, Vector3.forward * 1.3f, Vector3.zero, new Color(0.7f, 1f, 0.75f), 70f, 70f, 95f);
            vision.infrared.transform.SetParent(cam.transform, false);
            vision.infrared.enabled = false;
            go.AddComponent<PlayerInteractor>().vision = vision;
        }

        // ================================================================ pictures

        static void MapPicture()
        {
            // Light it like a satellite photo, take it, put everything back.
            Color a = RenderSettings.ambientSkyColor, b = RenderSettings.ambientEquatorColor, c = RenderSettings.ambientGroundColor;
            RenderSettings.fog = false;
            RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = new Color(0.8f, 0.85f, 0.82f);
            float bias = QualitySettings.lodBias;
            QualitySettings.lodBias = 40f;
            var cam = new GameObject("Map camera").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(new Vector3(MapCentre.x, 160f, MapCentre.y), Quaternion.Euler(90f, 0f, 0f));
            cam.orthographic = true;
            cam.orthographicSize = MapWidth / 2f;
            cam.farClipPlane = 260f;
            cam.cullingMask = ~((1 << Layers.Guard) | (1 << Layers.FirstPerson));
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var rt = new RenderTexture(3072, 3072, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            string path = Root + "/Textures/MapPicture.png";
            try { File.WriteAllBytes(path, Render(cam, rt)); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                QualitySettings.lodBias = bias;
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(rt);
                RenderSettings.fog = true;
                RenderSettings.ambientSkyColor = a; RenderSettings.ambientEquatorColor = b; RenderSettings.ambientGroundColor = c;
            }
            AssetDatabase.ImportAsset(path);
            Object.FindAnyObjectByType<Hud>().mapPicture = AssetFactory.Tex("MapPicture");
        }

        static byte[] Render(Camera cam, RenderTexture rt)
        {
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = old;
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }

        static void Screenshots()
        {
            bool async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var cam = Object.FindAnyObjectByType<PlayerController>().cam;
            Transform t = cam.transform;
            Vector3 p0 = t.position;
            foreach (var extra in t.GetComponentsInChildren<Camera>()) if (extra != cam) extra.enabled = false; // no gun in front of the lens
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                void Shot(string name, Vector3 from, Vector3 at)
                {
                    t.position = from;
                    t.LookAt(at);
                    File.WriteAllBytes(ReportDir + "/" + name + ".png", Render(cam, rt));
                }
                foreach (var (n, yaw) in new[] { ("1b_start", 90f), ("1c_start", 180f), ("1d_start", 270f), ("1e_start", 0f) }) Shot(n, p0, p0 + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 1f, 10f));
                Shot("1_start", p0, p0 + new Vector3(12f, 0.5f, 24f));
                Shot("2_overview", new Vector3(-120f, 95f, -140f), new Vector3(20f, 0f, 40f));
                Shot("2b_north", new Vector3(-30f, 26f, 60f), new Vector3(20f, 0f, 104f));
                Shot("2c_east", new Vector3(70f, 30f, 20f), new Vector3(112f, 0f, 84f));
                Shot("2d_fences", new Vector3(2f, 2.4f, North - 9f), new Vector3(24f, 2.4f, North));
                Shot("2e_hole", new Vector3(-66f, 1.5f, North - 6f), new Vector3(-70f, 0.4f, North));
                Shot("2f_tower", new Vector3(8f, 1.8f, 94f), new Vector3(16f, 5f, 84f));
                Shot("3_gate", new Vector3(-13f, 1.9f, -86f), new Vector3(2f, 2f, -55f));
                Shot("4_yard", new Vector3(-24f, 1.8f, -4f), new Vector3(30f, 2.5f, 8f));
                Shot("5_vehicles", new Vector3(28f, 2.2f, -5f), new Vector3(42f, 1.2f, -17f));
                Shot("6_barracks", new Vector3(-54f, 1.8f, 43f), new Vector3(-63f, 1f, 49.6f));
                Shot("7_mess", new Vector3(-28f, 1.8f, 46f), new Vector3(-18f, 1f, 51f));
                Shot("8_heli", new Vector3(154f, 2.4f, -12f), new Vector3(172f, 2f, 0f));
                Shot("9b_far_north", new Vector3(-96f, 22f, 112f), new Vector3(10f, 0f, 150f));
                Shot("9c_motor_pool", new Vector3(-78f, 1.8f, 132f), new Vector3(-66f, 2.5f, 142f));
                Shot("9d_radio", new Vector3(12f, 2.2f, 134f), new Vector3(38f, 7f, 150f));
                Shot("9e_toilets", toiletsAt + new Vector3(2.4f, 1.7f, -5f), toiletsAt + Vector3.up * 1.1f);
                Shot("9f_manhole", bunkerAt + new Vector3(2.4f, 1.8f, -2.6f), bunkerAt);
                void Down(string n, float x, float z, float tx, float tz) => Shot(n, bunkerAt + new Vector3(x, Deep + 1.65f, z), bunkerAt + new Vector3(tx, Deep + 1.1f, tz));
                Down("b1_corridor", 0.6f, 0.6f, 20f, 0f); Down("b2_mess", 0f, 2.2f, 9f, 7f); Down("b3_kitchen", 22.6f, 2.2f, 17.5f, 8f); Down("b4_quarters", 24.6f, 2.4f, 33f, 7.5f); Down("b5_plans", 38f, 2.4f, 44f, 7f);
                Down("b6_showers", 8.2f, -2.2f, 2f, -8f); Down("b7_toilets", 16f, -2.4f, 11.5f, -8f); Down("b8_store", 25.8f, -2f, 20f, -8f); Down("b9_boilers", 27.2f, -2.2f, 32.5f, -7.5f); Down("b10_common", 37f, -2.2f, 42.5f, -7f);
                Shot("9_mountains", new Vector3(-60f, 14f, -100f), new Vector3(60f, 40f, 200f));
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                Object.DestroyImmediate(rt);
                EditorSceneManager.OpenScene(ScenePath); // back to the clean saved scene
            }
        }

        /// Finds every place to hide behind something, for the guards to fight from and to search.
        static void Cover()
        {
            var nav = Object.FindAnyObjectByType<RuntimeNavMesh>();
            NavMeshDataInstance baked = RuntimeNavMesh.Bake(nav.center, nav.size);
            var cover = Object.FindAnyObjectByType<CoverMap>();
            try { cover.spots = CoverMap.Collect(nav.center, nav.size); }
            finally { baked.Remove(); }
            report.AppendLine("cover spots: " + cover.spots.Length + " (" + cover.spots.Count(c => c.high) + " standing, " + cover.spots.Count(c => c.high && (c.left || c.right)) + " with a side to lean out)");
        }

        // ================================================================ self-check

        static void Validate()
        {
            var probe = Object.FindAnyObjectByType<RuntimeNavMesh>();
            NavMeshDataInstance baked = RuntimeNavMesh.Bake(probe.center, probe.size);
            try
            {
                int ok = 0;
                void Reach(Vector3 a, Vector3 b, string what)
                {
                    bool okA = NavMesh.SamplePosition(a, out NavMeshHit ha, 1.5f, NavMesh.AllAreas);
                    bool okB = NavMesh.SamplePosition(b, out NavMeshHit hb, 2.5f, NavMesh.AllAreas);
                    var path = new NavMeshPath();
                    if (okA && okB && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { ok++; return; }
                    report.AppendLine($"FAIL  {what}  (start {okA}, end {okB}, path {path.status})");
                }
                Vector3 gap = new Vector3(-115f, 0f, 21.2f);
                foreach (var m in markers)
                {
                    Vector3 p = m.Value.position;
                    if (m.Key == ObjectiveId.Extract) continue; // no guard walks that far; the self-test walks the trail
                    p += -m.Value.forward * 0.9f;
                    if (p.y < -3f) { p.y = Deep; Reach(bunkerAt + new Vector3(0f, Deep, 0f), p, "manhole -> " + m.Key); continue; }
                    p.y = 0f;
                    Reach(gap, p, "west gap -> " + m.Key);
                }
                Vector3 spawn = Object.FindAnyObjectByType<PlayerController>().transform.position;
                Reach(spawn, gap, "player start -> west gap");
                foreach (var g in placed)
                {
                    if (g.holdPosition || g.seated) continue;
                    if (g.waypoints.Length == 1) Reach(g.waypoints[0], gap, g.name);
                    for (int i = 0; g.waypoints.Length > 1 && i < g.waypoints.Length; i++) Reach(g.waypoints[i], g.waypoints[(i + 1) % g.waypoints.Length], g.name + " leg " + i);
                }
                foreach (var s in Object.FindAnyObjectByType<AlarmSystem>().spawnPoints) Reach(s.position, Vector3.zero, "reinforcement spawn");
                foreach (var b in towers) Reach(b.bottom.position, Vector3.zero, "tower ladder");
                foreach (var b in Object.FindObjectsByType<AlarmButton>()) Reach(b.stand.position, Vector3.zero, "alarm tower");
                foreach (var c in Object.FindObjectsByType<CctvComputer>()) Reach(c.transform.position - c.transform.forward * 0.9f - Vector3.up, Vector3.zero, "computer " + c.job);
                foreach (var s in Object.FindObjectsByType<SupplyPickup>()) if (!NavMesh.SamplePosition(new Vector3(s.transform.position.x, s.transform.position.y < -3f ? Deep : 0f, s.transform.position.z), out _, 3f, NavMesh.AllAreas)) report.AppendLine("WARN supply out of reach at " + s.transform.position);
                report.AppendLine("paths ok: " + ok + "   guards: " + placed.Count);
                report.AppendLine("player start clear: " + !Physics.CheckCapsule(spawn + Vector3.up * 0.55f, spawn + Vector3.up * 1.4f, 0.32f, Layers.Solid));
            }
            finally { baked.Remove(); }
        }
    }
}
