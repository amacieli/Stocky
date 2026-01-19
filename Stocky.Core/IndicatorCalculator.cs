using System;
using System.Collections.Generic;
using System.Text;

namespace Stocky.Core
{
    public static class IndicatorCalculator
    {
        public record MacdResult(DateTime Timestamp, double Macd, double Signal, double Histogram);

        public static double[] SimpleMovingAverage(double[] values, int period)
        {
            double[] result = new double[values.Length];
            double sum = 0;

            for (int i = 0; i < values.Length; i++)
            {
                sum += values[i];

                if (i >= period)
                    sum -= values[i - period];

                result[i] = (i >= period - 1) ? sum / period : double.NaN;
            }

            return result;
        }

        public static double[] ExponentialMovingAverage(double[] values, int period)
        {
            double[] result = new double[values.Length];
            double k = 2.0 / (period + 1);

            double? emaPrev = null;

            for (int i = 0; i < values.Length; i++)
            {
                double price = values[i];

                if (emaPrev == null)
                {
                    emaPrev = price; // seed EMA with first value
                }
                else
                {
                    emaPrev = (price - emaPrev.Value) * k + emaPrev.Value;
                }

                result[i] = emaPrev.Value;
            }

            return result;
        }

        public static List<MacdResult> ComputeMacd(double[] closes, int fast, int slow, int signal)
        {
            double[] emaFast = ExponentialMovingAverage(closes, fast);
            double[] emaSlow = ExponentialMovingAverage(closes, slow);
            double[] macd = emaFast.Zip(emaSlow, (f, s) => f - s).ToArray();
            double[] signalLine = ExponentialMovingAverage(macd, signal);
            double[] hist = macd.Zip(signalLine, (m, s) => m - s).ToArray();

            return Enumerable.Range(0, closes.Length)
                .Select(i => new MacdResult(
                    Timestamp: DateTime.Now.AddDays(i),   // replace with real candle timestamp if desired
                    Macd: macd[i],
                    Signal: signalLine[i],
                    Histogram: hist[i]))
                .ToList();
        }

        public static void ComputeIndicatorsForSymbol(AppDbContext db, string symbol)
        {
            var candles = db.Candles
                .Where(c => c.Symbol == symbol)
                .OrderBy(c => c.DateTime)
                .ToList();

            if (candles.Count == 0)
                return;

            double[] closes = candles.Select(c => c.Close).ToArray();

            // --- SMA ---
            double[] sma50 = SimpleMovingAverage(closes, 50);
            double[] sma200 = SimpleMovingAverage(closes, 200);

            // --- MACD A ---
            var macdA = ComputeMacd(closes, 12, 26, 9);

            // --- MACD B ---
            var macdB = ComputeMacd(closes, 60, 130, 45);

            for (int i = 0; i < candles.Count; i++)
            {
                var c = candles[i];

                // --- SMA gap fill ---
                if (c.Sma50 == null)
                    c.Sma50 = double.IsNaN(sma50[i]) ? null : sma50[i];

                if (c.Sma200 == null)
                    c.Sma200 = double.IsNaN(sma200[i]) ? null : sma200[i];

                // --- MACD A gap fill ---
                if (c.MacdA == null)
                    c.MacdA = macdA[i].Macd;

                if (c.MacdAsignal == null)
                    c.MacdAsignal = macdA[i].Signal;

                if (c.MacdAhist == null)
                    c.MacdAhist = macdA[i].Histogram;

                // --- MACD B gap fill ---
                if (c.MacdB == null)
                    c.MacdB = macdB[i].Macd;

                if (c.MacdBsignal == null)
                    c.MacdBsignal = macdB[i].Signal;

                if (c.MacdBhist == null)
                    c.MacdBhist = macdB[i].Histogram;
            }
        }
    }
}
