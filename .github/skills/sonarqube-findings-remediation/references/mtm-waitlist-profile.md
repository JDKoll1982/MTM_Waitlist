# MTM_Waitlist repository profile

This is a convenience profile for the user's current workstation. Re-discover paths and settings every run; do not assume another repository or machine uses these values.

## Known local setup

- Repository: the current workspace root — discover it with `git rev-parse --show-toplevel` rather than assuming a profile folder
- Git branch observed: `master`, tracking `origin/master`
- SonarQube Server: `http://localhost:9000`
- SonarQube project key: `MTM_Waitlist`
- SonarQube version observed: `26.12.0.136340`
- SonarScanner for .NET observed: global tool `12.1.0`
- Solution: `MTM_Waitlist.sln`
- Main app project: `MTM_Waitlist.csproj`
- Test project: `MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj`
- SDK observed: `10.0.x` — read `dotnet --list-sdks`; the patch level differs between workstations
- Main app target: `net10.0-windows10.0.19041.0`
- `UseWinUI=true`
- Tests: MSTest 4, with `Microsoft.NET.Test.Sdk`, `MSTest.TestAdapter`, `MSTest.TestFramework`, and `coverlet.collector`
- Solution build output observed under `bin\x64\Debug`; explicitly check platform/output after changing build commands.

## First scan observations

- The first scanner upload succeeded.
- 17 MSBuild projects were discovered: 16 main projects and 1 test project.
- The analysis imported OpenCover data for 626 main files.
- SonarQube warned about missing blame information for some dirty/uncommitted files. This is expected for uncommitted/new files and is not proof of an analysis failure.
- Initial scanner warnings included hardcoded IP address (`S1313`), timeout recommendations (`S6444`), a possible hardcoded secret (`S6418`), missing cancellation tokens (`S8949`), disposal (`S2930`), async cancellation (`S6966`), and other findings. Re-check the current issue list before acting; the first build warning list is not the authoritative current issue list.

## Initial test baseline (historical; re-run)

One test run completed 3,187 tests: 3,114 passed, 1 failed, and 72 skipped. The observed failure was:

`Audit_GenericRequestPartDataTests_AnUnreachableSourceIsAnsweredFromTheMirrorInsteadOfRefused`

File and line: `MTM_Waitlist.Tests\Module_GenericRequest\GenericRequestPartDataTests.cs:284`

Observed assertion expected `sp_visual_part_sequences_get`, while the collection contained `sp_visual_part_matches_get`.

This is historical context only. Re-run tests before diagnosing. Do not change the assertion or implementation merely to obtain a green test run.

## Known command behavior

A previous `dotnet test` invocation without `-p:Platform=x64` searched the wrong output directory after the solution build had produced the assembly under `bin\x64\Debug`. Use explicit x64 only after verifying the active solution configuration still resolves to x64.

Suggested checks:

```powershell
dotnet --list-sdks
dotnet sln .\MTM_Waitlist.sln list
dotnet msbuild .\MTM_Waitlist.csproj -getProperty:TargetFramework,Configuration,Platform,UseWinUI
dotnet msbuild .\MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj -getProperty:TargetFramework,IsTestProject
git status --short --branch
```
