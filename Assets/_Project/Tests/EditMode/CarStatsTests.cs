using System;
using System.Linq;
using NUnit.Framework;
using Unbounded.AI;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Vehicle;

namespace Unbounded.Tests.EditMode
{
    /// <summary>Holds each car to its stats, by driving it in a straight line.</summary>
    public sealed class CarStatsTests
    {
        private const float Mass = 1200f;
        private const float LinearDamping = 0.02f;
        private const float Step = 0.005f;
        private const float Hundred = 100f / 3.6f;

        [Test]
        public void TheEngineAndDragGiveTheAccelerationAndTopSpeedTheStatsSay(
            [Range(0, 5)] int body)
        {
            CarStats car = CarStats.For(new CarChoice(body, 0));
            (float toHundred, float top) = Launch(car.ToHandling());
            (float usualToHundred, float usualTop) = Launch(HandlingConfig.Default);

            Assert.That(usualToHundred / toHundred, Is.EqualTo(car.Acceleration).Within(0.01f));
            Assert.That(top / usualTop, Is.EqualTo(car.TopSpeed).Within(0.01f));
        }

        [Test]
        public void TheNitroLastsPushesAndRefillsAsTheStatsSay([Range(0, 5)] int body)
        {
            CarStats car = CarStats.For(new CarChoice(body, 0));
            HandlingConfig usual = HandlingConfig.Default;
            var model = new ArcadeHandlingModel(car.ToHandling());
            var motion = new VehicleMotion { ForwardSpeed = 30f };

            float without = model.Step(motion, new HandlingInput { Throttle = 1f }, Step).DriveForce;
            float with = model.Step(motion, new HandlingInput { Throttle = 1f, Nitro = true }, Step).DriveForce;
            float usualPush = usual.NitroForce * (1f - 30f / usual.NitroTopSpeed);
            Assert.That((with - without) / usualPush,
                Is.EqualTo(car.NitroPower).Within(0.02f));

            model.ResetNitro();
            float lasted = 0f;
            while (model.NitroCharge > 0f && lasted < 20f)
            {
                model.Step(motion, new HandlingInput { Throttle = 1f, Nitro = true }, Step);
                lasted += Step;
            }

            float refilled = -usual.NitroRechargeDelay;
            while (model.NitroCharge < 1f && refilled < 60f)
            {
                model.Step(motion, default, Step);
                refilled += Step;
            }

            Assert.That(lasted / usual.NitroDuration, Is.EqualTo(car.NitroTank).Within(0.01f));
            Assert.That(usual.NitroRechargeSeconds / refilled, Is.EqualTo(car.NitroRefill).Within(0.01f));
        }

        [Test]
        public void EveryCarIsAheadOfMostInSomethingAndBehindMostInSomethingElse([Range(0, 5)] int body)
        {
            CarStats car = CarStats.For(new CarChoice(body, 0));
            int[] better = Enumerable.Range(0, CarStats.Count)
                .Select(stat => Enumerable.Range(0, CarChoice.Bodies.Count)
                    .Count(other => CarStats.For(new CarChoice(other, 0)).Get(stat) > car.Get(stat)))
                .ToArray();

            Assert.That(better.Min(), Is.LessThan(2), "It needs something it is good at.");
            Assert.That(better.Max(), Is.GreaterThan(2), "It needs something it is bad at.");
        }

        [Test]
        public void TheFastestCarIsFarFasterThanTheSlowest()
        {
            float[] tops = Enumerable.Range(0, CarChoice.Bodies.Count)
                .Select(body => Launch(CarStats.For(new CarChoice(body, 0)).ToHandling()).Top * 3.6f).ToArray();

            Assert.That(tops.Max() - tops.Min(), Is.GreaterThan(75f), "In km/h, without Nitro.");
            Assert.That(tops[0], Is.EqualTo(tops.Max()), "The Velarca is the fastest.");
            Assert.That(tops[5], Is.EqualTo(tops.Min()), "The Picco is the slowest.");
        }

        [Test]
        public void TheBetterACarHandlesTheLessSpeedItsDriftCosts()
        {
            CarStats[] byHandling = Enumerable.Range(0, CarChoice.Bodies.Count)
                .Select(body => CarStats.For(new CarChoice(body, 0)))
                .OrderByDescending(car => car.Handling).ToArray();
            float[] lost = byHandling.Select(car => LostInADrift(car.ToHandling()) * 3.6f).ToArray();

            TestContext.WriteLine(string.Join(", ", lost.Select(speed => speed.ToString("0.0"))));
            Assert.That(lost, Is.Ordered);
            Assert.That(lost.Last() - lost.First(), Is.GreaterThan(15f), "In km/h: enough to see on the HUD.");
        }

        [Test]
        public void TheBestCarFillsABarAndTheWorstStillShowsSome([Range(0, CarStats.Count - 1)] int stat)
        {
            CarStats[] byStat = Enumerable.Range(0, CarChoice.Bodies.Count)
                .Select(body => CarStats.For(new CarChoice(body, 0)))
                .OrderBy(car => car.Get(stat)).ToArray();

            Assert.That(byStat.Select(car => car.Bar(stat)), Is.Ordered);
            Assert.That(byStat.First().Bar(stat), Is.InRange(0.1f, 0.3f));
            Assert.That(byStat.Last().Bar(stat), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(CarStats.Names.Count, Is.EqualTo(CarStats.Count));
        }

        [Test]
        public void EachOpponentDrivesAnotherCarAndKnowsWhatItCanDo()
        {
            CarChoice[] cars = Enumerable.Range(0, RaceGrid.OpponentCount).Select(RaceGrid.CarFor).ToArray();
            Assert.That(cars.Select(car => car.Body), Is.EqualTo(Enumerable.Range(1, CarChoice.Bodies.Count - 1)));

            for (int slot = 0; slot < cars.Length; slot++)
            {
                AiConfig driver = RaceGrid.DriverFor(slot);
                CarStats car = CarStats.For(cars[slot]);
                Assert.That(driver.TopSpeed / AiConfig.Default.TopSpeed, Is.EqualTo(car.TopSpeed).Within(1e-4f));
                Assert.That(driver.LateralAccelerationBudget / AiConfig.Default.LateralAccelerationBudget,
                    Is.EqualTo(car.Handling).Within(1e-4f));
            }
        }

        /// <summary>Speed lost in three seconds of turning from 120 km/h, drifting nearly all the way.</summary>
        private static float LostInADrift(HandlingConfig config)
        {
            const float start = 120f / 3.6f;
            const float step = 1f / 50f;
            var model = new ArcadeHandlingModel(config);
            var motion = new VehicleMotion { ForwardSpeed = start };
            for (int i = 0; i < 150; i++)
            {
                bool tap = i >= 10 && i < 15;
                HandlingForces forces = model.Step(motion, new HandlingInput
                {
                    Steer = 1f,
                    Throttle = 1f,
                    Brake = tap ? 1f : 0f,
                    Drift = tap
                }, step);
                motion.YawRate += forces.YawAcceleration * step;
                float forward = motion.ForwardSpeed + forces.DriveForce / Mass * step;
                float lateral = motion.LateralSpeed + forces.LateralForce / Mass * step;
                float turned = motion.YawRate * step;
                motion.ForwardSpeed = forward * MathF.Cos(turned) + lateral * MathF.Sin(turned);
                motion.LateralSpeed = lateral * MathF.Cos(turned) - forward * MathF.Sin(turned);
            }

            Assert.That(model.IsDrifting, Is.True);
            return start - MathF.Sqrt(motion.ForwardSpeed * motion.ForwardSpeed + motion.LateralSpeed * motion.LateralSpeed);
        }

        private static (float ToHundred, float Top) Launch(HandlingConfig config)
        {
            var model = new ArcadeHandlingModel(config);
            var motion = new VehicleMotion();
            float toHundred = 0f;
            for (float time = 0f; time < 90f; time += Step)
            {
                float drive = model.Step(motion, new HandlingInput { Throttle = 1f }, Step).DriveForce;
                motion.ForwardSpeed = (motion.ForwardSpeed + drive / Mass * Step) * (1f - LinearDamping * Step);
                if (motion.ForwardSpeed < Hundred)
                {
                    toHundred = time + Step;
                }
            }

            return (toHundred, motion.ForwardSpeed);
        }
    }
}
