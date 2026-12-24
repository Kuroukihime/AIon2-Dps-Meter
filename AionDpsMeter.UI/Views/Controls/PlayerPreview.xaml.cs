using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AionDpsMeter.UI.Pages;
using AionDpsMeter.UI.ViewModels;
using Microsoft.AspNetCore.Components.WebView.Wpf;

namespace AionDpsMeter.UI.Views.Controls;

public partial class PlayerPreview : Popup, IAsyncDisposable
{
    internal PlayerPreviewViewModel? Model { get; private set; }
    internal event Action? Updated;
    private readonly DispatcherTimer timer = new();
    private PlayerRenderState? player;
    private MainDpsViewModel? meter;

    public PlayerPreview(IServiceProvider services)
    {
        InitializeComponent();
        WebView.BlazorWebViewInitialized += (_, e) =>
            e.WebView.DefaultBackgroundColor = System.Drawing.Color.Transparent;
        WebView.RootComponents.Add(new RootComponent
        {
            Selector = "#app",
            ComponentType = typeof(PlayerPreviewPage),
            Parameters = new Dictionary<string, object?> { [nameof(PlayerPreviewPage.Host)] = this }
        });
        WebView.Services = services;
        timer.Tick += (_, _) => RefreshPreview();
        CustomPopupPlacementCallback = (size, target, _) =>
        [
            new(new Point(target.Width + 6, 0), PopupPrimaryAxis.Vertical),
            new(new Point(-size.Width - 6, 0), PopupPrimaryAxis.Vertical),
            new(new Point(0, target.Height + 6), PopupPrimaryAxis.Horizontal),
            new(new Point(0, -size.Height - 6), PopupPrimaryAxis.Horizontal)
        ];
    }

    internal void BeginHover(PlayerRenderState row, MainDpsViewModel model)
    {
        HidePreview();
        player = row;
        meter = model;
        timer.Interval = TimeSpan.FromMilliseconds(300);
        timer.Start();
    }

    internal void HidePreview()
    {
        timer.Stop();
        IsOpen = false;
        if (Model != null)
        {
            Model = null;
            Updated?.Invoke();
        }
        player = null;
        meter = null;
    }

    private void RefreshPreview()
    {
        if (player == null || meter == null || !meter.Players.Contains(player) ||
            !PlacementTarget.IsVisible ||
            !new Rect(PlacementTarget.RenderSize).Contains(Mouse.GetPosition(PlacementTarget)))
        {
            HidePreview();
            return;
        }

        var preview = meter.GetPlayerPreview(player);
        if (preview == null)
        {
            HidePreview();
            return;
        }

        // Match the fixed header, padding and row heights in PlayerPreviewPage.razor.css.
        WebView.Height = 141 + 24 * preview.Skills.Length;
        Model = preview;
        Updated?.Invoke();
        if (!IsOpen)
        {
            IsOpen = true;
            timer.Interval = TimeSpan.FromMilliseconds(750);
        }
    }

    public async ValueTask DisposeAsync()
    {
        HidePreview();
        await WebView.DisposeAsync();
    }
}
