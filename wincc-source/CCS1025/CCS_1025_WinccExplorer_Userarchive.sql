USE [CC_FITXZ_SC_26_07_14_17_16_12R]
GO
/****** Object:  Table [dbo].[UA#Batch_Summary]    Script Date: 14-07-2026 17:24:26 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#Batch_Summary](
	[ID] [int] NOT NULL,
	[Recipe_Name] [nvarchar](50) NULL,
	[Batch_ID] [nvarchar](50) NULL,
	[Product_Name] [nvarchar](50) NULL,
	[B_Start_Sec_Name] [nvarchar](50) NULL,
	[B_End_Sec_Name] [nvarchar](50) NULL,
	[Batch_Start] [nvarchar](70) NULL,
	[Batch_End] [nvarchar](70) NULL,
	[Batch_Total_Time] [nvarchar](50) NULL,
	[Checked_By] [nvarchar](50) NULL,
	[Approved_By] [nvarchar](50) NULL,
	[Checked_By_Date] [nvarchar](70) NULL,
	[Approved_By_Date] [nvarchar](70) NULL,
	[LastAccess] [datetime] NULL,
	[Fingerprint] [nvarchar](34) NULL,
PRIMARY KEY CLUSTERED 
(
	[ID] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UA#Batch_Summary_New]    Script Date: 14-07-2026 17:24:27 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#Batch_Summary_New](
	[ID] [int] NOT NULL,
	[Recipe_Name] [nvarchar](50) NULL,
	[Batch_ID] [nvarchar](50) NULL,
	[Product_Name] [nvarchar](50) NULL,
	[B_Start_Sec_Name] [nvarchar](50) NULL,
	[B_End_Sec_Name] [nvarchar](50) NULL,
	[Batch_Start] [nvarchar](50) NULL,
	[Batch_End] [nvarchar](50) NULL,
	[Batch_Total_Time] [nvarchar](50) NULL,
	[Checked_By] [nvarchar](50) NULL,
	[Approved_By] [nvarchar](50) NULL,
	[Checked_By_Date] [nvarchar](70) NULL,
	[Approved_By_Date] [nvarchar](70) NULL,
	[LastAccess] [datetime] NULL,
	[Fingerprint] [nvarchar](34) NULL,
PRIMARY KEY CLUSTERED 
(
	[ID] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UA#DataLog_New]    Script Date: 14-07-2026 17:24:27 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#DataLog_New](
	[ID] [int] NOT NULL,
	[Batch_Name] [nvarchar](50) NULL,
	[Date_DT] [nvarchar](20) NULL,
	[Time_TM] [nvarchar](20) NULL,
	[HFS_CURRENT] [real] NULL,
	[VFS_CURRENT] [real] NULL,
	[SB_CURRENT] [real] NULL,
	[ROLLS_CURRENT] [real] NULL,
	[MILL_CURENT] [real] NULL,
	[HFS_SPEED] [real] NULL,
	[VFS_SPEED] [real] NULL,
	[SB_SPEED] [real] NULL,
	[ROLLS_SPEED] [real] NULL,
	[MILL_SPEED] [real] NULL,
	[ROLLS_PRESSURE] [real] NULL,
	[ROLLS_FORCE] [real] NULL,
	[ROLLS_GAP] [real] NULL,
	[IFS_CURRENT] [real] NULL,
	[IFS_SPEED] [real] NULL,
	[LastAccess] [datetime] NULL,
	[Fingerprint] [nvarchar](34) NULL,
PRIMARY KEY CLUSTERED 
(
	[ID] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UA#DatatLog]    Script Date: 14-07-2026 17:24:27 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#DatatLog](
	[ID] [int] NOT NULL,
	[Batch_Name] [nvarchar](50) NULL,
	[Date_DT] [nvarchar](20) NULL,
	[Time_TM] [nvarchar](20) NULL,
	[HFS_CURRENT] [real] NULL,
	[VFS_CURRENT] [real] NULL,
	[IFS_CURRENT] [real] NULL,
	[ROLLS_CURRENT] [real] NULL,
	[MILL_CURENT] [real] NULL,
	[HFS_SPEED] [real] NULL,
	[VFS_SPEED] [real] NULL,
	[IFS_SPEED] [real] NULL,
	[ROLLS_SPEED] [real] NULL,
	[MILL_SPEED] [real] NULL,
	[ROLLS_PRESSURE] [real] NULL,
	[ROLLS_FORCE] [real] NULL,
	[ROLLS_GAP] [real] NULL,
	[LastAccess] [datetime] NULL,
	[Fingerprint] [nvarchar](34) NULL,
PRIMARY KEY CLUSTERED 
(
	[ID] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO
ALTER TABLE [dbo].[UA#Batch_Summary] ADD  DEFAULT (getutcdate()) FOR [LastAccess]
GO
ALTER TABLE [dbo].[UA#Batch_Summary_New] ADD  DEFAULT (getutcdate()) FOR [LastAccess]
GO
ALTER TABLE [dbo].[UA#DataLog_New] ADD  DEFAULT (getutcdate()) FOR [LastAccess]
GO
ALTER TABLE [dbo].[UA#DatatLog] ADD  DEFAULT (getutcdate()) FOR [LastAccess]
GO
