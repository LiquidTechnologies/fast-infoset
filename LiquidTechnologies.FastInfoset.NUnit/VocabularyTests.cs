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

using System.Text;
using System.Xml;
using NUnit.Framework;

namespace LiquidTechnologies.FastInfoset.NUnit
{
    /// <summary>
    /// Restricted alphabets, encoding algorithms and external vocabularies.
    /// </summary>
    [TestFixture]
    public class VocabularyTests
    {
        // Built-in restricted alphabet table indexes [X.891 section 8.2]
        private const int NumericAlphabet = 1;   // "0123456789-+.e "
        private const int DateTimeAlphabet = 2;  // "0123456789-:TZ "

        private static string WriteAlphabetAndReadBack(string text, int alphabetIndex, FIVocabulary? vocabulary = null, FIVocabularyManager? manager = null)
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteRestrictedAlphabetString(text, alphabetIndex);
                w.WriteEndElement();
            }, vocabulary);

            return FITestHelper.Decode(data, manager).DocumentElement!.InnerText;
        }

        [TestCase("0")]
        [TestCase("1234567890")]
        [TestCase("-12.5e+10")]
        [TestCase("1 2 3")]
        [TestCase("123")] // odd number of characters: last octet is padded
        public void BuiltInNumericAlphabet(string text)
        {
            Assert.That(WriteAlphabetAndReadBack(text, NumericAlphabet), Is.EqualTo(text));
        }

        [TestCase("2026-12-11")]
        [TestCase("2026-12-11T10:30:00Z")]
        public void BuiltInDateTimeAlphabet(string text)
        {
            Assert.That(WriteAlphabetAndReadBack(text, DateTimeAlphabet), Is.EqualTo(text));
        }

        [Test]
        public void NumericAlphabetIsSmallerThanPlainText()
        {
            string number = "12345678901234567890123456789012345678901234567890";

            byte[] plain = FITestHelper.Write(w => w.WriteElementString("root", number));
            byte[] packed = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteRestrictedAlphabetString(number, NumericAlphabet);
                w.WriteEndElement();
            });

            Assert.That(packed.Length, Is.LessThan(plain.Length));
        }

        [Test]
        public void CharacterOutsideAlphabetThrows()
        {
            Assert.Throws(Is.InstanceOf<Exception>(), () => FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteRestrictedAlphabetString("12a", NumericAlphabet);
            }));
        }

        [TestCase(0)]
        [TestCase(257)]
        public void AlphabetIndexOutOfRangeThrows(int index)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteRestrictedAlphabetString("1", index);
            }));
        }

        [Test]
        public void UnknownEncodingAlgorithmThrows()
        {
            Assert.Throws<LtFastInfosetException>(() => FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteEncodedData(new byte[] { 1 }, new Uri("urn:no-such-algorithm"));
            }));
        }

        [Test]
        public void ExternalVocabularyWithCustomAlphabet()
        {
            Uri uri = new Uri("urn:test:vocabulary:alphabet");

            FIExternalVocabulary writeVocab = new FIExternalVocabulary(uri);
            int index = writeVocab.AddRestrictedAlphabet("ABCD");

            FIExternalVocabulary readVocab = new FIExternalVocabulary(uri);
            readVocab.AddRestrictedAlphabet("ABCD");
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(readVocab);

            Assert.That(index, Is.EqualTo(16), "first user alphabet takes table index 16 [X.891 8.2]");
            Assert.That(WriteAlphabetAndReadBack("ABBACADDCAB", index, writeVocab, manager), Is.EqualTo("ABBACADDCAB"));
        }

        [Test]
        public void ExternalVocabularyWithSeveralCustomAlphabets()
        {
            Uri uri = new Uri("urn:test:vocabulary:alphabets");
            string[] alphabets = { "AB", "XYZ", "pqrs" };

            FIExternalVocabulary writeVocab = new FIExternalVocabulary(uri);
            FIExternalVocabulary readVocab = new FIExternalVocabulary(uri);
            List<int> indexes = new List<int>();
            foreach (string alphabet in alphabets)
            {
                indexes.Add(writeVocab.AddRestrictedAlphabet(alphabet));
                readVocab.AddRestrictedAlphabet(alphabet);
            }
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(readVocab);

            Assert.That(indexes, Is.EqualTo(new[] { 16, 17, 18 }), "user alphabets take consecutive table indexes");

            Assert.That(WriteAlphabetAndReadBack("ABBA", indexes[0], writeVocab, manager), Is.EqualTo("ABBA"));
            Assert.That(WriteAlphabetAndReadBack("XYZZY", indexes[1], writeVocab, manager), Is.EqualTo("XYZZY"));
            Assert.That(WriteAlphabetAndReadBack("sprqs", indexes[2], writeVocab, manager), Is.EqualTo("sprqs"));
        }

        [Test]
        public void ExternalVocabularyWithCustomEncodingAlgorithm()
        {
            Uri vocabUri = new Uri("urn:test:vocabulary:algorithm");
            Uri algorithmUri = new Uri("urn:test:algorithm:reverse");

            FIExternalVocabulary writeVocab = new FIExternalVocabulary(vocabUri);
            writeVocab.AddEncodingAlgorithm(new ReverseEncoding(algorithmUri));

            FIExternalVocabulary readVocab = new FIExternalVocabulary(vocabUri);
            readVocab.AddEncodingAlgorithm(new ReverseEncoding(algorithmUri));
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(readVocab);

            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteEncodedData(Encoding.UTF8.GetBytes("hello"), algorithmUri);
                w.WriteEndElement();
            }, writeVocab);

            Assert.That(FITestHelper.Decode(data, manager).DocumentElement!.InnerText, Is.EqualTo("hello"));
        }

        [Test]
        public void ExternalVocabularyWithPredefinedNamesAndValues()
        {
            Uri uri = new Uri("urn:test:vocabulary:names");

            FIExternalVocabulary BuildVocabulary()
            {
                FIExternalVocabulary v = new FIExternalVocabulary(uri);
                v.AddElementNameSurrogate("urn:orders", "order");
                v.AddElementNameSurrogate("urn:orders", "customer");
                v.AddAttributeNameSurrogate("status");
                v.AddAttributeValue("shipped");
                v.AddContentCharacterChunk("Customer Name");
                // AddElementNameSurrogate already adds "urn:orders" and the local names to their tables
                return v;
            }

            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(BuildVocabulary());

            XmlDocument original = FITestHelper.LoadXml(
                "<order xmlns=\"urn:orders\" status=\"shipped\"><customer>Customer Name</customer><customer>Other</customer></order>");

            byte[] withVocab = FITestHelper.Encode(original, BuildVocabulary());
            byte[] withoutVocab = FITestHelper.Encode(original);

            Assert.That(FITestHelper.Decode(withVocab, manager).OuterXml, Is.EqualTo(original.OuterXml));
            Assert.That(withVocab.Length, Is.LessThan(withoutVocab.Length), "predefined entries should be written as indexes");
        }

        [Test]
        public void DuplicateVocabularyEntriesAreIgnored()
        {
            Uri uri = new Uri("urn:test:vocabulary:duplicates");

            FIExternalVocabulary BuildVocabulary()
            {
                FIExternalVocabulary v = new FIExternalVocabulary(uri);
                v.AddElementNameSurrogate("p", "urn:p", "item");
                v.AddElementNameSurrogate("p", "urn:p", "item"); // same name twice
                v.AddNamespaceName("urn:p");                      // already added by the surrogate
                v.AddLocalName("item");                           // already added by the surrogate
                v.AddAttributeValue("v");
                v.AddAttributeValue("v");
                v.AddLocalName("other");
                return v;
            }

            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(BuildVocabulary());

            XmlDocument original = FITestHelper.LoadXml("<p:item xmlns:p=\"urn:p\" a=\"v\"><other b=\"v\"/><p:item/></p:item>");
            XmlDocument decoded = FITestHelper.Decode(FITestHelper.Encode(original, BuildVocabulary()), manager);

            Assert.That(FITestHelper.Normalize(decoded), Is.EqualTo(FITestHelper.Normalize(original)));
        }

        [Test]
        public void ExternalVocabularyCanBeReusedForManyDocuments()
        {
            // writing a document must not add that document's names to the shared vocabulary
            Uri uri = new Uri("urn:test:vocabulary:reuse");
            FIExternalVocabulary writeVocab = new FIExternalVocabulary(uri);
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(new FIExternalVocabulary(uri));

            string[] docs = { "<first a=\"1\"><child /></first>", "<second><first a=\"2\" /><child b=\"x\" /></second>", "<first a=\"3\" />" };
            foreach (string xml in docs)
            {
                XmlDocument original = FITestHelper.LoadXml(xml);
                XmlDocument decoded = FITestHelper.Decode(FITestHelper.Encode(original, writeVocab), manager);
                Assert.That(FITestHelper.Normalize(decoded), Is.EqualTo(FITestHelper.Normalize(original)), xml);
            }
        }

        [Test]
        public void ReadingExternalVocabularyDocumentWithoutManagerThrows()
        {
            FIExternalVocabulary vocab = new FIExternalVocabulary(new Uri("urn:test:vocabulary:missing"));
            vocab.AddElementNameSurrogate("root");

            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml("<root/>"), vocab);

            Assert.Throws(Is.InstanceOf<Exception>(), () => FITestHelper.Decode(data));
        }

        [Test]
        public void DuplicateVocabularyUriThrows()
        {
            Uri uri = new Uri("urn:test:vocabulary:duplicate");
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(new FIExternalVocabulary(uri));

            Assert.Throws<LtFastInfosetException>(() => manager.AddVocabulary(new FIExternalVocabulary(uri)));
        }

        [Test]
        public void DuplicateEncodingAlgorithmUriThrows()
        {
            Uri uri = new Uri("urn:test:algorithm:duplicate");
            FIVocabulary vocab = new FIVocabulary();
            vocab.AddEncodingAlgorithm(new ReverseEncoding(uri));

            Assert.Throws<LtFastInfosetException>(() => vocab.AddEncodingAlgorithm(new ReverseEncoding(uri)));
        }

        /// <summary>Test algorithm: stores the UTF-8 bytes reversed.</summary>
        private sealed class ReverseEncoding : FIEncodingAlgorithm
        {
            public ReverseEncoding(Uri uri) : base(uri) { }

            public override byte[] Encode(object data)
            {
                byte[] bytes = (byte[])data;
                return Enumerable.Reverse(bytes).ToArray();
            }

            public override string Decode(byte[] data)
            {
                return Encoding.UTF8.GetString(Enumerable.Reverse(data).ToArray());
            }
        }
    }
}
