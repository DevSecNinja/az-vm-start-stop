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
    /// Reads the instance view: the power state plus when the VM's last
    /// control-plane operation (start, restart, update, tag write) completed.
    /// </summary>
    Task<VmInstanceStatus> GetInstanceStatusAsync(CancellationToken cancellationToken);

    /// <summary>Removes one tag from the virtual machine, keeping all others.</summary>
    Task RemoveTagAsync(string tagName, CancellationToken cancellationToken);

    /// <summary>Starts (powers on) the virtual machine.</summary>
    Task StartAsync(CancellationToken cancellationToken);

    /// <summary>Deallocates (stops) the virtual machine.</summary>
    Task DeallocateAsync(CancellationToken cancellationToken);
}

/// <summary>A VM's instance-view status.</summary>
/// <param name="PowerState">The normalized (lower-case) power state, or <c>null</c> when unknown.</param>
/// <param name="LastOperationUtc">
/// When the last control-plane operation completed (the time on the
/// <c>ProvisioningState/succeeded</c> status), or <c>null</c> when unknown.
/// </param>
public sealed record VmInstanceStatus(string? PowerState, DateTimeOffset? LastOperationUtc);
