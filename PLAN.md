# Image Converter — Project Plan

Offline Windows app that converts images from any format to any format, with built-in editing, a metadata editor, and alt text support.

## Decisions
| Topic | Decision |
|---|---|
| UI | Native Windows 11 — WinUI 3 (Windows App SDK), Mica backdrop, Fluent design, dark + light |
| Price | Free |
| Network | 100% offline — no APIs, no AI services, no telemetry, no auto-update |
| Runtime | .NET 10 (LTS), unpackaged, self-contained |
| Conversion | Magick.NET (ImageMagick) |
| Metadata | ExifTool (bundled `exiftool.exe`, kept running in `-stay_open` mode) |
| PDF | PDFium (BSD) for reading PDFs; Magick.NET for writing them |
| Maps / places | Natural Earth (public domain) + GeoNames cities (CC-BY, credited in About) |
| Installer | Inno Setup + portable .zip |

## Build & run
```
dotnet build src/WebPi.App/WebPi.App.csproj -p:Platform=x64
dotnet test --project tests/WebPi.Core.Tests/WebPi.Core.Tests.csproj -p:Platform=x64
```
Files or folders passed on the command line are added to the queue.

## Release
```
powershell -ExecutionPolicy Bypass -File build.ps1
```
Runs the tests, then writes to `dist/`:
- `WebPi.exe` — single self-contained file (~102 MB); runs on any Windows 10 (19041+) / 11 x64 PC with nothing installed. First launch unpacks to `%TEMP%\.net` (~2 s), later launches ~1 s.
- `WebPi-<version>-portable.zip` — the same exe, zipped for sharing.
- `WebPi-Setup-<version>.exe` — Start-menu installer from `installer/WebPi.iss`, built only when Inno Setup 6 is installed.

Version comes from `Directory.Build.props`.

## Known limits (engine)
- HEIC can be opened but not saved (HEVC encoder is patent-licensed). AVIF is the modern alternative.
- PDF/EPS/AI input needs a renderer; PDFium is planned. PDF output works.
- Release exe is ~102 MB (compressed single file); trimming WinUI/Magick.NET further is not attempted.

## Architecture
```
webpi/
├─ src/
│  ├─ App/            WinUI 3 app — views, view-models (CommunityToolkit.Mvvm)
│  └─ Core/           UI-free library: formats, conversion pipeline, edits,
│                     metadata service, presets, naming templates
├─ tests/Core.Tests/  xUnit tests for Core
├─ tools/             bundled exiftool, pdfium
└─ installer/         Inno Setup script
```
Core has no UI dependencies, so a CLI (v1.1) can reuse it.

## v1.0 scope (MVP)
1. **Input:** drag and drop files or folders, paste from the clipboard, file picker, recursive import, thumbnail grid with badges
2. **Conversion:** format tiles, per-format options, parallel batch processing, size estimate, before/after preview
3. **Output:** destination folder, naming templates, conflict rules (skip, overwrite, rename), results summary
4. **Edits:** resize, crop, rotate/flip, auto-orient, background fill, color profile/grayscale/bit depth, watermark
5. **Metadata:** viewer (EXIF/IPTC/XMP/ICC + raw tag list), editor, batch edit with mixed values, templates, privacy strip presets
6. **Alt text:** IPTC accessibility fields, extended description, multiple languages, prefill from filename/title, quality hints, review queue, export as CSV/JSON/HTML
7. **Metadata preservation:** keep/strip/convert rules per format, warnings when the target format can't store data, optional XMP sidecar

## v1.1
Presets, size target ("under N KB"), favicon pack, PDF split/merge, GIF frame tools, Explorer context menu, watch folder, CLI, CSV metadata round-trip, time shift, rename from metadata, pause/resume queue.

## Milestones
| # | Milestone | Done when |
|---|---|---|
| M1 ✅ | App shell | Mica window, navigation, drop zone, thumbnail grid load real files |
| M2 ✅ | Conversion engine | Batch converts across all formats with options, naming rules, conflict handling, progress |
| M3 ✅ | Preview + estimate | Split before/after view with zoom; live output-size estimate |
| M4 ✅ | Edits | Resize, crop, rotate, background, color, watermark in the pipeline and the UI |
| M5 ◐ | Metadata + alt text | Done: inspector, alt text + hints, per-file edits, writes XMP/EXIF, warns on unsupported targets (Magick.NET, no ExifTool). Open: batch edit of arbitrary tags, templates, alt text export (CSV/JSON), sidecar |
| M6 | Ship | Accessibility pass, installer, portable zip, About/licenses screen |
| M7 | Spec + CLI | Format table, naming tokens and privacy rules in `spec/`; samples/ as golden fixtures; CLI built on Core |
| M8 | npm package | `npx webpi` converts a project's images with `sharp`; cache + manifest; `webpi/next` plugin and loader |
| M9 | macOS | Avalonia app reusing Core + view-models; ad-hoc signed; Homebrew tap |
| M10 | Browser extension | MV3 on magick-wasm; Chrome/Edge load-unpacked zip, Firefox unlisted signed |

## Other platforms (all free, no stores, no paid accounts)
- **npm (`webpi`)**: engine is `sharp` (fast, prebuilt, already in Next.js). `npx webpi` scans `public/` and `src/`, converts to WebP/AVIF, caches by content hash in `.webpi/cache` (gitignored), writes served files to `public/_webpi/` and a `webpi.manifest.json`. `webpi/next` subpath: `withWebpi(nextConfig)` runs it at build/dev start; a custom `next/image` loader maps to the pre-generated files, which makes `output: 'export'` sites optimizable. Config in `webpi.config.*`. Vite plugin later.
- **macOS**: Avalonia UI, reuses Core and CommunityToolkit.Mvvm view-models; views rewritten. Ad-hoc signed (users right-click → Open once). Bundle ExifTool. Risk to prototype early: HEIC/AVIF decode in Magick.NET on macOS.
- **Extension**: MV3, magick-wasm in an offscreen document, right-click "Save as…" + popup batch queue. Distributed via GitHub Releases (.zip, load unpacked); Firefox as a self-distributed signed add-on. No Safari (paid account), no Chrome Web Store.
- npm and extension share only the spec and golden fixtures, not an engine.
