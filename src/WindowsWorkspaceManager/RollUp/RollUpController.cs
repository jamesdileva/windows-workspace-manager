using Microsoft.UI.Xaml;
using WindowsWorkspaceManager.Core.RollUp;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.RollUp;

/// <summary>
/// App-side roll-up owner: toggle entry point + hover-peek timer.
/// The timer (100ms cursor sampling) runs **only while at least one window
/// is rolled** — there is no WinEvent for mouse hover, and gated sampling
/// keeps the idle daemon at zero periodic cost. Expands the rolled window
/// under the cursor, collapses it when the cursor leaves.
/// </summary>
public sealed class RollUpController : IDisposable
{
    private readonly RollUpService _service = new();
    private readonly DispatcherTimer _peekTimer;
    private nint _peekHandle;

    public RollUpController()
    {
        _peekTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _peekTimer.Tick += OnPeekTick;
    }

    public bool IsRolled(nint handle) => _service.IsRolled(handle);

    public bool Toggle(nint handle)
    {
        var ok = _service.Toggle(handle);
        if (_service.RolledCount > 0)
            _peekTimer.Start();
        else
        {
            _peekTimer.Stop();
            _peekHandle = 0;
        }
        return ok;
    }

    public void Sync(nint handle) => _service.SyncFromLocationChange(handle);

    public void Forget(nint handle)
    {
        if (_peekHandle == handle) _peekHandle = 0;
        _service.Forget(handle);
        if (_service.RolledCount == 0) _peekTimer.Stop();
    }

    public void Dispose()
    {
        _peekTimer.Stop();
        _service.RestoreAll();
        _peekHandle = 0;
    }

    private void OnPeekTick(object? sender, object e)
    {
        if (_service.RolledCount == 0)
        {
            _peekTimer.Stop();
            return;
        }

        var (x, y) = WindowQueries.GetCursorPosition();
        if (x < 0) return;

        var target = _service.GetRolledHandleAt(x, y);
        if (target == _peekHandle) return;

        if (_peekHandle != 0)
        {
            _service.TryPeekCollapse(_peekHandle);
            _peekHandle = 0;
        }
        if (target != 0 && _service.TryPeekExpand(target))
        {
            _peekHandle = target;
        }
    }
}
