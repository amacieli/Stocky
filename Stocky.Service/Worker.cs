using Stocky.Core;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.SignalR;

namespace Stocky.Service;

public partial class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger; 
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<StockUpdateHub> _hub;

    public Worker(ILogger<Worker> logger, IServiceScopeFactory scopeFactory, IHubContext<StockUpdateHub> hub) 
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _hub = hub;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // 1. Wait until next midnight
            var now = DateTime.Now;
            var nextMidnight = now.Date.AddDays(1);
            var delayUntilMidnight = nextMidnight - now;

            _logger.LogInformation("Waiting until midnight: {time}", nextMidnight);
            await Task.Delay(delayUntilMidnight, stoppingToken);

            // 2. Midnight reached — begin daily processing
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var symbols = db.Watchlist
                            .OrderBy(w => w.Symbol)
                            .Select(w => w.Symbol)
                            .ToList();

            _logger.LogInformation("Starting daily update cycle at {time}", DateTimeOffset.Now);

            // 3. Process each symbol every 15 minutes
            foreach (var symbol in symbols)
            {
                if (stoppingToken.IsCancellationRequested)
                    return;

                _logger.LogInformation("Updating {symbol}", symbol);
                await UpdateSymbolAsync(symbol, stoppingToken);

                // Wait 15 minutes before next symbol
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }

            _logger.LogInformation("Daily update cycle complete at {time}", DateTimeOffset.Now);

            // 4. Loop repeats — next iteration waits until next midnight
        }
    }


    private async Task UpdateSymbolAsync(string symbol, CancellationToken token)
    {
        const int maxRetries = 3;
        int attempt = 0;

        while (attempt < maxRetries && !token.IsCancellationRequested)
        {
            attempt++;

            _logger.LogInformation("[WORKER] Updating {symbol} (attempt {attempt})", symbol, attempt);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                _logger.LogInformation("Updating {symbol} (attempt {attempt})", symbol, attempt);

                int inserted = await HistoryUpdater.LoadHistoryIncremental(db, symbol, _logger, token);
                IndicatorCalculator.ComputeIndicatorsForSymbol(db, symbol);

                await db.SaveChangesAsync(token);

                _logger.LogInformation("{symbol}: inserted {count} candles", symbol, inserted);
                return; // success — exit retry loop
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating {symbol} on attempt {attempt}", symbol, attempt);

                if (attempt >= maxRetries)
                {
                    _logger.LogError("Giving up on {symbol} after {maxRetries} attempts", symbol, maxRetries);
                    return;
                }

                // Backoff delay
                await Task.Delay(TimeSpan.FromSeconds(10 * attempt), token);
            }
        }
    }

    public async Task HandleImmediateUpdate(string symbol, string connectionId)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await HistoryUpdater.LoadHistoryIncremental(db, symbol, _logger, CancellationToken.None);
        IndicatorCalculator.ComputeIndicatorsForSymbol(db, symbol);
        await db.SaveChangesAsync();
        if (!db.Watchlist.Any(w => w.Symbol == symbol))
        {
            await db.Watchlist.AddAsync(new WatchlistItem { Symbol = symbol });
            await db.SaveChangesAsync();
        }
        await _hub.Clients.Client(connectionId).SendAsync("UpdateComplete", symbol);
    }
}
