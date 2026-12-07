using UnityEngine;
using UnityEngine.AI;

namespace CheckoutDay6
{
    /// <summary>
    /// Registers the NavMesh baked at edit time. Baking ahead of time (instead of from render
    /// meshes at runtime) is what keeps navigation working in a built player.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class NavMeshDataLoader : MonoBehaviour
    {
        public NavMeshData Data;
        private NavMeshDataInstance _instance;

        private void OnEnable()
        {
            if (Data != null && !_instance.valid) _instance = NavMesh.AddNavMeshData(Data);
        }

        private void OnDisable()
        {
            if (_instance.valid) _instance.Remove();
        }
    }
}
