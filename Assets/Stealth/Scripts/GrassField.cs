using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectStealth
{
    /// Draws thousands of grass clumps and ferns around the camera with GPU instancing.
    public class GrassField : MonoBehaviour
    {
        [System.Serializable]
        public class Kind
        {
            public Mesh mesh;
            public Material material;
            public float density = 0.5f;   // clumps per square metre at full grass
            public float minSize = 0.7f, maxSize = 1.3f;
            public int layer;              // terrain layer it grows on
            public float drawDistance = 45f;
        }

        public Terrain terrain;
        public Kind[] kinds;
        [UnityEngine.Serialization.FormerlySerializedAs("area")] public Rect main = new Rect(-130f, -190f, 290f, 320f);
        public Rect[] more;
        [Tooltip("Kept clear: x, z, width, depth.")]
        public Rect[] clear;
        [Tooltip("Puddles, also kept clear: x, y, z, radius.")]
        public Vector4[] pools;

        const float CellSize = 12f;

        class Cell { public Bounds bounds; public Matrix4x4[] items; public int kind; }

        readonly List<Cell> cells = new List<Cell>();
        readonly Plane[] planes = new Plane[6];
        readonly Matrix4x4[] buffer = new Matrix4x4[1000];

        void Awake()
        {
            cells.Clear();
            TerrainData d = terrain.terrainData;
            Vector3 origin = terrain.transform.position, size = d.size;
            int res = d.alphamapResolution;
            float[,,] maps = d.GetAlphamaps(0, 0, res, res);
            var rng = new System.Random(99);
            float R() => (float)rng.NextDouble();
            var list = new List<Matrix4x4>();

            var areas = new List<Rect> { main };
            if (more != null) areas.AddRange(more);
            foreach (var area in areas) for (int k = 0; k < kinds.Length; k++)
            {
                Kind kind = kinds[k];
                for (float x0 = area.xMin; x0 < area.xMax; x0 += CellSize)
                    for (float z0 = area.yMin; z0 < area.yMax; z0 += CellSize)
                    {
                        list.Clear();
                        int count = (int)(CellSize * CellSize * kind.density);
                        float low = float.MaxValue, high = float.MinValue;
                        for (int i = 0; i < count; i++)
                        {
                            float x = x0 + R() * CellSize, z = z0 + R() * CellSize, pick = R(), yaw = R() * 360f, s = Mathf.Lerp(kind.minSize, kind.maxSize, R());
                            float u = (x - origin.x) / size.x, v = (z - origin.z) / size.z;
                            if (u < 0f || v < 0f || u >= 1f || v >= 1f) continue;
                            float w = maps[(int)(v * res), (int)(u * res), kind.layer];
                            if (pick > w * 1.2f - 0.15f) continue;
                            bool blocked = false;
                            foreach (var c in clear) if (c.Contains(new Vector2(x, z))) { blocked = true; break; }
                            if (!blocked && pools != null) foreach (var c in pools) if ((x - c.x) * (x - c.x) + (z - c.z) * (z - c.z) < c.w * c.w * 0.72f) { blocked = true; break; }
                            if (blocked) continue;
                            float y = d.GetInterpolatedHeight(u, v) + origin.y;
                            Vector3 n = d.GetInterpolatedNormal(u, v);
                            if (n.y < 0.75f) continue;
                            low = Mathf.Min(low, y);
                            high = Mathf.Max(high, y);
                            list.Add(Matrix4x4.TRS(new Vector3(x, y - 0.02f, z), Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, yaw, 0f), Vector3.one * s));
                        }
                        if (list.Count == 0) continue;
                        cells.Add(new Cell
                        {
                            kind = k,
                            items = list.ToArray(),
                            bounds = new Bounds(new Vector3(x0 + CellSize / 2f, (low + high) / 2f, z0 + CellSize / 2f), new Vector3(CellSize + 1f, high - low + 2f, CellSize + 1f))
                        });
                    }
            }
        }

        void LateUpdate()
        {
            var player = PlayerController.Instance;
            Camera cam = PlanarReflection.Viewer ? PlanarReflection.Viewer : player ? player.cam : Camera.main;
            if (!cam) return;
            Vector3 eye = cam.transform.position;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            for (int k = 0; k < kinds.Length; k++)
            {
                Kind kind = kinds[k];
                var rp = new RenderParams(kind.material) { layer = 1, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(eye, Vector3.one * 200f) };
                int n = 0;
                foreach (var c in cells)
                {
                    if (c.kind != k) continue;
                    float d = Mathf.Sqrt(c.bounds.SqrDistance(eye));
                    if (d > kind.drawDistance || !GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;
                    // Fewer clumps further out.
                    int take = Mathf.CeilToInt(c.items.Length * Mathf.Clamp01(1.25f - d / kind.drawDistance));
                    for (int i = 0; i < take; i++)
                    {
                        buffer[n++] = c.items[i];
                        if (n == buffer.Length) { Graphics.RenderMeshInstanced(rp, kind.mesh, 0, buffer, n); n = 0; }
                    }
                }
                if (n > 0) Graphics.RenderMeshInstanced(rp, kind.mesh, 0, buffer, n);
            }
        }
    }
}
