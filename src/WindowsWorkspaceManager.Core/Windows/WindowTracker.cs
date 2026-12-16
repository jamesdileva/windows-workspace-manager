using Windows.Win32;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>
/// Event-driven window tracking via <c>SetWinEventHook</c> — no polling
/// (docs/architecture/03). Install on the UI thread (which pumps messages);
/// callbacks therefore arrive on that thread and may touch UI state directly.
/// Hooks are always removed by <see cref="Dispose"/>. The delegate is rooted
/// in a field for the lifetime of the hooks (a collected callback = crash).
/// </summary>
public sealed class WindowTracker : IDisposable
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_OBJECT_DESTROY = 0x8001;
    private const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
    private const uint EVENT_OBJECT_CREATE = 0x8000;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const int OBJID_WINDOW = 0;

    private readonly WINEVENTPROC _callback; // rooted: must outlive the hooks
    private HWINEVENTHOOK _foregroundHook;
    private HWINEVENTHOOK _destroyHook;
    private HWINEVENTHOOK _locationHook;
    private HWINEVENTHOOK _createHook;
    private bool _started;

    public WindowTracker()
    {
        _callback = OnWinEvent;
    }

    /// <summary>Raised when the foreground window changes. Arg: window handle.</summary>
    public event Action<nint>? ForegroundChanged;

    /// <summary>Raised when a tracked top-level window is destroyed. Arg: window handle.</summary>
    public event Action<nint>? WindowDestroyed;

    /// <summary>Raised when a window moves/resizes. Arg: window handle.</summary>
    public event Action<nint>? WindowLocationChanged;

    /// <summary>Raised when a window is created (workspace restore waits on this). Arg: window handle.</summary>
    public event Action<nint>? WindowCreated;

    public void Start()
    {
        if (_started) return;
        _foregroundHook = PInvoke.SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, default(HMODULE), _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        _destroyHook = PInvoke.SetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_DESTROY, default(HMODULE), _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        _locationHook = PInvoke.SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE, default(HMODULE), _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        _createHook = PInvoke.SetWinEventHook(EVENT_OBJECT_CREATE, EVENT_OBJECT_CREATE, default(HMODULE), _callback, 0, 0, WINEVENT_OUTOFCONTEXT);

        if (_foregroundHook.IsNull || _destroyHook.IsNull || _locationHook.IsNull || _createHook.IsNull)
        {
            Stop();
            throw new InvalidOperationException("SetWinEventHook failed; window tracking unavailable.");
        }
        _started = true;
    }

    public void Stop()
    {
        if (!_foregroundHook.IsNull) { _ = PInvoke.UnhookWinEvent(_foregroundHook); _foregroundHook = default; }
        if (!_destroyHook.IsNull) { _ = PInvoke.UnhookWinEvent(_destroyHook); _destroyHook = default; }
        if (!_locationHook.IsNull) { _ = PInvoke.UnhookWinEvent(_locationHook); _locationHook = default; }
        if (!_createHook.IsNull) { _ = PInvoke.UnhookWinEvent(_createHook); _createHook = default; }
        _started = false;
    }

    public void Dispose() => Stop();

    private unsafe void OnWinEvent(HWINEVENTHOOK hook, uint eventType, HWND hwnd, int idObject, int idChild, uint idEventThread, uint dwmsEventTime)
    {
        if (idObject != OBJID_WINDOW || hwnd.IsNull) return;
        var handle = (nint)hwnd.Value;
        try
        {
            switch (eventType)
            {
                case EVENT_SYSTEM_FOREGROUND: ForegroundChanged?.Invoke(handle); break;
                case EVENT_OBJECT_DESTROY: WindowDestroyed?.Invoke(handle); break;
                case EVENT_OBJECT_LOCATIONCHANGE: WindowLocationChanged?.Invoke(handle); break;
                case EVENT_OBJECT_CREATE: WindowCreated?.Invoke(handle); break;
            }
        }
        catch
        {
            // A throwing subscriber must never take down the hook callback
            // (exceptions escaping a WinEvent callback terminate the process).
        }
    }
}
