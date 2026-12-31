using System.Collections.Generic;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Lets other cars pass through a car that has just been reset, so one that
    /// arrives before the player can move does not knock it away. Each car turns
    /// solid again after a moment, once it is clear.
    /// </summary>
    public sealed class ResetGhost : MonoBehaviour
    {
        /// <summary>How long a reset car is protected at least.</summary>
        public const float MinimumSeconds = 2.5f;

        private readonly List<Collider> _ghosted = new List<Collider>();
        private Collider _collider;
        private float _remaining;

        /// <summary>Stops the given cars colliding with this one until they are clear.</summary>
        public void Begin(IReadOnlyList<CarController> others)
        {
            End();
            _collider = GetComponent<Collider>();
            _remaining = MinimumSeconds;

            foreach (CarController other in others)
            {
                Collider theirs = other.GetComponent<Collider>();
                Physics.IgnoreCollision(_collider, theirs, true);
                _ghosted.Add(theirs);
            }

            enabled = true;
        }

        /// <summary>Makes every car solid again at once.</summary>
        public void End()
        {
            foreach (Collider other in _ghosted)
            {
                if (other != null)
                {
                    Physics.IgnoreCollision(_collider, other, false);
                }
            }

            _ghosted.Clear();
            enabled = false;
        }

        private void FixedUpdate()
        {
            _remaining -= Time.fixedDeltaTime;
            if (_remaining > 0f)
            {
                return;
            }

            for (int i = _ghosted.Count - 1; i >= 0; i--)
            {
                Collider other = _ghosted[i];
                if (other != null)
                {
                    Vector3 offset = transform.InverseTransformPoint(other.transform.position);
                    if (Mathf.Abs(offset.x) < ResetSpot.ClearLateral &&
                        Mathf.Abs(offset.z) < ResetSpot.ClearLongitudinal)
                    {
                        continue;
                    }

                    Physics.IgnoreCollision(_collider, other, false);
                }

                _ghosted.RemoveAt(i);
            }

            enabled = _ghosted.Count > 0;
        }
    }
}
