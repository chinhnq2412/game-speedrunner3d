using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Shows what a drawing function puts into a <see cref="ShapeMesh"/>. The interface is built at run time, so the function is
    /// never saved with a scene.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ShapeGraphic : MaskableGraphic
    {
        // One buffer for all shapes: the interface is drawn on the main thread, one graphic after the other.
        private static readonly ShapeMesh Shared = new ShapeMesh();

        private Action<ShapeMesh, float, float> _draw;

        /// <summary>Sets the drawing function; it gets the mesh and the width and height of the rectangle.</summary>
        public void Draw(Action<ShapeMesh, float, float> draw)
        {
            _draw = draw;
            SetVerticesDirty();
        }

        /// <summary>Calls the drawing function again before the next frame.</summary>
        public void Redraw()
        {
            SetVerticesDirty();
        }

        /// <inheritdoc/>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_draw == null)
            {
                return;
            }

            Rect rect = rectTransform.rect;
            Shared.Clear();
            _draw(Shared, rect.width, rect.height);
            Color tint = color;
            for (int i = 0; i < Shared.VertexCount; i++)
            {
                ShapeMesh.Vertex vertex = Shared.VertexAt(i);
                Color32 colour = HudFactory.ColourOf(vertex.Colour) * tint;
                vh.AddVert(new Vector3(rect.xMin + vertex.X, rect.yMax - vertex.Y), colour, Vector4.zero);
            }

            for (int i = 0; i + 2 < Shared.IndexCount; i += 3)
            {
                vh.AddTriangle(Shared.IndexAt(i), Shared.IndexAt(i + 1), Shared.IndexAt(i + 2));
            }
        }
    }
}
