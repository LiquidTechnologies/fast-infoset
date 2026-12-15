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

using System.Diagnostics;
using System.Globalization;

namespace LiquidTechnologies.FastInfoset
{
    class InternalFIWriter
    {
        #region Member Variables

        private FIEncoder? _encoder = null;
        private NamespaceManager _namespaceManager;
        private FIEncoder.FIElement _element;
        private bool _hasElement;
        private FIEncoder.FIAttribute _attribute;
        private bool _hasAttribute;
        private byte[]? _pendingBase64 = null; // base64 content not written yet, as the next call may continue it
        private bool _isElementNamespaceUnspecified;
        private string _prefixForXmlNs = string.Empty;
        private bool _isNamespaceAttribute;

        #endregion

        #region Constructors
        internal InternalFIWriter(Stream output, FIWriterVocabulary? vocabulary)
        {
            _encoder = new FIEncoder(output, vocabulary);
            _namespaceManager = new NamespaceManager();
            _element = new FIEncoder.FIElement();
            _hasElement = false;
            _hasAttribute = false;
        }
        #endregion

        #region Internal FI Methods
        internal FIWriterVocabulary Vocabulary
        {
            get
            {
                ThrowIfNoEncoder();
                return _encoder.Vocabulary;
            }
        }

        internal void Close()
        {
            if (_encoder != null)
                _encoder.Close();

            _encoder = null;
        }

        internal void Flush()
        {
            ThrowIfNoEncoder();

            _encoder.Flush();
        }

        internal string? LookupPrefix(string ns)
        {
            if (string.IsNullOrEmpty(ns))
                throw new LtFastInfosetException("Invalid Namespace");

            string? prefix = _namespaceManager.FindPrefix(ns);

            if ((prefix == null) && (ns == _namespaceManager.LookupNamespace(string.Empty)))
                prefix = string.Empty;

            return prefix;
        }

        #region Write Document Methods
        internal void WriteStartDocument(FIWriter.FInfoDecl decl)
        {
            ThrowIfNoEncoder();

            _encoder.WriteDeclaraion(decl);
            WriteStartDocument();
        }

        internal void WriteStartDocument()
        {
            ThrowIfNoEncoder();

            _encoder.WriteHeader();
        }

        internal void WriteEndDocument()
        {
            ThrowIfNoEncoder();

            _encoder.WriteEndDocument();
        }
        #endregion

        #region Write Element Methods
        internal void WriteStartElement(string? prefix, string localName, string? ns)
        {
            FlushElement();

            _namespaceManager.PushScope();

            if ((ns == null) && !string.IsNullOrEmpty(prefix))
                ns = _namespaceManager.LookupNamespace(prefix!) ?? throw new LtFastInfosetException($"Undefined Namespace for Prefix '{prefix}'");

            // with no prefix or namespace, the element is in the default namespace when its start tag is complete
            // (see FlushElement), as it may have an xmlns attribute
            _isElementNamespaceUnspecified = (ns == null);

            if (ns == null)
                prefix = null;
            else if ((ns == FIConsts.FI_DEFAULT_NAMESPACE) || (prefix == FIConsts.FI_DEFAULT_PREFIX))
            {
                ThrowIfNotXmlNamespace(ns);
                prefix = FIConsts.FI_DEFAULT_PREFIX;
            }
            else
            {
                if (ns.Length == 0)
                    prefix = string.Empty; // a name can't have a prefix without a namespace [X.891 Section 7.16.6]
                else if (prefix == null)
                    prefix = (_namespaceManager.LookupNamespace(string.Empty) == ns) ? string.Empty : (_namespaceManager.FindPrefix(ns) ?? string.Empty);

                _namespaceManager.UseNamespace(prefix, ns);
            }

            _element.Init(prefix, ns, localName);
            _hasElement = true;
        }

        internal void WriteEndElement()
        {
            FlushElement();

            _encoder.WriteEndElement();
            _namespaceManager.PopScope();
        }
        #endregion

        #region Write Attribute Methods
        internal void WriteStartAttribute(string? prefix, string localName, string? ns)
        {
            Debug.Assert(_element != null);

            _prefixForXmlNs = string.Empty;
            _isNamespaceAttribute = false;

            if ((prefix != null) && (prefix.Length == 0))
                prefix = null;

            if (((ns == FIConsts.FI_XML_NAMESPACE) && (prefix == null)) && (localName != FIConsts.FI_XML_NAMESPACE_NAME))
                prefix = FIConsts.FI_XML_NAMESPACE_NAME;

            if ((prefix == FIConsts.FI_DEFAULT_PREFIX) || (ns == FIConsts.FI_DEFAULT_NAMESPACE))
            {
                // the xml prefix is built in, so it doesn't need a declaration
                if (!string.IsNullOrEmpty(ns))
                    ThrowIfNotXmlNamespace(ns!);

                prefix = FIConsts.FI_DEFAULT_PREFIX;
                ns = FIConsts.FI_DEFAULT_NAMESPACE;
            }
            else if (prefix == FIConsts.FI_XML_NAMESPACE_NAME)
            {
                if ((FIConsts.FI_XML_NAMESPACE != ns) && (ns != null))
                    throw new LtFastInfosetException("Reserved Namespace: " + FIConsts.FI_XML_NAMESPACE);

                if ((localName == null) || (localName.Length == 0))
                {
                    localName = prefix;
                    prefix = null;
                }
                else if (localName != FIConsts.FI_XML_NAMESPACE_NAME)
                    _prefixForXmlNs = localName;

                _isNamespaceAttribute = true;
            }
            else if ((prefix == null) && (localName == FIConsts.FI_XML_NAMESPACE_NAME))
            {
                if ((FIConsts.FI_XML_NAMESPACE != ns) && (ns != null))
                    throw new LtFastInfosetException("Reserved Namespace: " + FIConsts.FI_XML_NAMESPACE);

                _isNamespaceAttribute = true;
            }
            else if (ns == null)
            {
                if (prefix != null)
                {
                    ns = _namespaceManager.LookupNamespace(prefix);
                    if (ns == null)
                        throw new LtFastInfosetException("Namespace required for Prefix: " + prefix);

                    _namespaceManager.UseNamespace(prefix, ns);
                }
            }
            else if (ns.Length == 0)
                prefix = null;
            else
            {
                // use another prefix if this element already uses the given one for another namespace
                if ((prefix != null) && !_namespaceManager.CanUseNamespace(prefix, ns))
                    prefix = null;

                // an attribute needs a prefix, as the default namespace doesn't apply to attributes
                if (prefix == null)
                    prefix = _namespaceManager.FindPrefix(ns) ?? _namespaceManager.GeneratePrefix();

                _namespaceManager.UseNamespace(prefix, ns);
            }

            _attribute.Init(prefix, ns, localName);
            _hasAttribute = true;
        }

        internal void WriteEndAttribute()
        {
            Debug.Assert(_element != null);

            if (_isNamespaceAttribute)
            {
                // an xmlns attribute with no content is xmlns=""
                string ns = (_attribute.data as string) ?? string.Empty;

                if (_namespaceManager.DeclareNamespace(_prefixForXmlNs, ns))
                    AddNamespaceDeclaration(_prefixForXmlNs, ns);
            }
            else
                _element.AddAttribute(_attribute);

            _hasAttribute = false;
        }
        #endregion

        #region Write Content Methods
        internal void WriteContent(string text)
        {
            Debug.Assert(text != null);

            if (_hasAttribute)
                AppendToAttribute(null, text);
            else if (text.Length > 0)
            {
                // empty text isn't written: a character chunk can't be empty [X.891 Section 7.7.4]
                FlushElement();
                _encoder.WriteCharacterChunk(text);
            }
        }

        internal void WriteCData(string text)
        {
            // the "cdata" encoding algorithm is only for CDATA sections [X.891 Section 10.11.3], which an attribute can't have
            if (_hasAttribute)
                WriteContent(text);
            else
                WriteEncodedData(InternalEncodingAlgorithm.BuiltIn(InternalEncodingAlgorithm.EncodingType.CDataEncoding), text);
        }

        /// <summary>
        /// Writes base64 data. As with any XmlWriter, consecutive calls write one value, so "AQI=" and not "AQ==Ag==".
        /// </summary>
        internal void WriteBase64(byte[] data)
        {
            FIEncoding base64 = InternalEncodingAlgorithm.BuiltIn(InternalEncodingAlgorithm.EncodingType.Base64Encoding);

            if (_hasAttribute)
            {
                WriteEncodedData(base64, data);
            }
            else if (data.Length > 0)
            {
                byte[]? pending = _pendingBase64;
                _pendingBase64 = null;
                FlushElement();

                if (pending != null)
                {
                    // only whole groups of 3 octets can be a chunk on their own; the rest goes with the new data
                    int count = pending.Length - (pending.Length % 3);
                    if (count > 0)
                        _encoder.WriteCharacterChunk(base64, SubArray(pending, 0, count));

                    data = Concat(SubArray(pending, count, pending.Length - count), data);
                }

                _pendingBase64 = data;
            }
        }

        internal void WriteEncodedData(FIEncoding encoding, object data)
        {
            // empty data (an empty CDATA section or base64 value) can't be encoded, as the octets can't be empty [X.891 Section C.19]
            bool isEmpty = (data is string s && s.Length == 0) || (data is byte[] bytes && bytes.Length == 0);

            // data assumed to be of correct type for chosen encoding
            if (_hasAttribute)
            {
                if (_isNamespaceAttribute)
                    throw new LtFastInfosetException("Namespace Attribute value cannot be encoded");

                if (isEmpty)
                    AppendToAttribute(null, string.Empty);
                else
                    AppendToAttribute(encoding, data);
            }
            else if (!isEmpty)
            {
                FlushElement();
                _encoder.WriteCharacterChunk(encoding, data);
            }
        }

        internal void WriteComment(string text)
        {
            FlushElement();
            _encoder.WriteComment(text);
        }

        internal void WriteDocumentTypeDeclaration(string name, string pubid, string sysid, string subset)
        {
            FlushElement();
            _encoder.WriteDocumentTypeDeclaration(name, pubid, sysid, subset);
        }

        internal void WriteProcessingInstruction(string name, string text)
        {
            FlushElement();
            _encoder.WriteProcessingInstruction(name, text);
        }
        #endregion

        #endregion

        #region Private Methods
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_encoder")]
        private void FlushElement()
        {
            ThrowIfNoEncoder();

            if (_hasElement)
            {
                if (_isElementNamespaceUnspecified)
                    _element.SetNamespace(_namespaceManager.LookupNamespace(string.Empty));

                // declare the namespaces that the element and its attributes use, and the caller didn't declare: a name's
                // namespace must be consistent with the namespace attributes [X.891 Section 11.3 c) and d)]
                foreach (KeyValuePair<string, string> declaration in _namespaceManager.DeclareUsedNamespaces())
                    AddNamespaceDeclaration(declaration.Key, declaration.Value);

                _encoder.WriteElement(_element);
                _hasElement = false;
            }

            if (_pendingBase64 != null)
            {
                byte[] data = _pendingBase64;
                _pendingBase64 = null;
                _encoder.WriteCharacterChunk(InternalEncodingAlgorithm.BuiltIn(InternalEncodingAlgorithm.EncodingType.Base64Encoding), data);
            }
        }

        /// <summary>
        /// Adds to the value of the current attribute, which is written with its element. The encoding is null for text.
        /// </summary>
        private void AppendToAttribute(FIEncoding? encoding, object data)
        {
            bool isEmpty = (_attribute.data == null) || (_attribute.data is string value && value.Length == 0);

            if (isEmpty)
            {
                _attribute.encoding = encoding;
                _attribute.data = data;
            }
            else if (data is string text && text.Length == 0)
            {
                // nothing to add
            }
            else if ((_attribute.encoding == encoding) && (_attribute.data is string currentText) && (data is string newText))
            {
                // text, or text with the same restricted alphabet
                _attribute.data = currentText + newText;
            }
            else if ((_attribute.encoding == encoding) && (_attribute.data is byte[] currentBytes) && (data is byte[] newBytes)
                && (encoding == InternalEncodingAlgorithm.BuiltIn(InternalEncodingAlgorithm.EncodingType.Base64Encoding)))
            {
                _attribute.data = Concat(currentBytes, newBytes);
            }
            else
            {
                // an attribute value has one encoding, so a mixture is written as text
                _attribute.data = ToText(_attribute.encoding, _attribute.data!) + ToText(encoding, data);
                _attribute.encoding = null;
            }
        }

        private static string ToText(FIEncoding? encoding, object data)
        {
            return (encoding == null) ? (string)data : encoding.Decode(encoding.Encode(data));
        }

        private static byte[] SubArray(byte[] data, int start, int count)
        {
            byte[] result = new byte[count];
            Buffer.BlockCopy(data, start, result, 0, count);
            return result;
        }

        private static byte[] Concat(byte[] first, byte[] second)
        {
            byte[] result = new byte[first.Length + second.Length];
            Buffer.BlockCopy(first, 0, result, 0, first.Length);
            Buffer.BlockCopy(second, 0, result, first.Length, second.Length);
            return result;
        }

        private void AddNamespaceDeclaration(string prefix, string ns)
        {
            if (prefix.Length == 0)
                _element.DefaultNamespace = ns;
            else
            {
                FIEncoder.FIAttribute attribute = new FIEncoder.FIAttribute();
                attribute.Init(FIConsts.FI_XML_NAMESPACE_NAME, FIConsts.FI_XML_NAMESPACE, prefix);
                attribute.data = ns;
                _element.AddNamespaceAttribute(attribute);
            }
        }

        private static void ThrowIfNotXmlNamespace(string ns)
        {
            if (ns != FIConsts.FI_DEFAULT_NAMESPACE)
                throw new LtFastInfosetException($"The prefix '{FIConsts.FI_DEFAULT_PREFIX}' can only be used for the namespace '{FIConsts.FI_DEFAULT_NAMESPACE}'");
        }

        [System.Diagnostics.CodeAnalysis.MemberNotNull("_encoder")]
        private void ThrowIfNoEncoder()
        {
            if (_encoder == null)
                throw new LtFastInfosetException("Failed to parse FastInfoset. Writer has been closed.");
        }

        #endregion

        #region Inner Classes
        /// <summary>
        /// The namespaces in scope. Each element has a scope, with an entry for each prefix that it declares or uses.
        /// The default namespace has the prefix "".
        /// </summary>
        private class NamespaceManager
        {
            #region Member Variables

            private readonly List<NamespaceInfo> _namespaces = new List<NamespaceInfo>();
            private readonly List<ScopeInfo> _scopes = new List<ScopeInfo>();

            #endregion

            internal NamespaceManager()
            {
                // in scope for every document
                PushScope();
                _namespaces.Add(new NamespaceInfo(string.Empty, string.Empty, NamespaceState.Declared));
                _namespaces.Add(new NamespaceInfo(FIConsts.FI_DEFAULT_PREFIX, FIConsts.FI_DEFAULT_NAMESPACE, NamespaceState.Declared));
            }

            internal void PushScope()
            {
                _scopes.Add(new ScopeInfo(_namespaces.Count));
            }

            internal void PopScope()
            {
                int start = CurrentScope.start;
                _namespaces.RemoveRange(start, _namespaces.Count - start);
                _scopes.RemoveAt(_scopes.Count - 1);
            }

            /// <summary>Returns the namespace of the prefix, or null if it isn't declared.</summary>
            internal string? LookupNamespace(string prefix)
            {
                int index = IndexOf(prefix, 0);
                return (index == -1) ? null : _namespaces[index].ns;
            }

            /// <summary>Returns a prefix (not the default namespace) for the namespace, or null if there isn't one.</summary>
            internal string? FindPrefix(string ns)
            {
                for (int i = _namespaces.Count - 1; i >= 0; i--)
                {
                    // ignore a prefix that has another namespace in an inner scope
                    if ((_namespaces[i].ns == ns) && (_namespaces[i].prefix.Length != 0) && (IndexOf(_namespaces[i].prefix, 0) == i))
                        return _namespaces[i].prefix;
                }

                return null;
            }

            internal string GeneratePrefix()
            {
                string prefix;
                do
                {
                    int num = ++CurrentScope.prefixCount;
                    prefix = "d" + (_scopes.Count - 1).ToString("d", CultureInfo.InvariantCulture) + "p" + num.ToString("d", CultureInfo.InvariantCulture);
                }
                while (LookupNamespace(prefix) != null);

                return prefix;
            }

            /// <summary>Returns false if the current element already uses the prefix for another namespace.</summary>
            internal bool CanUseNamespace(string prefix, string ns)
            {
                int index = IndexOf(prefix, CurrentScope.start);
                return (index == -1) || (_namespaces[index].ns == ns);
            }

            /// <summary>The current element, or one of its attributes, uses the prefix for the namespace.</summary>
            internal void UseNamespace(string prefix, string ns)
            {
                ThrowIfInvalid(prefix, ns);

                if (IndexOf(prefix, CurrentScope.start) == -1)
                {
                    // there is an entry even if an outer element declares it, so that this element can't redefine it
                    NamespaceState state = (LookupNamespace(prefix) == ns) ? NamespaceState.Inherited : NamespaceState.Used;
                    _namespaces.Add(new NamespaceInfo(prefix, ns, state));
                }
            }

            /// <summary>
            /// The current element has a namespace attribute. Returns false if it is already declared on this element.
            /// </summary>
            internal bool DeclareNamespace(string prefix, string ns)
            {
                ThrowIfInvalid(prefix, ns);

                int index = IndexOf(prefix, CurrentScope.start);
                if (index == -1)
                {
                    _namespaces.Add(new NamespaceInfo(prefix, ns, NamespaceState.Declared));
                    return true;
                }

                if (_namespaces[index].state == NamespaceState.Declared)
                    return false;

                _namespaces[index].state = NamespaceState.Declared;
                return true;
            }

            /// <summary>Declares, and returns, the namespaces the current element uses that aren't declared.</summary>
            internal IEnumerable<KeyValuePair<string, string>> DeclareUsedNamespaces()
            {
                for (int i = CurrentScope.start; i < _namespaces.Count; i++)
                {
                    if (_namespaces[i].state == NamespaceState.Used)
                    {
                        _namespaces[i].state = NamespaceState.Declared;
                        yield return new KeyValuePair<string, string>(_namespaces[i].prefix, _namespaces[i].ns);
                    }
                }
            }

            private ScopeInfo CurrentScope
            {
                get { return _scopes[_scopes.Count - 1]; }
            }

            private int IndexOf(string prefix, int start)
            {
                for (int i = _namespaces.Count - 1; i >= start; i--)
                {
                    if (_namespaces[i].prefix == prefix)
                        return i;
                }

                return -1;
            }

            private void ThrowIfInvalid(string prefix, string ns)
            {
                if (FIConsts.FI_XML_NAMESPACE == ns)
                    throw new LtFastInfosetException("Reserved Namespace: " + FIConsts.FI_XML_NAMESPACE);

                if ((prefix.Length != 0) && (ns.Length == 0))
                    throw new LtFastInfosetException($"Namespace required for Prefix '{prefix}'");

                int index = IndexOf(prefix, CurrentScope.start);
                if ((index != -1) && (_namespaces[index].ns != ns))
                    throw new LtFastInfosetException($"The prefix '{prefix}' can't be redefined from '{_namespaces[index].ns}' to '{ns}' on the same element");
            }

            #region Inner Classes

            private enum NamespaceState
            {
                Inherited, // used, and declared by an outer element
                Used,      // used, and needs a declaration
                Declared,
            }

            private class NamespaceInfo
            {
                internal NamespaceInfo(string prefix, string ns, NamespaceState state)
                {
                    this.prefix = prefix;
                    this.ns = ns;
                    this.state = state;
                }

                internal readonly string prefix;
                internal readonly string ns;
                internal NamespaceState state;
            }

            private class ScopeInfo
            {
                internal ScopeInfo(int start)
                {
                    this.start = start;
                }

                internal readonly int start; // index of the scope's first namespace
                internal int prefixCount;
            }

            #endregion
        }
        #endregion
    }
}
