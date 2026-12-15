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

using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using NUnit.Framework;

namespace LiquidTechnologies.FastInfoset.NUnit
{
    /// <summary>
    /// The namespace declarations FIWriter adds. A name's namespace must be consistent with the namespace attributes
    /// [X.891 Section 11.3], and other implementations can't read a document where it isn't.
    /// </summary>
    [TestFixture]
    public class NamespaceTests
    {
        private const string XmlnsUri = "http://www.w3.org/2000/xmlns/";

        private static string Write(Action<XmlWriter> body)
        {
            return FITestHelper.NormalizeOrder(FITestHelper.Decode(FITestHelper.Write(w => body(w))));
        }

        // the same calls on .NET's XmlWriter
        private static string WriteXml(Action<XmlWriter> body)
        {
            StringWriter text = new StringWriter();
            using (XmlWriter writer = XmlWriter.Create(text, new XmlWriterSettings { OmitXmlDeclaration = true }))
                body(writer);
            return FITestHelper.NormalizeOrder(FITestHelper.LoadXml(text.ToString()));
        }

        private static IEnumerable<TestCaseData> Cases()
        {
            TestCaseData Case(string name, string expected, Action<XmlWriter> body) => new TestCaseData(expected, body).SetArgDisplayNames(name);

            yield return Case("element prefix", "<p:a xmlns:p=\"urn:1\"></p:a>", w =>
            {
                w.WriteStartElement("p", "a", "urn:1");
                w.WriteEndElement();
            });
            yield return Case("default namespace", "<a xmlns=\"urn:1\"><b></b></a>", w =>
            {
                w.WriteStartElement("a", "urn:1");
                w.WriteStartElement("b", "urn:1");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            yield return Case("attribute prefix", "<a p:x=\"1\" xmlns:p=\"urn:1\"></a>", w =>
            {
                w.WriteStartElement("a");
                w.WriteAttributeString("p", "x", "urn:1", "1");
                w.WriteEndElement();
            });
            yield return Case("declared once", "<p:a p:x=\"1\" xmlns:p=\"urn:1\"><p:b></p:b></p:a>", w =>
            {
                w.WriteStartElement("p", "a", "urn:1");
                w.WriteAttributeString("p", "x", "urn:1", "1");
                w.WriteStartElement("p", "b", "urn:1");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            yield return Case("sibling declares again", "<a><p:b xmlns:p=\"urn:1\"></p:b><p:b xmlns:p=\"urn:1\"></p:b></a>", w =>
            {
                w.WriteStartElement("a");
                for (int i = 0; i < 2; i++)
                {
                    w.WriteStartElement("p", "b", "urn:1");
                    w.WriteEndElement();
                }
                w.WriteEndElement();
            });
            yield return Case("prefix redefined by a child", "<p:a xmlns:p=\"urn:1\"><p:b xmlns:p=\"urn:2\"></p:b><p:c></p:c></p:a>", w =>
            {
                w.WriteStartElement("p", "a", "urn:1");
                w.WriteStartElement("p", "b", "urn:2");
                w.WriteEndElement();
                w.WriteStartElement("p", "c", "urn:1");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            yield return Case("no namespace in a default namespace", "<a xmlns=\"urn:1\"><b xmlns=\"\"></b></a>", w =>
            {
                w.WriteStartElement("a", "urn:1");
                w.WriteStartElement("b", "");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            yield return Case("unspecified namespace is the default namespace", "<a xmlns=\"urn:1\"><b></b></a>", w =>
            {
                w.WriteStartElement("a", "urn:1");
                w.WriteStartElement("b");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            yield return Case("prefix found for the namespace", "<p:a xmlns:p=\"urn:1\"><p:b></p:b></p:a>", w =>
            {
                w.WriteStartElement("p", "a", "urn:1");
                w.WriteStartElement("b", "urn:1");
                w.WriteEndElement();
                w.WriteEndElement();
            });
            yield return Case("explicit declaration after use", "<p:a xmlns:p=\"urn:1\" xmlns:q=\"urn:2\" q:x=\"1\"></p:a>", w =>
            {
                w.WriteStartElement("p", "a", "urn:1");
                w.WriteAttributeString("q", "x", "urn:2", "1");
                w.WriteAttributeString("xmlns", "p", null, "urn:1");
                w.WriteAttributeString("xmlns", "q", null, "urn:2");
                w.WriteEndElement();
            });
            yield return Case("xml prefix is not declared", "<a xml:lang=\"en\" xml:space=\"preserve\"></a>", w =>
            {
                w.WriteStartElement("a");
                w.WriteAttributeString("xml", "lang", null, "en");
                w.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve");
                w.WriteEndElement();
            });
            yield return Case("attribute uses a declared prefix", "<a xmlns:p=\"urn:1\"><b p:x=\"1\"></b></a>", w =>
            {
                w.WriteStartElement("a");
                w.WriteAttributeString("xmlns", "p", null, "urn:1");
                w.WriteStartElement("b");
                w.WriteAttributeString("x", "urn:1", "1");
                w.WriteEndElement();
                w.WriteEndElement();
            });
        }

        [TestCaseSource(nameof(Cases))]
        public void DeclarationsMatchXmlWriter(string expected, Action<XmlWriter> body)
        {
            string actual = Write(body);
            Assert.That(actual, Is.EqualTo(FITestHelper.NormalizeOrder(FITestHelper.LoadXml(expected))));
            Assert.That(actual, Is.EqualTo(WriteXml(body)), "XmlWriter.Create");
        }

        [Test]
        public void XmlnsAttributeSetsTheNamespaceOfAnElementWithoutOne()
        {
            // as XmlTextWriter; XmlWriter.Create doesn't allow it
            string xml = Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteAttributeString("xmlns", "urn:1");
                w.WriteEndElement();
            });
            Assert.That(xml, Is.EqualTo("<a xmlns=\"urn:1\"></a>"));
        }

        [TestCase("p")]
        [TestCase("q")]
        public void AttributeKeepsItsPrefixWhenTwoHaveTheSameNamespace(string prefix)
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteAttributeString("xmlns", "p", null, "urn:1");
                w.WriteAttributeString("xmlns", "q", null, "urn:1");
                w.WriteAttributeString(prefix, "x", "urn:1", "1");
                w.WriteEndElement();
            });

            // not with XmlDocument.OuterXml, which chooses a prefix itself
            using FIReader reader = new FIReader(new MemoryStream(data));
            reader.Read();
            Assert.That(reader.MoveToAttribute("x", "urn:1"), Is.True);
            Assert.That(reader.Prefix, Is.EqualTo(prefix));
        }

        [Test]
        public void AttributeGetsAPrefixThatIsNotInUse()
        {
            XmlDocument doc = FITestHelper.Decode(FITestHelper.Write(w =>
            {
                w.WriteStartElement("d1p1", "a", "urn:1");
                w.WriteAttributeString("x", "urn:2", "2");             // no prefix
                w.WriteAttributeString("d1p1", "x", "urn:3", "3");     // prefix has another namespace
                w.WriteEndElement();
            }));
            XmlElement a = doc.DocumentElement!;
            Assert.That(a.NamespaceURI, Is.EqualTo("urn:1"));
            Assert.That(a.GetAttribute("x", "urn:2"), Is.EqualTo("2"));
            Assert.That(a.GetAttribute("x", "urn:3"), Is.EqualTo("3"));
            Assert.That(FITestHelper.LoadXml(doc.OuterXml).OuterXml, Is.EqualTo(doc.OuterXml), "each prefix is declared once");
        }

        [Test]
        public void RedefiningAPrefixOnTheSameElementThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartElement("p", "a", "urn:1");
            Assert.Throws<LtFastInfosetException>(() => writer.WriteAttributeString("xmlns", "p", null, "urn:2"));
        }

        [Test]
        public void ADeclarationIsNotWrittenTwice()
        {
            byte[] data = FITestHelper.Write(w =>
            {
                w.WriteStartElement("p", "a", "urn:1");
                w.WriteAttributeString("xmlns", "p", XmlnsUri, "urn:1");
                w.WriteEndElement();
            });
            // namespace attribute with a prefix and a namespace name: '11001111' [X.891 Section C.12]
            Assert.That(data.Count(b => b == 0xCF), Is.EqualTo(1));
        }

        [Test]
        public void LookupPrefixOnlyFindsNamespacesInScope()
        {
            FITestHelper.Write(w =>
            {
                w.WriteStartElement("a");
                w.WriteStartElement("p", "b", "urn:1");
                Assert.That(w.LookupPrefix("urn:1"), Is.EqualTo("p"));
                w.WriteEndElement();
                Assert.That(w.LookupPrefix("urn:1"), Is.Null);
                w.WriteEndElement();
            });
        }

        [Test]
        public void UnprefixedNamesMatchTheExternalVocabulary()
        {
            // XmlDocument gives "" for no prefix and no namespace, where the vocabulary has null
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri("urn:vocab"));
            vocabulary.AddElementNameSurrogate("item");
            vocabulary.AddAttributeNameSurrogate("id");
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(vocabulary);

            XmlDocument doc = FITestHelper.LoadXml("<item id=\"1\"></item>");
            byte[] data = FITestHelper.Encode(doc, vocabulary);
            Assert.That(System.Text.Encoding.ASCII.GetString(data), Does.Not.Contain("item").And.Not.Contain("id"));
            Assert.That(FITestHelper.Normalize(FITestHelper.Decode(data, manager)), Is.EqualTo(doc.OuterXml));
        }

        [Test]
        public void NamespaceDeclarationsUseTheNameTable()
        {
            // XmlReader names come from its NameTable, so callers can compare them by reference
            NameTable nameTable = new NameTable();
            string xmlnsUri = nameTable.Add(new string(XmlnsUri.ToCharArray()));
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml("<a xmlns=\"urn:1\" xmlns:p=\"urn:2\"></a>"));

            using FIReader reader = new FIReader(new MemoryStream(data), null, nameTable);
            reader.MoveToContent();
            Assert.That(reader.AttributeCount, Is.EqualTo(2));
            while (reader.MoveToNextAttribute())
                Assert.That(reader.NamespaceURI, Is.SameAs(xmlnsUri), reader.Name);
        }

        [Test]
        public void ReadSubtreeDoesNotRepeatNamespaceDeclarations()
        {
            // ReadSubtree finds the declarations by reference, and added the ones it missed a second time.
            // The name table has its own copy of the string, otherwise .NET may share one and hide the problem.
            NameTable nameTable = new NameTable();
            nameTable.Add(new string(XmlnsUri.ToCharArray()));
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml("<a><p:b xmlns:p=\"urn:1\" p:id=\"1\"><c xmlns=\"urn:2\"></c></p:b></a>"));

            using FIReader reader = new FIReader(new MemoryStream(data), null, nameTable);
            reader.MoveToContent();
            reader.Read();
            XElement element = XElement.Load(reader.ReadSubtree());
            Assert.That(element.DescendantsAndSelf().Attributes().Select(a => a.ToString()),
                Is.EquivalentTo(new[] { "xmlns:p=\"urn:1\"", "p:id=\"1\"", "xmlns=\"urn:2\"" }));
        }

        [XmlRoot("order", Namespace = "urn:order")]
        public class Order
        {
            [XmlAttribute("id", Namespace = "urn:id")] public string Id = "";
            [XmlElement("line", Namespace = "urn:line")] public string[] Lines = new string[0];
        }

        [Test]
        public void XmlSerializerRoundTrips()
        {
            XmlSerializer serializer = new XmlSerializer(typeof(Order));
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            serializer.Serialize(writer, new Order { Id = "7", Lines = new[] { "a", "b" } });
            writer.Close();

            using FIReader reader = new FIReader(new MemoryStream(stream.ToArray()));
            Order result = (Order)serializer.Deserialize(reader)!;
            Assert.That(result.Id, Is.EqualTo("7"));
            Assert.That(result.Lines, Is.EqualTo(new[] { "a", "b" }));
        }
    }
}
