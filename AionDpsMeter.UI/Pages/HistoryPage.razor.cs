using AionDpsMeter.Core.Windowing;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.UI.Services.Windowing;
using AionDpsMeter.UI.ViewModels.History;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace AionDpsMeter.UI.Pages;

public partial class HistoryPage(CombatSessionManager sessions, IWindowManagerService windows,
    ILogger<HistoryPage> logger) : IDisposable
{
    [Parameter, EditorRequired] public BlazorWindow Host { get; set; } = null!;

    private const int PageSize = 50;
    private readonly List<HistoryEntryViewModel> tabs = [];
    private readonly Dictionary<PlayerDetailsWindow, Guid> details = [];
    private List<HistoryEntryViewModel> rows = [];
    private HistoryEntryViewModel? preview;
    private Guid? selected;
    private HistoryEntryViewModel? Overview => preview ?? tabs.Find(t => t.SessionId == selected) ?? rows.FirstOrDefault();
    private string search = "";
    private DateTime? from, to;
    private int page = 1, total, request;
    private int Pages => Math.Max(1, (total + PageSize - 1) / PageSize);
    private bool loading;
    private bool resetOnOpen;
    private string? error;

    private void CloseHistory()
    {
        // As in Settings, keep the singleton alive while Blazor finishes the click callback.
        windows.Hide(WindowKey.History);
        resetOnOpen = true;
        CloseDetails();
        request++;
        tabs.Clear();
        rows.Clear();
        preview = null;
        selected = null;
        search = "";
        from = to = null;
        page = 1;
        total = 0;
        error = null;
        loading = false;
    }

    protected override Task OnInitializedAsync()
    {
        Host.Activated += Activated;
        return Reset();
    }

    private void Activated(object? sender, EventArgs e) => _ = InvokeAsync(async () =>
    {
        // Resolve Today on reopen, even if the hidden window crossed midnight.
        if (resetOnOpen)
        {
            resetOnOpen = false;
            await Reset();
        }
        else
            await Load(page);
        StateHasChanged();
    });

    public void Dispose()
    {
        Host.Activated -= Activated;
        request++;
    }

    private Task Range(int days)
    {
        from = days == 0 ? null : DateTime.Today.AddDays(1 - days);
        to = null;
        return Load(1);
    }

    private Task Reset()
    {
        search = "";
        return Range(1);
    }

    private async Task Load(int number, bool debounce = false)
    {
        var id = ++request;
        preview = null;
        error = null;
        if (from > to)
        {
            error = "Choose an end date on or after the start date.";
            loading = false;
            return;
        }

        loading = true;
        try
        {
            if (debounce) await Task.Delay(250);
            if (id != request) return;
            var query = new HistorySessionQuery
            {
                DateFrom = from,
                DateTo = to is { } end && end < DateTime.MaxValue.Date ? end.AddDays(1).AddTicks(-1) : null,
                BossNameContains = search.Trim(),
                PageNumber = number,
                PageSize = PageSize
            };
            var result = await Task.Run(() => sessions.GetHistoryPage(query));
            if (id != request) return;
            total = result.TotalCount;
            if (number > Pages)
            {
                await Load(Pages);
                return;
            }
            page = number;
            preview = null;
            rows = result.Items.Select(x => new HistoryEntryViewModel(x)).ToList();
            for (var i = 0; i < tabs.Count; i++)
                tabs[i] = rows.Find(r => r.SessionId == tabs[i].SessionId) ?? tabs[i];
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to read combat history");
            if (id == request) error = "Couldn’t load history. Try Refresh.";
        }
        finally
        {
            if (id == request) loading = false;
        }
    }

    private void Open(HistoryEntryViewModel row)
    {
        preview = null;
        selected = row.SessionId;
        if (!tabs.Any(t => t.SessionId == selected))
            tabs.Insert(0, row);
    }

    private void CloseTab(HistoryEntryViewModel row)
    {
        var index = tabs.IndexOf(row);
        tabs.RemoveAt(index);
        CloseDetails(row.SessionId);
        if (row.SessionId == selected)
            selected = tabs.Count == 0 ? null : tabs[Math.Min(index, tabs.Count - 1)].SessionId;
    }

    private void ShowDetails(HistoryEntryViewModel entry, PlayerDetailsWindow window)
    {
        // Opening a player directly from the initial preview also pins its session.
        Open(entry);
        window.Owner = Host;
        window.Show();
        details.Add(window, entry.SessionId);
        window.Closed += (_, _) => details.Remove(window);
    }

    private void CloseDetails(Guid? sessionId = null)
    {
        // Closed removes the entry once the details WebView finishes disposing.
        foreach (var (window, id) in details.ToArray())
            if (sessionId == null || id == sessionId)
                window.Close();
    }
}
