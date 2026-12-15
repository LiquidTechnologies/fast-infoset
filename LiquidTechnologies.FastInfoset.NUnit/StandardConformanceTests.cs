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
using System.Xml;
using NUnit.Framework;

namespace LiquidTechnologies.FastInfoset.NUnit
{
    /// <summary>
    /// Behaviour required by X.891 that the writer and reader got wrong: empty values, the text produced by the built-in
    /// encoding algorithms (clause 10), encoding algorithm numbering (7.2.20), full tables (7.13.8) and table index 256.
    /// </summary>
    [TestFixture]
    public class StandardConformanceTests
    {
        private const byte End = 0xF0;

        #region Helpers
        private static List<string> ReadNodes(byte[] data, FIVocabularyManager? manager = null)
        {
            List<string> nodes = new List<string>();
            using FIReader reader = new FIReader(new MemoryStream(data), manager, null);
            while (reader.Read())
            {
                string node = $"{reader.NodeType} {reader.Name} {reader.Value}".Trim();
                if (reader.NodeType == XmlNodeType.Element)
                {
                    node += $" [{reader.NamespaceURI}]";
                    while (reader.MoveToNextAttribute())
                        node += $" {reader.Name}={reader.Value}";
                    reader.MoveToElement();
                }
                nodes.Add(node);
            }
            return nodes;
        }

        // A document <a>chunk</a>, where the chunk is the octets encoded with the given algorithm [X.891 C.7, C.15, C.20, C.24].
        // header is what follows the 4 byte document header: the optional components, e.g. an initial vocabulary.
        private static byte[] ChunkDocument(int algorithm, byte[] octets, params byte[] header)
        {
            List<byte> doc = new List<byte> { 0xE0, 0x00, 0x00, 0x01 };
            doc.AddRange(header.Length == 0 ? new byte[] { 0x00 } : header);
            doc.AddRange(new byte[] { 0x3C, 0x00, (byte)'a' });

            // '10' character chunk, '0' literal, '0' don't add to table, '11' encoding algorithm, then the index in 8 bits
            int index = algorithm - 1;
            doc.Add((byte)(0x8C | (index >> 6)));
            int lengthBits = (index & 0x3F) << 2;
            if (octets.Length <= 2)
                doc.Add((byte)(lengthBits | (octets.Length - 1)));
            else
            {
                Assert.That(octets.Length, Is.LessThanOrEqualTo(258));
                doc.Add((byte)(lengthBits | 0x02));
                doc.Add((byte)(octets.Length - 3));
            }

            doc.AddRange(octets);
            doc.AddRange(new byte[] { End, End });
            return doc.ToArray();
        }

        private static string DecodeChunk(int algorithm, params byte[] octets)
        {
            return DecodeChunk(ChunkDocument(algorithm, octets));
        }

        private static string DecodeChunk(byte[] document, FIVocabularyManager? manager = null)
        {
            using FIReader reader = new FIReader(new MemoryStream(document), manager, null);
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Text || reader.NodeType == XmlNodeType.CDATA)
                    return reader.Value;
            }
            Assert.Fail("No text found");
            return string.Empty;
        }

        private static byte[] BigEndian(float f)
        {
            byte[] bytes = BitConverter.GetBytes(f);
            if (BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            return bytes;
        }

        private static byte[] BigEndian(double d)
        {
            byte[] bytes = BitConverter.GetBytes(d);
            if (BitConverter.IsLittleEndian)
                Array.Reverse(bytes);
            return bytes;
        }

        private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

        // An encoding algorithm that decodes to a fixed label and the octets in hex, to tell algorithms apart
        private sealed class LabelEncoding : FIEncodingAlgorithm
        {
            private readonly string _label;

            public LabelEncoding(string uri, string label) : base(new Uri(uri)) { _label = label; }

            public override byte[] Encode(object data) => (byte[])data;

            public override string Decode(byte[] data) => _label + ":" + BitConverter.ToString(data);
        }
        #endregion

        #region Writer: empty values
        [Test]
        public void AttributeWithNoContentHasAnEmptyValue()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("e");
                w.WriteStartAttribute("a");
                w.WriteEndAttribute();
                w.WriteAttributeString("b", "v");
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element e [] a= b=v", "EndElement e" }));
        }

        [Test]
        public void EmptyDefaultNamespaceHasNoNamespaceName()
        {
            XmlDocument doc = FITestHelper.LoadXml("<a xmlns='urn:x'><b xmlns=''><c/></b></a>");
            byte[] data = FITestHelper.Encode(doc);

            // namespace attribute '110011' with no prefix and no namespace name [X.891 Section 7.12.6, C.12]
            Assert.That(Array.IndexOf(data, (byte)0xCC), Is.GreaterThan(0));
            Assert.That(Array.IndexOf(data, (byte)0xCD), Is.GreaterThan(0), "xmlns='urn:x' has a namespace name");

            XmlDocument result = FITestHelper.Decode(data);
            Assert.That(result.DocumentElement!.NamespaceURI, Is.EqualTo("urn:x"));
            Assert.That(result.DocumentElement.FirstChild!.NamespaceURI, Is.EqualTo(""));
            Assert.That(result.DocumentElement.FirstChild.FirstChild!.NamespaceURI, Is.EqualTo(""));
        }

        [Test]
        public void XmlnsAttributeWithNoContentIsAnEmptyDefaultNamespace()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a", "urn:x");
                w.WriteStartElement("b", "");
                w.WriteStartAttribute("xmlns");
                w.WriteEndAttribute();
                w.WriteEndElement();
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a [urn:x] xmlns=urn:x", "Element b [] xmlns=", "EndElement b", "EndElement a" }));
        }

        [Test]
        public void EmptyTextIsNotWritten()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteString("");
                w.WriteString("x");
                w.WriteString(null);
                w.WriteChars(new char[0], 0, 0);
                w.WriteElementString("b", "");
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a []", "Text  x", "Element b []", "EndElement b", "EndElement a" }));
        }

        [Test]
        public void EmptyCDataAndBase64AreNotWritten()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteCData("");
                w.WriteCData(null);
                w.WriteBase64(new byte[] { 1, 2, 3 }, 1, 0);
                w.WriteStartElement("b");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a []", "Element b []", "EndElement b", "EndElement a" }));
        }

        [Test]
        public void EmptyCDataAndBase64AttributesHaveAnEmptyValue()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteStartAttribute("x");
                w.WriteBase64(new byte[0], 0, 0);
                w.WriteEndAttribute();
                w.WriteStartAttribute("y");
                w.WriteCData("");
                w.WriteEndAttribute();
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a [] x= y=", "EndElement a" }));
        }

        [Test]
        public void EncodedAttributesOnOneElementKeepTheirOwnValue()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteStartAttribute("x");
                w.WriteBase64(new byte[] { 1, 2, 3 }, 0, 3);
                w.WriteEndAttribute();
                w.WriteStartAttribute("y");
                w.WriteRestrictedAlphabetString("12", 1);
                w.WriteEndAttribute();
                w.WriteStartAttribute("z");
                w.WriteBase64(new byte[] { 4, 5, 6 }, 0, 3);
                w.WriteEndAttribute();
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a [] x=AQID y=12 z=BAUG", "EndElement a" }));
        }

        [Test]
        public void CDataInAnAttributeIsWrittenAsText()
        {
            // the "cdata" encoding algorithm is only for CDATA sections [X.891 Section 10.11.3]
            byte[] cdata = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteStartAttribute("x");
                w.WriteString("1");
                w.WriteCData("<2>");
                w.WriteEndAttribute();
                w.WriteEndElement();
            });
            byte[] text = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteAttributeString("x", "1<2>");
                w.WriteEndElement();
            });
            Assert.That(cdata, Is.EqualTo(text));
        }

        private static IEnumerable<TestCaseData> ValuesInPieces()
        {
            TestCaseData Case(string name, string expected, Action<XmlWriter> body) => new TestCaseData(expected, body).SetArgDisplayNames(name);
            byte[] bytes = { 1, 2, 3, 4, 5, 6, 7, 8 };

            yield return Case("base64 3+3", "AQIDBAUG", w => { w.WriteBase64(bytes, 0, 3); w.WriteBase64(bytes, 3, 3); });
            yield return Case("base64 1+1", "AQI=", w => { w.WriteBase64(bytes, 0, 1); w.WriteBase64(bytes, 1, 1); });
            yield return Case("base64 4+0+3+1", "AQIDBAUGBwg=", w => { w.WriteBase64(bytes, 0, 4); w.WriteBase64(bytes, 0, 0); w.WriteBase64(bytes, 4, 3); w.WriteBase64(bytes, 7, 1); });
            yield return Case("text, base64", "tAQID", w => { w.WriteString("t"); w.WriteBase64(bytes, 0, 3); });
            yield return Case("base64, text", "AQ==t", w => { w.WriteBase64(bytes, 0, 1); w.WriteString("t"); });
            yield return Case("base64, text, base64", "AQ==tAg==", w => { w.WriteBase64(bytes, 0, 1); w.WriteString("t"); w.WriteBase64(bytes, 1, 1); });
            yield return Case("text, text", "tu", w => { w.WriteString("t"); w.WriteString("u"); });
            yield return Case("empty text, base64", "AQID", w => { w.WriteString(""); w.WriteBase64(bytes, 0, 3); });
        }

        [TestCaseSource(nameof(ValuesInPieces))]
        public void AttributeValueWrittenInPieces(string expected, Action<XmlWriter> body)
        {
            void WriteAttribute(XmlWriter w)
            {
                w.WriteStartElement("a");
                w.WriteStartAttribute("x");
                body(w);
                w.WriteEndAttribute();
                w.WriteEndElement();
            }

            Assert.That(FITestHelper.Decode(FITestHelper.Write(WriteAttribute)).DocumentElement!.GetAttribute("x"), Is.EqualTo(expected));
            Assert.That(WriteXml(WriteAttribute).DocumentElement!.GetAttribute("x"), Is.EqualTo(expected), "XmlWriter.Create");
        }

        [TestCaseSource(nameof(ValuesInPieces))]
        public void ContentWrittenInPieces(string expected, Action<XmlWriter> body)
        {
            void WriteContent(XmlWriter w)
            {
                w.WriteStartElement("a");
                body(w);
                w.WriteStartElement("b");
                body(w);
                w.WriteEndElement();
                body(w);
                w.WriteComment("c");
                w.WriteEndElement();
            }

            string xml = $"<a>{expected}<b>{expected}</b>{expected}<!--c--></a>";
            Assert.That(FITestHelper.Decode(FITestHelper.Write(WriteContent)).OuterXml, Is.EqualTo(xml));
            Assert.That(WriteXml(WriteContent).OuterXml, Is.EqualTo(xml), "XmlWriter.Create");
        }

        private static XmlDocument WriteXml(Action<XmlWriter> body)
        {
            StringWriter text = new StringWriter();
            using (XmlWriter writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true }))
                body(writer);
            return FITestHelper.LoadXml(text.ToString());
        }

        [Test]
        public void RestrictedAlphabetAndTextInOneAttribute()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteStartAttribute("x");
                w.WriteRestrictedAlphabetString("12", 1);
                w.WriteRestrictedAlphabetString("34", 1);
                w.WriteString("t");
                w.WriteEndAttribute();
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a [] x=1234t", "EndElement a" }));
        }

        [Test]
        public void OneBase64ValueIsOneChunk()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteBase64(new byte[] { 1, 2, 3, 4 }, 0, 4);
                w.WriteEndElement();
            });
            // character chunk with encoding algorithm 2 and 4 octets [X.891 Sections C.15, C.20 and C.24]
            Assert.That(BitConverter.ToString(data), Does.EndWith("-8C-06-01-01-02-03-04-FF"));
        }

        [Test]
        public void XmlDeclarationIsNotWrittenAsAProcessingInstruction()
        {
            // XmlDocument.WriteTo writes the declaration with WriteProcessingInstruction("xml", ...)
            XmlDocument doc = new XmlDocument();
            doc.LoadXml("<?xml version=\"1.0\" encoding=\"utf-8\"?><a><?p data?></a>");

            MemoryStream ms = new MemoryStream();
            using (FIWriter writer = new FIWriter(ms))
            {
                doc.WriteTo(writer);
                writer.Flush();
            }

            Assert.That(ReadNodes(ms.ToArray()), Is.EqualTo(new[] { "Element a []", "ProcessingInstruction p data", "EndElement a" }));
        }

        [Test]
        public void XmlProcessingInstructionAfterTheStartThrows()
        {
            // not disposed: after an error the writer is in the Error state, and Close throws
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            Assert.Throws<ArgumentException>(() => writer.WriteProcessingInstruction("xml", "version=\"1.0\""));
        }
        #endregion

        #region Reader: the text of the built-in encoding algorithms [X.891 Section 10]
        [TestCase(new byte[] { 0x30 }, "false")]
        [TestCase(new byte[] { 0x38 }, "true")]
        [TestCase(new byte[] { 0x00 }, "false false false false")]
        [TestCase(new byte[] { 0x05 }, "false true false true")]
        [TestCase(new byte[] { 0x0F, 0xFF }, "true true true true true true true true true true true true")]
        [TestCase(new byte[] { 0x70, 0x80 }, "false false false false true")]
        public void BooleanIsAListOfWordsSeparatedBySpaces(byte[] octets, string expected)
        {
            Assert.That(DecodeChunk(6, octets), Is.EqualTo(expected));
        }

        [TestCase(new byte[] { 0x40 })]       // one octet can't have 4 unused bits
        [TestCase(new byte[] { 0x80, 0x00 })] // no octet can have 8 unused bits
        public void BooleanWithTooManyUnusedBitsThrows(byte[] octets)
        {
            Assert.Throws<LtFastInfosetException>(() => DecodeChunk(6, octets));
        }

        [Test]
        public void UuidIsLowerCaseWithHyphens()
        {
            byte[] uuid = { 0x00, 0x11, 0x22, 0x33, 0x44, 0x55, 0x66, 0x77, 0x88, 0x99, 0xAA, 0xBB, 0xCC, 0xDD, 0xEE, 0xFF };
            Assert.That(DecodeChunk(9, uuid), Is.EqualTo("00112233-4455-6677-8899-aabbccddeeff"));
            Assert.That(DecodeChunk(9, uuid.Concat(uuid).ToArray()),
                Is.EqualTo("00112233-4455-6677-8899-aabbccddeeff 00112233-4455-6677-8899-aabbccddeeff"));
        }

        [Test]
        public void HexadecimalIsUpperCase()
        {
            Assert.That(DecodeChunk(1, 0xAB, 0xCD, 0x09), Is.EqualTo("ABCD09"));
        }

        [Test]
        public void IntegersDoNotDependOnTheCulture()
        {
            CultureInfo saved = CultureInfo.CurrentCulture;
            try
            {
                // on .NET 5+ Swedish formats negative numbers with U+2212 MINUS SIGN
                CultureInfo.CurrentCulture = new CultureInfo("sv-SE");

                Assert.That(DecodeChunk(3, 0xFF, 0xFF, 0x7F, 0xFF), Is.EqualTo("-1 32767"));
                Assert.That(DecodeChunk(4, 0x80, 0x00, 0x00, 0x00), Is.EqualTo("-2147483648"));
                Assert.That(DecodeChunk(5, 0x80, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFE), Is.EqualTo("-9223372036854775808 -2"));
                Assert.That(DecodeChunk(7, BigEndian(-1.5f)), Is.EqualTo("-1.5E0"));
            }
            finally
            {
                CultureInfo.CurrentCulture = saved;
            }
        }

        [TestCase(1.0f, "1.0E0")]
        [TestCase(-1.5f, "-1.5E0")]
        [TestCase(0.1f, "1.0E-1")]
        [TestCase(16777216f, "1.6777216E7")]
        [TestCase(123.456f, "1.23456E2")]
        [TestCase(1.401298E-45f, "1.0E-45")]
        [TestCase(float.MaxValue, "3.4028235E38")]
        [TestCase(0f, "0.0E0")]
        [TestCase(float.PositiveInfinity, "INF")]
        [TestCase(float.NegativeInfinity, "-INF")]
        [TestCase(float.NaN, "NaN")]
        public void FloatIsTheCanonicalXmlSchemaForm(float value, string expected)
        {
            Assert.That(DecodeChunk(7, BigEndian(value)), Is.EqualTo(expected));
        }

        [Test]
        public void NegativeZeroKeepsItsSign()
        {
            Assert.That(DecodeChunk(7, BigEndian(-0.0f)), Is.EqualTo("-0.0E0"));
            Assert.That(DecodeChunk(8, BigEndian(-0.0d)), Is.EqualTo("-0.0E0"));
        }

        [TestCase(1.0, "1.0E0")]
        [TestCase(0.1, "1.0E-1")]
        [TestCase(0.1 + 0.2, "3.0000000000000004E-1")]
        [TestCase(1e20, "1.0E20")]
        [TestCase(-123456789.125, "-1.23456789125E8")]
        [TestCase(double.Epsilon, "5.0E-324")]
        [TestCase(double.MaxValue, "1.7976931348623157E308")]
        [TestCase(double.PositiveInfinity, "INF")]
        public void DoubleIsTheCanonicalXmlSchemaForm(double value, string expected)
        {
            Assert.That(DecodeChunk(8, BigEndian(value)), Is.EqualTo(expected));
        }

        [Test]
        public void FloatAndDoubleTextGivesBackTheSameValue()
        {
            // decoding must be reversible [X.891 Section 8.3.3], on .NET Framework too
            Random random = new Random(891);
            byte[] bits = new byte[8];
            for (int i = 0; i < 2000; i++)
            {
                random.NextBytes(bits);

                double d = BitConverter.ToDouble(bits, 0);
                if (!double.IsNaN(d) && !double.IsInfinity(d))
                {
                    string text = DecodeChunk(8, BigEndian(d));
                    Assert.That(BitConverter.DoubleToInt64Bits(double.Parse(text, CultureInfo.InvariantCulture)), Is.EqualTo(BitConverter.DoubleToInt64Bits(d)), text);
                }

                float f = BitConverter.ToSingle(bits, 0);
                if (!float.IsNaN(f) && !float.IsInfinity(f))
                {
                    string text = DecodeChunk(7, BigEndian(f));
                    Assert.That(float.Parse(text, CultureInfo.InvariantCulture), Is.EqualTo(f), text);
                    Assert.That(text, Does.Match(@"^-?[1-9]\.[0-9]*E-?[1-9][0-9]*$|^-?[1-9]\.[0-9]*E0$|^-?0\.0E0$"), "canonical form");
                }
            }
        }

        [TestCase(3, new byte[] { 0x01, 0x02, 0x03 })]
        [TestCase(4, new byte[] { 0x01, 0x02 })]
        [TestCase(8, new byte[] { 0x01, 0x02, 0x03, 0x04 })]
        [TestCase(9, new byte[] { 0x01 })]
        public void InvalidLengthThrows(int algorithm, byte[] octets)
        {
            LtFastInfosetException? ex = Assert.Throws<LtFastInfosetException>(() => DecodeChunk(algorithm, octets));
            Assert.That(ex!.Message, Does.Contain(BitConverter.ToString(octets).Replace("-", "")));
        }
        #endregion

        #region Reader: encoding algorithms in the initial vocabulary [X.891 Section 7.2.20]
        // initial vocabulary with encoding algorithms "urn:x" (and an external vocabulary "urn:vocab" if external is set)
        private static byte[] InitialVocabularyWithAlgorithm(bool external)
        {
            List<byte> header = new List<byte> { 0x20, (byte)(external ? 0x14 : 0x04), 0x00 };
            if (external)
            {
                header.Add(8);
                header.AddRange(Utf8("urn:vocab"));
            }
            header.Add(0x00); // one algorithm
            header.Add(4);
            header.AddRange(Utf8("urn:x"));
            return header.ToArray();
        }

        [Test]
        public void UnknownAlgorithmInTheInitialVocabularyOnlyFailsWhenUsed()
        {
            // not used: the document can be read
            byte[] unused = ChunkDocument(3, new byte[] { 0x00, 0x07 }, InitialVocabularyWithAlgorithm(false));
            Assert.That(DecodeChunk(unused), Is.EqualTo("7"));

            // used: algorithm 32 is urn:x, which this reader doesn't have
            byte[] used = ChunkDocument(32, new byte[] { 0x07 }, InitialVocabularyWithAlgorithm(false));
            LtFastInfosetException? ex = Assert.Throws<LtFastInfosetException>(() => DecodeChunk(used));
            Assert.That(ex!.Message, Does.Contain("urn:x"));
        }

        [Test]
        public void AlgorithmsInTheInitialVocabularyAreNumberedAfterTheExternalVocabulary()
        {
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri("urn:vocab"));
            vocabulary.AddEncodingAlgorithm(new LabelEncoding("urn:w", "W")); // 32
            vocabulary.AddEncodingAlgorithm(new LabelEncoding("urn:x", "X")); // 33
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(vocabulary);

            // the document lists urn:x again, so it is also 34
            Assert.That(DecodeChunk(ChunkDocument(32, new byte[] { 0x01 }, InitialVocabularyWithAlgorithm(true)), manager), Is.EqualTo("W:01"));
            Assert.That(DecodeChunk(ChunkDocument(33, new byte[] { 0x02 }, InitialVocabularyWithAlgorithm(true)), manager), Is.EqualTo("X:02"));
            Assert.That(DecodeChunk(ChunkDocument(34, new byte[] { 0x03 }, InitialVocabularyWithAlgorithm(true)), manager), Is.EqualTo("X:03"));
            Assert.Throws<ArgumentOutOfRangeException>(() => DecodeChunk(ChunkDocument(35, new byte[] { 0x04 }, InitialVocabularyWithAlgorithm(true)), manager));
        }
        #endregion

        #region Table index 256 [X.891 Section C.19]
        [Test]
        public void EncodingAlgorithm256CanBeUsed()
        {
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri("urn:vocab"));
            for (int index = 32; index <= 256; index++)
                vocabulary.AddEncodingAlgorithm(new LabelEncoding("urn:alg" + index, "A" + index));
            Assert.Throws<LtFastInfosetException>(() => vocabulary.AddEncodingAlgorithm(new LabelEncoding("urn:alg257", "A257")));

            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(vocabulary);

            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteEncodedData(new byte[] { 0x0A }, new Uri("urn:alg256"));
                w.WriteEndElement();
            }, vocabulary);
            Assert.That(ReadNodes(data, manager)[1], Is.EqualTo("Text  A256:0A"));
        }

        [Test]
        public void RestrictedAlphabet256CanBeUsed()
        {
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri("urn:vocab"));
            for (int index = 16; index <= 256; index++)
                Assert.That(vocabulary.AddRestrictedAlphabet(index == 256 ? "xyz" : "ab"), Is.EqualTo(index));
            Assert.Throws<LtFastInfosetException>(() => vocabulary.AddRestrictedAlphabet("ab"));

            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(vocabulary);

            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteRestrictedAlphabetString("zyx", 256);
                w.WriteEndElement();
            }, vocabulary);
            Assert.That(ReadNodes(data, manager)[1], Is.EqualTo("Text  zyx"));
        }
        #endregion

        #region Full tables [X.891 Sections 7.13.8 b) and 7.16.8.2 b)]
        [Test]
        public void NameIsNotAddedWhenItsTableIsFull()
        {
            // an initial vocabulary with 2^20 local names, so the LOCAL NAME table is full
            const int count = 1 << 20;
            MemoryStream doc = new MemoryStream();
            doc.Write(new byte[] { 0xE0, 0x00, 0x00, 0x01, 0x20, 0x00, 0x80 }, 0, 7);
            int lengthValue = count - 129; // C.21: '1000' then 20 bits
            doc.Write(new byte[] { (byte)(0x80 | (lengthValue >> 16)), (byte)(lengthValue >> 8), (byte)lengthValue }, 0, 3);
            for (int i = 1; i <= count; i++)
            {
                byte[] name = Utf8("n" + i);
                doc.WriteByte((byte)(name.Length - 1));
                doc.Write(name, 0, name.Length);
            }

            doc.Write(new byte[]
            {
                0x3C, 0x00, (byte)'x', // <x>, a literal local name that can't be added, so x isn't an element name
                0x3C, 0x80, End,       // <n1/>, using local name 1, so it is element name 1
                0x00, End,             // element name 1
                End, End,
            }, 0, 10);

            Assert.That(ReadNodes(doc.ToArray()), Is.EqualTo(new[]
            {
                "Element x []",
                "Element n1 []",
                "EndElement n1",
                "Element n1 []",
                "EndElement n1",
                "EndElement x",
            }));
        }
        #endregion

        #region Threads
        [Test]
        public void ReadersOnManyThreadsCanShareAVocabulary()
        {
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri("urn:vocab"));
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(vocabulary);

            // the same external vocabulary, and documents that use different built-in algorithms
            byte[] header = { 0x20, 0x10, 0x00, 8, (byte)'u', (byte)'r', (byte)'n', (byte)':', (byte)'v', (byte)'o', (byte)'c', (byte)'a', (byte)'b' };
            (byte[] Document, string Text)[] cases =
            {
                (ChunkDocument(4, new byte[] { 0x00, 0x00, 0x00, 0x2A }, header), "42"),
                (ChunkDocument(7, BigEndian(2.5f), header), "2.5E0"),
                (ChunkDocument(1, new byte[] { 0xAB }, header), "AB"),
                (ChunkDocument(6, new byte[] { 0x38 }, header), "true"),
            };

            Parallel.For(0, 4000, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            {
                var test = cases[i % cases.Length];
                string text = DecodeChunk(test.Document, manager);
                if (text != test.Text)
                    throw new InvalidOperationException($"Expected {test.Text} but was {text}");
            });
        }
        #endregion
    }
}
