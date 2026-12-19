using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using TriLibCore.Fbx.Reader;
using TriLibCore.Utils;
using UnityEngine;

namespace TriLibCore.Fbx
{
    public class FBXProperties
    {
        #region General
        public FBXProcessor Processor { get; }

        public bool IsASCII => Processor.FBXBinaryReader == null;

        public int ArrayLength;

        /// <summary>
        /// Buffers used only while decoding an array-valued property.
        /// </summary>
        public sealed class DecodeBuffers
        {
            public byte[] Decoded;
            public MemoryStream MemoryStream;
            public BinaryReader BinaryReader;
        }

        private DecodeBuffers _decodeBuffers;

        /// <summary>Gets the decode buffers for this property bag.</summary>
        public DecodeBuffers EnsureDecodeBuffers()
        {
            return _decodeBuffers ?? (_decodeBuffers = new DecodeBuffers());
        }

        private FBXProperty[] _values;
        private int _valueCount;

        /// <summary>Number of property slots in this bag.</summary>
        public int ValueCount => _valueCount;

        /// <summary>
        /// Reads one property slot.
        /// </summary>
        private FBXProperty GetValue(int index)
        {
            if (_values == null || index < 0 || index >= _valueCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }
            return _values[index];
        }

        /// <summary>Appends a property slot.</summary>
        public void AddValue(FBXProperty property)
        {
            if (_values == null)
            {
                _values = new FBXProperty[2];
            }
            else if (_valueCount == _values.Length)
            {
                var grown = new FBXProperty[_values.Length * 2];
                Array.Copy(_values, grown, _valueCount);
                _values = grown;
            }
            _values[_valueCount++] = property;
        }

        public FBXProperties(FBXProcessor processor)
        {
            Processor = processor;
            ArrayLength = 0;
        }

        public FBXProperties(FBXProcessor processor, int arrayLength)
        {
            Processor = processor;
            ArrayLength = arrayLength;
        }

        public void ReleaseDecoded()
        {
            if (_decodeBuffers != null)
            {
                if (_decodeBuffers.BinaryReader != null)
                {
                    _decodeBuffers.BinaryReader.Dispose();
                    _decodeBuffers.BinaryReader = null;
                }
                if (_decodeBuffers.MemoryStream != null)
                {
                    _decodeBuffers.MemoryStream.Dispose();
                    _decodeBuffers.MemoryStream = null;
                }
                _decodeBuffers.Decoded = null;
            }
            if (_arrayData != null)
            {
            }
            _arrayData = null;
            _arrayDataLength = 0;
            _arrayCacheChecked = false;
        }

        public long GetStringHashValue(int index)
        {
            if (IsASCII)
            {
                ASCIIGetStringValue(index, true);
                return Processor.ActiveASCIIReader.CharHash;
            }
            else
            {
                BinaryGetStringValue(index, true);
                return Processor.FBXBinaryReader.CharsHash;
            }
        }

        public string GetConvertedStringValue(int index)
        {
            if (IsASCII)
            {
                return "\"" + ASCIIGetStringValue(index, false) + "\"";
            }
            var binaryProperty = GetValue(index);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = Processor.ActiveBinaryReader.ReadByte();
                        return "c:" + "\"" + value + "\"";
                    }
                case 'Y':
                case 'y':
                    {
                        var value = Processor.ActiveBinaryReader.ReadInt16();
                        return "y:" + value.ToString();
                    }
                case 'B':
                case 'b':
                    {
                        var value = Processor.ActiveBinaryReader.ReadInt32();
                        return "b:" + value.ToString();
                    }
                case 'I':
                case 'i':
                    {
                        var value = Processor.ActiveBinaryReader.ReadInt32();
                        return "i:" + value.ToString();
                    }
                case 'L':
                case 'l':
                    {
                        var value = Processor.ActiveBinaryReader.ReadInt64();
                        return "l:" + value.ToString();
                    }
                case 'F':
                case 'f':
                    {
                        var value = Processor.ActiveBinaryReader.ReadSingle();
                        return "f:" + value.ToString(CultureInfo.InvariantCulture);
                    }
                case 'D':
                case 'd':
                    {
                        var value = Processor.ActiveBinaryReader.ReadDouble();
                        return "d:" + value.ToString(CultureInfo.InvariantCulture);
                    }
                default:
                    {
                        var value = BinaryGetStringValue(index, false);
                        if (value != null)
                        {
                            return "\"" + value + "\"";
                        }
                        break;
                    }
            }
            return "unknown";
        }

        public string GetStringValue(int index, bool dummy)
        {
            return IsASCII ? ASCIIGetStringValue(index, false) : BinaryGetStringValue(index, false);
        }

        public byte GetByteValue(int index)
        {
            return IsASCII ? ASCIIGetByteValue(index) : BinaryGetByteValue(index);
        }

        public short GetShortValue(int index)
        {
            return IsASCII ? ASCIIGetShortValue(index) : BinaryGetShortValue(index);
        }

        public int GetIntValue(int index)
        {
            return IsASCII ? ASCIIGetIntValue(index) : BinaryGetIntValue(index);
        }

        public long GetLongValue(int index)
        {
            return IsASCII ? ASCIIGetLongValue(index) : BinaryGetLongValue(index);
        }

        public float GetFloatValue(int index)
        {
            return IsASCII ? ASCIIGetFloatValue(index) : BinaryGetFloatValue(index);
        }

        public double GetDoubleValue(int index)
        {
            return IsASCII ? ASCIIGetDoubleValue(index) : BinaryGetDoubleValue(index);
        }

        public bool GetBoolValue(int index)
        {
            return IsASCII ? ASCIIGetBoolValue(index) : BinaryGetBoolValue(index);
        }

        public Vector2 GetVector2Value(int index)
        {
            return IsASCII ? ASCIIGetVector2Value(index) : BinaryGetVector2Value(index);
        }

        public Vector3 GetVector3Value(int index)
        {
            return IsASCII ? ASCIIGetVector3Value(index) : BinaryGetVector3Value(index);
        }

        public Vector4 GetVector4Value(int index)
        {
            return IsASCII ? ASCIIGetVector4Value(index) : BinaryGetVector4Value(index);
        }

        public Color GetColorValue(int index)
        {
            return IsASCII ? ASCIIGetColorValue(index) : BinaryGetColorValue(index);
        }

        public Color GetColorAlphaValue(int index)
        {
            return IsASCII ? ASCIIGetColorAlphaValue(index) : BinaryGetColorAlphaValue(index);
        }

        public Matrix4x4 GetMatrixValue()
        {
            return IsASCII ? ASCIIGetMatrixValue() : BinaryGetMatrixValue();
        }

        public int GetPropertyArrayLength()
        {
            return IsASCII ? ArrayLength : BinaryGetPropertyArrayLength();
        }
        #endregion

        #region Binary
        private string BinaryGetStringValue(int index, bool hashOnly)
        {
            var binaryProperty = GetValue(index);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            if (arrayLength <= 0)
            {
                return null;
            }
            if (arrayLength >= Processor.FBXBinaryReader.Buffer.Length)
            {
                throw new Exception("Invalid string");
            }
            Array.Clear(Processor.FBXBinaryReader.Buffer, 0, Processor.FBXBinaryReader.Buffer.Length);
            Array.Clear(Processor.FBXBinaryReader.Chars, 0, Processor.FBXBinaryReader.Chars.Length);
            Processor.FBXBinaryReader.BaseStream.Read(Processor.FBXBinaryReader.Buffer, 0, arrayLength);
            Encoding.UTF8.GetChars(Processor.FBXBinaryReader.Buffer, 0, arrayLength, Processor.FBXBinaryReader.Chars, 0);
            var charCount = 0;
            var zeroCount = 0;
            do
            {
                var currentChar = Processor.FBXBinaryReader.Chars[charCount++];
                zeroCount = currentChar == '\0' ? zeroCount + 1 : 0;
            } while (charCount < Processor.FBXBinaryReader.Buffer.Length && zeroCount < 2);
            if (hashOnly)
            {
                Processor.FBXBinaryReader.CharsHash = HashUtils.GetHash(Processor.FBXBinaryReader.Chars, charCount - 2);
                return null;
            }
            var value = new string(Processor.FBXBinaryReader.Chars, 0, charCount - 2);
            return value;
        }

        private byte BinaryGetByteValue(int index)
        {
            var binaryProperty = GetValue(index);
            Processor.FBXBinaryReader.BaseStream.Seek(binaryProperty.Position, SeekOrigin.Begin);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return BinaryConvertByteValue(Processor.FBXBinaryReader, binaryProperty, propertyType);
        }

        public byte BinaryConvertByteValue(BinaryReader binaryReader, FBXProperty binaryProperty, char propertyType)
        {
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = binaryReader.ReadByte();
                        return value;
                    }
                case 'Y':
                case 'y':
                    {
                        var value = binaryReader.ReadInt16();
                        return (byte)value;
                    }
                case 'B':
                case 'b':
                    {
                        var value = binaryReader.ReadInt32();
                        return (byte)value;
                    }
                case 'I':
                case 'i':
                    {
                        var value = binaryReader.ReadInt32();
                        return (byte)value;
                    }
                case 'L':
                case 'l':
                    {
                        var value = binaryReader.ReadInt64();
                        return (byte)value;
                    }
                case 'F':
                case 'f':
                    {
                        var value = binaryReader.ReadSingle();
                        return (byte)value;
                    }
                case 'D':
                case 'd':
                    {
                        var value = binaryReader.ReadDouble();
                        return (byte)value;
                    }
            }

            return default(byte);
        }

        private short BinaryGetShortValue(int index)
        {
            var binaryProperty = GetValue(index);
            Processor.FBXBinaryReader.BaseStream.Seek(binaryProperty.Position, SeekOrigin.Begin);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return BinaryConvertShortValue(Processor.FBXBinaryReader, binaryProperty, propertyType);
        }

        public short BinaryConvertShortValue(BinaryReader binaryReader, FBXProperty binaryProperty, char propertyType)
        {
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = binaryReader.ReadByte();
                        return value;
                    }
                case 'Y':
                case 'y':
                    {
                        var value = binaryReader.ReadInt16();
                        return value;
                    }
                case 'B':
                case 'b':
                    {
                        var value = binaryReader.ReadInt32();
                        return (short)value;
                    }
                case 'I':
                case 'i':
                    {
                        var value = binaryReader.ReadInt32();
                        return (short)value;
                    }
                case 'L':
                case 'l':
                    {
                        var value = binaryReader.ReadInt64();
                        return (short)value;
                    }
                case 'F':
                case 'f':
                    {
                        var value = binaryReader.ReadSingle();
                        return (short)value;
                    }
                case 'D':
                case 'd':
                    {
                        var value = binaryReader.ReadDouble();
                        return (short)value;
                    }
            }

            return default(short);
        }

        private int BinaryGetIntValue(int index)
        {
            var binaryProperty = GetValue(index);
            Processor.FBXBinaryReader.BaseStream.Seek(binaryProperty.Position, SeekOrigin.Begin);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return BinaryConvertIntValue(Processor.FBXBinaryReader, binaryProperty, propertyType);
        }

        public int BinaryConvertIntValue(BinaryReader binaryReader, FBXProperty binaryProperty, char propertyType)
        {
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = binaryReader.ReadByte();
                        return value;
                    }
                case 'Y':
                case 'y':
                    {
                        var value = binaryReader.ReadInt16();
                        return value;
                    }
                case 'B':
                case 'b':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'I':
                case 'i':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'L':
                case 'l':
                    {
                        var value = binaryReader.ReadInt64();
                        return (int)value;
                    }
                case 'F':
                case 'f':
                    {
                        var value = binaryReader.ReadSingle();
                        return (int)value;
                    }
                case 'D':
                case 'd':
                    {
                        var value = binaryReader.ReadDouble();
                        return (int)value;
                    }
            }

            return default(int);
        }

        private long BinaryGetLongValue(int index)
        {
            var binaryProperty = GetValue(index);
            Processor.FBXBinaryReader.BaseStream.Seek(binaryProperty.Position, SeekOrigin.Begin);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return BinaryConvertLongValue(Processor.FBXBinaryReader, binaryProperty, propertyType);
        }

        public long BinaryConvertLongValue(BinaryReader binaryReader, FBXProperty binaryProperty, char propertyType)
        {
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = binaryReader.ReadByte();
                        return value;
                    }
                case 'Y':
                case 'y':
                    {
                        var value = binaryReader.ReadInt16();
                        return value;
                    }
                case 'B':
                case 'b':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'I':
                case 'i':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'L':
                case 'l':
                    {
                        var value = binaryReader.ReadInt64();
                        return value;
                    }
                case 'F':
                case 'f':
                    {
                        var value = binaryReader.ReadSingle();
                        return (long)value;
                    }
                case 'D':
                case 'd':
                    {
                        var value = binaryReader.ReadDouble();
                        return (long)value;
                    }
            }

            return default(long);
        }

        private float BinaryGetFloatValue(int index)
        {
            var binaryProperty = GetValue(index);
            Processor.FBXBinaryReader.BaseStream.Seek(binaryProperty.Position, SeekOrigin.Begin);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return BinaryConvertFloatValue(Processor.FBXBinaryReader, binaryProperty, propertyType);
        }

        public float BinaryConvertFloatValue(BinaryReader binaryReader, FBXProperty binaryProperty, char propertyType)
        {
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = binaryReader.ReadByte();
                        return value;
                    }
                case 'Y':
                case 'y':
                    {
                        var value = binaryReader.ReadInt16();
                        return value;
                    }
                case 'B':
                case 'b':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'I':
                case 'i':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'L':
                case 'l':
                    {
                        var value = binaryReader.ReadInt64();
                        return value;
                    }
                case 'F':
                case 'f':
                    {
                        var value = binaryReader.ReadSingle();
                        return value;
                    }
                case 'D':
                case 'd':
                    {
                        var value = binaryReader.ReadDouble();
                        return (float)(FbxReader.FBXConversionPrecision * value);
                    }
            }

            return default(float);
        }

        private double BinaryGetDoubleValue(int index)
        {
            var binaryProperty = GetValue(index);
            Processor.FBXBinaryReader.BaseStream.Seek(binaryProperty.Position, SeekOrigin.Begin);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return BinaryConvertDoubleValue(Processor.FBXBinaryReader, binaryProperty, propertyType);
        }

        public double BinaryConvertDoubleValue(BinaryReader binaryReader, FBXProperty binaryProperty, char propertyType)
        {
            switch (propertyType)
            {
                case 'R':
                case 'C':
                case 'c':
                    {
                        var value = binaryReader.ReadByte();
                        return value;
                    }
                case 'Y':
                case 'y':
                    {
                        var value = binaryReader.ReadInt16();
                        return value;
                    }
                case 'B':
                case 'b':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'I':
                case 'i':
                    {
                        var value = binaryReader.ReadInt32();
                        return value;
                    }
                case 'L':
                case 'l':
                    {
                        var value = binaryReader.ReadInt64();
                        return value;
                    }
                case 'F':
                case 'f':
                    {
                        var value = binaryReader.ReadSingle();
                        return value;
                    }
                case 'D':
                case 'd':
                    {
                        var value = binaryReader.ReadDouble();
                        return value;
                    }
            }

            return default(double);
        }

        public PropertyAccessorByte GetByteValues()
        {
            return new PropertyAccessorByte(this);
        }

        private PropertyAccessorShort GetShortValues()
        {
            return new PropertyAccessorShort(this);
        }

        public PropertyAccessorIEE754 GetIEE754Values()
        {
            return new PropertyAccessorIEE754(this);
        }

        public PropertyAccessorInt GetIntValues()
        {
            return new PropertyAccessorInt(this);
        }

        public PropertyAccessorLong GetLongValues(bool isTime = false)
        {
            return new PropertyAccessorLong(this, isTime);
        }

        public PropertyAccessorFloat GetFloatValues()
        {
            return new PropertyAccessorFloat(this);
        }

        private PropertyAccessorDouble GetDoubleValues()
        {
            return new PropertyAccessorDouble(this);
        }

        private bool BinaryGetBoolValue(int index)
        {
            return BinaryGetIntValue(index) == 1;
        }

        private Vector2 BinaryGetVector2Value(int index)
        {
            var x = BinaryGetFloatValue(index);
            var y = BinaryGetFloatValue(index + 1);
            return new Vector2(x, y);
        }

        private Vector3 BinaryGetVector3Value(int index)
        {
            var x = BinaryGetFloatValue(index);
            var y = BinaryGetFloatValue(index + 1);
            var z = BinaryGetFloatValue(index + 2);
            return new Vector3(x, y, z);
        }

        private Vector4 BinaryGetVector4Value(int index)
        {
            var x = BinaryGetFloatValue(index);
            var y = BinaryGetFloatValue(index + 1);
            var z = BinaryGetFloatValue(index + 2);
            var w = BinaryGetFloatValue(index + 3);
            return new Vector4(x, y, z, w);
        }

        private Color BinaryGetColorValue(int index)
        {
            var x = BinaryGetFloatValue(index);
            var y = BinaryGetFloatValue(index + 1);
            var z = BinaryGetFloatValue(index + 2);
            return new Color(x, y, z, 1f);
        }

        private Color BinaryGetColorAlphaValue(int index)
        {
            var x = BinaryGetFloatValue(index);
            var y = BinaryGetFloatValue(index + 1);
            var z = BinaryGetFloatValue(index + 2);
            var w = BinaryGetFloatValue(index + 3);
            return new Color(x, y, z, w);
        }

        private Matrix4x4 BinaryGetMatrixValue()
        {
            var matrix = Matrix4x4.identity;
            var values = GetFloatValues();
            for (var i = 0; i < values.Count; i++)
            {
                matrix[i] = values[i];
                if (i >= 16)
                {
                    break;
                }
            }
            return matrix;
        }

        private int BinaryGetPropertyArrayLength()
        {
            if (ArrayLength > 0)
            {
                return ArrayLength;
            }
            if (_valueCount == 0)
            {
                return 0;
            }
            var binaryProperty = GetValue(0);
            binaryProperty.GetPropertyData(this, out var propertyType, out var compressedLength, out var encoded, out var arrayLength, out var innerDataLength);
            return arrayLength;
        }
        #endregion

        #region ASCII

        private string ASCIIGetProperty(int index, bool isNumber, bool hashOnly)
        {
            var property = GetValue(index);
            return Processor.ActiveASCIIReader.GetPropertyStringValue(property, isNumber, hashOnly);
        }

        public IEnumerator<byte> ASCIIGetPropertyEnumerator()
        {
            var property = GetValue(0);
            return Processor.ActiveASCIIReader.GetPropertyStringValueEnumerator(property);
        }

        private string ASCIIGetStringValue(int index, bool hashOnly)
        {
            var property = ASCIIGetProperty(index, false, hashOnly);
            return property;
        }

        public byte ASCIIGetByteValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            byte.TryParse(property, out var value);
            return value;
        }

        public short ASCIIGetShortValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            short.TryParse(property, out var value);
            return value;
        }

        public int ASCIIGetIntValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            int.TryParse(property, out var value);
            return value;
        }

        public long ASCIIGetLongValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            long.TryParse(property, out var value);
            return value;
        }

        public float ASCIIGetFloatValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            float.TryParse(property, NumberStyles.Any, CultureInfo.InvariantCulture, out var value);
            return value;
        }

        public double ASCIIGetDoubleValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            double.TryParse(property, NumberStyles.Any, CultureInfo.InvariantCulture, out var value);
            return value;
        }

        private bool ASCIIGetBoolValue(int index)
        {
            var property = ASCIIGetProperty(index, true, false);
            int.TryParse(property, out var value);
            return value != 0;
        }

        private Vector2 ASCIIGetVector2Value(int index)
        {
            var x = ASCIIGetFloatValue(index + 0);
            var y = ASCIIGetFloatValue(index + 1);
            return new Vector2(x, y);
        }

        private Vector3 ASCIIGetVector3Value(int index)
        {
            var x = ASCIIGetFloatValue(index + 0);
            var y = ASCIIGetFloatValue(index + 1);
            var z = ASCIIGetFloatValue(index + 2);
            return new Vector3(x, y, z);
        }

        private Vector4 ASCIIGetVector4Value(int index)
        {
            var x = ASCIIGetFloatValue(index + 0);
            var y = ASCIIGetFloatValue(index + 1);
            var z = ASCIIGetFloatValue(index + 2);
            var w = ASCIIGetFloatValue(index + 3);
            return new Vector4(x, y, z, w);
        }

        private Color ASCIIGetColorValue(int index)
        {
            var x = ASCIIGetFloatValue(index + 0);
            var y = ASCIIGetFloatValue(index + 1);
            var z = ASCIIGetFloatValue(index + 2);
            return new Color(x, y, z, 1f);
        }

        private Color ASCIIGetColorAlphaValue(int index)
        {
            var x = ASCIIGetFloatValue(index + 0);
            var y = ASCIIGetFloatValue(index + 1);
            var z = ASCIIGetFloatValue(index + 2);
            var w = ASCIIGetFloatValue(index + 3);
            return new Color(x, y, z, w);
        }

        private Matrix4x4 ASCIIGetMatrixValue()
        {
            var matrix = new Matrix4x4();
            for (var i = 0; i < 16; i++)
            {
                matrix[i] = ASCIIGetFloatValue(i);
            }
            return matrix;
        }
        #endregion

        #region Fast binary array access

        private bool _arrayCacheChecked;
        private byte[] _arrayData;
        private int _arrayDataLength;
        private char _arrayType;
        private int _arrayElementSize;

        /// <summary>
        /// Parses the array property header.
        /// </summary>
        /// <returns><c>true</c> when this property is a binary array and its buffer is available.</returns>
        private bool EnsureArrayCache()
        {
            if (_arrayCacheChecked)
            {
                return _arrayData != null;
            }
            _arrayCacheChecked = true;
            if (IsASCII || _values == null || _valueCount == 0)
            {
                return false;
            }
            var property = GetValue(0);
            Processor.ReleaseActiveBinaryReader();
            property.GetPropertyData(this, out var propertyType, out _, out var encoded, out var arrayLength, out _);
            switch (propertyType)
            {
                case 'b':
                case 'R':
                case 'c':
                case 'y':
                case 'i':
                case 'f':
                case 'd':
                case 'l':
                    break;
                default:
                    return false;
            }
            var dataSize = FBXProperty.GetDataSize(propertyType, arrayLength, out var subDataSize);
            if (subDataSize <= 0 || dataSize <= 0)
            {
                return false;
            }
            var stream = Processor.FBXBinaryReader.BaseStream;
            var buffer = new byte[dataSize];
            if (encoded)
            {
                stream.Seek(2, SeekOrigin.Current);
                using (var inflateStream = new DeflateStream(stream, CompressionMode.Decompress, true))
                {
                    ReadFully(inflateStream, buffer, dataSize);
                }
            }
            else
            {
                ReadFully(stream, buffer, dataSize);
            }
            _arrayData = buffer;
            _arrayDataLength = dataSize;
            _arrayType = propertyType;
            _arrayElementSize = subDataSize;
            return true;
        }

        private static void ReadFully(Stream stream, byte[] buffer, int count)
        {
            var offset = 0;
            while (offset < count)
            {
                var read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                {
                    break;
                }
                offset += read;
            }
        }

        private bool InRange(int offset, int width)
        {
            return offset >= 0 && offset + width <= _arrayDataLength;
        }

        /// <summary>
        /// Gets the bytes of a binary blob property without copying them.
        /// </summary>
        /// <param name="buffer">Receives the buffer holding the blob. Callers must not modify it.</param>
        /// <param name="length">Receives the number of valid bytes at the start of the buffer.</param>
        /// <returns><c>true</c> when this property is a binary blob and its bytes are available.</returns>
        public bool TryGetRawBuffer(out byte[] buffer, out int length)
        {
            buffer = null;
            length = 0;
            if (!EnsureArrayCache() || _arrayType != 'R')
            {
                return false;
            }
            buffer = _arrayData;
            length = _arrayDataLength;
            return true;
        }

        public bool TryArrayGetFloat(int index, out float value)
        {
            value = default;
            if (!EnsureArrayCache())
            {
                return false;
            }
            var offset = index * _arrayElementSize;
            switch (_arrayType)
            {
                case 'R':
                case 'c':
                    if (InRange(offset, 1)) value = _arrayData[offset];
                    break;
                case 'y':
                    if (InRange(offset, 2)) value = BitConverter.ToInt16(_arrayData, offset);
                    break;
                case 'b':
                case 'i':
                    if (InRange(offset, 4)) value = BitConverter.ToInt32(_arrayData, offset);
                    break;
                case 'l':
                    if (InRange(offset, 8)) value = BitConverter.ToInt64(_arrayData, offset);
                    break;
                case 'f':
                    if (InRange(offset, 4)) value = BitConverter.ToSingle(_arrayData, offset);
                    break;
                case 'd':
                    if (InRange(offset, 8)) value = (float)(FbxReader.FBXConversionPrecision * BitConverter.ToDouble(_arrayData, offset));
                    break;
            }
            return true;
        }

        public bool TryArrayGetDouble(int index, out double value)
        {
            value = default;
            if (!EnsureArrayCache())
            {
                return false;
            }
            var offset = index * _arrayElementSize;
            switch (_arrayType)
            {
                case 'R':
                case 'c':
                    if (InRange(offset, 1)) value = _arrayData[offset];
                    break;
                case 'y':
                    if (InRange(offset, 2)) value = BitConverter.ToInt16(_arrayData, offset);
                    break;
                case 'b':
                case 'i':
                    if (InRange(offset, 4)) value = BitConverter.ToInt32(_arrayData, offset);
                    break;
                case 'l':
                    if (InRange(offset, 8)) value = BitConverter.ToInt64(_arrayData, offset);
                    break;
                case 'f':
                    if (InRange(offset, 4)) value = BitConverter.ToSingle(_arrayData, offset);
                    break;
                case 'd':
                    if (InRange(offset, 8)) value = BitConverter.ToDouble(_arrayData, offset);
                    break;
            }
            return true;
        }

        public bool TryArrayGetInt(int index, out int value)
        {
            value = default;
            if (!EnsureArrayCache())
            {
                return false;
            }
            var offset = index * _arrayElementSize;
            switch (_arrayType)
            {
                case 'R':
                case 'c':
                    if (InRange(offset, 1)) value = _arrayData[offset];
                    break;
                case 'y':
                    if (InRange(offset, 2)) value = BitConverter.ToInt16(_arrayData, offset);
                    break;
                case 'b':
                case 'i':
                    if (InRange(offset, 4)) value = BitConverter.ToInt32(_arrayData, offset);
                    break;
                case 'l':
                    if (InRange(offset, 8)) value = (int)BitConverter.ToInt64(_arrayData, offset);
                    break;
                case 'f':
                    if (InRange(offset, 4)) value = (int)BitConverter.ToSingle(_arrayData, offset);
                    break;
                case 'd':
                    if (InRange(offset, 8)) value = (int)BitConverter.ToDouble(_arrayData, offset);
                    break;
            }
            return true;
        }

        public bool TryArrayGetLong(int index, out long value)
        {
            value = default;
            if (!EnsureArrayCache())
            {
                return false;
            }
            var offset = index * _arrayElementSize;
            switch (_arrayType)
            {
                case 'R':
                case 'c':
                    if (InRange(offset, 1)) value = _arrayData[offset];
                    break;
                case 'y':
                    if (InRange(offset, 2)) value = BitConverter.ToInt16(_arrayData, offset);
                    break;
                case 'b':
                case 'i':
                    if (InRange(offset, 4)) value = BitConverter.ToInt32(_arrayData, offset);
                    break;
                case 'l':
                    if (InRange(offset, 8)) value = BitConverter.ToInt64(_arrayData, offset);
                    break;
                case 'f':
                    if (InRange(offset, 4)) value = (long)BitConverter.ToSingle(_arrayData, offset);
                    break;
                case 'd':
                    if (InRange(offset, 8)) value = (long)BitConverter.ToDouble(_arrayData, offset);
                    break;
            }
            return true;
        }

        public bool TryArrayGetShort(int index, out short value)
        {
            value = default;
            if (!TryArrayGetLong(index, out var longValue))
            {
                return false;
            }
            value = (short)longValue;
            return true;
        }

        public bool TryArrayGetByte(int index, out byte value)
        {
            value = default;
            if (!TryArrayGetLong(index, out var longValue))
            {
                return false;
            }
            value = (byte)longValue;
            return true;
        }

        /// <summary>
        /// Reads the raw 32 bits at the given element position.
        /// </summary>
        public bool TryArrayGetRawInt32(int index, out int value)
        {
            value = default;
            if (!EnsureArrayCache())
            {
                return false;
            }
            var offset = index * _arrayElementSize;
            if (InRange(offset, 4))
            {
                value = BitConverter.ToInt32(_arrayData, offset);
            }
            return true;
        }

        #endregion

        public FBXProperty this[int i] => GetValue(i);
    }
}
