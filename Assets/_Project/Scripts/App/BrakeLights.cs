using System.Collections.Generic;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Lights a car's tail lamps while its driver holds the brake or the
    /// handbrake, whoever drives it. Every body the car carries is lit, so the
    /// chosen one always answers. The lamps swap between two shared materials.
    /// </summary>
    public sealed class BrakeLights : MonoBehaviour
    {
        /// <summary>
        /// Seconds the lamps outlast the brake. An opponent feathers the brake
        /// step by step, which would otherwise make them flicker.
        /// </summary>
        public const float HoldSeconds = 0.1f;

        [SerializeField] private CarController _car;
        [SerializeField] private Material _unlit;
        [SerializeField] private Material _lit;

        private readonly List<MeshRenderer> _lamps = new List<MeshRenderer>();
        private readonly List<Material> _slots = new List<Material>();
        private float _litUntil;

        /// <summary>Whether the tail lamps are lit.</summary>
        public bool AreLit { get; private set; }

        /// <summary>The parts that hold a tail lamp, on every body, for tests.</summary>
        public IReadOnlyList<MeshRenderer> Lamps => _lamps;

        /// <summary>What a lit lamp is drawn in, for tests.</summary>
        public Material LitMaterial => _lit;

        /// <summary>Wires the lights when the scene is built from the editor.</summary>
        public void Configure(CarController car, Material unlit, Material lit)
        {
            _car = car;
            _unlit = unlit;
            _lit = lit;
        }

        private void Awake()
        {
            foreach (MeshRenderer part in GetComponentsInChildren<MeshRenderer>(true))
            {
                part.GetSharedMaterials(_slots);
                if (_slots.Contains(_unlit))
                {
                    _lamps.Add(part);
                }
            }
        }

        private void Update()
        {
            // A paused picture stands still, lamps included.
            if (_car == null || Time.timeScale <= 0f)
            {
                return;
            }

            if (_car.IsBraking)
            {
                _litUntil = Time.time + HoldSeconds;
            }

            Show(_car.IsBraking || Time.time < _litUntil);
        }

        private void Show(bool lit)
        {
            if (lit == AreLit)
            {
                return;
            }

            AreLit = lit;
            Material from = lit ? _unlit : _lit;
            Material to = lit ? _lit : _unlit;
            foreach (MeshRenderer lamp in _lamps)
            {
                // Read again each time: a body's other slots can be repainted.
                lamp.GetSharedMaterials(_slots);
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i] == from)
                    {
                        _slots[i] = to;
                    }
                }

                lamp.SetSharedMaterials(_slots);
            }
        }
    }
}
