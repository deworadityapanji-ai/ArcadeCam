using UnityEngine;

namespace ArcadeCam.Helpers;

internal sealed class HudViewLook
{
    private readonly CenteringInputState _centering = new();
    private Vector2 _manualTarget;
    private Vector2 _manual;
    private Vector2 _head;

    internal Vector2 Advance(Vector2 manualDelta, bool moving, Vector2 headTarget, bool inputAllowed,
        float strength, float delay, float dt, float blend)
    {
        if (inputAllowed) _manualTarget = Clamp(_manualTarget + CameraPoseMath.Safe(manualDelta));

        strength = CameraPoseMath.Safe(strength);
        delay = CameraPoseMath.Safe(delay);
        dt = CameraPoseMath.Safe(dt);
        blend = CameraPoseMath.Safe(blend, 1f);

        var center = _centering.Read(CenteringBehavior.OnInputRelease, inputAllowed, false,
            moving, strength, delay, dt);
        if (center == CenteringAction.Snap)
            _manualTarget = _manual = Vector2.zero;
        else if (center == CenteringAction.Pull)
            _manualTarget = new Vector2(CameraCentering.Decay(_manualTarget.x, strength, dt),
                CameraCentering.Decay(_manualTarget.y, strength, dt));

        _manual = Clamp(Vector2.Lerp(_manual, _manualTarget, blend));
        _head = Clamp(Vector2.Lerp(_head, inputAllowed ? Clamp(headTarget) : Vector2.zero, blend));
        return Clamp(_manual + _head);
    }

    // Use the native cockpit limits, including for combined manual and tracker angles.
    private static Vector2 Clamp(Vector2 look) =>
        new Vector2(Mathf.Clamp(CameraPoseMath.Safe(look.x), -165f, 165f),
            Mathf.Clamp(CameraPoseMath.Safe(look.y), -65f, 65f));

    internal void ResetManual()
    {
        _manualTarget = _manual = Vector2.zero;
        _centering.Reset();
    }

    internal void Reset()
    {
        ResetManual();
        _head = Vector2.zero;
    }
}
