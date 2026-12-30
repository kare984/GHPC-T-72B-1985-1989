using UnityEngine;
using UnityEngine.UI;

namespace T72B1985Mod
{
    // A separate graphic keeps the centre transparent and avoids rebuilding
    // the entire etched reticle while panning or switching the ready lamp.
    internal sealed class RangeMark : Graphic
    {
        float radius, halfStroke;
        bool bright;
        const int Steps = 32;

        internal void Track(Vector3 direction, float pixelsPerMil, bool ready)
        {
            if (!(direction.z > 0f))
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }

            var offset = new Vector2(direction.x, direction.y) * (1000f * pixelsPerMil / direction.z);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            if ((offset - rectTransform.anchoredPosition).sqrMagnitude > .0001f)
                rectTransform.anchoredPosition = offset;
            float size = Mathf.Max(2.65f, pixelsPerMil * .5236f);
            if (bright == ready && Mathf.Approximately(size, radius)) return;
            radius = size;
            halfStroke = Mathf.Max(.68f, pixelsPerMil * .06283f);
            bright = ready;
            rectTransform.sizeDelta = Vector2.one * (2f * (radius + halfStroke + 1f));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            // Keep a faint etched reference while GHPC extinguishes the lamp.
            Color32 lit = bright ? new Color32(255, 32, 49, 246) : new Color32(89, 30, 29, 154);
            Color32 fade = new Color32(lit.r, lit.g, lit.b, 0);
            for (int i = 0; i <= Steps; i++)
            {
                float angle = 2f * Mathf.PI * i / Steps;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(direction * (radius - halfStroke - .55f), fade, Vector2.zero);
                mesh.AddVert(direction * (radius - halfStroke + .45f), lit, Vector2.zero);
                mesh.AddVert(direction * (radius + halfStroke - .45f), lit, Vector2.zero);
                mesh.AddVert(direction * (radius + halfStroke + .55f), fade, Vector2.zero);
                if (i == 0) continue;
                for (int k = i * 4; k < i * 4 + 3; k++)
                {
                    mesh.AddTriangle(k - 4, k, k - 3);
                    mesh.AddTriangle(k - 3, k, k + 1);
                }
            }
        }
    }
}
