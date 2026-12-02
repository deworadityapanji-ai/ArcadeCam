#nullable enable

namespace ArcadeCam.Helpers;

internal sealed class CameraRigRecoveryGate
{
    private object? _camera, _state, _unit;
    private string? _suspect;
    private float _suspectSince;
    private float _nextRecovery;

    internal static bool LostTrackingCockpit(bool trackingView, bool livingAircraft, bool cockpitMissing) =>
        trackingView && livingAircraft && cockpitMissing;

    internal void ResetPending() => _suspect = null;

    internal void ObserveContext(object? camera, object? state, object? unit)
    {
        if (ReferenceEquals(camera, _camera) && ReferenceEquals(state, _state) && ReferenceEquals(unit, _unit)) return;
        _camera = camera;
        _state = state;
        _unit = unit;
        _suspect = null;
    }

    internal bool Allow(float now, bool active, string? reason, bool hardInvalid, float debounceSeconds = 0.5f)
    {
        if (!active || reason == null)
        {
            _suspect = null;
            return false;
        }

        if (!hardInvalid && _suspect != reason)
        {
            _suspect = reason;
            _suspectSince = now;
        }

        if (now < _nextRecovery || (!hardInvalid && now - _suspectSince < debounceSeconds)) return false;
        _suspect = null;
        _nextRecovery = now + 1f;
        return true;
    }
}
