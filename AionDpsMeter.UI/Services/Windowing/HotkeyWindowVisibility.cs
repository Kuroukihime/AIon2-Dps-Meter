using System.Windows;

namespace AionDpsMeter.UI.Services.Windowing;

public sealed class HotkeyWindowVisibility
{
    private record Entry(Window Window, WindowState State, bool Minimize);
    private List<Entry>? _hidden;

    public void Toggle(Window main, IEnumerable<Window> openWindows, Predicate<Window> canRestore)
    {
        if (_hidden is not null)
        {
            Restore(openWindows, canRestore);
            return;
        }

        if (main.WindowState == WindowState.Minimized)
        {
            main.WindowState = WindowState.Normal;
            return;
        }

        // Snapshot before minimizing owners, which can affect their owned windows.
        _hidden = openWindows
            .Where(w => w.IsVisible && w.WindowState != WindowState.Minimized)
            .OrderBy(w => w.Owner is null ? 0 : 1)
            .Select(w => new Entry(w, w.WindowState, w.ShowInTaskbar))
            .ToList();
        foreach (var entry in Enumerable.Reverse(_hidden))
        {
            if (entry.Minimize)
                entry.Window.WindowState = WindowState.Minimized;
            else
                entry.Window.Hide();
        }
    }

    public void Restore(IEnumerable<Window> openWindows, Predicate<Window> canRestore)
    {
        if (_hidden is null) return;

        var stillOpen = openWindows.ToHashSet();
        var restore = _hidden;
        // Changing the main window state also triggers the taskbar restore handler.
        _hidden = null;
        foreach (var entry in restore)
        {
            var window = entry.Window;
            if (!stillOpen.Contains(window) || !canRestore(window)) continue;

            var activate = window.ShowActivated;
            try
            {
                window.ShowActivated = false;
                if (entry.Minimize)
                {
                    if (window.WindowState == WindowState.Minimized)
                        window.WindowState = entry.State;
                }
                else if (!window.IsVisible)
                {
                    window.Show();
                }
            }
            finally
            {
                window.ShowActivated = activate;
            }
        }
    }
}
