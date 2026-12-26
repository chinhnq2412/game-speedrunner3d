using System;
using System.IO;
using GameFactory.GameKit.Playtest;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Still pictures of the running game at any size, as the phone draws them: 4x MSAA, no HDR, the render scale of the pipeline
    /// asset, and over it the interface at full resolution. It works without a screen, in a batch run. Main thread only.
    /// </summary>
    /// <remarks>
    /// The interface is drawn by PlaytestCapture of the kit, once over black and once over white; the two pictures say how much of the
    /// scene each pixel lets through. The interface places its labels for the present screen, so a picture with the interface is
    /// right only when the screen has the shape of the picture: see <see cref="ScreenFits"/>.
    /// </remarks>
    public sealed class StillCapture : IDisposable
    {
        private const int Samples = 4, JpgQuality = 93;
        private const float ShapeError = 0.01f;

        private readonly Camera _view;
        private readonly Camera _blank;
        private readonly PlaytestCapture _interface;
        private readonly float[] _linear = new float[256];
        private bool _disposed;

        /// <summary>Creates the capture.</summary>
        /// <param name="view">The player camera.</param>
        /// <exception cref="ArgumentNullException">There is no camera.</exception>
        /// <exception cref="InvalidOperationException">There is no graphics device.</exception>
        public StillCapture(Camera view)
        {
            _view = view != null ? view : throw new ArgumentNullException(nameof(view));
            if (!HasDevice)
            {
                throw new InvalidOperationException("pictures need a graphics device: run without -nographics");
            }

            Scene scene = view.gameObject.scene;
            var holder = new GameObject("Blank Camera") { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(holder, scene);
            _blank = holder.AddComponent<Camera>();
            _blank.enabled = false;
            _blank.cullingMask = 0;
            _blank.clearFlags = CameraClearFlags.SolidColor;
            _blank.allowHDR = false;
            _blank.allowMSAA = false;
            _interface = new PlaytestCapture(_blank, scene);
            for (int i = 0; i < _linear.Length; i++)
            {
                _linear[i] = Mathf.GammaToLinearSpace(i / 255f);
            }
        }

        /// <summary>Whether pictures are possible at all.</summary>
        public static bool HasDevice => SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        /// <summary>A scope that is open while the interface is drawn, for example to set the render scale to 1. May be null.</summary>
        public Func<IDisposable> InterfaceScope
        {
            get => _interface.UiPassScope;
            set => _interface.UiPassScope = value;
        }

        /// <summary>Whether the screen has the shape of a picture, so that the interface fits it.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        /// <returns>True when both have the same ratio.</returns>
        public static bool ScreenFits(int width, int height)
        {
            return Screen.height > 0 && Mathf.Abs((float)width / height - (float)Screen.width / Screen.height) < ShapeError;
        }

        /// <summary>Takes a picture.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        /// <param name="hud">Whether the interface lies over the scene.</param>
        /// <param name="path">Where to write a PNG, or a JPG when the name ends so; null writes nothing.</param>
        /// <returns>The pixels, the lowest row first.</returns>
        public Still Shoot(int width, int height, bool hud, string path = null)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(StillCapture));
            }

            // URP takes the number of samples from the target, not from the pipeline asset.
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Samples };
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            RenderTexture active = RenderTexture.active;
            RenderTexture own = _view.targetTexture;
            try
            {
                _view.targetTexture = target;
                _view.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                picture.Apply(false, false);
                Color32[] pixels = picture.GetPixels32();
                if (hud)
                {
                    LayInterface(pixels, width, height);
                    picture.SetPixels32(pixels);
                    picture.Apply(false, false);
                }

                if (path != null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, path.EndsWith(".jpg", StringComparison.Ordinal) ? picture.EncodeToJPG(JpgQuality) : picture.EncodeToPNG());
                }

                return new Still(width, height, pixels);
            }
            finally
            {
                _view.targetTexture = own;
                RenderTexture.active = active;
                target.Release();
                Remove(target);
                Remove(picture);
            }
        }

        /// <summary>Draws the interface once and throws the picture away, as the phone draws it over each picture. For counters.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        /// <exception cref="ObjectDisposedException">The capture is closed.</exception>
        public void DrawInterface(int width, int height)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(StillCapture));
            }

            _blank.backgroundColor = Color.black;
            _interface.Shoot(width, height, true, true);
        }

        /// <summary>Releases the textures and the second camera.</summary>
        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _interface.Dispose();
                if (_blank != null)
                {
                    Remove(_blank.gameObject);
                }
            }
        }

        private void LayInterface(Color32[] scene, int width, int height)
        {
            Color32[] black = Interface(width, height, Color.black);
            Color32[] white = Interface(width, height, Color.white);
            for (int i = 0; i < scene.Length; i++)
            {
                Color32 low = black[i];
                Color32 high = white[i];
                if (low.r + low.g + low.b > 0 || high.r + high.g + high.b < 3 * 255)
                {
                    scene[i] = new Color32(Mix(scene[i].r, low.r, high.r), Mix(scene[i].g, low.g, high.g), Mix(scene[i].b, low.b, high.b), 255);
                }
            }
        }

        private Color32[] Interface(int width, int height, Color behind)
        {
            _blank.backgroundColor = behind;
            byte[] png = _interface.Shoot(width, height, true, true).Png;
            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!picture.LoadImage(png) || picture.width != width || picture.height != height)
                {
                    throw new InvalidDataException("the picture of the interface cannot be read");
                }

                return picture.GetPixels32();
            }
            finally
            {
                Remove(picture);
            }
        }

        // The blend of the interface happens in linear light.
        private byte Mix(byte scene, byte black, byte white)
        {
            float through = Mathf.Clamp01(_linear[white] - _linear[black]);
            return (byte)Mathf.RoundToInt(255f * Mathf.LinearToGammaSpace(Mathf.Clamp01(_linear[black] + _linear[scene] * through)));
        }

        private static void Remove(UnityEngine.Object thing)
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(thing);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(thing);
            }
        }
    }

    /// <summary>The pixels of a picture, the lowest row first, and what UNITY_PLAN.md section 9.4 measures on them.</summary>
    public sealed class Still
    {
        // The limits of the plan: snow-white pixels in the lower part of the picture, and bright ones anywhere.
        private const float LowerPart = 0.55f, SnowSaturation = 0.24f, SnowValue = 0.72f, Bright = 0.836f;

        /// <summary>Creates a picture.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        /// <param name="pixels">The pixels, the lowest row first.</param>
        public Still(int width, int height, Color32[] pixels)
        {
            if (pixels == null || pixels.Length != width * height)
            {
                throw new ArgumentException("the picture has another size", nameof(pixels));
            }

            Width = width;
            Height = height;
            Pixels = pixels;
        }

        /// <summary>Width in pixels.</summary>
        public int Width { get; }

        /// <summary>Height in pixels.</summary>
        public int Height { get; }

        /// <summary>The pixels, the lowest row first.</summary>
        public Color32[] Pixels { get; }

        /// <summary>Writes the picture as a JPG.</summary>
        /// <param name="path">Full path of the file. Its folder is made when it is missing.</param>
        /// <param name="quality">1 to 100.</param>
        public void Save(string path, int quality = 88)
        {
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            try
            {
                picture.SetPixels32(Pixels);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, picture.EncodeToJPG(quality));
            }
            finally
            {
                UnityEngine.Object.Destroy(picture);
            }
        }

        /// <summary>Gives a pixel.</summary>
        /// <param name="x">From the left.</param>
        /// <param name="y">From below.</param>
        /// <returns>The colour in sRGB.</returns>
        public Color32 At(int x, int y)
        {
            return Pixels[Mathf.Clamp(y, 0, Height - 1) * Width + Mathf.Clamp(x, 0, Width - 1)];
        }

        /// <summary>Share of snow-white pixels in the lower 55% of the picture.</summary>
        /// <returns>0 to 1.</returns>
        public float SnowShare()
        {
            int rows = Mathf.RoundToInt(LowerPart * Height);
            int snow = 0;
            for (int i = 0; i < rows * Width; i++)
            {
                Color32 pixel = Pixels[i];
                int most = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
                int least = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
                if (most > SnowValue * 255f && most - least < SnowSaturation * most)
                {
                    snow++;
                }
            }

            return (float)snow / (rows * Width);
        }

        /// <summary>Share of pixels whose relative luminance is above 0.836.</summary>
        /// <returns>0 to 1.</returns>
        public float BrightShare()
        {
            var linear = new float[256];
            for (int i = 0; i < linear.Length; i++)
            {
                linear[i] = Mathf.GammaToLinearSpace(i / 255f);
            }

            int bright = 0;
            foreach (Color32 pixel in Pixels)
            {
                if (0.2126f * linear[pixel.r] + 0.7152f * linear[pixel.g] + 0.0722f * linear[pixel.b] > Bright)
                {
                    bright++;
                }
            }

            return (float)bright / Pixels.Length;
        }

        /// <summary>Counts the pixels of a part that differ from another picture of the same size.</summary>
        /// <param name="other">The other picture.</param>
        /// <param name="part">Part in pixels, y from below.</param>
        /// <param name="least">Least difference of one channel, 0 to 255.</param>
        /// <returns>Number of pixels.</returns>
        public int Differs(Still other, RectInt part, int least = 12)
        {
            if (other.Width != Width || other.Height != Height)
            {
                throw new ArgumentException("the pictures have different sizes", nameof(other));
            }

            int count = 0;
            for (int y = Mathf.Max(0, part.yMin); y < Mathf.Min(Height, part.yMax); y++)
            {
                for (int x = Mathf.Max(0, part.xMin); x < Mathf.Min(Width, part.xMax); x++)
                {
                    Color32 mine = Pixels[y * Width + x];
                    Color32 theirs = other.Pixels[y * Width + x];
                    if (Mathf.Abs(mine.r - theirs.r) >= least || Mathf.Abs(mine.g - theirs.g) >= least || Mathf.Abs(mine.b - theirs.b) >= least)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }
}
