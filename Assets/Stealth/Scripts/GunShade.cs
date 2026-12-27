using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    /// Your gun and hands are drawn by their own camera. While it draws, the sun or the moon shines on them alone,
    /// so the gun throws shadows on itself and on your hands. The world gets its light back right after.
    [RequireComponent(typeof(Camera))]
    public class GunShade : MonoBehaviour
    {
        const uint Hands = 2u;
        Camera cam;
        Light sun, copy;
        UniversalAdditionalLightData data;
        uint layers;
        float power;
        bool swapped, copyOn;
        Color a, b, g;
        public static float Fill = 0.20f, Sun = 1.5f;

        void OnEnable()
        {
            cam = GetComponent<Camera>();
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDisable()
        {
            Back();
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
        }

        void Begin(ScriptableRenderContext c, Camera which)
        {
            if (which != cam) { Back(); return; }
            var w = Weather.Instance;
            if (swapped || !w || !w.gunMoon || !w.moon) return;
            sun = w.moon; copy = w.gunMoon;
            Place();
            if (!data) data = sun.GetUniversalAdditionalLightData();
            layers = data.renderingLayers; power = sun.intensity; copyOn = copy.enabled;
            data.renderingLayers = Hands;
            // Out in the light the sky fills every shadow. A little less of it, and a little more sun, and the gun gets its depth back.
            float day = DayCycle.Instance ? 1f - DayCycle.Instance.Night : 0f, sky = Mathf.Lerp(0.80f, Fill, day);
            a = RenderSettings.ambientSkyColor; b = RenderSettings.ambientEquatorColor; g = RenderSettings.ambientGroundColor;
            RenderSettings.ambientSkyColor = a * sky; RenderSettings.ambientEquatorColor = b * sky; RenderSettings.ambientGroundColor = g * (sky * 0.8f);
            sun.intensity = copy.intensity * Mathf.Lerp(1.15f, Sun, day);
            copy.enabled = false;
            swapped = true;
        }

        Transform rod;

        /// The pipeline draws no shadows at all when one of its four distance rings is empty, and nobody holds a gun that is
        /// six metres long. So an invisible wire runs through all of them, along the edge of the picture where its shadow falls outside.
        void Place()
        {
            if (!rod)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Shade wire"; go.layer = Layers.FirstPerson;
                Destroy(go.GetComponent<Collider>());
                rod = go.transform; rod.SetParent(transform, false);
                var r = go.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; r.renderingLayerMask = Hands; r.receiveShadows = false;
            }
            Vector3 l = transform.InverseTransformDirection(sun.transform.forward);
            float h = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.93f, w = h * cam.aspect;
            Vector3 way = new Vector3(l.x >= 0f ? w : -w, l.y >= 0f ? h : -h, 1f);
            float far = cam.farClipPlane * 0.97f;
            rod.localPosition = way * (far * 0.5f + 0.02f);
            rod.localRotation = Quaternion.LookRotation(way);
            rod.localScale = new Vector3(0.003f, 0.003f, way.magnitude * far);
        }

        void End(ScriptableRenderContext c, Camera which) { if (which == cam) Back(); }

        void Back()
        {
            if (!swapped) return;
            swapped = false;
            RenderSettings.ambientSkyColor = a; RenderSettings.ambientEquatorColor = b; RenderSettings.ambientGroundColor = g;
            if (sun) { data.renderingLayers = layers; sun.intensity = power; }
            if (copy) copy.enabled = copyOn;
        }
    }
}
