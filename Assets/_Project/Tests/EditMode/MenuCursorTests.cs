using NUnit.Framework;
using Unbounded.App;
using UnityEngine;

namespace Unbounded.Tests.EditMode
{
    public sealed class MenuCursorTests
    {
        [Test]
        public void AMenuThatWrapsGoesFromTheFirstRowToTheLast()
        {
            var cursor = new MenuCursor(4);
            Push(cursor, Vector2.left);
            Assert.That(cursor.Row, Is.EqualTo(3));
            Push(cursor, Vector2.right);
            Assert.That(cursor.Row, Is.Zero);
        }

        [Test]
        public void AMenuThatDoesNotWrapStopsAtItsEnds()
        {
            var cursor = new MenuCursor(4, false);
            Push(cursor, Vector2.left);
            Assert.That(cursor.Row, Is.Zero);
            for (int i = 0; i < 6; i++)
            {
                Push(cursor, Vector2.right);
            }

            Assert.That(cursor.Row, Is.EqualTo(3));
            Push(cursor, Vector2.left);
            Assert.That(cursor.Row, Is.EqualTo(2));
        }

        private static void Push(MenuCursor cursor, Vector2 direction)
        {
            cursor.Step(direction, 0.02f);
            cursor.Step(Vector2.zero, 0.02f);
        }
    }
}
