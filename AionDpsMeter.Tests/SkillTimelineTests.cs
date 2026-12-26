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

    private static PlayerDamage Hit(int ms, byte? uid, bool dot = false, int skill = 1, bool crit = false) => new()
    {
        SourceEntity = new Player { Id = 42 },
        TargetEntity = new Mob { Id = 77 },
        Skill = new Skill { Id = skill },
        IsCritical = crit,
        DateTime = Start.AddMilliseconds(ms),
        SkillActionUid = uid,
        AttackSpeed = dot ? null : 12.3,
        Damage = 100,
        MultihitCunt = 2,
        MultihitDamage = 25,
        IsDot = dot
    };

    [Theory]
    [InlineData(7000, 9000)]
    [InlineData(1000, 3000)]
    public void RefreshReplacesRemainingDurationAcrossCombatViews(int refreshMs, int expiryMs)
    {
        BuffEvent[] buffs =
        [
            new() { BuffId = 1, AppliedAt = Start, DurationMs = 7000 },
            new() { BuffId = 1, AppliedAt = Start.AddSeconds(2), DurationMs = (uint)refreshMs }
        ];
        PlayerDamage[] hits = [Hit(15000, null), Hit(expiryMs, null), Hit(expiryMs - 1, null), Hit(0, null)];

        var stats = Assert.Single(BuffStatisticsCalculator.ComputeBuffStats(buffs, Start, Start.AddSeconds(15)));
        Assert.Equal(expiryMs / 1000d, stats.EffectiveDurationSeconds);
        Assert.Equal(2, stats.ApplicationCount);

        var range = Assert.Single(GraphDataCalculator.Compute(hits, buffs).BuffTimeline);
        Assert.Equal(0, range.StartSec);
        Assert.Equal(expiryMs / 1000d, range.EndSec);
        Assert.Equal(2, range.Count);

        var groups = SkillTimeline.Build(hits, buffs);
        Assert.Same(buffs[1], Assert.Single(groups[1].Hits[0].Buffs));
        Assert.Empty(groups[2].Hits[0].Buffs);
    }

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
    public void SkillLogGroupsBySkillAndPreservesIntervalsAcrossFilters()
    {
        var settings = TestAppSettingsService.Create();
        var session = new TargetCombatSession(new Mob { Id = 77 }, Start, new EntityTracker(), settings);
        session.AddDamage(Hit(0, 0));
        session.AddDamage(Hit(100, 1));
        session.AddDamage(Hit(110, 1, skill: 2));
        session.AddDamage(Hit(120, 1, crit: true));
        session.AddDamage(Hit(130, null, dot: true));
        session.AddDamage(Hit(150, 2, crit: true));
        session.ProcessBuffEvent(new BuffEvent
        {
            EntityId = 42, BuffId = 7, BuffName = "Focus", AppliedAt = Start.AddMilliseconds(100), DurationMs = 20
        });
        var history = new HistorySessionViewModel(HistorySessionSnapshot.From(session), settings);
        using var model = PlayerDetailsViewModel.FromSnapshot(Assert.Single(history.Players), settings, "Dummy");

        var rows = model.LogRows;
        Assert.Equal(10, rows.Count);
        Assert.Null(rows[0].Interval);
        Assert.Equal(1, rows[0].Cast);
        Assert.Equal(Start, rows[1].Entry.DateTime);
        Assert.Empty(rows[1].Buffs);
        Assert.Equal(2, rows[2].HitCount);
        Assert.Equal(200, rows[2].Total);
        Assert.Equal(7, Assert.Single(rows[3].Buffs).BuffId);
        Assert.Equal(Start.AddMilliseconds(120), rows[4].Entry.DateTime);
        Assert.Empty(rows[4].Buffs);
        Assert.Equal(2, rows[5].Entry.SkillId);
        Assert.Equal(1, rows[5].Cast);
        Assert.Equal(TimeSpan.FromMilliseconds(10), rows[5].Interval);
        Assert.Equal(7, Assert.Single(rows[6].Buffs).BuffId);
        Assert.True(rows[7].Entry.Hit.IsDot);
        Assert.Equal(TimeSpan.FromMilliseconds(40), rows[8].Interval);

        model.FilterCriticalHits = true;
        Assert.Equal(4, model.LogRows.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(40), model.LogRows[2].Interval);
        Assert.Equal(2, model.LogRows[0].Cast);
        Assert.Equal(TimeSpan.FromMilliseconds(100), model.LogRows[0].Interval);
        Assert.Equal(12.3, model.LogRows[1].Entry.Hit.AttackSpeed);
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
        Assert.Contains("/images/detail-fallback.svg", html);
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
