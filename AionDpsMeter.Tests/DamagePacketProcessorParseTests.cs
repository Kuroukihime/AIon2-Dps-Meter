using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO;
using System.Text;
using AionDpsMeter.Services.Models;
using AionDpsMeter.Services.PacketProcessing.Processors;
using AionDpsMeter.Services.Services.Entity;
using AionDpsMeter.Services.Services.Session;
using AionDpsMeter.Tests.TestData;
using Microsoft.Extensions.Logging.Abstractions;

namespace AionDpsMeter.Tests;

public sealed class DamagePacketProcessorParseTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true
    };

    private static readonly MethodInfo ParseMethod = typeof(DamagePacketProcessor)
        .GetMethod("Parse", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("DamagePacketProcessor.Parse(byte[]) not found.");

    [Fact]
    public void Parse_AllDumpRecords_MatchExpectedResultAndData()
    {
        var processor = CreateProcessor();
        var records = LoadDumpRecords();
        var failures = new List<string>();

        for (var i = 0; i < records.Count; i++)
        {
            var record = records[i];

            try
            {
                var packetBytes = Convert.FromHexString(record.InputHex);
                var parseResult = ParseMethod.Invoke(processor, [packetBytes])
                    ?? throw new InvalidOperationException("Parse returned null result object.");

                var actualResult = GetResult(parseResult);
                var actualData = GetData(parseResult);

                var rowFailures = new List<string>();
                if (record.Result != actualResult)
                {
                    rowFailures.Add($"Result expected={record.Result} actual={actualResult}");
                }

                AddDamageDiffs(record.Data, actualData, rowFailures);

                if (rowFailures.Count > 0)
                {
                    failures.Add(
                        $"#{i + 1} hex={record.InputHex} | {string.Join("; ", rowFailures)} | EXPECTED={FormatExpected(record)} | ACTUAL={FormatActual(actualResult, actualData)}");
                }
            }
            catch (Exception ex)
            {
                var actualException = ex is TargetInvocationException tie && tie.InnerException is not null
                    ? tie.InnerException
                    : ex;

                failures.Add(
                    $"#{i + 1} hex={record.InputHex} | Exception expected Threw={record.Threw}, Exception={record.Exception ?? "<null>"}; actual={actualException.GetType().Name}: {actualException.Message} | EXPECTED={FormatExpected(record)}");
            }
        }

        if (failures.Count > 0)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Found {failures.Count} failed dump records out of {records.Count}.");
            foreach (var failure in failures)
            {
                sb.AppendLine(failure);
            }

            Assert.True(false, sb.ToString());
        }
    }

    [Theory]
    [InlineData("D509", 1237, 0)]
    [InlineData("904E", 10000, 0)]
    [InlineData("DF6E", 14175, 41.75)]
    public void Parse_PreservesSkillActionUidAndConvertsAttackSpeed(string speedBytes, int raw, double expected)
    {
        var packet = Convert.FromHexString($"200438F0540400F179D0FFA700B4020B0C0B6601000000{speedBytes}FC1A0100");
        var parsed = ParseMethod.Invoke(CreateProcessor(), [packet]);
        var data = Assert.IsType<DamagePacketData>(GetData(parsed!));
        Assert.Equal((byte)0xB4, data.SkillActionUid);
        Assert.Equal(raw, data.AttackSpeed);
        var build = typeof(DamagePacketProcessor).GetMethod("BuildPlayerDamage", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var hit = Assert.IsType<AionDpsMeter.Core.Models.PlayerDamage>(build.Invoke(CreateProcessor(), [data]));
        Assert.Equal(expected, hit.AttackSpeed);
    }

    private static DamagePacketProcessor CreateProcessor()
    {
        var entityTracker = new EntityTracker();
        CombatSessionManager sessionManager = null!;
        var logger = NullLogger<DamagePacketProcessor>.Instance;

        return new DamagePacketProcessor(entityTracker, sessionManager, logger);
    }

    private static List<PacketDumpRecord> LoadDumpRecords()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "TestData", "damage_packets_dump.jsonl");
        Assert.True(File.Exists(path), $"Dump file not found: {path}");

        var records = new List<PacketDumpRecord>();
        foreach (var line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var item = JsonSerializer.Deserialize<PacketDumpRecord>(line, JsonOptions);
            Assert.NotNull(item);
            records.Add(item!);
        }

        Assert.NotEmpty(records);
        return records;
    }

    private static PacketProcessResult? GetResult(object parseResult)
    {
        var type = parseResult.GetType();
        var property = type.GetProperty("Result", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Result property not found in ParsedDamagePacket.");

        return (PacketProcessResult?)property.GetValue(parseResult);
    }

    private static DamagePacketData? GetData(object parseResult)
    {
        var type = parseResult.GetType();
        var property = type.GetProperty("Data", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Data property not found in ParsedDamagePacket.");

        return (DamagePacketData?)property.GetValue(parseResult);
    }

    private static void AddDamageDiffs(DamagePacketDump? expected, DamagePacketData? actual, List<string> failures)
    {
        if (expected is null && actual is null)
        {
            return;
        }

        if (expected is null && actual is not null)
        {
            failures.Add($"Data expected=<null> actual={FormatData(actual)}");
            return;
        }

        if (expected is not null && actual is null)
        {
            failures.Add($"Data expected={FormatData(expected)} actual=<null>");
            return;
        }

        if (expected!.TargetId != actual!.TargetId) failures.Add($"Data.TargetId expected={expected.TargetId} actual={actual.TargetId}");
        if (expected.ActorId != actual.ActorId) failures.Add($"Data.ActorId expected={expected.ActorId} actual={actual.ActorId}");
        if (expected.SkillCode != actual.SkillCode) failures.Add($"Data.SkillCode expected={expected.SkillCode} actual={actual.SkillCode}");
        if (expected.DamageType != actual.DamageType) failures.Add($"Data.DamageType expected={expected.DamageType} actual={actual.DamageType}");
        if (expected.Damage != actual.Damage) failures.Add($"Data.Damage expected={expected.Damage} actual={actual.Damage}");
        if (expected.IsCritical != actual.IsCritical) failures.Add($"Data.IsCritical expected={expected.IsCritical} actual={actual.IsCritical}");
        if (expected.IsBackAttack != actual.IsBackAttack) failures.Add($"Data.IsBackAttack expected={expected.IsBackAttack} actual={actual.IsBackAttack}");
        if (expected.IsFrontAttack != actual.IsFrontAttack) failures.Add($"Data.IsFrontAttack expected={expected.IsFrontAttack} actual={actual.IsFrontAttack}");
        if (expected.IsParry != actual.IsParry) failures.Add($"Data.IsParry expected={expected.IsParry} actual={actual.IsParry}");
        if (expected.IsPerfect != actual.IsPerfect) failures.Add($"Data.IsPerfect expected={expected.IsPerfect} actual={actual.IsPerfect}");
        if (expected.IsDoubleDamage != actual.IsDoubleDamage) failures.Add($"Data.IsDoubleDamage expected={expected.IsDoubleDamage} actual={actual.IsDoubleDamage}");
    }

    private static string FormatData(DamagePacketDump data) =>
        $"{{TargetId={data.TargetId}, ActorId={data.ActorId}, SkillCode={data.SkillCode}, DamageType={data.DamageType}, Damage={data.Damage}, IsCritical={data.IsCritical}, IsBackAttack={data.IsBackAttack}, IsFrontAttack={data.IsFrontAttack}, IsParry={data.IsParry}, IsPerfect={data.IsPerfect}, IsDoubleDamage={data.IsDoubleDamage}}}";

    private static string FormatData(DamagePacketData data) =>
        $"{{TargetId={data.TargetId}, ActorId={data.ActorId}, SkillCode={data.SkillCode}, DamageType={data.DamageType}, Damage={data.Damage}, IsCritical={data.IsCritical}, IsBackAttack={data.IsBackAttack}, IsFrontAttack={data.IsFrontAttack}, IsParry={data.IsParry}, IsPerfect={data.IsPerfect}, IsDoubleDamage={data.IsDoubleDamage}}}";

    private static string FormatExpected(PacketDumpRecord record) =>
        $"{{Result={record.Result}, Threw={record.Threw}, Exception={record.Exception ?? "<null>"}, Data={(record.Data is null ? "<null>" : FormatData(record.Data))}}}";

    private static string FormatActual(PacketProcessResult? result, DamagePacketData? data) =>
        $"{{Result={result}, Data={(data is null ? "<null>" : FormatData(data))}}}";
}