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
    [TestFixture]
    public class WriterTests
    {
        // X.891 section 12.6: identification (0xE000) followed by version 1 (0x0001)
        private const string FastInfosetHeader = "E0000001";

        [Test]
        public void OutputStartsWithFastInfosetHeader()
        {
            byte[] data = FITestHelper.Write(w => w.WriteElementString("root", "x"));
            Assert.That(FITestHelper.ToHex(data, 4), Is.EqualTo(FastInfosetHeader));
        }

        [TestCase(FIWriter.FInfoDecl.FInfoDecl_1, "<?xml encoding='finf'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_2, "<?xml encoding='finf' standalone='yes'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_3, "<?xml encoding='finf' standalone='no'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_4, "<?xml version='1.0' encoding='finf'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_5, "<?xml version='1.0' encoding='finf' standalone='yes'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_6, "<?xml version='1.0' encoding='finf' standalone='no'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_7, "<?xml version='1.1' encoding='finf'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_8, "<?xml version='1.1' encoding='finf' standalone='yes'?>")]
        [TestCase(FIWriter.FInfoDecl.FInfoDecl_9, "<?xml version='1.1' encoding='finf' standalone='no'?>")]
        public void DeclarationIsWrittenAndDocumentStillReads(FIWriter.FInfoDecl decl, string expectedDecl)
        {
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            writer.WriteStartDocument(decl);
            writer.WriteElementString("root", "x");
            writer.WriteEndDocument();
            writer.Close();
            byte[] data = stream.ToArray();

            byte[] declBytes = Encoding.ASCII.GetBytes(expectedDecl);
            Assert.That(data.Take(declBytes.Length).ToArray(), Is.EqualTo(declBytes), "declaration");
            Assert.That(FITestHelper.ToHex(data.Skip(declBytes.Length).ToArray(), 4), Is.EqualTo(FastInfosetHeader), "header after declaration");

            // read with FIReader directly: XmlDocument rejects version 1.1 and declarations without a version
            using FIReader reader = new FIReader(new MemoryStream(data));
            List<string> nodes = new List<string>();
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element || reader.NodeType == XmlNodeType.Text)
                    nodes.Add(reader.NodeType + ":" + (reader.NodeType == XmlNodeType.Element ? reader.LocalName : reader.Value));
            }
            Assert.That(nodes, Is.EqualTo(new[] { "Element:root", "Text:x" }));
        }

        [Test]
        public void NoneDeclarationWritesOnlyHeader()
        {
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            writer.WriteStartDocument(FIWriter.FInfoDecl.FInfoDecl_NONE);
            writer.WriteElementString("root", "x");
            writer.WriteEndDocument();
            writer.Close();

            Assert.That(FITestHelper.ToHex(stream.ToArray(), 4), Is.EqualTo(FastInfosetHeader));
        }

        [Test]
        public void WriteStateFollowsTheDocument()
        {
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Start));

            writer.WriteStartDocument();
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Prolog));

            writer.WriteStartElement("root");
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Element));

            writer.WriteStartAttribute("a");
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Attribute));
            writer.WriteString("1");
            writer.WriteEndAttribute();

            writer.WriteString("text");
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Content));

            writer.WriteEndElement();
            writer.WriteEndDocument();
            writer.Close();
            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Closed));
        }

        [Test]
        public void LookupPrefixFindsDeclaredNamespace()
        {
            FITestHelper.Write(w =>
            {
                w.WriteStartElement("p", "root", "urn:test");
                Assert.That(w.LookupPrefix("urn:test"), Is.EqualTo("p"));
                w.WriteEndElement();
            });
        }

        [Test]
        public void CloseClosesTheUnderlyingStream()
        {
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            writer.WriteStartDocument();
            writer.WriteElementString("root", "x");
            writer.WriteEndDocument();
            writer.Close();

            Assert.That(stream.CanWrite, Is.False);
        }

        [Test]
        public void EmptyAndNullDataAreIgnored()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteRestrictedAlphabetString("", 1);
                w.WriteEncodedData(Array.Empty<byte>(), new Uri("urn:unused"));
                w.WriteEndElement();
            });

            Assert.That(FITestHelper.Decode(data).DocumentElement!.OuterXml, Is.EqualTo("<root></root>"));
        }

        [Test]
        public void WhitespaceInsideElementIsWrittenAsText()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteWhitespace(" \t\r\n");
                w.WriteEndElement();
            });

            Assert.That(FITestHelper.Decode(data).DocumentElement!.InnerText, Is.EqualTo(" \t\r\n"));
        }

        [Test]
        public void WhitespaceOutsideDocumentElementIsIgnored()
        {
            // a Fast Infoset document has no character content outside the document element
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            writer.WriteWhitespace("\n");
            writer.WriteStartDocument();
            writer.WriteWhitespace("\n");
            writer.WriteElementString("root", "x");
            writer.WriteWhitespace("\n");
            writer.WriteEndDocument();
            writer.Close();

            Assert.That(FITestHelper.Decode(stream.ToArray()).OuterXml, Is.EqualTo("<root>x</root>"));
        }

        [Test]
        public void WhitespaceWithOtherCharactersThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            writer.WriteStartElement("root");
            Assert.Throws<ArgumentException>(() => writer.WriteWhitespace(" x "));
        }

        [Test]
        public void SurrogateCharEntity()
        {
            string smiley = "\U0001F600";
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteSurrogateCharEntity(smiley[1], smiley[0]);
                w.WriteEndElement();
            });

            Assert.That(FITestHelper.Decode(data).DocumentElement!.InnerText, Is.EqualTo(smiley));
        }

        [Test]
        public void InvalidSurrogateCharEntityThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            writer.WriteStartElement("root");
            Assert.Throws<ArgumentException>(() => writer.WriteSurrogateCharEntity('a', 'b'));
        }
    }
}
