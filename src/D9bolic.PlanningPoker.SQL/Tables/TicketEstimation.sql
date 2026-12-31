CREATE TABLE [dbo].[TicketEstimation] (
    [Id]              INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    [TicketId]        INT NOT NULL,
    -- NULL means "no role grouping" (legacy single-estimate or Jira-read marker)
    [Role]            INT NULL,
    -- 1=Fibonacci, 2=TShirt; mirrors EstimationType enum
    [EstimationType]  INT NOT NULL,
    [Value]           NVARCHAR(50) NULL,
    -- Populated only for TShirt estimates: maps to TShirtSize.MinJiraStoryPoints
    [MinPoints]       INT NULL,
    -- Populated only for TShirt estimates: maps to TShirtSize.MaxJiraStoryPoints
    [MaxPoints]       INT NULL,
    CONSTRAINT FK_TicketEstimation_Ticket FOREIGN KEY (TicketId) REFERENCES [dbo].[Ticket](Id) ON DELETE CASCADE
);
CREATE INDEX IX_TicketEstimation_TicketId ON [dbo].[TicketEstimation] (TicketId);
