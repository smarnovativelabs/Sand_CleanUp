using UnityEngine;
using UnityEngine.UI;

namespace CanEmAll
{
    /// <summary>Texture-free direction arrow; never intercepts gameplay touches.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FactoryLiftPointer : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            Vector2[] points = { new Vector2(0, .5f), new Vector2(-.5f, 0),
                new Vector2(-.17f, 0), new Vector2(-.17f, -.5f),
                new Vector2(.17f, -.5f), new Vector2(.17f, 0), new Vector2(.5f, 0) };
            foreach (var p in points) vh.AddVert(new Vector3(r.center.x + p.x * r.width, r.center.y + p.y * r.height), color, Vector2.zero);
            vh.AddTriangle(0, 1, 6);
            vh.AddTriangle(2, 3, 4); vh.AddTriangle(2, 4, 5);
        }
    }
}
