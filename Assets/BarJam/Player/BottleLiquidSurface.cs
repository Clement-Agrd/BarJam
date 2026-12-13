using UnityEngine;
using UnityEngine.UI;

namespace BarJam
{
    [RequireComponent(typeof(Image))]
    public sealed class BottleLiquidSurface : BaseMeshEffect
    {
        private const int SurfaceSegments = 32;

        private float fill;
        private float phase;
        private float slosh;
        private float tilt;

        public void SetLevel(float fillAmount, float time, float waveStrength, float surfaceTilt)
        {
            if (fill == fillAmount && slosh == waveStrength && tilt == surfaceTilt && waveStrength == 0f)
                return;

            fill = fillAmount;
            phase = time * 10f;
            slosh = waveStrength;
            tilt = surfaceTilt;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount != 4)
                return;

            UIVertex bottomLeft = default;
            UIVertex bottomRight = default;
            UIVertex topLeft = default;
            mesh.PopulateUIVertex(ref bottomLeft, 0);
            mesh.PopulateUIVertex(ref topLeft, 1);
            mesh.PopulateUIVertex(ref bottomRight, 3);
            mesh.Clear();
            if (fill <= 0f)
                return;

            float height = topLeft.position.y - bottomLeft.position.y;
            if (height <= 0f)
                return;

            Color baseColor = bottomLeft.color;
            Color deepColor = new Color(baseColor.r * 0.69f, baseColor.g * 0.68f, baseColor.b * 0.88f, baseColor.a);
            Color glint = Color.Lerp(baseColor, new Color(0.84f, 0.96f, 1f, baseColor.a), 0.55f);
            for (int i = 0; i <= SurfaceSegments; i++)
            {
                float x = i / (float)SurfaceSegments;
                float width = x - 0.5f;
                float primaryWave = Mathf.Sin(width * 9f + phase);
                float ripple = Mathf.Sin(width * 22f - phase * 1.4f);
                float offset = (primaryWave * 7.5f + ripple * 2f) * slosh + width * tilt;
                float top = Mathf.Clamp01(fill + offset / height);
                float meniscus = Mathf.Max(0f, top - 2.8f / height);

                float px = Mathf.Lerp(bottomLeft.position.x, bottomRight.position.x, x);
                float uvX = Mathf.Lerp(bottomLeft.uv0.x, bottomRight.uv0.x, x);
                mesh.AddVert(new Vector3(px, bottomLeft.position.y), deepColor, new Vector2(uvX, bottomLeft.uv0.y));
                mesh.AddVert(new Vector3(px, bottomLeft.position.y + meniscus * height), baseColor,
                    new Vector2(uvX, Mathf.Lerp(bottomLeft.uv0.y, topLeft.uv0.y, meniscus)));
                mesh.AddVert(new Vector3(px, bottomLeft.position.y + top * height), glint,
                    new Vector2(uvX, Mathf.Lerp(bottomLeft.uv0.y, topLeft.uv0.y, top)));

                if (i == 0)
                    continue;

                int left = (i - 1) * 3;
                int right = i * 3;
                mesh.AddTriangle(left, left + 1, right + 1);
                mesh.AddTriangle(right + 1, right, left);
                mesh.AddTriangle(left + 1, left + 2, right + 2);
                mesh.AddTriangle(right + 2, right + 1, left + 1);
            }
        }
    }
}
