# Installer download and validation protocol

## Source preference

1. Official vendor download page and official CDN reached from it.
2. Official Microsoft distribution channel or Microsoft Store/winget source.
3. Official GitHub organization/repository release asset.
4. Recognized package-manager source explicitly documented by the vendor.

Do not use third-party download portals, repackaged installers, unofficial mirrors, or URL shorteners.

## Evidence to capture

For each download record product, installed version, target/downloaded version, architecture, package ID, official page, source URL (redacted if it contains signed credentials), final host, local filename, byte size, SHA-256, file type, embedded product/file version if readable, Authenticode status, publisher, download timestamp, and notes.

`Download succeeded` is not equivalent to `installer validated`. A digital signature can be valid while the version is wrong; a matching filename can still contain an HTML error page. Record each check separately.

## Safe validation rules

- Use HTTPS and an explicitly reviewed host allowlist. Include every vendor/CDN redirect host in `-AllowedHost` only after tracing it to the official distribution source; the download helper checks each redirect hop and refuses an unapproved host.
- Inspect redirects/final download host and record it.
- Check file size, known magic bytes, and reject HTML/login/error pages.
- Hash the downloaded file with SHA-256.
- Use `Get-AuthenticodeSignature` for Authenticode-signed EXE/MSI/MSIX files; record `Valid`, `NotSigned`, or the actual error status. Do not treat unsigned artifacts as publisher-verified.
- Check PE product/file version metadata where available. A file's metadata may not expose the full package version; mark unknown rather than guessing.
- Never launch the installer, extract by executing, mount an image, or invoke package installation.
- Do not store expiring signed URLs, access tokens, or credentials in manifests. Keep the official landing page and explain why the direct link is withheld.

## Package managers

Winget/npm/uv/dotnet tool packages may not have a stable standalone installer link. Record the exact package ID, source, requested version, install command, available version-pinning mechanism, and official repository/page. Do not invent a direct binary URL. Use download-only operations only if the package manager explicitly supports them and the result can be validated without installation.

## Status vocabulary

- `Passed`: download, content identity, and all applicable checks passed.
- `Partial`: file downloaded and identified but one or more checks could not be completed (for example, unsigned or no embedded product version).
- `Failed`: download failed, file is invalid/wrong identity, hash mismatch, or a required check failed.
- `Unavailable`: no safe official download or technical/legal/network restriction prevented retrieval.
- `Not attempted`: component is package-manager-only or intentionally deferred.
