using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Stocky.Core;
using Stocky.Service;

var builder = WebApplication.CreateBuilder(args);

// Enable Windows Service hosting
builder.Host.UseWindowsService();

builder.Services.AddSignalR();

// Worker must be a singleton so the Hub can call into it
builder.Services.AddSingleton<Worker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<Worker>());

// Build a stable, non-hardcoded path under LocalApplicationData
var baseDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Stocky",
    "Data");

Directory.CreateDirectory(baseDir);

var dbPath = Path.Combine(baseDir, "stocky.db");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

var app = builder.Build();

app.MapHub<StockUpdateHub>("/stockUpdates");

app.Run();
