using System.Windows;
using AionDpsMeter.UI.Services.Windowing;

namespace AionDpsMeter.Tests;

public class HotkeyWindowVisibilityTests
{
    [Fact]
    public async Task ToggleRestoresOnlyPreviouslyVisibleOpenEnabledWindows()
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                ExerciseToggle();
                result.SetResult();
            }
            catch (Exception ex) { result.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await result.Task;
    }

    private static void ExerciseToggle()
    {
        var visibility = new HotkeyWindowVisibility();
        var windows = new List<Window>();
        Window CreateWindow(bool taskbar = false)
        {
            var window = new Window
            {
                WindowStyle = WindowStyle.None, AllowsTransparency = true,
                ShowInTaskbar = taskbar, ShowActivated = false, Opacity = 0,
                Width = 32, Height = 32, Left = 120, Top = 140
            };
            windows.Add(window);
            window.Show();
            return window;
        }

        try
        {
            var main = CreateWindow(taskbar: true);
            var settings = CreateWindow(taskbar: true);
            settings.Owner = main;
            main.StateChanged += (_, _) =>
            {
                if (main.WindowState != WindowState.Minimized)
                    visibility.Restore(windows, _ => true);
            };
            var buff = CreateWindow();
            var disabled = CreateWindow();
            var closed = CreateWindow();
            var hidden = CreateWindow();
            hidden.Hide();
            main.ShowActivated = true;
            var position = (buff.Left, buff.Top);
            visibility.Toggle(main, windows, _ => true);
            Assert.Equal(WindowState.Minimized, main.WindowState);
            Assert.Equal(WindowState.Minimized, settings.WindowState);
            Assert.True(main.IsVisible);
            Assert.All(windows.Where(w => !w.ShowInTaskbar), w =>
            {
                Assert.False(w.IsVisible);
                Assert.Equal(WindowState.Normal, w.WindowState);
            });
            closed.Close();
            windows.Remove(closed);
            visibility.Toggle(main, windows, w => w != disabled);
            Assert.Equal(WindowState.Normal, main.WindowState);
            Assert.Equal(WindowState.Normal, settings.WindowState);
            Assert.True(main.ShowActivated);
            Assert.True(buff.IsVisible);
            Assert.False(buff.ShowActivated);
            Assert.Equal(position, (buff.Left, buff.Top));
            Assert.False(disabled.IsVisible);
            Assert.False(hidden.IsVisible);

            visibility.Toggle(main, windows, _ => true);
            Assert.False(buff.IsVisible);
            main.WindowState = WindowState.Normal; // Restore from the taskbar.
            Assert.Equal(WindowState.Normal, settings.WindowState);
            Assert.True(buff.IsVisible);
            Assert.False(disabled.IsVisible);
        }
        finally
        {
            foreach (var window in Enumerable.Reverse(windows)) window.Close();
        }
    }
}
