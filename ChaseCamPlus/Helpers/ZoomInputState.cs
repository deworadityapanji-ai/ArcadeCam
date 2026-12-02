namespace ArcadeCam.Helpers;

public enum ZoomMode { Hold, Toggle }

internal sealed class ZoomInputState
{
    private bool _active;
    private bool _waitForRelease;
    private bool _uiWasOpen;
    private ZoomMode _mode;

    internal void Reset()
    {
        _active = _waitForRelease = _uiWasOpen = false;
        _mode = default;
    }

    internal bool Read(bool allowed, bool held, bool pressed, ZoomMode mode,
        bool uiOpen = false, bool mouseOverUi = false)
    {
        // A map click can close the map before the camera gets to read the button.
        bool uiJustClosed = _uiWasOpen && !uiOpen;
        _uiWasOpen = uiOpen;
        if (!allowed || uiOpen || uiJustClosed || mode != _mode)
        {
            _mode = mode;
            _active = false;
            _waitForRelease = held;
            return false;
        }

        if (!held)
        {
            _waitForRelease = false;
            if (mode == ZoomMode.Hold) _active = false;
        }
        if (pressed && !_waitForRelease)
        {
            if (mouseOverUi)
                _waitForRelease = held;
            else
                _active = mode == ZoomMode.Hold ? held : !_active;
        }
        return _active;
    }
}
