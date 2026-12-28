namespace AzVmStartStop.Functions;

/// <summary>
/// Azure resource tag names that drive the auto-start/stop behaviour.
/// </summary>
public static class TagNames
{
    /// <summary>
    /// Presence of this tag enables auto-start for a VM. The value is a
    /// 5-field cron expression (minute hour day-of-month month day-of-week),
    /// evaluated in the VM's time zone, e.g. <c>0 7 * * 1-5</c>.
    /// </summary>
    public const string AutoStart = "AutoStart";

    /// <summary>
    /// Presence of this tag enables auto-stop (deallocate) for a VM. The value is
    /// a 5-field cron expression, evaluated in the VM's time zone,
    /// e.g. <c>0 19 * * 1-5</c>.
    /// </summary>
    public const string AutoStop = "AutoStop";

    /// <summary>
    /// Optional IANA (e.g. <c>Europe/Amsterdam</c>) or Windows
    /// (e.g. <c>W. Europe Standard Time</c>) time zone id used to interpret the
    /// <see cref="AutoStart"/> cron expression. Falls back to the configured
    /// default time zone when absent or invalid.
    /// </summary>
    public const string AutoStartTimeZone = "AutoStartTimeZone";

    /// <summary>
    /// Optional time zone id used to interpret the <see cref="AutoStop"/> cron
    /// expression. Falls back to the configured default time zone when absent or
    /// invalid.
    /// </summary>
    public const string AutoStopTimeZone = "AutoStopTimeZone";

    /// <summary>
    /// Opt-in for idle-based auto-stop, set by the VM owner. The value is a
    /// positive integer number of minutes the VM must have been idle (per
    /// <see cref="IdleSince"/>) before it is deallocated, e.g. <c>60</c>.
    /// </summary>
    public const string AutoStopIdleMinutes = "AutoStopIdleMinutes";

    /// <summary>
    /// Written by the idle reporter on the VM: the ISO 8601 UTC timestamp at
    /// which the VM became idle, e.g. <c>2026-12-28T09:00:00Z</c>. Absent or
    /// empty while the VM is busy.
    /// </summary>
    public const string IdleSince = "IdleSince";

    /// <summary>
    /// Written by the idle reporter on the VM: an ISO 8601 UTC timestamp
    /// refreshed every few minutes whether the VM is busy or idle. A missing or
    /// stale heartbeat blocks any idle-based action.
    /// </summary>
    public const string IdleHeartbeat = "IdleHeartbeat";
}
