CREATE TABLE [dbo].[Ticket] (
  [Id]                  INT NOT NULL PRIMARY KEY IDENTITY(1,1),
  [JiraTicketId]        NVARCHAR(50)  NOT NULL,
  [JiraTicketKey]       NVARCHAR(50)  NOT NULL CONSTRAINT DF_Ticket_JiraTicketKey DEFAULT '',
  [JiraTicketName]      NVARCHAR(500) NOT NULL,
  [JiraTicketPriority]  NVARCHAR(50)  NOT NULL,
  [EstimationType]      INT           NOT NULL,  -- 1=Fibonacci, 2=TShirt
  [Estimation]          NVARCHAR(50)  NULL,
  [OwnerSubjectId]      NVARCHAR(450) NULL,
  CONSTRAINT UQ_Ticket_JiraTicketId UNIQUE ([JiraTicketId])
);
