using AionDpsMeter.UI.Pages.PlayerDetails;
using AionDpsMeter.UI.ViewModels;
using Microsoft.AspNetCore.Components.WebView.Wpf;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace AionDpsMeter.UI;

public partial class PlayerDetailsWindow : Window
{
    private bool closing;
    private bool closed;
    private bool disposed;

    public PlayerDetailsWindow()
    {
        InitializeComponent();
        WebView.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(PlayerDetailsPage),
            Parameters = new Dictionary<string, object?> { [nameof(PlayerDetailsPage.Host)] = this }
        });
        WebView.Services = App.AppHost.Services;
        WebView.BlazorWebViewInitialized += (_, e) =>
            e.WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
    }

    protected override async void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (disposed || e.Cancel) return;

      
        e.Cancel = true;
        if (closing) return;
        closing = true;
        (DataContext as PlayerDetailsViewModel)?.Dispose();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        if (closed) return;
      
        WebView.RootComponents.RemoveAt(0);
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        if (closed) return;
        await WebView.DisposeAsync();
        disposed = true;
        if (!closed) Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        // WPF can close owned windows without raising their Closing event.
        closed = true;
        if (!closing) (DataContext as PlayerDetailsViewModel)?.Dispose();
        base.OnClosed(e);
    }
}
