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

namespace LiquidTechnologies.FastInfoset.NUnit
{
    /// <summary>
    /// Helpers that encode XML to Fast Infoset bytes and decode it back again.
    /// </summary>
    internal static class FITestHelper
    {
        public static XmlDocument LoadXml(string xml)
        {
            XmlDocument doc = new XmlDocument { PreserveWhitespace = true };
            doc.LoadXml(xml);
            return doc;
        }

        /// <summary>Encodes the document element (and any comments/PIs around it) of <paramref name="doc"/>.</summary>
        public static byte[] Encode(XmlDocument doc, FIVocabulary? vocabulary = null)
        {
            return Write(writer =>
            {
                foreach (XmlNode node in doc.ChildNodes)
                {
                    // the declaration and doctype are not part of the infoset we compare
                    if (node.NodeType == XmlNodeType.XmlDeclaration || node.NodeType == XmlNodeType.DocumentType)
                        continue;
                    node.WriteTo(writer);
                }
            }, vocabulary);
        }

        /// <summary>Runs <paramref name="body"/> between WriteStartDocument and WriteEndDocument on a new FIWriter.</summary>
        public static byte[] Write(Action<FIWriter> body, FIVocabulary? vocabulary = null)
        {
            using MemoryStream stream = new MemoryStream();
            FIWriter writer = new FIWriter(stream, vocabulary);
            writer.WriteStartDocument();
            body(writer);
            writer.WriteEndDocument();
            writer.Flush();
            byte[] result = stream.ToArray();
            writer.Close();
            return result;
        }

        public static XmlDocument Decode(byte[] data, FIVocabularyManager? vocabularyManager = null)
        {
            XmlDocument doc = new XmlDocument { PreserveWhitespace = true };
            using FIReader reader = new FIReader(new MemoryStream(data), vocabularyManager, null);
            doc.Load(reader);
            return doc;
        }

        public static XmlDocument RoundTrip(XmlDocument doc, FIVocabulary? vocabulary = null, FIVocabularyManager? vocabularyManager = null)
        {
            return Decode(Encode(doc, vocabulary), vocabularyManager);
        }

        /// <summary>
        /// OuterXml with every empty element written as &lt;a&gt;&lt;/a&gt;: the infoset (and so Fast Infoset)
        /// doesn't distinguish &lt;a/&gt; from &lt;a&gt;&lt;/a&gt;.
        /// </summary>
        public static string Normalize(XmlDocument doc)
        {
            XmlDocument copy = (XmlDocument)doc.CloneNode(true);
            foreach (XmlElement e in copy.SelectNodes("//*")!)
                e.IsEmpty = false;
            return copy.OuterXml;
        }

        /// <summary>
        /// <see cref="Normalize"/>, with the namespace declarations first and the attributes of each element sorted, as
        /// their order has no meaning.
        /// </summary>
        public static string NormalizeOrder(XmlDocument doc)
        {
            XmlDocument copy = (XmlDocument)doc.CloneNode(true);
            foreach (XmlElement e in copy.SelectNodes("//*")!)
            {
                List<XmlAttribute> attributes = e.Attributes.Cast<XmlAttribute>()
                    .OrderBy(a => a.NamespaceURI == "http://www.w3.org/2000/xmlns/" ? 0 : 1).ThenBy(a => a.Name, StringComparer.Ordinal).ToList();
                e.Attributes.RemoveAll();
                foreach (XmlAttribute attribute in attributes)
                    e.Attributes.Append(attribute);
            }
            return Normalize(copy);
        }

        public static string ToHex(byte[] data, int count)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < Math.Min(count, data.Length); i++)
                sb.Append(data[i].ToString("X2"));
            return sb.ToString();
        }
    }
}
