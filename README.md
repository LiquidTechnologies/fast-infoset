# Liquid Fast Infoset - XML Compression Library

Liquid Fast Infoset .Net is a C# class library that allows you to add XML Compression support to your .Net project.
Fast Infoset is a ITU-T (X.891) and ISO (IEC 24824-1) standard for producing small binary XML documents that are fast to parse.

This implementation supports
- .Net Framework 4.6.2+
- .Net 8.0+
- .Net Standard 2.0

Nuget is available here:
https://www.nuget.org/packages/LiquidTechnologies.FastInfoset/

## Standard and interoperability

Implements ITU-T Rec. X.891 | ISO/IEC 24824-1 (Fast Infoset). Tested against the examples in the standard, and for
interoperability with the [Eclipse Java implementation](https://github.com/eclipse-ee4j/jaxb-fi), FastInfoset 2.1.2.

Not supported:
- Document type declarations: the writer throws an exception, and the reader skips them.
- Writing unexpanded entity references, and the XML version and standalone values of the XML declaration.
- Writing an initial vocabulary inside a document. External vocabularies can be read and written.

Dual Commercial and Open Source License
---------------------------------------
Liquid Fast Infoset is copyright © 2001-2026 Liquid Technologies Limited. All rights reserved.

It was written as a commercial product by Liquid Technologies Limited, and is dual licensed. You may use it under either:
- the GNU Affero General Public License v3 (AGPL-3.0), which requires software that uses it to be released as open source under the same licence (see [LICENSE](https://github.com/LiquidTechnologies/fast-infoset/blob/master/LICENSE)), or
- a commercial licence from Liquid Technologies Limited, for closed-source products and services.

See [LICENSING.md](https://github.com/LiquidTechnologies/fast-infoset/blob/master/LICENSING.md) for details.

For product and commercial licensing details please contact us:
https://www.liquid-technologies.com

## About Liquid Technologies

fast-infoset is maintained by [Liquid Technologies](https://www.liquid-technologies.com/), which
makes tools for developers working with XML, JSON, data integration and web services:

- [Liquid Studio](https://www.liquid-technologies.com/xml-studio): editors for XML, XML Schema, JSON
  and JSON Schema, XSLT and XQuery debuggers, and web API and web service tools.
- [Liquid Data Mapper](https://www.liquid-technologies.com/data-mapper): graphical data
  transformation between XML, JSON, Excel, databases and web services.
- [Liquid XML Objects](https://www.liquid-technologies.com/xml-objects): generates C# and Visual
  Basic .NET classes from an XML Schema.
- [Liquid XML Data Binder](https://www.liquid-technologies.com/xml-data-binder): generates C++, Java
  and VB6 classes from an XML Schema.

See [About us](https://www.liquid-technologies.com/about-us) for more about the company, or
[contact us](https://www.liquid-technologies.com/contact-us) with questions about the products.
