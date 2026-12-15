# Publishing the application to the MTM Loader store

`scripts/store/publish-app-payload.ps1` publishes the application in the shape the MTM Loader expects, writes the
application's `build-manifest.json`, and
verifies the result before anything is copied to the share.

The loader is not built from this repository, but it is what delivers this application to a floor machine, so the
publish shape is a contract between the two. The loader's own specification defines that contract: its data-format
document (`docs/spec/01-Architecture/02-data-formats.md` in `MTM_Loader_WinUI3`) for the file shapes, and its
deployment-and-release document (`docs/spec/03-Platform/02-deployment-and-release.md` in `MTM_Loader_WinUI3`) for
the publish and ordering rules. What this repository owes the contract is written down in
`scripts/store/publish-app-payload.ps1`, which verifies the shape before anything is copied to the share.

The shared store root is `\\mtmanu-fs01\Expo Drive\MH_RESOURCE\Material_Handler\MTM Application Store`. Only the
deployment account writes there; the loader reads the store, stores and compares the UNC path, and never writes to
the share. The loader copies the payload to
`%LOCALAPPDATA%\MTM Applications\MTM Loader\waitlist\<version>\` and keeps the previous local copy as its rollback
target.

## Before any publish: check the previous version

Before any publish, compare the version you are about to publish (`<Version>` in `Directory.Build.props`) with the
version the store already advertises in its `build-manifest.json`:

```powershell
(Get-Content '\\mtmanu-fs01\Expo Drive\MH_RESOURCE\Material_Handler\MTM Application Store\MTM Waitlist Application\build-manifest.json' -Raw | ConvertFrom-Json).version
```

If the version being published matches the previous published version, do not publish: run a version bump first.
Increment `<Version>` in `Directory.Build.props` and keep the manifests that carry an assembly identity
(`app.manifest`, `Package.appxmanifest`, and `MTM_Waitlist.Mock.Service/app.manifest` when the service ships in the
same release) in step, then publish. Never publish under the version the store already holds.

## What the loader requires of this application

| Requirement | Where it is met |
|---|---|
| Shared store: `\\mtmanu-fs01\Expo Drive\MH_RESOURCE\Material_Handler\MTM Application Store` | The UNC root the loader compares and reads; the deployment account is the only writer |
| One folder per application under the store: `MTM Application Store\MTM Waitlist Application\` | The folder the script copies to, named by `-Destination` |
| Executable named `MTM_Waitlist.exe` in that folder, matching the catalogue's `executable` | The app host name from `MTM_Waitlist.csproj`; the script refuses a payload without it |
| `build-manifest.json` beside the payload, schema version 1 | Written by the script, last, from the files actually published |
| Unpackaged, self-contained .NET and Windows App SDK, win-x64, no single-file, no trimming | `Properties/PublishProfiles/win-x64-selfcontained.pubxml` |
| The manifest lists every file with `path` (forward slashes), `size` and `sha256` | The script hashes the published folder |
| Nothing is advertised until the payload is complete | The manifest is written after every other file, and again last on the copy |
| A version is never reused with a different payload | The script refuses that case at the destination |
| The loader compares versions from the manifest; it never trusts a timestamp or a folder size | The manifest's `version` is the only place the published version is stated |
| The loader keeps the previous local copy as its rollback target | The loader writes `%LOCALAPPDATA%\MTM Applications\MTM Loader\waitlist\<version>\`; publishing never touches that folder |

The catalogue entry the loader reads for this application is:

```json
{
  "id": "waitlist",
  "name": "Waitlist Application",
  "caption": "Waitlist",
  "sourceFolder": "MTM Waitlist Application",
  "executable": "MTM_Waitlist.exe",
  "enabled": true,
  "alwaysOn": false,
  "closeAfterLaunch": true,
  "updateable": true,
  "required": false,
  "singleInstance": true,
  "order": 30
}
```

`-ApplicationId waitlist` and `-Executable MTM_Waitlist.exe` are the script's defaults; change them only if that
catalogue entry changes. The loader's `tools/validate-catalogue.ps1` (in `MTM_Loader_WinUI3`) validates the
catalogue and that the declared executable exists in its source folder.

## What the script does

1. Reads the version from `Directory.Build.props`, the single place a person edits it.
2. Clears the payload folder (`bin\publish\win-x64` by default) and publishes through the loader-shaped profile
   (`win-x64-selfcontained`, with `-p:Platform=x64`). Clearing matters: `dotnet publish` adds to a folder and
   never removes what an earlier publish left, so a stale DLL would otherwise be hashed into the manifest and
   copied to every workstation.
3. Refuses an empty payload, or one without `MTM_Waitlist.exe`.
4. Hashes every file and writes `build-manifest.json` last, atomically. It also prints a canonical payload hash
   for the release log.
5. Re-reads the manifest and verifies the folder against it, file by file: same set of paths, same sizes, same
   hashes.
6. With `-Destination`, copies the verified payload to the store, writes the manifest there last, and verifies the
   copy the same way. The destination must contain exactly the files the manifest lists: the script never deletes
   a file at the destination, and an extra file fails verification.

It writes nothing outside the repository without `-Destination`, and it never touches a database.

## Usage

```powershell
# publish, write the manifest, verify. Changes nothing outside the repository.
./scripts/store/publish-app-payload.ps1

# then copy the verified payload to the store, as the deployment account
./scripts/store/publish-app-payload.ps1 `
  -Destination '\\mtmanu-fs01\Expo Drive\MH_RESOURCE\Material_Handler\MTM Application Store\MTM Waitlist Application'
```

The script exits `0` on success and `2` when it refuses. A refusal names the reason, and nothing has been copied.

## What it refuses

| Refusal | Why |
|---|---|
| `-Version` disagrees with `Directory.Build.props` | Two places would declare the version, and one of them would be wrong |
| `-PayloadRoot` outside `bin\` | The folder is deleted before publishing, so a mistake must not be able to point at a real one |
| Empty payload, or no `MTM_Waitlist.exe` | The loader would mark the application unusable, or launch the wrong file |
| `-Destination` inside this repository | The store is a share, not a build folder |
| Store already holds this version with a different payload | Two workstations would hold different builds under one number |
| Store already holds a newer version | Publishing would offer every workstation an older build |

## After publishing

1. Verify the payload hash the script prints in the release log.
2. The loader offers the update the next time someone starts it: it reads the manifest version, stages a copy,
   verifies every hash, and switches by one pointer change. A person running the old version keeps it until that
   switch, and the previous copy is kept as the rollback target.
