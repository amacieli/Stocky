using System;
using System.Collections.Generic;
using System.Text;

namespace Stocky.Core
{
    public static class HistoryUpdater
    {
        public static async Task<int> LoadHistoryIncremental(AppDbContext db, string symbol, CancellationToken token)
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

            // Fetch from Yahoo
            try
            {
                var json = await YahooClient.GetHistoryAsync(symbol, startDate, DateTime.Today);
                var candles = YahooParser.Parse(json, symbol);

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
}