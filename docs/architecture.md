# Architecture

`az-vm-start-stop` is a small, self-owned alternative to Azure's Start/Stop VMs
v2. A single timer-triggered Azure Function periodically scans virtual machines
and starts or deallocates them based on cron expressions stored in resource
tags, evaluated in a per-VM (or default) time zone.

## Components

| Component                                          | File                                                     | Responsibility                                                                                                                                                                                                               |
| -------------------------------------------------- | -------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `ScheduleFunction`                                 | `ScheduleFunction.cs`                                    | Timer trigger (`%ScheduleExpression%`). Resolves the evaluation window from the timer's previous run and delegates to the schedule service.                                                                                  |
| `IVmScheduleService` / `VmScheduleService`         | `Services/VmScheduleService.cs`                          | Orchestrates a pass: enumerates subscriptions/VMs, evaluates tags, decides start/stop/skip, performs the action, and produces a `ScheduleRunSummary`. Owns all logging, counting and error handling.                         |
| `IVmInventory` / `ArmVmInventory`                  | `Services/IVmInventory.cs`, `Services/ArmVmInventory.cs` | Abstraction over the Azure Resource Manager SDK. Yields subscriptions and their VMs; the ARM implementation wraps `ArmClient`, `SubscriptionResource` and `VirtualMachineResource`. Keeps `VmScheduleService` unit-testable. |
| `ICronScheduleEvaluator` / `CronScheduleEvaluator` | `Services/CronScheduleEvaluator.cs`                      | Decides whether a 5-field cron expression has an occurrence in the UTC window, evaluated in a resolved time zone. Uses `NCrontab`.                                                                                           |
| `IdleStopEvaluator`                                | `Services/IdleStopEvaluator.cs`                          | Pure, fail-safe decision for idle-based auto-stop from the `AutoStopIdleMinutes`, `IdleSince` and `IdleHeartbeat` tags (opt-in, heartbeat freshness, post-start grace from Resource Health, idle duration).                  |
| `VmPowerState`                                     | `Services/VmPowerState.cs`                               | Interprets instance-view power-state codes and decides whether a start/stop is applicable.                                                                                                                                   |
| `AutoScheduleOptions`                              | `Options/AutoScheduleOptions.cs`                         | Bound configuration (default time zone, window, subscriptions, dry-run, operation timeout, idle heartbeat max age, post-start grace).                                                                                        |
| `TagNames`                                         | `TagNames.cs`                                            | Tag names that drive behaviour (`AutoStart`, `AutoStop`, `AutoStartTimeZone`, `AutoStopTimeZone`, `AutoStopIdleMinutes`, `IdleSince`, `IdleHeartbeat`).                                                                      |

## Request flow

1. The timer fires on the `ScheduleExpression` cadence (default every 5 minutes).
2. `ScheduleFunction` computes the window `(previousRun, now]` (or a look-back
   window on first run) and calls `VmScheduleService.RunAsync`.
3. `VmScheduleService` enumerates subscriptions via `IVmInventory`. For each VM
   it reads tags, asks `CronScheduleEvaluator` whether `AutoStart`/`AutoStop`
   are due in the window, checks the current power state, and (unless
   `DryRun`) starts or deallocates the VM.
4. When neither cron is due and the VM is opted in with `AutoStopIdleMinutes`,
   the service reads its power state. If the VM is `deallocated` or `stopped`
   and still has `IdleSince`, it deletes that tag (decision 10). If it is
   running, it re-reads its tags and its Resource Health status and asks
   `IdleStopEvaluator` to judge them against the current time, so a slow pass
   or a fresh start can't act on a stale report. If the heartbeat is fresh, the
   VM has been available for the post-start grace period, and it has been idle
   long enough,
   it is deallocated (unless `DryRun`) and its `IdleSince` is cleared.
5. Start/deallocate operations wait for completion, bounded by
   `OperationTimeoutSeconds`. A confirmed action logs both a "…fired" and a
   "…has started/stopped" line.
6. The pass logs a summary: `Scanned / Started / Stopped / Skipped / Failed`.
   Idle stops count as `Stopped`; idle evaluations blocked by the fail safe
   count as `Skipped`.

## Tag contract

- `AutoStart` / `AutoStop`: 5-field cron (`minute hour day-of-month month
  day-of-week`), e.g. `0 9 * * *`. Presence of the tag enables the behaviour.
- `AutoStartTimeZone` / `AutoStopTimeZone` (optional): IANA (e.g.
  `Europe/Amsterdam`) or Windows (e.g. `W. Europe Standard Time`) id. Falls back
  to `AutoSchedule:DefaultTimeZone`, and finally UTC.
- `AutoStopIdleMinutes` (optional, owner-set): positive integer; opts the VM in
  to idle-based auto-stop.
- `IdleSince` / `IdleHeartbeat` (reporter-set): ISO 8601 UTC timestamps written
  by an idle reporter on the VM itself. `IdleSince` is absent or empty while the
  VM is busy; `IdleHeartbeat` is refreshed every ~5 minutes either way. The
  function deletes `IdleSince` from opted-in VMs that are stopped.

## Idle reporting

```mermaid
flowchart LR
    R[Idle reporter on VM] -->|IMDS token| MI[VM system-assigned identity]
    MI -->|Tag Contributor on own VM: PATCH tags| T[(VM tags)]
    F[Schedule function] -->|reads; deletes IdleSince when stopped| T
    F -->|Virtual Machine Contributor: deallocate| VM[VM]
```

The VM never deallocates itself. Its reporter (in
[DevSecNinja/docker](https://github.com/DevSecNinja/docker)) uses the VM's
system-assigned managed identity, granted **Tag Contributor** on that VM only,
to `PATCH <vmResourceId>/providers/Microsoft.Resources/tags/default`
(api-version `2021-04-01`) with `operation: Merge` to set tags and `Delete` to
clear `IdleSince`. It must clear `IdleSince` on shutdown and on boot (before
refreshing `IdleHeartbeat`) so a freshly started VM is not considered idle. The
function stays the only principal that can deallocate, and also clears
`IdleSince` itself while the VM is stopped. See decisions 9 and 10 in
[`docs/decisions.md`](decisions.md).

## Infrastructure (Bicep, `infra/main.bicep`)

- **Function App**: Linux **Flex Consumption**, `dotnet-isolated` 10.0.
- **Identity**: a **user-assigned managed identity**; the app has no secrets.
- **Storage**: identity-based (`Storage Blob Data Owner` within the RG) for
  `AzureWebJobsStorage` and the deployment container.
- **Application Insights**: telemetry sink for the worker.
- **Scope**: the deploy provisions a single, pre-created resource group. The
  broad `Virtual Machine Contributor` grant that lets the function act on VMs
  across subscriptions is a **separate, one-time assignment** made by an admin
  at management-group (or subscription) scope.

## Security model

- No stored credentials. GitHub Actions authenticates to Azure with **OIDC
  federation**; the running function uses its **user-assigned managed identity**.
- Least privilege: the function only needs `Virtual Machine Contributor` over
  the target scope, plus the ability to list the subscriptions it should scan.
  The same role covers its one tag write: deleting `IdleSince` from stopped,
  opted-in VMs.
- VMs that report idleness hold only **Tag Contributor** on themselves. A
  compromised VM can edit its own tags, i.e. get itself started or stopped,
  but cannot act on any other resource.

## Deployment

`.github/workflows/ci-cd.yml`: build + test, then (on `main`) OIDC login,
Bicep deploy and function package deploy. Azure steps are run via the **Azure
CLI** rather than `azure/*` actions (see `docs/decisions.md`). Full setup is in
[`docs/deployment.md`](deployment.md).

See also: [`README.md`](../README.md) for configuration and setup,
[`docs/troubleshooting.md`](troubleshooting.md) for diagnostics, and
[`docs/decisions.md`](decisions.md) for the rationale behind key choices.
