-- Migration 002: Add JiraTicketKey column to [dbo].[Ticket]
-- JiraTicketKey holds the raw Jira issue key (e.g. "PROJ-123").
-- JiraTicketName is now the title/summary only (no longer contains the key).
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Ticket]') AND name = N'JiraTicketKey')
BEGIN
    ALTER TABLE [dbo].[Ticket]
        ADD [JiraTicketKey] NVARCHAR(50) NOT NULL
            CONSTRAINT DF_Ticket_JiraTicketKey DEFAULT '';
    PRINT N'Added column [JiraTicketKey] to [dbo].[Ticket]';
END
ELSE
BEGIN
    PRINT N'Column [JiraTicketKey] already exists — skipping.';
END
GO

-- Backfill: if JiraTicketName matches "[KEY] Title" pattern (legacy concatenated format),
-- extract the key portion and strip it from the name.  Rows already in the new format
-- (JiraTicketKey = JiraTicketId) are left alone.
UPDATE [dbo].[Ticket]
SET [JiraTicketKey] = SUBSTRING([JiraTicketName], 2, CHARINDEX(']', [JiraTicketName]) - 2)
WHERE [JiraTicketKey] = ''
  AND CHARINDEX('[', [JiraTicketName]) = 1
  AND CHARINDEX(']', [JiraTicketName]) > 1;
PRINT N'Backfill of JiraTicketKey from bracketed JiraTicketName complete.';
GO
