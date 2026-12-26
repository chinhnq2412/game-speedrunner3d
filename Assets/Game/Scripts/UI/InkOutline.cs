using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Puts an even outline around a text: copies of the letters in many directions under the text. The Outline of uGUI uses
    /// four copies, which leaves gaps at the width this interface needs on snow.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class InkOutline : BaseMeshEffect
    {
        private const int Copies = 8;

        private static readonly List<UIVertex> Source = new List<UIVertex>();
        private static readonly List<UIVertex> Result = new List<UIVertex>();

        private float _width = UiTokens.Stroke;

        /// <summary>Sets the width of the outline in pixels.</summary>
        public void Configure(float width)
        {
            _width = width;
        }

        /// <inheritdoc/>
        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive())
            {
                return;
            }

            Source.Clear();
            Result.Clear();
            vh.GetUIVertexStream(Source);
            Color32 ink = HudFactory.ColourOf(UiTokens.Ink);
            for (int copy = 0; copy < Copies; copy++)
            {
                float angle = 2f * Mathf.PI * copy / Copies;
                var shift = new Vector3(Mathf.Cos(angle) * _width, Mathf.Sin(angle) * _width, 0f);
                foreach (UIVertex vertex in Source)
                {
                    UIVertex moved = vertex;
                    moved.position += shift;
                    moved.color = ink;
                    Result.Add(moved);
                }
            }

            Result.AddRange(Source);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Result);
        }
    }
}
