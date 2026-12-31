IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'[dbo].[TShirtSize]') AND name=N'MinJiraStoryPoints')
BEGIN
    ALTER TABLE [dbo].[TShirtSize]
        ADD [MinJiraStoryPoints] INT NOT NULL DEFAULT 0,
            [MaxJiraStoryPoints] INT NOT NULL DEFAULT 0;
END
GO

UPDATE [dbo].[TShirtSize] SET [MinJiraStoryPoints] = 1, [MaxJiraStoryPoints] = 1  WHERE [Name] = 'XS';
UPDATE [dbo].[TShirtSize] SET [MinJiraStoryPoints] = 2, [MaxJiraStoryPoints] = 3  WHERE [Name] = 'S';
UPDATE [dbo].[TShirtSize] SET [MinJiraStoryPoints] = 3, [MaxJiraStoryPoints] = 5  WHERE [Name] = 'M';
UPDATE [dbo].[TShirtSize] SET [MinJiraStoryPoints] = 5, [MaxJiraStoryPoints] = 8  WHERE [Name] = 'L';
UPDATE [dbo].[TShirtSize] SET [MinJiraStoryPoints] = 8, [MaxJiraStoryPoints] = 13 WHERE [Name] = 'XL';
GO
