using Stocky;
using System.Text.Json;

namespace Stocky.Core;

public static class YahooParser
{
    public static List<Candle> Parse(JsonDocument doc, string symbol)
    {
        var result = new List<Candle>();
        var root = doc.RootElement;

        // Validate "chart"
        if (!root.TryGetProperty("chart", out var chart))
            return result;

        // Validate "result"
        if (!chart.TryGetProperty("result", out var resultArray) ||
            resultArray.ValueKind != JsonValueKind.Array ||
            resultArray.GetArrayLength() == 0)
            return result;

        var first = resultArray[0];

        // Yahoo sometimes returns "indicator" instead of "indicators"
        if (!first.TryGetProperty("indicators", out var indicators))
        {
            if (!first.TryGetProperty("indicator", out indicators))
                return result;
        }

        // Validate "timestamp"
        if (!first.TryGetProperty("timestamp", out var tsElement) ||
            tsElement.ValueKind != JsonValueKind.Array ||
            tsElement.GetArrayLength() == 0)
            return result;

        var timestamps = tsElement
            .EnumerateArray()
            .Select(t => DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()).DateTime)
            .ToList();

        // Validate indicators.quote[0]
        if (!indicators.TryGetProperty("quote", out var quoteArray) ||
            quoteArray.ValueKind != JsonValueKind.Array ||
            quoteArray.GetArrayLength() == 0)
            return result;

        var quote = quoteArray[0];

        // Helper to safely extract arrays (Yahoo sometimes returns nulls)
        List<JsonElement> SafeArray(string name)
        {
            return quote.TryGetProperty(name, out var arr) &&
                   arr.ValueKind == JsonValueKind.Array
                ? arr.EnumerateArray().ToList()
                : new List<JsonElement>();
        }

        var opens = SafeArray("open");
        var highs = SafeArray("high");
        var lows = SafeArray("low");
        var closes = SafeArray("close");
        var volumes = SafeArray("volume");

        int count = timestamps.Count;

        // Ensure all arrays are the same length
        if (opens.Count < count ||
            highs.Count < count ||
            lows.Count < count ||
            closes.Count < count)
            return result;

        // Volume may be missing (indices, some crypto)
        bool hasVolume = volumes.Count == count;

        for (int i = 0; i < count; i++)
        {
            result.Add(new Candle
            {
                Symbol = symbol,
                DateTime = timestamps[i],
                Open = opens[i].GetDouble(),
                High = highs[i].GetDouble(),
                Low = lows[i].GetDouble(),
                Close = closes[i].GetDouble(),
                Volume = hasVolume ? volumes[i].GetInt64() : 0
            });
        }

        return result;
    }
}
