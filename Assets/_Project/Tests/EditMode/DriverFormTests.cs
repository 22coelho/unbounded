using NUnit.Framework;
using Unbounded.AI;
using Unbounded.App;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    public sealed class DriverFormTests
    {
        private const int Drivers = RaceGrid.OpponentCount;
        private const int Laps = 3;
        private const int Seeds = 200;

        [Test]
        public void ASeedAlwaysGivesTheSameForm()
        {
            for (int driver = 0; driver < Drivers; driver++)
            {
                for (int lap = 0; lap < Laps; lap++)
                {
                    Assert.That(DriverForm.For(42, driver, lap), Is.EqualTo(DriverForm.For(42, driver, lap)));
                }
            }
        }

        [Test]
        public void SeedsDriversAndLapsAllChangeTheForm()
        {
            float form = DriverForm.For(1, 0, 0);

            Assert.That(DriverForm.For(2, 0, 0), Is.Not.EqualTo(form));
            Assert.That(DriverForm.For(1, 1, 0), Is.Not.EqualTo(form));
            Assert.That(DriverForm.For(1, 0, 1), Is.Not.EqualTo(form));
        }

        [Test]
        public void FormStaysWithinItsRangeAndUsesIt()
        {
            float lowest = 0f;
            float highest = 0f;
            float total = 0f;
            for (int seed = -Seeds / 2; seed < Seeds / 2; seed++)
            {
                for (int driver = 0; driver < Drivers; driver++)
                {
                    float first = DriverForm.For(seed, driver, 0);
                    total += first;
                    for (int lap = 0; lap < Laps; lap++)
                    {
                        float form = DriverForm.For(seed, driver, lap);
                        lowest = Mathf.Min(lowest, form);
                        highest = Mathf.Max(highest, form);
                        Assert.That(Mathf.Abs(form - first), Is.LessThanOrEqualTo(2f * DriverForm.LapRange + 1e-6f),
                            "One Lap must not undo the form drawn for the Race.");
                    }
                }
            }

            Assert.That(highest, Is.LessThanOrEqualTo(DriverForm.Range).And.GreaterThan(DriverForm.Range * 0.9f));
            Assert.That(lowest, Is.GreaterThanOrEqualTo(-DriverForm.Range).And.LessThan(-DriverForm.Range * 0.9f));
            Assert.That(total / (Seeds * Drivers), Is.EqualTo(0f).Within(DriverForm.Range * 0.1f),
                "Form must not make the whole field quicker or slower.");
        }

        [Test]
        public void FormCanPutAnyTwoNeighbouringDriversInEitherOrder()
        {
            for (int slot = 1; slot < Drivers; slot++)
            {
                float gap = Mathf.Abs(RaceGrid.PaceFor(slot) - RaceGrid.PaceFor(slot - 1));
                Assert.That(gap, Is.LessThan(2f * DriverForm.RaceRange),
                    RaceGrid.NameFor(slot) + " could never change places with " + RaceGrid.NameFor(slot - 1) + ".");
            }
        }

        [Test]
        public void FormMovesTheDriversPaceButNotTheCatchUpCeiling()
        {
            AiConfig config = AiConfig.Default;
            var driver = new RacingLineFollower(config) { Form = 0.01f };

            Assert.That(driver.EffectivePace(0f), Is.EqualTo(config.Pace + 0.01f).Within(1e-5f));
            Assert.That(driver.EffectivePace(1000f),
                Is.EqualTo(Mathf.Min(config.Pace + 0.01f + config.CatchUpBoost, RacingLineFollower.CatchUpCeiling))
                    .Within(1e-5f));

            driver.Form = -0.01f;
            Assert.That(driver.EffectivePace(0f), Is.EqualTo(config.Pace - 0.01f).Within(1e-5f));
        }
    }
}
