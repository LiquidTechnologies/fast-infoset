# Test data from other sources

These files check the library against documents that it didn't write. `InteroperabilityTests.cs` reads them.

| Folder | Contents |
|---|---|
| `annexd` | The two example documents of ITU-T X.891 Annex D, the XML they represent (D.3.2) and the external vocabulary (Table 3). |
| `java` | XML files, and each one written by the Java implementation, FastInfoset 2.1.2, in UTF-8 (`.sax.fi`) and UTF-16 (`.utf16.fi`). |
| `java-typed` | Documents written by the Java implementation with the built-in encoding algorithms and restricted alphabets. |

`annexd/*.finf` are from the [Eclipse Java implementation](https://github.com/eclipse-ee4j/jaxb-fi)
(`fastinfoset/src/test/resources/X.finf`), Copyright (c) Oracle and/or its affiliates, and are licensed under the
[Apache License 2.0](https://github.com/eclipse-ee4j/jaxb-fi/blob/master/LICENSE).
They are used only by the tests, and are not part of the NuGet package.
