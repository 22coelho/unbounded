using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unbounded.Editor
{
    /// <summary>
    /// Draws the venue's signs: the banner on the start arch and the trackside
    /// billboards. The lettering is a small set of block outlines and the
    /// artwork is plain shapes, so every sign is original and comes from code.
    /// The words are the game's own driving terms, not brands.
    /// </summary>
    internal static class SignArt
    {
        /// <summary>The banner's width over its height; the sign on the arch keeps the same shape.</summary>
        public const float BannerAspect = 8f;

        private static readonly Color Ink = ArtPalette.Srgb(0x14, 0x16, 0x1A);
        private static readonly Color Cream = ArtPalette.Srgb(0xF2, 0xEE, 0xE2);
        private static readonly Color Red = ArtPalette.Srgb(0xD9, 0x35, 0x28);
        private static readonly Color Amber = ArtPalette.Srgb(0xEF, 0xB1, 0x3B);
        private static readonly Color Orange = ArtPalette.Srgb(0xF2, 0x7A, 0x22);
        private static readonly Color Teal = ArtPalette.Srgb(0x12, 0x8F, 0x88);

        /// <summary>The start arch: the game's name between two chequered ends.</summary>
        public static Texture2D Banner(string name)
        {
            var canvas = new Canvas(2048, 256, Ink);
            Checkers(canvas, 0f, 0f, 256f, 256f, 4);
            Checkers(canvas, 1792f, 0f, 256f, 256f, 4);
            canvas.Rectangle(256f, 0f, 1536f, 20f, Red);
            canvas.Rectangle(256f, 236f, 1536f, 20f, Red);
            Write(canvas, "UNBOUNDED", 1024f, 54f, 148f, Cream, 0f, 1.3f);
            return Save(canvas, name);
        }

        /// <summary>Four billboard designs, in the order they come round the Track.</summary>
        public static Texture2D[] Billboards()
        {
            return new[]
            {
                Save(Grip(), "BillboardGrip"),
                Save(Drift(), "BillboardDrift"),
                Save(Nitro(), "BillboardNitro"),
                Save(HoldTheLine(), "BillboardHoldTheLine")
            };
        }

        /// <summary>A tyre rolling off the edge of the board.</summary>
        private static Canvas Grip()
        {
            Canvas canvas = Board(Amber);
            var hub = new Vector2(842f, 256f);
            canvas.Fill(Ink, Circle(hub, 232f), Circle(hub, 128f));
            for (int i = 0; i < 20; i++)
            {
                float angle = i * Mathf.PI * 2f / 20f;
                canvas.Line(On(hub, 206f, angle), On(hub, 236f, angle + 0.09f), 12f, Amber);
            }

            canvas.Fill(Cream, Circle(hub, 112f), Circle(hub, 84f));
            for (int i = 0; i < 5; i++)
            {
                float angle = i * Mathf.PI * 2f / 5f + 0.3f;
                canvas.Line(hub, On(hub, 96f, angle), 26f, Cream);
            }

            Write(canvas, "GRIP", 316f, 171f, 170f, Ink, 0.16f, 1.1f);
            return Frame(canvas, Ink);
        }

        /// <summary>Two skid marks sweeping under the word.</summary>
        private static Canvas Drift()
        {
            Canvas canvas = Board(Teal);
            foreach (float shift in new[] { 0f, 74f })
            {
                Vector2 last = Skid(0f, shift);
                for (int i = 1; i <= 48; i++)
                {
                    Vector2 next = Skid(i / 48f, shift);
                    canvas.Line(last, next, 34f, Ink);
                    last = next;
                }
            }

            Write(canvas, "DRIFT", 500f, 210f, 220f, Cream, 0.22f, 1.1f);
            return Frame(canvas, Cream);
        }

        private static Vector2 Skid(float t, float shift) =>
            new Vector2(t * 1024f, 48f + shift + 210f * t * t * t * t);

        /// <summary>Streaks of flame trailing the word.</summary>
        private static Canvas Nitro()
        {
            Canvas canvas = Board(Ink);
            float[] tails = { 60f, 0f, 110f, 30f, 150f, 80f };
            for (int i = 0; i < tails.Length; i++)
            {
                float y = 104f + i * 52f;
                Color flame = Color.Lerp(Red, Amber, i / (tails.Length - 1f));
                canvas.Fill(flame, new[]
                {
                    new Vector2(30f + tails[i], y), new Vector2(330f + y * 0.16f, y),
                    new Vector2(330f + (y + 34f) * 0.16f, y + 34f), new Vector2(90f + tails[i], y + 34f)
                });
            }

            Write(canvas, "NITRO", 640f, 174f, 164f, Orange, 0.16f, 1.1f, Ink);
            return Frame(canvas, Orange);
        }

        /// <summary>Two lines of text standing on a Kerb.</summary>
        private static Canvas HoldTheLine()
        {
            Canvas canvas = Board(Cream);
            for (int i = 0; i < 16; i += 2)
            {
                canvas.Fill(Red, new[]
                {
                    new Vector2(i * 64f, 0f), new Vector2(i * 64f + 64f, 0f),
                    new Vector2(i * 64f + 84f, 92f), new Vector2(i * 64f + 20f, 92f)
                });
            }

            canvas.Rectangle(0f, 92f, 1024f, 12f, Ink);
            Write(canvas, "HOLD", 512f, 310f, 140f, Red, 0f, 1.2f);
            Write(canvas, "THE LINE", 512f, 138f, 140f, Ink, 0f, 1.2f);
            return Frame(canvas, Ink);
        }

        private static Canvas Board(Color background) => new Canvas(1024, 512, background);

        private static Canvas Frame(Canvas canvas, Color color)
        {
            const float edge = 14f;
            canvas.Rectangle(0f, 0f, canvas.Width, edge, color);
            canvas.Rectangle(0f, canvas.Height - edge, canvas.Width, edge, color);
            canvas.Rectangle(0f, 0f, edge, canvas.Height, color);
            canvas.Rectangle(canvas.Width - edge, 0f, edge, canvas.Height, color);
            return canvas;
        }

        private static void Checkers(Canvas canvas, float x, float y, float width, float height, int count)
        {
            for (int i = 0; i < count * count; i++)
            {
                canvas.Rectangle(
                    x + i % count * width / count, y + i / count * height / count,
                    width / count, height / count, (i % count + i / count) % 2 == 0 ? Ink : Cream);
            }
        }

        private static Vector2[] Circle(Vector2 centre, float radius)
        {
            var points = new Vector2[72];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = On(centre, radius, i * Mathf.PI * 2f / points.Length);
            }

            return points;
        }

        private static Vector2 On(Vector2 centre, float radius, float angle) =>
            centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

        /// <summary>
        /// Writes a word centred on x, standing on y. The slant leans each letter
        /// by that share of its height. A halo keeps the word clear of the art
        /// behind it.
        /// </summary>
        private static void Write(
            Canvas canvas, string word, float x, float y, float height, Color color,
            float slant, float gap, Color? halo = null)
        {
            float scale = height / GlyphHeight;
            float width = -gap;
            foreach (char letter in word)
            {
                width += Width(letter) + gap;
            }

            float left = x - width * scale * 0.5f - slant * height * 0.5f;
            foreach (char letter in word)
            {
                if (letter != ' ')
                {
                    Vector2[][] outline = Array.ConvertAll(Glyphs[letter], contour =>
                        Array.ConvertAll(contour, point => new Vector2(
                            left + (point.x + point.y * slant) * scale, y + point.y * scale)));

                    if (halo.HasValue)
                    {
                        for (int i = 0; i < outline[0].Length; i++)
                        {
                            canvas.Line(outline[0][i], outline[0][(i + 1) % outline[0].Length], 28f, halo.Value);
                        }
                    }

                    canvas.Fill(color, outline);
                }

                left += (Width(letter) + gap) * scale;
            }
        }

        private static float Width(char letter)
        {
            if (letter == ' ')
            {
                return 3f;
            }

            float width = 0f;
            foreach (Vector2 point in Glyphs[letter][0])
            {
                width = Mathf.Max(width, point.x);
            }

            return width;
        }

        private static Texture2D Save(Canvas canvas, string name) =>
            ArtPalette.SaveSign(canvas.ToTexture(), name);

        private const float GlyphHeight = 10f;

        /// <summary>Each letter's outline, then its holes, on a grid ten units tall.</summary>
        private static readonly Dictionary<char, Vector2[][]> Glyphs = new Dictionary<char, Vector2[][]>
        {
            ['B'] = new[]
            {
                P(0, 0, 6.2f, 0, 8, 1.8f, 8, 4, 7, 5, 8, 6, 8, 8.2f, 6.2f, 10, 0, 10),
                P(2.4f, 2.1f, 5.1f, 2.1f, 5.6f, 2.6f, 5.6f, 3.6f, 5.1f, 4.1f, 2.4f, 4.1f),
                P(2.4f, 5.9f, 5.1f, 5.9f, 5.6f, 6.4f, 5.6f, 7.4f, 5.1f, 7.9f, 2.4f, 7.9f)
            },
            ['D'] = new[]
            {
                P(0, 0, 6, 0, 8, 2, 8, 8, 6, 10, 0, 10),
                P(2.4f, 2.3f, 4.8f, 2.3f, 5.6f, 3.1f, 5.6f, 6.9f, 4.8f, 7.7f, 2.4f, 7.7f)
            },
            ['E'] = new[]
            {
                P(0, 0, 7.2f, 0, 7.2f, 2.3f, 2.4f, 2.3f, 2.4f, 3.9f, 6.4f, 3.9f, 6.4f, 6.1f, 2.4f, 6.1f,
                    2.4f, 7.7f, 7.2f, 7.7f, 7.2f, 10, 0, 10)
            },
            ['F'] = new[]
            {
                P(0, 0, 2.4f, 0, 2.4f, 3.6f, 6.4f, 3.6f, 6.4f, 5.9f, 2.4f, 5.9f, 2.4f, 7.7f, 7.2f, 7.7f,
                    7.2f, 10, 0, 10)
            },
            ['G'] = new[]
            {
                P(2, 0, 6, 0, 8, 2, 8, 5.6f, 4.3f, 5.6f, 4.3f, 3.5f, 5.6f, 3.5f, 5.6f, 3.1f, 4.8f, 2.3f,
                    3.2f, 2.3f, 2.4f, 3.1f, 2.4f, 6.9f, 3.2f, 7.7f, 4.8f, 7.7f, 5.6f, 6.9f, 8, 6.9f,
                    8, 8, 6, 10, 2, 10, 0, 8, 0, 2)
            },
            ['H'] = new[]
            {
                P(0, 0, 2.4f, 0, 2.4f, 3.9f, 5.6f, 3.9f, 5.6f, 0, 8, 0, 8, 10, 5.6f, 10, 5.6f, 6.1f,
                    2.4f, 6.1f, 2.4f, 10, 0, 10)
            },
            ['I'] = new[] { P(0, 0, 2.4f, 0, 2.4f, 10, 0, 10) },
            ['L'] = new[] { P(0, 0, 7, 0, 7, 2.3f, 2.4f, 2.3f, 2.4f, 10, 0, 10) },
            ['N'] = new[]
            {
                P(0, 0, 2.4f, 0, 2.4f, 5.6f, 5.4f, 0, 8, 0, 8, 10, 5.6f, 10, 5.6f, 4.4f, 2.6f, 10, 0, 10)
            },
            ['O'] = new[]
            {
                P(2, 0, 6, 0, 8, 2, 8, 8, 6, 10, 2, 10, 0, 8, 0, 2),
                P(3.2f, 2.3f, 4.8f, 2.3f, 5.6f, 3.1f, 5.6f, 6.9f, 4.8f, 7.7f, 3.2f, 7.7f, 2.4f, 6.9f, 2.4f, 3.1f)
            },
            ['P'] = new[]
            {
                P(0, 0, 2.4f, 0, 2.4f, 3.2f, 6.2f, 3.2f, 8, 5, 8, 8.2f, 6.2f, 10, 0, 10),
                P(2.4f, 5.4f, 5, 5.4f, 5.6f, 6, 5.6f, 7.2f, 5, 7.8f, 2.4f, 7.8f)
            },
            ['R'] = new[]
            {
                P(0, 0, 2.4f, 0, 2.4f, 3.3f, 3.7f, 3.3f, 5.4f, 0, 8.1f, 0, 6.2f, 3.7f, 8, 5.3f, 8, 8.2f,
                    6.2f, 10, 0, 10),
                P(2.4f, 5.4f, 5, 5.4f, 5.6f, 6, 5.6f, 7.2f, 5, 7.8f, 2.4f, 7.8f)
            },
            ['T'] = new[] { P(2.8f, 0, 5.2f, 0, 5.2f, 7.7f, 8, 7.7f, 8, 10, 0, 10, 0, 7.7f, 2.8f, 7.7f) },
            ['U'] = new[]
            {
                P(2, 0, 6, 0, 8, 2, 8, 10, 5.6f, 10, 5.6f, 3.1f, 4.8f, 2.3f, 3.2f, 2.3f, 2.4f, 3.1f,
                    2.4f, 10, 0, 10, 0, 2)
            }
        };

        private static Vector2[] P(params float[] coordinates)
        {
            var points = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]);
            }

            return points;
        }

        /// <summary>An image that filled outlines are drawn on with smooth edges. The origin is bottom left.</summary>
        private sealed class Canvas
        {
            private const int Samples = 8;

            private readonly Color[] _pixels;

            public Canvas(int width, int height, Color background)
            {
                Width = width;
                Height = height;
                _pixels = new Color[width * height];
                Array.Fill(_pixels, background);
            }

            public int Width { get; }

            public int Height { get; }

            public void Rectangle(float x, float y, float width, float height, Color color)
            {
                Fill(color, new[]
                {
                    new Vector2(x, y), new Vector2(x + width, y),
                    new Vector2(x + width, y + height), new Vector2(x, y + height)
                });
            }

            /// <summary>A straight stroke with round ends, so joined strokes have no notches.</summary>
            public void Line(Vector2 from, Vector2 to, float thickness, Color color)
            {
                Vector2 along = to - from;
                float heading = Mathf.Atan2(along.y, along.x);
                var outline = new Vector2[18];
                for (int i = 0; i < 9; i++)
                {
                    float turn = i * Mathf.PI / 8f;
                    outline[i] = On(to, thickness * 0.5f, heading - Mathf.PI * 0.5f + turn);
                    outline[i + 9] = On(from, thickness * 0.5f, heading + Mathf.PI * 0.5f + turn);
                }

                Fill(color, outline);
            }

            /// <summary>
            /// Fills the area inside an odd number of the contours, so a second
            /// contour inside the first is a hole. Each row is cut into thin
            /// slices and each slice covers its pixels by exact width.
            /// </summary>
            public void Fill(Color color, params Vector2[][] contours)
            {
                float bottom = float.MaxValue;
                float top = float.MinValue;
                foreach (Vector2 point in contours[0])
                {
                    bottom = Mathf.Min(bottom, point.y);
                    top = Mathf.Max(top, point.y);
                }

                var coverage = new float[Width];
                var crossings = new List<float>();
                int last = Mathf.Min(Height - 1, Mathf.FloorToInt(top));
                for (int row = Mathf.Max(0, Mathf.FloorToInt(bottom)); row <= last; row++)
                {
                    Array.Clear(coverage, 0, Width);
                    for (int slice = 0; slice < Samples; slice++)
                    {
                        FindCrossings(contours, row + (slice + 0.5f) / Samples, crossings);
                        for (int i = 0; i + 1 < crossings.Count; i += 2)
                        {
                            Cover(coverage, crossings[i], crossings[i + 1]);
                        }
                    }

                    for (int x = 0; x < Width; x++)
                    {
                        if (coverage[x] > 0f)
                        {
                            int index = row * Width + x;
                            _pixels[index] = Color.Lerp(_pixels[index], color, coverage[x]);
                        }
                    }
                }
            }

            private static void FindCrossings(Vector2[][] contours, float y, List<float> crossings)
            {
                crossings.Clear();
                foreach (Vector2[] contour in contours)
                {
                    for (int i = 0; i < contour.Length; i++)
                    {
                        Vector2 a = contour[i];
                        Vector2 b = contour[(i + 1) % contour.Length];
                        if (a.y <= y != b.y <= y)
                        {
                            crossings.Add(a.x + (y - a.y) / (b.y - a.y) * (b.x - a.x));
                        }
                    }
                }

                crossings.Sort();
            }

            private void Cover(float[] coverage, float from, float to)
            {
                from = Mathf.Max(0f, from);
                to = Mathf.Min(Width, to);
                for (int x = Mathf.FloorToInt(from); x < to; x++)
                {
                    coverage[x] += Mathf.Max(0f, Mathf.Min(to, x + 1f) - Mathf.Max(from, x)) / Samples;
                }
            }

            public Texture2D ToTexture()
            {
                var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                texture.SetPixels(_pixels);
                texture.Apply();
                return texture;
            }
        }
    }
}
