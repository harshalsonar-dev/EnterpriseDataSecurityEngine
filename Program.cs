using EnterpriseDataSecurityEngine.BusinessLogic;
using EnterpriseDataSecurityEngine.BusinessLogic.Services;
using EnterpriseDataSecurityEngine.BusinessLogic.Validation;
using EnterpriseDataSecurityEngine.DataAccess;
using EnterpriseDataSecurityEngine.DataAccess.Interfaces;
using EnterpriseDataSecurityEngine.DataAccess.Repositories;
using EnterpriseDataSecurityEngine.Middleware;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// 1. Strongly-typed configuration options
builder.Services.Configure<DatabaseResilienceOptions>(
    builder.Configuration.GetSection(DatabaseResilienceOptions.SectionName));
builder.Services.Configure<SecuritySettingsOptions>(
    builder.Configuration.GetSection(SecuritySettingsOptions.SectionName));

var securitySettings = builder.Configuration
    .GetSection(SecuritySettingsOptions.SectionName)
    .Get<SecuritySettingsOptions>() ?? new SecuritySettingsOptions();

// 2. MVC & Anti-Forgery (supports form hidden field + AJAX header for Reveal requests)
builder.Services.AddControllersWithViews();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// 3. Cookie Authentication & Session State
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "EDSE.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(Math.Max(15, securitySettings.CookieExpirationMinutes));
    });

builder.Services.AddAuthorization();

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = "EDSE.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.IdleTimeout = TimeSpan.FromMinutes(Math.Max(5, securitySettings.SessionIdleTimeoutMinutes));
});

// 4. Data Access Layer (Pure ADO.NET — No ORM / EF Core)
builder.Services.AddSingleton<IDbConnectionFactory, DbConnectionFactory>();
builder.Services.AddScoped<IDepartmentRepository, DepartmentRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRecordRepository, RecordRepository>();
builder.Services.AddScoped<IAuditRepository, AuditRepository>();

// 5. Business Logic Layer & Centralized Validators
builder.Services.AddSingleton<UserValidator>();
builder.Services.AddSingleton<RecordValidator>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRecordService, RecordService>();

var app = builder.Build();

// 6. HTTP Request Pipeline
app.UseMiddleware<GlobalExceptionMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
