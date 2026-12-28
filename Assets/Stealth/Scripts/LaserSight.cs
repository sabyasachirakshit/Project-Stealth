using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ProjectStealth
{
    /// The laser on your guns: a thin beam that glitters in the rain, and a dot where it lands. X switches it.
    [DefaultExecutionOrder(60)]
    public class LaserSight : MonoBehaviour
    {
        public Material material;

        PlayerController player;
        PlayerWeapons guns;
        Transform beam, dot;
        MeshRenderer beamSkin, dotSkin;
        Material beamLook, dotLook;
        Mesh strip;
        readonly Vector3[] v = new Vector3[4];
        readonly Vector2[] uv = new Vector2[4];

        void Awake()
        {
            player = GetComponent<PlayerController>();
            guns = GetComponent<PlayerWeapons>();
            beamLook = new Material(material);
            dotLook = new Material(material);
            dotLook.SetFloat("_Dot", 1f);
            strip = new Mesh { name = "Laser beam" };
            strip.MarkDynamic();
            strip.vertices = v;
            strip.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            beam = Piece("Laser beam", strip, beamLook, out beamSkin);
            dot = Piece("Laser dot", Fx.Lib ? Fx.Lib.quad : null, dotLook, out dotSkin);
            GameSettings.Changed += Recolour;
            Recolour();
        }

        void Start() { dot.GetComponent<MeshFilter>().sharedMesh = Fx.Lib.quad; }

        void OnDestroy()
        {
            GameSettings.Changed -= Recolour;
            Destroy(beamLook); Destroy(dotLook); Destroy(strip);
            if (beam) Destroy(beam.gameObject);
            if (dot) Destroy(dot.gameObject);
        }

        static Transform Piece(string name, Mesh mesh, Material look, out MeshRenderer skin)
        {
            var go = new GameObject(name) { layer = 1 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            skin = go.AddComponent<MeshRenderer>();
            skin.sharedMaterial = look;
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            skin.enabled = false;
            return go.transform;
        }

        void Recolour()
        {
            Color c = GameSettings.LaserColours[GameSettings.LaserColour].colour;
            beamLook.SetColor("_Color", c * 6f);
            dotLook.SetColor("_Color", c * 5f);
            foreach (var w in guns.weapons)
                if (w.model && w.model.laser)
                    foreach (var r in w.model.laser.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.materials)
                            if (m.name.StartsWith("LaserLens")) { m.SetColor("_BaseColor", c * 0.4f); m.SetColor("_EmissionColor", c * (GameSettings.Laser ? 5f : 0f)); }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !MissionManager.Playing || player.Dead || CctvComputer.Current || BombScreen.Open) return;
            if (!kb.xKey.wasPressedThisFrame || PlayerInteractor.XTaken == Time.frameCount) return; // next to a body, X takes the body
            if (!guns.Current.model.laser) { Hud.Message("This gun has no laser"); return; }
            GameSettings.Laser = !GameSettings.Laser;
            GameSettings.Save();
            Sfx.Play2D("Tag", 0.4f);
        }

        float nextNotice;
        bool over;
        readonly System.Collections.Generic.Dictionary<GuardAI, float> seen = new System.Collections.Generic.Dictionary<GuardAI, float>();

        /// A dot dancing on the wall in front of a guard makes him turn round to see where it comes from.
        void Notice(RaycastHit h, Vector3 from)
        {
            if (StealthLight.Daylight > 0.6f) return; // hard to see in the sun
            Vector3 at = h.point + h.normal * 0.08f;
            var on = h.collider.GetComponentInParent<GuardAI>();
            foreach (var g in GuardAI.All)
            {
                if (g == on || g.paused || g.State != GuardState.Patrol && g.State != GuardState.Investigate) continue;
                seen.TryGetValue(g, out float t);
                Vector3 to = at - g.eye.position;
                bool sees = to.magnitude < 15f && Vector3.Angle(g.transform.forward, new Vector3(to.x, 0f, to.z)) < g.viewHalfAngle && !Physics.Linecast(g.eye.position, at, Layers.World, QueryTriggerInteraction.Ignore);
                t = sees ? t + 0.12f : Mathf.Max(t < 0f ? t + 0.12f : 0f, Mathf.Min(t, t - 0.06f));
                if (t > 0.42f) { t = -7f; g.SawLaser(from, on); }
                seen[g] = t;
            }
        }

        void LateUpdate()
        {
            GunModel gun = guns.Current.model;
            bool on = GameSettings.Laser && gun && gun.laser && gun.gameObject.activeInHierarchy && MissionManager.Running && !player.Dead && !CctvComputer.Current && player.weaponCamera.enabled;
            if (!on) { beamSkin.enabled = dotSkin.enabled = false; return; }

            // The gun is drawn with a narrower lens than the world, so find the place that looks the same.
            Camera cam = player.cam;
            Vector3 lens = gun.laserLens.position;
            Vector3 onScreen = player.weaponCamera.WorldToViewportPoint(lens);
            Vector3 from = cam.ViewportToWorldPoint(new Vector3(onScreen.x, onScreen.y, Mathf.Max(0.12f, onScreen.z)));

            // Zeroed on the crosshair; whatever the gun does on top of that, the beam does too.
            Transform c = cam.transform;
            Vector3 aim = Physics.Raycast(c.position, c.forward, out RaycastHit mid, 120f, Layers.PlayerShot, QueryTriggerInteraction.Ignore) ? mid.point : c.position + c.forward * 120f;
            Quaternion moved = c.rotation * gun.transform.localRotation * Quaternion.Inverse(guns.RestTurn) * Quaternion.Inverse(c.rotation);
            Vector3 dir = moved * (aim - from).normalized;

            float length = 90f;
            bool hit = Physics.Raycast(from - dir * 0.25f, dir, out RaycastHit h, length + 0.25f, Layers.PlayerShot, QueryTriggerInteraction.Ignore);
            if (hit) length = Mathf.Max(0.02f, h.distance - 0.25f);
            Vector3 end = from + dir * length;

            // A ribbon that always faces you, at least a pixel wide.
            float per = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / cam.pixelHeight;
            Vector3 s0 = Vector3.Cross(dir, from - c.position).normalized * Mathf.Max(0.0022f, onScreen.z * per * 1.6f), s1 = Vector3.Cross(dir, end - c.position).normalized * Mathf.Max(0.0022f, Vector3.Distance(end, c.position) * per * 1.3f);
            v[0] = from - s0; v[1] = from + s0; v[2] = end - s1; v[3] = end + s1;
            uv[0] = new Vector2(0f, 0f); uv[1] = new Vector2(1f, 0f); uv[2] = new Vector2(0f, length); uv[3] = new Vector2(1f, length);
            strip.vertices = v;
            strip.uv = uv;
            strip.bounds = new Bounds((from + end) * 0.5f, Vector3.one * (length + 1f));
            beamSkin.enabled = true;
            // Eye behind the sights: gun and hands hide the lens and the dot. So both are drawn once more by the camera of the gun, on top of it.
            bool sights = guns.AimShare > 0.35f;
            if (sights != over)
            {
                over = sights;
                beam.gameObject.layer = dot.gameObject.layer = sights ? Layers.FirstPerson : 1;
                foreach (var m in new[] { beamLook, dotLook }) m.SetFloat("_Over", sights ? 8f : 4f);
            }
            if (sights)
            {
                Camera wc = player.weaponCamera;
                Vector3 there = cam.WorldToViewportPoint(end);
                Vector3 tip = wc.ViewportToWorldPoint(new Vector3(there.x, there.y, 3f));
                float pw = 2f * Mathf.Tan(wc.fieldOfView * 0.5f * Mathf.Deg2Rad) / wc.pixelHeight, near = wc.WorldToViewportPoint(lens).z;
                Vector3 along = (tip - lens).normalized, w0 = Vector3.Cross(along, lens - wc.transform.position).normalized * (near * pw * 2.6f), w1 = Vector3.Cross(along, tip - wc.transform.position).normalized * (3f * pw * 1.5f);
                v[0] = lens - w0; v[1] = lens + w0; v[2] = tip - w1; v[3] = tip + w1;
                float shown = Mathf.Min(length, 9f);
                uv[0] = new Vector2(0f, 0.12f); uv[1] = new Vector2(1f, 0.12f); uv[2] = new Vector2(0f, shown); uv[3] = new Vector2(1f, shown);
                strip.vertices = v; strip.uv = uv; strip.bounds = new Bounds(lens, Vector3.one * 8f);
                dotSkin.enabled = hit;
                if (!hit) return;
                if (Time.time > nextNotice) { nextNotice = Time.time + 0.12f; Notice(h, from); }
                dot.SetPositionAndRotation(tip, Quaternion.LookRotation(tip - wc.transform.position));
                dot.localScale = Vector3.one * (3f * pw * Mathf.Lerp(26f, 15f, Mathf.InverseLerp(4f, 60f, length)));
                return;
            }

            dotSkin.enabled = hit;
            if (!hit) return;
            if (Time.time > nextNotice) { nextNotice = Time.time + 0.12f; Notice(h, from); }
            float far = Vector3.Distance(h.point, c.position);
            dot.SetPositionAndRotation(h.point + h.normal * 0.006f - dir * 0.01f, Quaternion.LookRotation(-Vector3.Slerp(h.normal, (c.position - h.point).normalized, 0.6f)));
            dot.localScale = Vector3.one * Mathf.Max(0.055f, far * per * 13f);
        }
    }
}
