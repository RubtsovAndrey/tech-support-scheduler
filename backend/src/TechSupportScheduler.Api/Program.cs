using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;
using TechSupportScheduler.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var serverVersion = new MySqlServerVersion(new Version(8, 0, 0));
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, serverVersion));

// CORS — allow React dev server
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
        policy.WithOrigins("http://localhost:3000", "http://localhost:5173")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

// Services
builder.Services.AddScoped<IEmployeeService, EmployeeService>();
builder.Services.AddScoped<IStationService, StationService>();
builder.Services.AddScoped<IGoldenTemplateService, GoldenTemplateService>();
builder.Services.AddScoped<ITemplateSlotService, TemplateSlotService>();
builder.Services.AddScoped<IEmployeeConstraintService, EmployeeConstraintService>();
builder.Services.AddScoped<IWeeklyHourConstraintService, WeeklyHourConstraintService>();
builder.Services.AddSingleton<IGoogleSheetsService, GoogleSheetsService>();
builder.Services.AddScoped<ISolverService, ScheduleSolverService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();

app.UseCors("AllowFrontend");
// HTTPS redirect отключён — не нужен для dev, вызывает проблемы под VPN
app.MapControllers();

// Health check endpoint
app.MapGet("/api/health", () => Results.Ok(new
{
    Status = "Healthy",
    Timestamp = DateTime.UtcNow,
    Version = "0.1.0"
}));

app.Run();
