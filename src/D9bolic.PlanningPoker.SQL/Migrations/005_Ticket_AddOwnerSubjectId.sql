-- Migration 005: Add OwnerSubjectId column to [dbo].[Ticket]
-- OwnerSubjectId holds the SSO subject identifier (sub claim) of the ticket's owning user.
-- Populated by the Scope push job from ScopeUser.SubjectId.
-- Nullable: tickets created before this migration or tickets without a known owner retain NULL.
SET XACT_ABORT ON;
SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ticket]') AND name = N'OwnerSubjectId')
BEGIN
    ALTER TABLE [dbo].[Ticket]
        ADD [OwnerSubjectId] NVARCHAR(450) NULL;
    PRINT N'Added column [OwnerSubjectId] to [dbo].[Ticket]';
END
ELSE
BEGIN
    PRINT N'Column [OwnerSubjectId] already exists — skipping.';
END
GO
