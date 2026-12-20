# Third-party notices

ql Calendar Widget is licensed under the MIT license (see `LICENSE`). It ships with or is built
on the following third-party components. All of them permit use, redistribution and commercial
use under their terms.

## Shipped with the application

| Component | Version | License | Project |
| --- | --- | --- | --- |
| Ical.Net | 5.2.4 | MIT | https://github.com/ical-org/ical.net |
| NodaTime (dependency of Ical.Net) | 3.2.2 | Apache-2.0 | https://nodatime.org |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | https://github.com/CommunityToolkit/dotnet |
| Velopack (installer and updates) | 1.2.161 | MIT | https://github.com/velopack/velopack |
| Microsoft.Extensions.Logging (and its dependencies) | 10.0 | MIT | https://github.com/dotnet/runtime |
| System.Security.Cryptography.ProtectedData | 10.0 | MIT | https://github.com/dotnet/runtime |
| .NET runtime (self-contained deployment) | 10.0 | MIT | https://github.com/dotnet/runtime |
| Windows App SDK / WinUI 3 (only the WinUI and Foundation component packages are shipped) | 2.7.2 | Microsoft Software License Terms (redistributable) | https://github.com/microsoft/WindowsAppSDK |
| Microsoft.Web.WebView2 (dependency of the Windows App SDK) | 1.0.3719.77 | BSD-3-Clause-style Microsoft license | https://aka.ms/webview2 |

**Note on the Windows App SDK:** its source repository is MIT licensed, but the NuGet binaries
come with the *Microsoft Software License Terms – Microsoft Windows App SDK*. These terms
explicitly allow redistributing the files that are placed next to the application
(self-contained deployment), also commercially. They require that the application adds
significant primary functionality, that end users are bound by terms at least as protective as
Microsoft's, and that Microsoft's notices are kept. The full text ships in the package
(`license.txt` in the NuGet package).

## Used only for development (not shipped)

| Component | License | Project |
| --- | --- | --- |
| xUnit.net v3 | Apache-2.0 | https://xunit.net |
| Microsoft.Windows.SDK.BuildTools | Microsoft Software License Terms | https://aka.ms/WinSDK |

## Artwork and fonts

- The app icon and logo are original works of qrionic labs, generated from code in
  `tools/generate-icon.cs`, and fall under this project's MIT license.
- The qrionic labs logo (`assets/qrioniclabs-logo*.svg`, shown on the *About* page) is an
  original work of qrionic labs. The MIT license lets you use the file as part of this software;
  it does not grant rights to use the name or the logo for other products.
- Icons in the UI come from the *Segoe Fluent Icons* / *Segoe MDL2 Assets* fonts that ship with
  Windows. The fonts are not redistributed.
- The PayPal and Ko-fi logos on the *About* page ("Support the project") are the SVG paths from
  [Simple Icons](https://simpleicons.org) 16.41.0, released under CC0-1.0. The logos themselves
  are trademarks of PayPal, Inc. and Ko-fi Labs Limited. They are used only to label links to
  the maintainer's pages on these services and do not imply endorsement.
- No other third-party images, fonts or designs are included.

---

### MIT license (Ical.Net, CommunityToolkit.Mvvm, Velopack, .NET libraries)

Copyright notices: Ical.Net © 2007-2026 ical-org; Velopack © Velopack Ltd. and contributors;
CommunityToolkit © .NET Foundation and Contributors; .NET © .NET Foundation and Contributors.

```
Permission is hereby granted, free of charge, to any person obtaining a copy of this software
and associated documentation files (the "Software"), to deal in the Software without
restriction, including without limitation the rights to use, copy, modify, merge, publish,
distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or
substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

### Apache License 2.0 (NodaTime)

NodaTime © The Noda Time Authors. Licensed under the Apache License, Version 2.0. You may
obtain a copy of the license at https://www.apache.org/licenses/LICENSE-2.0. Distributed on an
"AS IS" basis, without warranties or conditions of any kind.
