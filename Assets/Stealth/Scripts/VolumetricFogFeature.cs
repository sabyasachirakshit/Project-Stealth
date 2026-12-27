using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    /// Fog that catches the moon and every lamp, with their shadows. Drawn at low resolution, then laid over the picture.
    public class VolumetricFogFeature : ScriptableRendererFeature
    {
        public Shader shader;
        [Range(2, 6), Tooltip("2 = half resolution. Higher is faster and softer.")]
        public int shrink = 3;
        public float density = 0.018f;
        [Tooltip("Fog is full up to this height, then thins out.")]
        public float groundHeight = 1.5f;
        public float falloff = 9f;
        public float reach = 85f;
        [Range(0f, 4f)] public float moon = 0.22f;
        [Range(0f, 4f)] public float lamps = 0.30f;
        [Range(0f, 4f), Tooltip("Searchlight beams.")] public float beams = 1f;
        [Range(0f, 4f)] public float sky = 0.42f;
        [Range(0f, 1f)] public float indoors = 0.22f;
        public Color colour = new Color(0.86f, 0.92f, 1f);

        /// Turned down by night vision and thermal, and by the graphics menu.
        public static float Strength = 1f;
        /// The CCTV picture looks through less of it.
        public static float Thin = 1f;
        /// Thinner in the daytime, or everything would be white.
        public static float Daylight;
        /// Added to "shrink" on lower graphics settings.
        public static int Coarser;

        static readonly int OverOn = Shader.PropertyToID("_FogOverOn");
        Material material;
        FogPass pass;
        BeamPass beamPass;
        SunPass sunPass;

        /// Set by DayCycle: direction to the sun and how strong its rays are (0 = none), and their colour.
        public static Vector4 Sun;
        public static Color SunColour;
        public static float SunFog = 1f;
        public static string Target = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Strength = Thin = 1f; Coarser = 0; Daylight = 0f; Sun = Vector4.zero; SunFog = 1f; }

        public override void Create()
        {
            if (!shader) shader = Shader.Find("Hidden/Stealth/VolumetricFog");
            pass = new FogPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
            sunPass = new SunPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
            beamPass = new BeamPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var cam = data.cameraData;
            Shader.SetGlobalFloat(OverOn, 0f);
            if (Strength <= 0.01f || cam.renderType == CameraRenderType.Overlay || cam.cameraType != CameraType.Game && cam.cameraType != CameraType.SceneView || cam.camera.orthographic) return;
            if (!material && shader) material = CoreUtils.CreateEngineMaterial(shader);
            if (!material) return;
            Shader.SetGlobalFloat(OverOn, 1f);
            pass.material = material;
            pass.settings = this;
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(pass);
            beamPass.material = material;
            beamPass.settings = this;
            beamPass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(beamPass);
            if (Sun.w <= 0.01f || cam.cameraType != CameraType.Game || cam.camera.targetTexture) return;
            Vector3 at = cam.camera.WorldToViewportPoint(cam.camera.transform.position + (Vector3)Sun * 1000f);
            float facing = Vector3.Dot(cam.camera.transform.forward, Sun);
            if (at.z <= 0f || facing < 0.25f) return;
            sunPass.material = material;
            sunPass.at = at;
            sunPass.strength = Sun.w * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.7f, facing));
            sunPass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(sunPass);
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(material); }

        /// Rays of the sun between trees and buildings.
        class SunPass : ScriptableRenderPass
        {
            public Material material;
            public Vector3 at;
            public float strength;
            static readonly int Aim = Shader.PropertyToID("_SunAim"), At = Shader.PropertyToID("_SunAt"), Tint = Shader.PropertyToID("_SunTint");
            class Data { public TextureHandle source; public Material material; public int index; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                var cam = frame.Get<UniversalCameraData>();
                if (res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid()) return;
                var d = cam.cameraTargetDescriptor;
                if (Target == "") Target = d.graphicsFormat + ", hdr " + cam.isHdrEnabled + ", colours " + res.activeColorTexture.GetDescriptor(graph).format;
                d.width = Mathf.Max(1, d.width / 3);
                d.height = Mathf.Max(1, d.height / 3);
                d.msaaSamples = 1;
                d.depthStencilFormat = GraphicsFormat.None;
                d.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                d.useMipMap = false;
                material.SetVector(Aim, new Vector4(Sun.x, Sun.y, Sun.z, strength));
                material.SetVector(At, at);
                material.SetColor(Tint, SunColour);
                TextureHandle a = UniversalRenderer.CreateRenderGraphTexture(graph, d, "Sun A", false, FilterMode.Bilinear), b = UniversalRenderer.CreateRenderGraphTexture(graph, d, "Sun B", false, FilterMode.Bilinear);
                Draw(graph, res, TextureHandle.nullHandle, a, 5);
                Draw(graph, res, a, b, 6);
                Draw(graph, res, b, a, 7);
                Draw(graph, res, a, res.activeColorTexture, 8);
            }

            void Draw(RenderGraph graph, UniversalResourceData res, TextureHandle from, TextureHandle to, int index)
            {
                using var builder = graph.AddRasterRenderPass<Data>("Sun rays", out var data);
                data.source = from; data.material = material; data.index = index;
                if (from.IsValid()) builder.UseTexture(from);
                builder.UseTexture(res.cameraDepthTexture);
                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(to, 0);
                builder.SetRenderFunc(static (Data p, RasterGraphContext c) =>
                {
                    if (p.source.IsValid()) Blitter.BlitTexture(c.cmd, p.source, new Vector4(1f, 1f, 0f, 0f), p.material, p.index);
                    else Blitter.BlitTexture(c.cmd, new Vector4(1f, 1f, 0f, 0f), p.material, p.index);
                });
            }
        }

        /// Searchlights: sharp cones at full resolution, over rain and puddles too.
        class BeamPass : ScriptableRenderPass
        {
            public Material material;
            public VolumetricFogFeature settings;

            const int Max = 8;
            static readonly int Place = Shader.PropertyToID("_BeamPlace"), Aim = Shader.PropertyToID("_BeamAim"), Tint = Shader.PropertyToID("_BeamColour"), Count = Shader.PropertyToID("_BeamCount"), Power = Shader.PropertyToID("_BeamPower"), Lens = Shader.PropertyToID("_BeamLens");
            readonly Vector4[] place = new Vector4[Max], aim = new Vector4[Max], tint = new Vector4[Max], lens = new Vector4[Max];

            class Data { public Material material; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                if (res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid()) return;
                var lights = frame.Get<UniversalLightData>();
                int n = 0, number = 0;
                for (int i = 0; i < lights.visibleLights.Length && n < Max; i++)
                {
                    if (i == lights.mainLightIndex) continue;
                    int mine = number++; // the shader counts lights like this, too
                    var l = lights.visibleLights[i];
                    if (l.lightType != LightType.Spot || l.spotAngle > 30f) continue;
                    Matrix4x4 m = l.localToWorldMatrix;
                    Vector3 at = m.GetColumn(3), to = ((Vector3)m.GetColumn(2)).normalized;
                    // The beam leaves the glass as wide as the glass, so its tip lies a little behind the lamp.
                    float half = l.spotAngle * 0.5f * Mathf.Deg2Rad, seen = half * 0.88f, back = (l.range > 45f ? 0.17f : 0.04f) / Mathf.Tan(seen);
                    at -= to * 0.14f;
                    lens[n] = new Vector4(back, Mathf.Tan(half), 0f, 0f);
                    Vector3 tip = at - to * back;
                    place[n] = new Vector4(tip.x, tip.y, tip.z, l.range);
                    aim[n] = new Vector4(to.x, to.y, to.z, Mathf.Cos(seen));
                    tint[n++] = new Vector4(l.finalColor.r, l.finalColor.g, l.finalColor.b, mine);
                }
                if (n == 0) return;
                material.SetVectorArray(Place, place);
                material.SetVectorArray(Aim, aim);
                material.SetVectorArray(Tint, tint);
                material.SetVectorArray(Lens, lens);
                material.SetInteger(Count, n);
                material.SetFloat(Power, settings.density * settings.lamps * 0.72f * settings.beams * Strength * Thin * Mathf.Lerp(1f, 0.3f, Daylight));

                using var builder = graph.AddRasterRenderPass<Data>("Beams", out var data);
                data.material = material;
                builder.UseTexture(res.cameraDepthTexture);
                if (res.additionalShadowsTexture.IsValid()) builder.UseTexture(res.additionalShadowsTexture);
                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(res.activeColorTexture, 0);
                builder.SetRenderFunc(static (Data d, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, new Vector4(1f, 1f, 0f, 0f), d.material, 4));
            }
        }

        class FogPass : ScriptableRenderPass
        {
            public Material material;
            public VolumetricFogFeature settings;

            static readonly int Shape = Shader.PropertyToID("_FogShape"), Light = Shader.PropertyToID("_FogLight"), Colour = Shader.PropertyToID("_FogColor"), Texel = Shader.PropertyToID("_FogTexel"), Over = Shader.PropertyToID("_FogOver"), Steps = Shader.PropertyToID("_FogSteps");

            class Data { public TextureHandle source; public Material material; public int index; }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>();
                var cam = frame.Get<UniversalCameraData>();
                if (res.isActiveTargetBackBuffer || !res.cameraDepthTexture.IsValid()) return;

                // Through a scope or binoculars every coarse pixel is magnified, so look closer and smooth more.
                bool zoomed = cam.camera.fieldOfView < 32f;
                int shrink = zoomed ? Mathf.Min(2, settings.shrink) : settings.shrink;
                material.SetFloat(Steps, zoomed ? 46f : 22f);
                var d = cam.cameraTargetDescriptor;
                d.width = Mathf.Max(1, d.width / (shrink + Coarser));
                d.height = Mathf.Max(1, d.height / (shrink + Coarser));
                d.msaaSamples = 1;
                d.depthStencilFormat = GraphicsFormat.None;
                d.graphicsFormat = GraphicsFormat.R16G16B16A16_SFloat;
                d.useMipMap = false;
                material.SetVector(Shape, new Vector4(settings.density * Strength * Thin * Mathf.Lerp(1f, 0.42f, Daylight), settings.groundHeight, settings.falloff, settings.reach));
                material.SetVector(Light, new Vector4(settings.moon * SunFog, settings.lamps, settings.sky, settings.indoors));
                material.SetColor(Colour, settings.colour);
                material.SetVector(Texel, new Vector4(1f / d.width, 1f / d.height, d.width, d.height));

                TextureHandle a = UniversalRenderer.CreateRenderGraphTexture(graph, d, "Fog A", false, FilterMode.Bilinear);
                TextureHandle b = UniversalRenderer.CreateRenderGraphTexture(graph, d, "Fog B", false, FilterMode.Bilinear);
                Draw(graph, res, "Fog march", TextureHandle.nullHandle, a, 0);
                Draw(graph, res, "Fog smooth X", a, b, 1);
                if (zoomed)
                    for (int i = 0; i < 2; i++) { Draw(graph, res, "Fog smooth Y", b, a, 2); Draw(graph, res, "Fog smooth X", a, b, 1); }
                Draw(graph, res, "Fog smooth Y", b, a, 2, true);
                Draw(graph, res, "Fog lay over", a, res.activeColorTexture, 3);
            }

            void Draw(RenderGraph graph, UniversalResourceData res, string name, TextureHandle from, TextureHandle to, int index, bool share = false)
            {
                using var builder = graph.AddRasterRenderPass<Data>(name, out var data);
                data.source = from;
                data.material = material;
                data.index = index;
                if (from.IsValid()) builder.UseTexture(from);
                builder.UseTexture(res.cameraDepthTexture);
                if (index == 0)
                {
                    if (res.mainShadowsTexture.IsValid()) builder.UseTexture(res.mainShadowsTexture);
                    if (res.additionalShadowsTexture.IsValid()) builder.UseTexture(res.additionalShadowsTexture);
                }
                builder.UseAllGlobalTextures(true);
                builder.SetRenderAttachment(to, 0);
                if (share) builder.SetGlobalTextureAfterPass(to, Over); // see-through things drawn later put the same fog over themselves
                builder.SetRenderFunc(static (Data p, RasterGraphContext c) =>
                {
                    if (p.source.IsValid()) Blitter.BlitTexture(c.cmd, p.source, new Vector4(1f, 1f, 0f, 0f), p.material, p.index);
                    else Blitter.BlitTexture(c.cmd, new Vector4(1f, 1f, 0f, 0f), p.material, p.index);
                });
            }
        }
    }
}
