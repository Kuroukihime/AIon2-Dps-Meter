using AionDpsMeter.Core.Models;
using AionDpsMeter.UI.Pages.PlayerDetails;
using AionDpsMeter.UI.ViewModels;
using AionDpsMeter.UI.ViewModels.History;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using AionDpsMeter.Services.Services.Entity;
using AionDpsMeter.Services.Services.Session;

namespace AionDpsMeter.Tests;

public sealed class SkillTimelineTests
{
    private static readonly DateTime Start = new(2026, 1, 1);

    private static PlayerDamage Hit(int ms, byte? uid, bool dot = false) => new()
    {
        SourceEntity = new Player { Id = 42 },
        TargetEntity = new Mob { Id = 77 },
        Skill = new Skill { Id = 1 },
        DateTime = Start.AddMilliseconds(ms),
        SkillActionUid = uid,
        AttackSpeed = dot ? null : 12.3,
        Damage = 100,
        MultihitCunt = 2,
        MultihitDamage = 25,
        IsDot = dot
    };

    [Fact]
    public void CastsIgnoreTicksAndUseActiveBuffsAtEachHit()
    {
        var buffs = new BuffEventManager();
        void Buff(int id, int ms, uint duration) => buffs.Add(new BuffEvent
        {
            EntityId = 42, BuffId = id, AppliedAt = Start.AddMilliseconds(ms), DurationMs = duration
        });
        Buff(1, -100, 200);
        Buff(1, 0, 150);
        Buff(2, 150, 100);
        var groups = SkillTimeline.Build(1,
            [Hit(150, 0), Hit(100, 1), Hit(75, null, true), Hit(50, 0), Hit(0, 0)],
            buffs.GetBuffEvents(42, Start, Start.AddMilliseconds(150)));
        Assert.Equal(4, groups.Count);
        Assert.Equal(2, groups[0].Hits.Count);
        Assert.Null(groups[1].Cast);
        Assert.Equal(2, groups[2].Cast);
        Assert.Equal(TimeSpan.FromMilliseconds(100), groups[2].Interval);
        Assert.Equal(TimeSpan.FromMilliseconds(50), groups[3].Interval);
        Assert.Equal(1, Assert.Single(groups[2].Hits[0].Buffs).BuffId);
        Assert.Equal(2, Assert.Single(groups[3].Hits[0].Buffs).BuffId);
    }

    [Fact]
    public void LegacyHitsAreVisibleWithoutInventedCasts()
    {
        var groups = SkillTimeline.Build(1, [Hit(1, null), Hit(0, null)], []);
        Assert.Equal(2, groups.Count);
        Assert.All(groups, g => Assert.Null(g.Cast));
    }

    [Fact]
    public async Task ExpandedHistoryRendersAllCastsAndHitDetails()
    {
        var settings = TestAppSettingsService.Create();
        var session = new TargetCombatSession(new Mob { Id = 77 }, Start, new EntityTracker(), settings);
        for (byte i = 0; i < 201; i++) session.AddDamage(Hit(i, i));
        session.ProcessBuffEvent(new BuffEvent
        {
            EntityId = 42, BuffId = 1, BuffName = "Focus", AppliedAt = Start, DurationMs = 100
        });
        var history = new HistorySessionViewModel(HistorySessionSnapshot.From(session), settings);
        using var model = PlayerDetailsViewModel.FromSnapshot(Assert.Single(history.Players), settings, "Dummy");
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(SkillOverview.Model)] = model,
                [nameof(SkillOverview.Skill)] = Assert.Single(model.Skills)
            });
            return (await renderer.RenderComponentAsync<SkillOverview>(parameters)).ToHtmlString();
        });
        Assert.Contains("Cast 201", html);
        Assert.Contains($"{12.3:0.#}%", html);
        Assert.Contains("Focus", html);
        Assert.DoesNotContain("2 extra", html);
    }

    [Fact]
    public void SummonTransferKeepsSpeedAndMultihitAmounts()
    {
        var hit = Hit(0, 1);
        var session = new TargetCombatSession(hit.TargetEntity, Start, new EntityTracker(), TestAppSettingsService.Create());
        session.AddDamage(hit);
        Assert.Equal(1, session.TransferSummonDamage(42, 43));
        var transferred = Assert.Single(session.GetCombatLog(43));
        Assert.Equal(12.3, transferred.AttackSpeed);
        Assert.Equal(hit.MultihitDamage, transferred.MultihitDamage);
    }
}
