using UnityEngine;
using UnityEngine.UI;

namespace ProjectMayham.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ReactionTrack : MaskableGraphic
    {
        internal const float GreatWidth = 0.075f;
        internal const float GoodWidth = 0.19f;
        internal static readonly Color GreatColor = new Color32(78, 218, 133, 255);
        internal static readonly Color GoodColor = new Color32(255, 171, 53, 255);
        private const float Tau = Mathf.PI * 2f;

        private bool circular;
        private float greatStart;
        private float goodStart;
        private float position;

        public void SetTrack(bool circle, float great, float good)
        {
            circular = circle;
            greatStart = great;
            goodStart = good;
            SetVerticesDirty();
        }

        public void SetPosition(float value)
        {
            position = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (circular)
            {
                float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.5f - 10f;
                Arc(mesh, 0f, 1f, radius, 6f, Color.white);
                Arc(mesh, greatStart, GreatWidth, radius, 12f, GreatColor);
                Arc(mesh, goodStart, GoodWidth, radius, 12f, GoodColor);

                Vector2 direction = Direction(position);
                Vector2 tip = direction * (radius - 15f);
                Vector2 side = new Vector2(direction.y, -direction.x);
                Line(mesh, Vector2.zero, tip, 4f, Color.white);
                Line(mesh, tip, tip - direction * 13f + side * 9f, 4f, Color.white);
                Line(mesh, tip, tip - direction * 13f - side * 9f, 4f, Color.white);
                return;
            }

            float width = rectTransform.rect.width - 20f;
            Vector2 start = Vector2.left * (width * 0.5f);
            Line(mesh, start, start + Vector2.right * width, 10f, Color.white);
            Segment(mesh, start, width, greatStart, GreatWidth, GreatColor);
            Segment(mesh, start, width, goodStart, GoodWidth, GoodColor);
            Vector2 marker = start + Vector2.right * (width * position);
            Line(mesh, marker + Vector2.down * 20f, marker + Vector2.up * 20f, 5f, new Color32(24, 30, 42, 255));
            Line(mesh, marker + Vector2.down * 18f, marker + Vector2.up * 18f, 2f, Color.white);
        }

        private static Vector2 Direction(float turn) => new Vector2(Mathf.Sin(turn * Tau), Mathf.Cos(turn * Tau));

        private static void Arc(VertexHelper mesh, float start, float length, float radius, float width, Color color)
        {
            int steps = Mathf.CeilToInt(length * 96f);
            for (int step = 0; step < steps; step++)
            {
                var a = Direction(start + length * step / steps);
                var b = Direction(start + length * (step + 1) / steps);
                Quad(mesh, a * (radius - width), a * (radius + width),
                    b * (radius + width), b * (radius - width), color);
            }
        }

        private static void Segment(VertexHelper mesh, Vector2 start, float width, float part, float length, Color color)
        {
            Line(mesh, start + Vector2.right * (width * part),
                start + Vector2.right * (width * (part + length)), 10f, color);
        }

        private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float halfWidth, Color color)
        {
            var delta = (b - a).normalized;
            var offset = new Vector2(-delta.y, delta.x) * halfWidth;
            Quad(mesh, a + offset, b + offset, b - offset, a - offset, color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int vertex = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero);
            mesh.AddVert(b, color, Vector2.zero);
            mesh.AddVert(c, color, Vector2.zero);
            mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(vertex, vertex + 1, vertex + 2);
            mesh.AddTriangle(vertex, vertex + 2, vertex + 3);
        }
    }
}
