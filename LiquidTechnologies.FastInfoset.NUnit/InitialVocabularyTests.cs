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
    /// The optional parts at the start of a document: additional data, the initial vocabulary and the document type
    /// declaration. FIWriter doesn't write these lists, so the documents are built from the encoding in X.891 Annex C.
    /// </summary>
    [TestFixture]
    public class InitialVocabularyTests
    {
        private const byte End = 0xF0;

        // Joins bytes, ints (as one byte), strings (as NonEmptyOctetString, C.22) and byte arrays
        private static byte[] Bytes(params object[] parts)
        {
            List<byte> result = new List<byte>();
            foreach (object part in parts)
            {
                if (part is string s)
                {
                    byte[] utf8 = Encoding.UTF8.GetBytes(s);
                    Assert.That(utf8.Length, Is.InRange(1, 64), "only the short form of the length is supported here");
                    result.Add((byte)(utf8.Length - 1));
                    result.AddRange(utf8);
                }
                else if (part is byte[] b)
                    result.AddRange(b);
                else
                    result.Add(Convert.ToByte(part));
            }
            return result.ToArray();
        }

        private static byte[] Document(params object[] parts)
        {
            return Bytes(new byte[] { 0xE0, 0, 0, 0x01 }, Bytes(parts));
        }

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

        [Test]
        public void ReadsEveryListInTheInitialVocabulary()
        {
            byte[] data = Document(
                0x60, // additional data and initial vocabulary
                0x01, "urn:a", "x", "urn:b", "y",
                0x0B, 0xFF, // everything except an external vocabulary and encoding algorithms
                0x01, "ABCD", "01",
                0x01, "p", "q",
                0x01, "urn:p", "urn:q",
                0x02, "root", "item", "id",
                0x01, "target1", "target2",
                0x01, "urn:uri1", "urn:uri2",
                0x01, "red", "blue",
                0x01, "one", "two",
                0x01, "hello", "world",
                0x02, 0x03, 0x01, 0x01, 0x00, /**/ 0x00, 0x01, /**/ 0x01, 0x02, 0x01,
                0x01, 0x00, 0x02, /**/ 0x03, 0x02, 0x02, 0x02,
                // <p:root id='blue' q:id='red'>one<item>two</item>
                0x40, 0x00, 0x81, 0x01, 0x80, End, 0xA0, 0x01, 0xA1, End,
                // <item xmlns='urn:q'>ABCDA</item>, using restricted alphabet 16
                0x02, 0x88, 0x3D, 0x05, 0x31, End,
                // <?target2 hello?><!--world--></p:root>
                0xE1, 0x81, 0x80, 0xE2, 0x81, End, End);

            Assert.That(ReadNodes(data), Is.EqualTo(new[]
            {
                "Element p:root [urn:p] id=blue q:id=red",
                "Text  one",
                "Element item []",
                "Text  two",
                "EndElement item",
                "Element item [urn:q]",
                "Text  ABCDA",
                "EndElement item",
                "ProcessingInstruction target2 hello",
                "Comment  world",
                "EndElement p:root",
            }));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(128)]
        [TestCase(129)] // the first length that needs 3 bytes
        [TestCase(500)]
        public void ReadsListsOfAnyLength(int count)
        {
            List<object> parts = new List<object> { 0x20, 0x00, 0x80 };
            if (count <= 128)
                parts.Add(count - 1);
            else
                parts.AddRange(new object[] { 0x80, (count - 129) >> 8, (count - 129) & 0xFF });
            for (int i = 1; i <= count; i++)
                parts.Add("n" + i);

            // a literal name (0x3C), with the last local name as an index
            parts.Add(0x3C);
            if (count <= 64)
                parts.Add(0x80 | (count - 1));
            else
                parts.AddRange(new object[] { 0xC0 | ((count - 65) >> 8), (count - 65) & 0xFF });
            parts.AddRange(new object[] { End, End });

            Assert.That(ReadNodes(Document(parts.ToArray())), Is.EqualTo(new[] { $"Element n{count} []", $"EndElement n{count}" }));
        }

        [TestCase(new byte[] { 0x03, 0x00, 0x01, 0x00 })] // namespace 2 doesn't exist
        [TestCase(new byte[] { 0x00, 0x01 })]             // local name 2 doesn't exist
        [TestCase(new byte[] { 0x02, 0x00, 0x00 })]       // a prefix without a namespace
        public void InvalidNameSurrogateThrows(byte[] surrogate)
        {
            byte[] data = Document(0x20, 0x00, 0x82, 0x00, "a", 0x00, surrogate, 0x00, End, End);
            Assert.Throws<LtFastInfosetException>(() => ReadNodes(data));
        }

        [Test]
        public void AlphabetsInADocumentAreNotAddedToTheExternalVocabulary()
        {
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(new FIExternalVocabulary(new Uri("urn:vocab")));

            // the same document with a different alphabet, the text is the first 2 characters of it
            foreach (string alphabet in new[] { "ABCD", "WXYZ" })
            {
                byte[] data = Document(0x20, 0x18, 0x00, "urn:vocab", 0x00, alphabet, 0x3C, "a", 0x88, 0x3C, 0x07, End, End);
                Assert.That(ReadNodes(data, manager)[1], Is.EqualTo("Text  " + alphabet.Substring(0, 2)));
            }
        }

        [Test]
        public void DocumentTypeDeclarationIsSkipped()
        {
            // <!DOCTYPE SYSTEM 's' PUBLIC 'p' [<?t hi?>]><?t hi?><a/>, the second processing instruction uses indexes
            byte[] data = Document(0x00, 0xC7, "s", "p", 0xE1, "t", 0x41, (byte)'h', (byte)'i', End,
                0xE1, 0x80, 0x80, 0x3C, "a", End, End);
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "ProcessingInstruction t hi", "Element a []", "EndElement a" }));

            // with no identifiers or processing instructions
            Assert.That(ReadNodes(Document(0x00, 0xC4, End, 0x3C, "a", End, End)), Is.EqualTo(new[] { "Element a []", "EndElement a" }));
        }

        [Test]
        public void InvalidDocumentTypeDeclarationThrows()
        {
            // only processing instructions are allowed inside it
            byte[] data = Document(0x00, 0xC4, 0xE2, 0x00, (byte)'c', End, 0x3C, "a", End, End);
            Assert.Throws<LtFastInfosetException>(() => ReadNodes(data));
        }

        [Test]
        public void EmptyCommentIsRead()
        {
            // an empty string is written as index 0, which isn't in the table
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteComment("");
                w.WriteStartElement("a");
                w.WriteComment("");
                w.WriteEndElement();
            });
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Comment", "Element a []", "Comment", "EndElement a" }));
        }

        [Test]
        public void UnexpandedEntityReferenceIsSkipped()
        {
            // <a>x&e;y&e;</a>, where e has a system and public identifier the first time, then <?e?> uses its index
            byte[] data = Document(0x00, 0x3C, "a", 0x80, (byte)'x', 0xCB, "e", "s", "p", 0x80, (byte)'y', 0xC8, 0x80, End,
                0xE1, 0x80, 0xFF, End);
            Assert.That(ReadNodes(data), Is.EqualTo(new[] { "Element a []", "Text  x", "Text  y", "EndElement a", "ProcessingInstruction e" }));
        }

        [Test]
        public void NotationAndUnparsedEntityNamesAreAddedToTheVocabulary()
        {
            byte[] data = Document(0x18,
                0xC3, "n1", "s", "p", 0xC2, "n2", "s", End,       // notations
                0xD1, "e1", "s", "p", "n3", 0xD0, "e2", "s", 0x80, End, // unparsed entities, the last one uses notation n1
                0xE1, 0x80, 0xFF, 0xE1, 0x81, 0xFF, 0xE1, 0x82, 0xFF, 0xE1, 0x83, 0xFF, 0xE1, 0x84, 0xFF,
                0x3C, "a", End, End);
            Assert.That(ReadNodes(data), Is.EqualTo(new[]
            {
                "ProcessingInstruction n1",
                "ProcessingInstruction n2",
                "ProcessingInstruction e1",
                "ProcessingInstruction n3",
                "ProcessingInstruction e2",
                "Element a []",
                "EndElement a",
            }));
        }

        [TestCase(0x42, "Comment  1.0")] // added to the vocabulary, so the comment is index 1
        [TestCase(0x02, "Comment  c")]   // not added
        public void VersionIsAddedToTheVocabulary(int version, string expected)
        {
            byte[] data = Document(0x01, version, (byte)'1', (byte)'.', (byte)'0',
                version == 0x42 ? new byte[] { 0xE2, 0x80 } : new byte[] { 0xE2, 0x40, (byte)'c', 0xE2, 0x80 },
                0x3C, "a", End, End);
            List<string> nodes = ReadNodes(data);
            Assert.That(nodes[0], Is.EqualTo(expected));
            Assert.That(nodes[nodes.Count - 3], Is.EqualTo(expected), "the comment that uses the index");
        }

        [Test]
        public void ElementNameIndexesUseTheLongestForm()
        {
            // an element name index above 526368 is written in 4 bytes [X.891 C.27]
            const int count = 526371;
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root"); // index 1
                for (int i = 2; i <= count; i++)
                {
                    w.WriteStartElement("n" + i);
                    w.WriteEndElement();
                }
                for (int i = 526367; i <= count; i++)
                {
                    w.WriteStartElement("n" + i);
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            });

            List<string> last = new List<string>();
            using FIReader reader = new FIReader(new MemoryStream(data));
            for (int n = 0; reader.Read();)
            {
                if (reader.NodeType == XmlNodeType.Element && ++n > count)
                    last.Add(reader.LocalName);
            }
            Assert.That(last, Is.EqualTo(new[] { "n526367", "n526368", "n526369", "n526370", "n526371" }));
        }
    }
}
