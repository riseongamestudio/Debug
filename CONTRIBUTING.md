# Debug Contribution

Author/reviewer reads [RiseOn rules]( https://github.com/riseongamestudio/upm/blob/ed32a530e5db9a8f6454b83b15f16caea7460dd0/CONTRIBUTING.md ). C# uses BOM/CRLF, not final newline; comments American English, const PascalCase, fields lowerCamelCase, minimum public. All Odin asmdef gates except Requirements. No shim/fallback-success, no SDK/game editing other than explicit operations.

Require Unity **6000.7.0f1 or newer**, Python 3.11+, Git and licensed Odin Inspector. The sole package is `com.riseon.debug` in namespace `RiseOn.Debug`. Earlier Unity versions are unsupported.

## Generator

Editors using .NET SDK 8.0.408:

 ```powershell
./tools/build-generator.ps1
./tools/build-generator.ps1 -Check
dotnet restore Generator~/Tests/GeneratorChecks.csproj --locked-mode
dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release --no-restore
``` 

Commit source, lockfiles, DLL with label RoslynAnalyzer and .meta. Pack users do not need the SDK. Keep the contract's compilation private, private helpers for each assembly owner and the AfterAssembliesLoaded hook after resetting SubsystemRegistration; host uses BeforeSceneLoad.

DebugWidgets, DebugInput, DebugCatalog.RegisterGenerated and DebugPreference.BindGenerated have public access because the helper generated in the owner's assembly calls them. Consumer writes attributes/SDK, does not call registry/widget helpers manually. The remaining descriptors/layout/host/collectors/settings are internal. DebugFlagActivator is an inheritable component; data/results/attributes can be sealed.

## Check

The tester creates copies according to PackageTemplate/tools, with timeout, outside the repo. Local dependencies must also be copied. No Unity GUI; Do not include license/secret in package or evidence. Add testables com.riseon.debug to the copy manifest. Run -runTests -testPlatform EditMode then PlayMode with -testResults; Remove -quit so that Test Framework exits automatically, confirming that the XML has real test numbers.

Fixture tester uses -executeMethod RiseOn.Debug.Tests.DebugAcceptance.Setup -debugAcceptance in empty copy; it creates settings/scene and selects IL2CPP ARM64 Android. Wait for the next compile invocation. CompileMatrix checks a type according to -riseonBuildType on each invocation with -buildTarget Android to avoid Unity retargeting/recompiling the loading DLL in a process. BuildAndroid builds APK using adapter; -debugClean adds CleanBuildCache. Evidence is located next to the project in the evidence folder. Do not scan Final payload.

Lifecycle tester runs -executeMethod RiseOn.Debug.Tests.DebugLifecycleAcceptance.Run, not -quit; The entry automatically exits after two times Play turns off domain/scene reload. Every process still has a watchdog. The tester switches Play selection with SelectTester/SelectMarketing/SelectFinal and then runs PlayMode in the next invocation. Unity batchmode does not change touch/multitouch/keyboard/notch/heat control on real Android/iOS.

The lint checker uses python tools/riseon.py check --root . --all --worktree --json-output <outside-repo> . Copy the .meta Unity generated from the correct copy package to the source, keep the GUID and leave the export-ignore tooling meta. Before release, run generator parity/lint raw HEAD/dependencies online and CI, then get separate push/tag permissions.

## Sorting order

0–9999 game UI; 10000–19999 veil Scene; 20000–29999 Debug Unity (default 25000); 30000–32767 native/OS emulator Editor. Debug only checks my range.

The maintainer uses `DebugApply` in Runtime as the sole source for action labels. Generator checks use Roslyn to read literals, including uncompiled branches; Markdig 0.37.0 (test dependencies only) reads CommonMark in all READMEs and CHANGELOGs [Unreleased]. Dev runs `dotnet restore Generator~/Tests/GeneratorChecks.csproj --locked-mode` then `dotnet run --project Generator~/Tests/GeneratorChecks.csproj -c Release --no-restore` using SDK 8.0.408; Do not edit the issued history to make a green check.

The maintainer fetches the full history and tags ( `git fetch --tags` if the clone already has enough history). Generator checks compare each version entry with the latest `v<SemVer>` release tag available in the HEAD history, preserving each byte after Git's checkout filter; Add new version section when released, no need to update check. A repo without a release tag will print a skip message; CI checkout uses `fetch-depth: 0` . Maintainers keep check cases for literals, constants across multiple files, uncompiled branches, and CommonMark structures.

## Tooling and Editor AI interface

Use the caller's `python tools/riseon.py bootstrap` and verified pinned requirements. Run `python tools/riseon.py check-tooling-pin --root .` before release. Regenerate this caller through the official updater; never copy another caller's pin. Include new files in an authorized Git candidate or inspect a complete Git-free physical snapshot, because worktree checks inside Git use indexed membership.

With Unity CLI 1.0.x and the project's Editor ready, discover `unity command riseon actions --pack debug` and `unity command riseon issues --pack debug --include-info`. The provider ID is `debug`; its issue projection does not register package mutation actions. Do not invent action IDs. Inspect `complete` and `unavailableProviders` before interpreting the issue list. Follow the active Core package's `Docs/AI/RiseOnSetup.md` for discovery and preview/apply rules.

Any .NET invocation above requires `DOTNET_GENERATE_ASPNET_CERTIFICATE=false`, `DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false`, `DOTNET_CLI_TELEMETRY_OPTOUT=1`, `DOTNET_NOLOGO=1`, isolated `DOTNET_CLI_HOME`, `TEMP`, `TMP`, `NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH` and `NUGET_PLUGINS_CACHE_PATH`. Use the tooling's account-state guard for real tools. Keep `GIT_OPTIONAL_LOCKS=0` during read-only inspections.

Main owns final package manifest/dependency/version and changelog decisions. Offline source checks do not establish runtime, native, consumer, generator parity, exact-SHA hosted CI, immutable archive or served dependency acceptance. Require actual evidence for each applicable release gate; keep failures and do not replay unchanged green gates.
