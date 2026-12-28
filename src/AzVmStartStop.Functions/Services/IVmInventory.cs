namespace AzVmStartStop.Functions.Services;

/// <summary>
/// Provides the subscriptions (and their virtual machines) that a schedule pass
/// should evaluate. Abstracts the Azure Resource Manager SDK so the schedule
/// orchestration in <see cref="VmScheduleService"/> can be unit tested.
/// </summary>
public interface IVmInventory
{
    /// <summary>
    /// Enumerates the subscriptions in scope. When no subscriptions are
    /// configured, this is every subscription accessible to the identity.
    /// </summary>
    IAsyncEnumerable<IVmSubscriptionScope> GetSubscriptionsAsync(CancellationToken cancellationToken);
}

/// <summary>A single subscription in scope and its virtual machines.</summary>
public interface IVmSubscriptionScope
{
    /// <summary>The subscription id (or a best-effort identifier for logging).</summary>
    string SubscriptionId { get; }

    /// <summary>
    /// Enumerates the virtual machines in the subscription. Enumeration may
    /// throw (e.g. on missing permissions); callers handle that per subscription.
    /// </summary>
    IAsyncEnumerable<IVmScheduleTarget> GetVirtualMachinesAsync(CancellationToken cancellationToken);
}

/// <summary>A virtual machine that the scheduler can inspect and act on.</summary>
public interface IVmScheduleTarget
{
    string Name { get; }

    string? ResourceGroup { get; }

    string? SubscriptionId { get; }

    string Id { get; }

    /// <summary>The resource tags, or <c>null</c> when the VM has none.</summary>
    IReadOnlyDictionary<string, string>? Tags { get; }

    /// <summary>
    /// Re-reads the VM's current tags from Azure, or <c>null</c> when it has none.
    /// <see cref="Tags"/> is a snapshot taken when the VM was listed.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>?> GetCurrentTagsAsync(CancellationToken cancellationToken);

    /// <summary>The normalized (lower-case) power state, or <c>null</c> when unknown.</summary>
    Task<string?> GetPowerStateAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads the VM's current Resource Health availability status. Unlike the
    /// instance view, its timestamp only moves when availability changes (a
    /// start, restart or guest reboot), not on tag writes or extension updates.
    /// </summary>
    Task<VmAvailability> GetAvailabilityAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Removes one tag from the virtual machine, keeping all others, but only when
    /// the VM's current tags still include <paramref name="requiredTagName"/>. The
    /// update is conditional on the VM not having changed since it was read; a
    /// concurrent change makes it fail rather than overwrite the other tags.
    /// </summary>
    Task RemoveTagAsync(string tagName, string requiredTagName, CancellationToken cancellationToken);

    /// <summary>Starts (powers on) the virtual machine.</summary>
    Task StartAsync(CancellationToken cancellationToken);

    /// <summary>Deallocates (stops) the virtual machine.</summary>
    Task DeallocateAsync(CancellationToken cancellationToken);
}

/// <summary>A VM's Resource Health availability status.</summary>
/// <param name="State">The availability state, e.g. <c>Available</c>, <c>Unavailable</c>, <c>Degraded</c>, <c>Unknown</c>.</param>
/// <param name="Since">When the VM entered that state (Azure clock), or <c>null</c> when unknown.</param>
public sealed record VmAvailability(string? State, DateTimeOffset? Since)
{
    public bool IsAvailable => string.Equals(State, "Available", StringComparison.OrdinalIgnoreCase);
}
