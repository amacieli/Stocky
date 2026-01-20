using Stocky;
using System.Text.Json;

namespace Stocky.Core;

public static class YahooParser
{
    public static List<Candle> Parse(JsonDocument doc, string symbol)
    {
        double GetDoubleSafe(List<JsonElement> list, int i)
        {
            if (i >= list.Count)
                return 0;

            var e = list[i];
            if (e.ValueKind == JsonValueKind.Number)
                return e.GetDouble();

            return 0; // instead of NaN
        }

        long GetLongSafe(List<JsonElement> list, int i)
        {
            if (i >= list.Count)
                return 0;

            var e = list[i];
            if (e.ValueKind == JsonValueKind.Number)
                return e.GetInt64();

            return 0;
        }

        var result = new List<Candle>();
        var root = doc.RootElement;

        if (!root.TryGetProperty("chart", out var chart))
            return result;

        if (!chart.TryGetProperty("result", out var resultArray) ||
            resultArray.ValueKind != JsonValueKind.Array ||
            resultArray.GetArrayLength() == 0)
            return result;

        var first = resultArray[0];

        // indicators or indicator
        if (!first.TryGetProperty("indicators", out var indicators))
        {
            if (!first.TryGetProperty("indicator", out indicators))
                return result;
        }

        // timestamps
        if (!first.TryGetProperty("timestamp", out var tsElement) ||
            tsElement.ValueKind != JsonValueKind.Array)
            return result;

        var timestamps = tsElement
            .EnumerateArray()
            .Select(t =>
            {
                try { return DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()).UtcDateTime; }
                catch { return DateTime.MinValue; }
            })
            .ToList();

        if (!indicators.TryGetProperty("quote", out var quoteArray) ||
            quoteArray.ValueKind != JsonValueKind.Array ||
            quoteArray.GetArrayLength() == 0)
            return result;

        var quote = quoteArray[0];

        // Safe array extractor
        List<JsonElement> SafeArray(string name)
        {
            if (!quote.TryGetProperty(name, out var arr) ||
                arr.ValueKind != JsonValueKind.Array)
                return new List<JsonElement>();

            return arr.EnumerateArray().ToList();
        }

        var opens = SafeArray("open");
        var highs = SafeArray("high");
        var lows = SafeArray("low");
        var closes = SafeArray("close");
        var volumes = SafeArray("volume");

        int count = timestamps.Count;

        for (int i = 0; i < count; i++)
        {
            var ts = timestamps[i];
            if (ts == DateTime.MinValue)
                continue; // skip malformed timestamp

            var candle = new Candle
            {
                Symbol = symbol,
                DateTime = ts,
                Open = GetDoubleSafe(opens, i),
                High = GetDoubleSafe(highs, i),
                Low = GetDoubleSafe(lows, i),
                Close = GetDoubleSafe(closes, i),
                Volume = GetLongSafe(volumes, i)
            };

            result.Add(candle);
        }

        return result;
    }
}

