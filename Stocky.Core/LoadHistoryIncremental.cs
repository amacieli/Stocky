using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;

namespace Stocky.Core;

public static class HistoryUpdater
{
    public static async Task<int> LoadHistoryIncremental(AppDbContext db, string symbol, ILogger logger, CancellationToken token)
    {
        // Ensure stock row exists
        var stock = db.Stocks.Find(symbol);
        if (stock == null)
        {
            stock = new Stock
            {
                Symbol = symbol,
                LastUpdated = DateTime.MinValue
            };
            db.Stocks.Add(stock);
            db.SaveChanges();
        }

        try
        {
            DateTime startDate;

            if (stock.LastUpdated == DateTime.MinValue)
            {
                // First time loading → full 10-year history
                startDate = DateTime.Today.AddYears(-10);
            }
            else
            {
                // Incremental load → fetch only missing days
                startDate = stock.LastUpdated.AddDays(1);
            }

            // Only fetch completed daily candles
            var endDate = DateTime.Today.AddDays(-1);

            bool firstLoad = stock.LastUpdated == DateTime.MinValue;

            var json = await YahooClient.GetHistoryAsync(symbol, firstLoad, startDate, endDate, logger);

            var candles = YahooParser.Parse(json, symbol);

            bool IsValidCryptoDaily(Candle c)
            {
                // 1. Reject future or current-day partial candles
                if (c.DateTime.Date >= DateTime.UtcNow.Date)
                    return false;

                // 2. Reject placeholder candles
                if (c.Open == 0 && c.High == 0 && c.Low == 0 && c.Close == 0)
                    return false;

                return true;
            }

            candles = candles
                .Where(c => IsValidCryptoDaily(c))
                .ToList();

            logger.LogInformation("[LOADHISTORYINCREMENTAL.CS] JSON length: {len}", json.ToString().Length);
            logger.LogInformation("[LOADHISTORYINCREMENTAL.CS] Parsed {count} candles for {symbol}", candles.Count, symbol);

            if (candles.Count == 0)
                return 0;

            // Get existing dates to avoid duplicates
            var existingDates = db.Candles
                .Where(c => c.Symbol == symbol)
                .Select(c => c.DateTime)
                .ToHashSet();

            // Insert only missing candles
            var newRows = candles
                .Where(c => !existingDates.Contains(c.DateTime))
                .Select(c => new Candle
                {
                    Symbol = symbol,
                    DateTime = c.DateTime,
                    Open = c.Open,
                    High = c.High,
                    Low = c.Low,
                    Close = c.Close,
                    Volume = c.Volume
                })
                .ToList();

            if (newRows.Count > 0)
            {
                db.Candles.AddRange(newRows);
                stock.LastUpdated = newRows.Max(c => c.DateTime);

                IndicatorCalculator.ComputeIndicatorsForSymbol(db, symbol);

                await db.SaveChangesAsync(token);

                return newRows.Count;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error fetching history for {symbol}: {ex.Message}");
            return 0;
        }

        return 0;
    }


}