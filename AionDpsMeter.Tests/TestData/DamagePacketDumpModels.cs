using AionDpsMeter.Services.Models;

namespace AionDpsMeter.Tests.TestData;

public sealed class PacketDumpRecord
{
    public string InputHex { get; init; } = string.Empty;
    public PacketProcessResult? Result { get; init; }
    public bool Threw { get; init; }
    public string? Exception { get; init; }
    public DamagePacketDump? Data { get; init; }
}

public sealed record DamagePacketDump(
    int TargetId,
    int ActorId,
    int SkillCode,
    int DamageType,
    long Damage,
    bool IsCritical,
    bool IsBackAttack,
    bool IsFrontAttack,
    bool IsParry,
    bool IsPerfect,
    bool IsDoubleDamage);