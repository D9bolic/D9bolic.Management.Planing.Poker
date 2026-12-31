-- Migration 006: Attribute all existing Planning Poker tickets to the seed Admin user
-- ("Seed Admin User" / admin@d9bolic.local).
--
-- Background: migration 005 added [dbo].[Ticket].[OwnerSubjectId] as NULLABLE, so every ticket that
-- existed before per-user ownership (and every ticket pushed before the Scope push job carried an
-- owner) has OwnerSubjectId = NULL. NULL-owner tickets are invisible to the per-user PP endpoints
-- (GetUnestimatedForUser filters t.OwnerSubjectId == subjectId) and the per-user queue broadcasts.
-- This mirrors Scope migration 015, which backfilled [Scope.User.Ticket] links to the same admin.
--
-- This script resolves the admin's SSO subject id (the AspNetUsers.Id / `sub` claim) from the
-- Identity DB and stamps it onto every ticket whose OwnerSubjectId is currently NULL.
--
-- IDEMPOTENT: only NULL-owner rows are updated; re-running reports 0 rows affected.
--
-- PREREQUISITE: the PlanningPoker DB and the Identity DB (D9bolic.Identity) are on the SAME SQL
-- Server instance (three-part naming is used to resolve the admin GUID across databases). If they
-- are on separate instances, look up the admin's Id manually from the Identity DB and set
-- @AdminSubjectId directly below (comment out the cross-DB SELECT).
:setvar IdentityDb "D9bolic.Identity"

SET XACT_ABORT ON;
SET NOCOUNT ON;
GO

BEGIN TRAN;

-- 1. Resolve the admin user (admin@d9bolic.local) GUID (the SSO sub) from the Identity DB.
DECLARE @AdminEmail     NVARCHAR(256) = N'admin@d9bolic.local'; -- override here if your admin differs
DECLARE @AdminSubjectId NVARCHAR(450);

SELECT @AdminSubjectId = u.[Id]
FROM [$(IdentityDb)].[dbo].[AspNetUsers] u
WHERE u.[Email] = @AdminEmail;

-- Guard: the admin user must exist in the Identity DB. Never stamp a NULL owner.
IF @AdminSubjectId IS NULL
BEGIN
    RAISERROR(N'Migration 006: admin user %s not found in the Identity DB. Set @AdminEmail manually.', 16, 1, @AdminEmail);
    ROLLBACK TRAN;
    RETURN;
END

PRINT CONCAT(N'Migration 006: admin sub = ', @AdminSubjectId);

-- 2. Backfill OwnerSubjectId for every ticket that has no owner yet.
UPDATE [dbo].[Ticket]
SET    [OwnerSubjectId] = @AdminSubjectId
WHERE  [OwnerSubjectId] IS NULL;

PRINT CONCAT(N'Tickets attributed to admin: ', @@ROWCOUNT);

COMMIT TRAN;
GO
