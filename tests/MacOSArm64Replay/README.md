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
