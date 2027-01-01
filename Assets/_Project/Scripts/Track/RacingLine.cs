using Unbounded.Core;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// The path around the Track that minimises lap time, derived from the
    /// Centreline. Each sample is moved to where the line bends least while
    /// staying inside the Road, which relaxes a centreline into one that enters a
    /// corner wide, clips its inside, and runs out wide again. On a wide Road
    /// that is seconds quicker than the shortest way round, which hugs the inside.
    /// </summary>
    public sealed class RacingLine : IRacingLine
    {
        /// <summary>Spacing of the samples the line is solved on.</summary>
        public const float SampleSpacing = 2.5f;

        /// <summary>How much Road is left between the line and the edge.</summary>
        public const float EdgeMargin = 2.5f;

        /// <summary>How often the samples are doubled on the way to <see cref="SampleSpacing"/>.</summary>
        private const int Refinements = 4;

        private const int RelaxationIterations = 200;

        private readonly TrackPath _path;
        private readonly float[] _offsets;
        private readonly float _halfWidth;

        private RacingLine(TrackPath path, TrackPath centreline, float halfWidth)
        {
            _path = path;
            _halfWidth = halfWidth;

            // How far the line sits from the Centreline, by distance along the
            // line, so reading the Road at runtime needs no projection.
            _offsets = new float[Mathf.CeilToInt(path.Length / SampleSpacing)];
            for (int i = 0; i < _offsets.Length; i++)
            {
                Vector3 point = path.SamplePosition(path.Length * i / _offsets.Length);
                _offsets[i] = centreline.Project(point).LateralOffset;
            }
        }

        public float Length => _path.Length;

        public Vector3 SamplePosition(float distance) => _path.SamplePosition(distance);

        public Vector3 SampleDirection(float distance) => _path.SampleDirection(distance);

        public float Project(Vector3 position) => _path.Project(position).Distance;

        public void SampleRoad(float distance, out float left, out float right)
        {
            float at = _path.WrapDistance(distance) / _path.Length * _offsets.Length;
            int index = Mathf.Min((int)at, _offsets.Length - 1);
            float offset = Mathf.Lerp(
                _offsets[index], _offsets[(index + 1) % _offsets.Length], at - index);
            left = _halfWidth + offset;
            right = _halfWidth - offset;
        }

        /// <summary>
        /// Builds the line from a Centreline and the cross-section it must stay
        /// within. The result is a closed path, shorter than the Centreline by
        /// the amount the corners are cut.
        /// </summary>
        public static RacingLine FromCentreline(TrackPath centreline, TrackShape shape)
        {
            float maxOffset = Mathf.Max(0.5f, shape.HalfWidth - EdgeMargin);

            // Coarse to fine: the first passes find the sweep from one corner to
            // the next, which passes over neighbours 2.5 m apart would take
            // thousands of rounds to reach.
            var offsets = new float[1];
            var points = new Vector3[0];
            for (int refinement = Refinements; refinement >= 0; refinement--)
            {
                int count = Mathf.Max(16, Mathf.CeilToInt(centreline.Length / (SampleSpacing * (1 << refinement))));
                offsets = Resample(offsets, count);
                points = Relax(centreline, offsets, maxOffset);
            }

            return new RacingLine(TrackPath.FromPolyline(points), centreline, shape.HalfWidth);
        }

        /// <summary>
        /// Gauss-Seidel relaxation: repeatedly moves each sample to where the line
        /// through its four neighbours bends least, but never past the corridor
        /// the Road allows.
        /// </summary>
        private static Vector3[] Relax(TrackPath centreline, float[] offsets, float maxOffset)
        {
            int count = offsets.Length;
            float step = centreline.Length / count;
            var centre = new Vector3[count];
            var right = new Vector3[count];
            var points = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                centre[i] = centreline.SamplePosition(i * step);
                right[i] = centreline.SampleRight(i * step);
                points[i] = centre[i] + right[i] * offsets[i];
            }

            for (int iteration = 0; iteration < RelaxationIterations; iteration++)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector3 near = points[(i - 1 + count) % count] + points[(i + 1) % count];
                    Vector3 far = points[(i - 2 + count) % count] + points[(i + 2) % count];
                    Vector3 target = (4f * near - far) / 6f;
                    offsets[i] = Mathf.Clamp(Vector3.Dot(target - centre[i], right[i]), -maxOffset, maxOffset);
                    points[i] = centre[i] + right[i] * offsets[i];
                }
            }

            return points;
        }

        /// <summary>The same offsets round the lap, read at another number of samples.</summary>
        private static float[] Resample(float[] offsets, int count)
        {
            var resampled = new float[count];
            for (int i = 0; i < count; i++)
            {
                float at = (float)i * offsets.Length / count;
                int index = Mathf.Min((int)at, offsets.Length - 1);
                resampled[i] = Mathf.Lerp(offsets[index], offsets[(index + 1) % offsets.Length], at - index);
            }

            return resampled;
        }
    }
}
