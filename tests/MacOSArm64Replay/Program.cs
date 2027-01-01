using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using MelonLoader;
using MelonLoader.Support;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class Program
{
    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static extern int CFRunLoopRunInMode(nint mode, double seconds, byte returnAfterSourceHandled);

    private static void Pump() => CFRunLoopRunInMode(MacMainLoop.DefaultMode, 0.10, 0);

    private static void Check(bool value, string message)
    {
        if (!value)
            throw new Exception("FAIL: " + message + " " + string.Join(",", MelonLogger.Errors));
        Console.WriteLine("PASS: " + message);
    }

    private static void Main()
    {
        Check(OperatingSystem.IsMacOS() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64,
            "native Apple Silicon");
        var failure = new Exception("Required target method GenericMethod::GetMethod not found");
        Check(MacReplaySupport.CanUse(failure), "known registration failure");
        Check(!MacReplaySupport.CanUse(new Exception("unrelated")), "unrelated errors propagate");
        MelonMod.RegisteredMelons.Add(new MelonMod());
        Check(!MacReplaySupport.CanUse(failure), "mixed mod sets retain normal startup");
        MelonMod.RegisteredMelons.RemoveAt(1);

        int thread = Environment.CurrentManagedThreadId;
        int ticks = 0;
        int errors = 0;
        using (new MacMainLoop(() =>
        {
            ticks++;
            if (thread != Environment.CurrentManagedThreadId)
                throw new Exception("wrong thread");
        }, _ => errors++))
        {
            GC.Collect();
            Pump();
        }
        Check(ticks > 0 && errors == 0, "real main-thread timer survives GC");
        int previous = ticks;
        Pump();
        Check(ticks == previous, "timer stops on disposal");
        using (new MacMainLoop(() => throw new InvalidOperationException(), _ => errors++))
            Pump();
        Check(errors == 1, "failed callback stops without unwinding through Core Foundation");

        var trace = new List<string>();
        IEnumerator Child()
        {
            trace.Add("child");
            yield return new WaitForSeconds { m_Seconds = 1f };
            trace.Add("done");
        }

        IEnumerator Parent()
        {
            trace.Add("parent");
            yield return null;
            yield return Child();
            trace.Add("end");
        }

        var events = new ISupportModule_From();
        MelonCoroutines._queue.Add(Parent());
        var adapter = new MacReplaySupport(events);
        SceneManager.Scenes.Add(new Scene(1, 1, "main", true));
        SceneManager.Scenes.Add(new Scene(2, 2, "extra", false));
        Application.isPlaying = true;
        Pump();
        Check(events.Log.Count == 0, "wait for loader startup");
        MelonEvents.OnApplicationStart.Disposed = true;
        Pump();
        Check(MelonCoroutines._hasProcessed && MelonCoroutines._queue.Count == 0, "pre-start work handed off");
        Check(events.Log.SequenceEqual(new[] { "start", "load main", "update", "late" }),
            "initial scene, no duplicate updates within a frame");
        Check(trace.SequenceEqual(new[] { "parent" }), "null yield waits a frame");
        SceneManager.Scenes[1] = new Scene(2, 2, "extra", true);
        Time.frameCount++;
        Pump();
        Check(events.Log.Contains("init main") && events.Log.Contains("load extra"), "additive scene loads");
        Check(trace.Last() == "child", "nested iterator starts");
        SceneManager.Scenes.RemoveAt(1);
        Time.frameCount++;
        Pump();
        Check(events.Log.Contains("unload extra") && !events.Log.Contains("init extra"),
            "removed scene has no stale initialization");
        Check(trace.Last() == "child", "paused game time does not advance a scaled wait");
        var token = adapter.StartCoroutine(Parent());
        adapter.StopCoroutine(token);
        SceneManager.Scenes[0] = new Scene(3, 1, "main", true);
        Time.time = 1f;
        Time.frameCount++;
        Pump();
        Check(events.Log.Contains("unload main") && events.Log.Count(x => x == "load main") == 2,
            "same-name scene reload tracked by handle");
        Check(trace.SequenceEqual(new[] { "parent", "child", "done", "end" }),
            "scaled wait resumes parent and cancellation works");
        Application.isPlaying = false;
        Pump();
        Check(events.Log.TakeLast(2).SequenceEqual(new[] { "quit", "end" }) &&
              events.Log.Count(x => x == "end") == 1, "single shutdown");
        ButtonChecks.Run(Check);
        Check(MelonLogger.Errors.Count == 0, "no replay adapter errors");
    }
}
