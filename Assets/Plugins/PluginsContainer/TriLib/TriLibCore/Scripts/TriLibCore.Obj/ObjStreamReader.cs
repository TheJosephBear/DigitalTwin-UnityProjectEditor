using System;
using System.Globalization;
using System.IO;
using System.Text;
using TriLibCore.Extensions;
using TriLibCore.Obj.Reader;
using TriLibCore.Utils;
using UnityEngine;

namespace TriLibCore.Obj
{
    public class ObjStreamReader : StreamReader
    {
        public const char NullChar = '\0';

        public const char SpaceChar = ' ';

        public const char TabChar = '\t';

        public const char LineWrapChar = '\\';

        public const char ElementSeparatorChar = '/';

        public const char CommentChar = '#';

        public const char CRChar = '\r';

        public const char LFChar = '\n';

        public const char HyphenChar = '-';

        public const char PlusChar = '+';

        private const int MaxChars = 1024;
        private const int MaxNumberChars = 24;

        private const int MaxIntChars = 11;


        private const int MaxExactDigits = 15;

        private const int MaxExactPowerOfTen = 22;

        private const char DecimalPointChar = '.';

        private static readonly double[] PowersOfTen =
        {
            1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
            1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22
        };

        private const int ReadBufferChars = 4096;

        private readonly char[] _readBuffer = new char[ReadBufferChars];
        private int _readBufferLength;
        private int _readBufferPosition;
        private char[] _charStream;
        private string _charString = new string('\0', MaxNumberChars);
        private int _charPosition;

        public float ReadTokenAsFloat(bool required = true, bool ignoreLineWrapChar = false, bool ignoreElementSeparatorChar = true)
        {
            var token = ReadToken(required, ignoreLineWrapChar, ignoreElementSeparatorChar);
            if (token == 0)
            {
                return -1f;
            }
            if (!GetTokenAsFloat(out var value))
            {
                throw new Exception("Expected float value");
            }
            return value;
        }

        public string ReadTokenAsString(bool required = true, bool ignoreLineWrapChar = false, bool ignoreElementSeparatorChar = true, bool ignoreSpaces = false, bool stopOnHyphen = false)
        {
            var result = ReadToken(required, ignoreLineWrapChar, ignoreElementSeparatorChar, ignoreSpaces, stopOnHyphen);
            return result == 0 ? null : GetTokenAsString();
        }

        public bool TokenStartsWith(string value)
        {
            if (value.Length > _charStream.Length)
            {
                return false;
            }
            for (var i = 0; i < value.Length; i++)
            {
                if (_charStream[i] != value[i])
                {
                    return false;
                }
            }
            return true;
        }

        public int GetCharAt(int index)
        {
            return _charStream[index];
        }

        private unsafe void CopyCharStreamToString(string s, int maxChars)
        {
            maxChars = Mathf.Min(s.Length, maxChars);
            fixed (char* c = s)
            {
                for (var i = 0; i < s.Length; i++)
                {
                    c[i] = '\0';
                }
                for (var i = 0; i < maxChars; i++)
                {
                    c[i] = _charStream[i];
                }
            }
        }

        public string GetTokenAsString()
        {
            var s = new string('\0', _charPosition);
            CopyCharStreamToString(s, _charPosition);
            return s;
        }

        public bool GetTokenAsFloat(out float value)
        {
            if (TryGetTokenAsDouble(out var parsed))
            {
                value = ObjReader.ParseNumbersAsDouble
                    ? (float)(ObjReader.ObjConversionPrecision * parsed)
                    : (float)parsed;
                return true;
            }
            var numberString = GetNumberString();
            if (ObjReader.ParseNumbersAsDouble)
            {
                var ret = double.TryParse(numberString, NumberStyles.Any, CultureInfo.InvariantCulture, out var dValue) || numberString.Equals("nan", StringComparison.InvariantCultureIgnoreCase);
                value = (float)(ObjReader.ObjConversionPrecision * dValue);
                return ret;
            }
            else
            {
                return float.TryParse(numberString, NumberStyles.Any, CultureInfo.InvariantCulture, out value) || numberString.Equals("nan", StringComparison.InvariantCultureIgnoreCase);
            }
        }

        /// <summary>
        /// Reads the token as a decimal number.
        /// </summary>
        private bool TryGetTokenAsDouble(out double value)
        {
            value = 0d;
            var length = _charPosition;
            if (length == 0 || length > MaxNumberChars)
            {
                return false;
            }
            var index = 0;
            var negative = _charStream[0] == HyphenChar;
            if (negative || _charStream[0] == PlusChar)
            {
                index = 1;
            }
            ulong mantissa = 0;
            var digits = 0;
            var exponent = 0;
            var anyDigit = false;
            char character;
            while (index < length)
            {
                character = _charStream[index];
                if (character < '0' || character > '9')
                {
                    break;
                }
                anyDigit = true;
                index++;
                if (mantissa == 0 && character == '0')
                {
                    continue;
                }
                if (digits == MaxExactDigits)
                {
                    return false;
                }
                mantissa = mantissa * 10UL + (ulong)(character - '0');
                digits++;
            }
            if (index < length && _charStream[index] == DecimalPointChar)
            {
                index++;
                while (index < length)
                {
                    character = _charStream[index];
                    if (character < '0' || character > '9')
                    {
                        break;
                    }
                    anyDigit = true;
                    index++;
                    exponent--;
                    if (mantissa == 0 && character == '0')
                    {
                        continue;
                    }
                    if (digits == MaxExactDigits)
                    {
                        return false;
                    }
                    mantissa = mantissa * 10UL + (ulong)(character - '0');
                    digits++;
                }
            }
            if (!anyDigit)
            {
                return false;
            }
            if (index < length && (_charStream[index] == 'e' || _charStream[index] == 'E'))
            {
                index++;
                if (index >= length)
                {
                    return false;
                }
                var exponentNegative = _charStream[index] == HyphenChar;
                if (exponentNegative || _charStream[index] == PlusChar)
                {
                    index++;
                }
                if (index >= length)
                {
                    return false;
                }
                var exponentValue = 0;
                while (index < length)
                {
                    character = _charStream[index];
                    if (character < '0' || character > '9')
                    {
                        break;
                    }
                    exponentValue = exponentValue * 10 + (character - '0');
                    if (exponentValue > MaxExactPowerOfTen)
                    {
                        return false;
                    }
                    index++;
                }
                exponent += exponentNegative ? -exponentValue : exponentValue;
            }
            if (index != length)
            {
                return false;
            }
            if (mantissa == 0)
            {
                return true;
            }
            if (exponent < -MaxExactPowerOfTen || exponent > MaxExactPowerOfTen)
            {
                return false;
            }
            var result = exponent < 0
                ? mantissa / PowersOfTen[-exponent]
                : mantissa * PowersOfTen[exponent];
            value = negative ? -result : result;
            return true;
        }

        public bool GetTokenAsInt(out int value)
        {
            if (TryGetTokenAsInt(out value))
            {
                return true;
            }
            var numberString = GetNumberString();
            return int.TryParse(numberString, NumberStyles.Any, CultureInfo.InvariantCulture, out value) || numberString.Equals("nan", StringComparison.InvariantCultureIgnoreCase);
        }

        /// <summary>
        /// Reads the token as a decimal integer.
        /// </summary>
        private bool TryGetTokenAsInt(out int value)
        {
            value = 0;
            var length = _charPosition;
            if (length == 0 || length > MaxIntChars)
            {
                return false;
            }
            var index = 0;
            var negative = _charStream[0] == HyphenChar;
            if (negative || _charStream[0] == PlusChar)
            {
                index = 1;
                if (length == 1)
                {
                    return false;
                }
            }
            long result = 0;
            for (; index < length; index++)
            {
                var character = _charStream[index];
                if (character < '0' || character > '9')
                {
                    return false;
                }
                result = result * 10 + (character - '0');
            }
            if (negative)
            {
                result = -result;
            }
            if (result < int.MinValue || result > int.MaxValue)
            {
                return false;
            }
            value = (int)result;
            return true;
        }
        /// <summary>
        /// Returns the current token as a string.
        /// </summary>
        private string GetNumberString()
        {
            var length = Mathf.Min(_charPosition, MaxChars);
            if (length > MaxNumberChars)
            {
                return new string(_charStream, 0, length);
            }
            CopyCharStreamToString(_charString, length);
            return _charString;
        }

        /// <summary>
        /// Is the reader and the buffer behind it are both out of characters?
        /// </summary>
        public bool AtEndOfStream
        {
            get { return PeekChar() < 0; }
        }

        /// <summary>
        /// Returns the next character without consuming it, or -1 at the end of the stream.
        /// </summary>
        private int PeekChar()
        {
            if (_readBufferPosition >= _readBufferLength)
            {
                _readBufferLength = base.Read(_readBuffer, 0, ReadBufferChars);
                _readBufferPosition = 0;
                if (_readBufferLength <= 0)
                {
                    _readBufferLength = 0;
                    return -1;
                }
            }
            return _readBuffer[_readBufferPosition];
        }

        /// <summary>
        /// Consumes the character last returned by <see cref="PeekChar"/>.
        /// </summary>
        private void SkipChar()
        {
            _readBufferPosition++;
        }

        /// <summary>
        /// Returns the next character and consumes it, or -1 at the end of the stream.
        /// </summary>
        private int ReadChar()
        {
            var character = PeekChar();
            if (character >= 0)
            {
                _readBufferPosition++;
            }
            return character;
        }

        /// <summary>
        /// Returns to the start of the stream.
        /// </summary>
        public void Rewind()
        {
            _readBufferLength = 0;
            _readBufferPosition = 0;
            DiscardBufferedData();
            BaseStream.Seek(0, SeekOrigin.Begin);
        }

        public long ReadToken(bool required = true, bool ignoreLineWrapChar = false, bool ignoreElementSeparatorChar = true, bool ignoreSpaces = false, bool stopOnHyphen = false)
        {
            _charPosition = 0;
            var previousCharacter = '\0';
            var hasToContinue = true;
            var hasEndOfLine = false;
            while (hasToContinue)
            {
                var peek = PeekChar();
                if (peek >= 0)
                {
                    var character = (char)peek;
                    switch (character)
                    {
                        case LFChar:
                            {
                                previousCharacter = character;
                                SkipChar();
                                hasEndOfLine = true;
                                hasToContinue = false;
                                break;
                            }
                        case CommentChar:
                            {
                                do
                                {
                                    previousCharacter = character;
                                    var read = ReadChar();
                                    if (read < 0)
                                    {
                                        break;
                                    }
                                    character = (char)read;
                                } while (character != LFChar);
                                hasToContinue = false;
                                break;
                            }
                        case SpaceChar:
                        case TabChar:
                        case CRChar:
                        case LineWrapChar:
                        case NullChar:
                            {
                                previousCharacter = character;
                                SkipChar();
                                break;
                            }
                        default:
                            hasToContinue = false;
                            break;
                    }
                }
                else
                {
                    hasToContinue = false;
                }
            }
            hasToContinue = !hasEndOfLine && !AtEndOfStream;
            while (hasToContinue)
            {
                var peek = PeekChar();
                if (peek >= 0)
                {
                    var character = (char)peek;
                    switch (character)
                    {
                        case LFChar:
                            {
                                hasToContinue = false;
                                break;
                            }
                        case ElementSeparatorChar:
                            {
                                if (ignoreElementSeparatorChar || stopOnHyphen)
                                {
                                    _charStream[_charPosition++] = character;
                                    previousCharacter = character;
                                    SkipChar();
                                }
                                else
                                {
                                    if (_charPosition == 0)
                                    {
                                        _charStream[_charPosition++] = character;
                                        previousCharacter = character;
                                        SkipChar();
                                    }
                                    hasToContinue = false;
                                }
                                break;
                            }
                        case CRChar:
                        case NullChar:
                            {
                                previousCharacter = character;
                                SkipChar();
                                break;
                            }
                        case HyphenChar when stopOnHyphen && (previousCharacter == SpaceChar || previousCharacter == TabChar):
                            {
                                hasToContinue = false;
                                break;
                            }
                        case SpaceChar:
                        case TabChar:
                            {
                                if (ignoreSpaces || stopOnHyphen)
                                {
                                    _charStream[_charPosition++] = character;
                                    previousCharacter = character;
                                    SkipChar();
                                }
                                else
                                {
                                    hasToContinue = false;
                                }
                                break;
                            }
                        case LineWrapChar:
                            {
                                if (ignoreLineWrapChar || stopOnHyphen)
                                {
                                    _charStream[_charPosition++] = character;
                                }
                                previousCharacter = character;
                                SkipChar();
                                break;
                            }
                        default:
                            {
                                _charStream[_charPosition++] = character;
                                previousCharacter = character;
                                SkipChar();
                                break;
                            }
                    }
                }
                else
                {
                    hasToContinue = false;
                }
            }
            if (required && _charPosition == 0) 
            {
                throw new Exception($"Required token missing");
            }
            return _charPosition == 0 ? 0 : HashUtils.GetHash(_charStream, Mathf.Min(_charPosition, MaxChars));
        }

        public ObjStreamReader(AssetLoaderContext assetLoaderContext, Stream stream) : base(stream: stream, encoding: Encoding.UTF8, bufferSize: 1024, detectEncodingFromByteOrderMarks: true, leaveOpen: !assetLoaderContext.Options.CloseStreamAutomatically)
        {
            _charStream = new char[MaxChars];
        }

        protected override void Dispose(bool disposing)
        {
            _charStream.TryToDispose();
            base.Dispose(disposing);
        }
    }
}
