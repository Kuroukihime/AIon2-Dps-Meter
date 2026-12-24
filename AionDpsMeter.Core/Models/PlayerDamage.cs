namespace AionDpsMeter.Core.Models
{
    public sealed class PlayerDamage
    {
        public DateTime DateTime { get; init; }
        public Player SourceEntity { get; set; } = null!;
        public Player? SourceSummon { get; set; }
        public Mob TargetEntity { get; init; } = null!;
        public Skill Skill { get; init; } = null!;
        // Zero is a valid UID. Older logs and DoT packets have no UID.
        public byte? SkillActionUid { get; init; }
        public CharacterClass CharacterClass { get; init; } = null!;
        public long Damage { get; set; }
        // Percentage points. DoT packets and older history have no speed sample.
        public double? AttackSpeed { get; init; }
        public bool IsCritical { get; init; }
        public bool IsBackAttack { get; init; }
        public bool IsFrontAttack { get; init; }
        public bool IsPerfect { get; init; }
        public bool IsDoubleDamage { get; init; }
        public bool IsParry { get; init; }
        public bool IsDot { get; init; }
        public int MultihitCunt { get; init; }
        public int MultihitDamage { get; init; }


        /// <summary>
        /// Space-separated label string of all active hit flags (e.g. "CRIT BACK").
        /// Empty string when no flags are set.
        /// </summary>
        public string Flags
        {
            get
            {
                var flags = new List<string>(5);
                if (IsCritical)     flags.Add("CRIT");
                if (IsBackAttack)   flags.Add("BACK");
                if (IsFrontAttack)  flags.Add("FRONT");
                if (IsPerfect)      flags.Add("PERFECT");
                if (IsDoubleDamage) flags.Add("x2");
                if (IsParry)        flags.Add("PARRY");
                return flags.Count > 0 ? string.Join(" ", flags) : string.Empty;
            }
        }
    }
}
