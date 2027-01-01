# Design decisions

Lightweight decision log. Each entry captures a choice, why it was made, and
the alternatives considered.

## 1. Scan all accessible subscriptions by default

**Decision.** When `AutoSchedule:SubscriptionIds` is empty, enumerate every
subscription the managed identity can access (`ArmClient.GetSubscriptions()`),
not just the identity's _default_ subscription.

**Why.** The function's `Virtual Machine Contributor` role is typically assigned
at **management-group** scope, so target VMs live in many subscriptions. The
previous behaviour (`GetDefaultSubscriptionAsync`) scanned only one subscription,
so VMs elsewhere were never seen — the root cause of the original "VM not
starting" bug. Configuring `SubscriptionIds` still restricts the scan when
desired.

**Alternatives.** Keep default-subscription-only (rejected: surprising, and the
common MG-level assignment makes it wrong); require `SubscriptionIds` always
(rejected: poor out-of-box experience).

## 2. Full step-by-step, structured logging

**Decision.** Log each step of a pass at `Information` with structured scopes
(`RunId`, `VmName`, `ResourceGroup`, `SubscriptionId`, `Action`): subscriptions
scanned, each VM's actual tag keys and raw cron values, the full cron evaluation
(resolved zone + UTC offset + local window + next occurrence + `due`), the power
state, and the action taken.

**Why.** The original issue was undiagnosable from logs. Rich, filterable logs
turned a multi-hour guessing game into a single query. See
`docs/troubleshooting.md`.

**Trade-off.** More log volume. Acceptable for the expected fleet size; can be
gated behind a verbose flag later if needed.

## 3. Remove the App Insights sub-`Warning` log filter — after AI setup

**Decision.** In `Program.cs`, remove the `LoggerFilterRule` that the isolated
worker's `ConfigureFunctionsApplicationInsights()` installs (which drops logs
below `Warning`), and register that removal **immediately after** the AI setup
so it runs last and wins.

**Why.** `Information` diagnostics never reached App Insights. Registering the
removal earlier (e.g. in a preceding `ConfigureLogging` block) does not work —
the rule is re-added afterwards.

## 4. Wait for completion with a bounded timeout

**Decision.** Start/deallocate use `WaitUntil.Completed`, awaited under a
`OperationTimeoutSeconds` (default 45s) timeout. Log both when the action is
fired and when it is confirmed complete; on timeout, log a warning and still
count the action (it continues in Azure).

**Why.** `WaitUntil.Started` returns on request acceptance, so we couldn't
truthfully log "has started/stopped". The timeout stops a single pass from
blocking indefinitely on a slow operation.

## 5. Abstract the ARM SDK behind `IVmInventory`

**Decision.** `VmScheduleService` depends on `IVmInventory` /
`IVmSubscriptionScope` / `IVmScheduleTarget` instead of `ArmClient` directly;
`ArmVmInventory` is the production implementation.

**Why.** The ARM SDK types are effectively unmockable, so the orchestration
(multi-subscription scanning, decisions, dry-run, counting, error handling) was
untested. The abstraction enables `VmScheduleServiceTests` with faked
subscriptions/VMs and locks in the multi-subscription behaviour in CI.

## 6. Prefer Azure CLI over `azure/*` GitHub Actions

**Decision.** The deploy workflow logs in and deploys via the **Azure CLI**
(`az login --federated-token`, `az deployment group create`) instead of
`azure/login` and `azure/arm-deploy`.

**Why.** Those actions still ship the deprecated **node20** runtime with no
node24 release, triggering deprecation warnings. The CLI is preinstalled on the
runner, has no node runtime, and is better maintained. OIDC (`id-token: write`)
is preserved — still no stored secrets.

## 7. Devcontainer includes the full toolchain

**Decision.** The devcontainer adds features for the **.NET 10 SDK**, **Azure
CLI** and **Azure Functions Core Tools**, plus C#/Functions/Bicep extensions.
The .NET SDK is pinned to the exact version the CI and release workflows
install, not a channel such as `10.0`, so a rebuild uses the same SDK as CI.
Renovate updates both as the `dotnet-sdk` dependency, through the shared
devcontainer manager in DevSecNinja/.github.

**Why.** The base dotfiles image ships general tooling but not this service's
toolchain, so `dotnet`, `func` and `az` were unavailable for local development.

## 8. No VNet integration / private networking

**Decision.** The Function App and its storage account keep public networking
(no VNet integration, no private endpoints, no default-deny storage firewall).
Related checkov findings (`CKV_AZURE_35`, `CKV_AZURE_222`, etc.) are documented
as intentional `//checkov:skip` suppressions in `infra/main.bicep`.

**Why.** VNet integration on Flex Consumption is technically supported, but it
requires a delegated subnet plus Private Endpoint resources, which add ongoing
cost and operational complexity aimed at production/regulated workloads. This is
a lean, low-stakes personal deployment: a timer-only function with no inbound
HTTP surface, whose storage is already hardened (TLS 1.2, HTTPS-only,
identity-based access with no shared key, no public blob). The added networking
cost/complexity is not justified here.

**Revisit if.** The workload moves to a production/regulated tenant, or storage
must be reachable only privately. Tracking: closed issue #28.

## 9. Idle-based auto-stop via self-reported tags

> Amended by decision 10: the function no longer only reads the idle tags; it
> also deletes `IdleSince` from stopped VMs.

**Decision.** A VM opted in with `AutoStopIdleMinutes` reports idleness by
writing `IdleSince` and `IdleHeartbeat` tags **on itself**, using its
system-assigned managed identity with the built-in **Tag Contributor** role
scoped to that VM only. The existing timer function reads the tags and is still
the only principal that deallocates. It acts only on a running VM with a fresh
heartbeat (`AutoSchedule:IdleHeartbeatMaxAgeMinutes`, default 15) that has been
idle for at least the opted-in minutes; anything missing, stale, unparseable or
more than 2 minutes in the future (clock-skew tolerance) means no action and a
warning. Before deciding, it re-reads the VM's tags and the clock, so a slow
pass can't act on a heartbeat that has since gone stale or an `IdleSince` the
reporter has since cleared.

**Why.** Only the VM knows whether it is busy (containers, sessions, jobs), but
the control plane is where the deallocate permission and the logging already
live. Tags are a channel both sides can use with no new infrastructure, and
`Tag Contributor` on one VM cannot start, stop or modify it: the worst a
compromised VM can do is edit its own tags, which at most gets that same VM
started or stopped. The heartbeat makes a dead or removed reporter fail safe,
since its leftover `IdleSince` would otherwise look like a long idle period.
Running idle stop only when no cron action is due keeps it from fighting an
`AutoStart` in the same pass; a just-started VM has no fresh idle report anyway,
provided the reporter clears `IdleSince` on boot.

**Alternatives.**

- _Let the VM deallocate itself_ (e.g. `Virtual Machine Contributor` on its own
  VM, or `shutdown` inside the guest). Rejected: the VM would hold a
  control-plane write role over itself, and an in-guest shutdown stops the OS
  but keeps the VM allocated and billed. It also bypasses the function's dry
  run and logging.
- _A queue or HTTP endpoint the VM posts to._ Rejected: needs a new resource,
  a new trigger and inbound surface (decision 8 keeps the app timer-only), plus
  per-VM credentials for the queue. Tags need none of that.
- _Infer idleness from Azure Monitor metrics_ (CPU, network). Rejected: low CPU
  does not mean idle for every workload, and it needs agents/data collection
  and extra permissions; the VM can judge its own activity better.

## 10. Guard against stale idle reports after a start

**Decision.** This replaces decision 9's "the function only reads tags". Two
guards:

- The function deletes the `IdleSince` tag (and only that tag) from a VM opted
  in with `AutoStopIdleMinutes` when it sees the VM `deallocated` or `stopped`,
  and right after its own idle deallocate. It does that with a VM `PATCH` under
  its existing `Virtual Machine Contributor` role, conditional on the ETag it
  just read, so a concurrent tag edit can't be overwritten. Every delete is
  logged; a failed delete is a warning, never fails the pass, and is retried on
  later passes while the VM stays stopped. `DryRun` only logs it.
- It skips the idle stop until the VM has been `Available` in Resource Health
  for `AutoSchedule:PostStartGraceMinutes` (default 20), and fails safe with a
  warning when Resource Health can't be read.
  `Microsoft.ResourceHealth/availabilityStatuses/read` is part of
  `Virtual Machine Contributor`.

**Why.** After a start the tags still hold the previous boot's `IdleSince` next
to a heartbeat that can still look fresh, until the reporter's first run after
boot. Booting, IMDS or the network can delay that run, and in that window the
function could deallocate the VM again while its owner is logging in. Resource
Health's "available since" time is lifecycle-specific: it moves on a start,
restart or a reboot from inside the guest, but not on tag writes or extension
updates, and it is on Azure's clock. Clearing `IdleSince` while the VM is down
removes the stale report at its source, whatever the boot timing.

**Alternatives.**

- _A grace period from the instance view's `ProvisioningState/succeeded` time._
  Rejected: that time moves on every control-plane operation, including the
  reporter's own tag writes every 5 minutes, so the grace would never end.
- _Compare that time with `IdleHeartbeat`._ Rejected: it compares Azure's clock
  with the guest's, so a skewed guest clock either lets a stale report through
  or blocks idle stops for good.
- _Rely on the reporter alone._ Rejected: it can't run before the guest has
  booted, which is exactly the window at risk.
- _Read start events from the Activity Log._ Rejected: extra permissions and
  ingestion delays of minutes.

**Limit.** Resource Health can lag a state change by a few minutes, so a stop
and start completed within one pass might not register, and neither guard would
see it. A deallocate or stop shuts the guest down gracefully, so the reporter
clearing `IdleSince` on shutdown closes that gap for normal stops. It should
also clear it on boot, before refreshing `IdleHeartbeat`.

## 11. Target .NET 10 (LTS)

**Decision.** The function targets `net10.0` and runs on Flex Consumption as
`dotnet-isolated` 10.0. CI pins a .NET 10 SDK, and Renovate keeps it below 11.0.

**Why.** .NET 8 and Azure Functions support for it ended on 2026-11-10, and
Microsoft.Extensions 11.x packages no longer support `net8.0`. .NET 10 is the
current LTS, supported until November 2028. Odd-numbered (STS) releases are
skipped: move to the next LTS on purpose.
