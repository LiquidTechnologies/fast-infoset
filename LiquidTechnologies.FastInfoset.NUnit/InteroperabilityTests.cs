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
    /// <summary>
    /// Reads documents that this library didn't write: the examples in X.891 Annex D, and documents written by the Java
    /// implementation (see TestData\README.md).
    /// </summary>
    [TestFixture]
    public class InteroperabilityTests
    {
        private const string AnnexDVocabulary = "urn:oasis:names:tc:ubl:Order:1:0:joinery:example";

        private static string DataPath(params string[] path)
        {
            return Path.Combine(new[] { TestContext.CurrentContext.TestDirectory, "TestData" }.Concat(path).ToArray());
        }

        private static XmlDocument LoadFile(string path)
        {
            XmlDocument doc = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
            doc.Load(path);
            return doc;
        }

        // the external vocabulary of X.891 Annex D, Table 3
        private static FIExternalVocabulary CreateAnnexDVocabulary()
        {
            FIExternalVocabulary vocabulary = new FIExternalVocabulary(new Uri(AnnexDVocabulary));
            foreach (string line in File.ReadAllLines(DataPath("annexd", "UBL-example-vocabulary.txt")))
            {
                string[] parts = line.Split('|');
                switch (parts[0])
                {
                    case "P": vocabulary.AddPrefixName(parts[1]); break;
                    case "N": vocabulary.AddNamespaceName(parts[1]); break;
                    case "L": vocabulary.AddLocalName(parts[1]); break;
                    case "E":
                        if (parts[1].Length == 0)
                            vocabulary.AddElementNameSurrogate(parts[2], parts[3]);
                        else
                            vocabulary.AddElementNameSurrogate(parts[1], parts[2], parts[3]);
                        break;
                    case "A":
                        if (parts[2].Length == 0)
                            vocabulary.AddAttributeNameSurrogate(parts[3]);
                        else
                            vocabulary.AddAttributeNameSurrogate(parts[1], parts[2], parts[3]);
                        break;
                }
            }
            return vocabulary;
        }

        [TestCase("UBL-example.finf", 1322)]
        [TestCase("UBL-example-refvocab.finf", 684)]
        public void AnnexDExample(string file, int length)
        {
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(CreateAnnexDVocabulary());

            byte[] data = File.ReadAllBytes(DataPath("annexd", file));
            Assert.That(data, Has.Length.EqualTo(length), "the size in X.891 Table 2");
            Assert.That(FITestHelper.NormalizeOrder(FITestHelper.Decode(data, manager)),
                Is.EqualTo(FITestHelper.NormalizeOrder(LoadFile(DataPath("annexd", "UBL-example.xml")))));
        }

        [Test]
        public void AnnexDExampleCanBeWrittenWithItsVocabulary()
        {
            FIExternalVocabulary vocabulary = CreateAnnexDVocabulary();
            FIVocabularyManager manager = new FIVocabularyManager();
            manager.AddVocabulary(vocabulary);

            XmlDocument doc = LoadFile(DataPath("annexd", "UBL-example.xml"));
            byte[] data = FITestHelper.Encode(doc, vocabulary);
            Assert.That(data.Length, Is.LessThanOrEqualTo(684), "no larger than the example in X.891");
            Assert.That(FITestHelper.NormalizeOrder(FITestHelper.Decode(data, manager)), Is.EqualTo(FITestHelper.NormalizeOrder(doc)));
        }

        private static IEnumerable<string> JavaFiles()
        {
            string folder = Path.Combine(Path.GetDirectoryName(typeof(InteroperabilityTests).Assembly.Location)!, "TestData", "java");
            return Directory.GetFiles(folder, "*.fi").Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal);
        }

        [TestCaseSource(nameof(JavaFiles))]
        public void DocumentWrittenByJava(string file)
        {
            XmlDocument expected = LoadFile(DataPath("java", file.Split('.')[0] + ".xml"));
            if (expected.DocumentType != null)
                expected.RemoveChild(expected.DocumentType); // FIReader skips it

            XmlDocument actual = FITestHelper.Decode(File.ReadAllBytes(DataPath("java", file)));
            Assert.That(Text(actual), Is.EqualTo(Text(expected)));
        }

        // a CDATA section is written as text by some writers, and whitespace outside the document element isn't written
        private static string Text(XmlDocument doc)
        {
            foreach (XmlNode node in doc.SelectNodes("//text()")!.Cast<XmlNode>().ToList())
            {
                if (node is XmlCDataSection)
                    node.ParentNode!.ReplaceChild(doc.CreateTextNode(node.Value), node);
            }
            foreach (XmlNode node in doc.ChildNodes.Cast<XmlNode>().Where(n => n is XmlWhitespace).ToList())
                doc.RemoveChild(node);
            return FITestHelper.NormalizeOrder(doc);
        }

        [TestCase("bool-9", "true false false true false false true false false")]
        [TestCase("short-3", "3 -774 -1551")]
        [TestCase("int-3", "3 -77777774 -155555551")]
        [TestCase("long-2", "3 -7777777777774")]
        [TestCase("base64-4", "AAcOFQ==")]
        [TestCase("uuid-2", "00000000-0000-0000-0000-000000000001 fffff8ed-1851-838f-0000-00174876e800")]
        [TestCase("float-2", "-1.0E0 -6.666667E-1")] // Java itself gives "-1.0 -0.6666667", which isn't canonical [X.891 Section 10.8.1]
        [TestCase("date", "2026-12-15T10:20:30Z")]
        [TestCase("cdata", "<x> & é")]
        [TestCase("attr-int-3", "3 -77777774 -155555551")]
        [TestCase("attr-uuid-1", "00000000-0000-0000-0000-000000000001")]
        public void EncodedValueWrittenByJava(string file, string expected)
        {
            XmlDocument doc = FITestHelper.Decode(File.ReadAllBytes(DataPath("java-typed", file + ".fi")));
            XmlNode value = file.StartsWith("attr-", StringComparison.Ordinal) ? doc.SelectSingleNode("//@x")! : doc.DocumentElement!;
            Assert.That(value.InnerText, Is.EqualTo(expected));
        }
    }
}
