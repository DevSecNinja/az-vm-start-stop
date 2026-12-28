using AzVmStartStop.Functions.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AzVmStartStop.Functions.Services;

/// <inheritdoc />
public sealed class VmScheduleService : IVmScheduleService
{
    private readonly IVmInventory _inventory;
    private readonly ICronScheduleEvaluator _evaluator;
    private readonly AutoScheduleOptions _options;
    private readonly TimeSpan _operationTimeout;
    private readonly TimeSpan _heartbeatMaxAge;
    private readonly TimeSpan _postStartGrace;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<VmScheduleService> _logger;

    private enum IdleStopOutcome
    {
        None,
        Stopped,
        Skipped,
        Failed,
    }

    public VmScheduleService(
        IVmInventory inventory,
        ICronScheduleEvaluator evaluator,
        IOptions<AutoScheduleOptions> options,
        TimeProvider timeProvider,
        ILogger<VmScheduleService> logger)
    {
        _inventory = inventory;
        _evaluator = evaluator;
        _options = options.Value;
        _operationTimeout = TimeSpan.FromSeconds(_options.OperationTimeoutSeconds);
        _heartbeatMaxAge = TimeSpan.FromMinutes(_options.IdleHeartbeatMaxAgeMinutes);
        _postStartGrace = TimeSpan.FromMinutes(_options.PostStartGraceMinutes);
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ScheduleRunSummary> RunAsync(
        DateTimeOffset windowStartUtc,
        DateTimeOffset windowEndUtc,
        CancellationToken cancellationToken)
    {
        int scanned = 0, started = 0, stopped = 0, skipped = 0, failed = 0;

        var runId = Guid.NewGuid().ToString("N");
        using var runScope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["RunId"] = runId,
            ["BuildSha"] = BuildInfo.CommitSha,
            ["WindowStartUtc"] = windowStartUtc,
            ["WindowEndUtc"] = windowEndUtc,
            ["DryRun"] = _options.DryRun,
        });

        _logger.LogInformation(
            "Starting schedule pass (RunId={RunId}, BuildSha={BuildSha}) over window ({WindowStartUtc:o}, {WindowEndUtc:o}]; DryRun={DryRun}.",
            runId, BuildInfo.CommitSha, windowStartUtc, windowEndUtc, _options.DryRun);

        await foreach (var subscription in _inventory.GetSubscriptionsAsync(cancellationToken))
        {
            var subscriptionId = subscription.SubscriptionId;
            _logger.LogInformation("Scanning subscription '{SubscriptionId}' for virtual machines.", subscriptionId);

            try
            {
                await foreach (var vm in subscription.GetVirtualMachinesAsync(cancellationToken))
                {
                    scanned++;
                    var name = vm.Name;

                    using var vmScope = _logger.BeginScope(new Dictionary<string, object>
                    {
                        ["VmName"] = name,
                        ["ResourceGroup"] = vm.ResourceGroup ?? string.Empty,
                        ["SubscriptionId"] = vm.SubscriptionId ?? string.Empty,
                        ["VmId"] = vm.Id,
                    });

                    var tags = vm.Tags;
                    var tagKeys = tags is { Count: > 0 } ? string.Join(", ", tags.Keys) : "(none)";

                    if (tags is null || tags.Count == 0)
                    {
                        _logger.LogInformation("Scanned VM '{VmName}'; it has no tags, so nothing to do.", name);
                        continue;
                    }

                    tags.TryGetValue(TagNames.AutoStart, out var autoStartCron);
                    tags.TryGetValue(TagNames.AutoStop, out var autoStopCron);
                    tags.TryGetValue(TagNames.AutoStartTimeZone, out var autoStartTz);
                    tags.TryGetValue(TagNames.AutoStopTimeZone, out var autoStopTz);
                    tags.TryGetValue(TagNames.AutoStopIdleMinutes, out var autoStopIdleMinutes);

                    _logger.LogInformation(
                        "Scanned VM '{VmName}'; tags=[{TagKeys}]; AutoStart='{AutoStart}' (tz='{AutoStartTz}'), " +
                        "AutoStop='{AutoStop}' (tz='{AutoStopTz}'), AutoStopIdleMinutes='{AutoStopIdleMinutes}'. " +
                        "Evaluating due schedules next.",
                        name,
                        tagKeys,
                        autoStartCron ?? "(absent)",
                        autoStartTz ?? "(default)",
                        autoStopCron ?? "(absent)",
                        autoStopTz ?? "(default)",
                        autoStopIdleMinutes ?? "(absent)");

                    var startDue = IsDue(tags, TagNames.AutoStart, TagNames.AutoStartTimeZone, windowStartUtc, windowEndUtc);
                    var stopDue = IsDue(tags, TagNames.AutoStop, TagNames.AutoStopTimeZone, windowStartUtc, windowEndUtc);

                    if (!startDue && !stopDue)
                    {
                        _logger.LogInformation(
                            "VM '{VmName}' has no AutoStart/AutoStop occurrence due in this window.",
                            name);

                        // Idle-based stop only runs when no cron action is due, so a VM
                        // that an AutoStart cron starts in this pass is never idle-stopped.
                        switch (await EvaluateIdleStopAsync(vm, tags, cancellationToken))
                        {
                            case IdleStopOutcome.Stopped:
                                stopped++;
                                break;
                            case IdleStopOutcome.Skipped:
                                skipped++;
                                break;
                            case IdleStopOutcome.Failed:
                                failed++;
                                break;
                        }

                        continue;
                    }

                    if (autoStopIdleMinutes is not null)
                    {
                        _logger.LogInformation(
                            "VM '{VmName}' has a cron action due in this window; idle auto-stop is not evaluated in this pass.",
                            name);
                    }

                    if (startDue && stopDue)
                    {
                        _logger.LogWarning(
                            "VM '{VmName}' has both AutoStart and AutoStop due in the same window; skipping to avoid conflicting actions.",
                            name);
                        skipped++;
                        continue;
                    }

                    var action = startDue ? "Start" : "Stop";
                    using var actionScope = _logger.BeginScope(new Dictionary<string, object>
                    {
                        ["Action"] = action,
                    });

                    try
                    {
                        var powerState = await vm.GetPowerStateAsync(cancellationToken);
                        _logger.LogInformation(
                            "VM '{VmName}' is due to {Action}; current power state is '{PowerState}'.",
                            name, action, powerState ?? "unknown");

                        if (startDue)
                        {
                            if (!VmPowerState.ShouldStart(powerState))
                            {
                                _logger.LogInformation("VM '{VmName}' is due to start but is '{PowerState}'; skipping.", name, powerState);
                                skipped++;
                                continue;
                            }

                            if (_options.DryRun)
                            {
                                _logger.LogInformation("[DryRun] Would start VM '{VmName}'.", name);
                                started++;
                                continue;
                            }

                            _logger.LogInformation("Starting VM '{VmName}'.", name);
                            if (await ExecuteWithTimeoutAsync(name, "start", vm.StartAsync, cancellationToken))
                            {
                                _logger.LogInformation("VM '{VmName}' has started.", name);
                            }

                            started++;
                        }
                        else // stopDue
                        {
                            if (!VmPowerState.ShouldStop(powerState))
                            {
                                _logger.LogInformation("VM '{VmName}' is due to stop but is '{PowerState}'; skipping.", name, powerState);
                                skipped++;
                                continue;
                            }

                            if (_options.DryRun)
                            {
                                _logger.LogInformation("[DryRun] Would deallocate VM '{VmName}'.", name);
                                stopped++;
                                continue;
                            }

                            _logger.LogInformation("Deallocating VM '{VmName}'.", name);
                            if (await ExecuteWithTimeoutAsync(name, "deallocate", vm.DeallocateAsync, cancellationToken))
                            {
                                _logger.LogInformation("VM '{VmName}' has stopped (deallocated).", name);
                            }

                            stopped++;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        _logger.LogError(ex, "Failed to {Action} VM '{VmName}'.", action, name);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failed++;
                _logger.LogError(
                    ex,
                    "Failed to list or process virtual machines in subscription '{SubscriptionId}'. " +
                    "This is often a permissions issue on the function's managed identity.",
                    subscriptionId);
            }
        }

        _logger.LogInformation(
            "Schedule pass complete (RunId={RunId}, BuildSha={BuildSha}). Scanned={Scanned} Started={Started} Stopped={Stopped} Skipped={Skipped} Failed={Failed}.",
            runId, BuildInfo.CommitSha, scanned, started, stopped, skipped, failed);

        return new ScheduleRunSummary(scanned, started, stopped, skipped, failed);
    }

    /// <summary>
    /// Runs a start/deallocate operation, waiting up to <see cref="_operationTimeout"/>
    /// for it to complete. Returns <c>true</c> when the operation confirmed
    /// completion, or <c>false</c> when the wait timed out (the operation still
    /// continues in Azure). Real failures and host cancellation propagate.
    /// </summary>
    private async Task<bool> ExecuteWithTimeoutAsync(
        string vmName,
        string action,
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_operationTimeout);

        try
        {
            await operation(timeoutCts.Token);
            return true;
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            _logger.LogWarning(
                "VM '{VmName}' {Action} was requested but did not confirm completion within {TimeoutSeconds}s; " +
                "it may still be transitioning in Azure.",
                vmName, action, _operationTimeout.TotalSeconds);
            return false;
        }
    }

    /// <summary>
    /// Deallocates a running VM that reported itself idle for at least its
    /// <see cref="TagNames.AutoStopIdleMinutes"/>, with a fresh heartbeat.
    /// Anything missing, stale or malformed blocks the action (fail safe).
    /// </summary>
    private async Task<IdleStopOutcome> EvaluateIdleStopAsync(
        IVmScheduleTarget vm,
        IReadOnlyDictionary<string, string> tags,
        CancellationToken cancellationToken)
    {
        if (!tags.ContainsKey(TagNames.AutoStopIdleMinutes))
        {
            return IdleStopOutcome.None;
        }

        var name = vm.Name;
        using var actionScope = _logger.BeginScope(new Dictionary<string, object>
        {
            ["Action"] = "IdleStop",
        });

        try
        {
            var powerState = await vm.GetPowerStateAsync(cancellationToken);

            // A stopped VM's reporter can't refresh its heartbeat or clear IdleSince,
            // so stale or odd tags are expected there and are not worth a warning.
            if (!VmPowerState.ShouldStop(powerState))
            {
                LogIdleDecision(name, tags, evaluation: null, "NotRunning", powerState);

                // Clear the stale idle report now, so the VM can't be stopped on it again
                // as soon as it is next started (before its reporter has run).
                if (powerState is "deallocated" or "stopped" &&
                    tags.TryGetValue(TagNames.IdleSince, out var staleIdleSince) &&
                    !string.IsNullOrEmpty(staleIdleSince))
                {
                    await ClearIdleSinceAsync(vm, $"VM is {powerState}", cancellationToken);
                }

                return IdleStopOutcome.None;
            }

            // Read Resource Health first, then re-read the tags and the clock right before
            // deciding: the listing snapshot and the pass start can be minutes old by now
            // (earlier VMs' operations), and the reporter may have cleared IdleSince in the
            // meantime, so keep the tag read as close to the decision as possible.
            var availability = await TryGetAvailabilityAsync(vm, cancellationToken);
            var currentTags = await vm.GetCurrentTagsAsync(cancellationToken)
                ?? new Dictionary<string, string>();
            var evaluation = IdleStopEvaluator.Evaluate(
                currentTags, _timeProvider.GetUtcNow(), _heartbeatMaxAge, availability, _postStartGrace);

            LogIdleDecision(name, currentTags, evaluation, evaluation.Decision.ToString(), powerState, availability);

            if (evaluation.Decision != IdleStopDecision.Stop)
            {
                return evaluation.IsFailSafe ? IdleStopOutcome.Skipped : IdleStopOutcome.None;
            }

            if (_options.DryRun)
            {
                _logger.LogInformation("[DryRun] Would deallocate idle VM '{VmName}' and clear its IdleSince tag.", name);
                return IdleStopOutcome.Stopped;
            }

            _logger.LogInformation("Deallocating idle VM '{VmName}'.", name);
            if (await ExecuteWithTimeoutAsync(name, "deallocate", vm.DeallocateAsync, cancellationToken))
            {
                _logger.LogInformation("VM '{VmName}' has stopped (deallocated) after being idle.", name);
                await ClearIdleSinceAsync(vm, "after idle deallocate", cancellationToken);
            }

            return IdleStopOutcome.Stopped;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to {Action} VM '{VmName}'.", "IdleStop", name);
            return IdleStopOutcome.Failed;
        }
    }

    private void LogIdleDecision(
        string name,
        IReadOnlyDictionary<string, string> tags,
        IdleStopEvaluation? evaluation,
        string decision,
        string? powerState,
        VmAvailability? availability = null)
    {
        tags.TryGetValue(TagNames.AutoStopIdleMinutes, out var threshold);
        tags.TryGetValue(TagNames.IdleSince, out var idleSince);
        tags.TryGetValue(TagNames.IdleHeartbeat, out var heartbeat);

        var level = evaluation is { IsFailSafe: true } ? LogLevel.Warning : LogLevel.Information;
        _logger.Log(
            level,
            "Evaluated idle auto-stop for VM '{VmName}': AutoStopIdleMinutes='{AutoStopIdleMinutes}', " +
            "IdleSince='{IdleSince}', IdleHeartbeat='{IdleHeartbeat}', power state '{PowerState}', " +
            "health '{AvailabilityState}' since {AvailableSinceUtc} (grace {PostStartGraceMinutes} min); " +
            "idle for {IdleMinutes} min, heartbeat age {HeartbeatAgeMinutes} min (max {HeartbeatMaxAgeMinutes}) " +
            "=> IdleDecision={IdleDecision}.",
            name,
            threshold ?? "(absent)",
            string.IsNullOrEmpty(idleSince) ? "(absent)" : idleSince,
            string.IsNullOrEmpty(heartbeat) ? "(absent)" : heartbeat,
            powerState ?? "unknown",
            availability?.State ?? "n/a",
            availability?.Since?.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture) ?? "n/a",
            _options.PostStartGraceMinutes,
            FormatMinutes(evaluation?.IdleDuration),
            FormatMinutes(evaluation?.HeartbeatAge),
            _options.IdleHeartbeatMaxAgeMinutes,
            decision);
    }

    /// <summary>
    /// Reads the VM's Resource Health status, or <c>null</c> (fail safe: no idle stop)
    /// when it can't be read.
    /// </summary>
    private async Task<VmAvailability?> TryGetAvailabilityAsync(IVmScheduleTarget vm, CancellationToken cancellationToken)
    {
        try
        {
            return await vm.GetAvailabilityAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not read Resource Health for VM '{VmName}'.", vm.Name);
            return null;
        }
    }

    /// <summary>
    /// Deletes a not-running VM's <see cref="TagNames.IdleSince"/> so that, once it is
    /// started again, the previous boot's idle report can't get it stopped before its
    /// reporter has run. Best effort: a failure is logged and retried on later passes while the VM stays stopped.
    /// </summary>
    private async Task ClearIdleSinceAsync(IVmScheduleTarget vm, string reason, CancellationToken cancellationToken)
    {
        var name = vm.Name;
        if (_options.DryRun)
        {
            _logger.LogInformation("[DryRun] Would clear the IdleSince tag on VM '{VmName}' ({Reason}).", name, reason);
            return;
        }

        try
        {
            if (await ExecuteWithTimeoutAsync(
                    name, "clear IdleSince",
                    ct => vm.RemoveTagAsync(TagNames.IdleSince, TagNames.AutoStopIdleMinutes, ct),
                    cancellationToken))
            {
                _logger.LogInformation("Cleared the IdleSince tag on VM '{VmName}' ({Reason}).", name, reason);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to clear the IdleSince tag on VM '{VmName}' ({Reason}); it is retried on later passes while the VM stays stopped.",
                name, reason);
        }
    }

    private static string FormatMinutes(TimeSpan? duration) =>
        duration is { } value
            ? Math.Round(value.TotalMinutes, 1).ToString(System.Globalization.CultureInfo.InvariantCulture)
            : "n/a";

    private bool IsDue(
        IReadOnlyDictionary<string, string> tags,
        string cronTag,
        string timeZoneTag,
        DateTimeOffset windowStartUtc,
        DateTimeOffset windowEndUtc)
    {
        if (!tags.TryGetValue(cronTag, out var cron) || string.IsNullOrWhiteSpace(cron))
        {
            return false;
        }

        tags.TryGetValue(timeZoneTag, out var timeZoneId);
        return _evaluator.IsDue(cron, timeZoneId, windowStartUtc, windowEndUtc);
    }
}
