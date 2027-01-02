using System.Collections.Generic;
using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// The authored Tracks, written as the corners between its straights. Each is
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
        private static readonly Corner[] GreenValley =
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

        // Square city corners, one long sweep along the quay, and the container yard.
        private static readonly Corner[] NeonHarbour =
        {
            new Corner(0f, 420f, 45f),
            new Corner(190f, 420f, 40f),
            new Corner(190f, 570f, 40f),
            new Corner(400f, 570f, 45f),
            new Corner(400f, 700f, 40f),
            new Corner(720f, 700f, 50f),
            new Corner(720f, 540f, 42f),
            new Corner(540f, 540f, 40f),
            new Corner(540f, 390f, 40f),
            new Corner(800f, 390f, 50f),
            new Corner(800f, 210f, 42f),
            new Corner(420f, 210f, 40f),
            new Corner(420f, 60f, 40f),
            new Corner(700f, 60f, 60f),
            new Corner(860f, -130f, 150f),
            new Corner(840f, -330f, 110f),
            new Corner(700f, -400f, 60f),
            new Corner(660f, -600f, 60f),
            new Corner(460f, -600f, 42f),
            new Corner(460f, -400f, 42f),
            new Corner(300f, -400f, 42f),
            new Corner(300f, -600f, 42f),
            new Corner(150f, -600f, 42f),
            new Corner(150f, -420f, 40f),
            new Corner(0f, -420f, 42f)
        };

        // Fast bends through the gorge, with one slow double corner.
        private static readonly Corner[] RedCanyon =
        {
            new Corner(0f, 560f, 130f),
            new Corner(-220f, 760f, 100f),
            new Corner(-430f, 640f, 90f),
            new Corner(-640f, 800f, 100f),
            new Corner(-900f, 690f, 110f),
            new Corner(-820f, 440f, 90f),
            new Corner(-1120f, 330f, 110f),
            new Corner(-1230f, 20f, 120f),
            new Corner(-1030f, -130f, 80f),
            new Corner(-1240f, -370f, 110f),
            new Corner(-1080f, -720f, 140f),
            new Corner(-800f, -640f, 90f),
            new Corner(-620f, -760f, 90f),
            new Corner(-500f, -420f, 80f),
            new Corner(-700f, -240f, 46f),
            new Corner(-610f, -90f, 46f),
            new Corner(-330f, -230f, 80f),
            new Corner(-310f, -470f, 80f),
            new Corner(-180f, -700f, 80f),
            new Corner(0f, -600f, 80f)
        };

        // Five switchbacks up the mountain, then quick bends through the forest.
        private static readonly Corner[] FrostPass =
        {
            new Corner(0f, 480f, 110f),
            new Corner(-230f, 640f, 90f),
            new Corner(-420f, 520f, 70f),
            new Corner(-600f, 680f, 90f),
            new Corner(-880f, 640f, 90f),
            new Corner(-930f, 370f, 60f),
            new Corner(-340f, 310f, 46f),
            new Corner(-330f, 185f, 46f),
            new Corner(-820f, 160f, 46f),
            new Corner(-830f, 35f, 46f),
            new Corner(-340f, 10f, 46f),
            new Corner(-330f, -115f, 46f),
            new Corner(-700f, -160f, 80f),
            new Corner(-960f, -60f, 90f),
            new Corner(-1080f, -330f, 110f),
            new Corner(-880f, -470f, 70f),
            new Corner(-900f, -700f, 80f),
            new Corner(-600f, -760f, 90f),
            new Corner(-480f, -560f, 70f),
            new Corner(-260f, -620f, 70f),
            new Corner(-170f, -440f, 70f),
            new Corner(0f, -500f, 70f)
        };

        // Medium bends that flow into each other, past the old town and the beach.
        private static readonly Corner[] PalmCoast =
        {
            new Corner(0f, 380f, 60f),
            new Corner(180f, 520f, 80f),
            new Corner(140f, 760f, 90f),
            new Corner(380f, 900f, 100f),
            new Corner(600f, 780f, 80f),
            new Corner(820f, 860f, 90f),
            new Corner(1000f, 680f, 90f),
            new Corner(900f, 470f, 60f),
            new Corner(640f, 520f, 60f),
            new Corner(560f, 330f, 60f),
            new Corner(760f, 210f, 70f),
            new Corner(1010f, 260f, 80f),
            new Corner(1130f, 20f, 120f),
            new Corner(960f, -180f, 80f),
            new Corner(1010f, -420f, 100f),
            new Corner(780f, -560f, 90f),
            new Corner(620f, -360f, 70f),
            new Corner(430f, -400f, 60f),
            new Corner(400f, -620f, 70f),
            new Corner(180f, -700f, 80f),
            new Corner(0f, -480f, 80f)
        };

        private static Corner[] CornersOf(TrackChoice track)
        {
            switch (track.Index)
            {
                case 1: return NeonHarbour;
                case 2: return RedCanyon;
                case 3: return FrostPass;
                case 4: return PalmCoast;
                default: return GreenValley;
            }
        }

        /// <summary>How many corners a Track has.</summary>
        public static int CornerCount(TrackChoice track) => CornersOf(track).Length;

        /// <summary>The control points of the first Track.</summary>
        public static Vector3[] Default() => For(default);

        /// <summary>
        /// Control points in metres, ordered along the direction of travel, with
        /// the start/finish seam at the origin on a northbound straight.
        /// </summary>
        public static Vector3[] For(TrackChoice track)
        {
            Corner[] corners = CornersOf(track);
            var points = new List<Vector3> { Vector3.zero };

            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 before = corners[(i - 1 + corners.Length) % corners.Length].Point;
                Vector3 after = corners[(i + 1) % corners.Length].Point;
                AddCorner(points, before, corners[i], after);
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
