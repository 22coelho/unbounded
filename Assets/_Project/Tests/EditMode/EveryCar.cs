using System.Collections;
using System.Linq;
using Unbounded.Core;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The names of all the cars, for a fixture that must hold in each of them,
    /// and of the car their stats are measured against.
    /// </summary>
    public sealed class EveryCar : IEnumerable
    {
        private const string Reference = "REFERENCE";

        public IEnumerator GetEnumerator() => CarChoice.Bodies.Prepend(Reference).GetEnumerator();

        public static HandlingConfig Handling(string car) => car == Reference
            ? HandlingConfig.Default
            : CarStats.For(new CarChoice(CarChoice.Bodies.ToList().IndexOf(car), 0)).ToHandling();
    }
}
