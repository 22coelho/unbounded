using System.Collections.Generic;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// The authored Track, written as the corners between its straights. Each is
    /// the point where two straights would meet and the radius that rounds it
    /// off, so a corner's real radius is read here rather than guessed from a
    /// cloud of points.
    /// </summary>
    public static class TrackLayout
    {
        /// <summary>The most metres between two control points on a straight.</summary>
        private const float StraightSpacing = 80f;

        /// <summary>The most degrees of a corner between two control points.</summary>
        private const float CornerSpacing = 22.5f;

        private readonly struct Corner
        {
            public Corner(float x, float z, float radius)
            {
                Point = new Vector3(x, 0f, z);
                Radius = radius;
            }

            public readonly Vector3 Point;
            public readonly float Radius;
        }

        // In the direction of travel, from the start/finish seam at the origin.
        // No radius comes near the Barriers' offset, or the inner one would fold.
        private static readonly Corner[] Corners =
        {
            // The long start straight into two fast left sweepers and a right.
            new Corner(0f, 420f, 100f),
            new Corner(-250f, 490f, 85f),
            new Corner(-330f, 310f, 75f),

            // Two tight lefts onto the infield straight.
            new Corner(-620f, 370f, 45f),
            new Corner(-600f, 150f, 42f),

            // The hairpin.
            new Corner(-190f, 185f, 36f),
            new Corner(-185f, 105f, 36f),

            // The fast run down the far side.
            new Corner(-470f, 50f, 80f),
            new Corner(-650f, -90f, 110f),
            new Corner(-640f, -390f, 80f),

            // The stadium: four tight corners back to the start straight.
            new Corner(-400f, -390f, 40f),
            new Corner(-360f, -230f, 40f),
            new Corner(-180f, -230f, 45f),
            new Corner(-150f, -400f, 50f),
            new Corner(0f, -400f, 60f)
        };

        /// <summary>
        /// Control points in metres, ordered along the direction of travel, with
        /// the start/finish seam at the origin on a northbound straight.
        /// </summary>
        public static Vector3[] Default()
        {
            var points = new List<Vector3> { Vector3.zero };

            for (int i = 0; i < Corners.Length; i++)
            {
                Vector3 before = Corners[(i - 1 + Corners.Length) % Corners.Length].Point;
                Vector3 after = Corners[(i + 1) % Corners.Length].Point;
                AddCorner(points, before, Corners[i], after);
            }

            AddStraight(points, Vector3.zero);
            return points.ToArray();
        }

        /// <summary>The straight up to a corner, then the arc round it.</summary>
        private static void AddCorner(List<Vector3> points, Vector3 before, Corner corner, Vector3 after)
        {
            Vector3 arriving = (corner.Point - before).normalized;
            Vector3 leaving = (after - corner.Point).normalized;
            float turn = Mathf.Atan2(Vector3.Cross(arriving, leaving).y, Vector3.Dot(arriving, leaving));
            Vector3 entry = corner.Point - arriving * (corner.Radius * Mathf.Tan(Mathf.Abs(turn) * 0.5f));
            Vector3 inward = Vector3.Cross(Vector3.up, arriving) * Mathf.Sign(turn);

            AddStraight(points, entry);
            int steps = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(turn) * Mathf.Rad2Deg / CornerSpacing));
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Abs(turn) * i / steps;
                points.Add(entry + inward * (corner.Radius * (1f - Mathf.Cos(angle))) +
                           arriving * (corner.Radius * Mathf.Sin(angle)));
            }
        }

        /// <summary>Points between the last one and the end of a straight, without the end itself.</summary>
        private static void AddStraight(List<Vector3> points, Vector3 end)
        {
            Vector3 start = points[points.Count - 1];
            int steps = Mathf.CeilToInt(Vector3.Distance(start, end) / StraightSpacing);
            for (int i = 1; i < steps; i++)
            {
                points.Add(Vector3.Lerp(start, end, (float)i / steps));
            }
        }
    }
}
