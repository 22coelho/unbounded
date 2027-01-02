using System.Collections.Generic;
using Unbounded.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Unbounded.Track
{
    /// <summary>
    /// Builds the scenery of a Track when its scene opens, like the Road itself.
    /// The scene keeps only which Track it is and one material for each
    /// <see cref="SceneryPart"/>, so it stays small, and what stands beside the
    /// Road can never be out of step with the layout.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-50)]
    public sealed class TrackScenery : MonoBehaviour
    {
        /// <summary>The ground reaches this far from the middle of the map.</summary>
        private const float GroundSize = 9000f;

        [SerializeField] private TrackRoot _track;
        [SerializeField] private int _choice;
        [SerializeField] private Material[] _materials = new Material[0];
        [SerializeField] private PhysicsMaterial _groundPhysics;

        private readonly List<Mesh> _meshes = new List<Mesh>();
        private GameObject _generated;

        /// <summary>Wires the scenery when the scene is built from the editor.</summary>
        /// <param name="materials">One for each <see cref="SceneryPart"/>, in order. A part this Track has none of may be null.</param>
        public void Configure(TrackRoot track, TrackChoice choice, Material[] materials, PhysicsMaterial groundPhysics)
        {
            _track = track;
            _choice = choice.Index;
            _materials = materials;
            _groundPhysics = groundPhysics;
            Rebuild();
        }

        /// <summary>The scenery of a Track, or null for the first one, whose scene holds its own.</summary>
        public static ScenerySite Create(TrackChoice choice, TrackPath path, TrackShape shape)
        {
            if (choice.Equals(TrackChoice.GreenValley))
            {
                return null;
            }

            var site = new ScenerySite(path, shape, 4177 + choice.Index);
            site.ReserveFurniture(choice);
            site.AddCrowd();
            if (choice.Equals(TrackChoice.NeonHarbour))
            {
                NeonHarbourScenery.Build(site);
            }
            else if (choice.Equals(TrackChoice.RedCanyon))
            {
                RedCanyonScenery.Build(site);
            }
            else if (choice.Equals(TrackChoice.FrostPass))
            {
                FrostPassScenery.Build(site);
            }
            else
            {
                PalmCoastScenery.Build(site);
            }

            return site;
        }

        private void OnEnable() => Rebuild();

        private void OnDisable() => Clear();

        private void Rebuild()
        {
            Clear();
            if (_track == null)
            {
                return;
            }

            if (_track.Path == null)
            {
                _track.Rebuild();
            }

            ScenerySite site = _track.Path != null ? Create(new TrackChoice(_choice), _track.Path, _track.Shape) : null;
            if (site == null)
            {
                return;
            }

            _generated = new GameObject("Generated Scenery") { hideFlags = HideFlags.DontSave };
            _generated.transform.SetParent(transform, false);

            // The ground is flat, and a box is the cheapest thing to stand on.
            var ground = _generated.AddComponent<BoxCollider>();
            ground.center = new Vector3(0f, -1f, 0f);
            ground.size = new Vector3(GroundSize, 2f, GroundSize);
            ground.sharedMaterial = _groundPhysics;

            foreach (SceneryMesh.Chunk chunk in site.Mesh.Chunks)
            {
                Add(chunk);
            }
        }

        private void Add(SceneryMesh.Chunk chunk)
        {
            var mesh = new Mesh
            {
                name = "Scenery " + chunk.Part,
                hideFlags = HideFlags.DontSave,
                indexFormat = chunk.Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(chunk.Vertices);
            mesh.SetNormals(chunk.Normals);
            mesh.SetUVs(0, chunk.Uvs);
            if (chunk.Colors.Count == chunk.Vertices.Count)
            {
                mesh.SetColors(chunk.Colors);
            }

            // Lit reads tangents, as on the Road, but nothing here has a normal map.
            var tangents = new Vector4[chunk.Vertices.Count];
            for (int i = 0; i < tangents.Length; i++)
            {
                tangents[i] = new Vector4(1f, 0f, 0f, 1f);
            }

            mesh.SetTangents(tangents);
            mesh.SetTriangles(chunk.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            _meshes.Add(mesh);

            var part = new GameObject(chunk.Part.ToString()) { hideFlags = HideFlags.DontSave };
            part.transform.SetParent(_generated.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            int index = (int)chunk.Part;
            renderer.sharedMaterial = index < _materials.Length ? _materials[index] : null;
            bool flat = chunk.Part == SceneryPart.Ground || chunk.Part == SceneryPart.Shore ||
                        chunk.Part == SceneryPart.Water || chunk.Part == SceneryPart.LightPool ||
                        chunk.Part == SceneryPart.Glow;
            renderer.shadowCastingMode = flat ? ShadowCastingMode.Off : ShadowCastingMode.On;
            renderer.receiveShadows = chunk.Part != SceneryPart.LightPool;
        }

        private void Clear()
        {
            foreach (Mesh mesh in _meshes)
            {
                Discard(mesh);
            }

            _meshes.Clear();
            Discard(_generated);
            _generated = null;
        }

        private static void Discard(Object unwanted)
        {
            if (unwanted == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(unwanted);
            }
            else
            {
                DestroyImmediate(unwanted);
            }
        }
    }
}
