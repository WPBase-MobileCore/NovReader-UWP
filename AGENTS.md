# Agent guide for NovReader-UWP

Read this file, README.md, CONTRIBUTING.md and HANDOFF.md before changing code.

## Project structure

- `NovReader/NovReader.csproj`: UWP application project.
- `NovReader/Services/Legado/`: book-source rules, HTTP, JS and JSC managed bridge.
- `NovReader/Views/`: shelf, search, detail, reader, sources and settings UI.
- `NovReader/`: checked-in ARM32 JSC/network/ICU DLLs required by phone packages.
- `JsBridge/`: native bridge sources and developer-machine build scripts.

## Build and test

Build the documented Release/ARM unsigned package with MSBuild 15 and UAP SDK 15063;
the exact command is in README.md. Release ARM enables .NET Native and is the only
complete phone package path. `JsBridge/build-arm-package.ps1` additionally rebuilds
native code and signs with developer infrastructure, and is not portable CI.

The historical `_devtest` harness is not tracked in the public repository. There is no
current standalone automated test command; use manual device checks and report what was
actually run. The production path must not depend on ignored `_devtest` files.

Required validation: unsigned Release/ARM package and manifest/architecture check;
native dependency and signature checks before release; phone install, startup, source
search, download, reading and export checks. CI does not replace phone validation.

## Technical constraints

- Supported release target: Windows 10 Mobile ARM32; manifest minimum 10240, SDK 15063.
  Desktop x86/x64 Debug compile entries are not full native-compatible release targets.
- Preserve package identity `NovReader`, Publisher `CN=NovReader`, data paths and Legado
  compatibility. Do not raise the minimum OS to make a build pass.
- Keep native DLL licenses and corresponding source/relinking obligations intact.
- Original project code/docs are MIT.

## Do not

- Do not regenerate production certificates, commit private keys, source snapshots,
  downloaded books, packages or user settings.
- Do not remove .NET Native for phone Release builds or substitute Debug packages.
- Do not force-push, reset shared branches or submit store releases without approval.

## Rollback boundary

Preserve local shelf/book-source settings and caches. Revert focused commits after
checking concurrent work; production signing and deployment require the maintainer.
