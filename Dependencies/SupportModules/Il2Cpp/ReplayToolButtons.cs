#if MECHABELLUM_REPLAY
using System;
using Il2CppGameRiver.Client;
using Il2CppInterop.Runtime;
using UnityEngine;
using NativeAction = Il2CppSystem.Action;
using UnityObject = UnityEngine.Object;

namespace MelonLoader.Support;

// Local build only. Do not convert a managed System.Action here. That would
// require the very same class registration that failed at loader startup.
internal sealed class ReplayToolButtons
{
    private InteractiveUIComponent _button;
    private NativeAction _open;
    private TestingGroundWindow _window;
    private TestingGroundWindowMediator _owned;
    private float _next;
    private bool _active;
    private bool _failed;

    internal void Tick()
    {
        try
        {
            float now = Time.unscaledTime;
            if (now < _next)
                return;
            _next = now + 0.25f;

            var replay = MatchClient.Current?.TryCast<ReplayMatch>();
            if (replay?.replayMatchController?.TryCast<ManagedReplayMatchController>() is null ||
                replay.GetProcessController()?.IsDeployState() != true)
            {
                if (_active || _failed)
                    Reset();
                return;
            }

            if (!_active)
            {
                _active = true;
                MelonLogger.Msg("ReplayTool: managed deployment detected.");
            }

            if (_button == null || !_button.isActiveAndEnabled || _button.OnClicked is null)
                CheckPanel();
            if (_button != null || _window != null)
                CheckWindow();
            _failed = false;
        }
        catch (Exception ex)
        {
            // A UI error must not stop the scene or coroutine loop.
            if (!_failed)
                MelonLogger.Error($"ReplayTool: button check failed: {ex}");
            _failed = true;
            // A controller can be between states. Retry later without logging
            // the same failure on each poll or losing the entire deployment.
            _next += 0.75f;
        }
    }

    private void CheckPanel()
    {
        foreach (var obj in UnityObject.FindObjectsOfType(Il2CppType.Of<TestToolPanel>()))
        {
            var panel = obj?.TryCast<TestToolPanel>();
            if (panel == null || !panel.isActiveAndEnabled)
                continue;
            var button = panel.TestToolButton;
            if (button == null || !button.isActiveAndEnabled || !button.interactable)
                continue;

            if (_button != button)
            {
                Unbind();
                _button = button;
                if (button.OnClicked is not null)
                {
                    MelonLogger.Msg("ReplayTool: existing tool button handler retained.");
                    return;
                }
            }
            if (button.OnClicked is not null)
                return;

            // Bind an existing game method to the game's own button. The
            // mediator stays alive as the native delegate's target.
            var mediator = new TestToolPanelMediator(panel);
            var callback = Il2CppSystem.Delegate.CreateDelegate(Il2CppType.Of<NativeAction>(),
                mediator, nameof(TestToolPanelMediator.OpenTestToolWindow)).TryCast<NativeAction>();
            if (callback is null)
                throw new InvalidOperationException("Unable to bind the native tool window action.");
            if (button.OnClicked is not null)
                return;
            _open = callback;
            button.OnClicked += callback;
            if (button.OnClicked is null)
                throw new InvalidOperationException("Native tool button registration failed.");
            MelonLogger.Msg("ReplayTool: missing tool button handler restored using the game UI.");
            return;
        }
    }

    private void CheckWindow()
    {
        if (_window != null && _window.isActiveAndEnabled)
            return;
        CloseWindow();
        foreach (var obj in UnityObject.FindObjectsOfType(Il2CppType.Of<TestingGroundWindow>()))
        {
            var window = obj?.TryCast<TestingGroundWindow>();
            if (window == null || !window.isActiveAndEnabled)
                continue;
            var start = window.StartFightButton;
            var change = window.SwitchPlayerButton;
            if (start == null || change == null)
                continue;
            _window = window;
            MelonLogger.Msg("ReplayTool: testing ground window visible.");
            if (start.OnClicked is null && change.OnClicked is null)
            {
                _owned = new TestingGroundWindowMediator(window);
                _owned.OnRegister();
                MelonLogger.Msg("ReplayTool: registered game window controls.");
            }
            return;
        }
    }

    private void CloseWindow()
    {
        var owned = _owned;
        _window = null;
        _owned = null;
        if (owned is not null && !owned.WasCollected)
            owned.OnRemove();
    }

    private void Unbind()
    {
        var button = _button;
        var callback = _open;
        _open = null;
        _button = null;
        if (button != null && callback is not null && button.OnClicked is not null)
            button.OnClicked -= callback;
    }

    internal void Reset()
    {
        _active = _failed = false;
        try { Unbind(); }
        catch (Exception ex) { MelonLogger.Error($"ReplayTool: button cleanup failed: {ex}"); }
        try { CloseWindow(); }
        catch (Exception ex) { MelonLogger.Error($"ReplayTool: window cleanup failed: {ex}"); }
    }
}
#endif
