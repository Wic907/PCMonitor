using PCMonitor.Services;
using Xunit;

namespace PCMonitor.Tests;

public sealed class WindowVisibilityControllerTests
{
    [Fact]
    public void SetTaskbarIconVisible_False_KeepsTrayIconEnabled()
    {
        var target = new RecordingTarget();
        var controller = new WindowVisibilityController(target);

        var state = controller.SetTaskbarIconVisible(false);

        Assert.False(state.ShowInTaskbar);
        Assert.True(state.ShowTrayIcon);
        Assert.Equal(state, target.LastState);
    }

    [Fact]
    public void SetTrayIconVisible_False_RestoresWindowAndTaskbarToStayReachable()
    {
        var target = new RecordingTarget();
        var controller = new WindowVisibilityController(target);
        controller.HideWindowToTray();
        controller.SetTaskbarIconVisible(false);

        var state = controller.SetTrayIconVisible(false);

        Assert.False(state.ShowTrayIcon);
        Assert.True(state.IsWindowVisible);
        Assert.True(state.ShowInTaskbar);
    }

    [Fact]
    public void ToggleWindow_HidesToTrayAndRestoresWindow()
    {
        var target = new RecordingTarget();
        var controller = new WindowVisibilityController(target);

        var hidden = controller.ToggleWindow();
        Assert.False(hidden.IsWindowVisible);
        Assert.True(hidden.ShowTrayIcon);

        var shown = controller.ToggleWindow();
        Assert.True(shown.IsWindowVisible);
    }

    private sealed class RecordingTarget : IWindowVisibilityTarget
    {
        public WindowVisibilityState? LastState { get; private set; }

        public void ApplyVisibility(WindowVisibilityState state) => LastState = state;
    }
}
