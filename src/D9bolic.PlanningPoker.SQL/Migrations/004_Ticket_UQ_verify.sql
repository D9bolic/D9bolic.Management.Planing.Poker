-- 004_Ticket_UQ_verify.sql
-- Idempotent: ensures Ticket.JiraTicketId has a UQ index, deduping any pre-existing duplicates.
-- TicketEstimation FK has ON DELETE CASCADE, so deleting duplicate Ticket rows is safe.

SET XACT_ABORT ON;
SET NOCOUNT ON;

DECLARE @dupCount INT;

SELECT @dupCount = COUNT(*) FROM (
    SELECT JiraTicketId FROM dbo.Ticket
    WHERE JiraTicketId IS NOT NULL
    GROUP BY JiraTicketId
    HAVING COUNT(*) > 1
) d;

IF @dupCount > 0
BEGIN
    PRINT CONCAT('Found ', @dupCount, ' duplicate JiraTicketId groups. Deduping...');

    BEGIN TRANSACTION;

    ;WITH ranked AS (
        SELECT Id, JiraTicketId,
               ROW_NUMBER() OVER (PARTITION BY JiraTicketId ORDER BY Id ASC) AS rn
        FROM dbo.Ticket
        WHERE JiraTicketId IS NOT NULL
    )
    DELETE FROM dbo.Ticket
    WHERE Id IN (SELECT Id FROM ranked WHERE rn > 1);

    DECLARE @stillDup INT;
    SELECT @stillDup = COUNT(*) FROM (
        SELECT JiraTicketId FROM dbo.Ticket
        WHERE JiraTicketId IS NOT NULL
        GROUP BY JiraTicketId
        HAVING COUNT(*) > 1
    ) d;

    IF @stillDup > 0
    BEGIN
        PRINT 'Dedup verification failed — rolling back.';
        ROLLBACK TRANSACTION;
        THROW 50001, 'Ticket dedup verification failed.', 1;
    END

    COMMIT TRANSACTION;
    PRINT 'Dedup committed.';
END
ELSE
BEGIN
    PRINT 'No duplicate JiraTicketId rows found.';
END

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_Ticket_JiraTicketId' AND object_id = OBJECT_ID('dbo.Ticket')
)
BEGIN
    PRINT 'Creating UQ_Ticket_JiraTicketId...';
    CREATE UNIQUE INDEX UQ_Ticket_JiraTicketId
        ON dbo.Ticket(JiraTicketId)
        WHERE JiraTicketId IS NOT NULL;
    PRINT 'UQ created.';
END
ELSE
BEGIN
    PRINT 'UQ_Ticket_JiraTicketId already exists.';
END
