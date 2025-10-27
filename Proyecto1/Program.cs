using System;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Proyecto1.Data;
using Proyecto1.Models;
using Proyecto1.Seed;
using Proyecto1.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://localhost:5200");

builder.Services.AddControllersWithViews();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection is not configured.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString);
});

var authenticationOptions = builder.Configuration.GetSection("AuthenticationOptions");
var maxFailedAttempts = authenticationOptions.GetValue<int?>("MaxFailedAttempts") ?? 5;
var lockoutMinutes = authenticationOptions.GetValue<double?>("LockoutMinutes") ?? 5;
var sessionTimeoutMinutes = authenticationOptions.GetValue<double?>("SessionTimeoutMinutes") ?? 60;

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(sessionTimeoutMinutes);
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<IDocenteAuthService>(sp =>
{
    var context = sp.GetRequiredService<ApplicationDbContext>();
    var logger = sp.GetRequiredService<ILogger<DocenteAuthService>>();
    var hasher = sp.GetRequiredService<IPasswordHasher>();
    return new DocenteAuthService(context, logger, hasher, maxFailedAttempts, TimeSpan.FromMinutes(lockoutMinutes));
});

builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.EnsureCreated();
    SeedData.EnsureSeededAsync(scope.ServiceProvider).GetAwaiter().GetResult();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
