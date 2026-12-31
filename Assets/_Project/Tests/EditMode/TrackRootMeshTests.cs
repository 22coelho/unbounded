using System.Linq;
using NUnit.Framework;
using Unbounded.Track;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The generated meshes share the kit's Lit shader in a built player, so
    /// they have to carry every vertex attribute that shader reads.
    /// </summary>
    public sealed class TrackRootMeshTests
    {
        private GameObject _trackObject;

        [SetUp]
        public void SetUp()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/Materials/Kerb.mat");

            _trackObject = new GameObject("Track");
            _trackObject.AddComponent<TrackRoot>().Configure(
                TrackLayout.Default(), TrackShape.Default,
                material, material, material, material, null, material);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_trackObject);
        }

        [Test]
        public void EveryGeneratedMeshCarriesTangents()
        {
            Mesh[] meshes = _trackObject.GetComponentsInChildren<MeshFilter>()
                .Select(filter => filter.sharedMesh)
                .ToArray();

            Assert.That(meshes, Has.Length.EqualTo(5));
            foreach (Mesh mesh in meshes)
            {
                Assert.That(mesh.HasVertexAttribute(VertexAttribute.Tangent), Is.True,
                    mesh.name + " has no tangents, so a built player shades it with another mesh's layout.");
            }
        }
    }
}
