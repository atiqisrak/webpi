# Contributing to Contwist

Thanks for helping. Contwist is an offline Windows image converter: all processing happens on the user's PC.

## Ground rules

- **No uploads, no telemetry.** User images and their metadata must never leave the device. PRs that add network calls for user data will be declined.
- Keep PRs small and focused. One change per PR.
- Keep `WebPi.Core` free of UI code. Anything the app needs from the engine goes through its public API, and new engine behaviour needs an xUnit test.

## Setup

You need Windows 10 or 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
dotnet run --project src/WebPi.App/WebPi.App.csproj -p:Platform=x64
```

Before opening a PR:

```powershell
dotnet test --project tests/WebPi.Core.Tests/WebPi.Core.Tests.csproj -p:Platform=x64
dotnet build src/WebPi.App/WebPi.App.csproj -p:Platform=x64
```

## Project notes

- A build that copies into `bin\` fails (MSB3021/3027) while the app is running. Close it first, or build with `-p:OutDir=<some other folder>/`.
- Magick.NET is the Q16-HDRI build, so pixel values are 16-bit. Do not compare colours against 8-bit constants in tests.
- A solid-colour PNG is read as grayscale. Compositing a coloured image onto it needs a colour-space promotion first (see `ImageEdits.Stamp`).
- Don't call `Strip()` on an image you add profiles to afterwards: on PNG it stops the encoder writing them. Remove profiles one by one instead (see `ImageConverter.Prepare`).
- Windows blocks Explorer drag and drop into an elevated app. Test drops from a non-admin terminal.
- Add a row to the format registry in `Formats/FormatRegistry.cs` when adding a format, and say what it can read, write and hold.

## Branches

Name branches `<type>/<short-kebab-description>`:

| Type | Use for | Example |
|---|---|---|
| `feat/` | new feature | `feat/alt-text-export` |
| `fix/` | bug fix | `fix/png-metadata-strip` |
| `refactor/` | no change to behaviour | `refactor/split-convert-page` |
| `docs/` | docs only | `docs/readme-install` |
| `chore/`, `ci/` | tooling, dependencies, workflows | `ci/release-zip` |

- Lowercase letters, digits and hyphens only; keep names under about 40 characters.
- One branch per PR; delete the branch once it is merged.
- Do not push to `main` directly. Open a PR.

## Commits and PRs

- Use short, imperative commit messages, for example `fix: keep XMP when removing all metadata on PNG`.
- Describe what changed and how you tested it. Add a screenshot for UI changes.
- UI changes: check light and dark mode, and keyboard use.

## Reporting bugs

Use the issue templates. Include your Windows version, the input and output formats, and the warning text if there was one. Do not attach private images.

## Security

See [SECURITY.md](SECURITY.md). Do not file vulnerabilities as public issues.

By contributing you agree your work is licensed under the [MIT License](LICENSE).
