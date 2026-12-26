using AionDpsMeter.Core.Models;
using AionDpsMeter.Services.Models;

namespace AionDpsMeter.Services.Services.Session
{

    public static class BuffStatisticsCalculator
    {
        public static IReadOnlyCollection<BuffStats> ComputeBuffStats(
            IReadOnlyList<BuffEvent> buffEvents,
            DateTime windowStart,
            DateTime windowEnd)
        {
            if (buffEvents.Count == 0)
                return [];

            return buffEvents
                .GroupBy(e => e.BuffId)
                .Select(g =>
                {
                    var first = g.First();
                    return new BuffStats
                    {
                        BuffId = g.Key,
                        BuffName = first.BuffName,
                        BuffIcon = first.BuffIcon,
                        Description = first.Description,
                        ApplicationCount = g.Count(),
                        EffectiveDurationSeconds = ActiveRanges(g, windowStart, windowEnd)
                            .Sum(range => (range.End - range.Start).TotalSeconds),
                    };
                })
                .OrderByDescending(b => b.ApplicationCount)
                .ToList();
        }

        internal static IEnumerable<(DateTime Start, DateTime End, int Count)> ActiveRanges(
            IEnumerable<BuffEvent> applications, DateTime windowStart, DateTime windowEnd)
        {
            DateTime start = default, end = default;
            int count = 0;
            foreach (var buff in applications.OrderBy(b => b.AppliedAt))
            {
                if (buff.AppliedAt >= windowEnd)
                    break;

                if (count == 0 || buff.AppliedAt > end)
                {
                    if (count > 0 && end > start)
                        yield return (start, end, count);

                    start = buff.AppliedAt < windowStart ? windowStart : buff.AppliedAt;
                    count = 0;
                }

                // A refresh replaces the previous expiry, even if the new duration is shorter.
                end = buff.AppliedAt.AddMilliseconds(buff.DurationMs);
                if (end > windowEnd)
                    end = windowEnd;
                count++;
            }

            if (count > 0 && end > start)
                yield return (start, end, count);
        }
    }
}
