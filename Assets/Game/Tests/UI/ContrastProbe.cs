using System;
using System.Collections.Generic;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// Looks behind the letters of the drawn interface: which colour do the shapes make that were drawn before a text, at the edge of every
    /// letter? It reads the same triangles as the graphics card, so a plate that is missing, too small or below the wrong text is found.
    /// </summary>
    internal sealed class ContrastProbe
    {
        private const int Channels = 3;

        private readonly List<Layer> _layers = new List<Layer>();
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color32> _colours = new List<Color32>();
        private readonly List<int> _corners = new List<int>();
        private readonly Matrix4x4 _toCanvas;
        private readonly double[] _behind;

        /// <summary>Takes the shapes of an interface as they are drawn now.</summary>
        /// <param name="root">The canvas.</param>
        /// <param name="world">Colour of what lies behind everything, 0xRRGGBBAA.</param>
        public ContrastProbe(Component root, uint world)
        {
            _toCanvas = root.transform.worldToLocalMatrix;
            _behind = Linear(HudFactory.ColourOf(world));
            foreach (Graphic graphic in root.GetComponentsInChildren<Graphic>(false))
            {
                _layers.Add(new Layer { Graphic = graphic, Text = graphic as Text });
            }
        }

        /// <summary>Finds the letter that stands out least from what is behind it.</summary>
        /// <param name="text">A text of the interface.</param>
        /// <param name="ground">The colour behind that letter.</param>
        /// <returns>The ratio, 1 to 21; 21 when no letter is drawn.</returns>
        public double Weakest(Text text, out string ground)
        {
            ground = string.Empty;
            double worst = 21.0;
            Matrix4x4 place = _toCanvas * text.transform.localToWorldMatrix;
            float unit = 1f / text.pixelsPerUnit;
            float alpha = text.canvasRenderer.GetInheritedAlpha();
            bool outlined = text.GetComponent<InkOutline>() != null;
            IList<UIVertex> letters = text.cachedTextGenerator.verts;
            for (int i = 0; i + 3 < letters.Count; i += 4)
            {
                Vector3 one = letters[i].position * unit;
                Vector3 other = letters[i + 2].position * unit;
                if (Math.Abs(one.x - other.x) < 1f || Math.Abs(one.y - other.y) < 1f)
                {
                    continue;
                }

                for (int corner = 0; corner < 5; corner++)
                {
                    float x = corner == 4 ? 0.5f : corner % 2;
                    float y = corner == 4 ? 0.5f : corner / 2;
                    Vector2 at = place.MultiplyPoint3x4(new Vector3(Mathf.Lerp(one.x, other.x, x), Mathf.Lerp(one.y, other.y, y)));
                    double[] back = outlined ? Linear(HudFactory.ColourOf(UiTokens.Ink)) : Behind(text, at);
                    Color32 colour = letters[i].color;
                    double[] front = (double[])back.Clone();
                    Blend(front, colour, alpha * colour.a / 255f);

                    // Nobody knows what a picture shows behind a letter: there a text needs an outline.
                    double ratio = double.IsNaN(back[0]) ? 0.0 : Ratio(Light(front), Light(back));
                    if (ratio < worst)
                    {
                        worst = ratio;
                        ground = "light " + Light(back).ToString("0.000") + " at " + at;
                    }
                }
            }

            return worst;
        }

        private double[] Behind(Text text, Vector2 at)
        {
            var colour = (double[])_behind.Clone();
            foreach (Layer layer in _layers)
            {
                if (layer.Text == text)
                {
                    break;
                }

                if (layer.Text == null)
                {
                    Read(layer);
                    layer.Paint(colour, at);
                }
            }

            return colour;
        }

        private void Read(Layer layer)
        {
            if (layer.Points != null)
            {
                return;
            }

            layer.Points = Array.Empty<Vector2>();
            Mesh mesh = layer.Graphic.canvasRenderer.GetMesh();
            float alpha = layer.Graphic.canvasRenderer.GetInheritedAlpha() * layer.Graphic.canvasRenderer.GetColor().a;
            if (mesh == null || alpha <= 0f || layer.Graphic is Image)
            {
                return;
            }

            layer.Picture = layer.Graphic is RawImage;

            mesh.GetVertices(_points);
            mesh.GetColors(_colours);
            mesh.GetTriangles(_corners, 0);
            Matrix4x4 place = _toCanvas * layer.Graphic.transform.localToWorldMatrix;
            layer.Points = new Vector2[_corners.Count];
            layer.Colours = new Color32[_corners.Count];
            layer.Alpha = alpha;
            for (int i = 0; i < _corners.Count; i++)
            {
                layer.Points[i] = place.MultiplyPoint3x4(_points[_corners[i]]);
                layer.Colours[i] = _colours[_corners[i]];
            }
        }

        private static double[] Linear(Color colour)
        {
            return new double[] { Mathf.GammaToLinearSpace(colour.r), Mathf.GammaToLinearSpace(colour.g), Mathf.GammaToLinearSpace(colour.b) };
        }

        private static void Blend(double[] below, Color colour, double share)
        {
            // An opaque shape hides a picture; one that lets something through does not.
            double[] above = Linear(colour);
            for (int i = 0; i < Channels; i++)
            {
                below[i] = share > 0.995 ? above[i] : below[i] + (share * (above[i] - below[i]));
            }
        }

        private static double Light(double[] colour)
        {
            return (0.2126 * colour[0]) + (0.7152 * colour[1]) + (0.0722 * colour[2]);
        }

        private static double Ratio(double a, double b)
        {
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private sealed class Layer
        {
            public Graphic Graphic;
            public Text Text;
            public Vector2[] Points;
            public Color32[] Colours;
            public float Alpha;
            public bool Picture;

            public void Paint(double[] colour, Vector2 at)
            {
                for (int i = 0; i + 2 < Points.Length; i += 3)
                {
                    Vector2 a = Points[i], b = Points[i + 1], c = Points[i + 2];
                    if ((at.x < a.x && at.x < b.x && at.x < c.x) || (at.x > a.x && at.x > b.x && at.x > c.x) || (at.y < a.y && at.y < b.y && at.y < c.y)
                        || (at.y > a.y && at.y > b.y && at.y > c.y))
                    {
                        continue;
                    }

                    float whole = Cross(b - a, c - a);
                    if (Math.Abs(whole) < 1e-6f)
                    {
                        continue;
                    }

                    float ofB = Cross(at - a, c - a) / whole;
                    float ofC = Cross(b - a, at - a) / whole;
                    if (ofB < 0f || ofC < 0f || ofB + ofC > 1f)
                    {
                        continue;
                    }

                    if (Picture)
                    {
                        colour[0] = colour[1] = colour[2] = double.NaN;
                    }
                    else
                    {
                        Color mixed = ((1f - ofB - ofC) * (Color)Colours[i]) + (ofB * (Color)Colours[i + 1]) + (ofC * (Color)Colours[i + 2]);
                        Blend(colour, mixed, Alpha * mixed.a);
                    }
                }
            }

            private static float Cross(Vector2 a, Vector2 b)
            {
                return (a.x * b.y) - (a.y * b.x);
            }
        }
    }
}
