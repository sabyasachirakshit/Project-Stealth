using UnityEngine;

namespace ProjectStealth
{
    /// A pool of blood that slowly spreads. It follows the ground, stops at walls, and stays.
    public class GrowingPool : MonoBehaviour
    {
        const int Spokes = 28, Rings = 4;
        /// How much blood lies here; one body holds about 1.
        public float Volume { get; private set; }

        float flow, wide, target, speed, wait, drawn, next, turn;
        Terrain ground;
        static int level;
        Mesh mesh;
        readonly float[] free = new float[Spokes];
        static readonly Vector3[] v = new Vector3[1 + Spokes * Rings], n = new Vector3[1 + Spokes * Rings];
        static readonly Vector2[] uv = new Vector2[1 + Spokes * Rings];
        static int[] tris;

        public static GrowingPool Under(Vector3 position, float size, float time, float delay = 0f)
        {
            var p = Begin(position);
            if (!p) return null;
            p.target = size;
            p.speed = size / Mathf.Max(0.5f, time) * 2.2f;
            p.wait = delay;
            return p;
        }

        public static GrowingPool Begin(Vector3 position)
        {
            if (!Fx.Lib || !Physics.Raycast(position + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 3f, Layers.World, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.6f) return null;
            var go = new GameObject("Pool of blood");
            level = (level + 1) % 9;
            go.transform.position = hit.point + Vector3.up * (0.0016f * level);
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Fx.Lib.bloodPool;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var p = go.AddComponent<GrowingPool>();
            p.ground = hit.collider.GetComponent<Terrain>();
            p.turn = Random.Range(0f, 360f);
            p.mesh = new Mesh { name = "Pool" };
            p.mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = p.mesh;
            for (int i = 0; i < Spokes; i++)
            {
                float a = i * Mathf.PI * 2f / Spokes;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                p.free[i] = Physics.Raycast(hit.point + Vector3.up * 0.07f, way, out RaycastHit wall, 2.6f, Layers.World, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.05f, wall.distance - 0.01f) : 2.6f;
            }
            return p;
        }

        /// More blood runs into it.
        public void Feed(float volume)
        {
            Volume += volume;
            target = Mathf.Max(target, 0.3f + Mathf.Sqrt(Volume) * 4.3f);
            speed = Mathf.Max(speed, 0.10f);
            enabled = true;
        }

        void Update()
        {
            if ((wait -= Time.deltaTime) > 0f) return;
            // quick at first, slower the wider it is
            flow = Mathf.Lerp(flow, speed * Mathf.Lerp(1.6f, 0.25f, target > 0f ? wide / target : 1f), 1f - Mathf.Exp(-2.5f * Time.deltaTime));
            wide = Mathf.MoveTowards(wide, target, Time.deltaTime * flow);
            // Close to you every small step is drawn, so it creeps instead of jumping.
            var eye = PlayerController.Instance;
            bool near = eye && (eye.transform.position - transform.position).sqrMagnitude < 144f;
            if (Time.time < next || wide < drawn * (near ? 1.0015f : 1.02f) && wide < target - 0.001f) return;
            next = Time.time + (near ? 0f : 0.10f);
            Draw();
            if (wide >= target - 0.001f) enabled = false;
        }

        void Draw()
        {
            drawn = wide;
            Vector3 at = transform.position;
            Quaternion spin = Quaternion.Euler(0f, turn, 0f);
            float half = wide * 0.5f;
            Vector3 Put(Vector3 flat, out Vector2 t)
            {
                Vector3 s = spin * flat;
                t = new Vector2(s.x / wide + 0.5f, s.z / wide + 0.5f);
                flat.y = (ground ? ground.SampleHeight(at + flat) + ground.transform.position.y - at.y : 0f) + 0.012f;
                return flat;
            }
            v[0] = Put(Vector3.zero, out uv[0]); n[0] = Vector3.up;
            for (int r = 0; r < Rings; r++)
                for (int i = 0; i < Spokes; i++)
                {
                    float a = i * Mathf.PI * 2f / Spokes, d = Mathf.Min(half * 1.42f * (r + 1f) / Rings, free[i]);
                    int k = 1 + r * Spokes + i;
                    v[k] = Put(new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), out uv[k]);
                    uv[k] = new Vector2(Mathf.Clamp01(uv[k].x), Mathf.Clamp01(uv[k].y));
                    n[k] = Vector3.up;
                }
            if (tris == null)
            {
                tris = new int[Spokes * 3 + Spokes * (Rings - 1) * 6];
                int o = 0;
                for (int i = 0; i < Spokes; i++)
                {
                    int j = (i + 1) % Spokes;
                    tris[o++] = 0; tris[o++] = 1 + j; tris[o++] = 1 + i;
                    for (int r = 1; r < Rings; r++)
                    {
                        int p = 1 + (r - 1) * Spokes, q = 1 + r * Spokes;
                        tris[o++] = p + i; tris[o++] = p + j; tris[o++] = q + i;
                        tris[o++] = p + j; tris[o++] = q + j; tris[o++] = q + i;
                    }
                }
            }
            mesh.Clear();
            mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.triangles = tris;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }
    }
}
