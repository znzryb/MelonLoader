using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppGameRiver.Client;
using MelonLoader.Support;
using UnityEngine;

// Model existing game actions separately from managed callbacks. This fixture
// exercises the production adapter without redistributing Unity or game files.
namespace Il2CppInterop.Runtime
{
    internal static class Il2CppType { internal static Type Of<T>() => typeof(T); }
}

namespace Il2CppSystem
{
    internal delegate void Action();

    internal static class Delegate
    {
        internal static System.Delegate CreateDelegate(Type type, object target, string method)
            => System.Delegate.CreateDelegate(type, target, method);
    }
}

namespace UnityEngine
{
    internal class Object
    {
        internal static readonly List<Object> All = new();
        internal static Object[] FindObjectsOfType(Type type) => All.Where(type.IsInstanceOfType).ToArray();
        internal bool isActiveAndEnabled = true;
    }
}

namespace Il2CppGameRiver.Client
{
    internal static class Casting
    {
        internal static T TryCast<T>(this object obj) where T : class => obj as T;
    }

    internal class MatchClient { internal static MatchClient Current; }
    internal class ManagedReplayMatchController { }
    internal class ReplayMatch : MatchClient
    {
        internal object replayMatchController;
        internal bool IsDeploying;
        internal ReplayMatch GetProcessController() => this;
        internal bool Switching;
        internal bool IsDeployState() => Switching
            ? throw new InvalidOperationException("controller in transition")
            : IsDeploying;
    }

    internal class InteractiveUIComponent : UnityEngine.Object
    {
        internal bool interactable = true;
        internal Il2CppSystem.Action OnClicked;
    }

    internal class TestToolPanel : UnityEngine.Object
    {
        internal readonly InteractiveUIComponent TestToolButton = new();
        internal int Opens;
    }

    internal class TestToolPanelMediator
    {
        private readonly TestToolPanel _panel;
        internal TestToolPanelMediator(TestToolPanel panel) => _panel = panel;
        public void OpenTestToolWindow() => _panel.Opens++;
    }

    internal class TestingGroundWindow : UnityEngine.Object
    {
        internal readonly InteractiveUIComponent StartFightButton = new();
        internal readonly InteractiveUIComponent SwitchPlayerButton = new();
        internal int Registrations;
        internal bool ThrowOnRemove;
    }

    internal class TestingGroundWindowMediator
    {
        private readonly TestingGroundWindow _window;
        internal bool WasCollected => false;
        internal TestingGroundWindowMediator(TestingGroundWindow window) => _window = window;
        internal void OnRegister() => _window.Registrations++;
        internal void OnRemove()
        {
            _window.Registrations--;
            if (_window.ThrowOnRemove)
                throw new InvalidOperationException("window already disposed");
        }
    }
}

internal static class ButtonChecks
{
    internal static void Run(Action<bool, string> check)
    {
        var ui = new ReplayToolButtons();
        void Tick() { Time.unscaledTime += 0.3f; ui.Tick(); }
        var panel = new TestToolPanel();
        var button = panel.TestToolButton;
        UnityEngine.Object.All.Add(panel);
        MatchClient.Current = new MatchClient();
        Tick();
        check(button.OnClicked == null, "ordinary match left untouched");
        var replay = new ReplayMatch { IsDeploying = true };
        MatchClient.Current = replay;
        Tick();
        check(button.OnClicked == null, "passive playback left untouched");
        replay.replayMatchController = new ManagedReplayMatchController();
        button.interactable = false;
        Tick();
        check(button.OnClicked == null, "disabled button left untouched");
        button.interactable = true;
        Tick();
        Tick();
        check(panel.Opens == 0 && button.OnClicked != null, "bind without auto-opening");
        button.OnClicked();
        check(panel.Opens == 1, "one click opens once after multiple ticks");
        var window = new TestingGroundWindow();
        UnityEngine.Object.All.Add(window);
        Tick();
        Tick();
        check(window.Registrations == 1, "window controls registered once");
        window.isActiveAndEnabled = false;
        Tick();
        check(window.Registrations == 0, "window subscriptions removed on close");
        int existing = 0;
        Il2CppSystem.Action original = () => existing++;
        button.OnClicked += original;
        replay.IsDeploying = false;
        Tick();
        check(button.OnClicked == original, "leaving deployment removes only our binding");
        replay.IsDeploying = true;
        window.isActiveAndEnabled = true;
        window.StartFightButton.OnClicked = original;
        Tick();
        button.OnClicked();
        check(existing == 1 && panel.Opens == 1 && window.Registrations == 0, "existing game handlers preserved");
        button.OnClicked = null;
        Tick();
        button.OnClicked();
        check(panel.Opens == 2, "lost handler recovered on a new deployment");
        MatchClient.Current = null;
        Tick();
        check(button.OnClicked == null && window.StartFightButton.OnClicked == original, "clean replay exit");

        var errors = MelonLoader.MelonLogger.Errors;
        int prior = errors.Count;
        MatchClient.Current = replay;
        replay.Switching = true;
        Tick();
        Tick();
        check(errors.Count == prior + 1 && errors[prior].Contains("controller in transition"),
            "controller error isolated and logged once");
        replay.Switching = false;
        Tick();
        check(button.OnClicked == null, "retry throttled while controller settles");
        Time.unscaledTime += 1f;
        window.StartFightButton.OnClicked = null;
        Tick();
        check(button.OnClicked != null && window.Registrations == 1,
            "same deployment recovers after transition");
        window.ThrowOnRemove = true;
        ui.Reset();
        check(errors.Count == prior + 2 && errors[prior + 1].Contains("window already disposed")
              && window.Registrations == 0 && button.OnClicked == null,
            "shutdown continues if the game already disposed the window");
        ui.Reset();
        check(errors.Count == prior + 2, "failed cleanup is not repeated");
        errors.RemoveRange(prior, 2);
        MatchClient.Current = null;
        UnityEngine.Object.All.Clear();
    }
}
