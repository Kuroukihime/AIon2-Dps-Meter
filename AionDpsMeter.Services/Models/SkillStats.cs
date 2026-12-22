namespace AionDpsMeter.Services.Models
{
    public sealed class SkillStats : ICloneable
    {
        public long SkillId { get; init; }
        public string SkillName { get; init; } = string.Empty;
        public string? SkillIcon { get; init; }
        public bool[] SpecializationFlags { get; set; } = [];
        public long TotalDamage { get; set; }
        // Older history snapshots have no cast timestamps.
        public DateTime[] CastTimes { get; set; } = [];
        [System.Text.Json.Serialization.JsonIgnore]
        public int CastCount => CastTimes.Length;
        [System.Text.Json.Serialization.JsonIgnore]
        public double? AverageCastIntervalMilliSeconds => CastCount < 2 ? null
            : (CastTimes.Max() - CastTimes.Min()).TotalMilliseconds / (CastCount - 1);

        public int HitCount { get; set; }
        public int CriticalHits { get; set; }
        public int BackAttacks { get; set; }
        public int FrontAttacks { get; set; }
        public int PerfectHits { get; set; }
        public int DoubleDamageHits { get; set; }
        public int ParryHits { get; set; }
        public int MultihitHits { get; set; }
        public long MultihitDamage { get; set; }
        public long MaxHit { get; set; }
        /// <summary>Raw minimum hit. Initialised to <see cref="long.MaxValue"/> as a sentinel meaning "no hit yet".</summary>
        public long MinHit { get; set; } = long.MaxValue;
        public double DamagePerSecond { get; set; }
        public double DamagePercentage { get; set; }
        public bool IsDot { get; set; }
        public bool IsClassSkill { get; set; }

        /// <summary>True when this skill is a summon owner skill (has ClassId > 10) with grouped summon attacks.</summary>
        public bool IsSummonGroup { get; set; }
        /// <summary>Collection of child summon skill stats when IsSummonGroup is true.</summary>
        public List<SkillStats> SummonChildren { get; set; } = [];

        // ── Derived stats ──────────────────────────────────────────────────────

        /// <summary>Minimum hit normalised for display: returns 0 when no hit has been recorded yet.</summary>
        public long SafeMinHit => MinHit == long.MaxValue ? 0 : MinHit;

        public double AverageDamage       => HitCount > 0 ? (double)TotalDamage / HitCount : 0;
        public double CriticalRate        => HitCount > 0 ? (double)CriticalHits    / HitCount * 100 : 0;
        public double BackAttackRate      => HitCount > 0 ? (double)BackAttacks     / HitCount * 100 : 0;
        public double FrontAttackRate     => HitCount > 0 ? (double)FrontAttacks / HitCount * 100 : 0;
        public double PerfectRate         => HitCount > 0 ? (double)PerfectHits     / HitCount * 100 : 0;
        public double DoubleDamageRate    => HitCount > 0 ? (double)DoubleDamageHits / HitCount * 100 : 0;
        public double ParryRate           => HitCount > 0 ? (double)ParryHits       / HitCount * 100 : 0;
        public long BaseSkillDamage       => Math.Max(0, TotalDamage - MultihitDamage);
        public double MultihitRate        => HitCount > 0 ? (double)MultihitHits    / HitCount * 100 : 0;
        public double MultihitDamageRate  => BaseSkillDamage > 0 ? (double)MultihitDamage / BaseSkillDamage * 100 : 0;

        public SkillStats Clone()
        {
            return new SkillStats
            {
                SkillId = SkillId,
                SkillName = SkillName,
                SkillIcon = SkillIcon,
                SpecializationFlags = (bool[])SpecializationFlags.Clone(),
                TotalDamage = TotalDamage,
                CastTimes = [.. CastTimes],
                HitCount = HitCount,
                CriticalHits = CriticalHits,
                BackAttacks = BackAttacks,
                FrontAttacks = FrontAttacks,
                PerfectHits = PerfectHits,
                DoubleDamageHits = DoubleDamageHits,
                ParryHits = ParryHits,
                MultihitHits = MultihitHits,
                MultihitDamage = MultihitDamage,
                MaxHit = MaxHit,
                MinHit = MinHit,
                DamagePerSecond = DamagePerSecond,
                DamagePercentage = DamagePercentage,
                IsDot = IsDot,
                IsClassSkill = IsClassSkill,
                IsSummonGroup = IsSummonGroup,
                SummonChildren = SummonChildren
                    .Select(x => x.Clone())
                    .ToList()
            };
        }

        object ICloneable.Clone() => Clone();
    }
}
