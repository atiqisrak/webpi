<div align="center">

<img src="docs/assets/logo.png" alt="Contwist, image converter" width="420" />

**Convert any image to any format. Offline.**<br/>
Batch convert, edit, compare and describe your images on your own PC. Nothing is uploaded and there is no account.

<br/>

[![License: MIT](https://img.shields.io/badge/license-MIT-ff7a1a?style=for-the-badge&labelColor=111111)](LICENSE)
[![CI](https://img.shields.io/github/actions/workflow/status/atiqisrak/webpi/ci.yml?branch=main&style=for-the-badge&label=CI&labelColor=111111)](https://github.com/atiqisrak/webpi/actions/workflows/ci.yml)
[![Bytes uploaded](https://img.shields.io/badge/bytes_uploaded-0-ffb000?style=for-the-badge&labelColor=111111)](#private-by-default)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?style=for-the-badge&labelColor=111111)](#install)

![.NET](https://img.shields.io/badge/.NET-10-512bd4?logo=dotnet&logoColor=white)
![WinUI 3](https://img.shields.io/badge/WinUI-3-0078d4?logo=windows&logoColor=white)
![ImageMagick](https://img.shields.io/badge/ImageMagick-Magick.NET-ff7a1a)
![xUnit](https://img.shields.io/badge/tested_with-xUnit-6e9f18)

[Features](#features) · [Install](#install) · [Build from source](#build-from-source) · [How it works](#how-it-works) · [Contributing](CONTRIBUTING.md)

</div>

<br/>

## Why

Online converters upload your photos to someone else's server, cap the batch size and stamp their name on the result. Contwist does the job on your own machine. Drop in images or whole folders, pick a format, watch the estimated size update, compare before and after, then convert the lot in parallel.

- **Private by construction.** No upload, no account, no telemetry.
- **One pass.** Resize, crop, rotate, watermark, strip private metadata and write alt text while converting, so each image is decoded and encoded once.
- **Honest about trade-offs.** When a target format can't hold something (animation, alpha, alt text), Contwist tells you instead of dropping it silently.

## See it work

<div align="center">

<img src="docs/assets/queue.png" alt="Contwist with six photos queued for AVIF, the Edits tab open with resize and a text watermark, and a live size estimate of 11.3 MB down to about 0.8 MB" width="920" />

<sub>Queue photos, pick a format and edits, and see the estimated size before converting.</sub>

<br/><br/>

<img src="docs/assets/results.png" alt="Results screen: six images converted to AVIF, 93% smaller, with a before and after slider and the options used" width="920" />

<sub>Results show what you saved, a before/after slider and exactly what was applied.</sub>

<br/><br/>

<img src="docs/assets/metadata.png" alt="Metadata and alt text window: alt text fields on the left, EXIF, GPS, IPTC, XMP and ICC tags on the right" width="760" />

<sub>See what a photo reveals, and write alt text that is saved into the converted file.</sub>

<br/><br/>

<img src="docs/assets/start.png" alt="Contwist start screen: a drop zone for images and folders and a format picker" width="920" />

</div>

## Features

| | |
|---|---|
| **30+ formats** | Reads JPG, PNG, WebP, HEIC, AVIF, RAW, PSD, SVG, TIFF, ICO and more. Writes JPG, PNG, WebP, GIF, AVIF, JPEG XL, JPEG 2000, TIFF, PSD, PDF, ICO, BMP, TGA, DDS, EXR, QOI and others. |
| **Drag, drop, paste** | Drop files or folders, use the pickers, or paste a screenshot with `Ctrl+V`. |
| **Live size estimate** | A debounced estimate follows the format, quality and edits you choose, so you can tune before converting. |
| **Before / after** | A draggable split view with zoom shows the converted result next to the original. |
| **Edits** | Resize (percent, width, height, fit or exact, shrink-only option), crop to a ratio, rotate, flip, grayscale, sRGB conversion, text or logo watermark with position, opacity and size. |
| **Alt text and metadata** | Inspect EXIF, IPTC, XMP and ICC tags, spot GPS and camera details, and write alt text, a long description, title, author and copyright into the output. Alt text gets quality hints and can be prefilled from file names. |
| **Privacy modes** | Keep everything, remove private data (GPS, serial numbers, owner names) while keeping alt text and copyright, or remove everything except the colour profile. |
| **Naming templates** | Name outputs with tokens such as `{name}` and `{width}x{height}`, choose a subfolder per format, and decide what happens when a file already exists. |
| **Animation and pages** | Animated GIF and WebP keep their frames when the target supports it. Multi-page TIFF becomes one file per page when the target is single-page. |
| **Safe writes** | Each file is written under a temporary name and renamed when done, so a failed conversion never leaves half a file. |
| **Fast batches** | Files convert in parallel, one per CPU core. |

## Install

Contwist is in beta and runs on Windows 10 (2004) or later, 64-bit.

Releases will be published on the [Releases page](https://github.com/atiqisrak/webpi/releases) as a single-file portable zip and an installer. Until then, [build it from source](#build-from-source). The installer and the executable are not code-signed yet, so Windows SmartScreen may say "Windows protected your PC". Choose **More info, then Run anyway**.

## Build from source

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download). The Windows App SDK runtime is bundled with the app, so nothing else is required.

```powershell
git clone https://github.com/atiqisrak/webpi.git
cd webpi
dotnet run --project src/WebPi.App/WebPi.App.csproj -p:Platform=x64
```

Pass files or folders after `--` to open the app with them loaded:

```powershell
dotnet run --project src/WebPi.App/WebPi.App.csproj -p:Platform=x64 -- samples
```

| Command | What it does |
|---|---|
| `dotnet build src/WebPi.App/WebPi.App.csproj -p:Platform=x64` | Debug build |
| `dotnet test --project tests/WebPi.Core.Tests/WebPi.Core.Tests.csproj -p:Platform=x64` | Run the engine tests |
| `powershell -ExecutionPolicy Bypass -File build.ps1` | Tests, then a release in `dist\`: `Contwist.exe`, a portable zip and (with [Inno Setup 6](https://jrsoftware.org/isinfo.php)) an installer |

> Run the app from a normal (non-admin) terminal if you want to test drag and drop. Windows blocks Explorer drops into an elevated app.

## How it works

```
 files ──► ImageConverter.Read ──► Arrange (frames, pages, animation)
                                        │
                                        ▼
        Prepare: auto-orient ► CMYK→sRGB ► ImageEdits ► alpha flatten ► size limits
                                        │
                                        ▼
        Privacy filter ► alt text / XMP writer ► encoder options ► temp file ► rename
```

- **`WebPi.Core`** is a UI-free library on [Magick.NET](https://github.com/dlemstra/Magick.NET) (ImageMagick). It holds the format registry, the converter, the edit pipeline, the privacy filter, the naming and conflict planner, and the metadata reader and writer. The same `Preview` path feeds the size estimate and the before/after view, so what you see is what gets written.
- **`WebPi.App`** is a WinUI 3 app (unpackaged and self-contained) using CommunityToolkit.Mvvm.
- Metadata is read and written with Magick.NET's own EXIF, IPTC and XMP support. There is no external tool to bundle.

## Private by default

Everything runs on your PC. The app makes no network requests for your images and has no telemetry. To check, run it with the network off: nothing changes.

The default metadata mode, **Remove location and device info**, strips GPS tags, serial numbers and owner names and keeps descriptions, alt text, copyright and the colour profile.

## Project structure

```
src/
├─ WebPi.Core/            UI-free engine
│  ├─ Conversion/         ImageConverter, BatchConverter, ImageEdits, PrivacyFilter,
│  │                      NamingTemplate, OutputPathPlanner, options and results
│  ├─ Formats/            Format registry (what each format can read, write and hold)
│  ├─ Imaging/            Thumbnails, inspection, preview rendering
│  └─ Metadata/           MetadataReader, XmpWriter, AltTextHints
└─ WebPi.App/             WinUI 3 app: views, view-models, assets
tests/WebPi.Core.Tests/   xUnit tests for the engine
installer/                Inno Setup script
samples/                  Images to try it on
PLAN.md                   Milestones and what is planned next
```

The project folders still use the working name `WebPi`. The product is called Contwist.

## Roadmap

See [PLAN.md](PLAN.md). Next up: batch metadata editing and templates, alt text export (CSV and JSON), an accessibility pass, the installer and portable release, then a command-line tool, an npm package for web projects, a macOS app and a browser extension.

## Contributing

Issues and pull requests are welcome. Read [CONTRIBUTING.md](CONTRIBUTING.md) and the [Code of Conduct](CODE_OF_CONDUCT.md) first. Report security problems as described in [SECURITY.md](SECURITY.md). Notable changes are tracked in [CHANGELOG.md](CHANGELOG.md).

## License

[MIT](LICENSE) © [Atiq Israk](https://atiqisrak.space). Image decoding and encoding use [Magick.NET](https://github.com/dlemstra/Magick.NET) and ImageMagick, which have their own licences.

<div align="center">
<br/>
<img src="docs/assets/icon.png" alt="Contwist icon" width="56" />
<br/>
<sub>Built by <a href="https://atiqisrak.space">Atiq Israk</a>. Your images never leave your PC.</sub>
</div>
