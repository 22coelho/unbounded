using System.Collections.Generic;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    /// <summary>The choice of car and colour, and the menu it is made in.</summary>
    public sealed class CarChoiceTests
    {
        [Test]
        public void TheDefaultIsTheTealVelarca()
        {
            Assert.That(CarChoice.Default.BodyName, Is.EqualTo("VELARCA"));
            Assert.That(CarChoice.Default.PaintName, Is.EqualTo("TEAL"));
            Assert.That((Color32)CarChoice.Default.Color, Is.EqualTo(new Color32(0x1F, 0xBE, 0xB0, 0xFF)));
        }

        [TestCase(-1, 0)]
        [TestCase(99, 0)]
        [TestCase(int.MinValue, int.MaxValue)]
        [TestCase(int.MaxValue, int.MinValue)]
        public void AChoiceThatDoesNotExistIsTheDefault(int body, int paint)
        {
            Assert.That(new CarChoice(body, paint), Is.EqualTo(CarChoice.Default));
        }

        [Test]
        public void SteppingVisitsEveryChoiceAndComesRound()
        {
            var bodies = new HashSet<string>();
            var paints = new HashSet<string>();
            CarChoice choice = CarChoice.Default;
            for (int i = 0; i < CarChoice.Bodies.Count; i++)
            {
                bodies.Add(choice.BodyName);
                choice = choice.StepBody(1);
            }

            for (int i = 0; i < CarChoice.PaintCount; i++)
            {
                paints.Add(choice.PaintName);
                choice = choice.StepPaint(1);
            }

            Assert.That(choice, Is.EqualTo(CarChoice.Default));
            Assert.That(bodies.Count, Is.EqualTo(CarChoice.Bodies.Count));
            Assert.That(paints.Count, Is.EqualTo(CarChoice.PaintCount));
            Assert.That(choice.StepBody(-1).Body, Is.EqualTo(CarChoice.Bodies.Count - 1));
            Assert.That(choice.StepPaint(-1).Paint, Is.EqualTo(CarChoice.PaintCount - 1));
        }

        [Test]
        public void AValueRepeatsWhileHeld()
        {
            var cursor = new MenuCursor(3);
            int steps = 0;
            for (int i = 0; i < 100; i++)
            {
                steps += cursor.Step(Vector2.up, 0.01f);
            }

            Assert.That(steps, Is.InRange(6, 8));
        }

        [Test]
        public void ThePushThatSelectsARowDoesNotActOnIt()
        {
            var cursor = new MenuCursor(3);
            Assert.That(cursor.Step(new Vector2(-0.7f, 0.7f), 0.01f), Is.Zero);
            Assert.That(cursor.Row, Is.EqualTo(2), "Left from the first tile goes to the last.");
            Assert.That(cursor.Step(Vector2.up, 1f), Is.Zero, "The same push rolled upwards.");
            cursor.Step(Vector2.zero, 0.01f);
            Assert.That(cursor.Step(Vector2.down, 0.01f), Is.EqualTo(-1));
        }
    }
}
