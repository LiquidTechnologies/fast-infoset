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

namespace LiquidTechnologies.FastInfoset
{
    internal class FIReaderVocabulary
    {
        #region Member Variables

        private FIEncodingAlgorithmManager _encodingAlgorithmManager;
        private FIRestrictedAlphabetManager _restrictedAlphabetManager;

        private List<QualifiedName> _attributeNames;
        private List<string> _attributeValues;

        private List<QualifiedName> _elementNames;
        private List<string> _contentCharacterChunks;

        private List<string> _localNames;
        private List<string> _namespaceNames;
        private List<string> _prefixNames;

        private List<string> _otherNCNames;
        private List<string> _otherStrings;

        // encoding algorithms listed in the document's initial vocabulary, numbered from _documentAlgorithmStart [X.891 Section 7.2.20]
        private List<string>? _documentAlgorithmUris;
        private List<FIEncodingAlgorithm?>? _documentAlgorithms;
        private int _documentAlgorithmStart;

        #endregion

        #region Constructors
        /// <summary>The vocabulary of a document.</summary>
        internal FIReaderVocabulary(XmlNameTable nameTable)
        {
            _encodingAlgorithmManager = new FIEncodingAlgorithmManager();
            _restrictedAlphabetManager = new FIRestrictedAlphabetManager();

            Init();
            UseNameTable(nameTable);
        }

        internal FIReaderVocabulary(FIEncodingAlgorithmManager encodingAlgorithmManager, FIRestrictedAlphabetManager restrictedAlphabetManager)
        {
            // external vocabulary constructor
            _encodingAlgorithmManager = encodingAlgorithmManager;
            _restrictedAlphabetManager = restrictedAlphabetManager;

            Init();
        }

        /// <summary>The vocabulary of a document that uses an external vocabulary, which is copied.</summary>
        internal FIReaderVocabulary(FIReaderVocabulary vocab, XmlNameTable nameTable)
        {
            _encodingAlgorithmManager = vocab._encodingAlgorithmManager;
            // a document can add its own alphabets, which must not change the vocabulary we are copying
            _restrictedAlphabetManager = new FIRestrictedAlphabetManager(vocab._restrictedAlphabetManager);

            _attributeNames = new List<QualifiedName>(vocab._attributeNames);
            _attributeValues = new List<string>(vocab._attributeValues);
            _elementNames = new List<QualifiedName>(vocab._elementNames);
            _contentCharacterChunks = new List<string>(vocab._contentCharacterChunks);
            _localNames = new List<string>(vocab._localNames);
            _namespaceNames = new List<string>(vocab._namespaceNames);
            _prefixNames = new List<string>(vocab._prefixNames);
            _otherNCNames = new List<string>(vocab._otherNCNames);
            _otherStrings = new List<string>(vocab._otherStrings);

            UseNameTable(nameTable);
        }

        /// <summary>
        /// Replaces the names with the ones in the reader's name table. An XmlReader's names must come from it, as
        /// callers (such as XmlSerializer) compare them by reference. The parser adds the document's own names to it.
        /// </summary>
        private void UseNameTable(XmlNameTable nameTable)
        {
            UseNameTable(_prefixNames, nameTable);
            UseNameTable(_namespaceNames, nameTable);
            UseNameTable(_localNames, nameTable);
            UseNameTable(_otherNCNames, nameTable);
            UseNameTable(_elementNames, nameTable);
            UseNameTable(_attributeNames, nameTable);
        }

        private static void UseNameTable(List<string> names, XmlNameTable nameTable)
        {
            for (int i = 0; i < names.Count; i++)
                names[i] = nameTable.Add(names[i]);
        }

        private static void UseNameTable(List<QualifiedName> names, XmlNameTable nameTable)
        {
            for (int i = 0; i < names.Count; i++)
            {
                QualifiedName qname = names[i];
                qname.Init(nameTable.Add(qname.prefix ?? string.Empty), nameTable.Add(qname.ns ?? string.Empty), nameTable.Add(qname.localName));
                names[i] = qname;
            }
        }

        [System.Diagnostics.CodeAnalysis.MemberNotNull("_attributeNames")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_attributeValues")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_elementNames")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_contentCharacterChunks")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_localNames")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_namespaceNames")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_prefixNames")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_otherNCNames")]
        [System.Diagnostics.CodeAnalysis.MemberNotNull("_otherStrings")]
        private void Init()
        {
            _attributeNames = new List<QualifiedName>();
            _attributeValues = new List<string>();
            _elementNames = new List<QualifiedName>();
            _contentCharacterChunks = new List<string>();
            _localNames = new List<string>();
            _namespaceNames = new List<string>();
            _prefixNames = new List<string>();
            _otherNCNames = new List<string>();
            _otherStrings = new List<string>();

            // add default prefix and namespace
            _prefixNames.Add(FIConsts.FI_DEFAULT_PREFIX);
            _namespaceNames.Add(FIConsts.FI_DEFAULT_NAMESPACE);
        }
        #endregion

        #region Internal Interface

        #region Add Methods
        internal void AddRestrictedAlphabet(string alphabetChars)
        {
            _restrictedAlphabetManager.Add(new FIRestrictedAlphabet(alphabetChars));
        }

        // An encoding algorithm in the document's initial vocabulary gets the next table index: 32, or one more than the
        // highest one in the external vocabulary [X.891 Section 7.2.20]. Its implementation comes from the external
        // vocabulary. If there isn't one, the document can still be read unless a string uses that algorithm.
        internal void AddEncodingAlgorithm(string uri)
        {
            if (_documentAlgorithmUris == null || _documentAlgorithms == null)
            {
                _documentAlgorithmUris = new List<string>();
                _documentAlgorithms = new List<FIEncodingAlgorithm?>();
                _documentAlgorithmStart = _encodingAlgorithmManager.NextTableIndex;
            }

            if (_documentAlgorithmStart + _documentAlgorithms.Count > FIEncodingAlgorithmManager.EXTENDED_ENCODING_ALGORITHM_MAX)
                throw new LtFastInfosetException("Too many encoding algorithms. The encoding algorithm table is full.");

            _documentAlgorithmUris.Add(uri);
            _documentAlgorithms.Add(_encodingAlgorithmManager.TryEncoding(uri));
        }

        internal void AddAttribute(string? prefix, string? ns, string localName)
        {
            QualifiedName qname = new QualifiedName();
            qname.Init(prefix, ns, localName);
            AddAttribute(qname);
        }

        internal void AddElement(string? prefix, string? ns, string localName)
        {
            QualifiedName qname = new QualifiedName();
            qname.Init(prefix, ns, localName);
            AddElement(qname);
        }

        internal void AddAttribute(QualifiedName qname)
        {
            // a full name table isn't an error, the name just isn't added [X.891 Section 7.16.8.2 b)]
            if (_attributeNames.Count == FIConsts.TWO_POWER_TWENTY)
                return;

            _attributeNames.Add(qname);
        }

        internal void AddElement(QualifiedName qname)
        {
            // a full name table isn't an error, the name just isn't added [X.891 Section 7.16.8.2 b)]
            if (_elementNames.Count == FIConsts.TWO_POWER_TWENTY)
                return;

            _elementNames.Add(qname);
        }

        internal int AddAttributeValue(string value)
        {
            if (_attributeValues.Count == FIConsts.TWO_POWER_TWENTY)
                throw new LtFastInfosetException("Too many items in index.");

            _attributeValues.Add(value);
            return _attributeValues.Count;
        }

        internal int AddContentCharacterChunk(string value)
        {
            if (_contentCharacterChunks.Count == FIConsts.TWO_POWER_TWENTY)
                throw new LtFastInfosetException("Too many items in index.");

            _contentCharacterChunks.Add(value);
            return _contentCharacterChunks.Count;
        }

        internal int AddPrefixName(string prefix)
        {
            // an identifying string isn't added to a full table, which isn't an error, so it has no index (0) [X.891 Section 7.13.8 b)]
            if (_prefixNames.Count == FIConsts.TWO_POWER_TWENTY)
                return 0;

            _prefixNames.Add(prefix);
            return _prefixNames.Count;
        }

        internal int AddNamespaceName(string ns)
        {
            // an identifying string isn't added to a full table, which isn't an error, so it has no index (0) [X.891 Section 7.13.8 b)]
            if (_namespaceNames.Count == FIConsts.TWO_POWER_TWENTY)
                return 0;

            _namespaceNames.Add(ns);
            return _namespaceNames.Count;
        }

        internal int AddLocalName(string localName)
        {
            // an identifying string isn't added to a full table, which isn't an error, so it has no index (0) [X.891 Section 7.13.8 b)]
            if (_localNames.Count == FIConsts.TWO_POWER_TWENTY)
                return 0;

            _localNames.Add(localName);
            return _localNames.Count;
        }

        internal void AddPrefixNameIfMissing(string prefix)
        {
            if (!_prefixNames.Contains(prefix))
                AddPrefixName(prefix);
        }

        internal void AddNamespaceNameIfMissing(string ns)
        {
            if (!_namespaceNames.Contains(ns))
                AddNamespaceName(ns);
        }

        internal void AddLocalNameIfMissing(string localName)
        {
            if (!_localNames.Contains(localName))
                AddLocalName(localName);
        }

        internal int AddOtherNCName(string otherNCName)
        {
            // an identifying string isn't added to a full table, which isn't an error, so it has no index (0) [X.891 Section 7.13.8 b)]
            if (_otherNCNames.Count == FIConsts.TWO_POWER_TWENTY)
                return 0;

            _otherNCNames.Add(otherNCName);
            return _otherNCNames.Count;
        }

        internal int AddOtherString(string otherString)
        {
            if (_otherStrings.Count == FIConsts.TWO_POWER_TWENTY)
                throw new LtFastInfosetException("Too many items in index.");

            _otherStrings.Add(otherString);
            return _otherStrings.Count;
        }
        #endregion

        #region Lookup Value Methods
        internal FIRestrictedAlphabet RestrictedAlphabet(int fiTableIndex)
        {
            return _restrictedAlphabetManager.Alphabet(fiTableIndex);
        }

        internal FIEncoding EncodingAlgorithm(int fiTableIndex)
        {
            if ((_documentAlgorithms != null) && (_documentAlgorithmUris != null)
                && (fiTableIndex >= _documentAlgorithmStart) && (fiTableIndex < _documentAlgorithmStart + _documentAlgorithms.Count))
            {
                FIEncodingAlgorithm? algorithm = _documentAlgorithms[fiTableIndex - _documentAlgorithmStart];
                if (algorithm == null)
                    throw new LtFastInfosetException($"No encoding algorithm exists for URI '{_documentAlgorithmUris[fiTableIndex - _documentAlgorithmStart]}'");
                return algorithm;
            }

            return _encodingAlgorithmManager.Encoding(fiTableIndex);
        }

        internal QualifiedName AttributeName(int index)
        {
            if ((index < 0) || (index >= _attributeNames.Count))
                throw new LtFastInfosetException("Attribute Name index out of bounds.");

            return _attributeNames[index];
        }

        internal QualifiedName ElementName(int index)
        {
            if ((index < 0) || (index >= _elementNames.Count))
                throw new LtFastInfosetException("Element Name index out of bounds.");

            return _elementNames[index];
        }

        internal string AttributeValue(int index)
        {
            if ((index < 0) || (index >= _attributeValues.Count))
                throw new LtFastInfosetException("Attribute Value index out of bounds.");

            return _attributeValues[index];
        }

        internal string CharacterChunk(int index)
        {
            if ((index < 0) || (index >= _contentCharacterChunks.Count))
                throw new LtFastInfosetException("Character Chunk index out of bounds.");

            return _contentCharacterChunks[index];
        }

        internal string PrefixName(int index)
        {
            if ((index < 0) || (index >= _prefixNames.Count))
                throw new LtFastInfosetException("Prefix index out of bounds.");

            return _prefixNames[index];
        }

        internal string NamespaceName(int index)
        {
            if ((index < 0) || (index >= _namespaceNames.Count))
                throw new LtFastInfosetException("Namespace index out of bounds.");

            return _namespaceNames[index];
        }

        internal string LocalName(int index)
        {
            if ((index < 0) || (index >= _localNames.Count))
                throw new LtFastInfosetException("Local Name index out of bounds.");

            return _localNames[index];
        }

        internal string OtherNCName(int index)
        {
            if ((index < 0) || (index >= _otherNCNames.Count))
                throw new LtFastInfosetException("Other NC Name index out of bounds.");

            return _otherNCNames[index];
        }

        internal string OtherString(int index)
        {
            if ((index < 0) || (index >= _otherStrings.Count))
                throw new LtFastInfosetException("Other String index out of bounds.");

            return _otherStrings[index];
        }
        #endregion

        #endregion
    }
}
