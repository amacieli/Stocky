using Stocky;

using System.Text.Json;

namespace Stocky.Core;

using System.Text.Json;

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
        if (!chart.TryGetProperty("result", out var resultArray) || resultArray.ValueKind != JsonValueKind.Array || resultArray.GetArrayLength() == 0) 
            return result; 
        
        var first = resultArray[0];

        // Yahoo sometimes returns "indicator" instead of "indicators"
        if (!first.TryGetProperty("indicators", out var indicators))
        {
            if (!first.TryGetProperty("indicator", out indicators))
                return result;
            // neither exists
        }

        // Validate "timestamp"
        if (!first.TryGetProperty("timestamp", out var tsElement) || tsElement.ValueKind != JsonValueKind.Array || tsElement.GetArrayLength() == 0) 
            return result; 
        
        var timestamps = tsElement.EnumerateArray() .Select(t => DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()).DateTime) .ToList(); 
        
        // Validate indicators.quote[0]
        if (!indicators.TryGetProperty("quote", out var quoteArray) || quoteArray.ValueKind != JsonValueKind.Array || quoteArray.GetArrayLength() == 0) 
            return result; 
        
        var quote = quoteArray[0]; 
        
        // Validate OHLCV arrays
        if (!quote.TryGetProperty("open", out var openArr) || !quote.TryGetProperty("high", out var highArr) || !quote.TryGetProperty("low", out var lowArr) || !quote.TryGetProperty("close", out var closeArr) || !quote.TryGetProperty("volume", out var volumeArr)) 
            return result;

        var opens = openArr.EnumerateArray().ToList();
        var highs = highArr.EnumerateArray().ToList();
        var lows = lowArr.EnumerateArray().ToList();
        var closes = closeArr.EnumerateArray().ToList();
        var volumes = volumeArr.EnumerateArray().ToList();

        for (int i = 0; i < timestamps.Count; i++)
        {
            var dt = timestamps[i];

            result.Add(new Candle
            {
                Symbol = symbol,
                DateTime = dt,
                Open = opens[i].GetDouble(),
                High = highs[i].GetDouble(),
                Low = lows[i].GetDouble(),
                Close = closes[i].GetDouble(),
                Volume = volumes[i].GetInt64()
            });
        }

        return result;
    }
}
