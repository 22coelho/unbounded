using System;
using System.Collections.Generic;
using UnityEngine;

namespace Unbounded.Core
{
    /// <summary>
    /// The car the player drives: which body, in which colour. The body decides
    /// how it drives; the colour is only a look. A value that does not exist falls
    /// back to the first one, so a corrupt save still shows a car.
    /// </summary>
    public readonly struct CarChoice : IEquatable<CarChoice>
    {
        private static readonly string[] BodyNames = 
        {
            "VELARCA", "KAMURO", "KRONWALD", "NEUNER", "STALLARD", "PICCO",
            "GRINDLE", "ORVANNE", "ASHCOMBE", "ISVIND"
        };

        // Apart from each other and from the five opponents, as they are drawn
        // in the evening light, and never as dark as the windows.
        private static readonly (string Name, Color Color)[] Paints =
        {
            ("TEAL", Rgb(0x1F, 0xBE, 0xB0)),
            ("SKY", Rgb(0x8C, 0xCB, 0xF2)),
            ("BLUE", Rgb(0x2F, 0x6B, 0xFF)),
            ("NAVY", Rgb(0x1F, 0x3F, 0xB0)),
            ("PINK", Rgb(0xFF, 0x9A, 0xD0)),
            ("SILVER", Rgb(0xB4, 0xBC, 0xC6)),
            ("LIME", Rgb(0xC8, 0xF0, 0x3C)),
            ("COPPER", Rgb(0xB0, 0x6A, 0x30))
        };

        /// <summary>The names of the bodies, in the order the scene builder adds them.</summary>
        public static IReadOnlyList<string> Bodies => BodyNames;

        /// <summary>How many colours there are.</summary>
        public static int PaintCount => Paints.Length;

        public CarChoice(int body, int paint)
        {
            Body = body >= 0 && body < BodyNames.Length ? body : 0;
            Paint = paint >= 0 && paint < Paints.Length ? paint : 0;
        }

        /// <summary>The teal Velarca.</summary>
        public static CarChoice Default => default;

        public int Body { get; }

        public int Paint { get; }

        public string BodyName => BodyNames[Body];

        public string PaintName => Paints[Paint].Name;

        /// <summary>The colour as it is shown on the HUD. The paint itself takes the linear value.</summary>
        public Color Color => Paints[Paint].Color;

        /// <summary>The next body in a direction, round the end of the list.</summary>
        public CarChoice StepBody(int step) => new CarChoice(Wrap(Body + step, BodyNames.Length), Paint);

        /// <summary>The next colour in a direction, round the end of the list.</summary>
        public CarChoice StepPaint(int step) => new CarChoice(Body, Wrap(Paint + step, Paints.Length));

        public bool Equals(CarChoice other) => Body == other.Body && Paint == other.Paint;

        public override bool Equals(object obj) => obj is CarChoice other && Equals(other);

        public override int GetHashCode() => Body * Paints.Length + Paint;

        private static int Wrap(int value, int count) => (value % count + count) % count;

        private static Color Rgb(byte r, byte g, byte b) => new Color(r / 255f, g / 255f, b / 255f);
    }
}
