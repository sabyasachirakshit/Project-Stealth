#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ProjectStealth
{
    /// A second camera under the ground, looking up at what the puddles should mirror.
    /// It only works while a puddle is close and in view.
    [DefaultExecutionOrder(900)]
    public class PlanarReflection : MonoBehaviour
    {
        public Renderer water;
        public Vector4[] puddles;          // x, y, z, radius
        public float height = 0.03f;
        public float useWithin = 34f;
        public float reach = 75f;
        [Range(0.15f, 1f)] public float resolution = 0.34f;
        public int rendererIndex = 1;

        /// The camera whose view is being mirrored. The CCTV screen can take it over.
        public static Camera Viewer;
        public static bool Allowed = true;

        Camera mirror;
        RenderTexture picture;
        readonly Plane[] planes = new Plane[6];
        static readonly int Tex = Shader.PropertyToID("_MirrorTex"), On = Shader.PropertyToID("_MirrorOn");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Viewer = null; Allowed = true; }

        void Awake()
        {
            mirror = new GameObject("Mirror camera").AddComponent<Camera>();
            mirror.transform.SetParent(transform, false);
            mirror.enabled = false;
            mirror.cullingMask = ~(1 << Layers.FirstPerson | 1 << 1); // no gun, no grass or rain (TransparentFX)
            mirror.depth = -10;
            var e = mirror.GetUniversalAdditionalCameraData();
            e.renderShadows = false;
            e.renderPostProcessing = false;
            e.requiresColorOption = CameraOverrideOption.Off;
            e.requiresDepthOption = CameraOverrideOption.On; // the lamp glow needs it
            e.SetRenderer(rendererIndex);
            Shader.SetGlobalFloat(On, 0f);
        }

        void OnDestroy()
        {
            Shader.SetGlobalFloat(On, 0f);
            if (picture) picture.Release();
        }

        void LateUpdate()
        {
            Camera cam = Viewer ? Viewer : PlayerController.Instance ? PlayerController.Instance.cam : null;
            bool use = Allowed && cam && cam.isActiveAndEnabled && Near(cam);
            mirror.enabled = use;
            Shader.SetGlobalFloat(On, use ? 1f : 0f);
            if (!use) return;

            int w = Mathf.Max(64, (int)(cam.pixelWidth * resolution)), h = Mathf.Max(64, (int)(cam.pixelHeight * resolution));
            if (!picture || picture.width != w || picture.height != h)
            {
                if (picture) picture.Release();
                picture = new RenderTexture(w, h, 24, RenderTextureFormat.RGB111110Float) { name = "Puddle mirror", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Mirror };
                mirror.targetTexture = picture;
            }

            // Mirroring flips left and right hands; turning "up" over as well makes it an ordinary camera again,
            // and the picture simply comes out upside down.
            Transform t = cam.transform;
            Vector3 p = t.position, f = t.forward, u = t.up;
            p.y = 2f * height - p.y;
            f.y = -f.y;
            u.y = -u.y;
            mirror.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, -u));
            mirror.fieldOfView = cam.fieldOfView;
            mirror.aspect = cam.aspect;
            mirror.nearClipPlane = 0.05f;
            mirror.farClipPlane = reach;
            mirror.ResetProjectionMatrix();
            // Cut away everything under the water.
            Matrix4x4 view = mirror.worldToCameraMatrix;
            Vector3 n = view.MultiplyVector(Vector3.up).normalized, at = view.MultiplyPoint(new Vector3(p.x, height + 0.01f, p.z));
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(at, n)));
            Shader.SetGlobalTexture(Tex, picture);
        }

        bool Near(Camera cam)
        {
            Vector3 eye = cam.transform.position;
            if (eye.y < height + 0.1f || !water || !water.enabled) return false;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            foreach (var q in puddles)
            {
                var c = new Vector3(q.x, q.y, q.z);
                if ((c - eye).sqrMagnitude > useWithin * useWithin) continue;
                if (GeometryUtility.TestPlanesAABB(planes, new Bounds(c, new Vector3(q.w * 2f, 0.1f, q.w * 2f)))) return true;
            }
            return false;
        }
    }
}
