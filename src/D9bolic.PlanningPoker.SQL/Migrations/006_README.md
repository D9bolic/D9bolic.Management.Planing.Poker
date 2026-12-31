# Migration 006 — Operator Runbook

**Script:** `006_Ticket_BackfillOwnerToAdmin.sql`
**Scope:** Attributes all pre-existing Planning Poker tickets to the seed admin user
(`admin@d9bolic.local`) by setting `[dbo].[Ticket].[OwnerSubjectId]` to the admin's SSO subject id
on every ticket where it is currently `NULL`. This is the Planning Poker counterpart to Scope
migration 015 (which backfilled `[Scope.User.Ticket]` links to the same admin).

---

## 1. Why this is needed

Migration 005 added `OwnerSubjectId` as a **nullable** column. Every ticket that existed before that
migration — and every ticket pushed before the Scope `UnestimatedTicketsPushJob` started carrying an
owner — has `OwnerSubjectId = NULL`. NULL-owner tickets are **invisible** to:

- `GET /Tickets/Unestimated/Mine` → `TicketService.GetUnestimatedForUser(sub)` filters
  `t.OwnerSubjectId == subjectId`.
- `PlanningQueueRefreshJob` / `EstimationHub` per-user (`user_{sub}`) queue broadcasts, which group by
  `OwnerSubjectId` and skip NULL owners.

So until this runs, the per-user PP panels appear empty even though tickets exist in the DB (only the
global admin endpoint `GET /Tickets/Unestimated` shows them).

---

## 2. Prerequisites

1. **Migration 005 applied** — the `OwnerSubjectId` column must exist.
2. **Same SQL Server instance** — the PlanningPoker DB and the Identity DB (`D9bolic.Identity`) must
   be on the same instance; the script uses three-part naming
   `[$(IdentityDb)].[dbo].[AspNetUsers]` to resolve the admin GUID. If they are on separate
   instances, look up the admin's `Id` from the Identity DB and set `@AdminSubjectId` directly in the
   script (comment out the cross-DB `SELECT`).
3. **Identity DB name override (if needed)** — edit the `:setvar IdentityDb "..."` directive at the
   top if your Identity DB is not named `D9bolic.Identity`.
4. **Admin email override (if needed)** — set `@AdminEmail` inside the script if your deployment uses
   a different admin email. If the admin is not found, the script raises an error, rolls back, and
   stops — it never stamps a NULL owner.

---

## 3. How to run

### sqlcmd (recommended — honours `:setvar`)

```bash
sqlcmd -S <server> -d <PlanningPokerDbName> -i 006_Ticket_BackfillOwnerToAdmin.sql
```

Example:

```bash
sqlcmd -S localhost -d D9bolic.PlanningPoker -i 006_Ticket_BackfillOwnerToAdmin.sql
```

### SSMS

Enable **Query → SQLCMD Mode** before executing (otherwise `:setvar` is a syntax error), select the
PlanningPoker DB in the toolbar, then F5.

---

## 4. Verification

Run against the **PlanningPoker DB** after the migration:

```sql
-- No ticket should remain unowned.
SELECT COUNT(*) AS UnownedTickets
FROM [dbo].[Ticket]
WHERE [OwnerSubjectId] IS NULL;
-- Expected: 0

-- All tickets should carry the admin's sub.
SELECT [OwnerSubjectId], COUNT(*) AS Tickets
FROM [dbo].[Ticket]
GROUP BY [OwnerSubjectId];
-- Expected: one group, OwnerSubjectId = the admin's AspNetUsers.Id GUID.
```

Cross-check the admin GUID against the Identity DB:

```sql
SELECT [Id], [Email] FROM [D9bolic.Identity].[dbo].[AspNetUsers]
WHERE [Email] = 'admin@d9bolic.local';
```

---

## 5. Re-run safety

Fully idempotent. The `UPDATE` only touches rows `WHERE OwnerSubjectId IS NULL`, so a second run
reports `0` rows affected. Tickets already owned by a real user are never reassigned.

---

## 6. Rollback

Additive/repair only (it fills a NULL column). To undo (only safe before users rely on the data):

```sql
DECLARE @AdminSubjectId NVARCHAR(450);
SELECT @AdminSubjectId = [Id] FROM [D9bolic.Identity].[dbo].[AspNetUsers]
WHERE [Email] = 'admin@d9bolic.local';

UPDATE [dbo].[Ticket]
SET    [OwnerSubjectId] = NULL
WHERE  [OwnerSubjectId] = @AdminSubjectId;
```

> **Warning:** this also nulls owners legitimately set to the admin by the Scope push job. Roll back
> only if you are certain no real admin-owned tickets should retain their owner.
