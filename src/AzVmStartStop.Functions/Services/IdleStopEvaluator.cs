using System.Globalization;

namespace AzVmStartStop.Functions.Services;

/// <summary>Outcome of evaluating a VM's idle tags.</summary>
public enum IdleStopDecision
{
    /// <summary>The VM has no <see cref="TagNames.AutoStopIdleMinutes"/> opt-in.</summary>
    NotOptedIn,

    /// <summary>The opt-in value is not a positive integer.</summary>
    InvalidThreshold,

    /// <summary>No <see cref="TagNames.IdleHeartbeat"/>: the reporter is not running.</summary>
    HeartbeatMissing,

    /// <summary>The heartbeat is unparseable or in the future.</summary>
    HeartbeatInvalid,

    /// <summary>The heartbeat is older than the configured maximum age.</summary>
    HeartbeatStale,

    /// <summary>The <see cref="TagNames.IdleSince"/> value is unparseable or in the future.</summary>
    IdleSinceInvalid,

    /// <summary>The VM reports it is busy (no <see cref="TagNames.IdleSince"/>).</summary>
    NotIdle,

    /// <summary>
    /// The time of the VM's last control-plane operation could not be read, so
    /// a start after the last heartbeat can't be ruled out.
    /// </summary>
    LastOperationUnknown,

    /// <summary>
    /// A control-plane operation (such as a start or restart) completed after
    /// the last heartbeat, so the idle report predates it and can't be trusted.
    /// </summary>
    StartedAfterHeartbeat,

    /// <summary>The VM is idle, but not yet for the opted-in number of minutes.</summary>
    NotYetDue,

    /// <summary>All conditions hold: the VM should be deallocated.</summary>
    Stop,
}

/// <summary>Result of <see cref="IdleStopEvaluator.Evaluate"/>.</summary>
public sealed record IdleStopEvaluation(
    IdleStopDecision Decision,
    int? ThresholdMinutes,
    TimeSpan? IdleDuration,
    TimeSpan? HeartbeatAge)
{
    /// <summary>
    /// True when the tags are present but malformed, stale or inconsistent, so
    /// the fail-safe blocked any action. These decisions are logged as warnings.
    /// </summary>
    public bool IsFailSafe => Decision is
        IdleStopDecision.InvalidThreshold or
        IdleStopDecision.HeartbeatMissing or
        IdleStopDecision.HeartbeatInvalid or
        IdleStopDecision.HeartbeatStale or
        IdleStopDecision.IdleSinceInvalid or
        IdleStopDecision.LastOperationUnknown;
}

/// <summary>
/// Decides whether a VM should be deallocated because it reported itself idle
/// via the <see cref="TagNames.IdleSince"/> and <see cref="TagNames.IdleHeartbeat"/>
/// tags for at least <see cref="TagNames.AutoStopIdleMinutes"/>. Pure and fail
/// safe: anything missing, stale or unparseable yields a non-stop decision.
/// Power state is not considered here; the caller checks that separately.
/// </summary>
public static class IdleStopEvaluator
{
    /// <summary>
    /// Tolerance for clock skew between the VM and the function. A timestamp
    /// further than this in the future is treated as invalid.
    /// </summary>
    public static readonly TimeSpan ClockSkewTolerance = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long after a heartbeat the VM's last control-plane operation may
    /// complete and still be attributed to the reporter's own tag write. A tag
    /// write is itself a VM update, so it moves that time to just after the
    /// heartbeat. A deallocate followed by a start takes longer than this.
    /// </summary>
    public static readonly TimeSpan HeartbeatWriteTolerance = TimeSpan.FromSeconds(90);

    private static readonly string[] TimestampFormats =
    {
        "yyyy-MM-dd'T'HH:mm:ssK",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
    };

    /// <summary>
    /// Evaluates a VM's idle tags at <paramref name="nowUtc"/>.
    /// <paramref name="lastOperationUtc"/> is when the VM's last control-plane
    /// operation (start, restart, update, tag write) completed, or <c>null</c>
    /// when unknown.
    /// </summary>
    public static IdleStopEvaluation Evaluate(
        IReadOnlyDictionary<string, string> tags,
        DateTimeOffset nowUtc,
        TimeSpan heartbeatMaxAge,
        DateTimeOffset? lastOperationUtc)
    {
        if (!tags.TryGetValue(TagNames.AutoStopIdleMinutes, out var thresholdRaw))
        {
            return new(IdleStopDecision.NotOptedIn, null, null, null);
        }

        // A present but empty or malformed opt-in is a misconfiguration, not an opt-out.
        if (!int.TryParse(thresholdRaw.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var threshold) ||
            threshold <= 0)
        {
            return new(IdleStopDecision.InvalidThreshold, null, null, null);
        }

        if (!tags.TryGetValue(TagNames.IdleHeartbeat, out var heartbeatRaw) ||
            string.IsNullOrWhiteSpace(heartbeatRaw))
        {
            return new(IdleStopDecision.HeartbeatMissing, threshold, null, null);
        }

        if (!TryParseAge(heartbeatRaw, nowUtc, out var heartbeatAge))
        {
            return new(IdleStopDecision.HeartbeatInvalid, threshold, null, null);
        }

        if (heartbeatAge > heartbeatMaxAge)
        {
            return new(IdleStopDecision.HeartbeatStale, threshold, null, heartbeatAge);
        }

        if (!tags.TryGetValue(TagNames.IdleSince, out var idleSinceRaw) ||
            string.IsNullOrWhiteSpace(idleSinceRaw))
        {
            return new(IdleStopDecision.NotIdle, threshold, null, heartbeatAge);
        }

        if (!TryParseAge(idleSinceRaw, nowUtc, out var idleDuration))
        {
            return new(IdleStopDecision.IdleSinceInvalid, threshold, null, heartbeatAge);
        }

        // After a start or restart the tags still hold the previous boot's IdleSince
        // and a heartbeat that can still look fresh, until the reporter's first run.
        if (lastOperationUtc is not { } lastOperation)
        {
            return new(IdleStopDecision.LastOperationUnknown, threshold, idleDuration, heartbeatAge);
        }

        var heartbeatAt = nowUtc - heartbeatAge;
        if (lastOperation > heartbeatAt + HeartbeatWriteTolerance)
        {
            return new(IdleStopDecision.StartedAfterHeartbeat, threshold, idleDuration, heartbeatAge);
        }

        var decision = idleDuration >= TimeSpan.FromMinutes(threshold)
            ? IdleStopDecision.Stop
            : IdleStopDecision.NotYetDue;
        return new(decision, threshold, idleDuration, heartbeatAge);
    }

    /// <summary>
    /// Parses an ISO 8601 timestamp (UTC assumed when no offset is given) and
    /// returns how long ago it was, clamped at zero within the skew tolerance.
    /// </summary>
    private static bool TryParseAge(string raw, DateTimeOffset nowUtc, out TimeSpan age)
    {
        age = default;
        if (!DateTimeOffset.TryParseExact(
                raw.Trim(),
                TimestampFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var timestamp))
        {
            return false;
        }

        var elapsed = nowUtc - timestamp;
        if (elapsed < -ClockSkewTolerance)
        {
            return false;
        }

        age = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        return true;
    }
}
