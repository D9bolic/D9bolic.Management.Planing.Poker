# PlanningPoker — Hand-Run Migrations

PlanningPoker is the **one** D9bolic database that is **not** deployed via DACPAC/SqlPackage.
Its schema evolves through ordered, idempotent, hand-written SQL scripts in this folder, applied
by `scripts/run-pp-migrations.sh`.

## Why not DACPAC?

The other DBs use SSDT `.sqlproj` → `.dacpac`, where SqlPackage diffs the declarative
`Tables/*.sql` source against the live DB. Mixing that with hand-written ordered migrations is a
trap: a DACPAC publish reconciles only to the declarative model and would **orphan** these
`NNN_*.sql` scripts (and any data backfills they carry, like 006). To avoid two competing sources
of truth, PlanningPoker stays fully imperative — every schema/data change is a numbered migration
here, and nothing reconciles it behind your back.

> Note: `D9bolic.PlanningPoker.SQL/Tables/*.sql` still exists and is kept in sync by hand as
> living documentation of the current schema. It is **not** published to any DB.

## File convention

```
NNN_ShortDescription.sql      -- the migration (NNN = zero-padded, strictly increasing)
NNN_README.md                 -- optional operator runbook for a specific migration
```

- `NNN` must be unique and increasing; the runner applies files in numeric order.
- Every migration MUST be **idempotent** (guard with `IF NOT EXISTS` / `WHERE ... IS NULL`, etc.)
  so re-running is always safe.
- Migrations may use SQLCMD `:setvar` directives (e.g. 006 resolves the admin from the Identity
  DB across databases); the runner invokes `sqlcmd -i`, which honours them.

## How migrations are tracked

The runner maintains `[dbo].[__MigrationHistory]` (`MigrationId`, `AppliedAtUtc`) in the
PlanningPoker DB. Each migration is recorded after it succeeds, so:

- The applied set is always known — no guessing which scripts have run.
- Re-running the runner skips already-applied migrations.
- A new migration just needs to be dropped into this folder; the next run picks it up.

## Running

On the VM (or any host with `sqlcmd` and access to the SQL instance):

```bash
DB_PASSWORD='<d9bolic-password>' bash scripts/run-pp-migrations.sh
```

Overridable env vars: `SQL_SERVER` (default `tcp:127.0.0.1,1433`), `DB_NAME`
(default `D9bolic.PlanningPoker`), `DB_USER` (default `d9bolic`), `MIGRATIONS_DIR`, `SQLCMD`.

## Baselining an existing database (one-time)

If the PlanningPoker DB already had migrations applied by hand **before** `__MigrationHistory`
existed, the runner would re-run them. That is safe (all migrations are idempotent), but to keep
the history honest you can pre-seed the rows for migrations already applied. Example — mark 001–006
as applied without re-running them:

```sql
USE [D9bolic.PlanningPoker];
IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name='__MigrationHistory' AND schema_id=SCHEMA_ID('dbo'))
    CREATE TABLE [dbo].[__MigrationHistory] (
        [MigrationId] NVARCHAR(255) NOT NULL PRIMARY KEY,
        [AppliedAtUtc] DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());

INSERT INTO [dbo].[__MigrationHistory] ([MigrationId])
SELECT v.id FROM (VALUES
    ('001_TShirtSize_AddRange'),
    ('002_Ticket_AddJiraKey'),
    ('003_ticket_estimation'),
    ('004_Ticket_UQ_verify'),
    ('005_Ticket_AddOwnerSubjectId'),
    ('006_Ticket_BackfillOwnerToAdmin')
) v(id)
WHERE NOT EXISTS (SELECT 1 FROM [dbo].[__MigrationHistory] h WHERE h.MigrationId = v.id);
```

(The `MigrationId` is the filename without the `.sql` extension.)
