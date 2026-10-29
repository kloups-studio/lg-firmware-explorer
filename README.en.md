<div align="center">

<img src="docs/assets/banner.svg" alt="LG Firmware Explorer — Windows firmware exploration" width="100%">

**A Windows desktop application for exploring extracted LG firmware.**

[Download](https://github.com/Kloups-Dev/lg-firmware-explorer/releases) · [Français](README.md) · [Development](docs/DEVELOPMENT.md) · [Roadmap](ROADMAP.md)

</div>

LG Firmware Explorer brings file inspection, decoded graphical resources, symbol lookup, extraction comparison and HTML reports into one local desktop application.

It builds on **OpenLGTV’s work** and uses **[epk2extract](https://github.com/openlgtv/epk2extract)** as an external extraction process. Kloups Dev develops the WPF interface, analysis tools and exports. It is a separate application, not a fork of epk2extract.

> **2.3 public preview:** the Windows x64 package includes the application, .NET and synthetic demonstration data. **epk2extract and its DLLs are not bundled.** Existing extraction folders can be opened immediately. Extracting an EPK requires a separately installed engine. No LG firmware, graphics, fonts or decryption keys are provided.

## Features

- Physical file tree, logical groups and an integrated inventory with explanations, evidence and confidence labels.
- IDB 1.1 graphical catalogue, real RGB555 decoding, paginated thumbnails, palette display, filters and PNG exports.
- Batch image export with CSV inventory, PNG hashes and a provenance manifest.
- LG binary symbol table search by name, address or containing address range.
- Source-path grouping by subsystem. These are heuristic groups, not a proven call graph.
- SHA-256 comparison of two extraction folders and complete CSV export.
- Self-contained HTML analysis reports with file inventories, current hashes, evidence and limitations.

All analysis is local. The normal workflow does not connect to a television or upload files.

## Quick start

1. Download and extract the Windows x64 ZIP from [Releases](https://github.com/Kloups-Dev/lg-firmware-explorer/releases).
2. Run `LG Firmware Explorer.exe`. Keep all package files together.
3. Click **Extraction…** and select `Demo/00.00.00-DEMONSTRATION`, or your own extraction folder.
4. Use **Graphismes** for images and **Rapport…** for an HTML report.

The current interface is in French. Demonstration data is original, synthetic content; it is not a recreation of LG’s interface. The application is unsigned, so Windows reputation or publisher warnings may appear.

For EPK extraction, follow the [engine setup guide](docs/ENGINE.md). The public package intentionally excludes locally copied third-party binaries whose complete redistribution provenance has not been established.

## Verified scope and limitations

The reference work targets **LG 42LF2510-ZB / V03.75.00 / Saturn 6**. Compatibility with every LG model is not claimed.

- 1,309 indexed graphical resources match independent decoded pixel hashes; the header declares 1,592 images, so catalogue completeness remains unconfirmed.
- 36,092 symbols and 855 unique source paths were read on the reference extraction.
- The 2.2 local verification suite completed 4,058 checks. Public CI uses synthetic data only.
- Graphics are opaque RGB555. Transparency, bit 15 and complete TV screen composition are not interpreted.
- UTF font glyphs are not decoded.
- Version/OTA values come from the extraction directory name. A selected firmware file is not automatically proven to be the origin of an existing extraction.
- Native menu emulation is paused and has not reached a working LG menu.
- There is no flashing or firmware repacking functionality.

## Build

On Windows, install the .NET 8 SDK, then run:

```powershell
dotnet build LGFirmwareExplorer.csproj -c Release
dotnet run --project Tests/GraphicsChecks.csproj -c Release -- --synthetic
dotnet run --project Tests/PublicChecks.csproj -c Release
```

See [Development](docs/DEVELOPMENT.md), [Validation](docs/VALIDATION.md), [Contributing](CONTRIBUTING.md), [Changelog](CHANGELOG.md) and [Security](SECURITY.md).

## Credits and licence

External projects: [OpenLGTV / epk2extract](https://github.com/openlgtv/epk2extract), [.NET / WPF](https://github.com/dotnet/wpf), and [Unicorn](https://github.com/unicorn-engine/unicorn) for the optional, paused prototype. [Console Launcher](https://github.com/Kloups-Dev/console-launcher) is a separate Kloups Dev project and a documentation reference.

Original application code: **[GPL-2.0-only](LICENSE)**. External components retain their own licences; see [third-party notices](THIRD_PARTY_NOTICES.md), [provenance](UPSTREAM.md) and [references](docs/REFERENCES.md).

Independent [Kloups Dev](https://github.com/Kloups-Dev) project. Not affiliated with or endorsed by LG Electronics or OpenLGTV.
