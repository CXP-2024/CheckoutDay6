using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>
    /// Zero-dependency NavMesh baker built on Unity's core UnityEngine.AI.NavMeshBuilder.
    /// Automatically bakes the hotel geometry at startup (before enemies initialize) so moving
    /// walls or editing rooms in Unity immediately updates enemy pathfinding with no extra package required.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RuntimeNavMeshBaker : MonoBehaviour
    {
        public static RuntimeNavMeshBaker Instance { get; private set; }

        public float AgentRadius = 0.36f;
        public float AgentHeight = 1.85f;
        public float AgentClimb = 0.35f;
        public float AgentSlope = 45f;
        public float VoxelSize = 0.10f;
        public Vector3 BoundsCenter = new Vector3(0f, 1.5f, 0f);
        public Vector3 BoundsSize = new Vector3(32f, 8f, 32f);

        private NavMeshData _navMeshData;
        private NavMeshDataInstance _navMeshInstance;
        private bool _baked;

        private void Awake()
        {
            Instance = this;
            BakeNow();
        }

        private void OnDestroy()
        {
            if (_navMeshInstance.valid)
                NavMesh.RemoveNavMeshData(_navMeshInstance);
            if (Instance == this) Instance = null;
        }

        public static void EnsureBaked()
        {
            if (Instance != null && !Instance._baked)
                Instance.BakeNow();
        }

        public void BakeNow()
        {
            if (_navMeshInstance.valid)
                NavMesh.RemoveNavMeshData(_navMeshInstance);

            var sources = new List<NavMeshBuildSource>();
            var filters = GetComponentsInChildren<MeshFilter>(false);
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var col = mf.GetComponent<Collider>();
                if (col == null || !col.enabled) continue;

                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Mesh,
                    sourceObject = mf.sharedMesh,
                    transform = mf.transform.localToWorldMatrix,
                    area = 0
                });
            }

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = AgentRadius;
            settings.agentHeight = AgentHeight;
            settings.agentClimb = AgentClimb;
            settings.agentSlope = AgentSlope;
            settings.overrideVoxelSize = true;
            settings.voxelSize = VoxelSize;

            var bounds = new Bounds(BoundsCenter, BoundsSize);
            _navMeshData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (_navMeshData != null)
            {
                _navMeshInstance = NavMesh.AddNavMeshData(_navMeshData);
                _baked = true;
            }
        }
    }
}
