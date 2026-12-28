using System.ComponentModel.DataAnnotations;

namespace AzVmStartStop.Functions.Options;

/// <summary>
/// Bound from the <c>AutoStart</c> configuration section / app settings.
/// </summary>
public sealed class AutoScheduleOptions
{
    public const string SectionName = "AutoSchedule";

    /// <summary>
    /// Time zone used to interpret a VM's cron expression when the VM has no
    /// <see cref="TagNames.AutoStartTimeZone"/> tag. Defaults to Amsterdam time.
    /// </summary>
    [Required]
    public string DefaultTimeZone { get; set; } = "Europe/Amsterdam";

    /// <summary>
    /// Fallback look-back window (in minutes) used to detect due cron
    /// occurrences on the first invocation, when the timer has no recorded
    /// previous run. Should match the timer cadence.
    /// </summary>
    [Range(1, 1440)]
    public int ScheduleWindowMinutes { get; set; } = 5;

    /// <summary>
    /// Maximum time, in seconds, to wait for a start/deallocate operation to
    /// complete before logging a warning and moving on. The operation continues
    /// in Azure; this only bounds how long a single pass waits on it.
    /// </summary>
    [Range(1, 3600)]
    public int OperationTimeoutSeconds { get; set; } = 45;

    /// <summary>
    /// Optional list of subscription ids to scan. When empty, every
    /// subscription accessible to the function's managed identity is scanned
    /// (e.g. all subscriptions under a management group on which the identity
    /// holds Virtual Machine Contributor).
    /// </summary>
    public string[] SubscriptionIds { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Maximum age, in minutes, of a VM's <see cref="TagNames.IdleHeartbeat"/>
    /// for its idle report to be trusted. An older (or missing) heartbeat means
    /// the reporter is not running, so no idle-based stop is taken.
    /// </summary>
    [Range(1, 1440)]
    public int IdleHeartbeatMaxAgeMinutes { get; set; } = 15;

    /// <summary>
    /// Minutes after a VM becomes available (started, restarted or rebooted, per
    /// Resource Health) during which it is never idle-stopped. Covers the window
    /// before the VM's reporter has cleared the previous boot's
    /// <see cref="TagNames.IdleSince"/>. <c>0</c> disables the grace period.
    /// </summary>
    [Range(0, 1440)]
    public int PostStartGraceMinutes { get; set; } = 20;

    /// <summary>
    /// When true, evaluates and logs which VMs would start or stop but performs
    /// no start or deallocate operation. Useful for validating tags safely.
    /// </summary>
    public bool DryRun { get; set; }
}
