USE [CC_FITXZ_SC_26_02_10_14_52_41R]
GO
/****** Object:  Table [dbo].[UA#Batch_Summary]    Script Date: 14-07-2026 17:51:03 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#Batch_Summary](
	[ID] [int] NOT NULL,
	[Recipe_Name] [nvarchar](50) NULL,
	[Batch_Number] [nvarchar](50) NULL,
	[Product_Name] [nvarchar](50) NULL,
	[B_Start_Sec_Name] [nvarchar](50) NULL,
	[B_End_Sec_Name] [nvarchar](50) NULL,
	[Batch_Start] [nvarchar](70) NULL,
	[Batch_End] [nvarchar](70) NULL,
	[Batch_Total_Time] [nvarchar](50) NULL,
	[Checked_By] [nvarchar](70) NULL,
	[Approved_By] [nvarchar](70) NULL,
	[LotNo] [nvarchar](70) NULL,
	[Batch_size] [nvarchar](70) NULL,
	[Checked_By_Date] [nvarchar](70) NULL,
	[Approved_By_Date] [nvarchar](70) NULL,
	[Fingerprint] [nvarchar](34) NULL,
PRIMARY KEY CLUSTERED 
(
	[ID] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UA#DatatLog]    Script Date: 14-07-2026 17:51:03 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#DatatLog](
	[ID] [int] NOT NULL,
	[Date_DT] [nvarchar](20) NULL,
	[Time_TM] [nvarchar](20) NULL,
	[Batch_Number] [nvarchar](50) NULL,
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
/****** Object:  Table [dbo].[UA#RECIPE_FINAL]    Script Date: 14-07-2026 17:51:03 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UA#RECIPE_FINAL](
	[ID] [int] NOT NULL,
	[Recipe_Name] [nvarchar](40) NULL,
	[Created_By] [nvarchar](100) NULL,
	[Created_On] [nvarchar](55) NULL,
	[HFS_Speed_Sp] [real] NULL,
	[HFS_Min_Speed_Sp] [real] NULL,
	[HFS_Max_Speed_Sp] [real] NULL,
	[HFS_Low_Speed_Alarm] [real] NULL,
	[HFS_Low_Speed_AlarmD] [int] NULL,
	[VFS_Speed_Sp] [real] NULL,
	[VFS_Min_Speed_Sp] [real] NULL,
	[VFS_Max_Speed_Sp] [real] NULL,
	[VFS_Low_Speed_Alarm] [real] NULL,
	[VFS_Low_Speed_AlarmD] [int] NULL,
	[VFS_Amp_Ctrl_Low_Sp] [real] NULL,
	[VFS_Amp_Ctrl_High_Sp] [real] NULL,
	[Rolls_Ctrl_D_E] [int] NULL,
	[Rolls_Ctrl_Cycle] [int] NULL,
	[Rolls_Ctrl_Adj] [real] NULL,
	[Rolls_SU_Min_Speed] [real] NULL,
	[Rolls_Speed_SP] [real] NULL,
	[Rolls_Min_Speed_SP] [real] NULL,
	[Rolls_Max_Speed_SP] [real] NULL,
	[Rolls_Low_Spd_D_Alm] [real] NULL,
	[Rolls_Low_Spd_D_AlmD] [int] NULL,
	[Mill_Speed_SP] [real] NULL,
	[Mill_Min_Speed_SP] [real] NULL,
	[Mill_Max_Speed_SP] [real] NULL,
	[Mill_Low_Speed_D_Alm] [real] NULL,
	[Mill_Low_Speed_Alm_D] [int] NULL,
	[IFS_Speed_SP] [real] NULL,
	[IFS_Min_Speed_SP] [real] NULL,
	[IFS_Max_Speed_SP] [real] NULL,
	[IFS_Low_Speed_D_Alm] [real] NULL,
	[IFS_Low_Speed_Alm_D] [int] NULL,
	[Rolls_Force_SP] [real] NULL,
	[Rolls_Force_Min_SP] [real] NULL,
	[Rolls_Force_Max_SP] [real] NULL,
	[Rolls_F_Low_Dev_Alm] [real] NULL,
	[Rolls_F_High_Dev_Alm] [real] NULL,
	[Rolls_F_Alm_Delay] [int] NULL,
	[Rolls_Gap_Ctrl] [int] NULL,
	[Rolls_Gap_Ctrl_Time] [int] NULL,
	[Rolls_Gap_Ctrl_Adj] [real] NULL,
	[Rolls_Gap_Ctrl_Limit] [real] NULL,
	[Rolls_Gap_Ctrl_mm] [real] NULL,
	[Rolls_Gap_Correction] [int] NULL,
	[Rolls_Gap_Sp] [real] NULL,
	[Rolls_Gap_Min_Sp] [real] NULL,
	[Rolls_Gap_Max_Sp] [real] NULL,
	[RGap_Low_Warning] [real] NULL,
	[RGap_High_Warning] [real] NULL,
	[RGap_Low_Alarm] [real] NULL,
	[RGap_High_Alarm] [real] NULL,
	[RGap_Low_Alarm_Delay] [int] NULL,
	[Vcm_De_aer_D_E] [int] NULL,
	[Vcm_De_aer_Ctrl] [int] NULL,
	[Vcm_De_aer_SP] [real] NULL,
	[Vcm_De_aer_Min_SP] [real] NULL,
	[Vcm_De_aer_Max_SP] [real] NULL,
	[Vcm_De_aer_Flow_SP] [real] NULL,
	[Vcm_D_A_FlowMin_SP] [real] NULL,
	[Vcm_D_A_FlowMax_SP] [real] NULL,
	[Vcm_DA_f_Low_Alm_SP] [real] NULL,
	[Vcm_DA_f_Low_Alm_Dly] [int] NULL,
	[Vcm_DA_FCSD] [int] NULL,
	[Vcm_DA_FCCT] [int] NULL,
	[Vcm_DA_FCBPT] [int] NULL,
	[CCS_Vacuum_Conv_D_E] [int] NULL,
	[CCS_VcmConvCtrlDelay] [int] NULL,
	[CCS_Vcm_Conv_Suc_T] [int] NULL,
	[CCS_Vcm_Conv_BP_T] [int] NULL,
	[CCS_Vcm_Conv_DT] [int] NULL,
	[Scrnr_Vcm_Conv_D_E] [int] NULL,
	[Scrnr_Vcm_Conv_S_T] [int] NULL,
	[Scrnr_Vcm_Conv_BP_T] [int] NULL,
	[Scrnr_Vcm_Conv_Dp_T] [int] NULL,
	[Scrnr_D_E] [int] NULL,
	[Ultrsnc_D_E] [int] NULL,
	[Vbrtr_D_E_1] [int] NULL,
	[Vbrtr_On_Time] [int] NULL,
	[Vbrtr_Off_Time] [int] NULL,
	[HFS_H_Level_Ctrl_D_E] [int] NULL,
	[HFS_Hlvl_L_Alm_Delay] [int] NULL,
	[HFS_Hlvl_H_Alm_Delay] [int] NULL,
	[HFS_Hlvl_HFS_Ctrl_D] [int] NULL,
	[Mill_Dscg_L_H_Alm_D] [int] NULL,
	[Scrnr_OF_Lvl_HAD] [int] NULL,
	[HFS_H_Lvl_IFS_CT] [int] NULL,
	[HFS_H_Lvl_IFS_Adj] [real] NULL,
	[HFS_H_Lvl_IFS_Adj_L] [real] NULL,
	[HFS_H_Level_IFS_CD] [int] NULL,
	[IFS_H_L_Ctrl_D_E] [int] NULL,
	[IFS_H_L_HAD] [int] NULL,
	[IFS_H_L_RstrtD] [int] NULL,
	[Water_Inlet_Temp_D_E] [int] NULL,
	[WaterInlet_H_Wrng_SP] [real] NULL,
	[WaterInlet_H_Alm_SP] [real] NULL,
	[WaterInletH_Alm_Del] [int] NULL,
	[W_Outlet_Temp_D_E] [int] NULL,
	[WOutlet_H_Wrng_SP] [real] NULL,
	[WOutlet_H_Alm_SP] [real] NULL,
	[WOutletH_Alm_Del] [int] NULL,
	[Datalog_DC_Cycle] [int] NULL,
	[Stage_1_Startup] [int] NULL,
	[Stage_2_Startup] [int] NULL,
	[Stage_3_Startup] [int] NULL,
	[Stage_4_Startup] [int] NULL,
	[Stage_5_Startup] [int] NULL,
	[Stage_6_Startup] [int] NULL,
	[Stage_7_Startup] [int] NULL,
	[Stage_8_Startup] [int] NULL,
	[Stage_9_Startup] [int] NULL,
	[Stage_10_Startup] [int] NULL,
	[Stage_11_Startup] [int] NULL,
	[Stage_12_Startup] [int] NULL,
	[Stage_12_Shutdown] [int] NULL,
	[Stage_11_Shutdown] [int] NULL,
	[Stage_10_Shutdown] [int] NULL,
	[Stage_9_Shutdown] [int] NULL,
	[Stage_8_Shutdown] [int] NULL,
	[Stage_7_Shutdown] [int] NULL,
	[Stage_6_Shutdown] [int] NULL,
	[Stage_5_Shutdown] [int] NULL,
	[Stage_4_Shutdown] [int] NULL,
	[Stage_3_Shutdown] [int] NULL,
	[Stage_2_Shutdown] [int] NULL,
	[Stage_1_Shutdown] [int] NULL,
	[LastUser] [nvarchar](260) NULL,
	[LastAccess] [datetime] NULL,
	[Fingerprint] [nvarchar](34) NULL,
PRIMARY KEY CLUSTERED 
(
	[ID] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO
ALTER TABLE [dbo].[UA#DatatLog] ADD  DEFAULT (getutcdate()) FOR [LastAccess]
GO
ALTER TABLE [dbo].[UA#RECIPE_FINAL] ADD  DEFAULT (getutcdate()) FOR [LastAccess]
GO
