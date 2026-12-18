USE [CMS]
GO
/*
  Agent token usage: what each Claude Code session used, per Taipei date (UTC+8), project and model.
  Run after auth.sql or admin.sql (needs dbo.AppUser).
  Written by POST /api/agent-token-sessions (the SessionEnd hook); a resubmitted session replaces all of its rows.
  TokensIn counts every input token: plain input + cache write + cache read. Cost is in USD, NULL while unpriced.
  CacheWrite1hTokens is the part of CacheWriteTokens written to the 1-hour cache; the rest went to the 5-minute one.
  Safe to re-run on an existing database: the table is created only when missing and the view is replaced.
*/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
IF OBJECT_ID(N'dbo.AgentTokenSession', N'U') IS NULL
CREATE TABLE [dbo].[AgentTokenSession](
	[pkid] [int] IDENTITY(1,1) NOT NULL,
	[SessionId] [nvarchar](100) NOT NULL,
	[UserId] [nvarchar](200) NOT NULL,
	[UsageDate] [date] NOT NULL,
	[Project] [nvarchar](200) NOT NULL,
	[Model] [nvarchar](100) NOT NULL,
	[TokensIn] [bigint] NOT NULL,
	[TokensOut] [bigint] NOT NULL,
	[CacheWriteTokens] [bigint] NOT NULL,
	[CacheWrite1hTokens] [bigint] NOT NULL CONSTRAINT [DF_AgentTokenSession_CacheWrite1hTokens] DEFAULT (0),
	[CacheReadTokens] [bigint] NOT NULL,
	[Cost] [decimal](18, 6) NULL,
	[ReportedTime] [datetime] NOT NULL CONSTRAINT [DF_AgentTokenSession_ReportedTime] DEFAULT (GETDATE()),
 CONSTRAINT [PK_AgentTokenSession] PRIMARY KEY CLUSTERED ([pkid] ASC),
 CONSTRAINT [UQ_AgentTokenSession] UNIQUE NONCLUSTERED ([SessionId] ASC, [UsageDate] ASC, [Project] ASC, [Model] ASC),
 CONSTRAINT [FK_AgentTokenSession_AppUser] FOREIGN KEY ([UserId]) REFERENCES [dbo].[AppUser] ([UserId])
) ON [PRIMARY]
GO

/*
  Upgrade: a database that ran this script before CacheWrite1hTokens existed gets the column here (existing rows: 0).
*/
IF COL_LENGTH(N'dbo.AgentTokenSession', N'CacheWrite1hTokens') IS NULL
	ALTER TABLE [dbo].[AgentTokenSession] ADD
		[CacheWrite1hTokens] [bigint] NOT NULL CONSTRAINT [DF_AgentTokenSession_CacheWrite1hTokens] DEFAULT (0)
GO
/*
  One row per user, Taipei date, project and model: the sessions summed (POST /api/agent-token-daily/query).
  Cost rule, the same as the Token dashboard (AgentTokenSummaryMath.Cost): Cost sums the known costs and is NULL only when
  every summed row is unpriced (an unknown price is never counted as 0); CostPartlyUnknown is 1 when some, but not all,
  summed rows are unpriced.
*/
CREATE OR ALTER VIEW [dbo].[vw_AgentTokenDaily]
AS
SELECT [UserId],
       [UsageDate],
       [Project],
       [Model],
       SUM([TokensIn]) AS [TokensIn],
       SUM([TokensOut]) AS [TokensOut],
       SUM([CacheWriteTokens]) AS [CacheWriteTokens],
       SUM([CacheReadTokens]) AS [CacheReadTokens],
       SUM([Cost]) AS [Cost],
       CAST(CASE WHEN COUNT([Cost]) > 0 AND COUNT([Cost]) < COUNT(*) THEN 1 ELSE 0 END AS bit) AS [CostPartlyUnknown]
FROM [dbo].[AgentTokenSession]
GROUP BY [UserId], [UsageDate], [Project], [Model]
GO
