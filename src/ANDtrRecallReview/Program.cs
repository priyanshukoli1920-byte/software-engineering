using ANDtrRecallReview.Data;
using ANDtrRecallReview.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ----- MVC -----
builder.Services.AddControllersWithViews();

// ----- Database: SQL Server LocalDB on Windows, SQLite elsewhere (set in appsettings.json) -----
var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
if (provider == "SqlServer" && !OperatingSystem.IsWindows())
{
    provider = "Sqlite"; // LocalDB only exists on Windows
}
var connectionString = builder.Configuration.GetConnectionString(provider)
    ?? throw new InvalidOperationException($"No connection string named '{provider}'.");
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (provider == "SqlServer")
    {
        options.UseSqlServer(connectionString);
    }
    else
    {
        options.UseSqlite(connectionString);
    }
});

// ----- Services -----
builder.Services.AddScoped<NoticeSearchService>();

// ----- Cookie login with Employee / Customer roles -----
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// ----- Create the database and import the dataset on first run -----
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var datasetPath = Path.Combine(AppContext.BaseDirectory, "Data", "FDAdataset.xlsx");
    logger.LogInformation("Using database provider {Provider}", provider);
    DbInitializer.Initialise(db, datasetPath, logger);
}

// ----- HTTP pipeline -----
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus/{0}");
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

/// <summary>Exposed for logging categories.</summary>
public partial class Program
{
}
