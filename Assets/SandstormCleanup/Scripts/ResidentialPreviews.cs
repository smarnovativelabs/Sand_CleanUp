using UnityEngine;

namespace SandstormCleanup
{
    // Meshes and UV sample indices baked from the city's Houses mesh.
    public sealed class ResidentialPreviews : ScriptableObject
    {
        [System.Serializable]
        public struct Building
        {
            public Mesh model;
            public Vector3 centre;
            public int[] samples;
        }
        public Building[] buildings;
        public Mesh source;
        public int resolution;
    }
}
