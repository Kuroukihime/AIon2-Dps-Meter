
using AionDpsMeter.Core.Models;
using AionDpsMeter.Services.Services.Settings;

namespace AionDpsMeter.Services.Services.Session
{
    public sealed class PlayerBuffStackTracker : IPlayerBuffStackTracker, IDisposable
    {
        private sealed class CastEntry
        {
            public required int CastId { get; init; }
            public required DateTime AppliedAtUtc { get; init; }
            public DateTime LastUpdatedAtUtc { get; set; }
            public DateTime ExpiresAtUtc { get; set; }
            public TimeSpan CastDuration { get; set; }
        }

        private sealed class BuffEntry
        {
            public required int BuffId { get; init; }
            public string BuffName { get; set; } = string.Empty;
            public string BuffIcon { get; set; } = string.Empty;
            public bool IsActive { get; set; }
            public bool IsExpiring { get; set; }
            public Dictionary<int, CastEntry> Casts { get; } = new();
        }

        private readonly Lock trackerLock = new();
        private readonly Dictionary<int, BuffEntry> trackedBuffs = new();
        private readonly IAppSettingsService settingsService;
        private readonly Timer cleanupTimer;

        public event EventHandler<int>? BuffActivated;
        public event EventHandler<int>? BuffDeactivated;
        public event EventHandler<int>? BuffExpiring;
        public event EventHandler? StateChanged;

        public PlayerBuffStackTracker(IAppSettingsService settingsService)
        {
            this.settingsService = settingsService;

            cleanupTimer = new Timer(
                _ => Tick(),
                null,
                TimeSpan.FromMilliseconds(100),
                TimeSpan.FromMilliseconds(100));
        }

        public int? TrackedBuffId
        {
            get
            {
                var tracked = settingsService.InsigniaProcOverlaySettings.TrackedIdList;
                return tracked.Count > 0 ? tracked[0] : null;
            }
        }

        public TimeSpan ExpiringThreshold =>
            TimeSpan.FromSeconds(
                Math.Max(0, settingsService.InsigniaProcOverlaySettings.ExpiringThresholdSeconds));

        public TimeSpan ActiveThreshold =>
            TimeSpan.FromSeconds(
                Math.Max(0, settingsService.InsigniaProcOverlaySettings.ActiveThresholdSeconds));

        public IReadOnlyList<BuffStackState> BuffsWithThreshold
        {
            get
            {
                lock (trackerLock)
                {
                    var now = DateTime.UtcNow;

                    return trackedBuffs.Values
                        .Select(b => BuildState(b, now))
                        .ToList();
                }
            }
        }

        public IReadOnlyList<BuffStackState> BuffsAtOrAboveThreshold
        {
            get
            {
                lock (trackerLock)
                {
                    var now = DateTime.UtcNow;
                    var activeThreshold = ActiveThreshold;

                    return trackedBuffs.Values
                        .Where(b => b.Casts.Count(c =>
                            (c.Value.ExpiresAtUtc - now) > activeThreshold) >= 1)
                        .Select(b => BuildState(b, now))
                        .ToList();
                }
            }
        }

        public void Register(BuffEvent buffEvent)
        {
            ArgumentNullException.ThrowIfNull(buffEvent);

            Result result;

            lock (trackerLock)
            {
                var trackedBuffId = TrackedBuffId;

                if (trackedBuffId is null || buffEvent.BuffId != trackedBuffId.Value)
                {
                    return;
                }

                var now = DateTime.UtcNow;

                if (!trackedBuffs.TryGetValue(buffEvent.BuffId, out var buff))
                {
                    buff = new BuffEntry { BuffId = buffEvent.BuffId };
                    trackedBuffs[buffEvent.BuffId] = buff;
                }

                buff.BuffName = buffEvent.BuffName;
                buff.BuffIcon = buffEvent.BuffIcon ?? string.Empty;

                var duration = TimeSpan.FromMilliseconds(buffEvent.DurationMs);

                if (duration <= TimeSpan.Zero)
                {
                    result = Evaluate(now, changed: false);
                }
                else
                {
                    var newExpiresAt = now + duration;

                    foreach (var cast in buff.Casts.Values)
                    {
                        if (cast.ExpiresAtUtc <= now)
                            continue;

                        cast.ExpiresAtUtc = newExpiresAt;
                        cast.LastUpdatedAtUtc = now;
                        cast.CastDuration = duration;
                    }

                    if (!buff.Casts.TryGetValue(buffEvent.CastId, out var existingCast)
                        || existingCast.ExpiresAtUtc <= now)
                    {
                        buff.Casts[buffEvent.CastId] = new CastEntry
                        {
                            CastId = buffEvent.CastId,
                            AppliedAtUtc = now,
                            LastUpdatedAtUtc = now,
                            ExpiresAtUtc = newExpiresAt,
                            CastDuration = duration
                        };
                    }

                    result = Evaluate(now, changed: true);
                }
            }

            Raise(result);
        }

        public void RemoveByCastId(int castId)
        {
            Result result;

            lock (trackerLock)
            {
                var removed = false;

                foreach (var buff in trackedBuffs.Values)
                {
                    removed |= buff.Casts.Remove(castId);
                }

                result = Evaluate(DateTime.UtcNow, removed);
            }

            Raise(result);
        }

        public void Clear()
        {
            Result result;

            lock (trackerLock)
            {
                var deactivated = trackedBuffs.Values
                    .Where(b => b.IsActive)
                    .Select(b => b.BuffId)
                    .ToList();

                result = new Result(
                    new List<int>(),
                    deactivated,
                    new List<int>(),
                    trackedBuffs.Count > 0);

                trackedBuffs.Clear();
            }

            Raise(result);
        }

        private void Tick()
        {
            Result result;

            lock (trackerLock)
            {
                result = Evaluate(DateTime.UtcNow, changed: false);
            }

            Raise(result);
        }

        private readonly record struct Result(
            List<int> Activated,
            List<int> Deactivated,
            List<int> Expiring,
            bool Changed);

        private Result Evaluate(DateTime now, bool changed)
        {
            var activated = new List<int>();
            var deactivated = new List<int>();
            var expiring = new List<int>();
            var emptyBuffs = new List<int>();

            var expiringThreshold = ExpiringThreshold;
            var activeThreshold = ActiveThreshold;
            var trackedBuffId = TrackedBuffId;

            foreach (var buff in trackedBuffs.Values)
            {
                if (trackedBuffId is null || buff.BuffId != trackedBuffId.Value)
                {
                    if (buff.IsActive)
                    {
                        deactivated.Add(buff.BuffId);
                        changed = true;
                    }

                    emptyBuffs.Add(buff.BuffId);
                    continue;
                }

                var expired = buff.Casts.Values
                    .Where(c => c.ExpiresAtUtc <= now)
                    .Select(c => c.CastId)
                    .ToList();

                foreach (var id in expired)
                {
                    buff.Casts.Remove(id);
                }

                if (expired.Count > 0)
                {
                    changed = true;
                }

                var activeCastCount = buff.Casts.Values.Count(
                    c => (c.ExpiresAtUtc - now) > activeThreshold);

                var shouldBeActive = activeCastCount >= 1;

                if (shouldBeActive != buff.IsActive)
                {
                    buff.IsActive = shouldBeActive;
                    (shouldBeActive ? activated : deactivated).Add(buff.BuffId);
                    changed = true;
                }

                var shouldBeExpiring = false;

                if (shouldBeActive && expiringThreshold > TimeSpan.Zero)
                {
                    var remaining = buff.Casts.Values
                        .Select(c => c.ExpiresAtUtc - now)
                        .DefaultIfEmpty(TimeSpan.Zero)
                        .Max();

                    shouldBeExpiring = remaining > activeThreshold
                                       && remaining <= expiringThreshold;
                }

                if (shouldBeExpiring && !buff.IsExpiring)
                {
                    buff.IsExpiring = true;
                    expiring.Add(buff.BuffId);
                    changed = true;
                }
                else if (!shouldBeExpiring && buff.IsExpiring)
                {
                    buff.IsExpiring = false;
                    changed = true;
                }

                if (buff.Casts.Count == 0)
                {
                    emptyBuffs.Add(buff.BuffId);
                }
            }

            foreach (var id in emptyBuffs)
            {
                trackedBuffs.Remove(id);
            }

            return new Result(activated, deactivated, expiring, changed);
        }

        private void Raise(Result result)
        {
            foreach (var id in result.Activated)
            {
                BuffActivated?.Invoke(this, id);
            }

            foreach (var id in result.Deactivated)
            {
                BuffDeactivated?.Invoke(this, id);
            }

            foreach (var id in result.Expiring)
            {
                BuffExpiring?.Invoke(this, id);
            }

            if (result.Changed)
            {
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private static BuffStackState BuildState(BuffEntry buff, DateTime now)
        {
            var casts = buff.Casts.Values
                .Where(c => c.ExpiresAtUtc > now)
                .Select(c => new BuffStackCastState
                {
                    CastId = c.CastId,
                    AppliedAtUtc = c.AppliedAtUtc,
                    LastUpdatedAtUtc = c.LastUpdatedAtUtc,
                    CastDuration = c.CastDuration,
                    TotalDuration = c.ExpiresAtUtc - c.AppliedAtUtc,
                    TimeLeft = c.ExpiresAtUtc - now
                })
                .OrderByDescending(c => c.TimeLeft)
                .ToList();

            return new BuffStackState
            {
                BuffId = buff.BuffId,
                BuffName = buff.BuffName,
                BuffIcon = buff.BuffIcon,
                Threshold = 1,
                StackCount = casts.Count,
                IsThresholdReached = casts.Count >= 1,
                Casts = casts
            };
        }

        public void Dispose() => cleanupTimer.Dispose();
    }
}
