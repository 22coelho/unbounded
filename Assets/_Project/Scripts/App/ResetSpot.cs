using System.Collections.Generic;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Chooses where a reset puts the car: the Checkpoint itself, or the nearest
    /// free place beside or behind it when other cars are in the way. It never
    /// looks further forward, so a reset cannot gain distance.
    /// </summary>
    public static class ResetSpot
    {
        /// <summary>
        /// Lateral distance at which two cars cannot touch, whatever their
        /// headings. A car is 1.8 m wide and 4 m long.
        /// </summary>
        public const float ClearLateral = 3f;

        /// <summary>Distance along the Track at which two cars cannot touch.</summary>
        public const float ClearLongitudinal = 4.6f;

        private const float RowSpacing = 6f;
        private const int Rows = 8;
        private const int LanesPerSide = 2;
        private const float EdgeMargin = 1.1f;

        /// <summary>How long before it arrives a car counts as being in the way.</summary>
        private const float ArrivalSeconds = 3f;

        /// <summary>The pose for a reset to a distance along the Track.</summary>
        public static Pose Choose(TrackRoot track, float distance, IReadOnlyList<CarController> others)
        {
            float lane = (track.Shape.HalfWidth - EdgeMargin) / LanesPerSide;
            for (int row = 0; row < Rows; row++)
            {
                float at = distance - row * RowSpacing;
                float bestRoom = 0f;
                float bestLateral = 0f;
                bool found = false;

                // Centre first, then outwards, so equal room favours the middle.
                for (int i = 0; i <= LanesPerSide * 2; i++)
                {
                    float lateral = lane * ((i + 1) / 2) * (i % 2 == 0 ? 1f : -1f);
                    float room = Room(track, at, lateral, others, out bool occupied);
                    if (!occupied && (!found || room > bestRoom))
                    {
                        found = true;
                        bestRoom = room;
                        bestLateral = lateral;
                    }
                }

                if (found)
                {
                    return track.SamplePose(at, bestLateral);
                }
            }

            return track.SamplePose(distance);
        }

        /// <summary>
        /// Lateral distance to the nearest car standing in this row or about to
        /// drive through it. An arriving car is steering for the Racing line, so
        /// it may be anywhere between that line and the lane it holds now.
        /// </summary>
        private static float Room(TrackRoot track, float distance, float lateral,
            IReadOnlyList<CarController> others, out bool occupied)
        {
            float length = track.Path.Length;
            float room = float.MaxValue;
            occupied = false;

            foreach (CarController other in others)
            {
                Rigidbody body = other.GetComponent<Rigidbody>();
                TrackProjection at = track.Project(body.position);
                float ahead = Mathf.Repeat(at.Distance - distance + length * 0.5f, length) - length * 0.5f;

                if (Mathf.Abs(ahead) < ClearLongitudinal)
                {
                    float gap = Mathf.Abs(at.LateralOffset - lateral);
                    occupied |= gap < ClearLateral;
                    room = Mathf.Min(room, gap);
                }

                Vector3 forward = track.transform.TransformDirection(track.Path.SampleDirection(at.Distance));
                float reach = Vector3.Dot(body.linearVelocity, forward) * ArrivalSeconds;
                if (ahead < 0f && ahead + reach > -ClearLongitudinal)
                {
                    float line = RacingLineOffset(track, distance);
                    float left = Mathf.Min(line, at.LateralOffset);
                    float right = Mathf.Max(line, at.LateralOffset);
                    room = Mathf.Min(room, Mathf.Max(0f, left - lateral, lateral - right));
                }
            }

            return room;
        }

        private static float RacingLineOffset(TrackRoot track, float distance)
        {
            RacingLine line = track.RacingLine;
            float along = line.Project(track.Path.SamplePosition(distance));
            return track.Path.Project(line.SamplePosition(along)).LateralOffset;
        }
    }
}
