using System;
using System.Collections;
using System.Collections.Generic;

namespace MelonLoader.Support;

// ReplayTool yields frames, other managed iterators and scaled Unity waits.
// Keep the original enumerator as the token, including work queued at startup.
internal sealed class ReplayCoroutines
{
    private sealed class Routine
    {
        internal readonly IEnumerator Token;
        internal readonly Stack<IEnumerator> Stack = new();
        internal float ResumeAt = float.NegativeInfinity;
        internal bool Cancelled;

        internal Routine(IEnumerator token)
        {
            Token = token;
            Stack.Push(token);
        }

        internal void Drain()
        {
            while (Stack.TryPop(out var item))
                (item as IDisposable)?.Dispose();
        }
    }

    private readonly List<Routine> _running = new();
    private readonly Func<object, float> _delay;
    private readonly Action<Exception> _error;

    internal ReplayCoroutines(Func<object, float> delay, Action<Exception> error)
    {
        _delay = delay;
        _error = error;
    }

    internal void Start(IEnumerator item)
    {
        if (item == null)
            throw new ArgumentNullException(nameof(item));
        _running.Add(new Routine(item));
    }

    internal void Stop(object token)
    {
        foreach (var item in _running)
            if (ReferenceEquals(item.Token, token))
                item.Cancelled = true;
    }

    internal void Advance(float time)
    {
        // Nested Start calls schedule work for the next tick.
        int count = _running.Count;
        for (int i = 0; i < count; i++)
        {
            var item = _running[i];
            try
            {
                if (!item.Cancelled && time >= item.ResumeAt)
                {
                    while (!item.Cancelled && item.Stack.TryPeek(out var top))
                    {
                        if (!top.MoveNext())
                        {
                            item.Stack.Pop();
                            (top as IDisposable)?.Dispose();
                            continue;
                        }
                        object value = top.Current;
                        if (value is IEnumerator nested)
                        {
                            item.Stack.Push(nested);
                            continue;
                        }
                        item.ResumeAt = time + (value == null ? 0 : _delay(value));
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                item.Cancelled = true;
                _error(ex);
            }
            if (item.Cancelled)
            {
                try { item.Drain(); }
                catch (Exception ex) { _error(ex); }
            }
        }
        _running.RemoveAll(item => item.Stack.Count == 0);
    }
}
