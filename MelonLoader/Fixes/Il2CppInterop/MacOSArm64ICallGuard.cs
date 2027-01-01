#if NET6_0_OR_GREATER
using System;

namespace MelonLoader.Fixes.Il2CppInterop;

internal static class MacOSArm64ICallGuard
{
    // Dobby can write a 16-byte jump where Unity exposes consecutive 4-byte
    // entry points. Check known neighbours without reading executable memory.
    internal static bool OverlapsKnownExport(nint resolver, Func<string, nint> lookup)
    {
        const int jumpSize = 16;
        foreach (string name in new[] { "il2cpp_alloc", "il2cpp_free", "il2cpp_array_class_get" })
        {
            nint address = lookup(name);
            if (address != 0 && address >= resolver && address - resolver < jumpSize)
                return true;
        }
        return false;
    }
}
#endif
