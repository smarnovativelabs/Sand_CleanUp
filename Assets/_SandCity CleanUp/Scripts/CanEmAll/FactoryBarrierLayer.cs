using UnityEngine;

namespace CanEmAll
{
    /// <summary>
    /// The sci-fi barrier's blocker collider lives on this layer. The layer collides with creatures
    /// and items but not with the player, and the player's aim/interaction queries skip it so the
    /// player can look, grab and punch through the energy field.
    /// </summary>
    public static class FactoryBarrierLayer
    {
        public const string Name = "Creature Barrier";
        static int layer = -2;

        public static int Layer
        {
            get
            {
                if (layer == -2) layer = LayerMask.NameToLayer(Name);
                return layer;
            }
        }

        // Safety net in case the collision-matrix setting was not saved.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ApplyCollisionRules()
        {
            layer = -2;
            if (Layer < 0) return;
            foreach (var name in new[] { "Player", "Player Clip", "LeanCollider" })
            {
                int other = LayerMask.NameToLayer(name);
                if (other >= 0) Physics.IgnoreLayerCollision(Layer, other, true);
            }
        }

        /// <summary>Everything except the barrier layer.</summary>
        public static int QueryMask => Layer >= 0 ? ~(1 << Layer) : ~0;
    }
}
