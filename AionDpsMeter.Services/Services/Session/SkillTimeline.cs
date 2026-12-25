using AionDpsMeter.Core.Models;

namespace AionDpsMeter.Services.Services.Session;

public sealed record TimelineHit(PlayerDamage Damage, BuffEvent[] Buffs);
public sealed record TimelineGroup(int? Cast, DateTime Start, TimeSpan? Interval, List<TimelineHit> Hits);

public static class SkillTimeline
{
    // Input is newest first. Restore arrival order before sorting equal timestamps.
    public static List<TimelineGroup> Build(long skillId, IReadOnlyList<PlayerDamage> hits, IReadOnlyList<BuffEvent> buffs)
        => Build(hits.Where(h => h.Skill?.Id == skillId), buffs);

    public static List<TimelineGroup> Build(IEnumerable<PlayerDamage> hits, IReadOnlyList<BuffEvent> buffs)
    {
        var ordered = hits.Reverse().OrderBy(h => h.DateTime).ToList();
        var direct = ordered.Where(h => !h.IsDot).GroupBy(h => h.Skill.Id);
        var unknown = new HashSet<int>();
        var starts = new HashSet<PlayerDamage>();
        foreach (var skill in direct)
        {
            if (skill.All(h => h.SkillActionUid.HasValue))
                starts.UnionWith(DamageStatisticsCalculator.GetCastStarts(skill));
            else
                unknown.Add(skill.Key);
        }
        var events = buffs.OrderBy(b => b.AppliedAt).ToArray();
        var active = new Dictionary<int, BuffEvent>();
        var next = 0;
        // Sweep buff events once across skills, keeping cast boundaries independent.
        var current = new Dictionary<int, TimelineGroup>();
        // Intervals follow the whole timeline. Skill details supplies only one skill.
        DateTime? previousCastStart = null;
        List<TimelineGroup> groups = [];

        foreach (var hit in ordered)
        {
            var time = hit.DateTime;
            while (next < events.Length && events[next].AppliedAt <= time)
            {
                var buff = events[next++];
                if (!active.TryGetValue(buff.BuffId, out var previous) || End(previous) <= End(buff))
                    active[buff.BuffId] = buff;
            }
            foreach (var expired in active.Values.Where(b => End(b) <= time).ToArray())
                active.Remove(expired.BuffId);

            var item = new TimelineHit(hit, active.Values.ToArray());
            var id = hit.Skill.Id;
            if (hit.IsDot || unknown.Contains(id))
            {
                groups.Add(new(null, time, null, [item]));
                continue;
            }

            if (starts.Contains(hit))
            {
                var previous = current.GetValueOrDefault(id);
                current[id] = new((previous?.Cast ?? 0) + 1, time, time - previousCastStart, []);
                previousCastStart = time;
                groups.Add(current[id]);
            }
            current[id].Hits.Add(item);
        }
        return groups;
    }

    private static DateTime End(BuffEvent buff) => buff.AppliedAt.AddMilliseconds(buff.DurationMs);
}
