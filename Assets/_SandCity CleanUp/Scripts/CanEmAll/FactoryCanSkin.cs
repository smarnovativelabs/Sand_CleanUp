using UnityEngine;

namespace CanEmAll
{
    /// <summary>
    /// Swaps a pooled can's placeholder cylinders for the labelled can model of the creature it was made from.
    /// Added on demand by <see cref="FactorySession.SpawnCan"/>; the can keeps its own collider and physics.
    /// </summary>
    public sealed class FactoryCanSkin : MonoBehaviour
    {
        MeshFilter filter;
        MeshRenderer skin;
        public int Variant { get; private set; } = -1;
        /// <summary>Made from a shiny creature: glows, sells for more.</summary>
        public bool Shiny { get; private set; }
        Material glowLayer;
        /// <param name="glow">CanEmAll/Shiny Glow material drawn on top of the label while the can is shiny.</param>
        public void SetShiny(bool shiny, Material glow = null)
        {
            Shiny = shiny;
            if (!skin) return;
            var mats = new System.Collections.Generic.List<Material>(skin.sharedMaterials);
            if (glowLayer) mats.Remove(glowLayer);
            glowLayer = shiny ? glow : null;
            if (glowLayer) mats.Add(glowLayer);
            skin.sharedMaterials = mats.ToArray();
        }
        public void Apply(int variant, Mesh mesh, Material material, float scale, float bottomY)
        {
            if (!mesh) return;
            if (!filter)
            {
                // Hide the placeholder Label / Lid / Base cylinders once; the outline system ignores disabled renderers.
                foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                var go = new GameObject("Can Skin");
                go.transform.SetParent(transform, false);
                filter = go.AddComponent<MeshFilter>();
                skin = go.AddComponent<MeshRenderer>();
            }
            Variant = variant;
            filter.sharedMesh = mesh;
            skin.sharedMaterial = material; glowLayer = null; // pooled can: SetShiny re-adds the glow if needed
            var t = filter.transform;
            t.localScale = Vector3.one * scale;
            // Model pivot sits at the can's base; centre it on the collider horizontally and drop it to the bottom.
            var b = mesh.bounds;
            t.localPosition = new Vector3(-b.center.x * scale, bottomY - b.min.y * scale, -b.center.z * scale);
        }
    }
}
