using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The Road repeats its texture along the Track, so anything painted down
    /// the texture's edges becomes a stripe across the Road.
    /// </summary>
    public sealed class RoadSurfaceTests
    {
        private const string AsphaltMaterial = "Assets/_Project/Art/Materials/Asphalt.mat";

        private Material _asphalt;
        private float[] _columns;

        [SetUp]
        public void SetUp()
        {
            _asphalt = AssetDatabase.LoadAssetAtPath<Material>(AsphaltMaterial);
            _columns = ColumnBrightness(AssetDatabase.GetAssetPath(_asphalt.GetTexture("_BaseMap")));
        }

        [Test]
        public void TheAsphaltHasNoPaintedColumns()
        {
            float median = _columns.OrderBy(value => value).ElementAt(_columns.Length / 2);

            Assert.That(_columns.Max(), Is.LessThan(median * 1.5f),
                "A bright column is a painted line, which stripes across the Road.");
        }

        [Test]
        public void TheAsphaltRepeatsWithoutASeam()
        {
            float largestStep = 0f;
            for (int i = 1; i < _columns.Length; i++)
            {
                largestStep = Mathf.Max(largestStep, Mathf.Abs(_columns[i] - _columns[i - 1]));
            }

            float wrapStep = Mathf.Abs(_columns[0] - _columns[_columns.Length - 1]);

            Assert.That(wrapStep, Is.LessThanOrEqualTo(largestStep),
                "The step where the texture repeats should be no larger than the grain's own.");
        }

        [Test]
        public void TheAsphaltIsNotCropped()
        {
            Assert.That(_asphalt.GetTextureScale("_BaseMap"), Is.EqualTo(Vector2.one));
            Assert.That(_asphalt.GetTextureOffset("_BaseMap"), Is.EqualTo(Vector2.zero));
        }

        private static float[] ColumnBrightness(string path)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));
            Color[] pixels = texture.GetPixels();
            int width = texture.width;
            int height = texture.height;
            Object.DestroyImmediate(texture);

            var columns = new float[width];
            for (int i = 0; i < pixels.Length; i++)
            {
                columns[i % width] += pixels[i].grayscale / height;
            }

            return columns;
        }
    }
}
