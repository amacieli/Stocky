using System.Text.Json;

public static class YahooClient
{
    private static readonly HttpClient _http = new();

    static YahooClient()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
    }

    public static async Task<JsonDocument> GetHistoryAsync(string symbol, DateTime start, DateTime end)
    {
        long period1 = new DateTimeOffset(start).ToUnixTimeSeconds();
        long period2 = new DateTimeOffset(end).ToUnixTimeSeconds();

        period1 = Math.Max(period1, 0);
        period2 = Math.Max(period2, 0);

        string url;

        // Crypto symbols (BTC-USD, ETH-USD, DOGE-USD, etc.)
        // DO NOT reliably support period1/period2 for incremental ranges.
        if (symbol.Contains('-') || symbol.EndsWith("=X"))
        {
            // If this is the first load (start == MinValue or very old), load full history
            if (start.Year < 2010)
            {
                url = $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}?interval=1d&range=max";
            }
            else
            {
                // Incremental update → 1 month is always safe
                url = $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}?interval=1d&range=1mo";
            }
        }
        else
        {
            // Stocks, ETFs, indices → period1/period2 is correct
            url =
                $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}" +
                $"?interval=1d&period1={period1}&period2={period2}";
        }

        string json = await _http.GetStringAsync(url);
        return JsonDocument.Parse(json);
    }



    public static async Task<bool> SymbolExists(string symbol)
    {
        try
        {
            var url = $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}?interval=1d&range=1mo";
            var json = await _http.GetStringAsync(url);

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var result = root
                .GetProperty("chart")
                .GetProperty("result");

            return result.ValueKind == JsonValueKind.Array && result.GetArrayLength() > 0;
        }
        catch
        {
            return false;
        }
    }

}
