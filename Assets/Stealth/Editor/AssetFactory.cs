#pragma warning disable UAL0013
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ProjectStealth.EditorTools
{
    /// Textures, materials and models. Everything ends up as normal Unity assets under Assets/Stealth.
    public static class AssetFactory
    {
        public const string Root = "Assets/Stealth";

        // ================================================================ textures

        public static Texture2D Tex(string name, bool normal = false)
        {
            foreach (var ext in new[] { ".jpg", ".png" })
            {
                string path = Root + "/Textures/" + name + ext;
                if (File.Exists(path))
                {
                    Setup(path, normal, false);
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                }
            }
            return null;
        }

        /// A picture that holds numbers (metal, occlusion, smoothness), not colours.
        static Texture2D Data(string name)
        {
            string path = Root + "/Textures/" + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
            if (ti.sRGBTexture || ti.alphaIsTransparency || ti.anisoLevel != 8)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 4096;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Sprite Sprite(string name)
        {
            string path = Root + "/Textures/" + name + ".png";
            Setup(path, false, true);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void Setup(string path, bool normal, bool sprite)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            var type = sprite ? TextureImporterType.Sprite : normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool alpha = path.EndsWith(".png");
            bool cutout = path.Contains("Aanya_hair") || path.Contains("Fence") || path.Contains("Needles") || path.Contains("TreeFar") || path.Contains("/Fern") || path.Contains("/Grass") || path.Contains("/RoadEdge.");
            bool clamp = sprite || path.Contains("Blood") || path.Contains("TreeFar") || path.Contains("Flash") || path.Contains("Smoke") || path.Contains("Particle") || path.Contains("BulletHole") || path.Contains("Scorch") || path.Contains("GlassCrack") || path.Contains("Wound");
            var wrap = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (ti.textureType == type && ti.alphaIsTransparency == alpha && ti.wrapMode == wrap && ti.anisoLevel == 8 && ti.maxTextureSize == 4096 && (!sprite || ti.mipmapEnabled == path.Contains("Icon_"))) return;
            ti.textureType = type;
            ti.maxTextureSize = 4096;
            ti.anisoLevel = 8;
            ti.wrapMode = wrap;
            ti.alphaIsTransparency = alpha;
            ti.mipmapEnabled = !sprite || path.Contains("Icon_"); // symbols are also drawn very small
            if (sprite)
            {
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            if (cutout) { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.42f; }
            ti.SaveAndReimport();
        }

        // ================================================================ materials

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static Material Get(string name)
        {
            if (mats.TryGetValue(name, out var m) && m) return m;
            Debug.LogWarning("Project Stealth: no material called " + name);
            return mats["PaintGrey"];
        }

        static Material Asset(string name, string shader)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var s = Shader.Find(shader);
            if (!s) throw new Exception("Shader not found: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != s) m.shader = s;
            mats[name] = m;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Lit(string name, Color color, string texture = null, float metresPerTile = 1f, float smooth = 0.2f, float metal = 0f, float glow = 0f, float bump = 1f)
        {
            var m = Asset(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (texture != null)
            {
                m.SetTexture("_BaseMap", Tex(texture));
                m.SetTextureScale("_BaseMap", Vector2.one / metresPerTile);
                Texture2D n = Tex(texture + "_N", true);
                if (n)
                {
                    m.SetTexture("_BumpMap", n);
                    m.SetFloat("_BumpScale", bump);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            // Big surfaces have a mask: where they are worn, wet, rusty or dusty they shine differently.
            var shine = texture == null ? 0f : texture == "Concrete" ? 0.27f : texture == "Plaster" ? 0.13f : texture == "Asphalt" ? 0.57f : texture == "Metal" ? 0.59f : texture == "Tiles" ? 0.62f : texture == "Planks" ? 0.28f : texture == "Brick" ? 0.14f : 0f;
            Texture2D mask = shine > 0f || texture == "Scuffed" ? Data(texture + "_Mask") : null;
            if (mask)
            {
                m.SetTexture("_OcclusionMap", mask);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
                if (shine > 0f && (metal <= 0f || texture == "Metal"))
                {
                    m.SetTexture("_MetallicGlossMap", mask);
                    m.SetFloat("_Smoothness", Mathf.Clamp01(smooth / shine));
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            if (glow > 0f)
            {
                m.SetColor("_EmissionColor", color * glow);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            }
            return m;
        }

        /// Full PBR set painted for one model: colour, metal + occlusion + smoothness, and normals.
        static Material Surface(string name, string textures, string shader = "Universal Render Pipeline/Lit", float smooth = 1f)
        {
            var m = Asset(name, shader);
            Texture2D mask = Data(textures + "_Mask");
            m.SetTexture("_BaseMap", Tex(textures + "_Base"));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetTexture("_BumpMap", Tex(textures + "_Normal", true));
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.EnableKeyword("_OCCLUSIONMAP");
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        /// A lit-up screen showing a picture.
        static Material Picture(string name, float glow)
        {
            var m = Lit(name, Color.black, null, 1f, 0.75f);
            m.SetTexture("_EmissionMap", Tex(name));
            Matt(m);
            m.SetColor("_EmissionColor", Color.white * glow);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            return m;
        }

        /// Lets the wind move it.
        static void Plant(string name, float lean, float tremble, bool grass)
        {
            var m = mats[name];
            int queue = m.renderQueue;
            m.shader = Shader.Find("Stealth/Plant");
            m.renderQueue = queue;
            m.SetFloat("_ClearCoatMask", lean);
            m.SetFloat("_ClearCoatSmoothness", tremble);
            m.SetFloat("_Parallax", grass ? 1f : 0f);
            m.enableInstancing = true;
        }

        static Material Cutout(string name, Color color, string texture, float cutoff = 0.42f, float smooth = 0.1f)
        {
            var m = Lit(name, color, texture, 1f, smooth);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", cutoff);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.enableInstancing = true;
            return m;
        }

        static Material Fade(string name, string shader, string texture, Color color, bool additive = false, float smooth = 0f)
        {
            var m = Asset(name, shader);
            if (texture != null) m.SetTexture("_BaseMap", Tex(texture));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_BlendModePreserveSpecular", 0f); // otherwise the clear corners of a decal shine as a square
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        /// No shine at all: under a strong lamp a shiny decal turns white.
        static Material Matt(Material m)
        {
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static void MakeMaterials()
        {
            mats.Clear();
            // surfaces
            Lit("Concrete", C(0.80f, 0.80f, 0.78f), "Concrete", 4f, 0.15f);
            Lit("ConcreteDark", C(0.38f, 0.40f, 0.42f), "Concrete", 4f, 0.40f);
            Lit("PlasterCream", C(0.82f, 0.77f, 0.64f), "Plaster", 5f, 0.12f);
            Lit("PlasterGreen", C(0.52f, 0.60f, 0.50f), "Plaster", 5f, 0.12f);
            Lit("PlasterGrey", C(0.66f, 0.68f, 0.70f), "Plaster", 5f, 0.12f);
            Lit("Brick", C(0.86f, 0.80f, 0.76f), "Brick", 3f, 0.14f);
            Lit("BrickPale", C(1.15f, 1.12f, 1.05f), "Brick", 3f, 0.14f);
            Lit("TilesWhite", C(0.84f, 0.86f, 0.85f), "Tiles", 1.2f, 0.72f);
            Lit("Plinth", C(0.30f, 0.32f, 0.31f), "Concrete", 4f, 0.15f);
            Lit("Asphalt", C(0.56f, 0.57f, 0.61f), "Asphalt", 5f, 0.60f, 0f, 0f, 0.55f);
            Lit("Planks", C(0.6f, 0.56f, 0.52f), "Planks", 1.6f, 0.2f);
            Lit("Tiles", C(0.72f, 0.74f, 0.72f), "Tiles", 2.4f, 0.55f);
            Lit("MetalSheet", C(0.52f, 0.56f, 0.58f), "Metal", 3f, 0.35f, 0.35f);
            Lit("MetalGreen", C(0.33f, 0.42f, 0.33f), "Metal", 3f, 0.35f, 0.3f);
            Lit("MetalRed", C(0.50f, 0.22f, 0.17f), "Metal", 3f, 0.35f, 0.3f);
            Lit("MetalRoof", C(0.33f, 0.38f, 0.34f), "Metal", 2.5f, 0.62f, 0.35f);
            // model paints
            Lit("PaintGreen", C(0.37f, 0.42f, 0.27f), "Scuffed", 1.2f, 0.56f, 0.05f);
            Lit("PaintDark", C(0.20f, 0.215f, 0.20f), "Scuffed", 1.2f, 0.35f, 0.1f);
            Lit("PaintRed", C(0.72f, 0.14f, 0.10f), "Scuffed", 1f, 0.4f, 0.05f);
            Lit("PaintWhite", C(1.25f, 1.26f, 1.24f), "Scuffed", 1.5f, 0.4f, 0f);
            Lit("PaintYellow", C(1.15f, 0.78f, 0.12f), "Scuffed", 1f, 0.4f, 0.05f);
            Lit("PaintGrey", C(0.72f, 0.75f, 0.77f), "Scuffed", 1f, 0.4f, 0.15f);
            Lit("PaintBlue", C(0.22f, 0.36f, 0.52f), "Scuffed", 1f, 0.4f, 0.1f);
            Lit("TankWhite", C(1.2f, 1.2f, 1.18f), "Scuffed", 3f, 0.62f, 0.05f);
            Lit("BarrelRed", C(0.86f, 0.13f, 0.08f), "Scuffed", 1f, 0.5f, 0.1f);
            Lit("ContainerBlue", C(0.20f, 0.34f, 0.47f), "Scuffed", 2f, 0.60f, 0.15f);
            Lit("ContainerRed", C(0.55f, 0.20f, 0.14f), "Scuffed", 2f, 0.60f, 0.15f);
            Lit("ContainerGreen", C(0.26f, 0.40f, 0.28f), "Scuffed", 2f, 0.60f, 0.15f);
            Lit("Rust", C(0.62f, 0.33f, 0.20f), "Metal", 1f, 0.15f, 0.2f);
            Lit("Burnt", C(0.06f, 0.055f, 0.05f), "Metal", 3f, 0.05f);
            Lit("Steel", C(0.72f, 0.74f, 0.77f), "Scuffed", 0.6f, 0.62f, 0.85f);
            Lit("Gunmetal", C(0.095f, 0.10f, 0.112f), "Scuffed", 0.25f, 0.42f, 0.45f, 0f, 0.5f);
            Lit("Polymer", C(0.105f, 0.11f, 0.115f), "Fabric", 0.05f, 0.34f, 0f, 0f, 0.25f);
            Lit("PolymerTan", C(0.62f, 0.52f, 0.37f), "Fabric", 0.05f, 0.3f, 0f, 0f, 0.25f);
            Lit("PolymerGreen", C(0.35f, 0.40f, 0.27f), "Fabric", 0.05f, 0.3f, 0f, 0f, 0.25f);
            Lit("Plum", C(0.17f, 0.055f, 0.045f), "Scuffed", 0.4f, 0.58f);
            Lit("Bandage", C(1.5f, 1.45f, 1.32f), "Fabric", 3f, 0.05f, 0f, 0f, 0.6f);
            Lit("PhoneOff", C(0.012f, 0.013f, 0.015f), null, 1f, 0.9f);
            Picture("ScreenHacked", 1.5f);
            Lit("Cable", C(0.75f, 0.75f, 0.73f), null, 1f, 0.45f);
            Picture("PhoneScreen", 2.2f);
            Picture("ScreenCctv", 1.5f);
            Lit("Wood", C(0.58f, 0.33f, 0.18f), "Planks", 0.5f, 0.5f);
            Lit("Aanya_body", C(1f, 1f, 1f), "Aanya_body", 1f, 0.20f);
            Lit("Aanya_gear", C(1f, 1f, 1f), "Aanya_gear", 1f, 0.14f); Lit("Aanya_strap", C(1f, 1f, 1f), "Aanya_strap", 1f, 0.20f);
            Lit("Aanya_pouch", C(1f, 1f, 1f), "Aanya_pouch", 1f, 0.14f);
            Lit("Aanya_cap", C(0.135f, 0.150f, 0.105f), "Fabric", 1f, 0.10f);
            { var pouch = Get("Aanya_pouch"); pouch.SetTexture("_BumpMap", Tex("Aanya_gear_N", true)); pouch.EnableKeyword("_NORMALMAP"); }
            {
                var face = Asset("Aanya_head", "Stealth/Skin");
                face.SetTexture("_BaseMap", Tex("Aanya_head")); face.SetTexture("_BumpMap", Tex("Aanya_head_N", true)); face.SetColor("_BaseColor", C(0.72f, 0.665f, 0.625f)); face.SetFloat("_Smoothness", 0.38f); face.SetFloat("_BumpScale", 0.6f); face.EnableKeyword("_NORMALMAP");
                var hair = Cutout("Aanya_hair", C(1f, 1f, 1f), "Aanya_hair", 0.30f, 0.30f); hair.SetFloat("_Cull", 0f); hair.SetTexture("_BumpMap", Tex("Aanya_hair_N", true)); hair.SetFloat("_BumpScale", 1.4f); hair.EnableKeyword("_NORMALMAP");
            }
            Lit("Keyboard", C(0.92f, 0.92f, 0.92f), "Keyboard", 1f, 0.32f);
            Lit("HeliPaint", C(0.10f, 0.115f, 0.10f), null, 1f, 0.42f, 0.25f); Lit("HeliInside", C(0.20f, 0.21f, 0.20f), null, 1f, 0.25f, 0.1f);
            Lit("ChuteA", C(0.26f, 0.31f, 0.22f), null, 1f, 0.12f); Lit("ChuteB", C(0.42f, 0.44f, 0.33f), null, 1f, 0.12f);
            Lit("GraveStone", C(0.50f, 0.51f, 0.48f), "Concrete", 2.4f, 0.22f); Lit("GraveEarth", C(0.55f, 0.46f, 0.38f), "T_Dirt", 1.2f, 0.1f);
            Lit("GraveDark", C(0.10f, 0.10f, 0.095f), null, 1f, 0.1f);
            Lit("Brass", C(0.86f, 0.62f, 0.26f), null, 1f, 0.7f, 1f);
            Lit("Blade", C(0.75f, 0.77f, 0.80f), "Scuffed", 0.2f, 0.82f, 1f, 0f, 0.3f);
            Lit("Rubber", C(0.075f, 0.075f, 0.08f), "Fabric", 0.08f, 0.18f, 0f, 0f, 0.4f);
            Lit("Plastic", C(0.17f, 0.17f, 0.18f), null, 1f, 0.45f);
            Lit("Canvas", C(0.46f, 0.47f, 0.33f), "Fabric", 0.5f, 0.05f);
            Lit("Fabric", C(0.42f, 0.45f, 0.36f), "Fabric", 0.4f, 0.05f);
            Lit("Blanket", C(0.36f, 0.42f, 0.30f), "Fabric", 0.3f, 0.05f);
            Lit("Pillow", C(1.1f, 1.08f, 1f), "Fabric", 0.3f, 0.05f);
            Lit("Sand", C(0.62f, 0.53f, 0.37f), "Fabric", 0.35f, 0.26f);
            Lit("Cardboard", C(0.86f, 0.66f, 0.44f), "Scuffed", 1f, 0.08f);
            Lit("CrateWood", C(0.62f, 0.56f, 0.49f), "Planks", 1f, 0.36f);
            Lit("CrateDark", C(0.55f, 0.47f, 0.40f), "Planks", 1f, 0.15f);
            Lit("Timber", C(0.44f, 0.37f, 0.31f), "Planks", 1.2f, 0.12f);
            Lit("Glass", C(0.05f, 0.075f, 0.085f), null, 1f, 0.94f, 0.1f);
            Lit("Lens", C(0.05f, 0.07f, 0.12f), null, 1f, 0.96f, 0.3f);
            Lit("HeadLight", C(0.85f, 0.85f, 0.8f), null, 1f, 0.9f, 0.1f);
            Lit("TailLight", C(0.45f, 0.03f, 0.02f), null, 1f, 0.8f);
            // lights
            Lit("Bulb", C(1f, 0.86f, 0.62f), null, 1f, 0.5f, 0f, 7f);
            Lit("BulbCool", C(0.85f, 0.94f, 1f), null, 1f, 0.5f, 0f, 6f);
            Lit("BulbOff", C(0.14f, 0.14f, 0.14f), null, 1f, 0.5f);
            Lit("GlowRed", C(1f, 0.10f, 0.06f), null, 1f, 0.5f, 0f, 5f);
            Lit("GlowGreen", C(0.15f, 1f, 0.35f), null, 1f, 0.5f, 0f, 3.5f);
            Lit("LaserLens", C(0.4f, 0.02f, 0.02f), null, 1f, 0.9f, 0f, 5f);
            Lit("Screen", C(0.16f, 0.45f, 0.95f), null, 1f, 0.7f, 0f, 1.8f);
            Lit("ScreenRed", C(0.95f, 0.16f, 0.10f), null, 1f, 0.7f, 0f, 1.8f);
            Lit("ScreenGreen", C(0.14f, 0.9f, 0.42f), null, 1f, 0.7f, 0f, 1.8f);
            // nature
            Lit("RockA", C(0.82f, 0.82f, 0.8f), "RockA", 1f, 0.12f);
            Lit("RockB", C(0.9f, 0.9f, 0.88f), "RockB", 1f, 0.12f);
            Lit("DeadTree", C(1.1f, 1.05f, 1f), "DeadTree", 1f, 0.05f);
            Lit("TreeStump", C(1f, 1f, 1f), "TreeStump", 1f, 0.05f);
            foreach (var r in new[] { "RuinA", "RuinB", "RuinC" }) Lit(r, C(0.95f, 0.95f, 0.93f), r, 1f, 0.1f);
            foreach (var b in new[] { "FirBark", "PineBark", "PineTrunk" }) { Lit(b, Color.white, b, 1f, 0.06f).enableInstancing = true; Plant(b, 0.34f, 0f, false); }
            mats["FirTrunk"] = mats["PineTrunk"];
            { var n = Cutout("Needles", C(0.60f, 0.64f, 0.56f), "Needles", 0.34f, 0.04f); n.SetFloat("_BumpScale", 0.9f); }
            Plant("Needles", 0.34f, 0.035f, false);
            Cutout("TreeFar", C(0.66f, 0.72f, 0.62f), "TreeFar", 0.40f);
            Cutout("Fern", C(0.9f, 0.95f, 0.85f), "Fern", 0.4f);
            Cutout("Grass", C(0.85f, 0.9f, 0.72f), "Grass", 0.35f);
            Cutout("RoadEdge", C(0.60f, 0.58f, 0.55f), "RoadEdge", 0.4f, 0.44f).SetFloat("_Cull", 2f);
            Plant("Fern", 0.55f, 0.03f, true);
            Plant("Grass", 1f, 0.05f, true);
            var f = Cutout("Fence", C(0.75f, 0.77f, 0.8f), "Fence", 0.4f, 0.4f);
            f.SetFloat("_Metallic", 0.3f);
            // soldiers
            foreach (var who in new[] { "Rifleman", "Shotgunner", "Heavy", "Sniper", "Officer", "Kabir" })
                foreach (var part in new[] { "body", "head", "helmet", "equipment" })
                    if (Tex(who + "_" + part))
                    {
                        if (part != "head") { Lit(who + "_" + part, C(1.05f, 1.05f, 1.05f), who + "_" + part, 1f, 0.16f); continue; }
                        var face = Asset(who + "_head", "Stealth/Skin");
                        face.SetTexture("_BaseMap", Tex(who + "_head"));
                        face.SetTexture("_BumpMap", Tex(who + "_head_N", true));
                        face.SetColor("_BaseColor", C(0.92f, 0.92f, 0.92f));
                        face.SetFloat("_Smoothness", 0.40f);
                        face.SetFloat("_ClearCoatMask", 0.85f);
                        face.EnableKeyword("_NORMALMAP");
                    }
            // your own arms and guns, each with its own painted texture set
            Surface("Player_arms", "Arm", "Stealth/Skin").SetColor("_BaseColor", C(0.80f, 0.78f, 0.78f));
            foreach (var g in new[] { "Pistol", "Sniper", "Shotgun", "Lmg", "Knife", "Grenade", "Binoculars", "Smg", "Ak", "Phone", "Plug", "Slug", "Roll", "Shell", "Laser" }) 
            {
                var m = Surface("Gun_" + g, "Gun_" + g);
                m.SetColor("_BaseColor", C(0.86f, 0.86f, 0.88f));
                m.SetFloat("_ScreenSpaceReflections", 0f);
                m.EnableKeyword("_SCREENSPACEREFLECTIONS_OFF");
            }
            Lit("Side_combat_knife", Color.white, "Side_combat_knife", 1f, 0.3f);
            Lit("Side_pistol", Color.white, "Side_pistol", 1f, 0.35f);
            // effects
            const string P = "Universal Render Pipeline/Particles/Unlit", L = "Universal Render Pipeline/Lit";
            Fade("Particle", P, "Particle", Color.white);
            var pane = Fade("SightGlass", L, null, new Color(0.10f, 0.16f, 0.20f, 0.10f), false, 0.97f);
            Matt(pane);
            Fade("SmokeFx", P, "Smoke", Color.white);
            Fade("FlashFx", P, "Flash", new Color(2.6f, 2.1f, 1.5f, 1f), true);
            Fade("BulletHoleFx", L, "BulletHole", Color.white);
            Matt(Fade("BloodPoolFx", L, "BloodPool", Color.white, false, 0.3f));
            Fade("GlassCrackFx", L, "GlassCrack", new Color(0.86f, 0.92f, 0.95f, 0.9f));
            Lit("DeadScreen", C(0.012f, 0.013f, 0.015f), null, 1f, 0.86f);
            Matt(Fade("ScorchFx", L, "Scorch", Color.white));
            Fade("WoundFx", L, "Wound", Color.white, false, 0.72f);
            for (int i = 0; i < 4; i++)
            {
                var b = Matt(Fade("BloodSplat" + i, L, "Blood", Color.white, false, 0.3f));
                b.SetTextureScale("_BaseMap", Vector2.one * 0.5f);
                b.SetTextureOffset("_BaseMap", new Vector2(i % 2 * 0.5f, i / 2 * 0.5f));
            }
            Asset("Rain", "Stealth/Rain");
            void Burn(string name, float heat, float cool, float glow, float smoke, float flame) { var m = Asset(name, "Stealth/Fire"); m.SetFloat("_Heat", heat); m.SetFloat("_Cool", cool); m.SetFloat("_Glow", glow); m.SetFloat("_Smoke", smoke); m.SetFloat("_Flame", flame); }
            Burn("FireFx", 1.0f, 1.7f, 4.6f, 0.9f, 0f); Burn("FlameFx", 0.95f, 0.6f, 3.4f, 0.10f, 1f); Burn("HeavySmokeFx", 0.42f, 5f, 5f, 0.95f, 0f);
            Fade("BoltFx", P, null, new Color(9f, 11f, 18f, 1f), true);
            Lit("Bone", C(0.80f, 0.66f, 0.52f), "Plaster", 0.5f, 0.62f, 0f, 0f, 0.6f);
            Lit("Fat", C(0.72f, 0.42f, 0.22f), "Plaster", 0.3f, 0.75f, 0f, 0f, 1f);
            Lit("Brain", C(0.62f, 0.23f, 0.21f), "Plaster", 0.3f, 0.80f, 0f, 0f, 0.8f);
            Lit("Soup", C(0.72f, 0.30f, 0.08f), null, 1f, 0.8f);
            Lit("Gore", C(0.34f, 0.018f, 0.014f), "Plaster", 0.35f, 0.82f, 0f, 0f, 1.6f);
            Asset("Splash", "Stealth/Splash");
            Asset("Puddle", "Stealth/Puddle");
            Asset("Drip", "Stealth/Drip");
            Asset("Marks", "Stealth/Mark").SetTexture("_MainTex", Data("Marks"));
            Asset("Tracks", "Stealth/Mark").SetTexture("_MainTex", Data("Marks_Tracks"));
            var leaf = Asset("LeafFx", "Universal Render Pipeline/Particles/Simple Lit");
            leaf.SetTexture("_BaseMap", Tex("Leaf"));
            leaf.SetColor("_BaseColor", Color.white);
            leaf.SetFloat("_AlphaClip", 1f); leaf.SetFloat("_Cutoff", 0.4f); leaf.SetFloat("_Cull", 0f);
            leaf.EnableKeyword("_ALPHATEST_ON");
            leaf.renderQueue = (int)RenderQueue.AlphaTest;
            Asset("Laser", "Stealth/Laser");
            Asset("Highlight", "Stealth/Highlight");
            Asset("XRay", "Stealth/XRay").SetColor("_Color", new Color(0.85f, 0.20f, 0.07f, 0.75f));
            Asset("GuardMask", "Stealth/GuardMask");
            Asset("Heat", "Stealth/Heat");
        }

        // ================================================================ models (.bytes written by the modelling scripts)

        public class Piece { public string name; public Vector3 pivot; public Mesh mesh; public string[] materials; }

        static readonly Dictionary<string, List<Piece>> models = new Dictionary<string, List<Piece>>();

        public static void ClearModels() { models.Clear(); }

        public static List<Piece> Model(string file)
        {
            if (models.TryGetValue(file, out var list) && list.All(p => p.materials.Length == 0 || p.mesh)) return list;
            list = new List<Piece>();
            string holder = Root + "/Generated/" + file + ".asset";
            AssetDatabase.DeleteAsset(holder);
            bool first = true;
            using (var r = new BinaryReader(File.OpenRead(Root + "/Models/" + file + ".bytes")))
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "STM1") throw new Exception("Bad model file " + file);
                string Str() => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                int objects = r.ReadInt32();
                for (int o = 0; o < objects; o++)
                {
                    var p = new Piece { name = Str(), pivot = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
                    int parts = r.ReadInt32();
                    p.materials = new string[parts];
                    if (parts > 0)
                    {
                        var v = new List<Vector3>();
                        var n = new List<Vector3>();
                        var uv = new List<Vector2>();
                        var tris = new List<int[]>();
                        for (int k = 0; k < parts; k++)
                        {
                            p.materials[k] = Str();
                            int nv = r.ReadInt32(), ni = r.ReadInt32(), start = v.Count;
                            for (int i = 0; i < nv; i++) v.Add(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                            for (int i = 0; i < nv; i++) n.Add(new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
                            for (int i = 0; i < nv; i++) uv.Add(new Vector2(r.ReadSingle(), r.ReadSingle()));
                            var t = new int[ni];
                            for (int i = 0; i < ni; i++) t[i] = r.ReadInt32() + start;
                            // Make every triangle face the same way as its normals.
                            for (int i = 0; i + 2 < ni; i += 3)
                            {
                                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                                if (Vector3.Dot(face, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
                            }
                            // Grass lights evenly when its normals point at the sky.
                            if (p.materials[k] == "Grass" || p.materials[k] == "Fern")
                                for (int i = start; i < v.Count; i++) n[i] = (n[i] * 0.15f + Vector3.up).normalized;
                            tris.Add(t);
                        }
                        var m = new Mesh { name = file + " " + p.name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                        m.SetVertices(v);
                        m.SetNormals(n);
                        m.SetUVs(0, uv);
                        m.subMeshCount = parts;
                        for (int k = 0; k < parts; k++) m.SetTriangles(tris[k], k);
                        m.RecalculateTangents();
                        m.RecalculateBounds();
                        if (first) AssetDatabase.CreateAsset(m, holder);
                        else AssetDatabase.AddObjectToAsset(m, holder);
                        first = false;
                        p.mesh = m;
                    }
                    list.Add(p);
                }
            }
            models[file] = list;
            return list;
        }

        public enum Solid { None, Box, Mesh }

        /// Places a model in the scene. Parts become children; "@name" anchors become empty transforms.
        public static Transform Spawn(string file, Transform parent, Vector3 pos, float yaw = 0f, Solid solid = Solid.None, bool metal = false,
                                      Dictionary<string, string> swap = null, string only = null, float scale = 1f)
        {
            var root = new GameObject(file).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.localScale = Vector3.one * scale;
            if (file == "Bunk" && solid == Solid.Box) solid = Solid.Mesh; // a plain box would shield whoever sleeps in it
            var all = new Bounds();
            bool any = false;
            foreach (var p in Model(file))
            {
                if (only != null && p.name != only) continue;
                var go = new GameObject(p.name.TrimStart('@'));
                go.transform.SetParent(root, false);
                go.transform.localPosition = p.pivot;
                if (!p.mesh) continue;
                go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = p.materials.Select(m => Get(swap != null && swap.TryGetValue(m, out var s) ? s : m)).ToArray();
                if (solid == Solid.Mesh)
                {
                    var c = go.AddComponent<MeshCollider>();
                    c.sharedMesh = p.mesh;
                    if (metal) c.sharedMaterial = MetalPhysics;
                }
                var b = p.mesh.bounds;
                b.center += p.pivot;
                if (any) all.Encapsulate(b); else all = b;
                any = true;
            }
            if (solid == Solid.Box && any)
            {
                var c = root.gameObject.AddComponent<BoxCollider>();
                c.center = all.center;
                c.size = all.size;
                if (metal) c.sharedMaterial = MetalPhysics;
            }
            return root;
        }

        static PhysicsMaterial metalPhysics;
        public static PhysicsMaterial MetalPhysics
        {
            get
            {
                if (metalPhysics) return metalPhysics;
                string path = Root + "/Settings/Metal.physicMaterial";
                metalPhysics = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
                if (!metalPhysics)
                {
                    metalPhysics = new PhysicsMaterial("Metal") { dynamicFriction = 0.4f, staticFriction = 0.4f };
                    AssetDatabase.CreateAsset(metalPhysics, path);
                }
                return metalPhysics;
            }
        }
    }
}
