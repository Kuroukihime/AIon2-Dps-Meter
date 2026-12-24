using AionDpsMeter.Core.Models;
using AionDpsMeter.UI.ViewModels;
using AionDpsMeter.Services.Services.Entity;
using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Services.Services.Session.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AionDpsMeter.Tests;

public sealed class CombatHistoryStoreTests
{
    [Fact]
    public void SaveAndGetSession_PreservesPlayerDamageSnapshot()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"combat-history-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            DefaultTimeout = 10,
        }.ToString();
        using var keepAliveConnection = new SqliteConnection(connectionString);
        keepAliveConnection.Open();

        var options = new DbContextOptionsBuilder<CombatHistoryDbContext>()
            .UseSqlite(connectionString)
            .Options;
        var dbContextFactory = new TestDbContextFactory(options);
        var store = new CombatHistoryStore(
            dbContextFactory,
            NullLogger<CombatHistoryStore>.Instance,
            TestAppSettingsService.Create());

        var sessionId = Guid.NewGuid();
        var now = DateTime.Now;
        store.Save(new HistorySessionSnapshot
        {
            SessionId = sessionId,
            TargetId = 77,
            TargetName = "Training Dummy",
            SessionStart = now.AddMinutes(-1),
            SessionEnd = now,
            State = SessionState.Completed,
            PlayerStats =
            [
                new PlayerStats
                {
                    PlayerId = 1,
                    PlayerName = "Player1",
                    IsIdentified = true,
                    TotalDamage = 240678147,
                },
            ],
        });
        store.FlushPendingSaves();

        var snapshot = store.GetSession(sessionId);
        var player = Assert.Single(Assert.IsType<HistorySessionSnapshot>(snapshot).PlayerStats);
        var row = Assert.Single(store.GetSessionPage(null, null, "dummy", 0, 10));

        Assert.Equal("Player1", player.PlayerName);
        Assert.Equal(240678147, player.TotalDamage);
        Assert.Equal(240678147, row.TotalDamage);
        Assert.Equal(sessionId, row.SessionId);
        Assert.Null(row.CurrentPlayerDps);

        store.Save(new HistorySessionSnapshot
        {
            SessionId = Guid.NewGuid(),
            TargetName = "Second Dummy",
            SessionStart = now,
            SessionEnd = now.AddMinutes(1),
            State = SessionState.Completed,
            PlayerStats =
            [
                player,
                new PlayerStats { PlayerId = 2, IsUser = true, IsIdentified = true, DamagePerSecond = 1234.5 },
            ],
        });
        store.FlushPendingSaves();

        var latest = Assert.Single(store.GetSessionPage(null, null, "dummy", 0, 1));
        Assert.Equal(1234.5, latest.CurrentPlayerDps);
        Assert.Equal(2, latest.PlayerStats.Count);
        Assert.Null(Assert.Single(store.GetSessionPage(null, null, "dummy", 1, 1)).CurrentPlayerDps);
    }

    [Fact]
    public void SkillCasts_CompareConsecutiveActionUidsPerSkill_AndLoadLegacyHistory()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var factory = new TestDbContextFactory(new DbContextOptionsBuilder<CombatHistoryDbContext>()
            .UseSqlite(connection).Options);
        var settings = TestAppSettingsService.Create();
        var store = new CombatHistoryStore(factory, NullLogger<CombatHistoryStore>.Instance, settings);
        var start = DateTime.Now.AddMinutes(-1);
        var target = new Mob { Id = 77 };
        var session = new TargetCombatSession(target, start, new EntityTracker(), settings);
        void Hit(int milliseconds, byte uid, int skill = 1, bool dot = false, int player = 42) =>
            session.AddDamage(new PlayerDamage
            {
                SourceEntity = new Player { Id = player }, TargetEntity = target,
                Skill = new Skill { Id = skill }, Damage = 100, IsDot = dot,
                AttackSpeed = dot ? null : 23.7, SkillActionUid = uid, DateTime = start.AddMilliseconds(milliseconds)
            });

        Hit(0, 255);
        Hit(100, 1, skill: 2);
        Hit(150, 255);
        Hit(220, 255);
        Hit(221, 0); // a new UID starts a cast immediately
        Hit(500, 33, dot: true);
        Hit(600, 33, skill: 3, dot: true);
        Hit(700, 0, player: 43);
        Hit(800, 0); // same cast even after a long gap
        Hit(1000, 255);
        Hit(900, 255); // out of order, previously used UID

        var snapshot = HistorySessionSnapshot.From(session);
        var expected = new[] { start, start.AddMilliseconds(221), start.AddMilliseconds(900) };
        var live = snapshot.SkillStatsByPlayer[42];
        var attack = Assert.Single(live, s => s.SkillId == 1);
        Assert.Equal(expected, attack.CastTimes);
        Assert.Equal(450, attack.AverageCastIntervalMilliSeconds);
        Assert.Equal("450 ms", new SkillStatsViewModel(attack).AverageCastIntervalFormatted);
        var single = Assert.Single(live, s => s.SkillId == 2);
        Assert.Equal(1, single.CastCount);
        Assert.Null(single.AverageCastIntervalMilliSeconds);
        Assert.Empty(Assert.Single(live, s => s.SkillId == 3).CastTimes);
        var zeroUid = new SkillStatsViewModel(Assert.Single(snapshot.SkillStatsByPlayer[43]));
        Assert.Equal("1", zeroUid.CastCountFormatted);

        store.Save(snapshot);
        store.FlushPendingSaves();

        var saved = Assert.IsType<HistorySessionSnapshot>(store.GetSession(session.SessionId));
        Assert.All(saved.HitsByPlayer[42], hit => Assert.Equal(hit.IsDot ? null : (double?)23.7, hit.AttackSpeed));
        Assert.Equal(expected, Assert.Single(saved.SkillStatsByPlayer[42], s => s.SkillId == 1).CastTimes);

        using var db = factory.CreateDbContext();
        var row = db.Set<CombatSessionEntity>().Single();
        row.SkillStatsByPlayerJson = """{"42":[{"skillId":1,"hitCount":3,"castTimes":["2026-01-01T00:00:00.000Z","2026-01-01T00:00:00.500Z"]}]}""";
        row.HitsByPlayerJson = """
            {"42":[
                {"skill":{"id":1},"dateTime":"2026-01-01T00:00:00.500Z"},
                {"skill":{"id":1},"dateTime":"2026-01-01T00:00:00.100Z"},
                {"skill":{"id":1},"dateTime":"2026-01-01T00:00:00.000Z"}
            ]}
            """;
        db.SaveChanges();
        var legacy = Assert.IsType<HistorySessionSnapshot>(store.GetSession(session.SessionId));
        Assert.All(legacy.HitsByPlayer[42], hit => Assert.Null(hit.AttackSpeed));
        var legacySkill = new SkillStatsViewModel(Assert.Single(legacy.SkillStatsByPlayer[42]));
        Assert.Equal("\u2014", legacySkill.CastCountFormatted);
        Assert.Equal("\u2014", legacySkill.AverageCastIntervalFormatted);

        row.HitsByPlayerJson = "{}";
        db.SaveChanges();
        var noHits = Assert.IsType<HistorySessionSnapshot>(store.GetSession(session.SessionId));
        var skill = Assert.Single(noHits.SkillStatsByPlayer[42]);
        Assert.Equal(3, skill.HitCount);
        Assert.Empty(skill.CastTimes);
        Assert.Null(skill.AverageCastIntervalMilliSeconds);
    }

    private sealed class TestDbContextFactory(DbContextOptions<CombatHistoryDbContext> options)
        : IDbContextFactory<CombatHistoryDbContext>
    {
        public CombatHistoryDbContext CreateDbContext() => new(options);
    }
}
