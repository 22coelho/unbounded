using System;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Decides when each car stops once the player has finished. An opponent
    /// still racing drives on to its own finish. After that it stops as soon as
    /// it would not run into a car that has already stopped, and no car that is
    /// still racing is right behind it; until then it drives on round them.
    /// </summary>
    public sealed class FinishParking
    {
        /// <summary>Metres a car leaves to the stopped car ahead, on top of its own stopping distance.</summary>
        private const float Room = 25f;

        /// <summary>
        /// Stopping distance per speed squared. The controlled stop needs 46 m
        /// from 35 m/s and 105 m from 55 m/s.
        /// </summary>
        private const float StoppingDistance = 0.038f;

        /// <summary>Metres within which a car still racing counts as right behind.</summary>
        private const float FollowingDistance = 60f;

        /// <summary>Metres to the side within which two cars stopping together would end up in each other.</summary>
        private const float SameLane = 2.6f;

        private readonly bool[] _parked;
        private readonly bool[] _parking;

        public FinishParking(int cars)
        {
            _parked = new bool[cars];
            _parking = new bool[cars];
        }

        /// <summary>Whether a car has been told to stop.</summary>
        public bool IsParked(int car) => _parked[car];

        /// <summary>Ready for the next Race.</summary>
        public void Reset() => Array.Clear(_parked, 0, _parked.Length);

        /// <summary>
        /// One look at the field. The arrays are in field order: metres along the
        /// Track, metres to the right of its Centreline, metres per second, and whether the car has finished. A car that
        /// is not there has a distance that is not a number. The player comes
        /// first and stops at the finish whatever is around: nobody drives it.
        /// </summary>
        public void Step(float[] distances, float[] laterals, float[] speeds, bool[] finished, float lapLength)
        {
            _parked[0] |= finished[0];

            // Opponents that finish together stop together, so all are decided first.
            // Only one right behind another, in the same lane, drives on round it.
            for (int car = 0; car < _parked.Length; car++)
            {
                _parking[car] = _parked[car] ||
                                finished[car] && MayStop(car, distances, laterals, speeds, finished, lapLength);
            }

            Array.Copy(_parking, _parked, _parked.Length);
        }

        private bool MayStop(int car, float[] distances, float[] laterals, float[] speeds, bool[] finished, float lapLength)
        {
            float needed = Room + StoppingDistance * speeds[car] * speeds[car];
            for (int other = 0; other < _parked.Length; other++)
            {
                if (other == car)
                {
                    continue;
                }

                float ahead = Mathf.Repeat(distances[other] - distances[car], lapLength);
                if (_parked[other] ? ahead < needed : !finished[other] && lapLength - ahead < FollowingDistance)
                {
                    return false;
                }

                if (finished[other] && ahead < Room && Mathf.Abs(laterals[other] - laterals[car]) < SameLane)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
