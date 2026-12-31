using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Takes the cars that have finished out of the way of the rest. A car brakes
    /// hard after its finish, with others right behind it that may still be
    /// racing for a place, so they pass through it instead of running into it.
    /// Two cars that are both still racing collide as always.
    /// </summary>
    public sealed class FinishedCars
    {
        private readonly Collider[] _cars;
        private readonly bool[] _passable;

        /// <summary>The field in its order; a car that is not there may be null.</summary>
        public FinishedCars(Collider[] cars)
        {
            _cars = cars;
            _passable = new bool[cars.Length];
        }

        /// <summary>Lets every other car pass through this one from now on.</summary>
        public void LetThrough(int car)
        {
            if (!_passable[car])
            {
                _passable[car] = true;
                IgnoreOthers(car, true);
            }
        }

        /// <summary>Makes every car solid again, for the next Race.</summary>
        public void MakeSolid()
        {
            for (int car = 0; car < _cars.Length; car++)
            {
                if (_passable[car])
                {
                    _passable[car] = false;
                    IgnoreOthers(car, false);
                }
            }
        }

        private void IgnoreOthers(int car, bool ignore)
        {
            foreach (Collider other in _cars)
            {
                if (other != null && _cars[car] != null && other != _cars[car])
                {
                    Physics.IgnoreCollision(_cars[car], other, ignore);
                }
            }
        }
    }
}
