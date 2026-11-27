# Enterprise Data Security & Management Engine

A production-grade **ASP.NET Core 8 MVC** reference architecture built with **Pure ADO.NET (`Microsoft.Data.SqlClient`)** and **Microsoft SQL Server** (strictly **no EF Core / ORM**) to demonstrate:

- Zero SQL injection vectors via **100% static parameterized Stored Procedures** and explicit `SqlDbType` bindings (never `AddWithValue`).
- **Dual-Layer Relational Data Isolation** enforced in both Business Logic Services and SQL Server Stored Procedures (`DepartmentId` scoping for `StandardUser`, cross-department ID tampering detection, and `SecurityAlert` auditing).
- **ACID Transaction Integrity (`SqlTransaction`)** wrapping every record mutation (`Create`, `Update`, `SoftDelete`) and `AuditLogs` insertion atomically.
- **Resilient Connection Lifecycle Management** via `DbConnectionFactory` (`await using` disposal + exponential backoff retry on transient SQL errors/drops).
- **Centralized Input Sanitization & Validation** (`UserValidator`, `RecordValidator`, `InputSanitizer`) and **Global Exception Handling Middleware**.

---

## Architecture Diagram

```mermaid
flowchart TB
    Client["Browser (Razor Views + Bootstrap 5 + Vanilla JS)"] --> MW["GlobalExceptionMiddleware"]
    MW --> Auth["Cookie Auth + Session + AntiForgery"]
    Auth --> Ctrl["MVC Controllers (Account, Dashboard, Records, Audit)"]
    Ctrl --> Val["Centralized Validation Engine (UserValidator, RecordValidator, InputSanitizer)"]
    Ctrl --> Svc["Business Logic Services (AuthService, RecordService, AuditService)"]
    Svc --> DAL["Pure ADO.NET Repositories (User, Record, Department, Audit)"]
    DAL --> Factory["DbConnectionFactory (Lifecycle + Transient Retry + SqlTransaction)"]
    Factory --> DB["Microsoft SQL Server (Stored Procedures + FK + Indexes)"]
```

---

## Folder Structure

- `Database/` — `01_Schema.sql`, `02_StoredProcedures.sql`, `03_SeedData.sql`
- `Models/` — Domain Entities (`User`, `Department`, `SensitiveRecord`, `AuditLog`) & ViewModels
- `DataAccess/` — `DbConnectionFactory.cs`, `SqlParameterHelper.cs`, `Interfaces/`, `Repositories/`
- `BusinessLogic/` — `Validation/` (`InputSanitizer`, `UserValidator`, `RecordValidator`, `DataMaskingHelper`) & `Services/` (`AuthService`, `RecordService`, `AuditService`)
- `Middleware/` — `GlobalExceptionMiddleware.cs`
- `Controllers/` — `BaseController`, `AccountController`, `DashboardController`, `RecordsController`, `AuditController`, `HomeController`
- `Views/` — Dark/Light enterprise UI, server-side filtered & paginated data grid, audited PII reveal toggle, and Admin Audit Ledger

---

## Setup & Running Locally

### 1. Prerequisites
- .NET 8 SDK (`8.0.x`)
- Microsoft SQL Server (2012+ / 2019 / 2022 / LocalDB)
- `sqlcmd` or SQL Server Management Studio (SSMS)

### 2. Provision Database & Seed Data
Run the SQL scripts in order against your SQL Server instance (example for local Windows Auth `localhost`):

```powershell
sqlcmd -S localhost -E -C -b -i Database\01_Schema.sql
sqlcmd -S localhost -E -C -b -i Database\02_StoredProcedures.sql
sqlcmd -S localhost -E -C -b -i Database\03_SeedData.sql
```

Update `ConnectionStrings:DefaultConnection` in `appsettings.json` if using a named instance (e.g., `.\SQLEXPRESS` or `(localdb)\MSSQLLocalDB`) or SQL authentication.

### 3. Build & Run

```powershell
dotnet restore
dotnet build
dotnet run
```

---

## Seeded Demo Accounts (BCrypt Work Factor 11)

| Role | Department | Email | Password |
| :--- | :--- | :--- | :--- |
| `Admin` | Information Security (`SEC`) | `admin@enterprise-sec.local` | `Admin@Secure2026!` |
| `StandardUser` | Finance & Treasury (`FIN`) | `finance.analyst@enterprise-sec.local` | `Finance@User2026!` |
| `StandardUser` | Human Resources (`HRD`) | `hr.specialist@enterprise-sec.local` | `Hr@User2026!` |

### Verifying Row-Level Isolation
1. Sign in as `finance.analyst@enterprise-sec.local` — you will only see Finance (`FIN`) records.
2. Attempt to navigate directly to `/Records/Details/4` or `/Records/Edit/4` (an `HRD` record) or `POST /Records/Reveal/4` — the engine returns **HTTP 403 Forbidden** and records an `UNAUTHORIZED_ACCESS_ATTEMPT` `SecurityAlert` in `dbo.AuditLogs`.
3. Sign in as `admin@enterprise-sec.local` and open **Audit Ledger** to inspect the recorded alert.
