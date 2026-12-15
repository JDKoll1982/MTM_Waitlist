---
applyTo: "**/{Package.appxmanifest,Package.appinstaller,*.csproj}"
---

# Packaging Guidance
Keep packaging flows aligned with modern Windows app packaging practices.

- The app ships **unpackaged**: `WindowsPackageType` is `None` and `WindowsAppSDKSelfContained` is `true`.
  Plant deployment goes through the MTM Loader: publish with `scripts/store/publish-app-payload.ps1` and
  `-Destination '\\mtmanu-fs01\Expo Drive\MH_RESOURCE\Material_Handler\MTM Application Store\MTM Waitlist Application'`.
  The script uses the `win-x64-selfcontained` profile, writes `build-manifest.json` last and verifies the payload
  before copying. Before any publish, check the store's `build-manifest.json` against `Directory.Build.props`; if
  the version being published matches the previously published version, run a version bump first (update
  `Directory.Build.props` and the manifests that carry an assembly identity). Use the profile directly for local
  checks only; do not introduce MSIX packing or a `winapp pack` step. See
  [docs/scripts/scripts-store-publish-app-payload.md](../../docs/scripts/scripts-store-publish-app-payload.md).
- Preserve existing package identity settings unless the task explicitly requests identity changes.
- For Store-readiness changes, update display name, description, and publisher consistently across manifest metadata layers simultaneously.
- Cross-reference packaging modifications against `RuntimeHelper.IsMSIX` dependencies to prevent breaking runtime activation pathways.
