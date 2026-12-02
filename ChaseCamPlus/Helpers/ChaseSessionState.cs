#nullable enable

using System.Collections.Generic;

namespace ArcadeCam.Helpers;

internal sealed class ChaseSessionState
{
    private int _entry = 1;
    private readonly Queue<float> _recoveries = new();
    private object? _camera;
    private int _scene;

    internal int Entry => _entry;
    internal void Advance() => _entry++;
    internal bool CanApply(int entry, bool stockRan) => stockRan && entry != 0 && entry == _entry;

    // Preserve the history through view and aircraft changes, but not a new scene.
    internal bool RecordRecovery(object camera, int scene, float now)
    {
        if (!ReferenceEquals(camera, _camera) || scene != _scene)
        {
            _camera = camera;
            _scene = scene;
            _recoveries.Clear();
        }
        while (_recoveries.Count > 0 && now - _recoveries.Peek() > 10f) _recoveries.Dequeue();
        _recoveries.Enqueue(now);
        if (_recoveries.Count < 4) return false;
        _recoveries.Clear();
        return true;
    }
}

// Harmony calls are synchronous. A scope from a previous Unity frame cannot
// still own the rig, and a late finalizer must not close a newer scope.
internal sealed class CameraFrameScope
{
    private int _frame = -1;
    private int _next;
    private readonly HashSet<int> _open = new();

    internal bool Active(int frame)
    {
        if (_frame != frame)
        {
            _frame = frame;
            _open.Clear();
        }
        return _open.Count != 0;
    }

    internal int Begin(int frame)
    {
        Active(frame);
        int token = ++_next;
        _open.Add(token);
        return token;
    }

    internal bool End(int token) => _open.Remove(token) && _open.Count == 0;
}

internal sealed class HudCycleInputGate
{
    private object? _camera;
    private int _frame = -1;

    internal bool Switched(object camera, int frame) => ReferenceEquals(camera, _camera) && frame == _frame;

    internal void Mark(object camera, int frame)
    {
        _camera = camera;
        _frame = frame;
    }
}
