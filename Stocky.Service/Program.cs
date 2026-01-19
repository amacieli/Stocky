using Stocky.Core;
using Stocky.Service;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

// Build a stable, non-hardcoded path under LocalApplicationData
var baseDir = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Stocky",
    "Data");

Directory.CreateDirectory(baseDir);

var dbPath = Path.Combine(baseDir, "stocky.db");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
