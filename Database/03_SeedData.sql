/*
================================================================================
  Enterprise Data Security & Management Engine
  Script: 03_SeedData.sql
  Target: Microsoft SQL Server
  Purpose: Idempotent seed data for Departments, Demo Users (BCrypt work=11),
           SensitiveRecords across isolated departments, and initial AuditLogs.

  Demo Credentials (for local testing):
    1. Admin (Security Governance):
       Email:    admin@enterprise-sec.local
       Password: Admin@Secure2026!
    2. StandardUser (Finance):
       Email:    finance.analyst@enterprise-sec.local
       Password: Finance@User2026!
    3. StandardUser (Human Resources):
       Email:    hr.specialist@enterprise-sec.local
       Password: Hr@User2026!
================================================================================
*/

USE [EnterpriseDataSecurityDb];
GO

SET NOCOUNT ON;
GO

/* -----------------------------------------------------------------------------
   1. Seed Departments
   -------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'SEC')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName, Description)
    VALUES (N'SEC', N'Information Security', N'Enterprise Governance, Risk, Compliance & SOC Operations');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'FIN')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName, Description)
    VALUES (N'FIN', N'Finance & Treasury', N'Corporate Payroll, Banking & Tax Compliance Records');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'HRD')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName, Description)
    VALUES (N'HRD', N'Human Resources', N'Employee Personnel Files, Benefits & Background Screening');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'ENG')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName, Description)
    VALUES (N'ENG', N'Core Engineering', N'Infrastructure Keys, Vendor Contracts & Architecture Assets');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE DepartmentCode = N'LEG')
    INSERT INTO dbo.Departments (DepartmentCode, DepartmentName, Description)
    VALUES (N'LEG', N'Legal & Regulatory', N'Litigation Holds, NDA Registries & Audit Disclosures');
GO

/* -----------------------------------------------------------------------------
   2. Seed Users (BCrypt.Net-Next, Work Factor = 11)
   -------------------------------------------------------------------------- */
DECLARE @SecDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SEC');
DECLARE @FinDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'FIN');
DECLARE @HrdDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'HRD');

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'admin@enterprise-sec.local')
BEGIN
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, DepartmentId, IsActive)
    VALUES (
        N'Elena Vance (Chief Security Officer)',
        N'admin@enterprise-sec.local',
        N'$2a$11$/OZXX1yyW6UvJaCns7xyje0aEJvcpf9TaUCITyxZJ9EBGOhbRy9CW',
        N'Admin',
        @SecDeptId,
        1
    );
END

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'finance.analyst@enterprise-sec.local')
BEGIN
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, DepartmentId, IsActive)
    VALUES (
        N'Marcus Sterling (Finance Analyst)',
        N'finance.analyst@enterprise-sec.local',
        N'$2a$11$7orXesPoIzslTseQJGfGjObWJ2WKctZ0K1pagX3LXckhAoNY/Qxl2',
        N'StandardUser',
        @FinDeptId,
        1
    );
END

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'hr.specialist@enterprise-sec.local')
BEGIN
    INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, DepartmentId, IsActive)
    VALUES (
        N'Priya Nair (HR Compliance Specialist)',
        N'hr.specialist@enterprise-sec.local',
        N'$2a$11$Tnv1eopR6q7t1/G7uzVVrOwkivTuSRXUCrLW6DVOr3c5HAi3IIDa.',
        N'StandardUser',
        @HrdDeptId,
        1
    );
END
GO

/* -----------------------------------------------------------------------------
   3. Seed SensitiveRecords (Isolated across FIN, HRD, SEC, ENG, LEG)
   -------------------------------------------------------------------------- */
DECLARE @AdminId   INT = (SELECT UserId FROM dbo.Users WHERE Email = N'admin@enterprise-sec.local');
DECLARE @FinUserId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'finance.analyst@enterprise-sec.local');
DECLARE @HrdUserId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'hr.specialist@enterprise-sec.local');

DECLARE @SecDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SEC');
DECLARE @FinDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'FIN');
DECLARE @HrdDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'HRD');
DECLARE @EngDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'ENG');
DECLARE @LegDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'LEG');

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-FIN-1001')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-FIN-1001', N'Arthur Pendelton', N'Restricted', N'a.pendelton@apex-holdings.com', N'+1-212-555-0148', N'TAX-884-21-9043', N'Q4 Executive Wire Authorization Signatory', @FinDeptId, @FinUserId, @FinUserId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-FIN-1002')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-FIN-1002', N'Clara Lindqvist', N'Confidential', N'c.lindqvist@nordicbank.eu', N'+46-8-555-0192', N'IBAN-SE45-5000-0000', N'Cross-border treasury settlement contact', @FinDeptId, @FinUserId, @FinUserId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-FIN-1003')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-FIN-1003', N'David Kowalski', N'Internal', N'd.kowalski@enterprise-sec.local', N'+1-312-555-0177', N'EMP-FIN-0049', N'Annual vendor audit reimbursement lead', @FinDeptId, @FinUserId, @FinUserId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-HRD-2001')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-HRD-2001', N'Sophia Martinez', N'Restricted', N's.martinez@personalmail.org', N'+1-415-555-0133', N'SSN-XXX-XX-4821', N'Executive medical accommodation & clearance file', @HrdDeptId, @HrdUserId, @HrdUserId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-HRD-2002')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-HRD-2002', N'Liam O''Connor', N'Confidential', N'liam.oconnor@enterprise-sec.local', N'+1-617-555-0164', N'BG-CHK-2026-771', N'Level-3 background verification dossier', @HrdDeptId, @HrdUserId, @HrdUserId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-HRD-2003')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-HRD-2003', N'Hannah Abbott', N'Internal', N'h.abbott@enterprise-sec.local', N'+1-206-555-0119', N'EMP-HRD-0192', N'Onboarding compensation band review', @HrdDeptId, @HrdUserId, @HrdUserId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-SEC-3001')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-SEC-3001', N'Victor Krum', N'Restricted', N'v.krum@soc-response.io', N'+1-703-555-0188', N'HSM-KEY-CUST-09', N'Hardware Security Module dual-custody officer', @SecDeptId, @AdminId, @AdminId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-ENG-4001')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-ENG-4001', N'Kenji Takahashi', N'Confidential', N'k.takahashi@cloudcore.jp', N'+81-3-5550-0142', N'SLA-VND-9910', N'Production DR failover primary vendor liaison', @EngDeptId, @AdminId, @AdminId);

IF NOT EXISTS (SELECT 1 FROM dbo.SensitiveRecords WHERE RecordCode = N'REC-LEG-5001')
    INSERT INTO dbo.SensitiveRecords (RecordCode, FullName, ClassificationLevel, ContactEmail, ContactPhone, NationalIdOrRef, Notes, DepartmentId, CreatedByUserId, UpdatedByUserId)
    VALUES (N'REC-LEG-5001', N'Miriam Goldstein', N'Restricted', N'm.goldstein@counsel-llp.com', N'+1-202-555-0155', N'DOCKET-2026-44B', N'Regulatory subpoena preservation custodian', @LegDeptId, @AdminId, @AdminId);
GO

/* -----------------------------------------------------------------------------
   4. Seed Initial AuditLog Baseline Entry
   -------------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM dbo.AuditLogs WHERE ActionType = N'SYSTEM_SEED_INITIALIZED')
BEGIN
    DECLARE @AdminId   INT = (SELECT UserId FROM dbo.Users WHERE Email = N'admin@enterprise-sec.local');
    DECLARE @SecDeptId INT = (SELECT DepartmentId FROM dbo.Departments WHERE DepartmentCode = N'SEC');

    INSERT INTO dbo.AuditLogs (UserId, UserEmail, UserRole, DepartmentId, ActionType, EntityName, EntityId, Severity, IpAddress, Details)
    VALUES (
        @AdminId,
        N'admin@enterprise-sec.local',
        N'Admin',
        @SecDeptId,
        N'SYSTEM_SEED_INITIALIZED',
        N'System',
        N'0',
        N'Info',
        N'127.0.0.1',
        N'Initial enterprise schema, stored procedures, and department-isolated seed dataset initialized.'
    );
END
GO
