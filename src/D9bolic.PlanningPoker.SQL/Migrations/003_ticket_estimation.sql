IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'TicketEstimation' AND schema_id = SCHEMA_ID('dbo'))
BEGIN
    CREATE TABLE [dbo].[TicketEstimation] (
        [Id]              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [TicketId]        INT NOT NULL,
        [Role]            INT NULL,
        [EstimationType]  INT NOT NULL,
        [Value]           NVARCHAR(50) NULL,
        [MinPoints]       INT NULL,
        [MaxPoints]       INT NULL,
        CONSTRAINT FK_TicketEstimation_Ticket FOREIGN KEY (TicketId) REFERENCES [dbo].[Ticket](Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_TicketEstimation_TicketId ON [dbo].[TicketEstimation] (TicketId);
END
GO

-- Idempotent migration: existing single-Estimation rows → TicketEstimation Role=NULL
INSERT INTO [dbo].[TicketEstimation] (TicketId, Role, EstimationType, [Value], MinPoints, MaxPoints)
SELECT t.Id, NULL, t.EstimationType, t.Estimation, NULL, NULL
FROM [dbo].[Ticket] t
WHERE t.Estimation IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM [dbo].[TicketEstimation] te WHERE te.TicketId = t.Id);
GO
