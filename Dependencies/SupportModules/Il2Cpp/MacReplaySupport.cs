using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using MelonLoader.InternalUtils;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MelonLoader.Support;

// A narrow alternative to the injected SM_Component and IEnumerator wrapper.
// Optional game UI integration is restricted to the same replay-only setup.
internal sealed class MacReplaySupport : ISupportModule_To
{
    internal static bool CanUse(Exception error)
    {
        if (!OperatingSystem.IsMacOS() || RuntimeInformation.ProcessArchitecture != Architecture.Arm64 ||
            error.GetBaseException().Message != "Required target method GenericMethod::GetMethod not found" ||
            UnityInformationHandler.GameName != "Mechabellum")
            return false;

        var mods = MelonMod.RegisteredMelons;
        return mods.Count == 1 && mods[0].MelonAssembly.Assembly.GetName().Name == "ReplayTool";
    }

    private readonly ISupportModule_From _events;
    private readonly MacMainLoop _loop;
    private readonly ReplayCoroutines _routines = new(Delay, ex => MelonLogger.Error(ex));
    private readonly Dictionary<int, (int Index, string Name)> _loaded = new();
    private readonly HashSet<int> _present = new();
    private readonly List<int> _pending = new();
    private readonly List<(int Handle, int Index, string Name)> _added = new();
    private int _lastFrame = -1;
#if MECHABELLUM_REPLAY
    private readonly ReplayToolButtons _buttons = new();
#endif

    internal MacReplaySupport(ISupportModule_From events)
    {
        _events = events;
        _loop = new MacMainLoop(Tick, ex => MelonLogger.Error($"Replay main loop stopped: {ex}"));
        MelonLogger.Msg("ReplayTool: using macOS ARM64 main-loop support for scenes and coroutines.");
    }

    private static float Delay(object wait)
    {
        if (wait is WaitForSeconds seconds)
            return Math.Max(0f, seconds.m_Seconds);
        throw new NotSupportedException($"Unsupported replay yield type: {wait.GetType().FullName}");
    }

    public object StartCoroutine(IEnumerator coroutine)
    {
        _routines.Start(coroutine);
        return coroutine;
    }

    public void StopCoroutine(object token) => _routines.Stop(token);

    public void UnityDebugLog(string msg) => Debug.Log(msg);

    private void Tick()
    {
        if (!MelonEvents.OnApplicationStart.Disposed)
            return;
        if (!Application.isPlaying)
        {
            if (_lastFrame >= 0)
            {
                _loop.Dispose();
#if MECHABELLUM_REPLAY
                _buttons.Reset();
#endif
                _events.Quit();
                _events.DefiniteQuit();
            }
            return;
        }

        int frame = Time.frameCount;
        if (frame == _lastFrame)
            return;
        bool first = _lastFrame < 0;
        _lastFrame = frame;
        if (first)
        {
            foreach (var item in MelonCoroutines._queue)
                _routines.Start(item);
            MelonCoroutines._queue.Clear();
            MelonCoroutines._hasProcessed = true;
            _events.OnApplicationLateStart();
            MelonLogger.Msg("ReplayTool: main loop active on the Unity thread.");
        }

        PollScenes();
        _events.Update();
        _routines.Advance(Time.time);
#if MECHABELLUM_REPLAY
        _buttons.Tick();
#endif
        _events.LateUpdate();
    }

    private void PollScenes()
    {
        // Snapshot first: mod callbacks may themselves request a scene change.
        _present.Clear();
        _added.Clear();
        int count = SceneManager.sceneCount;
        for (int i = 0; i < count; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.IsValid() && scene.isLoaded && _present.Add(scene.handle) && !_loaded.ContainsKey(scene.handle))
                _added.Add((scene.handle, scene.buildIndex, scene.name));
        }

        foreach (var (handle, old) in _loaded)
        {
            if (_present.Contains(handle))
                continue;
            _loaded.Remove(handle);
            _events.OnSceneWasUnloaded(old.Index, old.Name);
        }
        foreach (int handle in _pending)
            if (_loaded.TryGetValue(handle, out var old))
                _events.OnSceneWasInitialized(old.Index, old.Name);
        _pending.Clear();

        foreach (var (handle, index, name) in _added)
        {
            _loaded.Add(handle, (index, name));
            _pending.Add(handle);
            MelonLogger.Msg($"ReplayTool: dispatching loaded scene '{name}'.");
            _events.OnSceneWasLoaded(index, name);
        }
    }
}
