---
tags: [reference]
---

# Planning Poker

**Multi-role real-time estimation sessions with Fibonacci and T-shirt sizing, driven by Jira tickets from Scope. Split since 2026-11-27: ticket data and session control run locally, the voter page and the live voting hub run on the VM inside [Developer UI](DeveloperUI.md) (standalone voter site `D9bolic.PlanningPoker.Voting` removed 2026-12-08).**

---

## Business Purpose

Planning Poker provides a structured, real-time estimation ceremony for engineering teams. Rather than shouting numbers in a meeting, team members join a SignalR session for a specific ticket, cast their votes privately, and an admin reveals all votes simultaneously. The system supports separate vote tracks per role (Dev, QA, etc.) so different disciplines can estimate independently. Estimation results flow back to Scope (and from there to Jira) without any manual data entry.

Ticket data (Jira keys, titles, estimates) stays on the local machine next to Scope; remote voters only reach a voter-only site on the VM that holds no PP data.

**Who uses it:**
- Developers / QA / other team roles — open Developer UI (`/developer/poker`) on the VM, join estimation sessions, submit votes
- Scrum Masters / Tech Leads (`Admin` or `Lead` role) — run sessions from the local head UI or from Scope UI's embedded PP pages: open a ticket for voting, reveal, restart, save final estimates. Admins vote from the head UI too
- Scope.API — feeds unestimated tickets in automatically; reads back results and subscribes to `EstimationCompletedHub`

---

## Key Features

- Two SignalR hubs (see §Two hubs): the **voting hub** on the VM (`https://<D9bolic-VM-IP>:7921/hubs/estimation`, in-memory sessions, no DB) and **`EstimationCompletedHub`** on the local PP API (`https://localhost:7930/hubs/estimation-completed`, one-shot sync to Scope)
- Two estimation scales: **Fibonacci** (numeric) and **T-shirt** (XS/S/M/L/XL/XXL mapped to story-point ranges)
- Per-role vote grouping: each role's votes are tallied separately; admins see live values, non-admins see only "voted/not voted" until reveal
- Join-failure guard: when connecting to the hub or joining a session fails (e.g. an Identity user with no linked Capacity Teammate), the vote buttons are replaced with a warning + Retry — otherwise every vote would be rejected server-side ("You are not in this session") and the selected-card highlight silently reverted. Hub calls also require the fully `Connected` SignalR state (calls during automatic reconnect fail fast with an explicit message)
- Session-runner controls: open ticket for voting, reveal votes, restart round, change estimation type, save final estimate — available to Admin (all tickets) and Lead (own tickets only; see §Session-runner gate), **only in the head UI and Scope UI** (the voter site has no admin pages)
- Voter site needs no REST: everything voters see (ticket key/title/link, estimation type, T-shirt sizes) travels in `SessionTicketDto` over the hub
- Lossless save: the head UI persists to the local PP API first and only then ends the session on the VM; a failed save leaves the session (and its votes) open for a retry
- T-shirt size catalog: Admin-only CRUD in the head UI; Lead and User have read-only access
- Mode-based result selection: Fibonacci ties broken by nearest value to the arithmetic mean (smaller wins); T-shirt ties broken alphabetically
- Role resolution via Capacity.API: on session join, the voting hub looks up the user's `TeamRole` from Capacity (S2S client `planningpoker-to-capacity`) to determine their vote group
- T-shirt size handbook: seeded on startup with size definitions including `MinJiraStoryPoints`/`MaxJiraStoryPoints` mappings

---

## Technical Architecture

### Topology

| Where | Component | Address |
|---|---|---|
| Local PC | PP DB `D9bolic.PlanningPoker` on `.\SQLEXPRESS` | — |
| Local PC | **PP API** `D9bolic.PlanningPoker.API` (REST + `EstimationCompletedHub` + Quartz) | `https://localhost:7930` |
| Local PC | **PP head UI** `D9bolic.PlanningPoker.UI.Blazor` (tickets, T-shirt sizes, settings, session control, admin votes) | `https://localhost:7702` |
| VM `<D9bolic-VM-IP>` | **Voter page + voting hub** inside [Developer UI](DeveloperUI.md) (`D9bolic.Developer.UI.Blazor`) | `https://<D9bolic-VM-IP>:7921/developer/poker`, hub `/hubs/estimation` |

Network constraint: only local → VM outbound works; the VM never calls the local machine. The bridge between the VM hub and the local DB is therefore **the admin's browser** (head UI or Scope UI), which talks to both.

```mermaid
flowchart LR
    subgraph Local["Local PC"]
        DB[("D9bolic.PlanningPoker")]
        API["PP API :7930\nREST + EstimationCompletedHub"]
        Head["PP head UI :7702"]
        ScopeUI["Scope UI :7911\n(embedded PP pages)"]
        ScopeAPI["Scope API :7910"]
        API --- DB
        Head -- "REST via /proxy/planningpoker" --> API
        ScopeUI -- "REST via /proxy/planningpoker" --> API
        ScopeAPI -- "REST push/pull + EstimationCompletedHub" --> API
    end
    subgraph VM["VM <D9bolic-VM-IP>"]
        Voting["Developer UI voter page + voting hub :7921\n/hubs/estimation (in-memory)"]
    end
    Head -- "SignalR (cross-origin)" --> Voting
    ScopeUI -- "SignalR (cross-origin)" --> Voting
    Voters(["Remote voters"]) --> Voting
```

### Projects

| Project | Where | Role |
|---------|-------|------|
| `D9bolic.PlanningPoker.API` | Local | REST API + `EstimationCompletedHub` + Quartz jobs + `POST /Estimations/Sessions/{ticketId}/Complete`. No longer hosts `EstimationHub` |
| `D9bolic.PlanningPoker.UI.Blazor/Server` | Local | Head UI host (OIDC auth-code with client `planningpoker.ui`, token relay, layout shell, same-origin YARP proxy for REST) — hosts the RCL below, rendered fully client-side (`InteractiveWebAssemblyRenderMode`) |
| `D9bolic.PlanningPoker.UI.Blazor/Client` | Local | Thin WASM entry-point project: `Program.cs`, `Routes.razor`, `MainLayout`/`NavMenu`, `wwwroot`. `/` redirects to `/poker`. Everything routable lives in the RCL |
| `D9bolic.PlanningPoker.UI.Components` | Local (head UI, Scope UI) and VM (voter client) | **Razor Class Library** — Planning Poker pages, components, services, models, configuration, theme. `RootNamespace` is pinned to `D9bolic.PlanningPoker.UI.Blazor.Client`. Routes: `/poker` (session board), `/poker/tickets` (Admin), `/poker/tshirt-sizes` (Admin). `VoteButtons`, `VotersGrid`, `EstimationSessionPanel` are REST-free in voter mode |
| `D9bolic.Developer.UI.Blazor/Server` | VM | Developer UI host (formerly standalone `D9bolic.PlanningPoker.Voting`, removed 2026-12-08): OIDC with client `capacity.ui` (scope `planningpoker.api` added), hosts the voting hub, OpenIddict validation (audience `planningpoker.api`), Capacity S2S client, CORS for the local head UI / Scope UI origins, Kestrel `https://0.0.0.0:7921` |
| `D9bolic.PlanningPoker.Voting/Client` | VM | WASM voter client: one page — waiting room + active session (vote buttons, voters grid, reveal state, ticket key/title/link). No admin pages, no ticket list, no REST calls |
| `D9bolic.PlanningPoker.Voting.Contracts` | shared | net10.0, no dependencies: voting hub DTOs (`SessionTicketDto`, `SessionResultDto`, `VoteResultDto`, `SessionOutcomeDto`) and method/event names, referenced by the voting server and the RCL |
| `D9bolic.PlanningPoker.API.Client` | Local | Generated typed client consumed by Scope.API and the RCL |
| `D9bolic.PlanningPoker.SQL` | — | SQL schema (dacpac) |

### Two hubs

1. **Voting hub** (VM, `https://<D9bolic-VM-IP>:7921/hubs/estimation`) — in-memory sessions only (`ISessionStateManager`, moved here from the PP API), no DB. Clients: the voter site (same origin), the local head UI (cross-origin WASM) and Scope UI's embedded PP components (cross-origin).
2. **`EstimationCompletedHub`** (local PP API, `/hubs/estimation-completed`) — unchanged contract: a receive-only broadcast hub protected by the `S2SOnly` policy. The completion endpoint broadcasts `EstimationCompleted` here; Scope.API's `EstimationCompletedHubClient` subscribes (URL `https://localhost:7930`). `S2SOnly` requires the token's `client_id` to be in a configured allow-list (default `scope-to-planningpoker`) instead of only the `planningpoker.api` scope, because user tokens from `planningpoker.ui` and `scope.ui` also carry that scope.

**Group topology per ticket (voting hub):**
- `session_{ticketId}` — all participants (voters and admins)
- `admins_{ticketId}` — admins only (receive full vote values before reveal)
- `lobby` — waiting area; receives the currently open sessions and newly opened tickets

**Voting hub methods** (role checks: Admin/Lead from token roles; teammate role via Capacity S2S):

| Method | Caller | Description |
|--------|--------|-------------|
| `JoinLobby()` | Any | Adds caller to the lobby group; the lobby receives the **currently open sessions** (`SessionTicketDto`s), not a DB queue |
| `OpenSession(SessionTicketDto)` | Admin or Lead | Replaces the old `SelectTicket(int)`: creates the in-memory session and broadcasts `OnTicketSelected(SessionTicketDto)` to the lobby |
| `JoinSession(ticketId)` | Any | Resolves role via Capacity; registers as voter; sends current session state; broadcasts `OnVoterChanged`. EstimationType comes from the session |
| `SubmitVote(ticketId, value)` | Any | Records vote (hidden from non-admins); broadcasts `OnVoteSubmitted` and `OnAdminVoteDetail` |
| `RequestReveal(ticketId)` | Admin or Lead | Sets status to Revealed; broadcasts `OnRevealed` with all vote values |
| `RestartVote(ticketId)` | Admin or Lead | Clears all votes; resets status to Voting; broadcasts fresh state |
| `ChangeEstimationType(ticketId, type)` | Admin or Lead | Switches Fibonacci ↔ T-shirt, clears votes, broadcasts fresh state |
| `GetSessionResult(ticketId) : SessionResultDto` | Admin or Lead | Non-destructive read of the revealed votes |
| `EndSession(ticketId, SessionOutcomeDto)` | Admin or Lead | Removes the session, sends `OnSessionEnded` to the session group, updates the lobby |
| `OnDisconnectedAsync` | Framework | Removes voter from all sessions; notifies peers via `OnVoterChanged` |

> Single-instance constraint: the session state is an in-memory singleton on the VM; a VM or service restart loses open sessions.

### Save flow

The hub-side `SaveEstimate` is gone. The head UI (or Scope UI) saves in three steps:

1. `GetSessionResult(ticketId)` on the VM voting hub.
2. `POST https://localhost:7930/Estimations/Sessions/{ticketId}/Complete` (Admin/Lead policy; Admins may complete any ticket, Leads only tickets whose `OwnerSubjectId` is their own `sub`, otherwise 403; body: the result plus the chosen final values). `SessionCompletionService` looks up T-shirt sizes, persists `TicketEstimation` rows and the ticket estimate, and broadcasts `EstimationCompleted` on `EstimationCompletedHub`. Idempotent per ticket: re-posting replaces the ticket's estimations.
3. On 2xx, `EndSession(ticketId, outcome)` on the VM.

If the POST fails, the session stays open on the VM and the admin retries — no votes are lost. If the admin's browser closes between the POST and `EndSession`, reopening the head UI shows the session via `JoinLobby` and saving again is safe. Completed sessions are not kept on the VM.

**Mode calculation:** votes are grouped by value and ordered by count descending. Fibonacci tie-break snaps to the Fibonacci number nearest to the arithmetic mean of tied values (smaller wins on equal distance); T-shirt tie-break is alphabetical.

### Browser → API: same-origin proxy (REST only)

The head UI and Scope UI WASM clients never call the PP API port directly for REST. `API:URL:PlanningPoker` in `Client/wwwroot/appsettings.{Azure,local}.json` is relative (`/proxy/planningpoker`), resolved against the UI origin through `NavigationManager`. The UI Server forwards it with YARP (`Server/Proxy/ApiReverseProxyExtensions.cs`): `/proxy/{lower-case key}/{**rest}` → `{API:URL:key}/{rest}` from the **Server** config (`https://localhost:7930` locally). The bearer header passes through; the APIs authorize it themselves.

The SignalR hub is **not** proxied any more: `API:URL:PlanningPokerHub` points the WASM client straight at the VM (`https://<D9bolic-VM-IP>:7921`), cross-origin, allowed by the voting server's CORS policy. Because the VM uses a self-signed certificate, the browser must trust `<D9bolic-VM-IP>:7921` (e.g. by having opened Developer UI once); otherwise the connection fails as "CORS request did not succeed, status (null)".

### Configuration

| Setting | Head UI (local) | Scope UI (local) | Voter client (VM) |
|---|---|---|---|
| `API:URL:PlanningPoker` (REST, WASM client) | `/proxy/planningpoker` → Server `https://localhost:7930` | `/proxy/planningpoker` → Server `https://localhost:7930` | — |
| `API:URL:PlanningPokerHub` (in `IPlanningPokerApiConfiguration`) | `https://<D9bolic-VM-IP>:7921` | `https://<D9bolic-VM-IP>:7921` | same origin |

Scope.API: `API:URL:PlanningPoker` = `https://localhost:7930` (REST push/pull + `EstimationCompletedHubClient`).

VM secrets come from `/etc/d9bolic/developer-ui.env`, keys prefixed `D9bolic.Developer.UI.Blazor.Server.` (Identity authority, UI client secret, validation client credentials, Capacity URL + S2S credentials).

### Embedding `D9bolic.PlanningPoker.UI.Components` in another Blazor host

`AddPlanningPokerUiComponents(this IServiceCollection)` is the single DI entry point — it registers MudBlazor/Radzen rendering services, the domain services (`ITicketService`, `ITShirtSizeService`), the SignalR hub client (`IPlanningPokerHubService`), a default WASM-oriented `IHubAccessTokenProvider` (`BrowserHubAccessTokenProvider`), the `IPlanningPokerApiConfiguration` implementation, and the `ID9bolicPlanningPokerAPIClient`. Prerequisites for the embedding host:

- Config keys **`API:URL:PlanningPoker`** (REST) and **`API:URL:PlanningPokerHub`** (voting hub origin) must resolve in the WASM client config (`IPlanningPokerApiConfiguration`, source-generated via `D9bolic.Generator.Configuration`). Relative values starting with `/` are resolved against the host origin via `NavigationManager`.
- A `BrowserTokenMiddleware` registration must already exist in the container (comes from `D9bolic.Identity.Client`'s browser-token-auth setup).
- The host's `<Router>` `AdditionalAssemblies` (and `MapRazorComponents<T>().AddAdditionalAssemblies(...)`) must include the RCL's assembly so `/poker*` routes resolve.
- The host's origin must be in the voting server's CORS allow-list.

**Consumer:** `D9bolic.Scope.UI.Blazor` embeds this RCL so a lead can run Poker sessions from inside Scope UI — see [Scope.md § Embedded products](Scope.md#embedded-products). Its user tokens already carry `planningpoker.api`, so they are accepted by the VM voting hub.

### Data Model

| Entity | Description |
|--------|-------------|
| `Ticket` | Estimation queue entry: `JiraTicketId`, `JiraTicketKey`, `JiraTicketName`, `JiraTicketPriority`, `EstimationType`, `Estimation` (legacy single-value field) |
| `TicketEstimation` | Per-role result row: `TicketId`, `Role`, `EstimationType`, `Value`, `MinPoints`, `MaxPoints` |
| `TShirtSize` | Lookup: `Name`, `MinJiraStoryPoints`, `MaxJiraStoryPoints` |

The `TicketEstimation` table stores one row per role per ticket, replacing the legacy `Ticket.Estimation` single-value field. The old field is still written for backward compatibility (Dev role value preferred, or first available). The DB lives only on the local machine; the VM copy was removed after syncing it to local.

### REST Controllers

Standard CRUD controllers for `Ticket`, `TicketEstimation`, and `TShirtSize` are generated via `D9bolic.Generator.API.CRUD`. The `TicketService` also exposes `GetUnestimated()` (`GET /Tickets/Unestimated`) and `GetUnestimatedForUser(sub)` (`GET /Tickets/Unestimated/Mine`, the caller's own queue). New: `POST /Estimations/Sessions/{ticketId}/Complete` (see §Save flow).

### Background Jobs

None. `PlanningQueueRefreshJob` (and Quartz) was removed from the PP API with `EstimationHub`: it only pushed `OnQueueRefreshed` to `user_{sub}` groups on that hub. The head UI's `TicketListPanel` now reloads the queue over REST every 5 minutes (`PeriodicTimer`) and after each save.

### S2S Integrations

**Incoming (Scope.API → PlanningPoker.API, local):**
- `UnestimatedTicketsPushJob` upserts open Scope tickets into PP via the `TicketResource` REST endpoint
- `EstimatedTicketsPullJob` reads completed estimations from PP and writes them back to Scope
- `EstimationCompletedHubClient` subscribes to `EstimationCompletedHub` with the `scope-to-planningpoker` client

**Outgoing (voting server → Capacity.API, VM):**
- On `JoinSession`, the voting hub calls `GET /Teammates/IdentityUser/{sub}` on Capacity.API with the `planningpoker-to-capacity` S2S client to resolve the user's `TeamRole`. The PP API no longer calls Capacity.

### Session-runner gate

The ticket-list panel and session-admin controls (reveal / save / restart) in `Index.razor` are gated by `_isAdmin || _isLead`. A Lead's queue is limited to their own tickets because `GET /Tickets/Unestimated/Mine` returns only tickets whose `OwnerSubjectId` matches the caller's `sub`. `ICurrentUserContext` exposes `bool IsLead` alongside `bool IsAdmin`. T-shirt size catalog management (`TShirtSizesPage.razor`) remains `[Authorize(Roles="Admin")]`.

Leads working remotely (voter site only) can no longer run sessions: session control exists only in the head UI and Scope UI.

### Auth and SSO

One logical app "Planning Poker" = **one OIDC client `planningpoker.ui` + one resource `planningpoker.api`**:

- `planningpoker.ui` is seeded with `signin-oidc` redirect URIs on port 7702 for every `Seed:RedirectUriBaseUrls` host (`https://<D9bolic-VM-IP>`, `https://localhost`), so the VM voter site and the local head UI are both valid redirect targets with the same client and secret. No extra Identity client or scope.
- Both the local PP API and the VM voting hub validate audience `planningpoker.api` with the same resource credentials.
- Identity CORS lists `https://localhost:7702` (head UI); the VM voter origin `:7702` was dropped with the standalone voter site.
- Session-runner capability comes from the `Admin` or `Lead` role claim in the token.

### Startup Seed

`SeedDefaultHandbookSetup.Execute(app.Services)` runs at PP API startup to ensure T-shirt size definitions are present in the database.

### UI Components

All of the following live in the `D9bolic.PlanningPoker.UI.Components` RCL.

| Component | Description |
|-----------|-------------|
| `EstimationSessionPanel.razor` | Main estimation panel: vote buttons, voter grid, admin controls |
| `VoteButtons.razor` | Renders Fibonacci or T-shirt vote buttons depending on session type (T-shirt sizes from `SessionTicketDto` in voter mode) |
| `VotersGrid.razor` | Displays voters grouped by role; shows vote values after reveal |
| `TicketListPanel.razor` | Displays the unestimated ticket queue (head UI / Scope UI) |
| `Pages/Index.razor` (`/poker`) | Landing page / session selector |
| `Pages/Admin/` (`/poker/tickets`, `/poker/tshirt-sizes`) | Admin-specific controls (T-shirt size catalog CRUD, ticket list) |

---

## Deployment

| Item | Value |
|------|-------|
| PP API | Local Windows service `D9bolic.PlanningPoker.API`, `C:\Work\Other\Work\PlanningPoker\API`, `https://localhost:7930` — pipeline `planningpoker-api.yml` |
| PP head UI | Local Windows service `D9bolic.PlanningPoker.UI.Blazor.Server`, `C:\Work\Other\Work\PlanningPoker\Site`, `https://localhost:7702` — pipeline `planningpoker-ui.yml` |
| Voter page + voting hub | Hosted by Developer UI: VM systemd unit `d9bolic-developer-ui`, `/opt/d9bolic/developer-ui`, `https://<D9bolic-VM-IP>:7921` — pipeline `developer-ui.yml` |
| VM env file | `/etc/d9bolic/developer-ui.env` |
| Database | `D9bolic.PlanningPoker` on local `.\SQLEXPRESS` only |
| Removed from the VM | units `d9bolic-planningpoker-api` / `d9bolic-planningpoker-ui`, `/opt/d9bolic/planningpoker-{api,ui}`, their env files, the VM copy of the PP DB |

The local pipelines follow the same pattern as `scope-api.yml` / `scope-ui.yml`: Build on the `Local` agent with the default publish profile, then `templates/build-deploy-windows-service.yml`; machine-specific config stays in `appsettings.local.json` next to the executable. See [Operations](Operations.md) for the pipeline table.

---

## Cross-Product Relationships

- **Scope.API → PlanningPoker.API** (local): Scope pushes unestimated tickets into PP (S2S) and pulls estimation results back (and eventually to Jira); it also subscribes to `EstimationCompletedHub` for immediate sync
- **Scope.UI → voting hub** (local → VM): embedded PP pages open/run sessions on the VM hub and save through the local PP API
- **Voting server → Capacity.API** (VM): role lookup on every `JoinSession` via `planningpoker-to-capacity`
- **Identity.API**: one OIDC client `planningpoker.ui` and resource `planningpoker.api` for both the local and the VM sites; `Admin` and `Lead` role claims gate session control
