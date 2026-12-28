using System.Runtime.CompilerServices;
using Azure.ResourceManager;
using Azure.ResourceManager.Compute;
using Azure.ResourceManager.Compute.Models;
using Azure.ResourceManager.ResourceHealth;
using Azure.ResourceManager.Resources;
using AzVmStartStop.Functions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AzVmStartStop.Functions.Services;

/// <summary>
/// Azure Resource Manager backed <see cref="IVmInventory"/>. When no
/// subscription ids are configured, it scans every subscription accessible to
/// the function's managed identity; otherwise only the configured ones.
/// </summary>
public sealed class ArmVmInventory : IVmInventory
{
    private readonly ArmClient _armClient;
    private readonly AutoScheduleOptions _options;
    private readonly ILogger<ArmVmInventory> _logger;

    public ArmVmInventory(
        ArmClient armClient,
        IOptions<AutoScheduleOptions> options,
        ILogger<ArmVmInventory> logger)
    {
        _armClient = armClient;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<IVmSubscriptionScope> GetSubscriptionsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (_options.SubscriptionIds.Length == 0)
        {
            _logger.LogInformation(
                "No SubscriptionIds configured; scanning all subscriptions accessible to the managed identity.");

            await foreach (var subscription in _armClient.GetSubscriptions().GetAllAsync(cancellationToken))
            {
                yield return new ArmVmSubscriptionScope(_armClient, subscription);
            }

            yield break;
        }

        _logger.LogInformation(
            "Using {Count} configured subscription(s): {SubscriptionIds}.",
            _options.SubscriptionIds.Length,
            string.Join(", ", _options.SubscriptionIds));

        foreach (var subscriptionId in _options.SubscriptionIds)
        {
            var id = SubscriptionResource.CreateResourceIdentifier(subscriptionId.Trim());
            yield return new ArmVmSubscriptionScope(_armClient, _armClient.GetSubscriptionResource(id));
        }
    }

    private sealed class ArmVmSubscriptionScope : IVmSubscriptionScope
    {
        private readonly ArmClient _armClient;
        private readonly SubscriptionResource _subscription;

        public ArmVmSubscriptionScope(ArmClient armClient, SubscriptionResource subscription)
        {
            _armClient = armClient;
            _subscription = subscription;
        }

        public string SubscriptionId =>
            _subscription.Id?.SubscriptionId ?? _subscription.Id?.ToString() ?? "(unknown)";

        public async IAsyncEnumerable<IVmScheduleTarget> GetVirtualMachinesAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var vm in _subscription.GetVirtualMachinesAsync(cancellationToken: cancellationToken))
            {
                yield return new ArmVmScheduleTarget(_armClient, vm);
            }
        }
    }

    private sealed class ArmVmScheduleTarget : IVmScheduleTarget
    {
        private readonly ArmClient _armClient;
        private readonly VirtualMachineResource _vm;

        public ArmVmScheduleTarget(ArmClient armClient, VirtualMachineResource vm)
        {
            _armClient = armClient;
            _vm = vm;
        }

        public string Name => _vm.Id.Name;

        public string? ResourceGroup => _vm.Id.ResourceGroupName;

        public string? SubscriptionId => _vm.Id.SubscriptionId;

        public string Id => _vm.Id.ToString();

        public IReadOnlyDictionary<string, string>? Tags =>
            _vm.Data.Tags is { } tags ? new Dictionary<string, string>(tags) : null;

        public async Task<IReadOnlyDictionary<string, string>?> GetCurrentTagsAsync(CancellationToken cancellationToken)
        {
            var current = await _vm.GetAsync(cancellationToken: cancellationToken);
            return current.Value.Data.Tags is { } tags ? new Dictionary<string, string>(tags) : null;
        }

        public async Task<string?> GetPowerStateAsync(CancellationToken cancellationToken)
        {
            var instanceView = await _vm.InstanceViewAsync(cancellationToken);
            return VmPowerState.FromStatusCodes(instanceView.Value.Statuses.Select(s => s.Code));
        }

        public async Task<VmAvailability> GetAvailabilityAsync(CancellationToken cancellationToken)
        {
            // Microsoft.ResourceHealth/availabilityStatuses/read is part of Virtual Machine Contributor.
            var status = await _armClient.GetAvailabilityStatusAsync(
                _vm.Id, filter: null, expand: null, cancellationToken);
            var properties = status.Value.Properties;
            return new VmAvailability(properties?.AvailabilityState?.ToString(), properties?.OccuredOn);
        }

        public async Task RemoveTagAsync(string tagName, string requiredTagName, CancellationToken cancellationToken)
        {
            // A VM PATCH (Microsoft.Compute/virtualMachines/write, part of Virtual Machine
            // Contributor) replaces the whole tag set, so send every other tag back unchanged,
            // conditional on the ETag from the read: a concurrent tag edit makes the update
            // fail (412) instead of being overwritten.
            var current = (await _vm.GetAsync(cancellationToken: cancellationToken)).Value.Data;
            if (current.Tags is not { } tags || !tags.ContainsKey(tagName) || !tags.ContainsKey(requiredTagName))
            {
                return;
            }

            if (string.IsNullOrEmpty(current.ETag))
            {
                throw new InvalidOperationException(
                    $"VM '{Name}' returned no ETag, so its tags can't be updated safely.");
            }

            var patch = new VirtualMachinePatch();
            foreach (var tag in tags.Where(t => !string.Equals(t.Key, tagName, StringComparison.Ordinal)))
            {
                patch.Tags[tag.Key] = tag.Value;
            }

            await _vm.UpdateAsync(
                Azure.WaitUntil.Completed,
                patch,
                ifMatch: new Azure.ETag(current.ETag).ToString("H"),
                ifNoneMatch: null,
                cancellationToken);
        }

        public Task StartAsync(CancellationToken cancellationToken) =>
            _vm.PowerOnAsync(Azure.WaitUntil.Completed, cancellationToken);

        public Task DeallocateAsync(CancellationToken cancellationToken) =>
            _vm.DeallocateAsync(Azure.WaitUntil.Completed, cancellationToken: cancellationToken);
    }
}
