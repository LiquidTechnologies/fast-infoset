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
    /// Writes XML with FIWriter, reads it back with FIReader and checks nothing was lost.
    /// </summary>
    [TestFixture]
    public class RoundTripTests
    {
        private static void AssertRoundTrip(string xml)
        {
            XmlDocument original = FITestHelper.LoadXml(xml);
            XmlDocument decoded = FITestHelper.RoundTrip(original);
            Assert.That(FITestHelper.Normalize(decoded), Is.EqualTo(FITestHelper.Normalize(original)));
        }

        [Test]
        public void EmptyElement()
        {
            AssertRoundTrip("<root/>");
        }

        [Test]
        public void NestedElementsAndText()
        {
            AssertRoundTrip("<root><a>one</a><b><c>two</c><c>three</c></b></root>");
        }

        [Test]
        public void Attributes()
        {
            AssertRoundTrip("<root id=\"1\" name=\"first\"><child id=\"2\" empty=\"\" /></root>");
        }

        [Test]
        public void RepeatedNamesAndValuesUseIndexes()
        {
            // repeated names/values exercise the vocabulary index tables
            StringBuilder sb = new StringBuilder("<items>");
            for (int i = 0; i < 50; i++)
                sb.Append("<item type=\"widget\" n=\"").Append(i % 5).Append("\">value</item>");
            sb.Append("</items>");
            AssertRoundTrip(sb.ToString());
        }

        [Test]
        public void DefaultNamespace()
        {
            AssertRoundTrip("<root xmlns=\"urn:test\"><child>x</child></root>");
        }

        [Test]
        public void PrefixedNamespaces()
        {
            AssertRoundTrip("<a:root xmlns:a=\"urn:a\" xmlns:b=\"urn:b\"><b:child a:attr=\"1\">x</b:child><a:child /></a:root>");
        }

        [Test]
        public void NamespaceRedeclaredInChild()
        {
            AssertRoundTrip("<p:root xmlns:p=\"urn:one\"><p:child xmlns:p=\"urn:two\"><p:leaf /></p:child></p:root>");
        }

        [Test]
        public void CommentsAndProcessingInstructions()
        {
            AssertRoundTrip("<?pi-before data?><!--before--><root><!-- inside --><?target some data?></root><!--after-->");
        }

        [Test]
        public void RepeatedProcessingInstructionsAndComments()
        {
            // the second occurrence of each target, content and comment is written as a table index
            AssertRoundTrip("<root><?t d?><!--c--><a><?t d?><!--c--><?t e?></a><?u d?><!--c--></root>");
        }

        [Test]
        public void UnicodeText()
        {
            AssertRoundTrip("<root name=\"café\">日本語 éè Ω \U0001F600</root>");
        }

        [Test]
        public void EscapedCharacters()
        {
            AssertRoundTrip("<root a=\"&lt;&amp;&gt;&quot;'\">&lt;tag&gt; &amp; more</root>");
        }

        [Test]
        public void MixedContentAndWhitespace()
        {
            AssertRoundTrip("<root>\n  <a>text <b>bold</b> tail</a>\n  <c>  padded  </c>\n</root>");
        }

        [Test]
        public void LongText()
        {
            AssertRoundTrip("<root>" + new string('x', 100000) + "</root>");
        }

        [Test]
        public void ManyDistinctNames()
        {
            // more than 64/128 distinct names forces the larger index encodings
            StringBuilder sb = new StringBuilder("<root>");
            for (int i = 0; i < 300; i++)
                sb.Append("<e").Append(i).Append(" a").Append(i).Append("=\"v").Append(i).Append("\">t").Append(i).Append("</e").Append(i).Append('>');
            sb.Append("</root>");
            AssertRoundTrip(sb.ToString());
        }

        [Test]
        public void CDataIsReadBackAsText()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteCData("<not markup> & stuff");
                w.WriteEndElement();
            });

            XmlDocument decoded = FITestHelper.Decode(data);
            Assert.That(decoded.DocumentElement!.InnerText, Is.EqualTo("<not markup> & stuff"));
        }

        [Test]
        public void Base64IsReadBackAsBase64Text()
        {
            byte[] bytes = { 0, 1, 2, 3, 250, 251, 252, 253, 254, 255 };
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("root");
                w.WriteBase64(bytes, 0, bytes.Length);
                w.WriteEndElement();
            });

            XmlDocument decoded = FITestHelper.Decode(data);
            Assert.That(Convert.FromBase64String(decoded.DocumentElement!.InnerText), Is.EqualTo(bytes));
        }

        [Test]
        public void DocumentedXmlWriterCreatePattern()
        {
            // The pattern from the FIWriter/FIReader XML docs: wrap them in XmlWriter.Create/XmlReader.Create.
            XmlDocument original = FITestHelper.LoadXml("<root a=\"1\"><child>text</child></root>");

            MemoryStream stream = new MemoryStream();
            using (XmlWriter writer = XmlWriter.Create(new FIWriter(stream)))
                original.WriteTo(writer);

            XmlDocument decoded = new XmlDocument();
            using (XmlReader reader = XmlReader.Create(new FIReader(new MemoryStream(stream.ToArray())), new XmlReaderSettings()))
                decoded.Load(reader);

            Assert.That(decoded.DocumentElement!.OuterXml, Is.EqualTo(original.DocumentElement!.OuterXml));
        }

        [Test]
        public void FileConstructors()
        {
            string path = Path.Combine(Path.GetTempPath(), "fi-test-" + Guid.NewGuid().ToString("N") + ".finf");
            try
            {
                XmlDocument original = FITestHelper.LoadXml("<root><child>file</child></root>");

                FIWriter writer = new FIWriter(path);
                writer.WriteStartDocument();
                original.DocumentElement!.WriteTo(writer);
                writer.WriteEndDocument();
                writer.Close();

                XmlDocument decoded = new XmlDocument();
                using (FIReader reader = new FIReader(path))
                    decoded.Load(reader);

                Assert.That(decoded.OuterXml, Is.EqualTo(original.OuterXml));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void EncodedIsSmallerThanXmlForRepetitiveDocument()
        {
            StringBuilder sb = new StringBuilder("<orders>");
            for (int i = 0; i < 500; i++)
                sb.Append("<order status=\"shipped\"><customer>Customer Name</customer><amount>12.50</amount></order>");
            sb.Append("</orders>");
            string xml = sb.ToString();

            byte[] encoded = FITestHelper.Encode(FITestHelper.LoadXml(xml));

            Assert.That(encoded.Length, Is.LessThan(Encoding.UTF8.GetByteCount(xml) / 2));
        }
    }
}
