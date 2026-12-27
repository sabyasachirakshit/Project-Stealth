using System.Collections.Generic;
using UnityEngine;

namespace ProjectStealth
{
    /// One stroke of lightning: a jagged main channel with side branches that flickers a few times and is gone.
    public class LightningBolt : MonoBehaviour
    {
        float age, life;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        readonly List<float> widths = new List<float>();
        float[] beats;

        public static LightningBolt Strike(Vector3 ground, float high)
        {
            if (!Fx.Lib || !Fx.Lib.bolt) return null;
            var b = new GameObject("Lightning").AddComponent<LightningBolt>();
            Vector3 top = ground + Vector3.up * high + new Vector3(Random.Range(-70f, 70f), 0f, Random.Range(-70f, 70f));
            b.Channel(top, ground, 0.8f, 5, 0);
            b.life = Random.Range(0.45f, 0.75f);
            b.beats = new[] { 0f, Random.Range(0.07f, 0.12f), Random.Range(0.18f, 0.30f) };
            return b;
        }

        /// Splits the line again and again, pushing the middle aside each time.
        void Channel(Vector3 a, Vector3 b, float width, int splits, int depth)
        {
            var p = new List<Vector3> { a, b };
            float push = Vector3.Distance(a, b) * 0.16f;
            for (int s = 0; s < splits + 1; s++)
            {
                for (int i = p.Count - 1; i > 0; i--)
                {
                    Vector3 m = (p[i] + p[i - 1]) * 0.5f + Random.insideUnitSphere * push;
                    p.Insert(i, m);
                }
                push *= 0.52f;
            }
            var go = new GameObject("Channel") { layer = 1 };
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = Fx.Lib.bolt;
            l.positionCount = p.Count;
            l.SetPositions(p.ToArray());
            l.startWidth = width;
            l.endWidth = depth == 0 ? width * 0.7f : width * 0.15f;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lines.Add(l);
            widths.Add(width);
            if (depth >= 2) return;
            int arms = depth == 0 ? Random.Range(4, 8) : Random.Range(0, 3);
            for (int k = 0; k < arms; k++)
            {
                int i = Random.Range(p.Count / 6, p.Count * 5 / 6);
                Vector3 along = (b - a).normalized, side = Vector3.ProjectOnPlane(Random.onUnitSphere, along).normalized;
                Channel(p[i], p[i] + (along * 0.8f + side * Random.Range(0.4f, 1f)).normalized * Vector3.Distance(a, b) * Random.Range(0.12f, 0.34f), width * 0.45f, splits - 1, depth + 1);
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age > life) { Destroy(gameObject); return; }
            float glow = 0f;
            foreach (float b in beats) if (age >= b) glow = Mathf.Max(glow, Mathf.Exp(-(age - b) * 11f));
            for (int i = 0; i < lines.Count; i++)
            {
                float g = glow * (i == 0 ? 1f : 0.55f);
                lines[i].startColor = lines[i].endColor = new Color(g, g, g, g);
                lines[i].widthMultiplier = 0.5f + 0.5f * glow;
            }
        }
    }
}
