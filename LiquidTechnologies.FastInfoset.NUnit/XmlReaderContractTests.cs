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
    /// What .NET classes that take an XmlReader rely on: names that come from the reader's NameTable, as they are compared
    /// by reference, and Read returning false after the end of the document.
    /// </summary>
    [TestFixture]
    public class XmlReaderContractTests
    {
        private const string Xml =
            "<doc xmlns=\"urn:d\" xmlns:z=\"urn:z\" z:extra=\"1\"><?pi data?><known xml:lang=\"en\">k</known><z:t z:extra=\"2\">x</z:t></doc>";

        // a string that isn't the same object as a literal, as if it was read from a file
        private static string Copy(string s) => new string(s.ToCharArray());

        // a name table that already has its own copy of each name
        private static NameTable CreateNameTable()
        {
            NameTable nameTable = new NameTable();
            foreach (string name in new[] { "xml", "http://www.w3.org/XML/1998/namespace", "xmlns", "http://www.w3.org/2000/xmlns/",
                "doc", "known", "t", "extra", "lang", "z", "pi", "urn:d", "urn:z", "z:t", "z:extra", "xml:lang", "xmlns:z" })
                nameTable.Add(Copy(name));
            return nameTable;
        }

        private static FIExternalVocabulary CreateVocabulary()
        {
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri("urn:vocab"));
            vocabulary.AddElementNameSurrogate(Copy("urn:d"), Copy("doc"));
            vocabulary.AddElementNameSurrogate(Copy("urn:d"), Copy("known"));
            vocabulary.AddAttributeNameSurrogate(Copy("z"), Copy("urn:z"), Copy("extra"));
            vocabulary.AddLocalName(Copy("t"));
            vocabulary.AddLocalName(Copy("lang"));
            vocabulary.AddOtherNCName(Copy("pi"));
            return vocabulary;
        }

        private static FIReader CreateReader(bool externalVocabulary, XmlNameTable? nameTable = null)
        {
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml(Xml), externalVocabulary ? CreateVocabulary() : null);
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(CreateVocabulary());
            return new FIReader(new MemoryStream(data), manager, nameTable);
        }

        [Test]
        public void NamesComeFromTheNameTable([Values] bool externalVocabulary)
        {
            NameTable nameTable = CreateNameTable();
            using FIReader reader = CreateReader(externalVocabulary, nameTable);

            void CheckNames()
            {
                foreach (string name in new[] { reader.LocalName, reader.NamespaceURI, reader.Prefix, reader.Name })
                    Assert.That(name, Is.SameAs(nameTable.Get(name)), $"{reader.NodeType} {reader.Name}: '{name}'");
            }

            while (reader.Read())
            {
                CheckNames();
                while (reader.MoveToNextAttribute())
                    CheckNames();
            }
        }

        [XmlRoot("doc", Namespace = "urn:d")]
        public class Doc
        {
            [XmlAttribute("extra", Namespace = "urn:z")] public string? Extra;
            [XmlElement("known")] public Known? Known;
            [XmlAnyElement] public XmlElement[]? Any;
        }

        public class Known
        {
            [XmlAttribute("lang", Namespace = "http://www.w3.org/XML/1998/namespace")] public string? Lang;
            [XmlText] public string? Text;
        }

        [Test]
        public void XmlSerializerFindsTheNames([Values] bool externalVocabulary)
        {
            using FIReader reader = CreateReader(externalVocabulary);
            Doc doc = (Doc)new XmlSerializer(typeof(Doc)).Deserialize(reader)!;

            Assert.That(doc.Extra, Is.EqualTo("1"));
            Assert.That(doc.Known?.Text, Is.EqualTo("k"));
            Assert.That(doc.Known?.Lang, Is.EqualTo("en"));
            Assert.That(doc.Any, Has.Length.EqualTo(1));
            Assert.That(doc.Any![0].OuterXml, Is.EqualTo("<z:t z:extra=\"2\" xmlns:z=\"urn:z\">x</z:t>"));
        }

        [Test]
        public void ReadAfterTheEndReturnsFalse()
        {
            using FIReader reader = CreateReader(false);
            while (reader.Read()) { }

            Assert.That(reader.Read(), Is.False);
            Assert.That(reader.Read(), Is.False);
            Assert.That(reader.EOF, Is.True);
            Assert.That(reader.ReadState, Is.EqualTo(ReadState.EndOfFile));
            Assert.That(reader.NodeType, Is.EqualTo(XmlNodeType.None));
        }

        [Test]
        public void XElementLoad()
        {
            using FIReader reader = CreateReader(false);
            Assert.That(XElement.Load(reader).ToString(SaveOptions.DisableFormatting), Is.EqualTo(Xml));
        }

        [Test]
        public void XmlReaderCreateWrapsTheReader()
        {
            using XmlReader reader = XmlReader.Create(CreateReader(false), new XmlReaderSettings { IgnoreProcessingInstructions = true });
            Assert.That(XElement.Load(reader).ToString(SaveOptions.DisableFormatting), Is.EqualTo(Xml.Replace("<?pi data?>", "")));
        }

        [Test]
        public void ATruncatedDocumentStillThrows()
        {
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml(Xml));
            Array.Resize(ref data, data.Length - 5);
            using FIReader reader = new FIReader(new MemoryStream(data));
            Assert.Throws<LtFastInfosetException>(() => { while (reader.Read()) { } });
        }
    }
}
