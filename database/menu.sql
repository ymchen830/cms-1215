USE [CMS]
GO
/*
  Sidebar menu: groups, items, and which roles see which items.
  Run after auth.sql or admin.sql (needs dbo.AppRole).
  This only decides what the sidebar shows. Access is checked by [Authorize] in the API and adminGuard in the client.
*/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[MenuGroup](
	[pkid] [int] IDENTITY(1,1) NOT NULL,
	[LabelEn] [nvarchar](100) NOT NULL,
	[LabelZh] [nvarchar](100) NOT NULL,
	[Icon] [varchar](50) NOT NULL,
	[SortOrder] [int] NOT NULL,
	[IsActive] [bit] NOT NULL CONSTRAINT [DF_MenuGroup_IsActive] DEFAULT ((1)),
 CONSTRAINT [PK_MenuGroup] PRIMARY KEY CLUSTERED ([pkid] ASC)
)
GO
CREATE TABLE [dbo].[MenuItem](
	[pkid] [int] IDENTITY(1,1) NOT NULL,
	[MenuGroupPkid] [int] NOT NULL,
	[LabelEn] [nvarchar](100) NOT NULL,
	[LabelZh] [nvarchar](100) NOT NULL,
	[Route] [varchar](200) NOT NULL,
	[Icon] [varchar](50) NOT NULL,
	[SortOrder] [int] NOT NULL,
	[IsActive] [bit] NOT NULL CONSTRAINT [DF_MenuItem_IsActive] DEFAULT ((1)),
 CONSTRAINT [PK_MenuItem] PRIMARY KEY CLUSTERED ([pkid] ASC),
 CONSTRAINT [UQ_MenuItem_Route] UNIQUE ([Route]),
 CONSTRAINT [FK_MenuItem_MenuGroup] FOREIGN KEY ([MenuGroupPkid]) REFERENCES [dbo].[MenuGroup] ([pkid])
)
GO
-- Deleting a role or a menu item also deletes its rows here.
CREATE TABLE [dbo].[AppRoleMenuItem](
	[RoleId] [nvarchar](200) NOT NULL,
	[MenuItemPkid] [int] NOT NULL,
 CONSTRAINT [PK_AppRoleMenuItem] PRIMARY KEY CLUSTERED ([RoleId] ASC, [MenuItemPkid] ASC),
 CONSTRAINT [FK_AppRoleMenuItem_AppRole] FOREIGN KEY ([RoleId]) REFERENCES [dbo].[AppRole] ([RoleId]) ON DELETE CASCADE,
 CONSTRAINT [FK_AppRoleMenuItem_MenuItem] FOREIGN KEY ([MenuItemPkid]) REFERENCES [dbo].[MenuItem] ([pkid]) ON DELETE CASCADE
)
GO

/*
  Initial menu. Add the entry page of each new feature here.
  Skipped when there is a menu already, so running the script again never duplicates it.
  An item stays hidden until the client has a page for its route.
*/
SET XACT_ABORT ON
IF NOT EXISTS (SELECT 1 FROM [dbo].[MenuGroup])
BEGIN
	BEGIN TRANSACTION

	DECLARE @Home int, @Admin int, @Course int

	INSERT INTO [dbo].[MenuGroup] ([LabelEn], [LabelZh], [Icon], [SortOrder]) VALUES (N'Home', N'首頁', 'pi pi-home', 1)
	SET @Home = SCOPE_IDENTITY()
	INSERT INTO [dbo].[MenuGroup] ([LabelEn], [LabelZh], [Icon], [SortOrder]) VALUES (N'Admin', N'系統管理', 'pi pi-shield', 2)
	SET @Admin = SCOPE_IDENTITY()
	INSERT INTO [dbo].[MenuGroup] ([LabelEn], [LabelZh], [Icon], [SortOrder]) VALUES (N'Course', N'課程管理', 'pi pi-book', 3)
	SET @Course = SCOPE_IDENTITY()

	INSERT INTO [dbo].[MenuItem] ([MenuGroupPkid], [LabelEn], [LabelZh], [Route], [Icon], [SortOrder]) VALUES
		(@Home,   N'FeaturedPromoItem',  N'上稿作業', '/featured-promo-items', 'pi pi-megaphone',      1),
		(@Admin,  N'AppRole',            N'角色',     '/app-roles',            'pi pi-id-card',        1),
		(@Admin,  N'AppUser',            N'使用者',   '/app-users',            'pi pi-user',           2),
		(@Admin,  N'PublishStatus',      N'發布狀態', '/publish-statuses',     'pi pi-flag',           3),
		(@Admin,  N'Menu Editor',        N'選單編輯', '/menu-editor',          'pi pi-list',           4),
		(@Admin,  N'Menu Authorization', N'選單授權', '/menu-authorization',   'pi pi-lock',           5),
		(@Admin,  N'Agent Token Usage',  N'Agent Token 用量', '/agent-token-daily', 'pi pi-chart-bar', 6),
		(@Admin,  N'Token Dashboard',    N'Token 儀表板', '/agent-token-dashboard', 'pi pi-chart-line', 7),
		(@Course, N'Partner',            N'合作廠商', '/partners',             'pi pi-building',       1),
		(@Course, N'CourseGroup',        N'課程群組', '/course-groups',        'pi pi-sitemap',        2),
		(@Course, N'Course',             N'課程',     '/courses',              'pi pi-graduation-cap', 3)

	-- The User role sees what it saw before menus moved to the database. Admin needs no rows: it sees every item.
	INSERT INTO [dbo].[AppRoleMenuItem] ([RoleId], [MenuItemPkid])
	SELECT r.[RoleId], i.[pkid]
	FROM [dbo].[AppRole] r
	CROSS JOIN [dbo].[MenuItem] i
	WHERE r.[RoleId] = N'User'
	  AND i.[Route] IN ('/featured-promo-items', '/partners', '/course-groups', '/courses')

	COMMIT TRANSACTION
END
GO

/*
  Items added after the initial menu, for a database whose menu already exists: run the batches below on their own
  (each one is skipped when its item is already there). Only Admin sees them until they are granted to a role in
  AppRoleMenuItem.
*/
IF NOT EXISTS (SELECT 1 FROM [dbo].[MenuItem] WHERE [Route] = '/agent-token-daily')
	AND EXISTS (SELECT 1 FROM [dbo].[MenuGroup] WHERE [LabelEn] = N'Admin')
BEGIN
	INSERT INTO [dbo].[MenuItem] ([MenuGroupPkid], [LabelEn], [LabelZh], [Route], [Icon], [SortOrder])
	SELECT TOP (1) g.[pkid], N'Agent Token Usage', N'Agent Token 用量', '/agent-token-daily', 'pi pi-chart-bar',
	       ISNULL((SELECT MAX(i.[SortOrder]) FROM [dbo].[MenuItem] i WHERE i.[MenuGroupPkid] = g.[pkid]), 0) + 1
	FROM [dbo].[MenuGroup] g
	WHERE g.[LabelEn] = N'Admin'
	ORDER BY g.[pkid]
END
GO

IF NOT EXISTS (SELECT 1 FROM [dbo].[MenuItem] WHERE [Route] = '/agent-token-dashboard')
	AND EXISTS (SELECT 1 FROM [dbo].[MenuGroup] WHERE [LabelEn] = N'Admin')
BEGIN
	INSERT INTO [dbo].[MenuItem] ([MenuGroupPkid], [LabelEn], [LabelZh], [Route], [Icon], [SortOrder])
	SELECT TOP (1) g.[pkid], N'Token Dashboard', N'Token 儀表板', '/agent-token-dashboard', 'pi pi-chart-line',
	       ISNULL((SELECT MAX(i.[SortOrder]) FROM [dbo].[MenuItem] i WHERE i.[MenuGroupPkid] = g.[pkid]), 0) + 1
	FROM [dbo].[MenuGroup] g
	WHERE g.[LabelEn] = N'Admin'
	ORDER BY g.[pkid]
END
GO
