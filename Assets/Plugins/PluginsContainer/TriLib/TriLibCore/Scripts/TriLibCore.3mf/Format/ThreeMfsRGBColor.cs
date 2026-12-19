using System;

namespace TriLibCore.ThreeMf
{
    public struct ThreeMfsRGBColor
    {

        public byte R { get; set; }
        public byte G { get; set; }
        public byte B { get; set; }
        public byte A { get; set; }

        public ThreeMfsRGBColor(byte r, byte g, byte b)
            : this(r, g, b, 255)
        {
        }

        public ThreeMfsRGBColor(byte r, byte g, byte b, byte a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        public static bool operator==(ThreeMfsRGBColor a, ThreeMfsRGBColor b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }

            return a.R == b.R && a.G == b.G && a.B == b.B && a.A == b.A;
        }

        public static bool operator!=(ThreeMfsRGBColor a, ThreeMfsRGBColor b)
        {
            return !(a == b);
        }

        public override bool Equals(object obj)
        {
            if (obj == null)
            {
                return false;
            }

            if (obj is ThreeMfsRGBColor)
            {
                return this == (ThreeMfsRGBColor)obj;
            }

            return false;
        }

        public override int GetHashCode()
        {
            return R.GetHashCode() ^ G.GetHashCode() ^ B.GetHashCode() ^ A.GetHashCode();
        }

        public override string ToString()
        {
            return $"#{R:X2}{G:X2}{B:X2}{A:X2}";
        }

        /// <summary>
        /// Parses a colour written as <c>#RRGGBB</c> or <c>#RRGGBBAA</c>.
        /// </summary>
        /// <param name="value">The colour to parse.</param>
        /// <returns>The parsed colour.</returns>
        public static ThreeMfsRGBColor Parse(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if ((value.Length != 7 && value.Length != 9) || value[0] != '#')
            {
                throw new ThreeMfParseException("Invalid color string.");
            }

            var u = 0u;
            for (var i = 1; i < value.Length; i++)
            {
                var digit = HexDigit(value[i]);
                if (digit < 0)
                {
                    throw new ThreeMfParseException("Invalid color string.");
                }

                u = (u << 4) | (uint)digit;
            }

            if (value.Length == 7)
            {
                // if no alpha specified, assume 0xFF
                u <<= 8;
                u |= 0x000000FF;
            }

            // at this point `u` should be of the format '#RRGGBBAA'
            var r = (u & 0xFF000000) >> 24;
            var g = (u & 0x00FF0000) >> 16;
            var b = (u & 0x0000FF00) >> 8;
            var a = (u & 0x000000FF);

            return new ThreeMfsRGBColor((byte)r, (byte)g, (byte)b, (byte)a);
        }

        /// <summary>
        /// Gets the value of a hexadecimal digit, in either case.
        /// </summary>
        /// <param name="character">The character to read.</param>
        /// <returns>The value, or a negative value when the character is not a hexadecimal digit.</returns>
        private static int HexDigit(char character)
        {
            if (character >= '0' && character <= '9')
            {
                return character - '0';
            }

            if (character >= 'A' && character <= 'F')
            {
                return character - 'A' + 10;
            }

            if (character >= 'a' && character <= 'f')
            {
                return character - 'a' + 10;
            }

            return -1;
        }
    }
}
