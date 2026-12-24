using System.Text.Json;
using AionDpsMeter.Core.Data;
using AionDpsMeter.Core.GameData.Services;
using AionDpsMeter.Core.Models;

namespace AionDpsMeter.Core.GameData.Repositories
{
  
    public sealed class SkillRepository
    {
        public  Dictionary<int, Skill> Skills => skillsByPrefix;

        private readonly Dictionary<int, Skill> skillsByPrefix = [];
        private HashSet<int> dotSkillIds = new();
        private HashSet<int> healingSkillIds = new();
        private HashSet<int> excludedSkillIds = new();

        public void Load(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Skills data file not found: {path}");

            var json = File.ReadAllText(path);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var file = JsonSerializer.Deserialize<Dictionary<string, string>>(json, options)
                ?? throw new InvalidDataException("Failed to deserialize skills.json");

            foreach (var (idStr, name) in file)
            {
                if (!int.TryParse(idStr, out var fullId))
                    continue;

                int prefix = 0;
                bool isTheostone = fullId / 1000_000 == 30;

                if (isTheostone)
                {
                    prefix = fullId / 10;
                }
                else
                {
                    prefix = NormalizeSkillCode(fullId);
                }

                // Only keep the first occurrence per prefix to avoid duplicates
                if (skillsByPrefix.ContainsKey(prefix))
                    continue;

                var classId = fullId / 1_000_000;
                skillsByPrefix[prefix] = new Skill
                {
                    Id = prefix,
                    ClassId = classId,
                    Name = name,
                    Icon = SkillIconResolver.GetIconUrl(fullId, isTheostone)
                };
            }
        }

        public void LoadDotSkillIds(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Skills data file not found: {path}");

            var json = File.ReadAllText(path);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var ids = JsonSerializer.Deserialize<int[]>(json, options) ?? throw new InvalidDataException("Failed to deserialize dot_skill_ids.json");
            dotSkillIds = new HashSet<int>(ids);
          
        }

        public void LoadExcludedSkillIds(string path)
        {
            excludedSkillIds = JsonSerializer.Deserialize<HashSet<int>>(File.ReadAllText(path))
                ?? throw new InvalidDataException("Failed to deserialize excluded_skill_ids.json");
        }

        public bool IsExcludedSkill(int skillId) => excludedSkillIds.Contains(skillId);

        public void LoadHealingSkills(string path)
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Skills data file not found: {path}");

            var json = File.ReadAllText(path);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var ids = JsonSerializer.Deserialize<int[]>(json, options) ?? throw new InvalidDataException("Failed to deserialize dot_skill_ids.json");
            
            foreach (var id in ids)
            {
                var prefix = NormalizeSkillCode(id);
                healingSkillIds.Add(prefix);
            }
        }

        public bool IsTheostone(int code)
        {
            if (code >= 3_000_000L && code <= 3_099_999L)
            {
                return true;
            }
            return false;
        }

        public bool IsHealingSkill(int skillId)
        {
            var prefix = NormalizeSkillCode(skillId);
            return healingSkillIds.Contains(prefix);
        }

        public bool IsDotDamageSkill(int skillId)
        {
            return dotSkillIds.Contains(skillId);
        }


        public bool ContainsNormalized(int skillCode) => skillsByPrefix.ContainsKey(NormalizeSkillCode(skillCode));
        public bool Contains(int skillCode) => skillsByPrefix.ContainsKey(skillCode);

        public string? GetName(int skillCode) => skillsByPrefix.TryGetValue(skillCode, out var s) ? s.Name : null;

        public bool IsBuff(int skillCode)
        {
            if (skillCode < 1_000_000_0) return false;
            var prefix = NormalizeSkillCode(skillCode);
            var result = skillsByPrefix.TryGetValue(prefix, out var skill) && skill.ClassId != 0;
            return result;
        }


        public Skill GetOrDefault(int skillCode)
        {
            var prefix = NormalizeSkillCode(skillCode);
            if (skillsByPrefix.TryGetValue(prefix, out var skill))
            {
                return new Skill
                {
                    ClassId = skill.ClassId,
                    Id = skill.Id,
                    Icon = skill.Icon,
                    Name = skill.Name,
                    SpecializationFlags = prefix == skillCode
                        ? []
                        : DecodeSpecializationFlags(skillCode, prefix)
                };
            }

            return new Skill
            {
                Id = prefix,
                Name = $"Unknown Skill ({skillCode})",
                Icon = null
            };
        }

        public IEnumerable<Skill> GetAll() => skillsByPrefix.Values;

       
        public int NormalizeSkillCode(int rawPacketCode)
        {
            if (rawPacketCode <= 0)
                return 0;

            long c1 = rawPacketCode * 10L + 1;
            if (c1 < 2147483648L && Contains((int)c1))
            {
                int n = NormalizeToBaseSkill((int)c1);
                if (IsSkillCodeInRange(n))
                    return n;
            }

            long c2 = rawPacketCode * 10L;
            if (c2 < 2147483648L && Contains((int)c2))
            {
                int n = NormalizeToBaseSkill((int)c2);
                if (IsSkillCodeInRange(n))
                    return n;
            }

            int direct = NormalizeToBaseSkill(rawPacketCode);
            if (IsSkillCodeInRange(direct))
                return direct;

            if (rawPacketCode % 100 == 0)
            {
                int divided = NormalizeToBaseSkill(rawPacketCode / 100);
                if (IsSkillCodeInRange(divided))
                    return divided;
            }

            return 0;
        }

      

        public bool[] DecodeSpecializationFlags(int rawCode, int baseCode)
        {
            bool[] result = new bool[5];

            int suffix = (rawCode - baseCode) / 10;
            if (suffix <= 0 || suffix > 999)
                return result;

            while (suffix > 0)
            {
                int slot = suffix % 10;
                if (slot < 1 || slot > 5)
                    return new bool[5]; // malformed — reset all
                result[slot - 1] = true;
                suffix /= 10;
            }

            return result;
        }


        private static readonly (uint Min, uint Max)[] SkillRanges =
        [
            (11000000u, 20000000u),
            (1000000u,  10000000u),
            (100000u,   200000u),
            (29000000u, 30000000u)
        ];

        public static bool IsSkillCodeInRange(int code)
        {
            foreach (var (min, max) in SkillRanges)
            {
                if ((uint)code >= min && (uint)code < max)
                    return true;
            }
            return false;
        }



        private int NormalizeToBaseSkill(int code)
        {
            if (code < 29000000 || code >= 30000000)
            {
                int num = code / 10000 * 10000;
                if (num != code && Contains(num))
                {
                    if (!Contains(code))
                        return num;

                    string? skillName  = GetName(num);
                    string? skillName2 = GetName(code);
                    if (skillName is not null && skillName2 is not null && skillName == skillName2)
                        return num;
                }
            }
            return code;
        }

    }
}
