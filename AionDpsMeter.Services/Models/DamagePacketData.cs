namespace AionDpsMeter.Services.Models
{
    public class DamagePacketData
    {
        public int TargetId { get; init; }
        public int ActorId { get; init; }
        public int SkillCode { get; init; }
        public byte SkillActionUid { get; init; }
        public int DamageType { get; init; }
        public long Damage { get; init; }
        public bool IsCritical { get; init; }
        public bool IsBackAttack { get; init; }
        public bool IsFrontAttack { get; init; }
        public bool IsParry { get; init; }
        public bool IsPerfect { get; init; }
        public bool IsDoubleDamage { get; init; }
        public DateTime Timestamp { get; init; } = DateTime.Now;
        public int UnknownVarInt { get; init; }
        public int MultihitCount { get; init; }
        public int[] MultihitDamageArray { get; init; } = Array.Empty<int>();
    }
}
