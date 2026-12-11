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
using NUnit.Framework;

namespace LiquidTechnologies.FastInfoset.NUnit
{
    [TestFixture]
    public class ReaderTests
    {
        private static FIReader OpenReader(string xml)
        {
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml(xml));
            return new FIReader(new MemoryStream(data));
        }

        private static void ReadToElement(FIReader reader, string localName)
        {
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == localName)
                    return;
            }
            Assert.Fail($"Element '{localName}' not found");
        }

        [Test]
        public void ReadsNodesInDocumentOrder()
        {
            using FIReader reader = OpenReader("<root><a>text</a><!--c--><b/></root>");

            List<string> nodes = new List<string>();
            while (reader.Read())
                nodes.Add(reader.NodeType + ":" + (reader.NodeType == XmlNodeType.Element || reader.NodeType == XmlNodeType.EndElement ? reader.LocalName : reader.Value));

            Assert.That(nodes, Is.EqualTo(new[]
            {
                "Element:root",
                "Element:a",
                "Text:text",
                "EndElement:a",
                "Comment:c",
                "Element:b",
                "EndElement:b", // <b/> is read back as <b></b>
                "EndElement:root",
            }));
            Assert.That(reader.EOF, Is.True);
            Assert.That(reader.ReadState, Is.EqualTo(ReadState.EndOfFile));
        }

        [Test]
        public void ReadStateBeforeAndAfterClose()
        {
            FIReader reader = OpenReader("<root/>");
            Assert.That(reader.ReadState, Is.EqualTo(ReadState.Initial));

            reader.Read();
            Assert.That(reader.ReadState, Is.EqualTo(ReadState.Interactive));

            reader.Close();
            Assert.That(reader.ReadState, Is.EqualTo(ReadState.Closed));
        }

        [Test]
        public void DepthAndIsEmptyElement()
        {
            using FIReader reader = OpenReader("<root><a><b/></a></root>");

            ReadToElement(reader, "root");
            Assert.That(reader.Depth, Is.EqualTo(0));
            Assert.That(reader.IsEmptyElement, Is.False);

            ReadToElement(reader, "a");
            Assert.That(reader.Depth, Is.EqualTo(1));

            ReadToElement(reader, "b");
            Assert.That(reader.Depth, Is.EqualTo(2));
            // Fast Infoset does not record <b/> vs <b></b>, so IsEmptyElement is not checked here
        }

        [Test]
        public void AttributeAccess()
        {
            using FIReader reader = OpenReader("<root first=\"1\" second=\"two\"/>");
            ReadToElement(reader, "root");

            Assert.That(reader.HasAttributes, Is.True);
            Assert.That(reader.AttributeCount, Is.EqualTo(2));
            Assert.That(reader.GetAttribute("first"), Is.EqualTo("1"));
            Assert.That(reader.GetAttribute("second"), Is.EqualTo("two"));
            Assert.That(reader.GetAttribute("missing"), Is.Null);
            Assert.That(reader.GetAttribute(1), Is.EqualTo("two"));

            Assert.That(reader.MoveToAttribute("second"), Is.True);
            Assert.That(reader.NodeType, Is.EqualTo(XmlNodeType.Attribute));
            Assert.That(reader.Value, Is.EqualTo("two"));

            Assert.That(reader.MoveToFirstAttribute(), Is.True);
            Assert.That(reader.LocalName, Is.EqualTo("first"));
            Assert.That(reader.MoveToNextAttribute(), Is.True);
            Assert.That(reader.LocalName, Is.EqualTo("second"));
            Assert.That(reader.MoveToNextAttribute(), Is.False);

            Assert.That(reader.MoveToElement(), Is.True);
            Assert.That(reader.NodeType, Is.EqualTo(XmlNodeType.Element));
            Assert.That(reader.LocalName, Is.EqualTo("root"));

            Assert.That(reader.MoveToAttribute("missing"), Is.False);
        }

        [Test]
        public void ReadAttributeValue()
        {
            using FIReader reader = OpenReader("<root a=\"value\"/>");
            ReadToElement(reader, "root");

            reader.MoveToAttribute(0);
            Assert.That(reader.ReadAttributeValue(), Is.True);
            Assert.That(reader.NodeType, Is.EqualTo(XmlNodeType.Text));
            Assert.That(reader.Value, Is.EqualTo("value"));
        }

        [Test]
        public void NamespaceProperties()
        {
            using FIReader reader = OpenReader("<p:root xmlns:p=\"urn:p\" p:a=\"1\"><child xmlns=\"urn:d\"/></p:root>");

            ReadToElement(reader, "root");
            Assert.That(reader.Prefix, Is.EqualTo("p"));
            Assert.That(reader.NamespaceURI, Is.EqualTo("urn:p"));
            Assert.That(reader.Name, Is.EqualTo("p:root"));
            Assert.That(reader.LookupNamespace("p"), Is.EqualTo("urn:p"));
            Assert.That(reader.GetAttribute("a", "urn:p"), Is.EqualTo("1"));
            Assert.That(reader.MoveToAttribute("a", "urn:p"), Is.True);
            Assert.That(reader.Value, Is.EqualTo("1"));

            ReadToElement(reader, "child");
            Assert.That(reader.Prefix, Is.EqualTo(""));
            Assert.That(reader.NamespaceURI, Is.EqualTo("urn:d"));
        }

        [Test]
        public void NameTableIsUsedForNames()
        {
            NameTable nameTable = new NameTable();
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml("<root/>"));

            using FIReader reader = new FIReader(new MemoryStream(data), null, nameTable);
            reader.Read();

            Assert.That(reader.NameTable, Is.SameAs(nameTable));
            Assert.That(nameTable.Get("root"), Is.Not.Null);
        }

        private static List<string> Describe(XmlReader reader)
        {
            List<string> nodes = new List<string>();
            while (reader.Read())
                nodes.Add($"{reader.NodeType} name='{reader.Name}' value='{reader.Value}' depth={reader.Depth}");
            return nodes;
        }

        [TestCase("<root/>")]
        [TestCase("<?p1 a?><!--c1--><root>t1<!--c2--><a>t2<?p2 b?></a></root><!--c3-->")]
        [TestCase("<p:root xmlns:p=\"urn:p\"><p:a><b>text</b></p:a><c/></p:root>")]
        public void NodeSequenceMatchesXmlReader(string xml)
        {
            // names, values and depths of every node, including end elements, comments and PIs.
            // FI has no empty element form, so compare with the XML with <a/> expanded to <a></a>.
            List<string> expected;
            string expanded = FITestHelper.Normalize(FITestHelper.LoadXml(xml));
            using (XmlReader xmlReader = XmlReader.Create(new StringReader(expanded)))
                expected = Describe(xmlReader);

            using FIReader reader = OpenReader(xml);
            Assert.That(Describe(reader), Is.EqualTo(expected));
        }

        [Test]
        public void LookupNamespaceFollowsScope()
        {
            using FIReader reader = OpenReader("<root xmlns=\"urn:default\" xmlns:p=\"urn:one\"><p:child xmlns:p=\"urn:two\"/><after/></root>");

            ReadToElement(reader, "root");
            Assert.That(reader.LookupNamespace(""), Is.EqualTo("urn:default"));
            Assert.That(reader.LookupNamespace("p"), Is.EqualTo("urn:one"));
            Assert.That(reader.LookupNamespace("missing"), Is.Null);
            Assert.That(reader.LookupNamespace("xml"), Is.EqualTo("http://www.w3.org/XML/1998/namespace"));

            ReadToElement(reader, "child");
            Assert.That(reader.LookupNamespace("p"), Is.EqualTo("urn:two"));

            reader.Read();
            Assert.That(reader.NodeType, Is.EqualTo(XmlNodeType.EndElement));
            Assert.That(reader.LookupNamespace("p"), Is.EqualTo("urn:two"), "still in scope on the end element");

            ReadToElement(reader, "after");
            Assert.That(reader.LookupNamespace("p"), Is.EqualTo("urn:one"), "child's declaration is out of scope");
        }
    }
}
