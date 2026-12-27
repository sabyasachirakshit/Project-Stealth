#pragma warning disable UAL0013 // statics are reset by hand when play mode starts
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectStealth
{
    /// Bakes the guards' walkable area when the mission starts, so you can move
    /// buildings and crates in the editor without re-baking anything.
    [DefaultExecutionOrder(-1000)]
    public class RuntimeNavMesh : MonoBehaviour
    {
        public Vector3 center = new Vector3(20f, 8f, -20f);
        public Vector3 size = new Vector3(300f, 40f, 280f);

        NavMeshDataInstance instance;

        void OnEnable() { instance = Bake(center, size); }
        void OnDisable() { instance.Remove(); }

        public static NavMeshDataInstance Bake(Vector3 center, Vector3 size)
        {
            var doors = Object.FindObjectsByType<NavIgnore>();
            foreach (var d in doors) d.GetComponent<Collider>().enabled = false;
            Physics.SyncTransforms();
            var bounds = new Bounds(center, size);
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, Layers.Solid, NavMeshCollectGeometry.PhysicsColliders, 0,
                new List<NavMeshBuildMarkup>(), sources);
            foreach (var d in doors) d.GetComponent<Collider>().enabled = true;
            NavMeshBuildSettings settings = NavMesh.GetSettingsByIndex(0);
            settings.agentRadius = 0.4f;
            settings.agentHeight = 1.9f;
            settings.agentClimb = 0.35f;
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            return data ? NavMesh.AddNavMeshData(data) : default;
        }
    }
}
