using AionDpsMeter.Core.Models;
using AionDpsMeter.UI.Utils;

namespace AionDpsMeter.UI.ViewModels
{
    public sealed class CombatLogEntryViewModel : ViewModelBase
    {
        private readonly PlayerDamage _damageEvent;

        public CombatLogEntryViewModel(PlayerDamage damageEvent)
        {
            _damageEvent = damageEvent;
        }

        public PlayerDamage Hit => _damageEvent;
        public DateTime DateTime      => _damageEvent.DateTime;
        public string TimeFormatted   => _damageEvent.DateTime.ToString("HH:mm:ss.fff");
        public string SourceName      => _damageEvent.SourceEntity.Name;
        public string TargetName      => _damageEvent.TargetEntity.Name;
        public int SkillId            => _damageEvent.Skill.Id;
        public string SkillName       => _damageEvent.Skill.Name;
        public string? SkillIcon      => _damageEvent.Skill.Icon;
        public bool HasSkillIcon      => _damageEvent.Skill.HasIcon;
        public long Damage            => _damageEvent.Damage;
        public string DamageFormatted => DamageFormatter.Format(_damageEvent.Damage);
        public bool IsCritical        => _damageEvent.IsCritical;
        public bool IsBackAttack      => _damageEvent.IsBackAttack;
        public bool IsFrontAttack     => _damageEvent.IsFrontAttack;
        public bool IsPerfect         => _damageEvent.IsPerfect;
        public bool IsDoubleDamage    => _damageEvent.IsDoubleDamage;
        public bool IsParry           => _damageEvent.IsParry;
        public long BaseSkillDamage   => Math.Max(0, _damageEvent.Damage - _damageEvent.MultihitDamage);
        public string BaseSkillDamageFormatted => DamageFormatter.Format(BaseSkillDamage);
        public int MultihitCount      => _damageEvent.MultihitCunt;
        public int MultihitDamage     => _damageEvent.MultihitDamage;
        public string MultihitDamageFormatted => DamageFormatter.Format(_damageEvent.MultihitDamage);
        public double MultihitDamageRate => BaseSkillDamage > 0
            ? (double)_damageEvent.MultihitDamage / BaseSkillDamage * 100
            : 0;
        public string MultihitDamageWithRateFormatted => $"{DamageFormatter.Format(_damageEvent.MultihitDamage)}({DamageFormatter.FormatRateRounded(MultihitDamageRate)})";

        /// <summary>Delegates flag label aggregation to the domain model.</summary>
        public string Flags => _damageEvent.Flags;
    }
}
