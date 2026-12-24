using AionDpsMeter.Core.Models;

namespace AionDpsMeter.Services.Services.Session;

public sealed record TimelineHit(PlayerDamage Damage, BuffEvent[] Buffs);
public sealed record TimelineGroup(int? Cast, DateTime Start, TimeSpan? Interval, List<TimelineHit> Hits);

public static class SkillTimeline
{
    // Input is newest first. Restore arrival order before sorting equal timestamps.
    public static List<TimelineGroup> Build(long skillId, IReadOnlyList<PlayerDamage> hits, IReadOnlyList<BuffEvent> buffs)
    {
        var ordered = hits.Reverse().Where(h => h.Skill?.Id == skillId).OrderBy(h => h.DateTime).ToList();
        var direct = ordered.Where(h => !h.IsDot).ToList();
        var known = direct.All(h => h.SkillActionUid.HasValue);
        var starts = DamageStatisticsCalculator.GetCastStarts(direct).ToHashSet();
        var events = buffs.OrderBy(b => b.AppliedAt).ToArray();
        var active = new Dictionary<int, BuffEvent>();
        var next = 0;
        var count = 0;
        TimelineGroup? current = null;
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
            if (!known || hit.IsDot)
            {
                groups.Add(new(null, time, null, [item]));
                continue;
            }

            if (starts.Contains(hit))
            {
                current = new(++count, time, time - current?.Start, []);
                groups.Add(current);
            }
            current!.Hits.Add(item);
        }
        return groups;
    }

    private static DateTime End(BuffEvent buff) => buff.AppliedAt.AddMilliseconds(buff.DurationMs);
}
