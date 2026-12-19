using System;
using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace TriLibCore.ThreeMf.Extensions
{
    internal static class XmlExtensions
    {
        private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";
        private const string XmlnsPrefix = "xmlns";


        public static string AttributeValueOrThrow(this XElement element, string attributeName, string errorMessage)
        {
            var attribute = element.Attribute(attributeName);
            if (attribute == null)
            {
                throw new ThreeMfParseException(errorMessage);
            }

            return attribute.Value;
        }

        public static string AttributeValueOrThrow(this XElement element, string attributeName)
        {
            return element.AttributeValueOrThrow(attributeName, $"Expected attribute '{attributeName}'.");
        }

        public static int AttributeIntValueOrThrow(this XElement element, string attributeName)
        {
            if (!int.TryParse(element.AttributeValueOrThrow(attributeName), out var value))
            {
                throw new ThreeMfParseException($"Unable to parse attribute '{attributeName}' as an int.");
            }

            return value;
        }

        public static double AttributeDoubleValueOrThrow(this XElement element, string attributeName)
        {
            if (!double.TryParse(element.AttributeValueOrThrow(attributeName), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                throw new ThreeMfParseException($"Unable to parse  attribute '{attributeName}' as a double.");
            }

            return value;
        }

        /// <summary>
        /// Gets the value of the given attribute of the element the reader is positioned on.
        /// </summary>
        /// <param name="reader">The reader, positioned on an element.</param>
        /// <param name="attributeName">The name of the attribute to read.</param>
        /// <returns>The attribute value.</returns>
        public static string AttributeValueOrThrow(this XmlReader reader, string attributeName)
        {
            var value = reader.GetAttribute(attributeName);
            if (value == null)
            {
                throw new ThreeMfParseException($"Expected attribute '{attributeName}'.");
            }

            return value;
        }

        /// <summary>
        /// Reads the value of the attribute the reader is positioned on into the given buffer.
        /// </summary>
       	/// <param name="reader">The reader, positioned on an attribute.</param>
        /// <param name="buffer">The buffer to read into, replaced by a larger one when needed.</param>
        /// <returns>The number of characters read.</returns>
        public static int ReadAttributeValue(this XmlReader reader, ref char[] buffer)
        {
            var length = 0;
            while (true)
            {
                if (length == buffer.Length)
                {
                    Array.Resize(ref buffer, buffer.Length * 2);
                }

                var read = reader.ReadValueChunk(buffer, length, buffer.Length - length);
                if (read == 0)
                {
                    return length;
                }

                length += read;
            }
        }

        /// <summary>
        /// Parses an attribute value read into a buffer as an int.
        /// </summary>
        /// <param name="chars">The buffer holding the value.</param>
        /// <param name="length">The length of the value in the buffer.</param>
        /// <param name="attributeName">The name of the attribute, used in the error message.</param>
        /// <returns>The parsed value.</returns>
        public static int ParseIntOrThrow(char[] chars, int length, string attributeName)
        {
            if (TryParseInt(chars, length, out var value))
            {
                return value;
            }

            if (int.TryParse(new string(chars, 0, length), out value))
            {
                return value;
            }

            throw new ThreeMfParseException($"Unable to parse attribute '{attributeName}' as an int.");
        }

        /// <summary>
        /// Parses an attribute value read into a buffer as an int.
        /// </summary>
        /// <param name="chars">The buffer holding the value.</param>
        /// <param name="length">The length of the value in the buffer.</param>
        /// <param name="attributeName">The name of the attribute, used only by the fallback parser.</param>
        /// <param name="errorFormat">The message format, taking the offending value.</param>
        /// <returns>The parsed value.</returns>
        public static int ParseIntOrThrow(char[] chars, int length, string attributeName, string errorFormat)
        {
            if (TryParseInt(chars, length, out var value))
            {
                return value;
            }

            var text = new string(chars, 0, length);
            if (int.TryParse(text, out value))
            {
                return value;
            }

            throw new ThreeMfParseException(string.Format(CultureInfo.InvariantCulture, errorFormat, text));
        }

        /// <summary>
        /// Parses an attribute value read into a buffer as a double.
        /// </summary>
        /// <param name="chars">The buffer holding the value.</param>
        /// <param name="length">The length of the value in the buffer.</param>
        /// <param name="attributeName">The name of the attribute, used in the error message.</param>
        /// <returns>The parsed value.</returns>
        public static double ParseDoubleOrThrow(char[] chars, int length, string attributeName)
        {
            if (TryParseDouble(chars, length, out var value))
            {
                return value;
            }

            if (double.TryParse(new string(chars, 0, length), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                return value;
            }

            throw new ThreeMfParseException($"Unable to parse  attribute '{attributeName}' as a double.");
        }

        /// <summary>
        /// Parses a plain decimal integer, optionally signed. Returns false for any other form.
        /// </summary>
        private static bool TryParseInt(char[] chars, int length, out int value)
        {
            value = 0;
            var index = 0;
            var negative = false;
            if (index < length && (chars[index] == '-' || chars[index] == '+'))
            {
                negative = chars[index] == '-';
                index++;
            }

            if (index == length)
            {
                return false;
            }

            long accumulator = 0;
            while (index < length)
            {
                var digit = chars[index] - '0';
                if (digit < 0 || digit > 9)
                {
                    return false;
                }

                accumulator = accumulator * 10 + digit;
                if (accumulator > SignedOverflowGuard)
                {
                    return false;
                }

                index++;
            }

            accumulator = negative ? -accumulator : accumulator;
            if (accumulator < int.MinValue || accumulator > int.MaxValue)
            {
                return false;
            }

            value = (int)accumulator;
            return true;
        }

        /// <summary>
        /// Parses a plain decimal number, optionally signed and with a fractional part. Returns false
        /// for any other form.
        /// </summary>
        private static bool TryParseDouble(char[] chars, int length, out double value)
        {
            value = 0d;
            var index = 0;
            var negative = false;
            if (index < length && (chars[index] == '-' || chars[index] == '+'))
            {
                negative = chars[index] == '-';
                index++;
            }

            long mantissa = 0;
            var digits = 0;
            var fractionDigits = 0;
            var seenDot = false;
            while (index < length)
            {
                var character = chars[index];
                if (character == '.')
                {
                    if (seenDot)
                    {
                        return false;
                    }

                    seenDot = true;
                }
                else
                {
                    var digit = character - '0';
                    if (digit < 0 || digit > 9)
                    {
                        return false;
                    }

                    mantissa = mantissa * 10 + digit;
                    digits++;
                    if (digits > ExactMantissaDigits)
                    {
                        return false;
                    }

                    if (seenDot)
                    {
                        fractionDigits++;
                    }
                }

                index++;
            }

            if (digits == 0 || fractionDigits >= PowersOfTen.Length)
            {
                return false;
            }

            if (mantissa == 0)
            {
                value = 0d;
                return true;
            }

            var result = fractionDigits == 0 ? mantissa : mantissa / PowersOfTen[fractionDigits];
            value = negative ? -result : result;
            return true;
        }

        /// <summary>
        /// The largest number of decimal digits.
        /// </summary>
        private const int ExactMantissaDigits = 15;

        private const long SignedOverflowGuard = 1L + int.MaxValue;

        /// <summary>
        /// The powers of ten that are exactly representable as doubles.
        /// </summary>
        private static readonly double[] PowersOfTen =
        {
            1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
            1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22
        };

        /// <summary>
        /// Determines whether the reader is positioned on an element with the given name, belonging to the given namespace.
        /// </summary>
        /// <param name="reader">The reader, positioned on an element.</param>
        /// <param name="localName">The expected element name, without its prefix.</param>
        /// <param name="namespaceName">The expected element namespace.</param>
        /// <returns><see langword="true"/> when the element matches; otherwise, <see langword="false"/>.</returns>
        public static bool IsElement(this XmlReader reader, string localName, string namespaceName)
        {
            return reader.LocalName == localName && reader.NamespaceURI == namespaceName;
        }

        /// <summary>
        /// Copies the element the reader is positioned on, along with its attributes but without its contents, so
        /// attributes can be processed through the <see cref="XElement"/> based methods.
        /// </summary>
        /// <param name="reader">The reader, positioned on an element.</param>
        /// <returns>An element holding the attributes of the element the reader is positioned on.</returns>
        public static XElement ReadElementAttributes(this XmlReader reader)
        {
            var element = new XElement(XName.Get(reader.LocalName, reader.NamespaceURI));
            if (reader.HasAttributes)
            {
                for (var i = 0; i < reader.AttributeCount; i++)
                {
                    reader.MoveToAttribute(i);
                    if (reader.NamespaceURI != XmlnsNamespace && reader.Name != XmlnsPrefix)
                    {
                        element.SetAttributeValue(XName.Get(reader.LocalName, reader.NamespaceURI), reader.Value);
                    }
                }
                reader.MoveToElement();
            }

            return element;
        }

        /// <summary>
        /// Moves the reader to the next child element of the element it is positioned on, leaving the reader on the
        /// end of that element when there are no more children.
        /// </summary>
        /// <param name="reader">The reader.</param>
        /// <param name="parentDepth">The depth of the element whose children are being read.</param>
        /// <param name="advanced">
        /// Whether the reader has already been moved to the next node, as done by the methods reading a whole element
        /// at once. This is set to <see langword="false"/> once that node has been processed.
        /// </param>
        /// <returns><see langword="true"/> when the reader is positioned on a child element; otherwise, <see langword="false"/>.</returns>
        public static bool ReadToChildElement(this XmlReader reader, int parentDepth, ref bool advanced)
        {
            while (advanced || reader.Read())
            {
                advanced = false;
                if (reader.NodeType == XmlNodeType.Element)
                {
                    return true;
                }

                if (reader.NodeType == XmlNodeType.None ||
                    (reader.NodeType == XmlNodeType.EndElement && reader.Depth <= parentDepth))
                {
                    return false;
                }
            }

            return false;
        }

        /// <summary>
        /// Skips the contents of the element the reader is positioned on, leaving the reader on the end of that element.
        /// </summary>
        /// <param name="reader">The reader, positioned on an element.</param>
        public static void SkipElementContents(this XmlReader reader)
        {
            if (reader.IsEmptyElement)
            {
                return;
            }

            var depth = reader.Depth;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth <= depth)
                {
                    return;
                }
            }
        }
    }
}