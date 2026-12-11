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
    /// Invalid writer calls and invalid input must throw, not produce bad output.
    /// </summary>
    [TestFixture]
    public class ErrorTests
    {
        [Test]
        public void StartElementBeforeStartDocumentStartsTheDocument()
        {
            // FIWriter calls WriteStartDocument itself if the caller didn't
            MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream);
            writer.WriteStartElement("root");
            writer.WriteEndElement();
            writer.WriteEndDocument();
            writer.Close();

            Assert.That(FITestHelper.Decode(stream.ToArray()).DocumentElement!.Name, Is.EqualTo("root"));
        }

        [Test]
        public void WriteAfterEndDocumentThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            writer.WriteStartElement("root");
            writer.WriteEndElement();
            writer.WriteEndDocument();
            Assert.Throws<InvalidOperationException>(() => writer.WriteComment("late"));
        }

        [Test]
        public void EndElementWithoutStartElementThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            Assert.Throws<InvalidOperationException>(() => writer.WriteEndElement());
        }

        [Test]
        public void SecondStartDocumentThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            Assert.Throws<InvalidOperationException>(() => writer.WriteStartDocument());
        }

        [Test]
        public void TextInPrologThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            Assert.Throws<InvalidOperationException>(() => writer.WriteString("text"));
        }

        [Test]
        public void SecondRootElementThrows()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            writer.WriteStartElement("root");
            writer.WriteEndElement();
            Assert.Throws<InvalidOperationException>(() => writer.WriteStartElement("second"));
        }

        [Test]
        public void WriterIsUnusableAfterAnError()
        {
            FIWriter writer = new FIWriter(new MemoryStream());
            writer.WriteStartDocument();
            Assert.Throws<InvalidOperationException>(() => writer.WriteEndElement());

            Assert.That(writer.WriteState, Is.EqualTo(WriteState.Error));
            Assert.Throws<InvalidOperationException>(() => writer.WriteStartElement("root"));
        }

        [Test]
        public void ReadingPlainXmlThrows()
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes("<root>not fast infoset</root>");
            Assert.Throws(Is.InstanceOf<Exception>(), () => FITestHelper.Decode(xml));
        }

        [Test]
        public void ReadingTruncatedDocumentThrows()
        {
            byte[] data = FITestHelper.Encode(FITestHelper.LoadXml("<root><child>some text here</child></root>"));
            byte[] truncated = data.Take(data.Length / 2).ToArray();

            Assert.Throws(Is.InstanceOf<Exception>(), () => FITestHelper.Decode(truncated));
        }

        [Test]
        public void ReadingEmptyStreamThrows()
        {
            Assert.Throws(Is.InstanceOf<Exception>(), () => FITestHelper.Decode(Array.Empty<byte>()));
        }
    }
}
