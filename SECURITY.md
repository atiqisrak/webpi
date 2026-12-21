# Security Policy

## Supported versions

Only the latest release on `main` receives fixes.

## Reporting a vulnerability

Please **do not open a public issue**. Use GitHub's private reporting:
**Security tab → Report a vulnerability** on https://github.com/atiqisrak/webpi.

Include steps to reproduce, your Windows version, the file type involved and the impact. You can expect an acknowledgement within a week.

## Scope

Contwist runs entirely on the user's PC. Of particular interest:

- Anything that causes user images or their metadata to leave the device
- Crashes, hangs or memory corruption triggered by a crafted image (the decoders are ImageMagick's; report upstream issues there too)
- Path traversal or overwriting files outside the chosen output folder, for example through file names or naming templates
- Metadata that should have been removed by the privacy modes but is still in the output
