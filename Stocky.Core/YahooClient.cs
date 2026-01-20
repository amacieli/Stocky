using Microsoft.Extensions.Logging;
using System.Text.Json;

public static class YahooClient
{
    private static readonly HttpClient _http = new();

    static YahooClient()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
    }

    public static async Task<JsonDocument> GetHistoryAsync(
    string symbol,
    bool firstLoad,
    DateTime start,
    DateTime end, ILogger logger)
    {
        long period1 = new DateTimeOffset(start).ToUnixTimeSeconds();
        long period2 = new DateTimeOffset(end).ToUnixTimeSeconds();

        string url;

        bool isCrypto = symbol.Contains('-') || symbol.EndsWith("=X");

        if (isCrypto)
        {
            if (firstLoad)
            {
                // Full daily history for crypto
                url = $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}?interval=1d&range=5y";
            }
            else
            {
                // Incremental daily history
                url = $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}?interval=1d&range=3mo";
            }
        }
        else
        {
            // Stocks use period1/period2
            url =
                $"https://query1.finance.yahoo.com/v8/finance/chart/{symbol}" +
                $"?interval=1d&period1={period1}&period2={period2}";
        }

        logger.LogInformation("[YAHOOCLIENT.CS] URL: {url}", url);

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
