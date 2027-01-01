using System;
using System.Runtime.InteropServices;

namespace MelonLoader.Support;

// Main-thread run loop only. A thread-pool timer cannot call Unity APIs.
internal sealed class MacMainLoop : IDisposable
{
    private const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private delegate void TimerCallback(nint timer, nint info);
    [DllImport(Library)] private static extern nint CFRunLoopGetMain();
    [DllImport(Library)] private static extern nint CFRunLoopGetCurrent();
    [DllImport(Library)] private static extern double CFAbsoluteTimeGetCurrent();
    [DllImport(Library)] private static extern nint CFRunLoopTimerCreate(nint allocator, double fireDate,
        double interval, nuint flags, nint order, TimerCallback callback, nint context);
    [DllImport(Library)] private static extern void CFRunLoopAddTimer(nint loop, nint timer, nint mode);
    [DllImport(Library)] private static extern void CFRunLoopTimerInvalidate(nint timer);
    [DllImport(Library)] private static extern void CFRelease(nint value);

    internal static nint DefaultMode
    {
        get
        {
            var lib = System.Runtime.InteropServices.NativeLibrary.Load(Library);
            try
            {
                return Marshal.ReadIntPtr(System.Runtime.InteropServices.NativeLibrary.GetExport(lib, "kCFRunLoopDefaultMode"));
            }
            finally { System.Runtime.InteropServices.NativeLibrary.Free(lib); }
        }
    }

    private readonly TimerCallback _callback;
    private nint _timer;
    private bool _busy;

    internal MacMainLoop(Action update, Action<Exception> failure)
    {
        var main = CFRunLoopGetMain();
        if (main == 0 || CFRunLoopGetCurrent() != main)
            throw new InvalidOperationException("The Unity thread must be the macOS main thread.");

        _callback = (_, _) =>
        {
            if (_busy || _timer == 0)
                return;
            _busy = true;
            try { update(); }
            catch (Exception ex)
            {
                Dispose();
                try { failure(ex); }
                catch { /* Never unwind a managed exception through Core Foundation. */ }
            }
            finally { _busy = false; }
        };

        var mode = DefaultMode;
        if (mode == 0)
            throw new InvalidOperationException("Missing main run loop mode.");
        const double period = 1.0 / 60;
        _timer = CFRunLoopTimerCreate(0, CFAbsoluteTimeGetCurrent() + period, period, 0, 0, _callback, 0);
        if (_timer == 0)
            throw new InvalidOperationException("Could not create macOS replay timer.");
        CFRunLoopAddTimer(main, _timer, mode);
        AppDomain.CurrentDomain.ProcessExit += OnExit;
    }

    private void OnExit(object sender, EventArgs args) => Dispose();

    public void Dispose()
    {
        var timer = System.Threading.Interlocked.Exchange(ref _timer, IntPtr.Zero);
        if (timer == IntPtr.Zero)
            return;
        AppDomain.CurrentDomain.ProcessExit -= OnExit;
        CFRunLoopTimerInvalidate(timer);
        CFRelease(timer);
        GC.KeepAlive(_callback);
    }
}
