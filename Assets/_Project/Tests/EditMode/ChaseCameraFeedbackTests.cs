using System;
using NUnit.Framework;
using Unbounded.App;

namespace Unbounded.Tests.EditMode
{
    /// <summary>
    /// The chase camera's drift feedback is pure, so its feel is tested here
    /// without a scene. The camera reads only a slip angle and a speed.
    /// </summary>
    public sealed class ChaseCameraFeedbackTests
    {
        private const float Step = 1f / 60f;

        private static ChaseCameraFeedback Feedback() =>
            new ChaseCameraFeedback(ChaseCameraFeedback.Settings.Default);

        [Test]
        public void NormalCorneringLeavesTheCameraLevel()
        {
            ChaseCameraFeedback feedback = Feedback();

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(8f, 30f, Step);
            }

            Assert.That(feedback.LeanAngle, Is.EqualTo(0f).Within(0.01f),
                "A slip below the drift threshold must leave the camera exactly level.");
        }

        [Test]
        public void SpeedAloneNeverLeansTheCamera()
        {
            ChaseCameraFeedback feedback = Feedback();

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(0f, 60f, Step);
            }

            Assert.That(feedback.LeanAngle, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void DriftLeansTheCameraAndItEasesBackWhenTheDriftEnds()
        {
            ChaseCameraFeedback feedback = Feedback();

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(35f, 30f, Step);
            }

            float leaned = feedback.LeanAngle;
            Assert.That(Math.Abs(leaned), Is.GreaterThan(4f),
                "A drift should roll the camera enough to read.");

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(2f, 30f, Step);
            }

            Assert.That(Math.Abs(feedback.LeanAngle), Is.LessThan(0.1f),
                "The camera must level out once the car stops drifting.");
        }

        [Test]
        public void LeanIsDampedRatherThanFollowingOneSlipSample()
        {
            ChaseCameraFeedback feedback = Feedback();

            feedback.Step(35f, 30f, Step);
            float firstFrame = feedback.LeanAngle;

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(35f, 30f, Step);
            }

            Assert.That(firstFrame, Is.GreaterThan(0f),
                "The lean should start moving on the first drifting frame.");
            Assert.That(firstFrame, Is.LessThan(Math.Abs(feedback.LeanAngle) * 0.5f),
                "Damping must stop the camera snapping to a single sample.");
        }

        [Test]
        public void LeanNeedsSpeedAsWellAsSlip()
        {
            ChaseCameraFeedback feedback = Feedback();

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(40f, 5f, Step);
            }

            Assert.That(feedback.LeanAngle, Is.EqualTo(0f).Within(0.01f),
                "A nearly stopped car must not lean the camera.");
        }

        [Test]
        public void LeanFollowsTheSlipDirection()
        {
            ChaseCameraFeedback right = Feedback();
            ChaseCameraFeedback left = Feedback();

            for (int i = 0; i < 120; i++)
            {
                right.Step(35f, 30f, Step);
                left.Step(-35f, 30f, Step);
            }

            Assert.That(right.LeanAngle, Is.GreaterThan(4f));
            Assert.That(left.LeanAngle, Is.LessThan(-4f));
            Assert.That(right.LeanAngle, Is.EqualTo(-left.LeanAngle).Within(0.01f),
                "The two sides of a drift must read symmetrically.");
        }

        [Test]
        public void InADriftTheViewFollowsTheTravelAndTheCarSwingsOut()
        {
            ChaseCameraFeedback feedback = Feedback();
            for (int i = 0; i < 60; i++)
            {
                feedback.StepView(-27f, 25f, 0f, Step);
            }

            // A right-hand drift: the travel is to the left of the nose, and aiming
            // to the right of the car puts the car on the left, outside the corner.
            Assert.That(feedback.ViewAngle, Is.EqualTo(-27f).Within(0.1f));
            Assert.That(feedback.InsideAim, Is.InRange(0.6f, 1.4f));

            for (int i = 0; i < 48; i++)
            {
                feedback.StepView(0f, 25f, 0f, Step);
            }

            Assert.That(feedback.ViewAngle, Is.Zero.Within(0.5f), "The view must come back quickly.");
            Assert.That(feedback.InsideAim, Is.Zero.Within(0.05f));
        }

        [Test]
        public void TheViewHoldsStillWhileTheNoseSwings()
        {
            ChaseCameraFeedback feedback = Feedback();
            float nose = 0f;
            float furthest = 0f;
            for (int i = 0; i < 40; i++)
            {
                float next = Math.Min(27f, i * 1.35f);
                feedback.StepView(next - 27f, 25f, i == 0 ? 0f : -(next - nose), Step);
                nose = next;
                if (i > 20)
                {
                    furthest = Math.Max(furthest, Math.Abs(27f - nose + feedback.ViewAngle));
                }
            }

            Assert.That(furthest, Is.LessThan(1f), "The view must stay on the travel while the nose comes back.");
        }

        [Test]
        public void TheViewStaysBehindACarThatReversesOrIsKnockedSideways()
        {
            ChaseCameraFeedback feedback = Feedback();
            for (int i = 0; i < 60; i++)
            {
                feedback.StepView(170f, -5f, 0f, Step);
                Assert.That(feedback.ViewAngle, Is.Zero);
            }

            for (int i = 0; i < 60; i++)
            {
                feedback.StepView(85f, 9f, 0f, Step);
            }

            Assert.That(feedback.ViewAngle, Is.LessThan(40f), "The camera must never end up beside the car.");
        }

        [Test]
        public void FieldOfViewWidensWithSpeedAndReturnsAtRest()
        {
            ChaseCameraFeedback feedback = Feedback();
            float baseFieldOfView = ChaseCameraFeedback.Settings.Default.BaseFieldOfView;

            for (int i = 0; i < 120; i++)
            {
                feedback.Step(0f, 0f, Step);
            }

            Assert.That(feedback.FieldOfView, Is.EqualTo(baseFieldOfView).Within(0.01f),
                "The lens must sit at its base angle when the car is at rest.");

            for (int i = 0; i < 180; i++)
            {
                feedback.Step(0f, 60f, Step);
            }

            Assert.That(feedback.FieldOfView, Is.GreaterThan(baseFieldOfView + 8f),
                "Speed must widen the lens enough to feel.");

            for (int i = 0; i < 300; i++)
            {
                feedback.Step(0f, 0f, Step);
            }

            Assert.That(feedback.FieldOfView, Is.EqualTo(baseFieldOfView).Within(0.1f),
                "The lens must return to its base angle at rest.");
        }

        [Test]
        public void FieldOfViewIsDamped()
        {
            ChaseCameraFeedback feedback = Feedback();
            float baseFieldOfView = ChaseCameraFeedback.Settings.Default.BaseFieldOfView;

            feedback.Step(0f, 60f, Step);

            Assert.That(feedback.FieldOfView, Is.GreaterThan(baseFieldOfView),
                "The lens should start opening on the first fast frame.");
            Assert.That(feedback.FieldOfView, Is.LessThan(baseFieldOfView + 7f),
                "A single frame must not snap the lens to its widest.");
        }

        [Test]
        public void NitroOpensTheLensALittleMoreAndEasesBack()
        {
            ChaseCameraFeedback plain = Feedback();
            ChaseCameraFeedback nitro = Feedback();
            float widestStep = 0f;

            for (int i = 0; i < 360; i++)
            {
                float before = nitro.FieldOfView - plain.FieldOfView;
                plain.Step(0f, 50f, Step);
                nitro.Step(0f, 50f, Step, i < 180);
                float push = nitro.FieldOfView - plain.FieldOfView;
                widestStep = Math.Max(widestStep, Math.Abs(push - before));

                if (i == 179)
                {
                    Assert.That(push, Is.InRange(3f, 6f), "Nitro must be felt, but stay a small push.");
                }
            }

            Assert.That(nitro.FieldOfView, Is.EqualTo(plain.FieldOfView).Within(0.1f),
                "The lens must come back once the burst ends.");
            Assert.That(widestStep, Is.LessThan(0.5f), "The push must ease in and out, not jump.");
        }

        [Test]
        public void TheRushIsFullOnNitroFaintAtTopSpeedAndGoneInCorners()
        {
            ChaseCameraFeedback corner = Feedback();
            ChaseCameraFeedback top = Feedback();
            ChaseCameraFeedback nitro = Feedback();
            for (int i = 0; i < 180; i++)
            {
                corner.Step(0f, 25f, Step);
                top.Step(0f, 60f, Step);
                nitro.Step(0f, 45f, Step, true);
            }

            Assert.That(corner.Rush, Is.Zero);
            Assert.That(top.Rush, Is.InRange(0.15f, 0.4f));
            Assert.That(nitro.Rush, Is.GreaterThan(0.95f));
        }
    }
}
