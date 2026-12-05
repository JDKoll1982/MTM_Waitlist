---
applyTo: "**/{Package.appxmanifest,Package.appinstaller,*.csproj}"
---

# Packaging Guidance
Keep packaging flows aligned with modern Windows app packaging practices.

- The app ships **unpackaged**: `WindowsPackageType` is `None` and `WindowsAppSDKSelfContained` is `true`.
  Publish with the `win-x64-selfcontained` profile (`dotnet publish MTM_Waitlist.csproj
  -p:PublishProfile=win-x64-selfcontained`) and copy the output; do not introduce MSIX packing or a
  `winapp pack` step.
- Preserve existing package identity settings unless the task explicitly requests identity changes.
- For Store-readiness changes, update display name, description, and publisher consistently across manifest metadata layers simultaneously.
- Cross-reference packaging modifications against `RuntimeHelper.IsMSIX` dependencies to prevent breaking runtime activation pathways.
