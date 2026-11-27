/*
================================================================================
  Enterprise Data Security & Management Engine
  Script: 01_Schema.sql
  Target: Microsoft SQL Server (2019+ / 2022 / LocalDB)
  Purpose: Creates database, normalized tables, foreign keys, check constraints,
           and covering/filtered indexes for row-level departmental isolation.
================================================================================
*/

IF DB_ID(N'EnterpriseDataSecurityDb') IS NULL
BEGIN
    CREATE DATABASE [EnterpriseDataSecurityDb];
END
GO

USE [EnterpriseDataSecurityDb];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* -----------------------------------------------------------------------------
   1. Departments (Relational Isolation Boundary)
   -------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments
    (
        DepartmentId   INT            IDENTITY(1, 1) NOT NULL,
        DepartmentCode NVARCHAR(20)   NOT NULL,
        DepartmentName NVARCHAR(100)  NOT NULL,
        Description    NVARCHAR(255)  NULL,
        IsActive       BIT            NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT (1),
        CreatedAt      DATETIME2(3)   NOT NULL CONSTRAINT DF_Departments_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_Departments PRIMARY KEY CLUSTERED (DepartmentId ASC),
        CONSTRAINT UQ_Departments_Code UNIQUE (DepartmentCode),
        CONSTRAINT UQ_Departments_Name UNIQUE (DepartmentName)
    );
END
GO

/* -----------------------------------------------------------------------------
   2. Users (Identity, Role-Based Access Control & Lockout State)
   -------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users
    (
        UserId              INT            IDENTITY(1, 1) NOT NULL,
        FullName            NVARCHAR(100)  NOT NULL,
        Email               NVARCHAR(150)  NOT NULL,
        PasswordHash        NVARCHAR(255)  NOT NULL,
        Role                NVARCHAR(30)   NOT NULL,
        DepartmentId        INT            NOT NULL,
        IsActive            BIT            NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
        FailedLoginAttempts INT            NOT NULL CONSTRAINT DF_Users_FailedLoginAttempts DEFAULT (0),
        LockoutEndUtc       DATETIME2(3)   NULL,
        LastLoginAt         DATETIME2(3)   NULL,
        CreatedAt           DATETIME2(3)   NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt           DATETIME2(3)   NOT NULL CONSTRAINT DF_Users_UpdatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId ASC),
        CONSTRAINT UQ_Users_Email UNIQUE (Email),
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'StandardUser')),
        CONSTRAINT CK_Users_FailedAttempts CHECK (FailedLoginAttempts >= 0),
        CONSTRAINT FK_Users_Departments FOREIGN KEY (DepartmentId)
            REFERENCES dbo.Departments (DepartmentId)
            ON DELETE NO ACTION
            ON UPDATE NO ACTION
    );

    CREATE NONCLUSTERED INDEX IX_Users_DepartmentId
        ON dbo.Users (DepartmentId ASC)
        INCLUDE (FullName, Email, Role, IsActive);

    CREATE NONCLUSTERED INDEX IX_Users_Role_IsActive
        ON dbo.Users (Role ASC, IsActive ASC);
END
GO

/* -----------------------------------------------------------------------------
   3. SensitiveRecords (Department-Isolated Protected Assets)
   -------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.SensitiveRecords', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SensitiveRecords
    (
        RecordId            INT             IDENTITY(1, 1) NOT NULL,
        RecordCode          NVARCHAR(32)    NOT NULL,
        FullName            NVARCHAR(120)   NOT NULL,
        ClassificationLevel NVARCHAR(30)    NOT NULL,
        ContactEmail        NVARCHAR(150)   NOT NULL,
        ContactPhone        NVARCHAR(30)    NOT NULL,
        NationalIdOrRef     NVARCHAR(64)    NOT NULL,
        Notes               NVARCHAR(1000)  NULL,
        DepartmentId        INT             NOT NULL,
        CreatedByUserId     INT             NOT NULL,
        UpdatedByUserId     INT             NULL,
        IsDeleted           BIT             NOT NULL CONSTRAINT DF_SensitiveRecords_IsDeleted DEFAULT (0),
        CreatedAt           DATETIME2(3)    NOT NULL CONSTRAINT DF_SensitiveRecords_CreatedAt DEFAULT (SYSUTCDATETIME()),
        UpdatedAt           DATETIME2(3)    NOT NULL CONSTRAINT DF_SensitiveRecords_UpdatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_SensitiveRecords PRIMARY KEY CLUSTERED (RecordId ASC),
        CONSTRAINT UQ_SensitiveRecords_RecordCode UNIQUE (RecordCode),
        CONSTRAINT CK_SensitiveRecords_Classification CHECK (
            ClassificationLevel IN (N'Public', N'Internal', N'Confidential', N'Restricted')
        ),
        CONSTRAINT FK_SensitiveRecords_Departments FOREIGN KEY (DepartmentId)
            REFERENCES dbo.Departments (DepartmentId)
            ON DELETE NO ACTION
            ON UPDATE NO ACTION,
        CONSTRAINT FK_SensitiveRecords_CreatedBy FOREIGN KEY (CreatedByUserId)
            REFERENCES dbo.Users (UserId)
            ON DELETE NO ACTION
            ON UPDATE NO ACTION,
        CONSTRAINT FK_SensitiveRecords_UpdatedBy FOREIGN KEY (UpdatedByUserId)
            REFERENCES dbo.Users (UserId)
            ON DELETE NO ACTION
            ON UPDATE NO ACTION
    );

    CREATE NONCLUSTERED INDEX IX_SensitiveRecords_Dept_Active_Updated
        ON dbo.SensitiveRecords (DepartmentId ASC, IsDeleted ASC, UpdatedAt DESC)
        INCLUDE (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef);

    CREATE NONCLUSTERED INDEX IX_SensitiveRecords_Classification_Active
        ON dbo.SensitiveRecords (ClassificationLevel ASC, IsDeleted ASC)
        INCLUDE (DepartmentId, RecordCode, FullName);
END
GO

/* -----------------------------------------------------------------------------
   4. AuditLogs (Immutable Security & Data Mutation Ledger)
   -------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs
    (
        AuditLogId   BIGINT          IDENTITY(1, 1) NOT NULL,
        UserId       INT             NULL,
        UserEmail    NVARCHAR(150)   NULL,
        UserRole     NVARCHAR(30)    NULL,
        DepartmentId INT             NULL,
        ActionType   NVARCHAR(50)    NOT NULL,
        EntityName   NVARCHAR(50)    NOT NULL,
        EntityId     NVARCHAR(64)    NULL,
        Severity     NVARCHAR(20)    NOT NULL,
        IpAddress    NVARCHAR(64)    NULL,
        Details      NVARCHAR(1000)  NOT NULL,
        CreatedAt    DATETIME2(3)    NOT NULL CONSTRAINT DF_AuditLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_AuditLogs PRIMARY KEY CLUSTERED (AuditLogId ASC),
        CONSTRAINT CK_AuditLogs_Severity CHECK (
            Severity IN (N'Info', N'Warning', N'SecurityAlert', N'Error')
        ),
        CONSTRAINT FK_AuditLogs_Users FOREIGN KEY (UserId)
            REFERENCES dbo.Users (UserId)
            ON DELETE NO ACTION
            ON UPDATE NO ACTION,
        CONSTRAINT FK_AuditLogs_Departments FOREIGN KEY (DepartmentId)
            REFERENCES dbo.Departments (DepartmentId)
            ON DELETE NO ACTION
            ON UPDATE NO ACTION
    );

    CREATE NONCLUSTERED INDEX IX_AuditLogs_CreatedAt
        ON dbo.AuditLogs (CreatedAt DESC);

    CREATE NONCLUSTERED INDEX IX_AuditLogs_Severity_CreatedAt
        ON dbo.AuditLogs (Severity ASC, CreatedAt DESC);

    CREATE NONCLUSTERED INDEX IX_AuditLogs_UserId_CreatedAt
        ON dbo.AuditLogs (UserId ASC, CreatedAt DESC);

    CREATE NONCLUSTERED INDEX IX_AuditLogs_DepartmentId_CreatedAt
        ON dbo.AuditLogs (DepartmentId ASC, CreatedAt DESC);
END
GO
