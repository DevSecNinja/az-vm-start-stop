using AzVmStartStop.Functions.Options;
using AzVmStartStop.Functions.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AzVmStartStop.Functions.Tests;

public sealed class VmScheduleServiceTests
{
    private static readonly DateTimeOffset WindowStart = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WindowEnd = new(2026, 1, 1, 0, 5, 0, TimeSpan.Zero);

    // Tag values understood by FakeCronEvaluator: "due" => in window, anything else => not.
    private const string Due = "due";
    private const string NotDue = "notdue";

    private static VmScheduleService CreateService(
        FakeInventory inventory, bool dryRun = false, int timeoutSeconds = 45, DateTimeOffset? now = null)
    {
        var options = Microsoft.Extensions.Options.Options.Create(new AutoScheduleOptions { DryRun = dryRun, OperationTimeoutSeconds = timeoutSeconds });
        return new VmScheduleService(
            inventory,
            new FakeCronEvaluator(),
            options,
            new FixedTimeProvider(now ?? WindowEnd),
            NullLogger<VmScheduleService>.Instance);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task RunAsync_StartsDueStoppedVms_AcrossMultipleSubscriptions()
    {
        var vm1 = new FakeVm("vm1", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = Due });
        var vm2 = new FakeVm("vm2", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = Due });
        var inventory = new FakeInventory(
            new FakeSubscription("sub-a", vm1),
            new FakeSubscription("sub-b", vm2));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(2, summary.Scanned);
        Assert.Equal(2, summary.Started);
        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, summary.Failed);
        Assert.Equal(1, vm1.StartCount);
        Assert.Equal(1, vm2.StartCount);
    }

    [Fact]
    public async Task RunAsync_DeallocatesDueRunningVm()
    {
        var vm = new FakeVm("vm", powerState: "running", tags: new() { [TagNames.AutoStop] = Due });
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Stopped);
        Assert.Equal(0, summary.Started);
        Assert.Equal(1, vm.DeallocateCount);
    }

    [Fact]
    public async Task RunAsync_SkipsStartWhenAlreadyRunning()
    {
        var vm = new FakeVm("vm", powerState: "running", tags: new() { [TagNames.AutoStart] = Due });
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Skipped);
        Assert.Equal(0, summary.Started);
        Assert.Equal(0, vm.StartCount);
    }

    [Fact]
    public async Task RunAsync_SkipsWhenStartAndStopBothDue()
    {
        var vm = new FakeVm("vm", powerState: "deallocated",
            tags: new() { [TagNames.AutoStart] = Due, [TagNames.AutoStop] = Due });
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Skipped);
        Assert.Equal(0, summary.Started);
        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, vm.StartCount);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Fact]
    public async Task RunAsync_DryRun_CountsButDoesNotAct()
    {
        var vm = new FakeVm("vm", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = Due });
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory, dryRun: true).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Started);
        Assert.Equal(0, vm.StartCount);
    }

    [Fact]
    public async Task RunAsync_IgnoresVmsWithNoDueSchedule()
    {
        var vm = new FakeVm("vm", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = NotDue });
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Scanned);
        Assert.Equal(0, summary.Started);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, vm.StartCount);
    }

    [Fact]
    public async Task RunAsync_CountsVmOperationFailure_AndContinues()
    {
        var failing = new FakeVm("bad", powerState: "deallocated",
            tags: new() { [TagNames.AutoStart] = Due }, throwOnStart: true);
        var healthy = new FakeVm("good", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = Due });
        var inventory = new FakeInventory(new FakeSubscription("sub", failing, healthy));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(2, summary.Scanned);
        Assert.Equal(1, summary.Started);
        Assert.Equal(1, summary.Failed);
        Assert.Equal(1, healthy.StartCount);
    }

    [Fact]
    public async Task RunAsync_SubscriptionListingFailure_IsCounted_AndOtherSubscriptionsProcessed()
    {
        var vm = new FakeVm("vm", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = Due });
        var inventory = new FakeInventory(
            new FakeSubscription("bad-sub", throwOnList: true),
            new FakeSubscription("good-sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Failed);
        Assert.Equal(1, summary.Started);
        Assert.Equal(1, vm.StartCount);
    }

    [Fact]
    public async Task RunAsync_StartTimeout_StillCountsStarted_AndDoesNotFail()
    {
        var vm = new FakeVm("vm", powerState: "deallocated",
            tags: new() { [TagNames.AutoStart] = Due }, hangUntilCancelled: true);
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory, timeoutSeconds: 1).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Started);
        Assert.Equal(0, summary.Failed);
    }

    // Idle tag values: "-61m" means 61 minutes before WindowEnd, which is also the
    // service's clock unless a test overrides it; anything else is used verbatim.
    // Heartbeat max age is the default 15 minutes.
    private static Dictionary<string, string> IdleTags(string? threshold, string? idleSince, string? heartbeat)
    {
        var tags = new Dictionary<string, string>();
        void Set(string key, string? value)
        {
            if (value is null)
            {
                return;
            }

            tags[key] = System.Text.RegularExpressions.Regex.IsMatch(value, @"^[+-]\d+m$")
                ? WindowEnd.AddMinutes(int.Parse(value[..^1], System.Globalization.CultureInfo.InvariantCulture))
                    .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture)
                : value;
        }

        Set(TagNames.AutoStopIdleMinutes, threshold);
        Set(TagNames.IdleSince, idleSince);
        Set(TagNames.IdleHeartbeat, heartbeat);
        return tags;
    }

    [Theory]
    [InlineData("60", "-61m", "-2m")]
    [InlineData("60", "-60m", "-15m")] // both boundaries are inclusive
    [InlineData(" 60 ", "-120m", "+1m")] // small clock skew on the heartbeat is tolerated
    public async Task RunAsync_IdleStop_DeallocatesRunningVmIdleLongEnough(string threshold, string idleSince, string heartbeat)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags(threshold, idleSince, heartbeat));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(1, vm.DeallocateCount);
    }

    [Theory]
    [InlineData("-59m")] // idle, but not yet for 60 minutes
    [InlineData(null)] // busy: no IdleSince
    [InlineData("")] // busy: IdleSince cleared
    public async Task RunAsync_IdleStop_LeavesVmRunningWhenNotIdleLongEnough(string? idleSince)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", idleSince, "-2m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Theory]
    [InlineData("60", "-120m", "-16m")] // stale heartbeat
    [InlineData("60", "-120m", null)] // missing heartbeat
    [InlineData("60", "-120m", "")] // empty heartbeat
    [InlineData("60", "-120m", "+10m")] // heartbeat in the future
    [InlineData("60", "+10m", "-2m")] // IdleSince in the future
    [InlineData("60", "-120m", "not-a-date")] // garbage heartbeat
    [InlineData("60", "yesterday", "-2m")] // garbage IdleSince
    [InlineData("60", "12/27/2026 09:00:00", "-2m")] // not ISO 8601
    [InlineData("soon", "-120m", "-2m")] // garbage opt-in
    [InlineData("0", "-120m", "-2m")] // non-positive opt-in
    [InlineData("-5", "-120m", "-2m")]
    [InlineData("1.5", "-120m", "-2m")]
    [InlineData("", "-120m", "-2m")] // present but empty opt-in
    [InlineData("  ", "-120m", "-2m")]
    public async Task RunAsync_IdleStop_FailsSafeOnInvalidOrStaleTags(string threshold, string? idleSince, string? heartbeat)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags(threshold, idleSince, heartbeat));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(1, summary.Skipped);
        Assert.Equal(0, summary.Failed);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Theory]
    [InlineData("60", "-2m")] // idle tags look due
    [InlineData("60", "-600m")] // reporter stopped with the VM: stale, but not a warning
    [InlineData("soon", "-2m")] // malformed opt-in only matters once the VM runs
    public async Task RunAsync_IdleStop_IgnoresVmThatIsNotRunning(string threshold, string heartbeat)
    {
        var vm = new FakeVm("vm", powerState: "deallocated", tags: IdleTags(threshold, "-120m", heartbeat));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Fact]
    public async Task RunAsync_IdleStop_UsesTagsReReadBeforeDeciding()
    {
        // Listed while idle, but the reporter cleared IdleSince before this VM's turn.
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", "-2m"))
        {
            CurrentTags = IdleTags("60", null, "-1m"),
        };
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Fact]
    public async Task RunAsync_IdleStop_RequiresOptIn()
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags(null, "-600m", "-2m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, vm.DeallocateCount);
        Assert.Equal(0, vm.PowerStateCount);
    }

    [Fact]
    public async Task RunAsync_IdleStop_DryRun_CountsButDoesNotAct()
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", "-2m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory, dryRun: true).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Stopped);
        Assert.Equal(0, vm.DeallocateCount);
        Assert.Empty(vm.RemovedTags);
    }

    // availableSince is minutes relative to WindowEnd (Azure clock); the default
    // post-start grace is 20 minutes.
    [Theory]
    [InlineData("-2m", -19.0, false)] // started 19 min ago: still in the grace period
    [InlineData("-2m", -20.0, true)] // grace period over
    [InlineData("+1m", -5.0, false)] // guest clock fast: grace still applies (Azure clock)
    [InlineData("-4m", -600.0, true)] // guest clock slow: no false "recent start"
    public async Task RunAsync_IdleStop_SkipsDuringPostStartGrace(string heartbeat, double availableSinceMinutes, bool expectStop)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", heartbeat))
        {
            Availability = new("Available", WindowEnd.AddMinutes(availableSinceMinutes)),
        };
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(expectStop ? 1 : 0, summary.Stopped);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(expectStop ? 1 : 0, vm.DeallocateCount);
    }

    [Theory]
    [InlineData("Unavailable")] // e.g. still starting or rebooting
    [InlineData("Degraded")]
    [InlineData("Unknown")]
    public async Task RunAsync_IdleStop_SkipsWhenResourceHealthIsNotAvailable(string state)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", "-2m"))
        {
            Availability = new(state, WindowEnd.AddDays(-1)),
        };
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Theory]
    [InlineData(false)] // no timestamp
    [InlineData(true)] // lookup throws
    public async Task RunAsync_IdleStop_FailsSafeWhenResourceHealthUnknown(bool throwOnHealth)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", "-2m"))
        {
            Availability = new("Available", null),
            ThrowOnHealth = throwOnHealth,
        };
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Stopped);
        Assert.Equal(1, summary.Skipped);
        Assert.Equal(0, summary.Failed);
        Assert.Equal(0, vm.DeallocateCount);
    }

    [Fact]
    public async Task RunAsync_IdleStop_ReadsTagsLastBeforeDeciding()
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", "-2m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(new[] { "health", "tags" }, vm.Reads);
    }

    [Fact]
    public async Task RunAsync_IdleStop_ClearsIdleSinceAfterDeallocating()
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", "-2m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, vm.DeallocateCount);
        Assert.Equal(new[] { TagNames.IdleSince }, vm.RemovedTags);
    }

    [Theory]
    [InlineData("deallocated", "60", "-120m", true)]
    [InlineData("stopped", "60", "-120m", true)]
    [InlineData("deallocated", "soon", "-120m", true)] // opted in, even if malformed
    [InlineData("deallocated", "60", null, false)] // nothing to clear
    [InlineData("deallocated", null, "-120m", false)] // not opted in: never touched
    [InlineData("deallocating", "60", "-120m", false)] // transitional: retried next pass
    [InlineData("starting", "60", "-120m", false)]
    [InlineData(null, "60", "-120m", false)] // unknown power state
    public async Task RunAsync_IdleStop_ClearsIdleSinceOnStoppedVm(string? powerState, string? threshold, string? idleSince, bool expectClear)
    {
        var vm = new FakeVm("vm", powerState: powerState, tags: IdleTags(threshold, idleSince, "-600m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(expectClear ? new[] { TagNames.IdleSince } : Array.Empty<string>(), vm.RemovedTags);
        Assert.Equal(0, summary.Skipped);
        Assert.Equal(0, summary.Failed);
    }

    [Fact]
    public async Task RunAsync_IdleStop_DoesNotClearIdleSinceWhenOptInRemovedSinceListing()
    {
        var vm = new FakeVm("vm", powerState: "deallocated", tags: IdleTags("60", "-120m", "-600m"))
        {
            CurrentTags = IdleTags(null, "-120m", "-600m"),
        };
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Empty(vm.RemovedTags);
    }

    [Fact]
    public async Task RunAsync_IdleStop_DryRun_DoesNotClearIdleSince()
    {
        var vm = new FakeVm("vm", powerState: "deallocated", tags: IdleTags("60", "-120m", "-600m"));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        await CreateService(inventory, dryRun: true).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Empty(vm.RemovedTags);
    }

    [Fact]
    public async Task RunAsync_IdleStop_TagClearFailure_DoesNotFailTheRun()
    {
        var stopped = new FakeVm("stopped", powerState: "deallocated", tags: IdleTags("60", "-120m", "-600m"))
        {
            ThrowOnRemoveTag = true,
        };
        var idle = new FakeVm("idle", powerState: "running", tags: IdleTags("60", "-120m", "-2m"))
        {
            ThrowOnRemoveTag = true,
        };
        var other = new FakeVm("other", powerState: "deallocated", tags: new() { [TagNames.AutoStart] = Due });
        var inventory = new FakeInventory(new FakeSubscription("sub", stopped, idle, other));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(0, summary.Failed);
        Assert.Equal(1, summary.Stopped);
        Assert.Equal(1, idle.DeallocateCount);
        Assert.Equal(1, summary.Started);
        Assert.Equal(1, other.StartCount);
    }

    // The pass started at WindowEnd, but this VM is evaluated 6 minutes later
    // (e.g. earlier VMs' operations took that long).
    [Theory]
    [InlineData("-14m", false)] // fresh at pass start, stale (20 min) by evaluation time
    [InlineData("+5m", true)] // refreshed during the pass: fresh, not "in the future"
    public async Task RunAsync_IdleStop_JudgesTimestampsAtEvaluationTime(string heartbeat, bool expectStop)
    {
        var vm = new FakeVm("vm", powerState: "running", tags: IdleTags("60", "-120m", heartbeat));
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory, now: WindowEnd.AddMinutes(6))
            .RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(expectStop ? 1 : 0, summary.Stopped);
        Assert.Equal(expectStop ? 0 : 1, summary.Skipped);
        Assert.Equal(expectStop ? 1 : 0, vm.DeallocateCount);
    }

    [Fact]
    public async Task RunAsync_IdleStop_NotEvaluatedWhenAutoStartIsDue()
    {
        var tags = IdleTags("60", "-120m", "-2m");
        tags[TagNames.AutoStart] = Due;
        var vm = new FakeVm("vm", powerState: "deallocated", tags: tags);
        var inventory = new FakeInventory(new FakeSubscription("sub", vm));

        var summary = await CreateService(inventory).RunAsync(WindowStart, WindowEnd, CancellationToken.None);

        Assert.Equal(1, summary.Started);
        Assert.Equal(0, summary.Stopped);
        Assert.Equal(1, vm.StartCount);
        Assert.Equal(0, vm.DeallocateCount);
    }

    private sealed class FakeCronEvaluator : ICronScheduleEvaluator
    {
        public bool IsDue(string cronExpression, string? timeZoneId, DateTimeOffset windowStartUtc, DateTimeOffset windowEndUtc)
            => string.Equals(cronExpression, Due, StringComparison.OrdinalIgnoreCase);

        public TimeZoneInfo ResolveTimeZone(string? timeZoneId) => TimeZoneInfo.Utc;
    }

    private sealed class FakeInventory : IVmInventory
    {
        private readonly IReadOnlyList<FakeSubscription> _subscriptions;

        public FakeInventory(params FakeSubscription[] subscriptions) => _subscriptions = subscriptions;

        public async IAsyncEnumerable<IVmSubscriptionScope> GetSubscriptionsAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var subscription in _subscriptions)
            {
                await Task.Yield();
                yield return subscription;
            }
        }
    }

    private sealed class FakeSubscription : IVmSubscriptionScope
    {
        private readonly IReadOnlyList<FakeVm> _vms;
        private readonly bool _throwOnList;

        public FakeSubscription(string subscriptionId, params FakeVm[] vms)
            : this(subscriptionId, throwOnList: false, vms)
        {
        }

        public FakeSubscription(string subscriptionId, bool throwOnList, params FakeVm[] vms)
        {
            SubscriptionId = subscriptionId;
            _throwOnList = throwOnList;
            _vms = vms;
        }

        public string SubscriptionId { get; }

        public async IAsyncEnumerable<IVmScheduleTarget> GetVirtualMachinesAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (_throwOnList)
            {
                throw new InvalidOperationException("Simulated listing failure (e.g. missing permissions).");
            }

            foreach (var vm in _vms)
            {
                await Task.Yield();
                yield return vm;
            }
        }
    }

    private sealed class FakeVm : IVmScheduleTarget
    {
        private readonly string? _powerState;
        private readonly bool _throwOnStart;
        private readonly bool _hangUntilCancelled;

        public FakeVm(
            string name,
            string? powerState,
            Dictionary<string, string>? tags = null,
            bool throwOnStart = false,
            bool hangUntilCancelled = false)
        {
            Name = name;
            _powerState = powerState;
            Tags = tags;
            _throwOnStart = throwOnStart;
            _hangUntilCancelled = hangUntilCancelled;
        }

        public string Name { get; }

        public string? ResourceGroup => "rg";

        public string? SubscriptionId => "sub";

        public string Id => $"/vm/{Name}";

        public IReadOnlyDictionary<string, string>? Tags { get; }

        /// <summary>Tags returned by a re-read; defaults to the listing snapshot.</summary>
        public IReadOnlyDictionary<string, string>? CurrentTags { get; set; }

        /// <summary>Order of the reads the idle evaluation made.</summary>
        public List<string> Reads { get; } = new();

        public Task<IReadOnlyDictionary<string, string>?> GetCurrentTagsAsync(CancellationToken cancellationToken)
        {
            Reads.Add("tags");
            return Task.FromResult(CurrentTags ?? Tags);
        }

        public int StartCount { get; private set; }

        public int DeallocateCount { get; private set; }

        public int PowerStateCount { get; private set; }

        /// <summary>Resource Health status; available for a long time by default.</summary>
        public VmAvailability Availability { get; set; } = new("Available", WindowEnd.AddDays(-1));

        public bool ThrowOnHealth { get; set; }

        public bool ThrowOnRemoveTag { get; set; }

        public List<string> RemovedTags { get; } = new();

        public Task<string?> GetPowerStateAsync(CancellationToken cancellationToken)
        {
            PowerStateCount++;
            return Task.FromResult(_powerState);
        }

        public Task<VmAvailability> GetAvailabilityAsync(CancellationToken cancellationToken)
        {
            Reads.Add("health");
            return ThrowOnHealth
                ? throw new InvalidOperationException("Simulated Resource Health failure.")
                : Task.FromResult(Availability);
        }

        public Task RemoveTagAsync(string tagName, string requiredTagName, CancellationToken cancellationToken)
        {
            if (ThrowOnRemoveTag)
            {
                throw new InvalidOperationException("Simulated tag write failure.");
            }

            var current = CurrentTags ?? Tags;
            if (current is not null && current.ContainsKey(tagName) && current.ContainsKey(requiredTagName))
            {
                RemovedTags.Add(tagName);
            }

            return Task.CompletedTask;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (_throwOnStart)
            {
                throw new InvalidOperationException("Simulated start failure.");
            }

            if (_hangUntilCancelled)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }

            StartCount++;
        }

        public Task DeallocateAsync(CancellationToken cancellationToken)
        {
            DeallocateCount++;
            return Task.CompletedTask;
        }
    }
}
