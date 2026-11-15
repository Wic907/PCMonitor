namespace PCMonitor.Services;

/// <summary>
/// Immutable visibility configuration for the main window, taskbar button, and system tray icon.
/// </summary>
public sealed record WindowVisibilityState(
    bool IsWindowVisible,
    bool ShowInTaskbar,
    bool ShowTrayIcon,
    bool HideToTrayOnMinimize);

/// <summary>
/// UI target updated by <see cref="WindowVisibilityController"/>.
/// </summary>
public interface IWindowVisibilityTarget
{
    void ApplyVisibility(WindowVisibilityState state);
}

/// <summary>
/// Manages showing and hiding the taskbar button, system tray icon, and main window
/// while guaranteeing the application never becomes unreachable (hidden window without tray icon).
/// </summary>
public sealed class WindowVisibilityController
{
    private readonly IWindowVisibilityTarget _target;
    private WindowVisibilityState _state;

    public WindowVisibilityController(
        IWindowVisibilityTarget target,
        WindowVisibilityState? initialState = null)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _state = Normalize(initialState ?? new WindowVisibilityState(
            IsWindowVisible: true,
            ShowInTaskbar: true,
            ShowTrayIcon: true,
            HideToTrayOnMinimize: true));
    }

    public WindowVisibilityState State => _state;

    public void Initialize() => _target.ApplyVisibility(_state);

    public WindowVisibilityState SetTaskbarIconVisible(bool visible)
    {
        // Keep tray icon active if taskbar button is hidden so the app stays accessible.
        bool showTray = visible ? _state.ShowTrayIcon : true;
        return Commit(_state with
        {
            ShowInTaskbar = visible,
            ShowTrayIcon = showTray
        });
    }

    public WindowVisibilityState ToggleTaskbarIcon() =>
        SetTaskbarIconVisible(!_state.ShowInTaskbar);

    public WindowVisibilityState SetTrayIconVisible(bool visible)
    {
        bool showWindow = visible ? _state.IsWindowVisible : true;
        bool showTaskbar = visible ? _state.ShowInTaskbar : true;

        return Commit(_state with
        {
            ShowTrayIcon = visible,
            IsWindowVisible = showWindow,
            ShowInTaskbar = showTaskbar
        });
    }

    public WindowVisibilityState SetHideToTrayOnMinimize(bool enabled) =>
        Commit(_state with { HideToTrayOnMinimize = enabled });

    public WindowVisibilityState HideWindowToTray() =>
        Commit(_state with
        {
            IsWindowVisible = false,
            ShowTrayIcon = true
        });

    public WindowVisibilityState ShowWindow() =>
        Commit(_state with { IsWindowVisible = true });

    public WindowVisibilityState ToggleWindow() =>
        _state.IsWindowVisible ? HideWindowToTray() : ShowWindow();

    private WindowVisibilityState Commit(WindowVisibilityState nextState)
    {
        _state = Normalize(nextState);
        _target.ApplyVisibility(_state);
        return _state;
    }

    private static WindowVisibilityState Normalize(WindowVisibilityState candidate)
    {
        // Prevent an unreachable state where both window and tray icon are hidden.
        bool showTray = candidate.ShowTrayIcon || !candidate.IsWindowVisible || !candidate.ShowInTaskbar;
        return candidate with { ShowTrayIcon = showTray };
    }
}
