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
        internal InternalEncodingAlgorithm()
        {
            _type = EncodingType.None;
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

        internal static string ShortDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            if ((length % 2) != 0)
                throw new LtFastInfosetException($"Invalid value [{data}] for SHORT byte encoding.");

            StringBuilder sb = new StringBuilder();

            int dw = 0;
            while (true)
            {
                sb.Append(Convert.ToInt16((Int16)((data[dw++] << 8)
                    | data[dw++])).ToString());

                if (dw == length)
                    break;

                sb.Append(" ");
            }

            return sb.ToString();
        }

        internal static string IntDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            if ((length % 4) != 0)
                throw new LtFastInfosetException($"Invalid value [{data}] for INT byte encoding.");

            StringBuilder sb = new StringBuilder();

            int dw = 0;
            while (true)
            {
                sb.Append(Convert.ToInt32((data[dw++] << 24)
                    | (data[dw++] << 16)
                    | (data[dw++] << 8)
                    | data[dw++]).ToString());

                if (dw == length)
                    break;

                sb.Append(" ");
            }

            return sb.ToString();
        }

        internal static string LongDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            if ((length % 8) != 0)
                throw new LtFastInfosetException($"Invalid value [{data}] for LONG byte encoding.");

            StringBuilder sb = new StringBuilder();

            int dw = 0;
            while (true)
            {
                Int64 ll = ((Int64)data[dw++] << 56);
                ll |= ((Int64)data[dw++] << 48);
                ll |= ((Int64)data[dw++] << 40);
                ll |= ((Int64)data[dw++] << 32);
                ll |= ((Int64)data[dw++] << 24);
                ll |= ((Int64)data[dw++] << 16);
                ll |= ((Int64)data[dw++] << 8);
                ll |= ((Int64)data[dw++]);

                sb.Append(Convert.ToInt64(ll).ToString());

                if (dw == length)
                    break;

                sb.Append(" ");
            }

            return sb.ToString();
        }

        internal static string BooleanDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            StringBuilder sb = new StringBuilder();

            int dw = 0;

            byte by = data[dw++];

            // first 4 bits specify number of unused bits in last byte
            int nLastUnusedBits = ((by & 0xF0) >> 4);
            int nCurrentBit = 3;
            int nUnusedBits = 0;

            while (true)
            {
                if (dw == length)
                    nUnusedBits = nLastUnusedBits;

                for (; nCurrentBit >= nUnusedBits; nCurrentBit--)
                {
                    sb.Append((Convert.ToBoolean((by >> nCurrentBit) & 0x1)) ? "true" : "false");
                }

                if (dw == length)
                    break;

                by = data[dw++];

                sb.Append(" ");

                nCurrentBit = 7;
            }

            return sb.ToString();
        }

        internal static string FloatDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            if ((length % 4) != 0)
                throw new LtFastInfosetException($"Invalid value [{data}] for FLOAT byte encoding.");

            StringBuilder sb = new StringBuilder();

            int dw = 0;
            while (true)
            {
                // get float value into an int
                int n = ((data[dw++] << 24)
                    | (data[dw++] << 16)
                    | (data[dw++] << 8)
                    | data[dw++]);

                // convert bits to float
                sb.Append(BitConverter.ToSingle(BitConverter.GetBytes(n), 0).ToString(NumberFormatInfo.InvariantInfo));

                if (dw == length)
                    break;

                sb.Append(" ");
            }

            return sb.ToString();
        }

        internal static string DoubleDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            if ((length % 8) != 0)
                throw new LtFastInfosetException($"Invalid value [{data}] for DOUBLE byte encoding.");

            StringBuilder sb = new StringBuilder();

            int dw = 0;
            while (true)
            {
                Int64 ll = ((Int64)data[dw++] << 56);
                ll |= ((Int64)data[dw++] << 48);
                ll |= ((Int64)data[dw++] << 40);
                ll |= ((Int64)data[dw++] << 32);
                ll |= ((Int64)data[dw++] << 24);
                ll |= ((Int64)data[dw++] << 16);
                ll |= ((Int64)data[dw++] << 8);
                ll |= ((Int64)data[dw++]);

                // cast bits to double
                sb.Append(BitConverter.ToDouble(BitConverter.GetBytes(ll), 0).ToString(NumberFormatInfo.InvariantInfo));

                if (dw == length)
                    break;

                sb.Append(" ");
            }

            return sb.ToString();
        }

        internal static string UUIDDecoding(byte[] data)
        {
            if (data == null)
                return string.Empty;

            int length = data.Length;

            if ((length % 16) != 0)
                throw new LtFastInfosetException($"Invalid value [{data}] for UUID byte encoding.");

            StringBuilder sb = new StringBuilder();

            byte[] tempBuffer = new byte[16];
            int dw = 0;
            while (true)
            {
                Buffer.BlockCopy(data, dw, tempBuffer, 0, 16);
                sb.Append(HexDecoding(tempBuffer));
                dw += 16;

                if (dw == length)
                    break;

                sb.Append(" ");
            }

            return sb.ToString();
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
            set { _type = value; TableIndex = (int)value; }
        }

        protected EncodingType _type;
        private static char[] _hexLookup = { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'A', 'B', 'C', 'D', 'E', 'F' };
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
