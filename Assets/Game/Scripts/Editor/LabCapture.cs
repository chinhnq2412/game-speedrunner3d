using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using GameFactory.GameKit.Playtest;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Keys;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Takes the pictures of the first gate (UNITY_PLAN.md section 9.4) from the scene FloorLab: the ten floors with the player
    /// camera and with the camera of concept 26, a letter from close by, a pressed key from 50 to 400 ms, the gap between two islands,
    /// a ring with threatened keys, frames in a row, and the snow at 6, 12 and 24 m/s with both snow sets. The session is moved step by
    /// step outside Play Mode, so the same picture comes out every time.
    /// </summary>
    /// <remarks>
    /// Every picture goes through the pipeline of the phone: 4x MSAA, no HDR, the render scale of the pipeline asset. Next to the
    /// pictures it writes key-points.csv, the pixels at which the middle parts of the key tops are seen, for the colour measurement,
    /// and snow.csv, the size of the snow at each speed. Snow that does not grow with speed ends the step with an error.
    /// </remarks>
    public static class LabCapture
    {
        /// <summary>Size of a picture.</summary>
        public const int Width = 2400, Height = 1080;

        private const int KickAfter = 5;

        // Moments of a press in fixed steps: 50 to 400 ms, with those of concept 21 (80 and 200 ms).
        private static readonly int[] PressTicks = { 3, 5, 7, 12, 14, 18, 24 };
        private static readonly float[] BeforeGap = { 20f, 12f, 8f };
        private const int MostTicks = 600;
        private const int SeriesFrames = 6, SeriesFrom = 560, SeriesHeight = 190;
        private const float MarkLift = 0.09f, MarkHalf = 3.3f;
        private const float PictureFieldOfView = 42f;

        // Camera and target of concept 26 from Tavi's feet: right, up, along the road.
        private static readonly Vector3 PictureEye = new Vector3(3.3f, 2.45f, -6.3f);
        private static readonly Vector3 PictureTarget = new Vector3(-0.2f, 0.8f, 0.9f);

        private static readonly Vector2[] PictureCrew = { new Vector2(3.1f, 7.9f), new Vector2(-3.4f, 4.4f) };
        private static readonly Vector2[] RunCrew = { new Vector2(2.7f, 4.8f), new Vector2(-2.6f, 2.4f) };

        // On a deck of 6 m, both pictures.
        private static readonly Vector2[] NarrowCrew = { new Vector2(1.9f, 7.9f), new Vector2(-1.9f, 4.4f) };

        /// <summary>Takes all pictures. Needs a graphics device. Editor main thread only.</summary>
        public static void GateA()
        {
            ArtFiles.Run("LabCapture.GateA", () => Capture(Path.Combine(Repository(), "artifacts/speed-runner-unity/gate-a")));
        }

        private static string Repository()
        {
            return PlaytestRecorder.FindRepositoryRoot();
        }

        private static void Capture(string folder)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                throw new InvalidOperationException("pictures need a graphics device: run without -nographics");
            }

            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(FloorLabBuilder.ScenePath, OpenSceneMode.Single);
            var lab = UnityEngine.Object.FindFirstObjectByType<FloorLab>();
            bool asyncBefore = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var points = new StringBuilder("picture,area,x,y\n");
            var measure = new LabMeasure();
            try
            {
                lab.Load();
                ZoneStills.Take(lab, Path.Combine(Path.GetDirectoryName(folder), "zones"));
                Floors(lab, folder, points);
                Details(lab, folder);
                Gap(lab, folder);
                Ring(lab, folder);
                Series(lab, folder, FloorLab.MiddleLevel, "12");
                Series(lab, folder, FloorLab.FastLevel, "24");
                foreach (string set in new[] { SnowTuning.DefaultSet, SnowTuning.SoftSet })
                {
                    lab.Tuning.ActiveSet = set;
                    Kicks(lab, folder, set, measure);
                }

                File.WriteAllText(Path.Combine(folder, "key-points.csv"), points.ToString());
                string table = measure.Table();
                File.WriteAllText(Path.Combine(folder, "snow.csv"), table);
                Debug.Log("[SpeedRunner] snow by speed: " + table.Replace("\n", " | "));
                List<string> faults = measure.Faults(SnowTuning.DefaultSet);
                if (faults.Count > 0)
                {
                    throw new InvalidOperationException(string.Join("; ", faults));
                }
            }
            finally
            {
                lab.Tuning.ActiveSet = SnowTuning.DefaultSet;
                ShaderUtil.allowAsyncCompilation = asyncBefore;
                lab.Unload();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static void Floors(FloorLab lab, string folder, StringBuilder points)
        {
            (AreaId Area, string Name, float M, float Seconds)[] floors =
            {
                (AreaId.Hall, "hall", -13f, 1.6f), (AreaId.Zone1, "zone1", 1.5f, 1.2f), (AreaId.Zone2, "zone2", 9f, 2.4f), (AreaId.Zone3, "zone3", 9f, 2.4f),
                (AreaId.Zone4, "zone4", 1.5f, 1.8f), (AreaId.Zone5, "zone5", 1.5f, 2.4f), (AreaId.Zone6, "zone6", 11f, 1.8f), (AreaId.Zone7, "zone7", 1.5f, 2.4f),
                (AreaId.Zone8, "zone8", 1.5f, 1.8f), (AreaId.Zone9, "zone9", 9f, 2.4f)
            };
            bool first = true;
            foreach ((AreaId area, string name, float m, float seconds) in floors)
            {
                int level = area == AreaId.Hall ? 4 : area == AreaId.Zone1 ? 8 : FloorLab.MiddleLevel;
                bool narrow = area == AreaId.Zone4 || area == AreaId.Zone7 || area == AreaId.Zone8;
                Run(lab, area, m, 0f, level, seconds, narrow ? NarrowCrew : RunCrew);
                if (first)
                {
                    // The first picture after a start may show shaders that are not ready.
                    Shoot(lab.View, null);
                    first = false;
                }

                Note(lab, "player-" + name, Shoot(lab.View, Path.Combine(folder, "player-" + name + ".png")));
                Points(lab, "player-" + name, area, points);

                Run(lab, area, m, 0f, level, seconds, narrow ? NarrowCrew : PictureCrew);
                PictureCamera(lab, area);
                Note(lab, "picture-" + name, Shoot(lab.View, Path.Combine(folder, "picture-" + name + ".png")));
                Points(lab, "picture-" + name, area, points);
            }
        }

        private static void Details(FloorLab lab, string folder)
        {
            // A letter: nobody on the floor near it.
            Run(lab, AreaId.Zone1, 1.5f, 0f, FloorLab.SlowLevel, 0.3f);
            Vector3 key = KeyPoint(lab, AreaId.Zone1, 12f, -1.2f);
            Look(lab, key + new Vector3(0.25f, 1.55f, -1.75f), key + new Vector3(0f, 0f, 0.08f), 40f);
            Shoot(lab.View, Path.Combine(folder, "letter.png"));

            // The pressed key at its deepest, from the side and low, as in the concept of the kick-up.
            foreach (int ticks in PressTicks)
            {
                // At 6 m/s the next step comes after 20 ticks, so the last moments belong to the key before.
                Run(lab, AreaId.Zone1, 1.5f, 0f, FloorLab.SlowLevel, 1.4f, 0);
                Vector3 foot = lab.LastFoot;
                Advance(lab, ticks);
                Look(lab, foot + new Vector3(3.1f, 1.9f, -2.9f), foot + new Vector3(0f, 0.25f, 0.25f), 38f);
                Note(lab, "pressed-" + ticks, Shoot(lab.View, Path.Combine(folder, "pressed-" + Mathf.RoundToInt(ticks * 1000f * FloorLab.Dt) + "ms.png")));
            }
        }

        private static void Kicks(FloorLab lab, string folder, string set, LabMeasure measure)
        {
            foreach ((int level, string name) in new[] { (FloorLab.SlowLevel, "06"), (FloorLab.MiddleLevel, "12"), (FloorLab.FastLevel, "24") })
            {
                Run(lab, AreaId.Zone2, 4f, 0f, level, 2.6f);
                Color32[] with = null;
                Color32[] without = null;
                Note(lab, "kick-" + name + "-" + set, Shoot(lab.View, Path.Combine(folder, "kick-" + name + "-" + set + ".png"), pixels => with = pixels));
                lab.Snow.gameObject.SetActive(false);
                Shoot(lab.View, null, pixels => without = pixels);
                lab.Snow.gameObject.SetActive(true);
                measure.Add(lab, set, with, without);
            }
        }

        // The gap behind the first island, as the player comes up to it.
        private static void Gap(FloorLab lab, string folder)
        {
            float lip = lab.Course.Data(AreaId.Zone1).islands[0].m[1];
            foreach (float before in BeforeGap)
            {
                lab.Begin(AreaId.Zone1, 1.5f, 0f, FloorLab.MiddleLevel, RunCrew);
                for (int i = 0; i < MostTicks && lab.Tavi.M < lip - before; i++)
                {
                    Advance(lab, 1);
                }

                if (lab.Tavi.M < lip - before)
                {
                    throw new InvalidOperationException("Tavi never came to " + before + " m before the gap; he stands at m " + lab.Tavi.M);
                }

                string name = "gap-" + before.ToString("00", CultureInfo.InvariantCulture) + "m";
                Note(lab, name, Shoot(lab.View, Path.Combine(folder, name + ".png")));
            }
        }

        // A danger as the game will show it: the ring of Klonk's boot on the floor and the keys inside it in the threat colour.
        private static void Ring(FloorLab lab, string folder)
        {
            Run(lab, AreaId.Zone2, 14f, 0f, FloorLab.MiddleLevel, 1.4f, RunCrew);
            var mark = new MarkArea { Area = AreaId.Zone2, M = lab.Tavi.M + 10f, U = -1f, Radius = 3f, TimeLeft = 0.6f };
            var marks = new[] { mark };
            lab.Floor.SetMarks(marks);
            lab.Snow.SetMarks(marks);
            V3 middle = lab.Course.ToWorld(AreaId.Zone2, mark.M, mark.U);
            var square = new Mesh
            {
                vertices = new[] { new Vector3(-MarkHalf, 0f, -MarkHalf), new Vector3(-MarkHalf, 0f, MarkHalf), new Vector3(MarkHalf, 0f, MarkHalf), new Vector3(MarkHalf, 0f, -MarkHalf) },
                uv = new[] { new Vector2(-MarkHalf, -MarkHalf), new Vector2(-MarkHalf, MarkHalf), new Vector2(MarkHalf, MarkHalf), new Vector2(MarkHalf, -MarkHalf) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            var ring = new GameObject("Ring of the boot");
            try
            {
                ring.transform.position = new Vector3(middle.X, middle.Y + MarkLift, middle.Z);
                ring.AddComponent<MeshFilter>().sharedMesh = square;
                MeshRenderer shown = ring.AddComponent<MeshRenderer>();
                shown.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialBuilder.PathOf(MaterialBuilder.MarkRing));
                shown.shadowCastingMode = ShadowCastingMode.Off;
                Advance(lab, 1);
                Note(lab, "danger", Shoot(lab.View, Path.Combine(folder, "danger.png")));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ring);
                UnityEngine.Object.DestroyImmediate(square);
                lab.Floor.SetMarks(Array.Empty<MarkArea>());
                lab.Snow.SetMarks(Array.Empty<MarkArea>());
            }
        }

        // Frames in a row, the part of the picture with the far rows, one below the other: what flickers differs from strip to strip.
        private static void Series(FloorLab lab, string folder, int level, string name)
        {
            Run(lab, AreaId.Zone2, 4f, 0f, level, 1.4f);
            var strips = new Texture2D(Width, SeriesFrames * SeriesHeight, TextureFormat.RGB24, false);
            for (int i = 0; i < SeriesFrames; i++)
            {
                int row = (SeriesFrames - 1 - i) * SeriesHeight;
                Shoot(lab.View, null, pixels => strips.SetPixels32(0, row, Width, SeriesHeight, Part(pixels, SeriesFrom, SeriesHeight)));
                Advance(lab, 1);
            }

            File.WriteAllBytes(Path.Combine(folder, "series-" + name + ".png"), strips.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(strips);
        }

        // Rows of a picture; from: number of the lowest one, counted from below.
        private static Color32[] Part(Color32[] pixels, int from, int rows)
        {
            var part = new Color32[Width * rows];
            Array.Copy(pixels, Width * from, part, 0, part.Length);
            return part;
        }

        private static void Advance(FloorLab lab, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                lab.Advance();
                lab.Present(FloorLab.Dt);
            }
        }

        /// <summary>Runs for some time and then on to a moment after a footfall of Tavi in which the snow of the step is well seen.</summary>
        /// <param name="lab">The lab.</param>
        /// <param name="area">Where the runners start.</param>
        /// <param name="m">Tavi's place along the area.</param>
        /// <param name="u">Tavi's place across.</param>
        /// <param name="level">Level of all runners.</param>
        /// <param name="seconds">How long they run at least.</param>
        /// <param name="crew">Places of the others from Tavi.</param>
        internal static void Run(FloorLab lab, AreaId area, float m, float u, int level, float seconds, params Vector2[] crew)
        {
            Run(lab, area, m, u, level, seconds, KickAfter, crew);
        }

        // Runs for some time and then on to a fixed moment after a footfall of Tavi.
        private static void Run(FloorLab lab, AreaId area, float m, float u, int level, float seconds, int ticksAfterStep, params Vector2[] crew)
        {
            lab.Begin(area, m, u, level, crew);
            int least = Mathf.RoundToInt(seconds / FloorLab.Dt);
            for (int i = 0; i < least + 60; i++)
            {
                lab.Advance();
                lab.Present(FloorLab.Dt);
                if (i >= least && lab.TicksSinceStep == ticksAfterStep)
                {
                    return;
                }
            }

            throw new InvalidOperationException("Tavi made no step in " + area);
        }

        private static void PictureCamera(FloorLab lab, AreaId area)
        {
            RunnerState tavi = lab.Tavi;
            var feet = new Vector3(tavi.Feet.X, tavi.Feet.Y, tavi.Feet.Z);
            Quaternion slope = Quaternion.Euler(-lab.Floor.Map.Space.Slope(area, tavi.M), 0f, 0f);
            Look(lab, feet + slope * PictureEye, feet + slope * PictureTarget, PictureFieldOfView);
        }

        /// <summary>Puts the camera somewhere else. The snow turns its cards to it.</summary>
        /// <param name="lab">The lab.</param>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="target">World point in the middle of the picture.</param>
        /// <param name="fieldOfView">Vertical angle in degrees.</param>
        internal static void Look(FloorLab lab, Vector3 eye, Vector3 target, float fieldOfView)
        {
            Transform view = lab.View.transform;
            view.position = eye;
            view.LookAt(target);
            lab.View.fieldOfView = fieldOfView;
            lab.Snow.Present(new V3(eye.x, eye.y, eye.z), 0f);
        }

        private static Vector3 KeyPoint(FloorLab lab, AreaId area, float m, float u)
        {
            V3 near = lab.Course.ToWorld(area, m, u);
            int key = lab.Floor.FindKey(area, near.X, near.Z);
            lab.Floor.TryGetRim(key, out SnowRim rim);
            return rim.Centre;
        }

        // Four points of each key top between the letter and the thin snow of the edge, where nothing but the paint shows.
        private static void Points(FloorLab lab, string picture, AreaId area, StringBuilder into)
        {
            KeyData keys = lab.Floor.Map.KeysOf(area);
            Vector3 eye = lab.View.transform.position;
            for (int i = 0; i < keys.count; i++)
            {
                if (keys.kind[i] != KeyKind.Step || !lab.Floor.TryGetRim(lab.Floor.Map.KeyOf(area, i), out SnowRim rim) || (rim.Centre - eye).sqrMagnitude > 22f * 22f)
                {
                    continue;
                }

                foreach (Vector2 share in new[] { new Vector2(0.52f, 0f), new Vector2(-0.52f, 0f), new Vector2(0f, 0.52f), new Vector2(0f, -0.52f) })
                {
                    Vector3 seen = lab.View.WorldToViewportPoint(rim.Centre + rim.Right * share.x + rim.Forward * share.y);
                    if (seen.z > 0.5f && seen.x > 0.01f && seen.x < 0.99f && seen.y > 0.01f && seen.y < 0.99f)
                    {
                        into.Append(picture).Append(',').Append(area).Append(',')
                            .Append((seen.x * Width).ToString("0.0", CultureInfo.InvariantCulture)).Append(',')
                            .Append(((1f - seen.y) * Height).ToString("0.0", CultureInfo.InvariantCulture)).Append('\n');
                    }
                }
            }
        }

        /// <summary>Writes one line about a picture into the log.</summary>
        /// <param name="lab">The lab.</param>
        /// <param name="name">Name of the picture.</param>
        /// <param name="path">Its file.</param>
        internal static void Note(FloorLab lab, string name, string path)
        {
            RunnerState tavi = lab.Tavi;
            Debug.Log("[SpeedRunner] picture " + name + ": area " + tavi.Area + ", m " + tavi.M.ToString("0.00", CultureInfo.InvariantCulture) + ", speed " +
                      new Vector2(tavi.Velocity.X, tavi.Velocity.Z).magnitude.ToString("0.00", CultureInfo.InvariantCulture) + ", steps " + lab.Steps +
                      ", pieces " + lab.Snow.ShownPieces + ", key triangles " + lab.Floor.ShownTriangles + ", " + Path.GetFileName(path));
        }

        /// <summary>Takes a picture as the phone draws it.</summary>
        /// <param name="camera">The camera.</param>
        /// <param name="path">File, or null for none.</param>
        /// <param name="read">Gets the pixels; may be null.</param>
        /// <returns>The path.</returns>
        internal static string Shoot(Camera camera, string path, Action<Color32[]> read = null)
        {
            // URP takes the number of samples from the target, not from the pipeline asset.
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            RenderTexture before = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
                picture.Apply(false, false);
                if (path != null)
                {
                    File.WriteAllBytes(path, picture.EncodeToPNG());
                }

                read?.Invoke(read == null ? null : picture.GetPixels32());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = before;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(picture);
            }

            return path;
        }
    }
}
