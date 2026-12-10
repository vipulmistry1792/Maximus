/* ============================================================================
   CCS.DataService — OPTIONAL: batch sign-off date columns
   Adds CheckedDateUtc / ApprovedDateUtc to BatchHistory so the report header can
   print the sign-off dates. These columns are NOT part of the EF model, so they
   are added here only if you want them. Idempotent. Skipping this prints blank
   dates, exactly like an unsigned legacy report.
   RUN AFTER 01_core_schema_sqlserver.sql.
   ============================================================================ */
IF COL_LENGTH('dbo.BatchHistory','CheckedDateUtc') IS NULL
    ALTER TABLE [dbo].[BatchHistory] ADD [CheckedDateUtc] DATETIMEOFFSET NULL;
GO
IF COL_LENGTH('dbo.BatchHistory','ApprovedDateUtc') IS NULL
    ALTER TABLE [dbo].[BatchHistory] ADD [ApprovedDateUtc] DATETIMEOFFSET NULL;
GO
