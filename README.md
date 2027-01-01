# Management.Planing.Poker

**Multi-role real-time estimation sessions with Fibonacci and T-shirt sizing, driven by Jira tickets from Scope.**

Planning Poker provides a structured, real-time estimation ceremony for engineering teams. Rather than shouting numbers in a meeting, team members join a SignalR session for a specific ticket, cast their votes privately, and an admin reveals all votes simultaneously. The system supports separate vote tracks per role (Dev, QA, etc.) so different disciplines can estimate independently. Estimation results flow back to Scope (and from there to Jira) without any manual data entry.

Since 2026-11-27 the product is split: ticket data and session control run locally, while the voter page and the live voting hub run on the VM inside [Developer UI](https://github.com/D9bolic/D9bolic.Management.Planing.Capacity) (the standalone voter site `D9bolic.PlanningPoker.Voting` was removed 2026-12-08).

## What's inside

- `D9bolic.PlanningPoker.API` / `D9bolic.PlanningPoker.API.Client` — API and typed client
- `D9bolic.PlanningPoker.SQL` — persistence layer
- `D9bolic.PlanningPoker.UI.Blazor` (+ `.Components`) — session host UI (admin reveal, ticket queue)
- `D9bolic.PlanningPoker.Voting` / `.Voting.Contracts` — voter contracts shared with the Developer UI voting hub

## Depends on (submodules)

- [Api.Client](https://github.com/D9bolic/D9bolic.Api.Client), [Api.Prototyping](https://github.com/D9bolic/D9bolic.Api.Prototyping), [Components.Database](https://github.com/D9bolic/D9bolic.Components.Database), [Components.UI.Blazor](https://github.com/D9bolic/D9bolic.Components.UI.Blazor), [Identity](https://github.com/D9bolic/D9bolic.Identity), [Logging](https://github.com/D9bolic/D9bolic.Logging)

## Build

```bash
git clone --recursive https://github.com/D9bolic/D9bolic.Management.Planing.Poker.git
cd D9bolic.Management.Planing.Poker
dotnet build Management.Planing.Poker.sln -c Release
```

---

Part of the [D9bolic](https://github.com/D9bolic) suite. See [`docs/PlanningPoker.md`](docs/PlanningPoker.md) for the full reference."})