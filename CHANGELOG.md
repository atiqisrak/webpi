# Changelog

All notable changes are documented here. Format based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versions follow [SemVer](https://semver.org/).

## [Unreleased]

## [0.2.0]

### Added
- Alt text and metadata: a window to inspect EXIF, IPTC, XMP and ICC tags and edit alt text, long description, title, author and copyright, written into the converted file (XMP, mirrored to EXIF). Alt text hints, prefill from file names, and a warning when the target format can't store it.
- Edits: resize (percent, width, height, fit, exact), crop to a ratio, rotate, flip, grayscale, sRGB conversion, text and image watermarks.
- Live output-size estimate and a before/after compare window with zoom.
- Light redesign with the Contwist palette and fox mark.
- Open-source project files (README, contributing guide, code of conduct, security policy, CI, templates).

### Fixed
- "Remove all metadata" on PNG no longer stops alt text and other added metadata being written.
- Compare window crash on minimum zoom.

## [0.1.0]

### Added
- Offline batch image converter: 40 input formats, format-aware options, naming templates, conflict handling and parallel conversion.
