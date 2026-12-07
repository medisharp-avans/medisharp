-- Creates (or updates) a SQL login that can only read the MediSharp database.
-- Run it as sa with sqlcmd after the server has started once, so the tables exist. See README 2.9.
-- sqlcmd reads these values from environment variables:
--   READONLY_DB_USER       name of the login
--   READONLY_DB_PASSWORD   password (no single quote)
--   MSSQL_DB_NAME          name of the database
-- Safe to run more than once: run it again to change the password,
-- or after a release that adds tables, to hide new secrets.
:on error exit
SET NOCOUNT ON;
GO

USE [master];
IF SUSER_ID(N'$(READONLY_DB_USER)') IS NULL
    CREATE LOGIN [$(READONLY_DB_USER)] WITH PASSWORD = N'$(READONLY_DB_PASSWORD)', CHECK_POLICY = ON;
ELSE
    ALTER LOGIN [$(READONLY_DB_USER)] WITH PASSWORD = N'$(READONLY_DB_PASSWORD)';
GO

USE [$(MSSQL_DB_NAME)];
IF USER_ID(N'$(READONLY_DB_USER)') IS NULL
    CREATE USER [$(READONLY_DB_USER)] FOR LOGIN [$(READONLY_DB_USER)];
ELSE
    ALTER USER [$(READONLY_DB_USER)] WITH LOGIN = [$(READONLY_DB_USER)];

ALTER ROLE [db_datareader] ADD MEMBER [$(READONLY_DB_USER)];

-- Secrets stay hidden: password hashes and refresh tokens.
-- "SELECT * FROM Users" and "COUNT(*)" on Users fail on purpose: name the columns.
DENY SELECT ON OBJECT::dbo.Users (PasswordHash) TO [$(READONLY_DB_USER)];
IF OBJECT_ID(N'dbo.RefreshTokens') IS NOT NULL
    DENY SELECT ON OBJECT::dbo.RefreshTokens TO [$(READONLY_DB_USER)];
-- Only the system administrator may see the audit trail, through the application (AC-PRI-02_4).
IF OBJECT_ID(N'dbo.AuditLogs') IS NOT NULL
    DENY SELECT ON OBJECT::dbo.AuditLogs TO [$(READONLY_DB_USER)];
GO

PRINT 'Read-only login is ready.';
GO
