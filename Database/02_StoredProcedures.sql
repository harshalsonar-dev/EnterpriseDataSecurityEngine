/*
================================================================================
  Enterprise Data Security & Management Engine
  Script: 02_StoredProcedures.sql
  Target: Microsoft SQL Server (2012+ / 2014 / 2016 / 2019 / 2022)
  Purpose: 100% static, parameterized Stored Procedures enforcing:
           - Zero dynamic SQL (eliminates SQL injection vectors)
           - SQL-level row isolation by DepartmentId for StandardUser
           - Transactional audit trail support
================================================================================
*/

USE [EnterpriseDataSecurityDb];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =============================================================================
   DEPARTMENTS
   ========================================================================== */

IF OBJECT_ID(N'dbo.usp_Departments_GetAll', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Departments_GetAll;
GO
CREATE PROCEDURE dbo.usp_Departments_GetAll
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        DepartmentId,
        DepartmentCode,
        DepartmentName,
        Description,
        IsActive,
        CreatedAt
    FROM dbo.Departments
    WHERE IsActive = 1
    ORDER BY DepartmentName ASC;
END
GO

IF OBJECT_ID(N'dbo.usp_Departments_GetById', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Departments_GetById;
GO
CREATE PROCEDURE dbo.usp_Departments_GetById
    @DepartmentId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        DepartmentId,
        DepartmentCode,
        DepartmentName,
        Description,
        IsActive,
        CreatedAt
    FROM dbo.Departments
    WHERE DepartmentId = @DepartmentId
      AND IsActive = 1;
END
GO

/* =============================================================================
   USERS & AUTHENTICATION
   ========================================================================== */

IF OBJECT_ID(N'dbo.usp_Users_GetByEmail', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Users_GetByEmail;
GO
CREATE PROCEDURE dbo.usp_Users_GetByEmail
    @Email NVARCHAR(150)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        u.UserId,
        u.FullName,
        u.Email,
        u.PasswordHash,
        u.Role,
        u.DepartmentId,
        d.DepartmentCode,
        d.DepartmentName,
        u.IsActive,
        u.FailedLoginAttempts,
        u.LockoutEndUtc,
        u.LastLoginAt,
        u.CreatedAt,
        u.UpdatedAt
    FROM dbo.Users u
    INNER JOIN dbo.Departments d ON d.DepartmentId = u.DepartmentId
    WHERE u.Email = @Email;
END
GO

IF OBJECT_ID(N'dbo.usp_Users_GetById', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Users_GetById;
GO
CREATE PROCEDURE dbo.usp_Users_GetById
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        u.UserId,
        u.FullName,
        u.Email,
        u.PasswordHash,
        u.Role,
        u.DepartmentId,
        d.DepartmentCode,
        d.DepartmentName,
        u.IsActive,
        u.FailedLoginAttempts,
        u.LockoutEndUtc,
        u.LastLoginAt,
        u.CreatedAt,
        u.UpdatedAt
    FROM dbo.Users u
    INNER JOIN dbo.Departments d ON d.DepartmentId = u.DepartmentId
    WHERE u.UserId = @UserId;
END
GO

IF OBJECT_ID(N'dbo.usp_Users_EmailExists', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Users_EmailExists;
GO
CREATE PROCEDURE dbo.usp_Users_EmailExists
    @Email NVARCHAR(150)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(
        CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE Email = @Email)
             THEN 1 ELSE 0 END
    AS BIT) AS EmailExists;
END
GO

IF OBJECT_ID(N'dbo.usp_Users_Create', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Users_Create;
GO
CREATE PROCEDURE dbo.usp_Users_Create
    @FullName     NVARCHAR(100),
    @Email        NVARCHAR(150),
    @PasswordHash NVARCHAR(255),
    @Role         NVARCHAR(30),
    @DepartmentId INT,
    @NewUserId    INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.Users
    (
        FullName,
        Email,
        PasswordHash,
        Role,
        DepartmentId,
        IsActive,
        FailedLoginAttempts,
        LockoutEndUtc,
        CreatedAt,
        UpdatedAt
    )
    VALUES
    (
        @FullName,
        @Email,
        @PasswordHash,
        @Role,
        @DepartmentId,
        1,
        0,
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    );

    SET @NewUserId = CAST(SCOPE_IDENTITY() AS INT);
END
GO

IF OBJECT_ID(N'dbo.usp_Users_UpdateLoginSuccess', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Users_UpdateLoginSuccess;
GO
CREATE PROCEDURE dbo.usp_Users_UpdateLoginSuccess
    @UserId INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.Users
    SET
        FailedLoginAttempts = 0,
        LockoutEndUtc       = NULL,
        LastLoginAt         = SYSUTCDATETIME(),
        UpdatedAt           = SYSUTCDATETIME()
    WHERE UserId = @UserId;
END
GO

IF OBJECT_ID(N'dbo.usp_Users_RecordFailedLogin', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Users_RecordFailedLogin;
GO
CREATE PROCEDURE dbo.usp_Users_RecordFailedLogin
    @Email             NVARCHAR(150),
    @MaxFailedAttempts INT,
    @LockoutMinutes    INT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @NowUtc DATETIME2(3) = SYSUTCDATETIME();

    UPDATE dbo.Users
    SET
        FailedLoginAttempts = CASE
                                  WHEN LockoutEndUtc IS NOT NULL AND LockoutEndUtc <= @NowUtc THEN 1
                                  ELSE FailedLoginAttempts + 1
                              END,
        LockoutEndUtc = CASE
                            WHEN (CASE WHEN LockoutEndUtc IS NOT NULL AND LockoutEndUtc <= @NowUtc THEN 1 ELSE FailedLoginAttempts + 1 END) >= @MaxFailedAttempts
                            THEN DATEADD(MINUTE, @LockoutMinutes, @NowUtc)
                            ELSE NULL
                        END,
        UpdatedAt = @NowUtc
    WHERE Email = @Email;

    SELECT
        UserId,
        Email,
        Role,
        DepartmentId,
        FailedLoginAttempts,
        LockoutEndUtc,
        CAST(CASE WHEN LockoutEndUtc IS NOT NULL AND LockoutEndUtc > @NowUtc THEN 1 ELSE 0 END AS BIT) AS IsLockedNow
    FROM dbo.Users
    WHERE Email = @Email;
END
GO

/* =============================================================================
   SENSITIVE RECORDS (ROW-LEVEL RELATIONAL ISOLATION)
   ========================================================================== */

IF OBJECT_ID(N'dbo.usp_Records_GetPaged', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_GetPaged;
GO
CREATE PROCEDURE dbo.usp_Records_GetPaged
    @UserRole            NVARCHAR(30),
    @UserDepartmentId    INT,
    @SearchTerm          NVARCHAR(120) = NULL,
    @ClassificationLevel NVARCHAR(30)  = NULL,
    @FilterDepartmentId  INT           = NULL,
    @PageNumber          INT           = 1,
    @PageSize            INT           = 10,
    @TotalCount          INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageNumber < 1 SET @PageNumber = 1;
    IF @PageSize < 1 OR @PageSize > 100 SET @PageSize = 10;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;
    DECLARE @EscapedSearch NVARCHAR(240) = NULL;

    IF @SearchTerm IS NOT NULL AND LEN(LTRIM(RTRIM(@SearchTerm))) > 0
    BEGIN
        SET @EscapedSearch = N'%' +
            REPLACE(
                REPLACE(
                    REPLACE(
                        REPLACE(LTRIM(RTRIM(@SearchTerm)), N'\', N'\\'),
                        N'%', N'\%'),
                    N'_', N'\_'),
                N'[', N'\[')
            + N'%';
    END

    /* Enforce isolation: StandardUser can NEVER filter outside their own DepartmentId */
    SELECT @TotalCount = COUNT(1)
    FROM dbo.SensitiveRecords sr
    WHERE sr.IsDeleted = 0
      AND (
            (@UserRole = N'Admin' AND (@FilterDepartmentId IS NULL OR sr.DepartmentId = @FilterDepartmentId))
            OR
            (@UserRole <> N'Admin' AND sr.DepartmentId = @UserDepartmentId)
          )
      AND (@ClassificationLevel IS NULL OR sr.ClassificationLevel = @ClassificationLevel)
      AND (
            @EscapedSearch IS NULL
            OR sr.RecordCode LIKE @EscapedSearch ESCAPE N'\'
            OR sr.FullName LIKE @EscapedSearch ESCAPE N'\'
            OR sr.ContactEmail LIKE @EscapedSearch ESCAPE N'\'
            OR sr.NationalIdOrRef LIKE @EscapedSearch ESCAPE N'\'
          );

    SELECT
        sr.RecordId,
        sr.RecordCode,
        sr.FullName,
        sr.ClassificationLevel,
        sr.ContactEmail,
        sr.ContactPhone,
        sr.NationalIdOrRef,
        sr.Notes,
        sr.DepartmentId,
        d.DepartmentCode,
        d.DepartmentName,
        sr.CreatedByUserId,
        cu.FullName AS CreatedByName,
        sr.UpdatedByUserId,
        uu.FullName AS UpdatedByName,
        sr.IsDeleted,
        sr.CreatedAt,
        sr.UpdatedAt
    FROM dbo.SensitiveRecords sr
    INNER JOIN dbo.Departments d ON d.DepartmentId = sr.DepartmentId
    INNER JOIN dbo.Users cu ON cu.UserId = sr.CreatedByUserId
    LEFT JOIN dbo.Users uu ON uu.UserId = sr.UpdatedByUserId
    WHERE sr.IsDeleted = 0
      AND (
            (@UserRole = N'Admin' AND (@FilterDepartmentId IS NULL OR sr.DepartmentId = @FilterDepartmentId))
            OR
            (@UserRole <> N'Admin' AND sr.DepartmentId = @UserDepartmentId)
          )
      AND (@ClassificationLevel IS NULL OR sr.ClassificationLevel = @ClassificationLevel)
      AND (
            @EscapedSearch IS NULL
            OR sr.RecordCode LIKE @EscapedSearch ESCAPE N'\'
            OR sr.FullName LIKE @EscapedSearch ESCAPE N'\'
            OR sr.ContactEmail LIKE @EscapedSearch ESCAPE N'\'
            OR sr.NationalIdOrRef LIKE @EscapedSearch ESCAPE N'\'
          )
    ORDER BY sr.UpdatedAt DESC, sr.RecordId DESC
    OFFSET @Offset ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END
GO

IF OBJECT_ID(N'dbo.usp_Records_GetById', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_GetById;
GO
CREATE PROCEDURE dbo.usp_Records_GetById
    @RecordId         INT,
    @UserRole         NVARCHAR(30),
    @UserDepartmentId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        sr.RecordId,
        sr.RecordCode,
        sr.FullName,
        sr.ClassificationLevel,
        sr.ContactEmail,
        sr.ContactPhone,
        sr.NationalIdOrRef,
        sr.Notes,
        sr.DepartmentId,
        d.DepartmentCode,
        d.DepartmentName,
        sr.CreatedByUserId,
        cu.FullName AS CreatedByName,
        sr.UpdatedByUserId,
        uu.FullName AS UpdatedByName,
        sr.IsDeleted,
        sr.CreatedAt,
        sr.UpdatedAt
    FROM dbo.SensitiveRecords sr
    INNER JOIN dbo.Departments d ON d.DepartmentId = sr.DepartmentId
    INNER JOIN dbo.Users cu ON cu.UserId = sr.CreatedByUserId
    LEFT JOIN dbo.Users uu ON uu.UserId = sr.UpdatedByUserId
    WHERE sr.RecordId = @RecordId
      AND sr.IsDeleted = 0
      AND (@UserRole = N'Admin' OR sr.DepartmentId = @UserDepartmentId);
END
GO

IF OBJECT_ID(N'dbo.usp_Records_GetOwnershipInfo', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_GetOwnershipInfo;
GO
CREATE PROCEDURE dbo.usp_Records_GetOwnershipInfo
    @RecordId INT
AS
BEGIN
    SET NOCOUNT ON;

    /* Returns only non-PII ownership metadata for tamper detection & audit logging */
    SELECT
        RecordId,
        RecordCode,
        DepartmentId,
        IsDeleted
    FROM dbo.SensitiveRecords
    WHERE RecordId = @RecordId;
END
GO

IF OBJECT_ID(N'dbo.usp_Records_RecordCodeExists', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_RecordCodeExists;
GO
CREATE PROCEDURE dbo.usp_Records_RecordCodeExists
    @RecordCode      NVARCHAR(32),
    @ExcludeRecordId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(
        CASE WHEN EXISTS (
            SELECT 1
            FROM dbo.SensitiveRecords
            WHERE RecordCode = @RecordCode
              AND (@ExcludeRecordId IS NULL OR RecordId <> @ExcludeRecordId)
        ) THEN 1 ELSE 0 END
    AS BIT) AS RecordCodeExists;
END
GO

IF OBJECT_ID(N'dbo.usp_Records_Create', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_Create;
GO
CREATE PROCEDURE dbo.usp_Records_Create
    @RecordCode          NVARCHAR(32),
    @FullName            NVARCHAR(120),
    @ClassificationLevel NVARCHAR(30),
    @ContactEmail        NVARCHAR(150),
    @ContactPhone        NVARCHAR(30),
    @NationalIdOrRef     NVARCHAR(64),
    @Notes               NVARCHAR(1000) = NULL,
    @DepartmentId        INT,
    @CreatedByUserId     INT,
    @NewRecordId         INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @NowUtc DATETIME2(3) = SYSUTCDATETIME();

    INSERT INTO dbo.SensitiveRecords
    (
        RecordCode,
        FullName,
        ClassificationLevel,
        ContactEmail,
        ContactPhone,
        NationalIdOrRef,
        Notes,
        DepartmentId,
        CreatedByUserId,
        UpdatedByUserId,
        IsDeleted,
        CreatedAt,
        UpdatedAt
    )
    VALUES
    (
        @RecordCode,
        @FullName,
        @ClassificationLevel,
        @ContactEmail,
        @ContactPhone,
        @NationalIdOrRef,
        @Notes,
        @DepartmentId,
        @CreatedByUserId,
        @CreatedByUserId,
        0,
        @NowUtc,
        @NowUtc
    );

    SET @NewRecordId = CAST(SCOPE_IDENTITY() AS INT);
END
GO

IF OBJECT_ID(N'dbo.usp_Records_Update', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_Update;
GO
CREATE PROCEDURE dbo.usp_Records_Update
    @RecordId            INT,
    @RecordCode          NVARCHAR(32),
    @FullName            NVARCHAR(120),
    @ClassificationLevel NVARCHAR(30),
    @ContactEmail        NVARCHAR(150),
    @ContactPhone        NVARCHAR(30),
    @NationalIdOrRef     NVARCHAR(64),
    @Notes               NVARCHAR(1000) = NULL,
    @DepartmentId        INT,
    @UpdatedByUserId     INT,
    @UserRole            NVARCHAR(30),
    @UserDepartmentId    INT,
    @RowsAffected        INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.SensitiveRecords
    SET
        RecordCode          = @RecordCode,
        FullName            = @FullName,
        ClassificationLevel = @ClassificationLevel,
        ContactEmail        = @ContactEmail,
        ContactPhone        = @ContactPhone,
        NationalIdOrRef     = @NationalIdOrRef,
        Notes               = @Notes,
        DepartmentId        = CASE WHEN @UserRole = N'Admin' THEN @DepartmentId ELSE DepartmentId END,
        UpdatedByUserId     = @UpdatedByUserId,
        UpdatedAt           = SYSUTCDATETIME()
    WHERE RecordId = @RecordId
      AND IsDeleted = 0
      AND (@UserRole = N'Admin' OR DepartmentId = @UserDepartmentId);

    SET @RowsAffected = @@ROWCOUNT;
END
GO

IF OBJECT_ID(N'dbo.usp_Records_SoftDelete', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Records_SoftDelete;
GO
CREATE PROCEDURE dbo.usp_Records_SoftDelete
    @RecordId         INT,
    @UpdatedByUserId  INT,
    @UserRole         NVARCHAR(30),
    @UserDepartmentId INT,
    @RowsAffected     INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.SensitiveRecords
    SET
        IsDeleted       = 1,
        UpdatedByUserId = @UpdatedByUserId,
        UpdatedAt       = SYSUTCDATETIME()
    WHERE RecordId = @RecordId
      AND IsDeleted = 0
      AND (@UserRole = N'Admin' OR DepartmentId = @UserDepartmentId);

    SET @RowsAffected = @@ROWCOUNT;
END
GO

/* =============================================================================
   DASHBOARD KPI METRICS
   ========================================================================== */

IF OBJECT_ID(N'dbo.usp_Dashboard_GetStats', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_Dashboard_GetStats;
GO
CREATE PROCEDURE dbo.usp_Dashboard_GetStats
    @UserRole         NVARCHAR(30),
    @UserDepartmentId INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        (SELECT COUNT(1)
         FROM dbo.SensitiveRecords sr
         WHERE sr.IsDeleted = 0
           AND (@UserRole = N'Admin' OR sr.DepartmentId = @UserDepartmentId)) AS TotalRecords,

        (SELECT COUNT(1)
         FROM dbo.SensitiveRecords sr
         WHERE sr.IsDeleted = 0
           AND sr.ClassificationLevel IN (N'Confidential', N'Restricted')
           AND (@UserRole = N'Admin' OR sr.DepartmentId = @UserDepartmentId)) AS HighSensitivityRecords,

        (SELECT COUNT(1)
         FROM dbo.Users u
         WHERE u.IsActive = 1
           AND (@UserRole = N'Admin' OR u.DepartmentId = @UserDepartmentId)) AS ActiveUsersCount,

        (SELECT COUNT(1)
         FROM dbo.AuditLogs a
         WHERE (@UserRole = N'Admin' OR a.DepartmentId = @UserDepartmentId)) AS TotalAuditLogsCount,

        (SELECT COUNT(1)
         FROM dbo.AuditLogs a
         WHERE a.Severity = N'SecurityAlert'
           AND (@UserRole = N'Admin' OR a.DepartmentId = @UserDepartmentId)) AS SecurityAlertsCount,

        d.DepartmentName,
        d.DepartmentCode
    FROM dbo.Departments d
    WHERE d.DepartmentId = @UserDepartmentId;
END
GO

/* =============================================================================
   AUDIT LOGS
   ========================================================================== */

IF OBJECT_ID(N'dbo.usp_AuditLogs_Insert', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_AuditLogs_Insert;
GO
CREATE PROCEDURE dbo.usp_AuditLogs_Insert
    @UserId        INT             = NULL,
    @UserEmail     NVARCHAR(150)   = NULL,
    @UserRole      NVARCHAR(30)    = NULL,
    @DepartmentId  INT             = NULL,
    @ActionType    NVARCHAR(50),
    @EntityName    NVARCHAR(50),
    @EntityId      NVARCHAR(64)    = NULL,
    @Severity      NVARCHAR(20),
    @IpAddress     NVARCHAR(64)    = NULL,
    @Details       NVARCHAR(1000),
    @NewAuditLogId BIGINT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.AuditLogs
    (
        UserId,
        UserEmail,
        UserRole,
        DepartmentId,
        ActionType,
        EntityName,
        EntityId,
        Severity,
        IpAddress,
        Details,
        CreatedAt
    )
    VALUES
    (
        @UserId,
        @UserEmail,
        @UserRole,
        @DepartmentId,
        @ActionType,
        @EntityName,
        @EntityId,
        @Severity,
        @IpAddress,
        @Details,
        SYSUTCDATETIME()
    );

    SET @NewAuditLogId = CAST(SCOPE_IDENTITY() AS BIGINT);
END
GO

IF OBJECT_ID(N'dbo.usp_AuditLogs_GetPaged', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_AuditLogs_GetPaged;
GO
CREATE PROCEDURE dbo.usp_AuditLogs_GetPaged
    @SearchTerm NVARCHAR(150) = NULL,
    @Severity   NVARCHAR(20)  = NULL,
    @ActionType NVARCHAR(50)  = NULL,
    @PageNumber INT           = 1,
    @PageSize   INT           = 15,
    @TotalCount INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageNumber < 1 SET @PageNumber = 1;
    IF @PageSize < 1 OR @PageSize > 100 SET @PageSize = 15;

    DECLARE @Offset INT = (@PageNumber - 1) * @PageSize;
    DECLARE @EscapedSearch NVARCHAR(300) = NULL;

    IF @SearchTerm IS NOT NULL AND LEN(LTRIM(RTRIM(@SearchTerm))) > 0
    BEGIN
        SET @EscapedSearch = N'%' +
            REPLACE(
                REPLACE(
                    REPLACE(
                        REPLACE(LTRIM(RTRIM(@SearchTerm)), N'\', N'\\'),
                        N'%', N'\%'),
                    N'_', N'\_'),
                N'[', N'\[')
            + N'%';
    END

    SELECT @TotalCount = COUNT(1)
    FROM dbo.AuditLogs a
    WHERE (@Severity IS NULL OR a.Severity = @Severity)
      AND (@ActionType IS NULL OR a.ActionType = @ActionType)
      AND (
            @EscapedSearch IS NULL
            OR a.UserEmail LIKE @EscapedSearch ESCAPE N'\'
            OR a.ActionType LIKE @EscapedSearch ESCAPE N'\'
            OR a.EntityName LIKE @EscapedSearch ESCAPE N'\'
            OR a.Details LIKE @EscapedSearch ESCAPE N'\'
          );

    SELECT
        a.AuditLogId,
        a.UserId,
        a.UserEmail,
        a.UserRole,
        a.DepartmentId,
        d.DepartmentName,
        a.ActionType,
        a.EntityName,
        a.EntityId,
        a.Severity,
        a.IpAddress,
        a.Details,
        a.CreatedAt
    FROM dbo.AuditLogs a
    LEFT JOIN dbo.Departments d ON d.DepartmentId = a.DepartmentId
    WHERE (@Severity IS NULL OR a.Severity = @Severity)
      AND (@ActionType IS NULL OR a.ActionType = @ActionType)
      AND (
            @EscapedSearch IS NULL
            OR a.UserEmail LIKE @EscapedSearch ESCAPE N'\'
            OR a.ActionType LIKE @EscapedSearch ESCAPE N'\'
            OR a.EntityName LIKE @EscapedSearch ESCAPE N'\'
            OR a.Details LIKE @EscapedSearch ESCAPE N'\'
          )
    ORDER BY a.CreatedAt DESC, a.AuditLogId DESC
    OFFSET @Offset ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END
GO

IF OBJECT_ID(N'dbo.usp_AuditLogs_GetRecent', N'P') IS NOT NULL
    DROP PROCEDURE dbo.usp_AuditLogs_GetRecent;
GO
CREATE PROCEDURE dbo.usp_AuditLogs_GetRecent
    @UserRole         NVARCHAR(30),
    @UserDepartmentId INT,
    @TopN             INT = 8
AS
BEGIN
    SET NOCOUNT ON;

    IF @TopN < 1 OR @TopN > 50 SET @TopN = 8;

    SELECT TOP (@TopN)
        a.AuditLogId,
        a.UserId,
        a.UserEmail,
        a.UserRole,
        a.DepartmentId,
        d.DepartmentName,
        a.ActionType,
        a.EntityName,
        a.EntityId,
        a.Severity,
        a.IpAddress,
        a.Details,
        a.CreatedAt
    FROM dbo.AuditLogs a
    LEFT JOIN dbo.Departments d ON d.DepartmentId = a.DepartmentId
    WHERE (@UserRole = N'Admin' OR a.DepartmentId = @UserDepartmentId)
    ORDER BY a.CreatedAt DESC, a.AuditLogId DESC;
END
GO
