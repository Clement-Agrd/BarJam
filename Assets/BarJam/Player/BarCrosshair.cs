using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BarCrosshair : MaskableGraphic
    {
        private static readonly Color32 Outline = new Color32(16, 11, 10, 230);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            float radius = Mathf.Min(rect.width, rect.height) * 0.39f;
            float thickness = radius * 0.14f;
            float border = radius * 0.13f;

            AddCross(radius + border, thickness + border, Outline);
            AddCross(radius, thickness, color);

            void AddCross(float length, float halfWidth, Color32 tint)
            {
                AddBar(new Vector2(length, halfWidth), tint);
                AddBar(new Vector2(halfWidth, length), tint);
            }

            void AddBar(Vector2 halfSize, Color32 tint)
            {
                Vector2 min = center - halfSize;
                Vector2 max = center + halfSize;
                int first = mesh.currentVertCount;
                mesh.AddVert(min, tint, Vector2.zero);
                mesh.AddVert(new Vector2(min.x, max.y), tint, Vector2.zero);
                mesh.AddVert(max, tint, Vector2.zero);
                mesh.AddVert(new Vector2(max.x, min.y), tint, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }
        }
    }
}
