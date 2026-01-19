using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace Stocky.Core;

public class AppDbContext : DbContext
{
    public DbSet<Stock> Stocks => Set<Stock>();
    public DbSet<Candle> Candles => Set<Candle>();
    public DbSet<WatchlistItem> Watchlist => Set<WatchlistItem>();

    public AppDbContext() 
    { 
    }

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) 
    { 
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Stock>()
            .HasKey(s => s.Symbol);

        model.Entity<Candle>()
            .HasKey(c => new { c.Symbol, c.DateTime });

        model.Entity<Candle>()
            .HasOne(c => c.Stock)
            .WithMany(s => s.Candles)
            .HasForeignKey(c => c.Symbol);

        model.Entity<WatchlistItem>()
            .HasKey(w => w.Id);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (!options.IsConfigured)
        {
            var baseDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Stocky",
                "Data");

            Directory.CreateDirectory(baseDir);

            var dbPath = Path.Combine(baseDir, "stocky.db");

            options.UseSqlite($"Data Source={dbPath}");
        }
    }

}
