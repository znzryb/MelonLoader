# Apple Silicon replay support checks

On an Apple Silicon Mac with an ARM64 SDK and .NET 6 runtime, run from the repository root

```sh
dotnet run --project tests/MacOSArm64Replay/ReplayChecks.csproj -c Release
```

This fixture runs the production timer on the macOS main run loop. It supplies
small in-memory substitutes for Unity scene state, scaled time and loader events.
The test assembly uses the mod's simple name to exercise the selection check.
Its output belongs in the test directory only. Never install the fixture as a mod.

## Scope

The alternate path runs only if the standard enumerator registration fails
with the observed missing generic method on macOS ARM64, in Mechabellum with
ReplayTool as the sole mod. All other failures still go through the standard
loader's error handling. The normal support module remains the first choice.

The adapter samples loaded scenes by handle at most once per frame and runs
managed iterators on the main run loop. It supports null yields, nested
managed iterators and scaled WaitForSeconds. It does not provide general
IL2CPP type registration, fixed updates, OnGUI or arbitrary Unity yield objects.
A scene that appears and disappears between samples may not be observed.

## In-game verification

Use a matching version of the support assembly and keep the original for rollback.
Check the local loader log for the module loading, the main-loop start and a
scene dispatch. Verify that the replay controls are available in a local recording
and that takeover works on a selected round. Offline checks cannot establish this.

## Optional button adapter

The regular build does not reference the game. To build the adapter locally
from the source version that matches your installed loader, set
`MechabellumBindings` to the absolute path of the generated Il2CppAssemblies
directory for the current game version. Use a native ARM64 SDK on macOS.

```sh
dotnet build Dependencies/SupportModules/Il2Cpp/Il2Cpp.csproj -c Release   -p:SolutionDir="$PWD/" -p:Platform=arm64 -p:ForceRID=osx-arm64   -p:RuntimeIdentifiers=osx-arm64 -p:MechabellumBindings="$bindings"
```

Keep the generated assemblies local. The game references have copy-local
disabled. Only the matching support module belongs in the loader installation.

The adapter runs only during a managed replay deployment. It checks for an
active tool button without a click action and binds the game's window method
using a game-side delegate. It leaves existing actions alone. If both window
actions are absent, the adapter asks the game to register its window controls.
It releases its own bindings when deployment ends.

The tests use stand-in controls and check for accidental duplicate clicks,
unwanted activation in other modes, and cleanup. In a local replay, check
`Latest.log` for the managed deployment, whether the tool button's handler
was retained or restored, and `testing ground window visible` after a click.
Verify the actual editor controls in the game separately.
