/*
 *  Liquid Fast Infoset - XML Compression Library
 *  Copyright © 2001-2026 Liquid Technologies Limited. All rights reserved.
 *  
 *  This program is free software: you can redistribute it and/or modify
 *  it under the terms of the GNU Affero General Public License as
 *  published by the Free Software Foundation, either version 3 of the
 *  License, or (at your option) any later version.
 *  
 *  This program is distributed in the hope that it will be useful,
 *  but WITHOUT ANY WARRANTY; without even the implied warranty of
 *  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 *  GNU Affero General Public License for more details.
 *  
 *  You should have received a copy of the GNU Affero General Public License
 *  along with this program.  If not, see <https://www.gnu.org/licenses/>.
 *  
 *  For product and commercial licensing details please contact us:
 *  https://www.liquid-technologies.com
 */

using System.Globalization;
using System.Text;

namespace LiquidTechnologies.FastInfoset
{
    #region class FIEncoding
    /// <summary>
    /// Abstract base class of Fast Infoset encodings <see cref="FIRestrictedAlphabet"/> and <see cref="FIEncodingAlgorithm"/>.
    /// </summary>
    public abstract class FIEncoding
    {
        /// <summary>
        /// Creates an instance of FIEncoding.
        /// </summary>
        public FIEncoding() { }

        /// <summary>
        /// Method used to encode the data in the derived concrete class.
        /// </summary>
        /// <param name="data">Data to encode</param>
        /// <returns>Encoded data.</returns>
        /// <remarks>The data to encode should be of a type expected by the specific derived concrete class.</remarks>
        public abstract byte[] Encode(object data);

        /// <summary>
        /// Method used to decode the data in the derived concrete class. 
        /// </summary>
        /// <param name="data">Data to decode</param>
        /// <returns>Decoded data</returns>
        /// <remarks>The decoded data must always return as a string value as this will be read by the FIReader as if it were over a standard XML text document. The string returned may be string representation of binary data, e.g. Hex or Base64 encoded. The client would be expected to decode to binary data as required in the same way they would if they were reading an plain XML text document.</remarks>
        public abstract string Decode(byte[] data);

        internal int TableIndex { get; set; }
    }
    #endregion

    #region FIRestrictedAlphabet
    /// <summary>
    /// Implementation of Fast Infoset Restricted Alphabet [X.891 Section 8.2].
    /// </summary>
    internal class FIRestrictedAlphabet : FIEncoding
    {
        /// <summary>
        /// Creates an instance of FIRestrictedAlphabet using the specified characters.
        /// </summary>
        /// <param name="alphabetChars">Characters that form the Restricted Alphabet.</param>
        /// <remarks><para>Each entry in the restricted alphabet table shall be an ordered set of distinct ISO/IEC 10646 characters of any size between 2 and 220 characters.</para><para>NOTE – A restricted alphabet permits a compact encoding of any character string consisting entirely of characters from that set, through the assignment of progressive integers to the characters in the set and the use of those integers to encode the characters of the string [X.891 Section 7.17.6].</para></remarks>
        internal FIRestrictedAlphabet(string alphabetChars)
        {
            _alphabetChars = alphabetChars;
        }

        #region Overrides
        public override byte[] Encode(object data)
        {
            if (data == null)
                return new byte[0];

            string? strVal = data as string;

            if (strVal == null)
                throw new LtFastInfosetException("Failed to write FastInfoset. Invalid Restricted Alphabet. Data must be of type string.");

            if (strVal.Length == 0)
                return new byte[0];

            int bits = BitsPerCharacter();

            // [X.891 Section 7.17.6] each character is written as its position in the alphabet using 'bits' bits,
            // most significant bit first. Any unused bits in the last octet are set to 1.
            MemoryStream buffer = new MemoryStream((strVal.Length * bits + 7) / 8);
            long pending = 0;
            int pendingBits = 0;

            foreach (char c in strVal)
            {
                int pos = AlphabetChars.IndexOf(c);
                if (pos == -1)
                    throw new LtFastInfosetException("Failed to write FastInfoset. Character not found in Restricted Alphabet [" + c + "].");

                pending = (pending << bits) | (uint)pos;
                pendingBits += bits;

                while (pendingBits >= 8)
                {
                    pendingBits -= 8;
                    buffer.WriteByte((byte)(pending >> pendingBits));
                }
                pending &= (1L << pendingBits) - 1;
            }

            if (pendingBits > 0)
            {
                int padding = 8 - pendingBits;
                buffer.WriteByte((byte)((pending << padding) | ((1L << padding) - 1)));
            }

            return buffer.ToArray();
        }

        public override string Decode(byte[] data)
        {
            int bits = BitsPerCharacter();

            // a value with all bits set marks the padding at the end of the last octet
            int terminator = (1 << bits) - 1;

            StringBuilder buffer = new StringBuilder((data.Length * 8) / bits);
            long pending = 0;
            int pendingBits = 0;

            foreach (byte b in data)
            {
                pending = (pending << 8) | b;
                pendingBits += 8;

                while (pendingBits >= bits)
                {
                    pendingBits -= bits;
                    int pos = (int)(pending >> pendingBits);
                    pending &= (1L << pendingBits) - 1;

                    if (pos == terminator)
                        return buffer.ToString();

                    if (pos >= AlphabetChars.Length)
                        throw new LtFastInfosetException("Failed to parse FastInfoset. Invalid Encoding of Restricted Alphabet. Character index " + pos + " is outside the alphabet.");

                    buffer.Append(AlphabetChars[pos]);
                }
            }

            // any bits left over are padding
            return buffer.ToString();
        }
        #endregion

        /// <summary>
        /// The number of bits used for each character: enough to hold every position in the alphabet
        /// plus the all-ones terminator [X.891 Section 8.2.2].
        /// </summary>
        private int BitsPerCharacter()
        {
            int alphabetCount = AlphabetChars.Length;

            if (alphabetCount < 2 || alphabetCount > FIConsts.TWO_POWER_TWENTY)
                throw new LtFastInfosetException("Invalid Restricted Alphabet. Alphabet must contain between 2 and 2^20 characters.");

            int bits = 2;
            while ((1 << bits) <= alphabetCount) bits++;
            return bits;
        }

        internal string AlphabetChars { get { return _alphabetChars; } }

        private string _alphabetChars;
    }
    #endregion
    internal class InternalEncodingAlgorithm : FIEncoding
    {
        #region Enums
        internal enum EncodingType
        {
            None,
            HexadecimalEncoding,
            Base64Encoding,
            ShortEncoding,
            IntEncoding,
            LongEncoding,
            BooleanEncoding,
            FloatEncoding,
            DoubleEncoding,
            UUIDEncoding,
            CDataEncoding
        }
        #endregion

        #region Constructors
        private InternalEncodingAlgorithm(EncodingType type)
        {
            _type = type;
            TableIndex = (int)type;
        }

        // One instance of each built-in algorithm. They never change, so readers and writers on any thread can share them.
        private static readonly InternalEncodingAlgorithm[] _builtIn = CreateBuiltIn();

        private static InternalEncodingAlgorithm[] CreateBuiltIn()
        {
            InternalEncodingAlgorithm[] builtIn = new InternalEncodingAlgorithm[(int)EncodingType.CDataEncoding + 1];
            for (int i = (int)EncodingType.HexadecimalEncoding; i < builtIn.Length; i++)
                builtIn[i] = new InternalEncodingAlgorithm((EncodingType)i);
            return builtIn;
        }

        /// <summary>
        /// Gets the built-in encoding algorithm [X.891 Section 10].
        /// </summary>
        internal static InternalEncodingAlgorithm BuiltIn(EncodingType type)
        {
            if ((type < EncodingType.HexadecimalEncoding) || (type > EncodingType.CDataEncoding))
                throw new ArgumentOutOfRangeException(nameof(type));

            return _builtIn[(int)type];
        }
        #endregion

        #region Encode Methods
        internal static byte[] ShortEncoding(short s)
        {
            byte[] data = new byte[2];
            data[0] = (byte)(s >> 8);
            data[1] = (byte)(s & 0xFF);
            return data;
        }

        internal static byte[] IntEncoding(int i)
        {
            byte[] data = new byte[4];
            data[0] = (byte)(i >> 24);
            data[1] = (byte)(i >> 16);
            data[2] = (byte)(i >> 8);
            data[3] = (byte)(i & 0xFF);
            return data;
        }

        internal static byte[] LongEncoding(long l)
        {
            byte[] data = new byte[8];
            data[0] = (byte)(l >> 56);
            data[1] = (byte)(l >> 48);
            data[2] = (byte)(l >> 40);
            data[3] = (byte)(l >> 32);
            data[4] = (byte)(l >> 24);
            data[5] = (byte)(l >> 16);
            data[6] = (byte)(l >> 8);
            data[7] = (byte)(l & 0xFF);
            return data;
        }

        internal static byte[] BooleanEncoding(bool b)
        {
            byte[] data = new byte[1];
            // first 4 bits specify number of unused bits
            if (b)
                // 00111000
                data[0] = 0x38;
            else
                // 00110000
                data[0] = 0x30;
            return data;
        }

        internal static byte[] FloatEncoding(float f)
        {
            byte[] data = new byte[4];
            // convert bits into an int
            Int32 i = BitConverter.ToInt32(BitConverter.GetBytes(f), 0);
            data[0] = (byte)(i >> 24);
            data[1] = (byte)(i >> 16);
            data[2] = (byte)(i >> 8);
            data[3] = (byte)(i & 0xFF);
            return data;
        }

        internal static byte[] DoubleEncoding(double d)
        {
            byte[] data = new byte[8];

            // convert bits into an int
            long l = BitConverter.ToInt64(BitConverter.GetBytes(d), 0);
            data[0] = (byte)(l >> 56);
            data[1] = (byte)(l >> 48);
            data[2] = (byte)(l >> 40);
            data[3] = (byte)(l >> 32);
            data[4] = (byte)(l >> 24);
            data[5] = (byte)(l >> 16);
            data[6] = (byte)(l >> 8);
            data[7] = (byte)(l & 0xFF);
            return data;
        }
        #endregion

        #region Decoder Methods
        internal static String HexDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            char[] a = new char[length * 2];
            for (uint i = 0; i < length; i++)
            {
                a[i * 2] = _hexLookup[(0xF0 & data[i]) >> 4];
                a[i * 2 + 1] = _hexLookup[(0x0F & data[i])];
            }
            return new string(a);
        }

        // Each decoder below produces the character string that the algorithm encodes [X.891 Section 10], so decoding is
        // reversible [X.891 Section 8.3.3]. Lists of values are separated by a single SPACE, and numbers never depend on the
        // current culture.

        private static void ThrowIfInvalidLength(byte[] data, int multiple, string name)
        {
            if ((data.Length == 0) || ((data.Length % multiple) != 0))
                throw new LtFastInfosetException($"Invalid value [{HexDecoding(data)}] for {name} byte encoding.");
        }

        internal static string ShortDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            ThrowIfInvalidLength(data, 2, "SHORT");

            StringBuilder sb = new StringBuilder();
            for (int dw = 0; dw < data.Length; dw += 2)
            {
                if (dw > 0)
                    sb.Append(' ');

                short s = (short)((data[dw] << 8) | data[dw + 1]);
                sb.Append(s.ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        internal static string IntDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            ThrowIfInvalidLength(data, 4, "INT");

            StringBuilder sb = new StringBuilder();
            for (int dw = 0; dw < data.Length; dw += 4)
            {
                if (dw > 0)
                    sb.Append(' ');

                sb.Append(ReadInt32(data, dw).ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        internal static string LongDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            ThrowIfInvalidLength(data, 8, "LONG");

            StringBuilder sb = new StringBuilder();
            for (int dw = 0; dw < data.Length; dw += 8)
            {
                if (dw > 0)
                    sb.Append(' ');

                sb.Append(ReadInt64(data, dw).ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        // [X.891 Section 10.7] The first 4 bits are the number of unused bits in the last octet, then one bit for each
        // word "false" or "true", starting at the fifth bit of the first octet.
        internal static string BooleanDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            if (data.Length == 0)
                throw new LtFastInfosetException("Invalid value [] for BOOLEAN byte encoding.");

            // at most 3 unused bits if there is only one octet, otherwise at most 7
            int unusedBits = data[0] >> 4;
            if (unusedBits > ((data.Length == 1) ? 3 : 7))
                throw new LtFastInfosetException($"Invalid value [{HexDecoding(data)}] for BOOLEAN byte encoding.");

            int bitCount = (data.Length * 8) - 4 - unusedBits;

            StringBuilder sb = new StringBuilder();
            for (int n = 0; n < bitCount; n++)
            {
                if (n > 0)
                    sb.Append(' ');

                int bit = n + 4;
                sb.Append(((data[bit / 8] >> (7 - (bit % 8))) & 0x01) != 0 ? "true" : "false");
            }

            return sb.ToString();
        }

        internal static string FloatDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            ThrowIfInvalidLength(data, 4, "FLOAT");

            StringBuilder sb = new StringBuilder();
            for (int dw = 0; dw < data.Length; dw += 4)
            {
                if (dw > 0)
                    sb.Append(' ');

                float f = BitConverter.ToSingle(BitConverter.GetBytes(ReadInt32(data, dw)), 0);
                sb.Append(CanonicalFloatingPoint(f, true));
            }

            return sb.ToString();
        }

        internal static string DoubleDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            ThrowIfInvalidLength(data, 8, "DOUBLE");

            StringBuilder sb = new StringBuilder();
            for (int dw = 0; dw < data.Length; dw += 8)
            {
                if (dw > 0)
                    sb.Append(' ');

                double d = BitConverter.ToDouble(BitConverter.GetBytes(ReadInt64(data, dw)), 0);
                sb.Append(CanonicalFloatingPoint(d, false));
            }

            return sb.ToString();
        }

        // [X.891 Section 10.10] Lower case hexadecimal, with HYPHEN-MINUS at positions 9, 14, 19 and 24 (counting from one).
        internal static string UUIDDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            ThrowIfInvalidLength(data, 16, "UUID");

            StringBuilder sb = new StringBuilder();
            for (int dw = 0; dw < data.Length; dw++)
            {
                int n = dw % 16;
                if (n == 0 && dw > 0)
                    sb.Append(' ');
                else if (n == 4 || n == 6 || n == 8 || n == 10)
                    sb.Append('-');

                sb.Append(_hexLookupLower[data[dw] >> 4]);
                sb.Append(_hexLookupLower[data[dw] & 0x0F]);
            }

            return sb.ToString();
        }

        private static int ReadInt32(byte[] data, int offset)
        {
            return (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
        }

        private static long ReadInt64(byte[] data, int offset)
        {
            return ((long)(uint)ReadInt32(data, offset) << 32) | (uint)ReadInt32(data, offset + 4);
        }

        // The canonical lexical form of an xs:float or xs:double [X.891 Sections 10.8.1 d) and 10.9.1 b), XML Schema
        // Part 2 Sections 3.2.4.2 and 3.2.5.2]: one non-zero digit before the FULL STOP, at least one after it, no
        // trailing zeros, then 'E' and the exponent, e.g. "1.0E0", "-1.25E-3". It uses the fewest digits that give back
        // exactly the same value, on every .NET runtime.
        internal static string CanonicalFloatingPoint(double value, bool isFloat)
        {
            if (double.IsNaN(value))
                return "NaN";
            if (double.IsPositiveInfinity(value))
                return "INF";
            if (double.IsNegativeInfinity(value))
                return "-INF";
            if (value == 0)
                // keep the sign of negative zero, so the encoding is reversible
                return (BitConverter.DoubleToInt64Bits(value) < 0) ? "-0.0E0" : "0.0E0";

            // float needs at most 9 significant digits and double 17 to give back the same value
            int maxDigits = isFloat ? 9 : 17;
            string text = string.Empty;
            for (int digits = 1; digits <= maxDigits; digits++)
            {
                text = value.ToString("E" + (digits - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                // TryParse, as with too few digits the text can be out of range (e.g. "2E+038" for float.MaxValue),
                // which .NET Framework doesn't parse
                bool sameValue = isFloat
                    ? (float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && (f == (float)value))
                    : (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && (d == value));
                if (sameValue)
                    break;
            }

            // text is like "-1.2500E-003"
            int e = text.IndexOf('E');
            string mantissa = text.Substring(0, e);
            int exponent = int.Parse(text.Substring(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

            if (mantissa.IndexOf('.') < 0)
                mantissa += ".0";
            else
            {
                mantissa = mantissa.TrimEnd('0');
                if (mantissa.EndsWith(".", StringComparison.Ordinal))
                    mantissa += "0";
            }

            return mantissa + "E" + exponent.ToString(CultureInfo.InvariantCulture);
        }
        #endregion

        #region Overrides
        public override byte[] Encode(object val)
        {
            byte[]? data = null;

            switch (_type)
            {
                case EncodingType.HexadecimalEncoding:
                    data = (byte[])val;
                    break;
                case EncodingType.Base64Encoding:
                    data = (byte[])val;
                    break;
                case EncodingType.ShortEncoding:
                    data = ShortEncoding((short)val);
                    break;
                case EncodingType.IntEncoding:
                    data = IntEncoding((int)val);
                    break;
                case EncodingType.LongEncoding:
                    data = LongEncoding((long)val);
                    break;
                case EncodingType.BooleanEncoding:
                    data = BooleanEncoding((bool)val);
                    break;
                case EncodingType.FloatEncoding:
                    data = FloatEncoding((float)val);
                    break;
                case EncodingType.DoubleEncoding:
                    data = DoubleEncoding((double)val);
                    break;
                case EncodingType.UUIDEncoding:
                    data = (byte[])val;
                    break;
                case EncodingType.CDataEncoding:
                    data = System.Text.Encoding.UTF8.GetBytes((string)val);
                    break;
                default:
                    throw new LtFastInfosetException("Unknown Encoding");
            }

            return data;
        }

        public override string Decode(byte[] data)
        {
            string? val = null;

            switch (_type)
            {
                case EncodingType.HexadecimalEncoding:
                    val = HexDecoding(data);
                    break;
                case EncodingType.Base64Encoding:
                    val = Convert.ToBase64String(data);
                    break;
                case EncodingType.ShortEncoding:
                    val = ShortDecoding(data);
                    break;
                case EncodingType.IntEncoding:
                    val = IntDecoding(data);
                    break;
                case EncodingType.LongEncoding:
                    val = LongDecoding(data);
                    break;
                case EncodingType.BooleanEncoding:
                    val = BooleanDecoding(data);
                    break;
                case EncodingType.FloatEncoding:
                    val = FloatDecoding(data);
                    break;
                case EncodingType.DoubleEncoding:
                    val = DoubleDecoding(data);
                    break;
                case EncodingType.UUIDEncoding:
                    val = UUIDDecoding(data);
                    break;
                case EncodingType.CDataEncoding:
                    // GetString(data) doesn't exist in WindowsCE
                    val = System.Text.Encoding.UTF8.GetString(data, 0, data.Length);
                    break;
                default:
                    throw new LtFastInfosetException("Unknown Encoding");
            }

            return val;
        }
        #endregion

        internal EncodingType Encoding
        {
            get { return _type; }
        }

        private readonly EncodingType _type;
        // hexadecimal is upper case [X.891 Section 10.2.1], uuid is lower case [X.891 Section 10.10.1]
        private static readonly char[] _hexLookup = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'A', 'B', 'C', 'D', 'E', 'F' };
        private static readonly char[] _hexLookupLower = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'a', 'b', 'c', 'd', 'e', 'f' };
    }

    /// <summary>
    /// Base class for implementing custom Encoding Algorithms [X.891 Section 8.3].
    /// </summary>
    public abstract class FIEncodingAlgorithm : FIEncoding
    {
        /// <summary>
        /// Creates an instance of FIEncodingAlgorithm using the specified URI.
        /// </summary>
        /// <param name="uri">URI used as the unique identifier for this encoding.</param>
        /// <remarks><para>Each entry in this table specifies the encoding of a character string with some defined characteristics into an octet string [X.891 Section 7.17.7].</para><para>NOTE – The defined characteristics may refer to the length of the string, to the characters appearing in it, or to an arbitrarily complex pattern of characters.  In general, a given encoding algorithm applies only to a special and defined subset of the ISO/IEC 10646 character strings.</para></remarks>
        public FIEncodingAlgorithm(Uri uri)
        {
            if (uri == null)
                throw new ArgumentNullException("uri");

            _uri = uri;
        }

        /// <summary>
        /// Uniquely identifies this Encoding Algorithm
        /// </summary>
        public Uri URI
        {
            get { return _uri; }
        }

        private Uri _uri;
    }
}
