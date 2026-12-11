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

namespace LiquidTechnologies.FastInfoset
{
    internal class FIEncodingAlgorithmManager
    {
        #region Member Variables

        private const byte ENCODING_ALGORITHM_COUNT = 10;
        private const byte EXTENDED_ENCODING_ALGORITHM_START = 32;
        private const int EXTENDED_ENCODING_ALGORITHM_MAX = 256;

        private InternalEncodingAlgorithm? _internalEncodingAlgorithm = null;
        private Dictionary<string, FIEncodingAlgorithm>? _uriToEncodingMap = null;

        #endregion

        #region Constructors
        internal FIEncodingAlgorithmManager()
        {
            _internalEncodingAlgorithm = null;
            _uriToEncodingMap = null;
        }
        #endregion

        internal void Add(FIEncodingAlgorithm encoding)
        {
            string uri = encoding.URI.ToString();

            if (_uriToEncodingMap == null)
                _uriToEncodingMap = new Dictionary<string, FIEncodingAlgorithm>();
            else
                if (_uriToEncodingMap.ContainsKey(uri))
                throw new LtFastInfosetException($"An encoding algorithm already exists for URI '{uri}'");

            // user algorithms are numbered consecutively from 32 [X.891 Section 8.3]
            int tableIndex = EXTENDED_ENCODING_ALGORITHM_START + _uriToEncodingMap.Count;
            if (tableIndex >= EXTENDED_ENCODING_ALGORITHM_MAX)
                throw new LtFastInfosetException("Too many encoding algorithms. The encoding algorithm table is full.");

            encoding.TableIndex = tableIndex;
            _uriToEncodingMap.Add(uri, encoding);
        }

        internal FIEncodingAlgorithm Encoding(string uri)
        {
            if (_uriToEncodingMap != null)
            {
                FIEncodingAlgorithm? encoding = null;
                if (_uriToEncodingMap.TryGetValue(uri, out encoding))
                    return encoding;
            }

            throw new LtFastInfosetException($"No encoding algorithm exists for URI '{uri}'");
        }

        internal FIEncoding Encoding(int fiTableIndex)
        {
            FIEncoding? encoding = null;

            if (fiTableIndex > 0)
            {
                if (fiTableIndex < EXTENDED_ENCODING_ALGORITHM_START)
                {
                    if (fiTableIndex <= ENCODING_ALGORITHM_COUNT)
                    {
                        if (_internalEncodingAlgorithm == null)
                            _internalEncodingAlgorithm = new InternalEncodingAlgorithm();

                        _internalEncodingAlgorithm.Encoding = (InternalEncodingAlgorithm.EncodingType)fiTableIndex;
                        encoding = _internalEncodingAlgorithm;
                    }
                }
                else if ((_uriToEncodingMap != null) && (fiTableIndex < EXTENDED_ENCODING_ALGORITHM_MAX))
                {
                    foreach (FIEncodingAlgorithm algorithm in _uriToEncodingMap.Values)
                    {
                        if (algorithm.TableIndex == fiTableIndex)
                        {
                            encoding = algorithm;
                            break;
                        }
                    }
                }
            }

            if (encoding == null)
                throw new ArgumentOutOfRangeException("fiTableIndex");

            return encoding;
        }
    }
}
