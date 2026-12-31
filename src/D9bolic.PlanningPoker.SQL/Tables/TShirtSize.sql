CREATE TABLE [dbo].[TShirtSize] (
  [Id]                  INT NOT NULL PRIMARY KEY IDENTITY(1,1),
  [Name]                NVARCHAR(20)  NOT NULL,
  [DisplayName]         NVARCHAR(100) NOT NULL,
  [JiraStoryPoints]     INT           NOT NULL,
  [MinJiraStoryPoints]  INT           NOT NULL DEFAULT 0,
  [MaxJiraStoryPoints]  INT           NOT NULL DEFAULT 0
);
