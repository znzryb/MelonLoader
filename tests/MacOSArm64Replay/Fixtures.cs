using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

// Only the surface the replay adapter consumes. No game binaries or game process.
namespace MelonLoader.InternalUtils
{
    internal static class UnityInformationHandler { internal static string GameName = "Mechabellum"; }
}

namespace MelonLoader
{
    internal static class MelonLogger
    {
        internal static readonly List<string> Errors = new();
        internal static void Msg(string s) => Console.WriteLine(s);
        internal static void Error(object o) => Errors.Add(o.ToString());
    }

    internal static class MelonCoroutines
    {
        internal static readonly List<IEnumerator> _queue = new();
        internal static bool _hasProcessed = false;
    }

    internal static class MelonEvents
    {
        internal static readonly Startup OnApplicationStart = new();
        internal sealed class Startup { internal bool Disposed; }
    }

    internal class MelonMod
    {
        internal static readonly List<MelonMod> RegisteredMelons = new() { new() };
        internal readonly MelonMod MelonAssembly;
        internal readonly Assembly Assembly = typeof(MelonMod).Assembly;
        internal MelonMod() => MelonAssembly = this;
    }

    internal sealed class ISupportModule_From
    {
        internal readonly List<string> Log = new();
        internal void OnApplicationLateStart() => Log.Add("start");
        internal void Quit() => Log.Add("quit");
        internal void DefiniteQuit() => Log.Add("end");
        internal void OnSceneWasLoaded(int index, string name) => Log.Add("load " + name);
        internal void OnSceneWasInitialized(int index, string name) => Log.Add("init " + name);
        internal void OnSceneWasUnloaded(int index, string name) => Log.Add("unload " + name);
        internal void Update() => Log.Add("update");
        internal void LateUpdate() => Log.Add("late");
    }
}

namespace UnityEngine
{
    internal static class Debug { internal static void Log(string msg) => Console.WriteLine(msg); }
    internal static class Time { internal static float unscaledTime; internal static int frameCount; internal static float time; }
    internal static class Application { internal static bool isPlaying; }
    internal class WaitForSeconds { internal float m_Seconds; }
}

namespace UnityEngine.SceneManagement
{
    internal record struct Scene(int handle, int buildIndex, string name, bool isLoaded)
    {
        internal bool IsValid() => handle > 0;
    }

    internal static class SceneManager
    {
        internal static readonly List<Scene> Scenes = new();
        internal static int sceneCount => Scenes.Count;
        internal static Scene GetSceneAt(int i) => Scenes[i];
    }
}
